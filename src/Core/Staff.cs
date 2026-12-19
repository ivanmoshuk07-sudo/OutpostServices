using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// One squad of a building's staff: a role, its SQUAD_TEMPLATE (KenshiShop's; the template decides the members) and the AI package KenshiShop's
/// RoleAI gave the role (trader 10000/10001, guard 10002, chief 10003, undertaker 12001); null keeps the template's.
/// <para><paramref name="MaxMembers"/> caps the squad (Meitou's SpawnPlatoon maxMembers); <paramref name="GuardFloor"/> gives the squad's home only the
/// guard posts of that floor and no other spots, so each guard keeps to his floor as KenshiShop's PostDuty did (author 18.12: guards were not
/// split by floor in one squad).</para>
/// </summary>
public sealed record StaffSquad(string Role, string Template, string? Package = null, int MaxMembers = 0, int? GuardFloor = null);

/// <summary>
/// The staff of the mod's buildings, NPC squads of the mod's faction as in KenshiShop (author 17-18.12: no squads of the player's faction).
/// Meitou's only way to add an NPC squad is <see cref="PopulationSystem.SpawnPlatoon(World, int, string, int, Vector2, float, float, long, int)"/>,
/// which needs a home town site, so the nearest town site with a faction is given (logged). Each platoon is tagged "site|role" under the mod's id,
/// saved with it, and found again after a load, so a building gets each role once.
/// Logging is light (author 18.12): spawns, finds and failures; a squad's change between near / away / unloaded; one summary line per squad each
/// game hour.
/// </summary>
public sealed class Staff
{
    const float SpawnMin = 3f, SpawnMax = 12f, NearDistance = 150f;
    // KenshiShop Supplies.lua: each staff member keeps a first aid kit (item function 1) and a robotics repair kit (12). Meitou's medic finder
    // treats nobody without a kit of the patient's kind (FirstAidSystem.Finder: pass 1 needs organic || robotic kit held), so with the kits used up
    // the staff stops healing; the mod gives a new one when one is missing, as KenshiShop did.
    static readonly (int Function, string Record, string Label)[] Kits =
        [(1, "1359-gamedata.base", "first_aid"), (12, "18020-gamedata.base", "robotics_repair")];
    const int KitQuality = 50;
    const double KitRetryHours = 0.5;
    readonly Dictionary<(int Slot, int Function), double> _kitAsked = [];

    readonly string _modId;
    readonly PopulationSystem _population;
    readonly Action<SimCommand> _enqueue;
    readonly Func<long> _tick;
    readonly Dictionary<int, string> _state = [];
    readonly HashSet<string> _checked = new(StringComparer.Ordinal);
    readonly Dictionary<int, (string Site, BuildingEntry Entry, StaffSquad Squad)> _known = [];
    readonly Dictionary<string, StaffHome.Built> _homes = new(StringComparer.Ordinal);
    readonly HashSet<int> _held = [];
    readonly HashSet<int> _packaged = [];
    readonly Dictionary<int, TownBuilding> _homed = [];
    readonly Dictionary<int, int> _posts = [];
    int _lastHour = -1;

    public Staff(string modId, PopulationSystem population, Action<SimCommand> enqueue, Func<long> tick)
    {
        _modId = modId;
        _population = population;
        _enqueue = enqueue;
        _tick = tick;
    }

    /// <summary>Gives the building each staff role it lacks (spawned once; a role whose tagged platoon exists is only noted).</summary>
    public void Ensure(World world, BuildSite site, BuildingEntry entry, int npcFaction, string reason)
    {
        foreach (var squad in entry.Module.Staff)
        {
            string tag = site.Id + "|" + squad.Role;
            if (world.Platoons.FindByTag(_modId, tag) is { } existing)
            {
                if (_checked.Add(tag))
                    OsLog.Info("STAFF_FOUND", $"building={entry.Module.Name} site={site.Id} role={squad.Role} platoon={existing.Id}"
                        + $" template={existing.TemplateId} faction={existing.Faction} reason={reason}");
                Keep(world, existing.Id, site, entry, squad);
                continue;
            }

            var around = new Vector2(site.Position.X, site.Position.Z);
            var (home, homeName, homeDistance) = NearestTown(around);
            if (home < 0)
            {
                OsLog.Error("STAFF_SPAWN_FAIL", $"building={entry.Module.Name} role={squad.Role} reason=no-town-site");
                continue;
            }

            int id = squad.MaxMembers > 0
                ? _population.SpawnPlatoon(world, npcFaction, squad.Template, home, around, SpawnMin, SpawnMax, 0, squad.MaxMembers)
                : _population.SpawnPlatoon(world, npcFaction, squad.Template, home, around, SpawnMin, SpawnMax);
            if (id < 0 || world.Platoons.Find(id) is not { } platoon)
            {
                OsLog.Error("STAFF_SPAWN_FAIL", $"building={entry.Module.Name} site={site.Id} role={squad.Role} template={squad.Template}"
                    + $" home={home} ({homeName}) result={id}");
                continue;
            }

            platoon.ModTags[_modId] = tag;
            _checked.Add(tag);
            OsLog.Info("STAFF_SPAWN", $"building={entry.Module.Name} site={site.Id} role={squad.Role} template={squad.Template}"
                + $" platoon={id} faction={platoon.Faction} home_site={home} ({homeName}, {homeDistance:F0} away)"
                + $" package={platoon.Package ?? "-"} at={platoon.Position.X:F0},{platoon.Position.Y:F0} reason={reason}");
            Keep(world, id, site, entry, squad);
        }
    }

    /// <summary>
    /// Notes the platoon as staff of the building and holds it in the mod's name (Meitou: no more trips between towns, so it does not leave for
    /// the home town it had to be given; loaded, its members still run their package). Once per session per platoon.
    /// </summary>
    void Keep(World world, int platoon, BuildSite site, BuildingEntry entry, StaffSquad squad)
    {
        _known[platoon] = (site.Id, entry, squad);
        if (!_held.Add(platoon)) return;

        bool held = PopulationSystem.HoldPlatoon(world, platoon, _modId, true);
        OsLog.Info("STAFF_HOLD", $"building={entry.Module.Name} role={squad.Role} platoon={platoon} held={held}"
            + (held ? "" : " (refused: already held by another mod, or a town's/campaign's platoon)"));
    }

    /// <summary>
    /// Gives each known staff squad its home (the building as a town building, <see cref="StaffHome"/>) and its package once it is in the world:
    /// the home on the platoon away from the world and on the squad and its AI board; the package by Meitou's <c>SetSquadPackages</c> (taken by
    /// NPC squads, saved with them). Home again after a load (Meitou saves no home for a mod's platoon). Logged once per squad.
    /// </summary>
    void Settle(World world, Platoon platoon)
    {
        if (!_known.TryGetValue(platoon.Id, out var known) || world.Buildings.Find(known.Site) is not { } site) return;

        // A floor guard keeps to one post and moves to the next post of his floor every 30 game minutes (KenshiShop PostDuty's rotation).
        int? post = null;
        if (known.Squad.GuardFloor is { } guardFloor && StaffHome.GuardPosts(known.Entry, guardFloor) is > 0 and var posts)
            post = (int)(Math.Floor(world.GameHours * 2) % posts);
        _posts[platoon.Id] = post ?? -1;
        string homeKey = known.Site + "|" + (known.Squad.GuardFloor?.ToString() ?? "all") + "|" + (post?.ToString() ?? "-");
        bool firstOfKind = !_homes.Keys.Any(k => k.StartsWith(known.Site + "|" + (known.Squad.GuardFloor?.ToString() ?? "all") + "|", StringComparison.Ordinal));
        if (!_homes.TryGetValue(homeKey, out var built))
        {
            built = StaffHome.Build(world, _population.Data, site, known.Entry, known.Squad.GuardFloor, post);
            _homes[homeKey] = built;
            if (firstOfKind)
            OsLog.Info("STAFF_HOME_BUILT", $"building={known.Entry.Module.Name} site={known.Site} for={(known.Squad.GuardFloor is { } gf ? "guard floor " + gf : "all")} shop={known.Entry.Module.IsShop}"
                + $" bar={known.Entry.Module.IsBar} shopkeeper_nodes={built.Shopkeeper} general_nodes={built.General}"
                + $" guard_nodes={built.Guard} beds={built.Beds} (sleeps={known.Entry.Module.StaffSleeps}) furniture_spots={built.Furniture}");
        }

        var home = built.Home;
        if (platoon.Stored is { } stored && !ReferenceEquals(stored.HomeBuilding, home)) stored.HomeBuilding = home;
        if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad) return;

        if (!ReferenceEquals(squad.HomeBuilding, home) || squad.Ai is { } b && !ReferenceEquals(b.OwnHome, home))
        {
            squad.HomeBuilding = home;
            if (squad.Ai is { } board)
            {
                board.OwnHome = home;
                board.Home = home;
            }

            // Logged when a squad first gets a home this session; the guards' post changes every 30 minutes show only in the hourly line.
            if (!_homed.ContainsKey(squad.Id))
            {
                _homed[squad.Id] = home;
                OsLog.Info("STAFF_HOME", $"building={known.Entry.Module.Name} role={known.Squad.Role} platoon={platoon.Id} squad={squad.Id}"
                    + $" board={(squad.Ai is null ? "later" : "set")} town={squad.Town}");
            }
        }

        Supply(world, squad, known);

        if (known.Squad.Package is { } package && _packaged.Add(squad.Id))
        {
            // One package (test8's second slot with 7604 was wrong: Meitou takes the highest slot at once and stays on it, docs/modding.md).
            _enqueue(new SetSquadPackages(squad.Id, [new SquadPackage(0, package)]) { Tick = _tick() });
            OsLog.Info("STAFF_PACKAGE", $"building={known.Entry.Module.Name} role={known.Squad.Role} squad={squad.Id} package={package}"
                + $" was={platoon.Package ?? "-"}");
        }
    }

    /// <summary>Gives each living member a first aid and a robotics repair kit when it has none (ScriptGiveItems); asked again after half a game hour.</summary>
    void Supply(World world, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || !world.Characters.Next[slot].Alive) continue;
            if (world.Characters.Cold(slot) is not { Inventory: { } inventory }) continue;

            foreach (var (function, record, label) in Kits)
            {
                bool has = inventory.Searched(false).Any(i => i.Type == Meitou.Data.Fcs.FcsRecordType.Item && i.ItemFunction == function);
                if (has || _kitAsked.TryGetValue((slot, function), out double at) && world.GameHours - at < KitRetryHours) continue;

                _kitAsked[(slot, function)] = world.GameHours;
                _enqueue(new Meitou.Simulation.Scripting.ScriptGiveItems(member, record, 1, KitQuality) { Tick = _tick() });
                OsLog.Info("STAFF_KIT", $"building={known.Entry.Module.Name} role={known.Squad.Role} squad={squad.Id} slot={slot} gave={label} ({record})");
            }
        }
    }

    /// <summary>Notes where the staff is: a change of near / away / unloaded, and a summary each game hour.</summary>
    public void Watch(World world)
    {
        int hour = (int)Math.Floor(world.GameHours);
        bool summary = hour != _lastHour;
        _lastHour = hour;
        foreach (var platoon in world.Platoons.All)
        {
            if (!platoon.ModTags.TryGetValue(_modId, out var tag)) continue;

            string siteId = tag.Split('|')[0];
            if (world.Buildings.Find(siteId) is not { } site) continue;

            Settle(world, platoon);

            var (state, distance, members, alive) = Where(world, platoon, site);
            if (!_state.TryGetValue(platoon.Id, out var before) || before != state)
            {
                _state[platoon.Id] = state;
                OsLog.Info("STAFF_STATE", $"tag={tag} platoon={platoon.Id} {before ?? "new"}->{state} distance={distance:F0}"
                    + $" members={alive}/{members} package={platoon.Package ?? "-"}");
            }
            else if (summary)
            {
                OsLog.Info("STAFF_HOUR", $"tag={tag} platoon={platoon.Id} state={state} distance={distance:F0} members={alive}/{members}"
                    + $" post={(_posts.TryGetValue(platoon.Id, out var pi) && pi >= 0 ? (pi + 1).ToString() : "-")} hour={hour}");
            }
        }
    }

    /// <summary>Near the building, away from it, or unloaded (then the platoon's own position); distance of the nearest living member.</summary>
    static (string State, float Distance, int Members, int Alive) Where(World world, Platoon platoon, BuildSite site)
    {
        var at = new Vector2(site.Position.X, site.Position.Z);
        if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad)
            return ("unloaded", Vector2.Distance(platoon.Position, at), 0, 0);

        float best = float.MaxValue;
        int alive = 0;
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || !world.Characters.Next[slot].Alive) continue;
            alive++;
            var p = world.Characters.Next[slot].Position;
            best = Math.Min(best, Vector2.Distance(new Vector2(p.X, p.Z), at));
        }

        if (alive == 0) return ("dead", 0, squad.Members.Count, 0);
        return (best <= NearDistance ? "near" : "away", best, squad.Members.Count, alive);
    }

    (int Site, string Name, float Distance) NearestTown(Vector2 at)
    {
        var data = _population.Data;
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < data.Sites.Count; i++)
        {
            if (data.FactionOfSite(i) < 0) continue;
            var p = data.Sites[i].Position;
            float d = Vector2.Distance(new Vector2(p.X, p.Z), at);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }

        return best < 0 ? (-1, "", 0) : (best, data.Sites[best].Town.Name, bestDistance);
    }
}
