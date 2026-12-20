using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Engineering shop (KenshiShop 101): 44 pieces, all NPC.</summary>
public sealed class EngineeringModule : IBuildingModule
{
    public string Name => "Engineering";
    public string Record => "101-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => false;
    public bool IsShop => true;
    public bool IsBar => false;
    public bool StaffSleeps => true;
    /// <summary>test43: the trader (KenshiShop 303) 6-23, asleep 23-6; one guard per floor (floor 0 opens 6-23 and locks 23-6 the doors, test47) (7801), as the bar.</summary>
    public IReadOnlyList<StaffSquad> Staff { get; } =
        [
            new("trader", "303-KenshiShop.mod", StaffPackages.DayTraderPackage),
            new("guard1", "7801-KenshiShop.mod", StaffPackages.DoorGuardPackage, MaxMembers: 1, GuardFloor: 0),
            new("guard2", "7801-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 1),
        ];
}
