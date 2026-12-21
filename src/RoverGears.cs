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
using UnityEngine.UI;
using System.Threading.Tasks;

[BepInPlugin(Id, "Rover Gears", "1.2.0")]
[HarmonyPatch]
public sealed class RoverGears : BaseUnityPlugin
{
    const string Id = "local.planetcrafter.rovergears";
    const int AtlasWidth = 380, AtlasHeight = 870, SelectorHeight = 90, AtlasScale = 2;
    const int AtlasBytes = AtlasWidth * AtlasHeight * AtlasScale * AtlasScale * 4;
    public enum Gear { Low, Trail, Full, Overdrive }
    readonly ConfigEntry<int>[] percentages = new ConfigEntry<int>[GearPolicy.FourGears];
    ConfigEntry<bool> active, remember, showGear, requireTransmissionChip;
    RectTransform panel;
    RawImage selector;
    readonly RawImage[] digits = new RawImage[4];
    Task<byte[]> loading;
    Texture2D atlas;
    bool atlasFailed;
    int shownGear = -1, shownGearCount, shownLimit, panelBuilds, panelUpdates, panelMisses;
    float retryAt;
    ConfigEntry<Gear> starting;
    ConfigEntry<float> duration;
    int? lastGear;
    bool driving;
    static RoverGears mod;
    ConfigEntry<Key> down, up;
    ConfigEntry<WheelMode> wheel;
    int wheelInputs, wheelShifts, wheelIgnored, inputFrame = -1;
    int blockedTransitions;
    TransmissionPolicy.Equipment? lastBlocked;
    ActionTakeControl driver;
    VehicleController rover;
    OwnershipSwitcher owner;
    int gear = GearPolicy.Full, gearCount, modeTransitions, shifts, limited, missed;

    void Awake()
    {
        down = Config.Bind("Controls", "Downshift", Key.LeftBracket, "Shift down while driving.");
        up = Config.Bind("Controls", "Upshift", Key.RightBracket, "Shift up while driving.");
        wheel = Config.Bind("Controls", "MouseWheel", WheelMode.Normal,
            "Normal shifts up on scroll up and down on scroll down. Inverted swaps them. Off keeps keyboard shifting only.");
        active = Config.Bind("General", "Enabled", true, "Turn off to restore stock driving immediately.");
        requireTransmissionChip = Config.Bind("General", "RequireTransmissionChip", true,
            "Require transmission equipment for shifting. Turn off to enable four gears on all rovers. Five gears always require the five-speed chip and T4 Speed Increase.");
        starting = Config.Bind("General", "StartingGear", Gear.Full, "Gear on entry when no previous gear is remembered.");
        remember = Config.Bind("General", "RememberLastGear", false, "Reuse the last gear between drives this session. Turn off to forget it.");
        showGear = Config.Bind("HUD", "ShowGearIndicator", true, "Keep the gear position and speed limit above health while driving.");
        duration = Config.Bind("HUD", "NotificationSeconds", 1.6f,
            new ConfigDescription("Shift message duration in seconds. Zero hides messages.", new AcceptableValueRange<float>(0f, 10f)));
        int[] defaults = { 25, 50, 100, 125 };
        for (int i = 0; i < percentages.Length; i++)
            percentages[i] = Config.Bind("Speed", (Gear)i + "Percent", defaults[i],
                new ConfigDescription("Percent of upgraded forward speed. On the five-speed transmission, gears 1–4 match T3 speed and Max uses the Overdrive percentage with T4 speed.", new AcceptableValueRange<int>(1, 200)));
        remember.SettingChanged += (_, __) => lastGear = null;
        active.SettingChanged += (_, __) => { ClearDriver(); lastGear = null; };
        Config.SettingChanged += (_, e) => Logger.LogInfo($"Setting {e.ChangedSetting.Definition.Key}={e.ChangedSetting.BoxedValue}");
        var harmony = new Harmony(Id);
        try
        {
            harmony.PatchAll(typeof(RoverGears).Assembly);
            mod = this;
            TransmissionChip.Initialize(Logger);
            Logger.LogInfo($"Ready: {down.Value} / {up.Value}, wheel={wheel.Value} enabled={active.Value} start={starting.Value} remember={remember.Value} requireChip={requireTransmissionChip.Value}");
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
        int availableGears = TransmissionChip.GearCount(vehicle, m.requireTransmissionChip.Value);
        if (availableGears == 0) return stock;
        int selected = GearPolicy.ClampGear(m.gear, availableGears);
        float percent = m.LimitPercent(selected, availableGears);
        if (percent == 100f) return stock;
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
        int availableGears = TransmissionChip.GearCount(vehicle, requireTransmissionChip.Value);
        if (availableGears == 0)
        {
            StopShifting();
            var fitted = TransmissionChip.Fitted(vehicle);
            if (lastBlocked != fitted)
            {
                lastBlocked = fitted;
                blockedTransitions++;
                Logger.LogInfo($"Stock gearing. Missing {TransmissionPolicy.Missing(fitted)}. Blocked transitions={blockedTransitions}.");
            }
            return;
        }
        lastBlocked = null;
        if (!driving || gearCount != availableGears)
        {
            gear = driving
                ? GearPolicy.ClampGear(gear, availableGears)
                : GearPolicy.EntryGear(lastGear, (int)starting.Value, availableGears);
            gearCount = availableGears;
            driving = true;
            modeTransitions++;
            Logger.LogInfo($"Driving in gear {gear + 1}/{gearCount} {GearName(gear)} {DisplayedLimit(gear, gearCount)}%. " +
                $"Compensation={(gearCount == GearPolicy.FiveGears ? TransmissionChip.Compensation : 1f):0.000} modeTransitions={modeTransitions}");
        }
        if (!Application.isFocused || Time.timeScale <= 0f || inputFrame == Time.frameCount) return;
        inputFrame = Time.frameCount;
        var keys = Keyboard.current;
        bool lower = keys != null && down.Value != Key.None && keys[down.Value].wasPressedThisFrame;
        bool higher = keys != null && up.Value != Key.None && keys[up.Value].wasPressedThisFrame;
        var mouse = Mouse.current;
        float delta = wheel.Value == WheelMode.Off || mouse == null ? 0f : mouse.scroll.ReadValue().y;
        if (delta != 0f) wheelInputs++;
        int direction = ShiftInput.Direction(lower, higher, delta, wheel.Value);
        if (direction == 0)
        {
            if (delta != 0f) wheelIgnored++;
            return;
        }
        var windows = Managers.GetManager<WindowsHandler>();
        if (!windows || windows.GetHasUiOpen())
        {
            if (delta != 0f) wheelIgnored++;
            return;
        }
        int next = GearPolicy.ClampGear(gear + direction, gearCount);
        if (delta != 0f)
        {
            if (next == gear) { wheelIgnored++; return; }
            wheelShifts++;
        }
        if (next != gear) shifts++;
        gear = next;
        string text = $"Rover  {gear + 1} / {gearCount}    {GearName(gear)} {DisplayedLimit(gear, gearCount)}%";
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
        Logger.LogInfo($"{text} shifts={shifts} wheelShifts={wheelShifts} scaledReads={limited} hudMisses={missed}");
    }

    void Update()
    {
        TransmissionChip.UpdateIcon();
        if (!ReferenceEquals(driver, null) && (!driver || !driver.isActiveAndEnabled || !rover || !owner || !owner.IsSpawned || !owner.IsOwner))
            ClearDriver();
    }

    static string GearName(int selected) => selected == GearPolicy.Fifth ? "MAX" : ((Gear)selected).ToString();

    float LimitPercent(int selected, int availableGears) =>
        GearPolicy.EffectivePercent(percentages[GearPolicy.PresetIndex(selected)].Value,
            selected, availableGears, TransmissionChip.Compensation);

    int DisplayedLimit(int selected, int availableGears) =>
        GearPolicy.DisplayPercent(LimitPercent(selected, availableGears));

    static RectTransform Element(Transform parent, string name, float x, float y, float width, float height)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.layer = parent.gameObject.layer;
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static byte[] ReadAtlas()
    {
        using var stream = typeof(RoverGears).Assembly.GetManifestResourceStream("RoverSelector");
        if (stream == null || stream.Length != AtlasBytes)
            throw new InvalidOperationException("Invalid gear indicator asset.");
        var pixels = new byte[AtlasBytes];
        for (int offset = 0; offset < pixels.Length;)
        {
            int n = stream.Read(pixels, offset, pixels.Length - offset);
            if (n == 0) throw new InvalidOperationException("Incomplete gear indicator asset.");
            offset += n;
        }
        return pixels;
    }

    bool AtlasReady()
    {
        if (atlas) return true;
        if (atlasFailed) return false;
        if (loading == null) loading = Task.Run(ReadAtlas);
        if (!loading.IsCompleted) return false;
        try
        {
            var pixels = loading.GetAwaiter().GetResult();
            atlas = new Texture2D(AtlasWidth * AtlasScale, AtlasHeight * AtlasScale, TextureFormat.RGBA32, false);
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.LoadRawTextureData(pixels);
            atlas.Apply(false, true);
            Logger.LogInfo("Transparent selector ready for four- and five-speed transmissions.");
            return true;
        }
        catch (Exception e)
        {
            if (atlas) Destroy(atlas);
            atlas = null;
            atlasFailed = true;
            panelMisses++;
            Logger.LogError("Gear indicator asset failed: " + e.Message);
            return false;
        }
        finally { loading = null; }
    }

    RawImage Layer(RectTransform rect)
    {
        var image = rect.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = atlas;
        return image;
    }

    void BuildPanel(RectTransform parent)
    {
        panel = Element(parent, "RoverGears.Indicator", 0, 0, AtlasWidth, SelectorHeight);
        panel.localScale = Vector3.one * 0.75f;
        panel.gameObject.SetActive(false);
        panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        selector = Layer(panel);
        for (int i = 0; i < digits.Length; i++)
            digits[i] = Layer(Element(panel, "Limit " + i, i == 0 ? 337 : 331 - 21 * i, 1, 32, 44));
        shownGear = -1;
        panelBuilds++;
    }

    void ShowSelection(int selected, int availableGears, int limit)
    {
        // Rows are in driving order. The bottom strip holds 0–9 and the percent sign.
        int row = GearPolicy.AtlasRow(selected, availableGears);
        selector.uvRect = new Rect(0, (AtlasHeight - SelectorHeight * (row + 1)) / (float)AtlasHeight,
            1, SelectorHeight / (float)AtlasHeight);
        for (int i = 0; i < digits.Length; i++)
        {
            bool visible = i <= 1 || limit > 0;
            digits[i].gameObject.SetActive(visible);
            if (!visible) continue;
            int glyph = i == 0 ? 10 : limit % 10;
            digits[i].uvRect = new Rect((34 * glyph + 1) / (float)AtlasWidth, 8f / AtlasHeight,
                32f / AtlasWidth, 44f / AtlasHeight);
            if (i != 0) limit /= 10;
        }
    }

    void HidePanel()
    {
        if (panel && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        int availableGears = driving ? TransmissionChip.GearCount(rover, requireTransmissionChip.Value) : 0;
        if (availableGears == 0 || !showGear.Value || Time.timeScale <= 0 || Time.unscaledTime < retryAt)
        {
            HidePanel();
            return;
        }
        try
        {
            var hud = Managers.GetManager<BaseHudHandler>();
            var windows = Managers.GetManager<WindowsHandler>();
            var health = PlayerGaugeHealth.Instance;
            var icon = health && health.iconImage ? health.iconImage.transform as RectTransform : null;
            if (!hud || !hud.rectTransformGauges || !icon)
            {
                HidePanel();
                retryAt = Time.unscaledTime + 1f;
                if (++panelMisses == 1) Logger.LogWarning("Waiting for the health HUD to show gear position.");
                return;
            }
            if (!windows || windows.GetHasUiOpen() || !hud.rectTransformGauges.gameObject.activeInHierarchy)
            {
                HidePanel();
                return;
            }
            // The health icon blinks at low health. Use its geometry, never its visibility.
            if (!AtlasReady()) return;
            if (!panel || panel.parent != hud.rectTransformGauges)
            {
                if (panel) Destroy(panel.gameObject);
                BuildPanel(hud.rectTransformGauges);
            }
            var top = icon.TransformPoint(new Vector3(icon.rect.center.x, icon.rect.yMax, 0));
            var point = hud.rectTransformGauges.InverseTransformPoint(top) + new Vector3(-31.5f, 17f, 0);
            if (panel.localPosition != point) panel.localPosition = point;
            int selected = GearPolicy.ClampGear(gear, availableGears);
            int limit = DisplayedLimit(selected, availableGears);
            if (shownGear != selected || shownGearCount != availableGears || shownLimit != limit)
            {
                ShowSelection(selected, availableGears, limit);
                shownGear = selected;
                shownGearCount = availableGears;
                shownLimit = limit;
                panelUpdates++;
                Logger.LogInfo($"Gear indicator: {selected + 1}/{availableGears} {GearName(selected)} {limit}% builds={panelBuilds} updates={panelUpdates} misses={panelMisses}");
            }
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
        }
        catch (Exception ex)
        {
            if (panel) Destroy(panel.gameObject);
            panel = null;
            retryAt = Time.unscaledTime + 5f;
            if (++panelMisses <= 2) Logger.LogWarning("Gear indicator unavailable: " + ex.Message);
        }
    }

    void StopShifting()
    {
        HidePanel();
        if (driving)
        {
            if (remember.Value) lastGear = gear;
            Logger.LogInfo($"Shifting stopped. shifts={shifts} scaledReads={limited} hudMisses={missed} indicatorUpdates={panelUpdates} indicatorMisses={panelMisses} wheelInputs={wheelInputs} wheelShifts={wheelShifts} wheelIgnored={wheelIgnored}");
        }
        driving = false;
        gear = GearPolicy.Full;
        gearCount = 0;
    }

    void ClearDriver()
    {
        StopShifting();
        lastBlocked = null;
        driver = null;
        rover = null;
        owner = null;
    }

    void OnDisable() => ClearDriver();

    void OnDestroy()
    {
        if (panel) Destroy(panel.gameObject);
        if (atlas) Destroy(atlas);
    }
}
