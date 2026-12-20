using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Production;

namespace OutpostServices.Core;

/// <summary>
/// test42: the undertaker's corpse job (KenshiShop Crematorium/Job.lua: the permanent job a shift-click on a vanilla Corpse Furnace gives, 136 on
/// the furnace, which the engine turns into 137 carry corpses to it and 138 find a corpse). Meitou's AddJob gives the same job (PermaJobs:
/// 136 -> 137 + 138 on the site); NPCs run their job list between their priority 3 and 2 goals (docs/game/ai-tasks.md "Precedence"); the
/// furnace is usable by its owner's faction (CorpseDisposal), the staff's. Given while a living member lacks 137 on the crematorium, at most every
/// 30 s. Logged: OS_STAFF_JOB, OS_STAFF_JOB_READY.
/// </summary>
public sealed partial class Staff
{
    const int JobRetryTicks = 900;   // 30 s
    readonly Dictionary<CharacterId, long> _jobAsked = [];
    readonly HashSet<CharacterId> _jobReady = [];

    void CorpseJob(World world, BuildSite site, Squad squad, (string Site, BuildingEntry Entry, StaffSquad Squad) known)
    {
        foreach (var member in squad.Members)
        {
            if (!world.Characters.TryResolveNext(member, out int slot) || world.Characters.Cold(slot) is not { } cold || !world.Characters.IsAlive(member))
                continue;

            bool has = cold.Jobs.Exists(j => j.Type == TaskType.DeadGuysGoInThePot && string.Equals(j.Site, site.Id, StringComparison.Ordinal));
            if (has)
            {
                if (_jobReady.Add(member))
                    OsLog.Info("STAFF_JOB_READY", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} site={site.Id}"
                        + $" jobs={string.Join(',', cold.Jobs.Select(j => (int)j.Type))}");
                continue;
            }

            _jobReady.Remove(member);
            if (_jobAsked.TryGetValue(member, out long at) && world.Tick - at < JobRetryTicks) continue;
            _jobAsked[member] = world.Tick;
            _enqueue(new AddJob([member], TaskType.FeedCorpseIntoMachine, site.Id) { Tick = _tick() });
            OsLog.Info("STAFF_JOB", $"building={known.Entry.Module.Name} role={known.Squad.Role} slot={slot} job={(int)TaskType.FeedCorpseIntoMachine}"
                + $" site={site.Id} machine={world.Machines.Find(site.Id) is not null} jobs_now={string.Join(',', cold.Jobs.Select(j => (int)j.Type))}");
        }
    }
}
