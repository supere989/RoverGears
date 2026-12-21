using System;
using System.Collections.Generic;

internal static class TransmissionPolicy
{
    internal const string ChipId = "RoverGearsTransmission1";
    internal const string ChipName = "Microchip - Rover Transmission";
    internal const string ChipDescription = "Unlocks four forward gears when equipped alongside T3 or T4 Speed Increase on the same rover.";
    internal const int EquipmentTypeId = 0x52475431;
    internal static readonly string[] IngredientIds = { "Silicon", "Magnesium", "Aluminium" };

    [Flags]
    internal enum Equipment { None = 0, Transmission = 1, Speed = 2, Ready = Transmission | Speed }

    internal static Equipment Classify(string id) => IsChip(id) ? Equipment.Transmission :
        id == "VehicleSpeed3" || id == "VehicleSpeed4" ? Equipment.Speed : Equipment.None;

    internal static bool CanShift(bool required, Equipment fitted) => !required || fitted == Equipment.Ready;

    internal static string Missing(Equipment fitted) => fitted switch
    {
        Equipment.Transmission => "T3 or T4 Speed Increase",
        Equipment.Speed => "Rover Transmission microchip",
        Equipment.Ready => "",
        _ => "Rover Transmission microchip and T3 or T4 Speed Increase"
    };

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
