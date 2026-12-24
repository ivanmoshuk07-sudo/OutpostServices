using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// test60 (author 23.12): KenshiShop's FactionRelations.lua: once per load (a new game too) the staff's factions take the player's relations with
/// every other faction, both ways, so the player's enemies are the guards' enemies. In Meitou the player's relation is one number, kept in the other
/// faction's row (FactionRelations.Get), so both directions get it. The relations between the staff and the player, and between the two factions of
/// the mod, are not touched. FactionRelations.Add, not Set: it counts a change, which the look census reads. Logged: OS_RELATIONS (counts) and
/// OS_RELATIONS_CHANGED (the factions changed).
/// </summary>
public static class StaffRelations
{
    static readonly string[] Ours = [FurnitureSystem.NpcFactionId, "401-KenshiShop.mod"];

    public static void Copy(World world, PopulationData data)
    {
        if (data.Relations is not { } relations)
        {
            OsLog.Error("RELATIONS_FAIL", "no relation table in this world; the staff keep their own relations");
            return;
        }

        int player = world.Player.Faction;
        var staff = Ours.Select(relations.IndexOf).Where(f => f >= 0).ToHashSet();
        foreach (int own in staff)
        {
            int pairs = 0, hostile = 0, allies = 0;
            var changed = new List<string>();
            for (int other = 0; other < relations.Count; other++)
            {
                if (other == player || staff.Contains(other)) continue;
                pairs++;
                float wanted = relations.Get(other, player), before = relations.Get(own, other), back = relations.Get(other, own);
                if (before != wanted) relations.Add(own, other, wanted - before);
                if (back != wanted) relations.Add(other, own, wanted - back);
                if (relations.IsHostile(own, other)) hostile++;
                if (relations.IsAlly(own, other)) allies++;
                if (before != wanted || back != wanted) changed.Add($"{relations.Record(other).Name} {before:F0}/{back:F0}->{wanted:F0}");
            }

            OsLog.Info("RELATIONS", $"faction={relations.Record(own).Id} pairs={pairs} changed={changed.Count} hostile={hostile} allies={allies}");
            if (changed.Count > 0) OsLog.Info("RELATIONS_CHANGED", $"faction={relations.Record(own).Id} {string.Join("; ", changed)}");
        }
    }
}
