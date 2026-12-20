using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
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
                OsLog.Info("STAFF_GOAL", $"tag={tag} slot={slot} {was}->{goal} act={act} walk_left={walk} from_building={fromBuilding:F0} hour={world.Hour}");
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
}
