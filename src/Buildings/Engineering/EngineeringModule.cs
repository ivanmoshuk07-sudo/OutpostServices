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
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
