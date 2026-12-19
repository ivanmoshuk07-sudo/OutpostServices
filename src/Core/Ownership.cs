using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>
/// Owners of the mod's buildings and their furniture, as KenshiShop: the building belongs to the NPC faction, its furniture by
/// <see cref="OwnerPolicy"/> (seats and beds of the bar and the waystation 50/50 with the player, the rest NPC). Meitou saves every
/// player-built site as the player's and loads it so (BuildingSave, checked in 0.33 and 0.35), so this runs after the furniture is placed and
/// again once per session for every finished building, after a load included (KenshiShop did the same on every load).
/// A piece is recognised by its record and its position in the building's frame (nearest layout piece of the same record, within
/// <see cref="MatchDistance"/>); pieces that match none (furniture the player placed) keep their owner.
/// </summary>
public sealed class Ownership
{
    const float MatchDistance = 0.5f;

    readonly PopulationData _data;
    readonly MethodInfo? _giveFixtures;
    bool _reportedPath;

    public Ownership(PopulationData data)
    {
        _data = data;
        // FixtureRegistry.GiveFixtures(building, faction) is what Meitou's own property transfer calls: it sets the fixtures' owner and drops
        // the registry's cached owner lists. It is internal, so it is found by name; without it the owners are set one by one (lists may stay stale).
        _giveFixtures = typeof(Meitou.Simulation.Locks.FixtureRegistry).GetMethod("GiveFixtures",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [typeof(string), typeof(int)], null);
    }

    public void Apply(World world, BuildSite site, BuildingEntry entry, int npcFaction, string reason)
    {
        int player = world.Player.Faction;
        int changed = 0;
        int rootBefore = site.Owner;
        if (SetOwner(world, site, npcFaction)) changed++;

        int matched = 0, toPlayer = 0, toNpc = 0, unmatched = 0;
        if (entry.Layout is { } layout)
        {
            var names = layout.Pieces.Select(p => _data.Db.Find(p.Id)?.Name).ToArray();
            var plan = OwnerPolicy.Make(names, entry.Module.SplitSeating);
            var claimed = new bool[layout.Pieces.Count];
            var inverse = Quaternion.Inverse(Quaternion.Normalize(site.Rotation));
            foreach (var child in world.Buildings.All)
            {
                if (!string.Equals(child.Parent, site.Id, StringComparison.Ordinal) || child.Destroyed) continue;

                var local = Vector3.Transform(child.Position - site.Position, inverse);
                int best = -1;
                float bestDistance = MatchDistance;
                for (int i = 0; i < layout.Pieces.Count; i++)
                {
                    if (claimed[i] || !string.Equals(layout.Pieces[i].Id, child.Record, StringComparison.Ordinal)) continue;
                    float d = Vector3.Distance(local, layout.Pieces[i].Position);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }

                if (best < 0)
                {
                    unmatched++;
                    OsLog.Info("OWNER_UNMATCHED", $"building={entry.Module.Name} site={site.Id} child={child.Id} record={child.Record}"
                        + $" local={local.X:F2},{local.Y:F2},{local.Z:F2} owner={child.Owner} action=keep");
                    continue;
                }

                claimed[best] = true;
                matched++;
                bool toPlayerSide = plan.Owners[best] == FurnitureOwner.Player;
                if (toPlayerSide) toPlayer++;
                else toNpc++;
                if (SetOwner(world, child, toPlayerSide ? player : npcFaction)) changed++;
            }

            int missing = claimed.Count(c => !c);
            if (missing > 0)
                OsLog.Info("OWNER_PIECES_MISSING", $"building={entry.Module.Name} site={site.Id} missing={missing} (dismantled or moved)");
        }

        OsLog.Info("OWNER_APPLY", $"building={entry.Module.Name} site={site.Id} reason={reason} root={rootBefore}->{site.Owner}"
            + $" matched={matched} player={toPlayer} npc={toNpc} unmatched={unmatched} changed={changed}"
            + $" player_faction={player} npc_faction={npcFaction}");
    }

    /// <summary>test32 (leaving the town): the building and every piece of it to <paramref name="faction"/>; returns how many changed.</summary>
    public int GiveAll(World world, BuildSite site, int faction)
    {
        int changed = SetOwner(world, site, faction) ? 1 : 0;
        foreach (var child in world.Buildings.All)
            if (string.Equals(child.Parent, site.Id, StringComparison.Ordinal) && !child.Destroyed && SetOwner(world, child, faction)) changed++;
        return changed;
    }

    bool SetOwner(World world, BuildSite site, int faction)
    {
        var fixtures = world.Fixtures.OfBuilding(site.Id);
        bool fixturesDiffer = fixtures.Any(f => f.Owner != faction);
        if (site.Owner == faction && !fixturesDiffer) return false;

        site.Owner = faction;
        string path;
        if (_giveFixtures is not null)
        {
            _giveFixtures.Invoke(world.Fixtures, [site.Id, faction]);
            path = "GiveFixtures";
        }
        else
        {
            foreach (var f in fixtures) f.Owner = faction;
            path = "manual";
        }

        if (!_reportedPath)
        {
            _reportedPath = true;
            OsLog.Info("OWNER_FIXTURE_PATH", $"path={path} (manual = Meitou's GiveFixtures not found; cached owner lists may stay stale)");
        }

        return true;
    }
}
