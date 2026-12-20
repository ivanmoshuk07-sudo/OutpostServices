using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;

namespace OutpostServices.Core;

/// <summary>
/// test45 (author 20.12: the shop traders did not sleep): Meitou's bed goal (239 "Go home go to bed - secure") is wanted only with a bed
/// (AiSystem.HasBed). A vanilla NPC's home beds are fixtures under its town building's key (HomeBedClaims.Of: OfBuilding(home.Key)); a player
/// building's beds are fixtures under each bed's own site ("&lt;bed&gt;@bed0"), so our home has none, and the player-only fallback
/// (SquadAutonomy.HomeBed) does not serve NPCs. The mod therefore claims a bed of the building for each sleeping member (Blackboard.BedClaims):
/// HomeBedClaims keeps a claimed bed while it is free and the member may sleep (ClaimKept), and the bed goal then targets it. A member's bed is
/// the n-th free BF_BED of the building owned by the staff's faction (member order); a claim the engine holds (a bed lain in) is left. Logged on
/// change: OS_STAFF_BED.
/// </summary>
public sealed partial class Staff
{
    readonly Dictionary<CharacterId, string> _bedLogged = [];

    void ClaimBeds(World world, BuildSite site, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        if (squad.Ai is not { } board || squad.Members.Count == 0 || !world.Characters.TryResolveNext(squad.Members[0], out int first)
            || world.Characters.Cold(first) is not { } lead) return;
        int faction = lead.Faction;
        var beds = new List<Fixture>();
        foreach (var child in world.Buildings.All)
        {
            if (!string.Equals(child.Parent, site.Id, StringComparison.Ordinal) || !child.Complete || child.Destroyed) continue;
            if (world.Fixtures.Find(child.Id + "@bed0") is not { Kind: FixtureKind.Bed } bed || bed.Bed.Function == TownBuildings.SkeletonBedFunction) continue;
            if (child.Owner != faction) continue;   // the staff's own beds (OwnerPolicy), not the player's
            beds.Add(bed);
        }

        int index = 0;
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || !world.Characters.IsAlive(member)) continue;
            int mine = index++;
            if (board.BedClaims.ContainsKey(slot)) continue;   // the engine's own claim (a bed lain in, or kept)

            var free = beds.Where(b => FixtureRegistry.IsFree(world.Characters, b) && !board.BedClaims.ContainsValue(b.Id)).ToList();
            if (free.Count == 0)
            {
                if (!_bedLogged.TryGetValue(member, out var was) || was != "-")
                {
                    _bedLogged[member] = "-";
                    OsLog.Info("STAFF_BED", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} bed=- beds={beds.Count} reason=none-free");
                }

                continue;
            }

            var pick = free[Math.Min(mine, free.Count - 1)];
            board.BedClaims[slot] = pick.Id;
            if (!_bedLogged.TryGetValue(member, out var last) || last != pick.Id)
            {
                _bedLogged[member] = pick.Id;
                OsLog.Info("STAFF_BED", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} bed={pick.Id} owner={pick.Owner}"
                    + $" beds={beds.Count} free={free.Count} hour={world.Hour}");
            }
        }
    }
}
