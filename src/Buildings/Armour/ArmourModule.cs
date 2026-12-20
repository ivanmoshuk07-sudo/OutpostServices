using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Armour shop, L-House (KenshiShop 102): 61 pieces, all NPC.</summary>
public sealed class ArmourModule : IBuildingModule
{
    public string Name => "Armour";
    public string Record => "102-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => false;
    public bool IsShop => true;
    public bool IsBar => false;
    public bool StaffSleeps => true;
    /// <summary>test43: the trader (KenshiShop 305) 6-23, asleep 23-6; one guard per floor (7802), as the bar.</summary>
    public IReadOnlyList<StaffSquad> Staff { get; } =
        [
            new("trader", "305-KenshiShop.mod", StaffPackages.DayTraderPackage),
            new("guard1", "7802-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 0),
            new("guard2", "7802-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 1),
        ];
}
