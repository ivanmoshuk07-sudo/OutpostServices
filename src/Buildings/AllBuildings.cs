using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Every building module of the mod. Adding a building = a new folder under Buildings/ and one line here.</summary>
public static class AllBuildings
{
    public static IReadOnlyList<IBuildingModule> Modules { get; } =
    [
        new BarModule(), new EngineeringModule(), new ArmourModule(), new WeaponsModule(),
        new RoboticsModule(), new PoliceModule(), new CrematoriumModule(), new WaystationModule(),
    ];
}
