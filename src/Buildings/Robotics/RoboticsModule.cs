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
    public bool StaffSleeps => true;
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
