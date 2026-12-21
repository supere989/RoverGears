using System;

internal static class GearPolicy
{
    internal const int FourGears = 4;
    internal const int FiveGears = 5;
    internal const int Full = 2;
    internal const int Overdrive = FourGears - 1;
    internal const int Fifth = FiveGears - 1;

    internal static int ClampGear(int gear, int gearCount) => Math.Max(0, Math.Min(gear, gearCount - 1));

    internal static int EntryGear(int? remembered, int start, int gearCount) =>
        ClampGear(remembered ?? (start >= 0 && start < FourGears ? start : Full), gearCount);

    internal static int PresetIndex(int gear) => Math.Min(gear, Overdrive);

    internal static float EffectivePercent(int preset, int gear, int gearCount, float compensation) =>
        gearCount == FiveGears && gear < Fifth ? preset * compensation : preset;

    internal static int DisplayPercent(float effectivePercent) =>
        (int)Math.Round(effectivePercent, MidpointRounding.AwayFromZero);

    internal static int AtlasRow(int gear, int gearCount) => gearCount == FiveGears ? FourGears + gear : gear;
}
