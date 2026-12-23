using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// test58 (author 23.12; log 14:00: two of ten guards came to a fight in the town, the others stood at their posts indoors: 957 "Protect allies"
/// wants an ally the guard itself sees or hears). The game's own town alarm (docs/game/economy.md "Town alarms", CrimeSystem.TownAlarm) is raised
/// at the foe when the police (chief, patrol, hired) fight someone in the town, or when someone fights a staff member or a player character there.
/// Guards within its reach (375, half when the foe is in a building) run to it by their own goal 12608 "Investigate alarms" and defend whom they
/// then see. No crime is booked and nobody is ordered to attack. Checked on the staff watch (every 2 s). While the fight lasts the alarm's life is
/// renewed (a new raise only moves it and it dies after 8 s, so the guards would turn back between two raises). Logged: OS_ALARM (new foe),
/// OS_ALARM_OVER.
/// </summary>
public sealed partial class Staff
{
    const CrimeCode AlarmCode = CrimeCode.Assault;

    readonly HashSet<CharacterId> _police = [];
    readonly HashSet<int> _alarmTowns = [];
    readonly Dictionary<int, CharacterId> _alarmFoe = [];
    int _npcFaction = -1;

    static bool IsPolice(string role) => role is "chief" or "patrol" || role.StartsWith("hire", StringComparison.Ordinal);

    void RaiseAlarms(World world)
    {
        if (_alarmTowns.Count == 0 || world.SystemOf<CombatSystem>() is not { } combat || world.SystemOf<CrimeSystem>() is not { } crimes) return;
        var table = world.Characters;
        foreach (int number in _alarmTowns)
        {
            if (world.Buildings.FindTown(number) is not { Radius: > 0 } town) continue;
            var centre = new Vector2(town.Position.X, town.Position.Z);
            _alarmFoe.TryGetValue(number, out var before);
            int foe = -1, ours = -1, faction = -1;
            string reason = "";
            for (int i = 0; i < table.HighWater; i++)
            {
                if (!table.Next[i].Alive || table.Cold(i) is not { InCombat: true } fighter) continue;
                var id = table.IdOf(i);
                var (target, generation) = combat.TargetOf(i, id.Generation);
                if (target < 0 || !table.TryResolveNext(new CharacterId(target, generation), out int t) || table.Cold(t) is not { } other) continue;
                bool own = Ours(id, fighter), otherOwn = Ours(table.IdOf(t), other);
                if (own == otherOwn) continue;   // a spar among ours, or two strangers
                if (own && !_police.Contains(id)) continue;   // a guard or the player's own attack raises nothing until the foe fights back

                int f = own ? t : i;
                if (table.Cold(f) is not { Medical.Incapacitated: false } foeCold || !table.Next[f].Alive) continue;
                if (_npcFaction >= 0 && crimes.Relations.IsAlly(_npcFaction, foeCold.Faction)) continue;
                var p = table.Next[f].Position;
                if (Vector2.Distance(new Vector2(p.X, p.Z), centre) > town.Radius) continue;

                bool kept = table.IdOf(f) == before;
                if (foe >= 0 && !kept) continue;
                (foe, ours, faction, reason) = (f, own ? i : t, foeCold.Faction, own ? "police_fights" : "ours_attacked");
                if (kept) break;   // the alarm stays with its foe while that one fights
            }

            if (foe < 0)
            {
                if (_alarmFoe.Remove(number)) OsLog.Info("ALARM_OVER", $"town={number} hour={world.Hour}");
                continue;
            }

            var where = CampaignTown.OfPlayer(number);
            crimes.TownAlarm(world, foe, where, AlarmCode, _npcFaction);
            foreach (var alarm in crimes.Alarms)
                if (alarm.Town == where && alarm.Code == AlarmCode && alarm.Faction == _npcFaction) alarm.Life = CrimeSystem.AlarmLife;

            var foeId = table.IdOf(foe);
            if (foeId == before) continue;
            _alarmFoe[number] = foeId;
            var at = table.Next[foe].Position;
            OsLog.Info("ALARM", $"town={number} reason={reason} foe=\"{table.Cold(foe)!.Name}\"#{foe} faction=\"{_population.Data.FactionRecord(faction).Name}\""
                + $" ours=\"{table.Cold(ours)!.Name}\"#{ours} at={at.X:F0},{at.Z:F0} in_building={world.Sight.LocationOf(foe) >= 0} hour={world.Hour}"
                + $" guards={GuardsNear(world, at, where)}");
        }
    }

    bool Ours(CharacterId id, CharacterCold cold) => cold.IsPlayer || _members.Contains(id);

    /// <summary>Each loaded guard: slot, distance to the alarm, and "!town" when it does not stand in the alarm's town (it would not answer).</summary>
    string GuardsNear(World world, Vector3 at, CampaignTown where)
    {
        var list = new List<string>();
        foreach (var platoon in world.Platoons.All)
        {
            if (!platoon.ModTags.TryGetValue(_modId, out var tag) || !tag.Contains("|guard", StringComparison.Ordinal)) continue;
            if (platoon.SquadId < 0 || world.Squads.Find(platoon.SquadId) is not { } squad) continue;
            foreach (var m in squad.Members)
                if (world.Characters.TryResolveNext(m, out int s) && world.Characters.Cold(s) is { } c)
                    list.Add($"{s}:{Vector3.Distance(world.Characters.Next[s].Position, at):F0}{(c.StatusTown == where ? "" : "!town")}");
        }

        return list.Count == 0 ? "-" : string.Join(',', list);
    }
}
