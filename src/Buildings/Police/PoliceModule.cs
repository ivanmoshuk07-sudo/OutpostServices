using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Police watchtower (KenshiShop 105): 61 pieces, all NPC.</summary>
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
}
