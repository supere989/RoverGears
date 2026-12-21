using System;
using System.Collections.Generic;

internal static class TransmissionPolicy
{
    internal const string ChipId = "RoverGearsTransmission1";
    internal const string ChipName = "Microchip - Rover Transmission";
    internal const string ChipDescription = "Unlocks four forward gears when equipped alongside T3 or T4 Speed Increase on the same rover.";
    internal const string UpgradeId = "RoverGearsTransmission2";
    internal const string UpgradeName = "Microchip - Rover Transmission T2";
    internal const string UpgradeDescription = "Adds a fifth gear with T4 Speed Increase and matches T3 speeds in gears one through four.";
    internal const string Speed3Id = "VehicleSpeed3";
    internal const string Speed4Id = "VehicleSpeed4";
    internal const int EquipmentTypeId = 0x52475431;
    internal static readonly string[] IngredientIds = { "Silicon", "Magnesium", "Aluminium" };
    internal static readonly string[] UpgradeIngredientIds = { ChipId, "Aluminium" };

    [Flags]
    internal enum Equipment
    {
        None = 0,
        Transmission = 1,
        Upgrade = 2,
        Speed3 = 4,
        Speed4 = 8
    }

    private const Equipment AnyTransmission = Equipment.Transmission | Equipment.Upgrade;
    private const Equipment AnySpeed = Equipment.Speed3 | Equipment.Speed4;
    private const Equipment FiveSpeed = Equipment.Upgrade | Equipment.Speed4;

    internal static Equipment Classify(string id) => id switch
    {
        ChipId => Equipment.Transmission,
        UpgradeId => Equipment.Upgrade,
        Speed3Id => Equipment.Speed3,
        Speed4Id => Equipment.Speed4,
        _ => Equipment.None
    };

    internal static int GearCount(bool required, Equipment fitted, bool validCompensation)
    {
        if (validCompensation && (fitted & FiveSpeed) == FiveSpeed) return 5;
        if (!required || (fitted & AnyTransmission) != 0 && (fitted & AnySpeed) != 0) return 4;
        return 0;
    }

    internal static string Missing(Equipment fitted)
    {
        bool chip = (fitted & AnyTransmission) != 0;
        bool speed = (fitted & AnySpeed) != 0;
        if (chip) return speed ? "" : "T3 or T4 Speed Increase";
        return speed ? "Rover Transmission microchip" : "Rover Transmission microchip and T3 or T4 Speed Increase";
    }

    internal static bool TryCompensation(int speed3, int speed4, out float ratio)
    {
        ratio = 1f;
        if (speed3 < 0 || speed4 <= speed3) return false;
        ratio = (100f + speed3) / (100f + speed4);
        return true;
    }

    internal static bool IsChip(string id) => id == ChipId || id == UpgradeId;

    internal static bool IsRecipe(IReadOnlyList<string> ingredients, bool upgrade = false)
    {
        var expected = upgrade ? UpgradeIngredientIds : IngredientIds;
        if (ingredients == null || ingredients.Count != expected.Length) return false;
        for (int i = 0; i < ingredients.Count; i++)
            if (!string.Equals(ingredients[i], expected[i], StringComparison.Ordinal)) return false;
        return true;
    }
}
