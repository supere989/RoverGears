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

[BepInPlugin(Id, "Rover Gears", "1.0.0")]
[HarmonyPatch]
public sealed class RoverGears : BaseUnityPlugin
{
    const string Id = "local.planetcrafter.rovergears";
    const int Full = 2;
    static readonly float[] ratios = { .25f, .5f, 1f, 1.25f };
    static readonly string[] labels = { "Low 25%", "Trail 50%", "Full 100%", "Overdrive 125%" };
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
        var harmony = new Harmony(Id);
        try
        {
            harmony.PatchAll(typeof(RoverGears).Assembly);
            mod = this;
            Logger.LogInfo($"Ready: {down.Value} / {up.Value}, starting in Full.");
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
        if (!m || m.gear == Full || m.rover != vehicle || !m.driver || !m.driver.isActiveAndEnabled ||
            !m.owner || !m.owner.IsSpawned || !m.owner.IsOwner) return stock;
        m.limited++;
        return stock * ratios[m.gear];
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ActionTakeControl), "Update")]
    static void Drive(ActionTakeControl __instance, VehicleController ____target)
    {
        if (!mod || !mod.isActiveAndEnabled || !____target || !__instance.isActiveAndEnabled) return;
        mod.HandleDriver(__instance, ____target);
    }

    void HandleDriver(ActionTakeControl seat, VehicleController vehicle)
    {
        if (driver != seat || rover != vehicle || !owner)
        {
            driver = seat;
            rover = vehicle;
            owner = seat.GetComponentInParent<OwnershipSwitcher>();
            gear = Full;
        }
        if (!owner || !owner.IsSpawned || !owner.IsOwner) { gear = Full; return; }
        var keys = Keyboard.current;
        if (keys == null || !Application.isFocused || Time.timeScale <= 0f) return;
        bool lower = down.Value != Key.None && keys[down.Value].wasPressedThisFrame;
        bool higher = up.Value != Key.None && keys[up.Value].wasPressedThisFrame;
        if (lower == higher) return;
        var windows = Managers.GetManager<WindowsHandler>();
        if (!windows || windows.GetHasUiOpen()) return;
        int next = Mathf.Clamp(gear + (higher ? 1 : -1), 0, ratios.Length - 1);
        if (next != gear) shifts++;
        gear = next;
        string text = "Rover  " + (gear + 1) + " / 4    " + labels[gear];
        try
        {
            var hud = Managers.GetManager<BaseHudHandler>();
            if (hud) hud.DisplayInfoText(text, 1.6f);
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
        if (driver && driver.isActiveAndEnabled) return;
        if (gear != Full) Logger.LogInfo($"Driver exited. Full restored. shifts={shifts} scaledReads={limited}");
        ClearDriver();
    }

    void ClearDriver()
    {
        driver = null;
        rover = null;
        owner = null;
        gear = Full;
    }

    void OnDisable() => ClearDriver();
}
