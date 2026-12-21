public enum WheelMode { Off, Normal, Inverted }

internal static class ShiftInput
{
    // Unity reports different wheel magnitudes across platforms. Use only the
    // direction, and coalesce keyboard and wheel requests for the same frame.
    internal static int Direction(bool lower, bool higher, float delta, WheelMode mode)
    {
        if (mode == WheelMode.Inverted) delta = -delta;
        if (mode == WheelMode.Normal || mode == WheelMode.Inverted)
        {
            lower |= delta < 0;
            higher |= delta > 0;
        }
        return lower == higher ? 0 : higher ? 1 : -1;
    }
}
