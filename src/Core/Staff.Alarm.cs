using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;

namespace OutpostServices.Core;

/// <summary>
/// The guards' alarm (author 23.12). test58 used the engine's town alarm and goal 12608; the guards ran up and stood by (log 14:32): at priority 3
/// "Investigate alarms" scores 0.1 while "Protect allies" squares the ally's threat (0.05 with one attacker: 0.0025), and the bandits' relation was
/// 0, so a guard that did fight found no enemy to choose and stopped after a second. test59 does what the game's dialogue attack does
/// (docs/game/dialogue.md "Attack effects 6, 55, 57"): the guard is told of the foe (AggroSystem.Alarm), its squad tags it TEMP ENEMY, and it gets
/// the Assault order 101 (World.GiveOrder), which fights that foe's squad until none it can reach is left; the goals wait meanwhile. An order that
/// cannot start (out of reach) becomes a run to the foe, tried again at the next look.
/// Raised when the police fight someone in the town, or someone there fights a staff member or a player character (not an ally of the staff's
/// faction). On the staff watch, every 2 s. Logged: OS_ALARM (new alarm), OS_ALARM_ORDER (each order and its answer), OS_ALARM_OVER.
/// </summary>
public sealed partial class Staff
{
    const int RunRetryTicks = 150;   // 5 s: how often a guard's run is logged

    readonly HashSet<CharacterId> _police = [];
    readonly HashSet<CharacterId> _guards = [];
    readonly HashSet<int> _alarmTowns = [];
    readonly HashSet<int> _alarmed = [];
    readonly Dictionary<CharacterId, long> _ranTick = [];
    int _npcFaction = -1;

    static bool IsPolice(string role) => role is "chief" or "patrol" || role.StartsWith("hire", StringComparison.Ordinal);

    void RaiseAlarms(World world)
    {
        if (_alarmTowns.Count == 0 || world.SystemOf<CombatSystem>() is not { } combat || world.SystemOf<AggroSystem>() is not { } aggro
            || world.SystemOf<DialogueSystem>() is not { } dialogue) return;
        foreach (int number in _alarmTowns)
        {
            if (world.Buildings.FindTown(number) is not { Radius: > 0 } town) continue;
            var foes = Foes(world, combat, aggro, new Vector2(town.Position.X, town.Position.Z), town.Radius);
            if (foes.Count == 0)
            {
                if (_alarmed.Remove(number)) OsLog.Info("ALARM_OVER", $"town={number} hour={world.Hour}");
                continue;
            }

            if (_alarmed.Add(number))
            {
                var cold = world.Characters.Cold(foes[0])!;
                OsLog.Info("ALARM", $"town={number} foes={foes.Count} first=\"{cold.Name}\"#{foes[0]}"
                    + $" faction=\"{(cold.Faction >= 0 ? _population.Data.FactionRecord(cold.Faction).Name : "-")}\" guards={_guards.Count} hour={world.Hour}");
            }

            foreach (var guard in _guards) SendGuard(world, aggro, dialogue, guard, foes, town.Position, town.Radius);
        }
    }

    /// <summary>The slots of those the police fight or who fight one of ours in the town, standing, no ally of the staff's faction.</summary>
    List<int> Foes(World world, CombatSystem combat, AggroSystem aggro, Vector2 centre, float radius)
    {
        var table = world.Characters;
        var foes = new List<int>();
        for (int i = 0; i < table.HighWater; i++)
        {
            if (!table.Next[i].Alive || table.Cold(i) is not { InCombat: true } fighter) continue;
            var id = table.IdOf(i);
            var (target, generation) = combat.TargetOf(i, id.Generation);
            if (target < 0 || !table.TryResolveNext(new CharacterId(target, generation), out int t) || table.Cold(t) is not { } other) continue;
            bool own = Ours(id, fighter);
            if (own == Ours(table.IdOf(t), other)) continue;   // a spar among ours, or two strangers
            if (own && !_police.Contains(id)) continue;   // the player's own attack calls no guards until the foe fights back

            int f = own ? t : i;
            if (foes.Contains(f) || !table.Next[f].Alive || table.Cold(f) is not { Medical.Incapacitated: false } foe) continue;
            if (_npcFaction >= 0 && aggro.Relations is { } relations && relations.IsAlly(_npcFaction, foe.Faction)) continue;
            var p = table.Next[f].Position;
            if (Vector2.Distance(new Vector2(p.X, p.Z), centre) <= radius) foes.Add(f);
        }

        return foes;
    }

    void SendGuard(World world, AggroSystem aggro, DialogueSystem dialogue, CharacterId guard, List<int> foes, Vector3 centre, float radius)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(guard, out int slot) || !table.Next[slot].Alive
            || table.Cold(slot) is not { InCombat: false, Medical.Incapacitated: false } cold || !cold.CarriedBy.IsNone) return;
        if (cold.OrderQueue.Front is { Row: TaskType.DefeatSquad }) return;   // on its way or between two foes
        var at = table.Next[slot].Position;
        if (Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(centre.X, centre.Z)) > radius) return;

        int foe = foes.MinBy(f => Vector3.DistanceSquared(table.Next[f].Position, at));
        var foeId = table.IdOf(foe);
        aggro.Alarm(world, guard, foeId);
        dialogue.Memory.Flag(world, cold.SquadId, foeId, MemoryTag.TempEnemy);
        // World.CanOrder answers no inside a tick (TablePhase.Outside only), so the order itself is the question; a refused one is replaced by the run.
        var answer = world.GiveOrder(guard, TaskType.DefeatSquad, target: foeId);
        string step = "attack";
        if (!answer.CanRun)
        {
            step = $"run (attack: {answer.Verdict})";
            answer = world.GiveOrder(guard, TaskType.MoveOnFreeWillFast, target: foeId);
            if (_ranTick.TryGetValue(guard, out long ran) && world.Tick - ran < RunRetryTicks) return;   // logged every 5 s
            _ranTick[guard] = world.Tick;
        }

        OsLog.Info("ALARM_ORDER", $"guard=\"{cold.Name}\"#{slot} foe=\"{table.Cold(foe)!.Name}\"#{foe}"
            + $" distance={Vector3.Distance(table.Next[foe].Position, at):F0} order={step} answer={answer.Verdict}");
    }

    bool Ours(CharacterId id, CharacterCold cold) => cold.IsPlayer || _members.Contains(id);
}
