using System;

internal static class TransmissionTests
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool pass, string name)
        {
            if (!pass) throw new Exception(name);
            checks++;
        }

        foreach (bool required in new[] { true, false })
        foreach (string chip in new[] { null, TransmissionPolicy.ChipId, TransmissionPolicy.UpgradeId })
        foreach (string speed in new[] { null, "VehicleSpeed1", "VehicleSpeed2", "VehicleSpeed3", "VehicleSpeed4", "VehicleSpeed30", "vehiclespeed3" })
        foreach (bool validCompensation in new[] { true, false })
        {
            var fitted = TransmissionPolicy.Classify(chip) | TransmissionPolicy.Classify(speed);
            bool ready = chip != null && (speed == "VehicleSpeed3" || speed == "VehicleSpeed4");
            bool fiveSpeed = validCompensation && chip == TransmissionPolicy.UpgradeId && speed == "VehicleSpeed4";
            int gears = fiveSpeed ? 5 : !required || ready ? 4 : 0;
            Check(TransmissionPolicy.GearCount(required, fitted, validCompensation) == gears,
                $"Requirement={required} chip={chip} speed={speed} compensation={validCompensation}");
            Check((TransmissionPolicy.Missing(fitted) == "") == ready,
                "Missing equipment status agrees with the four-speed gate.");
        }

        var allEquipment = TransmissionPolicy.Equipment.Transmission | TransmissionPolicy.Equipment.Upgrade |
            TransmissionPolicy.Equipment.Speed3 | TransmissionPolicy.Equipment.Speed4;
        Check(TransmissionPolicy.GearCount(true, allEquipment, true) == 5,
            "The five-speed chip takes precedence when both tiers are fitted.");
        Check(TransmissionPolicy.GearCount(true, TransmissionPolicy.Equipment.Upgrade, true) == 0 &&
            TransmissionPolicy.GearCount(true, TransmissionPolicy.Equipment.Speed4, true) == 0,
            "Equipment on two different rovers cannot satisfy the five-speed gate.");
        Check(TransmissionPolicy.IsChip("RoverGearsTransmission1"), "Stable first-tier item ID.");
        Check(TransmissionPolicy.IsChip("RoverGearsTransmission2"), "Stable second-tier item ID.");
        Check(!TransmissionPolicy.IsChip("VehicleSpeed1"), "Stock speed equipment is separate from the transmission.");
        Check(!TransmissionPolicy.IsChip(null), "Empty inventory item cannot satisfy the transmission gate.");
        Check(!TransmissionPolicy.IsChip("rovergearstransmission1"), "Group ID is matched exactly.");
        Check(TransmissionPolicy.IsRecipe(new[] { "Silicon", "Magnesium", "Aluminium" }), "First-tier vehicle station recipe.");
        Check(!TransmissionPolicy.IsRecipe(new[] { "Silicon", "Silicon", "Aluminium" }), "Missing magnesium.");
        Check(!TransmissionPolicy.IsRecipe(new[] { "Silicon", "Magnesium" }), "Missing aluminium.");
        Check(!TransmissionPolicy.IsRecipe(null), "Unregistered recipe.");
        Check(TransmissionPolicy.IsRecipe(new[] { "RoverGearsTransmission1", "Aluminium" }, true),
            "The replacement chip consumes the original and one aluminium.");
        Check(!TransmissionPolicy.IsRecipe(new[] { "VehicleSpeed4", "Aluminium" }, true),
            "The replacement recipe does not consume the speed upgrade.");

        Check(TransmissionPolicy.TryCompensation(300, 400, out var vanilla) && Math.Abs(vanilla - 0.8f) < 0.0001f,
            "T3 and T4 native bonuses yield 80 percent compensation.");
        Check(TransmissionPolicy.TryCompensation(110, 250, out var adjusted) && Math.Abs(350f * adjusted - 210f) < 0.001f,
            "Modified bonuses preserve the T3 absolute speed.");
        Check(!TransmissionPolicy.TryCompensation(-1, 400, out var invalid) && invalid == 1f,
            "Negative bonus disables compensation and keeps the fallback multiplier at one.");
        Check(!TransmissionPolicy.TryCompensation(400, 300, out _), "A lower T4 bonus disables five-speed mode.");
        Check(!TransmissionPolicy.TryCompensation(400, 400, out _), "An unchanged T4 bonus disables five-speed mode.");
        Console.WriteLine($"{checks} transmission policy checks passed");
    }
}
