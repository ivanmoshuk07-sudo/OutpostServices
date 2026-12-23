using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Factions;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// One squad of a building's staff: a role, its SQUAD_TEMPLATE (KenshiShop's; the template decides the members) and the AI package KenshiShop's
/// RoleAI gave the role (trader 10000/10001, guard 10002, chief 10003, undertaker 12001); null keeps the template's.
/// <para><paramref name="MaxMembers"/> caps the squad (Meitou's SpawnPlatoon maxMembers); <paramref name="GuardFloor"/> gives the squad's home only the
/// guard posts of that floor and no other spots, so each guard keeps to his floor as KenshiShop's PostDuty did (author 18.12: guards were not
/// split by floor in one squad).</para>
/// </summary>
/// <param name="DayOutside">test22 (KenshiShop police chief, PostDuty): from 6 to 23 the post is outside the building's door, from 23 to 6 one of
/// the floor's guard posts (the next each night); changed at the shift, not every 30 minutes.</param>
public sealed record StaffSquad(string Role, string Template, string? Package = null, int MaxMembers = 0, int? GuardFloor = null,
    bool DayOutside = false);

/// <summary>
/// The staff of the mod's buildings, NPC squads of the mod's faction as in KenshiShop (author 17-18.12: no squads of the player's faction).
/// Meitou's only way to add an NPC squad is <see cref="PopulationSystem.SpawnPlatoon(World, int, string, int, Vector2, float, float, long, int)"/>,
/// which needs a home town site, so the nearest town site with a faction is given (logged). Each platoon is tagged "site|role" under the mod's id,
/// saved with it, and found again after a load, so a building gets each role once.
/// Logging is light (author 18.12): spawns, finds and failures; a squad's change between near / away / unloaded; one summary line per squad each
/// game hour.
/// </summary>
public sealed partial class Staff
{
    const float SpawnMin = 3f, SpawnMax = 12f, NearDistance = 150f, DoorSpawnMin = 0f, DoorSpawnMax = 4f;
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
    // test15 (author 18.12): the medic finder drops a patient of another faction below a score of 0.1 (FirstAidSystem.Allies, StrangerMinScore),
    // so the staff stopped part-way on the player's characters; Meitou's first aid order (TreatOrder, seat 0 orders NPCs) bandages until nothing is
    // left or the kit is used up. A free staff member near a wounded, untreated player character gets one; asked again after TreatRetryHours.
    const float TreatReach = 100f;
    const double TreatRetryHours = 0.1;
    readonly Dictionary<int, double> _treatAsked = [];
    // test15 (author 18.12): a floor guard's post changes every 30 game minutes (KenshiShop PostDuty: nextAt = now + 30), now through the guard's
    // post claim (AiMind.HomeGuardPost, read by the post goal's walk; Meitou keeps a claim made this tick for the running goal and keeps a free
    // kept one at the next) instead of test7's home swap.
    readonly Dictionary<int, int> _rotated = [];
    readonly Dictionary<int, string> _waitGoal = [];

    /// <summary>The staff of the running world, for the dialogue codes (test26); set when the world's system is made.</summary>
    public static Staff? Current { get; private set; }

    /// <summary>test28: the staff's deaths and lost limbs are undone (StaffRevive).</summary>
    public StaffRevive Revive { get; }

    public Staff(string modId, PopulationSystem population, Action<SimCommand> enqueue, Func<long> tick)
    {
        Current = this;
        Revive = new StaffRevive(enqueue, tick);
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
            if (Found(world, site, entry, squad, reason)) continue;
            Spawn(world, site, entry, squad, npcFaction, reason);
        }

        // Hired squads (test26) are only kept here when they exist; the hire spawns them.
        foreach (var squad in entry.Module.Hired) Found(world, site, entry, squad, reason);
        foreach (var squad in entry.Module.Pets) Found(world, site, entry, squad, reason);
    }

    /// <summary>Notes and keeps the role's tagged platoon when it exists.</summary>
    bool Found(World world, BuildSite site, BuildingEntry entry, StaffSquad squad, string reason)
    {
        string tag = site.Id + "|" + squad.Role;
        if (world.Platoons.FindByTag(_modId, tag) is not { } existing) return false;
        if (_checked.Add(tag))
            OsLog.Info("STAFF_FOUND", $"building={entry.Module.Name} site={site.Id} role={squad.Role} platoon={existing.Id}"
                + $" template={existing.TemplateId} faction={existing.Faction} reason={reason}");
        Keep(world, existing.Id, site, entry, squad);
        return true;
    }

    /// <summary>Spawns one staff squad of the building, tags and keeps it; -1 when Meitou refused.</summary>
    int Spawn(World world, BuildSite site, BuildingEntry entry, StaffSquad squad, int npcFaction, string reason)
    {
        string tag = site.Id + "|" + squad.Role;
        var around = new Vector2(site.Position.X, site.Position.Z);
        var (home, homeName, homeDistance) = NearestTown(around);
        // test47 (author 20.12: the armour trader appeared on the roof): in front of the building's first door when it has one, else around it.
        var door = StaffHome.DoorPoint(world, site);
        float min = SpawnMin, max = SpawnMax;
        if (door is { } d)
        {
            around = new Vector2(d.X, d.Z);
            (min, max) = (DoorSpawnMin, DoorSpawnMax);
        }

        if (home < 0)
        {
            OsLog.Error("STAFF_SPAWN_FAIL", $"building={entry.Module.Name} role={squad.Role} reason=no-town-site");
            return -1;
        }

        int id = squad.MaxMembers > 0
            ? _population.SpawnPlatoon(world, npcFaction, squad.Template, home, around, min, max, 0, squad.MaxMembers)
            : _population.SpawnPlatoon(world, npcFaction, squad.Template, home, around, min, max);
        if (id < 0 || world.Platoons.Find(id) is not { } platoon)
        {
            OsLog.Error("STAFF_SPAWN_FAIL", $"building={entry.Module.Name} site={site.Id} role={squad.Role} template={squad.Template}"
                + $" home={home} ({homeName}) result={id}");
            return -1;
        }

        platoon.ModTags[_modId] = tag;
        _checked.Add(tag);
        OsLog.Info("STAFF_SPAWN", $"building={entry.Module.Name} site={site.Id} role={squad.Role} template={squad.Template}"
            + $" platoon={id} faction={platoon.Faction} home_site={home} ({homeName}, {homeDistance:F0} away)"
            + $" package={platoon.Package ?? "-"} at={platoon.Position.X:F0},{platoon.Position.Y:F0} spawn_at={(door is null ? "around" : "door")} reason={reason}");
        Keep(world, id, site, entry, squad);
        return id;
    }

    /// <summary>
    /// The staff member's building and its hire state (test26): how many of its hired squads exist and the 1-based number of the next one (0 when
    /// all are hired); null when the character is not the mod's staff or its building hires nobody. Reads only.
    /// </summary>
    public (BuildSite Site, BuildingEntry Entry, int Hired, int Next, int Faction)? HireState(World world, CharacterId who)
    {
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold || cold.SquadId < 0) return null;
        if (world.Squads.Find(cold.SquadId) is not { PlatoonId: >= 0 } squad || !_known.TryGetValue(squad.PlatoonId, out var known)) return null;
        if (known.Entry.Module.Hired.Count == 0 || world.Buildings.Find(known.Site) is not { } site) return null;
        if (world.Platoons.Find(squad.PlatoonId) is not { } platoon) return null;

        int hired = 0, next = 0;
        for (int i = 0; i < known.Entry.Module.Hired.Count; i++)
        {
            if (world.Platoons.FindByTag(_modId, site.Id + "|" + known.Entry.Module.Hired[i].Role) is not null) hired++;
            else if (next == 0) next = i + 1;
        }

        return (site, known.Entry, hired, next, platoon.Faction);
    }

    readonly HashSet<CharacterId> _members = [];

    /// <summary>Whether the character was one of the staff at the last check (test29: the health filter's quick test).</summary>
    public bool IsMember(CharacterId id) => _members.Contains(id);

    /// <summary>The staff member's building and role for a log line (test28); null for anyone else. Reads only.</summary>
    public string? Who(World world, CharacterId id, int platoonHint = -1)
    {
        int platoon = platoonHint;
        if (platoon < 0)
        {
            if (!world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not { SquadId: >= 0 } cold) return null;
            if (world.Squads.Find(cold.SquadId) is not { PlatoonId: >= 0 } squad) return null;
            platoon = squad.PlatoonId;
        }

        return _known.TryGetValue(platoon, out var known) ? $"building={known.Entry.Module.Name} role={known.Squad.Role}" : null;
    }

    /// <summary>The hire the dialogue paid for (test26): spawns the building's next hired squad. Logged as OS_HIRE.</summary>
    public void Hire(World world, CharacterId speaker)
    {
        if (HireState(world, speaker) is not { } state)
        {
            OsLog.Error("HIRE", $"speaker={speaker} reason=not-staff-of-a-hiring-building");
            return;
        }

        if (state.Next == 0)
        {
            OsLog.Error("HIRE", $"building={state.Entry.Module.Name} site={state.Site.Id} reason=all-hired hired={state.Hired}");
            return;
        }

        var squad = state.Entry.Module.Hired[state.Next - 1];
        int id = Spawn(world, state.Site, state.Entry, squad, state.Faction, "hire");
        OsLog.Info("HIRE", $"building={state.Entry.Module.Name} site={state.Site.Id} role={squad.Role} template={squad.Template} number={state.Next}"
            + $" platoon={id} hired_now={state.Hired + (id >= 0 ? 1 : 0)}/{state.Entry.Module.Hired.Count}");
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

        // A floor guard's home holds all of his floor's posts (test6); the post he stands on changes every 30 minutes (Rotate), not the home.
        string homeKey = known.Site + "|" + (known.Squad.GuardFloor?.ToString() ?? "all");
        if (!_homes.TryGetValue(homeKey, out var built))
        {
            built = StaffHome.Build(world, _population.Data, site, known.Entry, known.Squad.GuardFloor, known.Squad.DayOutside);
            _homes[homeKey] = built;
            OsLog.Info("STAFF_HOME_BUILT", $"building={known.Entry.Module.Name} site={known.Site} for={(known.Squad.GuardFloor is { } gf ? "guard floor " + gf : "all")} shop={known.Entry.Module.IsShop}"
                + $" bar={known.Entry.Module.IsBar} shopkeeper_nodes={built.Shopkeeper} general_nodes={built.General}"
                + $" guard_nodes={built.Guard} beds={built.Beds} (sleeps={known.Entry.Module.StaffSleeps}) furniture_spots={built.Furniture}");
        }

        if (known.Squad.Role == "trader" && known.Entry.Module.IsShop)
        {
            var stocked = StaffStock.Ensure(world, site, built, platoon.Faction, known.Entry.Module.Name);
            if (!ReferenceEquals(stocked, built)) _homes[homeKey] = built = stocked;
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

        Town(world, site, squad, known);
        bool pet = IsPet(known.Squad);
        if (!pet) Supply(world, squad, known);
        if (known.Squad.Role == "trader")
        {
            StaffStock.Check(world, site, home, known.Entry.Module.Name);
            StaffStock.WatchGoods(world, home, known.Entry.Module.Name);
            StaffStock.Reset(world, squad, home, known.Entry.Module.Name);
            StaffStock.Watch(world, squad, known.Entry.Module.Name);
        }
        if (known.Squad.GuardFloor is not null || known.Squad.DayOutside) Rotate(world, squad, home, known);
        if (!pet) Treat(world, squad, known);

        if (known.Squad.Package is { } package && _packaged.Add(squad.Id))
        {
            // One package (test8's second slot with 7604 was wrong: Meitou takes the highest slot at once and stays on it, docs/modding.md).
            _enqueue(new SetSquadPackages(squad.Id, [new SquadPackage(0, package)]) { Tick = _tick() });
            OsLog.Info("STAFF_PACKAGE", $"building={known.Entry.Module.Name} role={known.Squad.Role} squad={squad.Id} package={package}"
                + $" was={platoon.Package ?? "-"}");
        }
        else if (known.Squad.Role == "dog") FollowChief(world, site, squad, known);
        else if (known.Squad.Role == "undertaker") CorpseJob(world, site, squad, known);

        if (known.Squad.Package == StaffPackages.DayTraderPackage) ClaimBeds(world, site, squad, known);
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

    readonly Dictionary<int, int> _towned = [];

    /// <summary>
    /// test21 (author 19.12): the staff's town for the AI is the player town the building stands in (Blackboard.Town -1, Outpost = its number), as
    /// Meitou does for an autonomous player squad's player-built home (SquadAutonomy.Settle), in place of the far NPC town the spawn needed. Read by
    /// 36 Patrolling town (SquadTown.Of: PlayerTown) and by 144's home circle (AggroSystem.Territory: none for a player town, so it attacks on
    /// sight, not only round the far town). Derived, not saved: set again whenever the board differs (a load, a squad loaded again). OS_STAFF_TOWN.
    /// </summary>
    void Town(World world, BuildSite site, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        if (squad.Ai is not { } board || site.Town <= 0) return;
        if (board.Town == -1 && board.Outpost == site.Town) return;

        int was = board.Town;
        int wasOutpost = board.Outpost;
        board.Town = -1;
        board.Outpost = site.Town;
        board.Touch();
        if (!_towned.TryGetValue(squad.Id, out int last) || last != site.Town)
        {
            _towned[squad.Id] = site.Town;
            string name = world.Buildings.FindTown(site.Town)?.Name ?? "?";
            OsLog.Info("STAFF_TOWN", $"building={known.Entry.Module.Name} role={known.Squad.Role} squad={squad.Id} town={was} outpost={wasOutpost}"
                + $" -> player_town={site.Town} \"{name}\"");
        }
    }

    /// <summary>
    /// The floor guard's post for this half hour: the n-th guard spot of his home, n = floor(game hours x 2) mod posts; set as his post claim while
    /// his goal is the post goal (38 / 268) and the claim names another spot. Logged on each change (OS_STAFF_POST).
    /// </summary>
    void Rotate(World world, Squad squad, TownBuilding home, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        var guards = new List<int>();
        int outside = -1;
        for (int i = 0; i < home.Spots.Count; i++)
        {
            if (home.Spots[i].Kind != HomeSpotKind.Guard) continue;
            if (known.Squad.DayOutside && home.Spots[i].NodeType == StaffHome.OutsideNode) outside = i;
            else guards.Add(i);
        }

        if (guards.Count == 0 && outside < 0) return;

        int pick, index, count;
        if (known.Squad.DayOutside)
        {
            // The chief: outside the door by day (6-23), inside on a guard post by night, the next post each night (KenshiShop PostDuty).
            double hour = world.GameHours % 24;
            bool day = hour >= 6 && hour < 23;
            int night = (int)Math.Floor((world.GameHours - 23) / 24);
            if (day && outside >= 0) (pick, index, count) = (0, outside, 1);
            else if (guards.Count > 0)
            {
                pick = ((night % guards.Count) + guards.Count) % guards.Count;
                (index, count) = (guards[pick], guards.Count);
            }
            else (pick, index, count) = (0, outside, 1);
        }
        else
        {
            pick = (int)Math.Floor(world.GameHours * 2) % guards.Count;
            index = guards[pick];
            count = guards.Count;
        }
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || world.Characters.Cold(slot) is not { Ai: { } mind }) continue;
            _posts[squad.Id] = pick;
            if (mind.Goal?.Task.Type is not (TaskType.StandAtGuardNodeHomebuilding or TaskType.StandAtGuardNodeHomebuildingIndoorsOnly))
            {
                // test23: the chief's post is set only while his goal is the post goal; which goal holds him meanwhile is logged on each change.
                if (known.Squad.DayOutside)
                {
                    string goal = mind.Goal?.Task.Type.ToString() ?? "none";
                    if (!_waitGoal.TryGetValue(slot, out string? last) || last != goal)
                    {
                        _waitGoal[slot] = goal;
                        OsLog.Info("STAFF_POST_WAIT", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} goal={goal}"
                            + $" hour={world.GameHours:F2}");
                    }
                }

                continue;
            }

            _waitGoal.Remove(slot);
            if (mind.HomeGuardPost is { } claim && ReferenceEquals(claim.Building, home) && claim.Index == index) continue;

            mind.HomeGuardPost = new SeatClaim(home, index);
            mind.HomeGuardHeld = false;
            mind.HomeGuardPostTick = world.Tick;
            if (!_rotated.TryGetValue(slot, out int was) || was != index)
            {
                _rotated[slot] = index;
                string where = index == outside ? "outside-door" : $"inside {pick + 1}/{count}";
                OsLog.Info("STAFF_POST", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} post={where}"
                    + $" hour={world.GameHours:F2}");
            }
        }
    }

    /// <summary>
    /// Gives a free staff member (alive, awake, not fighting, carrying or treating, with the patient's kind of kit) a first aid order on the nearest
    /// wounded player character within TreatReach that is not fighting, not carried and treated by nobody (OS_STAFF_TREAT).
    /// </summary>
    void Treat(World world, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        var table = world.Characters;
        foreach (var member in squad.Members)
        {
            if (!table.TryResolveNext(member, out int slot) || !table.Next[slot].Alive || table.Cold(slot) is not { } medic) continue;
            if (medic.InCombat || medic.Medical is not { Incapacitated: false } || !medic.Carrying.IsNone || !medic.CarriedBy.IsNone) continue;
            if (table.Next[slot].Task == (byte)CharacterTask.Treat) continue;
            if (_treatAsked.TryGetValue(slot, out double at) && world.GameHours - at < TreatRetryHours) continue;
            if (medic.Inventory is not { } inventory) continue;
            var items = inventory.Searched(false).Where(i => i.Type == Meitou.Data.Fcs.FcsRecordType.Item).ToList();
            bool organic = items.Any(i => i.ItemFunction == 1), robotic = items.Any(i => i.ItemFunction == 12);
            if (!organic && !robotic) continue;

            var from = table.Next[slot].Position;
            int best = -1;
            float bestD = TreatReach * TreatReach;
            bool bestRobot = false;
            for (int p = 0; p < table.HighWater; p++)
            {
                if (p == slot || !table.Next[p].Alive || table.Cold(p) is not { IsPlayer: true } patient) continue;
                if (patient.Medical is not { Dead: false } med || patient.Race is not { } race || patient.InCombat || !patient.CarriedBy.IsNone) continue;
                bool robot = race.IsRobot;
                if (robot ? !robotic : !organic) continue;
                if (!med.NeedsAid(race, robot)) continue;
                float d = Vector3.DistanceSquared(from, table.Next[p].Position);
                if (d > bestD || Treated(table, p)) continue;
                (best, bestD, bestRobot) = (p, d, robot);
            }

            if (best < 0) continue;
            _treatAsked[slot] = world.GameHours;
            _enqueue(new TreatOrder([member], table.IdOf(best)) { Robot = bestRobot, Tick = _tick() });
            OsLog.Info("STAFF_TREAT", $"building={known.Entry.Module.Name} role={known.Squad.Role} medic={slot} patient={best}"
                + $" distance={MathF.Sqrt(bestD):F0} kit={(bestRobot ? "robot" : "first_aid")}");
        }
    }

    /// <summary>Whether someone is treating the character in slot <paramref name="patient"/> now.</summary>
    static bool Treated(CharacterTable table, int patient)
    {
        var id = table.IdOf(patient);
        for (int i = 0; i < table.HighWater; i++)
            if (table.Next[i].Alive && table.Next[i].Task == (byte)CharacterTask.Treat && table.Cold(i) is { } c && c.TreatTarget == id) return true;
        return false;
    }

    /// <summary>Notes where the staff is: a change of near / away / unloaded, and a summary each game hour.</summary>
    public void Watch(World world)
    {
        Departing(world);
        int hour = (int)Math.Floor(world.GameHours);
        bool summary = hour != _lastHour;
        _lastHour = hour;
        _police.Clear();
        _guards.Clear();
        _alarmTowns.Clear();
        foreach (var platoon in world.Platoons.All)
        {
            if (!platoon.ModTags.TryGetValue(_modId, out var tag)) continue;
            if (tag.StartsWith(LeaveTag, StringComparison.Ordinal)) continue;

            string siteId = tag.Split('|')[0];
            if (world.Buildings.Find(siteId) is not { } site) continue;

            Settle(world, platoon);
            if (platoon.SquadId >= 0 && world.Squads.Find(platoon.SquadId) is { } staffSquad)
            {
                string role = tag[(tag.IndexOf('|') + 1)..];
                bool police = IsPolice(role), guard = role.StartsWith("guard", StringComparison.Ordinal);
                foreach (var m in staffSquad.Members)
                {
                    _members.Add(m);
                    if (police) _police.Add(m);
                    if (guard) _guards.Add(m);
                    if (world.Characters.TryResolveNext(m, out int ms) && world.Characters.Cold(ms) is { } mc) _npcFaction = mc.Faction;
                }

                if (site.Town > 0) _alarmTowns.Add(site.Town);
            }

            Leash(world, platoon, site, tag);
            var (state, distance, members, alive) = Where(world, platoon, site);
            _state.TryGetValue(platoon.Id, out var before);
            // test25 (author 19.12): a patrol walks round the town, so its near/away flips are not logged; only the hourly line shows it.
            bool quiet = (tag.EndsWith("|patrol", StringComparison.Ordinal) || tag.Contains("|hire", StringComparison.Ordinal)) && before is "near" or "away" && state is "near" or "away";
            if (before != state) _state[platoon.Id] = state;
            if (before != state && !quiet)
            {
                OsLog.Info("STAFF_STATE", $"tag={tag} platoon={platoon.Id} {before ?? "new"}->{state} distance={distance:F0}"
                    + $" members={alive}/{members} package={platoon.Package ?? "-"}");
            }
            else if (summary)
            {
                OsLog.Info("STAFF_HOUR", $"tag={tag} platoon={platoon.Id} state={state} distance={distance:F0} members={alive}/{members}"
                    + $" post={(platoon.SquadId >= 0 && _posts.TryGetValue(platoon.SquadId, out var pi) ? (pi + 1).ToString() : "-")} hour={hour}");
            }
        }

        RaiseAlarms(world);
    }

    // test36 (author 19.12, log 14:01: the chief chased a Mist Fiend 5 km on goal 144): Meitou's 144 circle is the squad's NPC town's
    // (AggroSystem.Territory from board.Town, 1.3 x its radius); the staff's board.Town is -1 (the player town), so there is none and they chase
    // anyone they see. A loaded member farther than LeashScale x the player town's radius from its centre gets a move order back to the building;
    // again after LeashRetryTicks while still out. OS_STAFF_LEASH.
    const float LeashScale = 1.3f;
    const int LeashRetryTicks = 900;   // 30 s
    readonly Dictionary<CharacterId, long> _leashTick = [];

    void Leash(World world, Platoon platoon, BuildSite site, string tag)
    {
        if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad) return;
        if (site.Town <= 0 || world.Buildings.FindTown(site.Town) is not { Radius: > 0 } town) return;

        float limit = town.Radius * LeashScale;
        var centre = new Vector2(town.Position.X, town.Position.Z);
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || !world.Characters.Next[slot].Alive) continue;
            var p = world.Characters.Next[slot].Position;
            float distance = Vector2.Distance(new Vector2(p.X, p.Z), centre);
            if (distance <= limit)
            {
                if (_leashTick.Remove(member))
                    OsLog.Info("STAFF_LEASH_BACK", $"tag={tag} slot={slot} distance={distance:F0} limit={limit:F0}");
                continue;
            }

            if (_leashTick.TryGetValue(member, out long last) && world.Tick - last < LeashRetryTicks) continue;
            _leashTick[member] = world.Tick;
            string goal = world.Characters.Cold(slot)?.Ai?.Goal?.Task.Type.ToString() ?? "none";
            _enqueue(new MoveOrder([member], site.Position) { Tick = _tick() });
            OsLog.Info("STAFF_LEASH", $"tag={tag} slot={slot} distance={distance:F0} limit={limit:F0} goal={goal} to={site.Position.X:F0},{site.Position.Z:F0}");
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
