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

int transmissionChecks = 0;
void Check(bool pass, string name)
{
    if (!pass) throw new Exception(name);
    transmissionChecks++;
}

foreach (bool required in new[] { true, false })
foreach (bool chip in new[] { true, false })
foreach (string speed in new[] { null, "VehicleSpeed1", "VehicleSpeed2", "VehicleSpeed3", "VehicleSpeed4", "VehicleSpeed30", "vehiclespeed3" })
{
    var fitted = TransmissionPolicy.Classify(chip ? TransmissionPolicy.ChipId : null) | TransmissionPolicy.Classify(speed);
    bool ready = chip && (speed == "VehicleSpeed3" || speed == "VehicleSpeed4");
    Check(TransmissionPolicy.CanShift(required, fitted) == (!required || ready), $"Requirement={required} chip={chip} speed={speed}");
    Check((TransmissionPolicy.Missing(fitted) == "") == ready, "Missing equipment status agrees with gate");
}

Check(TransmissionPolicy.IsChip("RoverGearsTransmission1"), "Stable item ID");
Check(!TransmissionPolicy.IsChip("VehicleSpeed1"), "Stock speed equipment does not enable gears");
Check(!TransmissionPolicy.IsChip(null), "Empty inventory item does not enable gears");
Check(!TransmissionPolicy.IsChip("rovergearstransmission1"), "Group ID is matched exactly");
Check(TransmissionPolicy.IsRecipe(new[] { "Silicon", "Magnesium", "Aluminium" }), "Vehicle station recipe");
Check(!TransmissionPolicy.IsRecipe(new[] { "Silicon", "Silicon", "Aluminium" }), "Missing magnesium");
Check(!TransmissionPolicy.IsRecipe(new[] { "Silicon", "Magnesium" }), "Missing aluminium");
Check(!TransmissionPolicy.IsRecipe(null), "Unregistered recipe");
Console.WriteLine($"{transmissionChecks} transmission policy checks passed");
