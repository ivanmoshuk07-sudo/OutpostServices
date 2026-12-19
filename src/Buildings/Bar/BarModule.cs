using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Bar (KenshiShop 100): 98 pieces; seats and beds 50/50 player/NPC.</summary>
public sealed class BarModule : IBuildingModule
{
    public string Name => "Bar";
    public string Record => "100-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => true;
    public bool IsShop => true;
    public bool IsBar => true;
    public bool StaffSleeps => false;
    public IReadOnlyList<StaffSquad> Staff { get; } =
        [
            new("trader", "300-KenshiShop.mod", StaffPackages.TraderPackage),
            // One guard per floor, as KenshiShop's PostDuty ("KS: Охрана (1/2 этаж)").
            new("guard1", "7800-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 0),
            new("guard2", "7800-KenshiShop.mod", StaffPackages.GuardPackage, MaxMembers: 1, GuardFloor: 1),
        ];
}
