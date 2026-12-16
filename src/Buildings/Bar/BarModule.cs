using OutpostServices.Core;

namespace OutpostServices.Buildings;

/// <summary>Bar (KenshiShop 100): 98 pieces; seats and beds 50/50 player/NPC.</summary>
public sealed class BarModule : IBuildingModule
{
    public string Name => "Bar";
    public string Record => "100-KenshiShop.mod";
    public bool HasFurniture => true;
    public bool SplitSeating => true;
}
