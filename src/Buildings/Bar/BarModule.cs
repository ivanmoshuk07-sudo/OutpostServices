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
        [new("trader", "300-KenshiShop.mod", "10000-KenshiShop.mod"), new("guard", "7800-KenshiShop.mod", "10002-KenshiShop.mod")];
}
