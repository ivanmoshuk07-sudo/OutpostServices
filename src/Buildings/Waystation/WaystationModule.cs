using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Waystation bar, L-House (KenshiShop 107): 107 pieces; seats and beds 50/50 like the bar.</summary>
public sealed class WaystationModule : IBuildingModule
{
    public string Name => "Waystation";
    public string Record => "107-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => true;
    public bool IsShop => true;
    public bool IsBar => true;
    public bool StaffSleeps => false;
    /// <summary>test43: as the bar: the trader (KenshiShop 313) 24 hours, one guard per floor (7804).</summary>
    public IReadOnlyList<StaffSquad> Staff { get; } =
        [
            new("trader", "313-KenshiShop.mod", StaffPackages.TraderPackage),
            new("guard1", "7804-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 0),
            new("guard2", "7804-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 1),
        ];
}
