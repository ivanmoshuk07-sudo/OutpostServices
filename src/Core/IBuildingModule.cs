namespace OutpostServices.Core;

/// <summary>
/// One building of the mod. A module only describes its own building; the shared work (finding finished buildings, placing furniture,
/// ownership, logging) is in Core. Core calls every module on its own inside try/catch, so a fault in one building switches off only
/// that building (OS_MODULE_FAIL) and the others keep working.
/// </summary>
public interface IBuildingModule
{
    /// <summary>Short name for logs and the data folder (buildings/&lt;Name&gt;/).</summary>
    string Name { get; }

    /// <summary>The BUILDING record (KenshiShop.mod string id, kept so saves and research keep working).</summary>
    string Record { get; }

    /// <summary>Whether the building has furniture to place (the crematorium has none).</summary>
    bool HasFurniture { get; }

    /// <summary>
    /// Whether seats and beds are shared 50/50 between the player and the NPC faction (bar and waystation, as in KenshiShop);
    /// otherwise every piece belongs to the NPC faction.
    /// </summary>
    bool SplitSeating { get; }

    /// <summary>The building's staff squads (NPC of the mod's faction); empty for none. 0.1.01-test4: only the bar.</summary>
    IReadOnlyList<StaffSquad> Staff { get; }

    /// <summary>
    /// Squads the player hires through the staff's dialogue (test26: the police chief's "additional squad", KenshiShop Services), in hiring order;
    /// spawned only by the hire, then kept like the staff. Empty for none.
    /// </summary>
    IReadOnlyList<StaffSquad> Hired => [];

    /// <summary>
    /// test39 (KenshiShop pets, author 19.12): the building's pet the player buys through its staff's dialogue for 100 cat (the police chief's
    /// dog Bim, the bartender's cat Mars), one per building; spawned only by the purchase, then kept like the staff (immortal, leash, leaves).
    /// </summary>
    IReadOnlyList<StaffSquad> Pets => [];

    /// <summary>The home's flags for its staff (Meitou's TownBuilding.IsShop / IsBar): a shop or a bar for the AI.</summary>
    bool IsShop { get; }

    bool IsBar { get; }

    /// <summary>Whether the staff sleeps in the building's beds; false for 24-hour staff (the bar and the waystation: author 18.12, bar NPC do not sleep).</summary>
    bool StaffSleeps { get; }
}
