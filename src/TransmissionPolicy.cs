using System;
using System.Collections.Generic;

internal static class TransmissionPolicy
{
    internal const string ChipId = "RoverGearsTransmission1";
    internal const string ChipName = "Microchip - Rover Transmission";
    internal const string ChipDescription = "Unlocks four forward gears when fitted in a rover equipment slot.";
    internal const int EquipmentTypeId = 0x52475431;
    internal static readonly string[] IngredientIds = { "Silicon", "Magnesium", "Aluminium" };

    internal static bool CanShift(bool needsChip, bool fitted) => !needsChip || fitted;

    internal static bool IsChip(string id) => string.Equals(id, ChipId, StringComparison.Ordinal);

    internal static bool IsRecipe(IReadOnlyList<string> ingredients)
    {
        if (ingredients == null || ingredients.Count != IngredientIds.Length) return false;
        for (int i = 0; i < ingredients.Count; i++)
        {
            if (!string.Equals(ingredients[i], IngredientIds[i], StringComparison.Ordinal)) return false;
        }
        return true;
    }
}
