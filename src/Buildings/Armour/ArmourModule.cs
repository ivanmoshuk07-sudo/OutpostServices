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
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
