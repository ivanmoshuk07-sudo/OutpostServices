using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Crematorium (KenshiShop 106): no furniture of the mod.</summary>
public sealed class CrematoriumModule : IBuildingModule
{
    public string Name => "Crematorium";
    public string Record => "106-KenshiShop.mod";
    public bool HasFurniture => false;
    public bool SplitSeating => false;
    public bool IsShop => false;
    public bool IsBar => false;
    public bool StaffSleeps => true;
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
