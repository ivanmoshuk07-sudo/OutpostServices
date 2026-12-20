using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Police watchtower (KenshiShop 105): 65 pieces (KenshiShop 1.1.5-test12 interior, test27), all NPC.</summary>
public sealed class PoliceModule : IBuildingModule
{
    public string Name => "Police";
    public string Record => "105-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => false;
    public bool IsShop => false;
    public bool IsBar => false;
    public bool StaffSleeps => true;
    /// <summary>test22: the chief; test24: the patrol. Previously: the chief (KenshiShop 310, one), the guard posts of floor 0 by night and outside the door by day.</summary>
    public IReadOnlyList<StaffSquad> Staff { get; } =
    [
        new("chief", "310-KenshiShop.mod", StaffPackages.ChiefPackage, MaxMembers: 1, GuardFloor: 0, DayOutside: true),
        // test24: the patrol (KenshiShop 311, three), home the whole tower (its nodes, seats and beds).
        new("patrol", "311-KenshiShop.mod", StaffPackages.PatrolPackage),
    ];

    /// <summary>
    /// test26: the chief's hires, in order (KenshiShop: the first a night patrol, 11000; the second, as the author chose, a day patrol like the
    /// police one, on KenshiShop's hired tower guards' template 11500).
    /// </summary>
    public IReadOnlyList<StaffSquad> Hired { get; } =
    [
        new("hire1", "11000-KenshiShop.mod", StaffPackages.NightPatrolPackage),
        new("hire2", "11500-KenshiShop.mod", StaffPackages.PatrolPackage),
    ];

    /// <summary>test39: Bim (KenshiShop 11702, one dog): package 11703, run as a contract aimed at the chief (Staff.Pet: by day he follows him).</summary>
    public IReadOnlyList<StaffSquad> Pets { get; } = [new("dog", "11702-KenshiShop.mod", "11703-KenshiShop.mod", MaxMembers: 1)];
}
