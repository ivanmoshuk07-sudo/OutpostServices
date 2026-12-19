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
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
