using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// Finds the mod's buildings the player has finished and furnishes each once, as KenshiShop did after construction.
/// Meitou has no "construction complete" event, so the system looks at the player's sites every <see cref="ScanTicks"/> ticks
/// (2 s at 30 ticks a second) in the serial SlowWorld step, where <see cref="ConstructionSystem.PlaceSites"/> may be called.
/// A finished building with any child site already (furniture placed before, by the mod or the player) gets no new furniture, only its owners
/// again (<see cref="Ownership"/>), once per session.
/// </summary>
public sealed class FurnitureSystem : IWorldReady, Meitou.Modding.IModSaveData, Meitou.Simulation.Bodies.ICharacterDeathObserver, Meitou.Simulation.Bodies.ILimbObserver, Meitou.Simulation.Bodies.IHealthChangeObserver,
    Meitou.Simulation.Locks.IBedFilter
{
    public const string NpcFactionId = "400-KenshiShop.mod";
    const int ScanTicks = 60;

    readonly ConstructionSystem _construction;
    readonly PopulationData _data;
    readonly IReadOnlyList<BuildingEntry> _buildings;
    readonly HashSet<string> _done = [];
    readonly HashSet<string> _failed = [];
    readonly Ownership _ownership;
    readonly Dictionary<string, PendingOwners> _pendingOwners = new(StringComparer.Ordinal);
    const int MaxOwnerWait = 30;
    int _npcFaction = -1;
    bool _ready;
    bool _firstScan = true;

    readonly Staff? _staff;

    public FurnitureSystem(ConstructionSystem construction, PopulationData data, IReadOnlyList<BuildingEntry> buildings, Staff? staff)
    {
        _staff = staff;
        _construction = construction;
        _data = data;
        _buildings = buildings;
        _ownership = new Ownership(data);
        if (staff is not null) staff.Modules = Find;
    }

    /// <summary>
    /// test48: the bed search asks here (IBedFilter, docs/modding.md "Bed search"): a sleeping staff member may take only its claimed bed
    /// (<see cref="Staff.BedVerdict"/>); for everyone else, the player's characters included, the game's answer is returned unchanged. A pure read
    /// of a dictionary replaced whole on the mod's tick, so safe on any thread.
    /// </summary>
    public bool Allows(World world, in Meitou.Simulation.Locks.BedAsk ask) => _staff?.BedVerdict(ask.Sleeper, ask.Bed) ?? ask.Allowed;

    /// <summary>test32: the buildings retired by "Уходим из города" go into the save.</summary>
    public void Write(Stream stream) => _staff?.WriteRetired(stream);

    public void Read(Stream stream) => _staff?.ReadRetired(stream);

    public void Ready(World world, bool fromSave)
    {
        StaffStock.NewWorld();
        _npcFaction = _data.FactionIndex(NpcFactionId);
        _ready = true;
        int existing = 0;
        foreach (var site in world.Buildings.All)
            if (Find(site.Record) is not null) existing++;
        OsLog.Info("WORLD_READY", $"fromSave={fromSave} player_faction={world.Player.Faction} npc_faction={_npcFaction} ({NpcFactionId})"
            + $" modules={_buildings.Count} our_sites={existing}");
        if (_npcFaction < 0) OsLog.Error("NPC_FACTION_MISSING", $"id={NpcFactionId}; furniture is not placed until the faction exists");
        try { StaffRelations.Copy(world, _data); }
        catch (Exception e) { OsLog.Error("RELATIONS_FAIL", $"{e.GetType().Name}: {e.Message}"); }
    }

    /// <summary>test28: a staff member's death is undone (StaffRevive).</summary>
    public void Died(World world, in Meitou.Simulation.Bodies.CharacterDeath death)
    {
        if (_staff is null || death.Victim.IsNone || _staff.Who(world, death.Victim, death.Platoon) is not { } who) return;
        _staff.Revive.Died(world, death, who);
    }

    /// <summary>test28: a staff member's lost limb comes back (StaffRevive).</summary>
    public void LimbChanged(World world, in Meitou.Simulation.Bodies.LimbChange change)
    {
        if (_staff is null || !change.Lost || _staff.Who(world, change.Character) is not { } who) return;
        _staff.Revive.LimbLost(world, change, who);
    }

    /// <summary>test29: a staff member's part that went below the floor is lifted at the next step (StaffRevive).</summary>
    public void HealthChanged(World world, in Meitou.Simulation.Bodies.HealthChange change)
    {
        if (_staff is null || change.Part < 0 || change.After >= change.Before) return;
        if (change.Value is not (Meitou.Simulation.Bodies.HealthValue.Flesh or Meitou.Simulation.Bodies.HealthValue.Stun)) return;
        if (!_staff.IsMember(change.Character)) return;
        if (!world.Characters.TryResolveNext(change.Character, out int slot) || world.Characters.Cold(slot)?.Medical is not { Dead: false } medical
            || (uint)change.Part >= (uint)medical.Parts.Count || !StaffRevive.BelowFloor(medical.Parts[change.Part])) return;
        _staff.Revive.Low(change.Character, change.Part);
    }

    public void SlowWorld(World world)
    {
        if (!_ready || _npcFaction < 0 || world.Player.Faction < 0) return;
        if (_pendingOwners.Count > 0) PendingOwnersStep(world);
        _staff?.Revive.Step(world);
        if (world.Tick % ScanTicks != 0) return;

        bool changed = false;
        foreach (var site in world.Buildings.All.ToArray())
        {
            if (!site.Complete || site.Dismantling || site.Destroyed || site.Ruined) continue;
            if (_done.Contains(site.Id) || _failed.Contains(site.Id)) continue;
            if (Find(site.Record) is not { } entry) continue;
            if (_staff?.Retired(site.Id) == true)
            {
                // test32: left by "Уходим из города": the player's, no furniture, owners or staff.
                OsLog.Info("LEAVE_SKIP", $"building={entry.Module.Name} site={site.Id} reason=retired");
                _done.Add(site.Id);
                continue;
            }

            try
            {
                if (entry.Layout is null)
                {
                    // A building without furniture of the mod (the crematorium): nothing to place (test1 threw here); only the owner.
                    OsLog.Info("SITE_NO_FURNITURE", $"building={entry.Module.Name} site={site.Id} record={site.Record} action=owner-only");
                    _ownership.Apply(world, site, entry, _npcFaction, _firstScan ? "load" : "session");
                    _staff?.Ensure(world, site, entry, _npcFaction, _firstScan ? "load" : "session");
                    _done.Add(site.Id);
                    changed = true;
                    continue;
                }

                int children = CountChildren(world, site.Id);
                if (children > 0)
                {
                    // Furnished before (this session or a saved game): the owners again, since Meitou loads every player-built site as the player's.
                    OsLog.Info("SITE_HAS_FURNITURE", $"building={entry.Module.Name} site={site.Id} children={children} action=owners");
                    _ownership.Apply(world, site, entry, _npcFaction, _firstScan ? "load" : "session");
                    _staff?.Ensure(world, site, entry, _npcFaction, _firstScan ? "load" : "session");
                    _done.Add(site.Id);
                    changed = true;
                    continue;
                }

                OsLog.Info("SITE_COMPLETE", $"building={entry.Module.Name} site={site.Id} record={site.Record} pos={V(site.Position)}"
                    + $" rot={Q(site.Rotation)} floor={site.Floor} owner={site.Owner} town={site.Town}");
                if (Furnish(world, site, entry))
                {
                    // Owners wait for Meitou to make the storages: ProductionSystem.Sync makes a machine (a storage's contents) only for a
                    // site of the player's faction, so giving the pieces to the NPC at once left them without storage (test3, 18.12).
                    _pendingOwners[site.Id] = new PendingOwners(entry, world.Tick, -1);
                    _done.Add(site.Id);
                }
                else _failed.Add(site.Id);
            }
            catch (Exception e)
            {
                _failed.Add(site.Id);
                entry.Fail("furnish/owners", e);
            }
        }

        _firstScan = false;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        try { _staff?.Watch(world); }
        catch (Exception e) { OsLog.Error("STAFF_WATCH_FAIL", $"{e.GetType().Name}: {e.Message}"); }
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        if (ms > 5) OsLog.Info("SLOW", $"staff watch {ms:F1} ms hour={world.Hour}");
        // As Meitou's property transfer: the published buildings are rebuilt after owners change.
        if (changed) world.Buildings.Changed();
    }

    /// <summary>
    /// Newly furnished buildings whose owners wait until Meitou has made their storages: each tick the machines of the children are counted, and
    /// the owners are given once the count is above 0 and the same as the tick before (Meitou has finished), or after <see cref="MaxOwnerWait"/>
    /// ticks whatever the count.
    /// </summary>
    void PendingOwnersStep(World world)
    {
        bool changed = false;
        foreach (var (id, pending) in _pendingOwners.ToArray())
        {
            if (world.Buildings.Find(id) is not { } site)
            {
                _pendingOwners.Remove(id);
                continue;
            }

            int machines = 0;
            foreach (var child in world.Buildings.All)
                if (string.Equals(child.Parent, id, StringComparison.Ordinal) && world.Machines.Find(child.Id) is not null) machines++;

            if (_staff?.Retired(id) == true)
            {
                _pendingOwners.Remove(id);
                continue;
            }

            long waited = world.Tick - pending.PlacedTick;
            bool settled = machines > 0 && machines == pending.LastMachines;
            if (!settled && waited < MaxOwnerWait)
            {
                _pendingOwners[id] = pending with { LastMachines = machines };
                continue;
            }

            _pendingOwners.Remove(id);
            OsLog.Info("OWNER_WAIT_DONE", $"building={pending.Entry.Module.Name} site={id} ticks={waited} machines={machines}"
                + $" reason={(settled ? "storages-ready" : "timeout")}");
            try
            {
                _ownership.Apply(world, site, pending.Entry, _npcFaction, "build");
                _staff?.Ensure(world, site, pending.Entry, _npcFaction, "build");
                changed = true;
            }
            catch (Exception e)
            {
                pending.Entry.Fail("owners", e);
            }
        }

        if (changed) world.Buildings.Changed();
    }

    sealed record PendingOwners(BuildingEntry Entry, long PlacedTick, int LastMachines);

    BuildingEntry? Find(string record)
    {
        foreach (var b in _buildings)
            if (b.Enabled && string.Equals(b.Module.Record, record, StringComparison.Ordinal)) return b;
        return null;
    }

    static int CountChildren(World world, string id)
    {
        int n = 0;
        foreach (var s in world.Buildings.All)
            if (string.Equals(s.Parent, id, StringComparison.Ordinal)) n++;
        return n;
    }

    bool Furnish(World world, BuildSite site, BuildingEntry entry)
    {
        var layout = entry.Layout!;
        var module = entry.Module;
        var names = layout.Pieces.Select(p => _data.Db.Find(p.Id)?.Name).ToArray();
        var missing = layout.Pieces.Where((p, i) => names[i] is null && _data.Db.Find(p.Id) is null).Select(p => p.Index).ToArray();
        if (missing.Length > 0)
            OsLog.Error("FURN_RECORD_MISSING", $"building={module.Name} site={site.Id} indices={string.Join(',', missing)}");

        var plan = OwnerPolicy.Make(names, module.SplitSeating);
        OsLog.Info("FURN_PLAN", $"building={module.Name} site={site.Id} pieces={layout.Pieces.Count} split={module.SplitSeating}"
            + $" shared={plan.Shared} shared_player={plan.SharedPlayer} shared_npc={plan.Shared - plan.SharedPlayer}"
            + $" player_total={plan.Player} npc_total={plan.Npc} unclassified={plan.Unclassified}");
        for (int i = 0; i < layout.Pieces.Count; i++)
            if (plan.Kinds[i] == OwnerPolicy.Kind.Unclassified)
                OsLog.Info("FURN_UNCLASSIFIED", $"building={module.Name} index={layout.Pieces[i].Index} id={layout.Pieces[i].Id}"
                    + $" name={names[i] ?? "?"} default=NPC");

        var plans = new List<PlannedBuilding>(layout.Pieces.Count);
        foreach (var piece in layout.Pieces)
        {
            var (pos, rot) = FurnitureLayout.ToWorld(site.Position, site.Rotation, piece);
            plans.Add(new PlannedBuilding(piece.Id, pos, rot, piece.Floor, site.Id, default, piece.Outside));
        }

        var placed = _construction.PlaceSites(world, plans, complete: true);
        int ok = 0, refused = 0, planPlayer = 0, planNpc = 0;
        for (int i = 0; i < placed.Length; i++)
        {
            var piece = layout.Pieces[i];
            if (placed[i] is not { } child)
            {
                refused++;
                OsLog.Error("FURN_REFUSED", $"building={module.Name} index={piece.Index} id={piece.Id} name={names[i] ?? "?"}"
                    + $" target={V(plans[i].Position)} floor={piece.Floor} outside={piece.Outside}");
                continue;
            }

            ok++;
            bool player = plan.Owners[i] == FurnitureOwner.Player;
            if (player) planPlayer++;
            else planNpc++;
            float error = Vector3.Distance(child.Position, plans[i].Position);
            OsLog.Info("FURN_PLACED", $"building={module.Name} index={piece.Index} id={piece.Id} child={child.Id}"
                + $" plan={(player ? "PLAYER" : "NPC")} floor={child.Floor}/{piece.Floor} outside={child.Outside}"
                + $" parent_ok={string.Equals(child.Parent, site.Id, StringComparison.Ordinal)} pos={V(child.Position)} delta={error:F3}");
        }

        string verdict = refused == 0 ? "PASS" : "PARTIAL";
        OsLog.Info("FURN_DONE", $"building={module.Name} site={site.Id} result={verdict} placed={ok}/{layout.Pieces.Count}"
            + $" refused={refused} plan_player={planPlayer} plan_npc={planNpc} (owners: OS_OWNER_APPLY)");
        return ok > 0;
    }

    static string V(Vector3 v) => $"{v.X:F2},{v.Y:F2},{v.Z:F2}";
    static string Q(Quaternion q) => $"{q.W:F4},{q.X:F4},{q.Y:F4},{q.Z:F4}";
}
