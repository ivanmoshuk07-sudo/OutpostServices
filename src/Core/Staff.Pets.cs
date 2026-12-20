using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;

namespace OutpostServices.Core;

/// <summary>
/// test39: the buildings' pets (KenshiShop Services Config.pets, Dialogue, BimDuty; author 19.12: immortal like the staff, spawned by the
/// building, on the leash, Bim and Mars together). One per building for 100 cat: the chief's dog Bim (11702) and the bartender's cat Mars (11802).
/// <list type="bullet">
/// <item>The purchase line is offered while the building has no pet (code 1805); its "yes" needs 100 cat, takes them and spawns the pet (code 1806).</item>
/// <item>Mars runs his package 11803 (walks the town day and night).</item>
/// <item>Bim runs 11703 (protect the squad and allies, 6-23 follow the squad mission's target, 23-6 walk the town); KenshiShop bound the chief as
/// that target in Lua (bindChief), Meitou's StartContract does it (docs: "the contract's mission target"): the package as a contract aimed at
/// the chief, again when the target is lost (a load, the chief remade).</item>
/// </list>
/// Logged: OS_PET_*.
/// </summary>
public sealed partial class Staff
{
    // test50: our package (11703's goals, the patrol once 23-6); a dog still on 11703 gets the new contract on its next settle.
    const string DogContract = StaffPackages.DogPackage;
    const float ContractHours = 24 * 365 * 10;
    const int ContractRetryTicks = 900;   // 30 s
    readonly Dictionary<int, long> _contractAsked = [];

    static bool IsPet(StaffSquad squad) => squad.Role is "dog" or "cat";

    /// <summary>The pet the NPC of the conversation's building can sell now (null: not the mod's staff, no pet here, or it has one). Reads only.</summary>
    public (BuildSite Site, BuildingEntry Entry, StaffSquad Pet, int Faction)? PetOffer(World world, CharacterId who)
    {
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { SquadId: >= 0 } cold) return null;
        if (world.Squads.Find(cold.SquadId) is not { PlatoonId: >= 0 } squad || !_known.TryGetValue(squad.PlatoonId, out var known)) return null;
        if (IsPet(known.Squad) || known.Entry.Module.Pets.Count == 0 || world.Buildings.Find(known.Site) is not { } site) return null;
        if (world.Platoons.Find(squad.PlatoonId) is not { } platoon) return null;

        foreach (var pet in known.Entry.Module.Pets)
            if (world.Platoons.FindByTag(_modId, site.Id + "|" + pet.Role) is null) return (site, known.Entry, pet, platoon.Faction);
        return null;
    }

    /// <summary>The purchase the dialogue paid for: spawns the building's pet. OS_PET_BUY.</summary>
    public void BuyPet(World world, CharacterId speaker)
    {
        if (PetOffer(world, speaker) is not { } offer)
        {
            OsLog.Error("PET_BUY", $"speaker={speaker} reason=no-pet-to-sell");
            return;
        }

        int id = Spawn(world, offer.Site, offer.Entry, offer.Pet, offer.Faction, "pet");
        OsLog.Info("PET_BUY", $"building={offer.Entry.Module.Name} site={offer.Site.Id} role={offer.Pet.Role} template={offer.Pet.Template} platoon={id}");
    }

    /// <summary>
    /// Bim's contract: package 11703 aimed at the chief (its follow row targets the squad mission). Asked again, at most every 30 s, while the
    /// board runs another contract or another target. OS_PET_CONTRACT.
    /// </summary>
    void FollowChief(World world, BuildSite site, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        if (squad.Ai is not { } board) return;
        var chief = Chief(world, site);
        bool right = board.Contract?.Id == DogContract && !chief.IsNone && board.MissionTarget == chief;
        if (right || chief.IsNone) return;
        if (_contractAsked.TryGetValue(squad.Id, out long at) && world.Tick - at < ContractRetryTicks) return;

        _contractAsked[squad.Id] = world.Tick;
        _enqueue(new StartContract(squad.Id, DogContract, ContractHours, chief) { Tick = _tick() });
        OsLog.Info("PET_CONTRACT", $"building={known.Entry.Module.Name} role={known.Squad.Role} squad={squad.Id} package={DogContract}"
            + $" target={chief} was_contract={board.Contract?.Id ?? "-"} was_target={board.MissionTarget}");
    }

    /// <summary>The police chief of the building: his squad's living leader, else its first living member; none when not loaded.</summary>
    CharacterId Chief(World world, BuildSite site)
    {
        if (world.Platoons.FindByTag(_modId, site.Id + "|chief") is not { SquadId: >= 0 } platoon
            || world.Squads.Find(platoon.SquadId) is not { } squad) return CharacterId.None;
        if (world.Characters.IsAlive(squad.Leader)) return squad.Leader;
        foreach (var m in squad.Members)
            if (world.Characters.IsAlive(m)) return m;
        return CharacterId.None;
    }
}
