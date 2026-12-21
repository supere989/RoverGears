using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using EVP;
using HarmonyLib;
using SpaceCraft;
using UnityEngine;
using UnityEngine.InputSystem;

[BepInPlugin(Id, "Rover Gears", "1.1.0")]
[HarmonyPatch]
public sealed class RoverGears : BaseUnityPlugin
{
    const string Id = "local.planetcrafter.rovergears";
    const int Full = 2;
    public enum Gear { Low, Trail, Full, Overdrive }
    readonly ConfigEntry<int>[] percentages = new ConfigEntry<int>[4];
    ConfigEntry<bool> active, remember;
    ConfigEntry<Gear> starting;
    ConfigEntry<float> duration;
    int? lastGear;
    bool driving;
    static RoverGears mod;
    ConfigEntry<Key> down, up;
    ActionTakeControl driver;
    VehicleController rover;
    OwnershipSwitcher owner;
    int gear = Full, shifts, limited, missed;

    void Awake()
    {
        down = Config.Bind("Controls", "Downshift", Key.LeftBracket, "Shift down while driving.");
        up = Config.Bind("Controls", "Upshift", Key.RightBracket, "Shift up while driving.");
        active = Config.Bind("General", "Enabled", true, "Turn off to restore stock driving immediately.");
        starting = Config.Bind("General", "StartingGear", Gear.Full, "Gear on entry when no previous gear is remembered.");
        remember = Config.Bind("General", "RememberLastGear", false, "Reuse the last gear between drives this session. Turn off to forget it.");
        duration = Config.Bind("HUD", "NotificationSeconds", 1.6f,
            new ConfigDescription("Shift message duration in seconds. Zero hides messages.", new AcceptableValueRange<float>(0f, 10f)));
        int[] defaults = { 25, 50, 100, 125 };
        for (int i = 0; i < percentages.Length; i++)
            percentages[i] = Config.Bind("Speed", (Gear)i + "Percent", defaults[i],
                new ConfigDescription("Percent of upgraded forward speed. Applies immediately.", new AcceptableValueRange<int>(1, 200)));
        remember.SettingChanged += (_, __) => lastGear = null;
        active.SettingChanged += (_, __) => { ClearDriver(); lastGear = null; };
        Config.SettingChanged += (_, e) => Logger.LogInfo($"Setting {e.ChangedSetting.Definition.Key}={e.ChangedSetting.BoxedValue}");
        var harmony = new Harmony(Id);
        try
        {
            harmony.PatchAll(typeof(RoverGears).Assembly);
            mod = this;
            Logger.LogInfo($"Ready: {down.Value} / {up.Value}, enabled={active.Value} start={starting.Value} remember={remember.Value}");
        }
        catch (Exception ex)
        {
            harmony.UnpatchSelf();
            Logger.LogError("Could not bind Rover Gears. Stock controls retained. " + ex);
        }
    }

    // Replace the single forward-limit read with the same stack signature.
    // Leave the actual equipment-adjusted value and the reverse branch intact.
    [HarmonyTranspiler, HarmonyPatch(typeof(VehicleController), "ComputeDriveForce")]
    static IEnumerable<CodeInstruction> ForwardLimit(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var field = AccessTools.Field(typeof(VehicleController), "maxSpeedForward");
        var read = code.FindAll(i => i.opcode == OpCodes.Ldfld && Equals(i.operand, field));
        if (read.Count != 1) throw new InvalidOperationException("Unexpected forward speed read count: " + read.Count);
        read[0].opcode = OpCodes.Call;
        read[0].operand = AccessTools.Method(typeof(RoverGears), nameof(ReadLimit));
        return code;
    }

    static float ReadLimit(VehicleController vehicle)
    {
        float stock = vehicle.maxSpeedForward;
        var m = mod;
        if (!m || !m.isActiveAndEnabled || !m.active.Value || !m.driving || m.rover != vehicle || !m.driver || !m.driver.isActiveAndEnabled ||
            !m.owner || !m.owner.IsSpawned || !m.owner.IsOwner) return stock;
        int percent = m.percentages[m.gear].Value;
        if (percent == 100) return stock;
        m.limited++;
        return stock * (percent / 100f);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ActionTakeControl), "Update")]
    static void Drive(ActionTakeControl __instance, VehicleController ____target)
    {
        if (!mod || !mod.isActiveAndEnabled || !mod.active.Value || !____target || !__instance.isActiveAndEnabled) return;
        mod.HandleDriver(__instance, ____target);
    }

    void HandleDriver(ActionTakeControl seat, VehicleController vehicle)
    {
        if (driver != seat || rover != vehicle || !owner)
        {
            ClearDriver();
            driver = seat;
            rover = vehicle;
            owner = seat.GetComponentInParent<OwnershipSwitcher>();
        }
        if (!owner || !owner.IsSpawned || !owner.IsOwner) { ClearDriver(); return; }
        if (!driving)
        {
            int start = (int)starting.Value;
            gear = lastGear ?? (start >= 0 && start < percentages.Length ? start : Full);
            driving = true;
            Logger.LogInfo($"Driving in {(Gear)gear} {percentages[gear].Value}%");
        }
        var keys = Keyboard.current;
        if (keys == null || !Application.isFocused || Time.timeScale <= 0f) return;
        bool lower = down.Value != Key.None && keys[down.Value].wasPressedThisFrame;
        bool higher = up.Value != Key.None && keys[up.Value].wasPressedThisFrame;
        if (lower == higher) return;
        var windows = Managers.GetManager<WindowsHandler>();
        if (!windows || windows.GetHasUiOpen()) return;
        int next = Mathf.Clamp(gear + (higher ? 1 : -1), 0, percentages.Length - 1);
        if (next != gear) shifts++;
        gear = next;
        string text = $"Rover  {gear + 1} / 4    {(Gear)gear} {percentages[gear].Value}%";
        if (duration.Value > 0f)
        try
        {
            var hud = Managers.GetManager<BaseHudHandler>();
            if (hud) hud.DisplayInfoText(text, duration.Value);
            else missed++;
        }
        catch (Exception e)
        {
            if (++missed == 1) Logger.LogWarning("Shift display unavailable: " + e.Message);
        }
        Logger.LogInfo($"{text} shifts={shifts} scaledReads={limited} hudMisses={missed}");
    }

    void Update()
    {
        if (driving && (!driver || !driver.isActiveAndEnabled || !rover || !owner || !owner.IsSpawned || !owner.IsOwner))
            ClearDriver();
    }

    void ClearDriver()
    {
        if (driving)
        {
            if (remember.Value) lastGear = gear;
            Logger.LogInfo($"Driver exited. shifts={shifts} scaledReads={limited} hudMisses={missed}");
        }
        driving = false;
        driver = null;
        rover = null;
        owner = null;
        gear = Full;
    }

    void OnDisable() => ClearDriver();
}
