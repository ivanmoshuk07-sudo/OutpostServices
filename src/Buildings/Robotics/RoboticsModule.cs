using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Robotics shop (KenshiShop 104): 17 pieces, all NPC.</summary>
public sealed class RoboticsModule : IBuildingModule
{
    public string Name => "Robotics";
    public string Record => "104-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => false;
    public bool IsShop => true;
    public bool IsBar => false;
    public bool StaffSleeps => false;

    /// <summary>test43: the skeleton trader (KenshiShop 309, one), 24 hours as the bar's; his list is Black Desert City's robotics shop's (rebirth 95829).</summary>
    public IReadOnlyList<StaffSquad> Staff { get; } = [new("trader", "309-KenshiShop.mod", StaffPackages.TraderPackage)];
}
