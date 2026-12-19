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
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
