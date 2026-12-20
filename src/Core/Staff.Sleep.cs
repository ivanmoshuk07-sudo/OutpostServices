using Meitou.Data.World;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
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

    /// <summary>
    /// test48 (log 20.12 13:01: the weapons, armour and engineering traders walked 6 km off on 3105 and unloaded): the bed goal takes a "spare"
    /// bed first (AiSystem.SpareBed), before the claimed one, when the home building has none under its own key (HomeBedClaims.HasBeds; our beds
    /// are under each bed's site). For an NPC squad with a town that is FixtureRegistry.FindBedNpc's nearest free bed of squad.Town: the far
    /// spawn town (273). The bed filter (IBedFilter, docs/modding.md "Bed search") therefore lets each sleeping staff member take only its
    /// claimed bed and refuses every other; "" when it has none (then no bed goal). Replaced whole, never changed in place: the filter reads it
    /// on any thread. Logged on change: OS_STAFF_BEDFILTER.
    /// </summary>
    volatile Dictionary<CharacterId, string> _bedOnly = [];

    /// <summary>test48: the bed filter's answer for a sleeping staff member (its claimed bed only); null for anyone else (the game's answer stands).</summary>
    internal bool? BedVerdict(CharacterId sleeper, string bed) =>
        _bedOnly.TryGetValue(sleeper, out var only) ? string.Equals(only, bed, StringComparison.Ordinal) : null;

    void FilterBeds(World world, Squad squad, Blackboard board, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        var map = _bedOnly;
        Dictionary<CharacterId, string>? next = null;
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot)) continue;
            string only = board.BedClaims.TryGetValue(slot, out var claim) ? claim : "";
            bool known2 = map.TryGetValue(member, out var was);
            if (known2 && was == only) continue;
            next ??= new Dictionary<CharacterId, string>(map);
            next[member] = only;
            OsLog.Info("STAFF_BEDFILTER", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} only={(only.Length == 0 ? "-" : only)}"
                + $" was={(known2 ? (was!.Length == 0 ? "-" : was) : "new")}");
        }

        if (next is not null) _bedOnly = next;
    }
    readonly Dictionary<CharacterId, string> _nightLogged = [];
    static readonly System.Reflection.MethodInfo? HouseLocked =
        typeof(Meitou.Simulation.Locks.LockSystem).GetMethod("HouseLocked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    /// <summary>
    /// test46 diagnostics (author 20.12: no sleep; only the engineering trader locks his doors): at night (23-6) each sleeping member's state, when
    /// it changes or once a game hour: goal, held state, the bed claim (ours or the engine's), whether the engine left it awake (BedAwake), home
    /// set and reachable, hours since a bed, and the house-locked flag of its home (LockSystem.HouseLocked, read through reflection). OS_STAFF_NIGHT.
    /// </summary>
    void NightLog(World world, BuildSite site, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        int hour = world.Hour;
        if (hour is < 23 and >= 6 || squad.Ai is not { } board) return;
        var locks = world.SystemOf<Meitou.Simulation.Locks.LockSystem>();
        string house = locks is null || HouseLocked is null || board.Home is null ? "?" : HouseLocked.Invoke(locks, [board.Home.Key])?.ToString() ?? "?";
        // test47: the building's doors at night (the floor-0 guard locks them): count, locked, open, owners.
        var doors = world.Fixtures.OfBuilding(site.Id).Where(f => f.Kind == FixtureKind.Door).ToList();
        house += $" doors={doors.Count} locked={doors.Count(d => d.Lock?.Locked == true)} open={doors.Count(d => d.Motion is DoorMotion.Open or DoorMotion.Opening)}"
            + $" door_owners={string.Join(',', doors.Select(d => d.Owner).Distinct())}";
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || world.Characters.Cold(slot) is not { Ai: { } mind } cold) continue;
            string claim = board.BedClaims.TryGetValue(slot, out var c) ? c : "-";
            bool free = claim != "-" && world.Fixtures.Find(claim) is { } bed && FixtureRegistry.IsFree(world.Characters, bed);
            string state = $"goal={mind.Goal?.Task.Type.ToString() ?? "none"} in={cold.InSomething} claim={claim} claim_free={free}"
                + $" awake={board.BedAwake.Contains(slot)} home={(board.Home is null ? "-" : board.Home.Key)} unreachable={mind.HomeUnreachable}"
                + $" house_locked={house}";
            string key = state + "|" + (int)Math.Floor(world.GameHours);
            if (_nightLogged.TryGetValue(member, out var was) && was == key) continue;
            _nightLogged[member] = key;
            // test48: where it walks: its distance to the AI's walk target, that target's distance to the claimed bed, its own to the building.
            var at = world.Characters.Next[slot].Position;
            string walk = mind.Target is { } t ? Flat(at, t).ToString("F0") : "-";
            string toBed = mind.Target is { } t2 && claim != "-" && world.Fixtures.Find(claim) is { } cb ? Flat(t2, cb.Position).ToString("F0") : "-";
            OsLog.Info("STAFF_NIGHT", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} hour={hour} {state}"
                + $" since_bed_h={world.GameHours - cold.BedUsedHours:F1} walk_left={walk} target_to_bed={toBed} from_building={Flat(at, site.Position):F0}");
        }
    }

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

        FilterBeds(world, squad, board, known);
    }

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
