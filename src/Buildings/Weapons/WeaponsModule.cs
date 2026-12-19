using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Weapon shop, L-House (KenshiShop 103): 68 pieces, all NPC.</summary>
public sealed class WeaponsModule : IBuildingModule
{
    public string Name => "Weapons";
    public string Record => "103-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => false;
    public bool IsShop => true;
    public bool IsBar => false;
    public bool StaffSleeps => true;
    public IReadOnlyList<StaffSquad> Staff { get; } = [];
}
