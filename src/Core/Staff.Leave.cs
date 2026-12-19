using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// test32: "Уходим из города" (KenshiShop Evacuation / Evacuees / PropertyReturn / Despawn). The chief's "Да, уходим из города." (11301) runs
/// effect 1804: every building of the mod in the chief's player town is retired (saved: <see cref="WriteRetired"/>), it and its furniture go to
/// the player, the trader's stock fixtures go; every staff squad of those buildings (hired ones too) is released (hold, home, shop), its town
/// set back to its spawn town and given KenshiShop's retreat package 11303 (Go Home (Run away)), and retagged "leave|...". A departing squad is
/// despawned (Meitou's DespawnPlatoon) once every living member stands outside the player town's radius, when it is unloaded, or after
/// <see cref="StuckHours"/>. Logged: OS_LEAVE_*.
/// </summary>
public sealed partial class Staff
{
    const string LeaveTag = "leave|";
    const string RetreatPackage = "11303-KenshiShop.mod";
    const double StuckHours = 1;   // KenshiShop Despawn.lua STUCK_MINUTES = 60
    const int SaveVersion = 1;

    readonly HashSet<string> _retired = new(StringComparer.Ordinal);
    readonly Dictionary<int, double> _leaveSince = [];
    readonly HashSet<int> _leaveSet = [];
    readonly HashSet<int> _leaveRefused = [];
    readonly Dictionary<int, long> _leaveSeenTick = [];
    readonly HashSet<int> _leaveWaitLogged = [];
    const int UnloadedGraceTicks = 300;   // 10 s at 30 ticks a second

    /// <summary>The mod's building of a record (set by the furniture system), for the buildings without staff in the town.</summary>
    public Func<string, BuildingEntry?>? Modules { get; set; }

    /// <summary>Whether the building was retired by a departure (it is skipped: no furniture, owners or staff).</summary>
    public bool Retired(string siteId) => _retired.Contains(siteId);

    /// <summary>Whether the character is in one of the known staff squads.</summary>
    public bool IsStaff(World world, CharacterId id) => Who(world, id) is not null;

    /// <summary>The leave effect (1804): the speaker's town is left.</summary>
    public void Leave(World world, CharacterId speaker)
    {
        if (!world.Characters.TryResolveNext(speaker, out int slot) || world.Characters.Cold(slot) is not { SquadId: >= 0 } cold
            || world.Squads.Find(cold.SquadId) is not { PlatoonId: >= 0 } speakerSquad || !_known.TryGetValue(speakerSquad.PlatoonId, out var known)
            || world.Buildings.Find(known.Site) is not { } anchor)
        {
            OsLog.Error("LEAVE", $"speaker={speaker} reason=not-staff");
            return;
        }

        int town = anchor.Town;
        int player = world.Player.Faction;
        var ownership = new Ownership(_population.Data);
        int sites = 0, owners = 0;
        foreach (var site in world.Buildings.All.ToArray())
        {
            if (site.Destroyed || !site.Complete || !string.IsNullOrEmpty(site.Parent)) continue;
            bool same = town > 0 ? site.Town == town : site.Id == anchor.Id;
            if (!same || Modules?.Invoke(site.Record) is not { } entry || !_retired.Add(site.Id)) continue;

            int changed = ownership.GiveAll(world, site, player);
            bool stock = StaffStock.Drop(world, site.Id);
            _homes.Keys.Where(k => k.StartsWith(site.Id + "|", StringComparison.Ordinal)).ToList().ForEach(k => _homes.Remove(k));
            sites++;
            owners += changed;
            OsLog.Info("LEAVE_SITE", $"building={entry.Module.Name} site={site.Id} town={town} owner_changes={changed} stock_dropped={stock}");
        }

        int squads = 0;
        foreach (var platoon in world.Platoons.All.ToArray())
        {
            if (!platoon.ModTags.TryGetValue(_modId, out var tag) || tag.StartsWith(LeaveTag, StringComparison.Ordinal)) continue;
            if (!_retired.Contains(tag.Split('|')[0])) continue;

            platoon.ModTags[_modId] = LeaveTag + tag;
            _known.Remove(platoon.Id);
            _held.Remove(platoon.Id);
            _state.Remove(platoon.Id);
            _checked.Remove(tag);
            bool released = PopulationSystem.HoldPlatoon(world, platoon.Id, _modId, false);
            Release(world, platoon);
            squads++;
            OsLog.Info("LEAVE_SQUAD", $"tag={tag} platoon={platoon.Id} released={released} loaded={platoon.SquadId >= 0}");
        }

        world.Buildings.Changed();
        OsLog.Info("LEAVE", $"town={town} \"{world.Buildings.FindTown(town)?.Name ?? "?"}\" sites={sites} owner_changes={owners} squads={squads}"
            + $" player_faction={player}");
    }

    /// <summary>A departing squad: no home or shop, its spawn town again, the retreat package (once a session).</summary>
    void Release(World world, Platoon platoon)
    {
        if (platoon.Stored is { } stored) stored.HomeBuilding = null;
        if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad) return;

        foreach (var m in squad.Members) _members.Remove(m);
        squad.HomeBuilding = null;
        squad.Shop = null;
        if (squad.Ai is { } board && (board.Home is not null || board.OwnHome is not null || board.Town != squad.Town || board.Outpost != 0))
        {
            board.Home = null;
            board.OwnHome = null;
            board.Town = squad.Town;
            board.Outpost = 0;
            board.Touch();
        }

        if (!_leaveSet.Add(squad.Id)) return;
        _enqueue(new SetSquadPackages(squad.Id, [new SquadPackage(0, RetreatPackage)]) { Tick = _tick() });
        OsLog.Info("LEAVE_PACKAGE", $"platoon={platoon.Id} squad={squad.Id} package={RetreatPackage} was={platoon.Package ?? "-"}"
            + $" town={squad.Town} ({(squad.Town >= 0 && squad.Town < _population.Data.Sites.Count ? _population.Data.Sites[squad.Town].Town.Name : "-")})");
    }

    /// <summary>Each scan: keeps the departing squads released and despawns those out of the town, unloaded or stuck.</summary>
    void Departing(World world)
    {
        foreach (var platoon in world.Platoons.All.ToArray())
        {
            if (!platoon.ModTags.TryGetValue(_modId, out var tag) || !tag.StartsWith(LeaveTag, StringComparison.Ordinal)) continue;

            if (platoon.Held && platoon.HoldOwner == _modId) PopulationSystem.HoldPlatoon(world, platoon.Id, _modId, false);
            Release(world, platoon);
            if (!_leaveSince.TryGetValue(platoon.Id, out double since)) _leaveSince[platoon.Id] = since = world.GameHours;
            if (!_leaveSeenTick.TryGetValue(platoon.Id, out long seen)) _leaveSeenTick[platoon.Id] = seen = world.Tick;

            string siteId = tag.Split('|')[1];
            var town = world.Buildings.Find(siteId) is { Town: > 0 } site ? world.Buildings.FindTown(site.Town) : null;
            string why;
            float nearest = float.MaxValue;
            if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad)
            {
                // test34: after a load Meitou makes the squads a few seconds later; an unloaded one waits UnloadedGraceTicks first.
                if (world.Tick - seen < UnloadedGraceTicks)
                {
                    if (_leaveWaitLogged.Add(platoon.Id))
                        OsLog.Info("LEAVE_WAIT", $"tag={tag} platoon={platoon.Id} reason=no-squad-yet grace_ticks={UnloadedGraceTicks}");
                    continue;
                }

                why = "unloaded";
            }
            else
            {
                int alive = 0;
                if (town is not null)
                    foreach (var m in squad.Members)
                    {
                        if (!world.Characters.TryResolveNext(m, out int s) || !world.Characters.Next[s].Alive) continue;
                        alive++;
                        var p = world.Characters.Next[s].Position;
                        float inside = town.Radius - Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(town.Position.X, town.Position.Z));
                        nearest = Math.Min(nearest, -inside);
                    }

                if (town is null) why = "no-town";
                else if (alive == 0) why = "no-living";
                else if (nearest > 0) why = "out-of-town";
                else if (world.GameHours - since >= StuckHours) why = "stuck";
                else continue;
            }

            bool gone = _population.DespawnPlatoon(world, platoon.Id);
            if (gone) _leaveSince.Remove(platoon.Id);
            else if (!_leaveRefused.Add(platoon.Id)) continue;   // a refusal is logged once; tried again each scan
            OsLog.Info("LEAVE_DESPAWN", $"tag={tag} platoon={platoon.Id} reason={why} gone={gone} hours={world.GameHours - since:F2}"
                + (town is null ? "" : $" town_radius={town.Radius:F0}"));
        }
    }

    /// <summary>The retired buildings into the save (the furniture system's IModSaveData).</summary>
    public void WriteRetired(Stream stream)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_retired.Count);
        foreach (var id in _retired) w.Write(id);
    }

    public void ReadRetired(Stream stream)
    {
        // test35: an empty or damaged record does not break the load; the buildings then count as not retired.
        if (stream.CanSeek && stream.Length - stream.Position == 0)
        {
            OsLog.Info("LEAVE_LOAD", "retired=0 reason=empty-record");
            return;
        }

        try
        {
            using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
            int version = r.ReadInt32();
            int count = r.ReadInt32();
            if (version != SaveVersion || count < 0 || count > 10000) throw new InvalidDataException($"version={version} count={count}");
            var read = new List<string>(count);
            for (int i = 0; i < count; i++) read.Add(r.ReadString());
            _retired.UnionWith(read);
            OsLog.Info("LEAVE_LOAD", $"version={version} retired={_retired.Count} sites={string.Join(',', _retired)}");
        }
        catch (Exception e) when (e is EndOfStreamException or InvalidDataException or IOException)
        {
            OsLog.Error("LEAVE_LOAD", $"reason=damaged-record {e.GetType().Name}: {e.Message} retired={_retired.Count}");
        }
    }
}
