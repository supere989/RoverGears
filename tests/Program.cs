using System;

int count = 0;
foreach (WheelMode mode in Enum.GetValues<WheelMode>())
foreach (var delta in new[] { -120f, -1f, -0.1f, 0f, 0.1f, 1f, 120f, 360f })
foreach (int keys in new[] { 0, 1, 2, 3 })
{
    int wheel = Math.Sign(delta) * (mode == WheelMode.Off ? 0 : mode == WheelMode.Normal ? 1 : -1);
    int expected = keys switch {
        0 => wheel, 1 => wheel == 1 ? 0 : -1, 2 => wheel == -1 ? 0 : 1, _ => 0
    };
    if (ShiftInput.Direction((keys & 1) != 0, (keys & 2) != 0, delta, mode) != expected)
        throw new Exception($"Unexpected shift for {mode}, delta {delta}, keys {keys}");
    count++;
}
Console.WriteLine($"{count} shift input checks passed");

int gearChecks = 0;
void Check(bool pass, string name)
{
    if (!pass) throw new Exception(name);
    gearChecks++;
}

// Native T3 gives +300%, and T4 gives +400%. Compare road speeds before rounding the HUD.
int[] defaults = { 25, 50, 100, 125 };
int[] t4Hud = { 20, 40, 80, 100, 125 };
for (int position = 0; position < GearPolicy.FiveGears; position++)
{
    int preset = defaults[GearPolicy.PresetIndex(position)];
    float effective = GearPolicy.EffectivePercent(preset, position, GearPolicy.FiveGears, 400f / 500f);
    Check(GearPolicy.DisplayPercent(effective) == t4Hud[position], $"T4 HUD gear {position + 1}");
    Check(GearPolicy.AtlasRow(position, GearPolicy.FiveGears) == position + 4, "Five-speed selector row");
    if (position < GearPolicy.Fifth)
    {
        Check(Math.Abs(5f * effective - 4f * preset) < 0.001f, "First four gears retain their T3 road speed");
        Check(GearPolicy.EffectivePercent(preset, position, GearPolicy.FourGears, 0.8f) == preset, "Four-speed limits stay at the configured percent");
        Check(GearPolicy.AtlasRow(position, GearPolicy.FourGears) == position, "Four-speed selector row");
    }
    else
    {
        Check(effective == 125f, "Fifth gear uses the full T4 bonus at the Overdrive preset");
    }
}
Check(Math.Abs(GearPolicy.EffectivePercent(117, GearPolicy.Overdrive, GearPolicy.FiveGears, 3f / 4f) - 87.75f) < 0.001f,
    "Adjust compensation from live bonuses and custom percentages");
Check(GearPolicy.DisplayPercent(87.5f) == 88, "HUD rounds the effective limit");
Check(GearPolicy.ClampGear(GearPolicy.Fifth + 1, GearPolicy.FiveGears) == GearPolicy.Fifth, "Shift up stops at gear five");
Check(GearPolicy.ClampGear(-1, GearPolicy.FiveGears) == 0, "Shift down stops at gear one");
Check(GearPolicy.ClampGear(GearPolicy.Fifth, GearPolicy.FourGears) == GearPolicy.Overdrive, "Downgrade clamps stale fifth before calculating limits");
Check(GearPolicy.EntryGear(GearPolicy.Fifth, 0, GearPolicy.FourGears) == GearPolicy.Overdrive, "Reentering a four-speed rover clamps remembered fifth");
Check(GearPolicy.EntryGear(GearPolicy.Fifth, 0, GearPolicy.FiveGears) == GearPolicy.Fifth, "Reentering a five-speed rover restores remembered fifth");
Check(GearPolicy.EntryGear(null, 1, GearPolicy.FiveGears) == 1, "Five-speed rover honors the configured starting gear");
Check(GearPolicy.EntryGear(null, 9, GearPolicy.FiveGears) == GearPolicy.Full, "Invalid starting setting uses Full");
Console.WriteLine($"{gearChecks} gear policy checks passed");
TransmissionTests.Run();
