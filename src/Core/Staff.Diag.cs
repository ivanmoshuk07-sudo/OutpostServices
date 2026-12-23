using System.Numerics;
using Meitou.Simulation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Factions;

namespace OutpostServices.Core;

/// <summary>
/// test48 diagnostics (author 20.12: the guards sometimes run off and come straight back; Bim stopped patrolling at night, the author's guess
/// after picking up a leg). Read only, on the staff watch (every 2 s): a guard's or the dog's goal change (OS_STAFF_GOAL) and, for the dog at
/// night (23-6), its goal, act, walk target and place when one of goal / act changes or once a game hour (OS_PET_NIGHT).
/// </summary>
public sealed partial class Staff
{
    readonly Dictionary<CharacterId, string> _goalSeen = [];

    /// <summary>test55: the engine's foe finder, for the 144 log (AggroSystem.FindFoe, "a pure read of the last looks and fights").</summary>
    internal Meitou.Simulation.Aggro.AggroSystem? Aggro { get; init; }
    readonly Dictionary<CharacterId, string> _petNight = [];

    void GoalLog(World world, Platoon platoon, BuildSite site, string tag)
    {
        int bar = tag.IndexOf('|');
        string role = bar < 0 ? "" : tag[(bar + 1)..];
        bool dog = role == "dog";
        if (!dog && !role.StartsWith("guard", StringComparison.Ordinal)) return;
        if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad) return;

        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || !world.Characters.Next[slot].Alive
                || world.Characters.Cold(slot) is not { Ai: { } mind }) continue;
            string goal = mind.Goal?.Task.Type.ToString() ?? "none";
            var at = world.Characters.Next[slot].Position;
            string act = ((CharacterTask)world.Characters.Next[slot].Task).ToString();
            string walk = mind.Target is { } t ? Flat(at, t).ToString("F0") : "-";
            float fromBuilding = Flat(at, site.Position);

            // The first sight this session is only noted: every guard would log once at each load.
            if (_goalSeen.TryGetValue(member, out var was) && was != goal)
                OsLog.Info("STAFF_GOAL", $"tag={tag} slot={slot} {was}->{goal} act={act} walk_left={walk} from_building={fromBuilding:F0} hour={world.Hour}"
                    + (dog ? "" : Why(world, site, slot, mind, goal, at)));
            _goalSeen[member] = goal;

            int hour = world.Hour;
            if (!dog || hour is < 23 and >= 6) continue;
            string key = goal + "|" + act + "|" + (int)Math.Floor(world.GameHours);
            if (_petNight.TryGetValue(member, out var last) && last == key) continue;
            _petNight[member] = key;
            OsLog.Info("PET_NIGHT", $"tag={tag} slot={slot} hour={hour} goal={goal} act={act} walk_left={walk}"
                + $" target={(mind.Target is { } p ? $"{p.X:F0},{p.Z:F0}" : "-")} at={at.X:F0},{at.Z:F0} from_building={fromBuilding:F0}");
        }
    }

    /// <summary>
    /// test50 (log 20.12 14:12: the guards flip post / 144 / Idle): for 144 "Attack enemies- but don't leave town", whom it goes for (the running
    /// task's target, else the think's FightTarget): name, faction, player's or not, distance; for Idle (Meitou's default goal when the post goal
    /// finds nothing: no HomeGuardPost of its home, AiSystem.NodeGoalFindsNothing), the post claim: building, index, held, lost, its age in ticks.
    /// </summary>
    string Why(World world, BuildSite site, int slot, Meitou.Simulation.Ai.AiMind mind, string goal, Vector3 at)
    {
        if (goal == nameof(TaskType.TerritorialAggressionButDontLeaveHome))
        {
            // test54 log: the running task's target and FightTarget were always empty here (the think keeps the foe to itself); test55 asks the
            // engine's finder for 144 (FoeFinder.Territory: an enemy in the home circle or the looker's building) as the think does.
            var run = world.Characters.Cold(slot)?.Running;
            string source = "running";
            var foe = run is { Target.IsNone: false } ? run.Target : CharacterId.None;
            if (foe.IsNone && !mind.FightTarget.IsNone) (foe, source) = (mind.FightTarget, "fight_target");
            if (foe.IsNone && Aggro is { } aggro) (foe, source) = (aggro.FindFoe(world, slot, Meitou.Simulation.Aggro.AggroSystem.FoeFinder.Territory), "find_foe");
            if (foe.IsNone || !world.Characters.TryResolveNext(foe, out int fs) || world.Characters.Cold(fs) is not { } fc)
                return $" foe=- finder={(Aggro is null ? "none" : "empty")} running={run?.Row.ToString() ?? "-"}";
            string faction = fc.Faction >= 0 ? _population.Data.FactionRecord(fc.Faction).Name : "-";
            return $" foe=\"{fc.Name}\" faction=\"{faction}\" player={fc.IsPlayer} foe_distance={Flat(at, world.Characters.Next[fs].Position):F0}"
                + $" foe_from_building={Flat(site.Position, world.Characters.Next[fs].Position):F0} foe_alive={world.Characters.Next[fs].Alive} source={source}";
        }

        if (goal == nameof(TaskType.Idle))
        {
            string claim = mind.HomeGuardPost is { } c ? $"{c.Building.Key}#{c.Index}" : "-";
            return $" post_claim={claim} held={mind.HomeGuardHeld} lost={mind.HomeGuardPostLost}"
                + $" claim_age_ticks={(mind.HomeGuardPostTick < 0 ? "-" : (world.Tick - mind.HomeGuardPostTick).ToString())} home_unreachable={mind.HomeUnreachable}";
        }

        return "";
    }
}
