using System.Numerics;
using System.Text.Json;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace OutpostServices.Core;

/// <summary>One AI node of a building (KenshiShop PostData): kind 0 shopkeeper, 1 general, 2 guard post; relative to the building.</summary>
public sealed record StaffNode(int Index, int Kind, int Floor, Vector3 Position, Quaternion Rotation);

/// <summary>
/// The home a staff squad is given: the mod's building as a town building (<see cref="TownBuilding"/>, as Meitou makes for the player's own
/// squads, SquadAutonomy.Built), with the shop/bar flags of the module and spots of its own: the vanilla layout's shopkeeper, general and guard
/// nodes KenshiShop used (posts.json), the beds among its furniture, and its chairs and workplaces as furniture spots. Meitou's AI takes a squad's
/// <c>HomeBuilding</c> as its home when the building is not the player's (AiSystem.AssignHome), which is the vanilla way a barman keeps to his
/// bar and guards to their posts. Positions are absolute (as a town building's), yaws from <see cref="TownBuildings.YawOf"/>.
/// </summary>
public static class StaffHome
{
    public static IReadOnlyList<StaffNode> LoadNodes(string path)
    {
        if (!File.Exists(path)) return [];
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var list = new List<StaffNode>();
        foreach (var n in doc.RootElement.GetProperty("nodes").EnumerateArray())
        {
            var p = n.GetProperty("p");
            var q = n.GetProperty("q");
            list.Add(new StaffNode(n.GetProperty("index").GetInt32(), n.GetProperty("kind").GetInt32(), n.GetProperty("floor").GetInt32(),
                new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()),
                new Quaternion(q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[0].GetSingle())));
        }

        return list;
    }

    public sealed record Built(TownBuilding Home, int Shopkeeper, int General, int Guard, int Beds, int Furniture);

    /// <summary>How many guard posts the floor has (KenshiShop PostData).</summary>
    public static int GuardPosts(BuildingEntry entry, int floor) => entry.Nodes.Count(n => n.Kind == 2 && n.Floor == floor);

    /// <param name="guardFloor">Set: only the guard posts of that floor, no other spots (one guard per floor); null: every spot.</param>
    /// <param name="post">With <paramref name="guardFloor"/>: only that one post of the floor's list (KenshiShop's PostDuty moved a guard to the
    /// next post of his floor every 30 game minutes); null: all of the floor's posts.</param>
    public static Built Build(World world, PopulationData data, BuildSite site, BuildingEntry entry, int? guardFloor = null, int? post = null)
    {
        var spots = new List<HomeSpot>();
        int shop = 0, general = 0, guard = 0, beds = 0;
        var r = Quaternion.Normalize(site.Rotation);
        var nodes = guardFloor is { } floor ? entry.Nodes.Where(n => n.Kind == 2 && n.Floor == floor).ToList() : entry.Nodes.ToList();
        if (post is { } p && nodes.Count > 0) nodes = [nodes[p % nodes.Count]];
        foreach (var node in nodes)
        {
            var kind = node.Kind switch { 0 => HomeSpotKind.Shopkeeper, 2 => HomeSpotKind.Guard, _ => HomeSpotKind.General };
            if (kind == HomeSpotKind.Shopkeeper) shop++;
            else if (kind == HomeSpotKind.Guard) guard++;
            else general++;
            // As Meitou lays a layout's node (TownBuildingContents.LaySpot): a node marker looks along its local -X, so its yaw is a quarter turn back
            // (test6: guards faced the wrong way without it); its node type and floor ride on the spot.
            spots.Add(new HomeSpot(kind, site.Position + Vector3.Transform(node.Position, r), TownBuildings.YawOf(r * node.Rotation) - MathF.PI / 2)
            {
                NodeType = node.Kind,
                Floor = node.Floor,
            });
        }

        var furniture = new List<HomeSpot>();
        var bedCache = new Dictionary<string, bool>();
        foreach (var child in guardFloor is null ? world.Buildings.All : [])
        {
            if (!string.Equals(child.Parent, site.Id, StringComparison.Ordinal) || child.Destroyed || !child.Complete) continue;
            if (data.Db.Find(child.Record) is not { } record) continue;

            float yaw = TownBuildings.YawOf(child.Rotation);
            if (TownBuildings.IsBed(data.Db, record, bedCache))
            {
                // 24-hour staff (bar, waystation) gets no beds in its home, so the AI gives it no sleep there.
                if (!entry.Module.StaffSleeps) continue;
                spots.Add(new HomeSpot(HomeSpotKind.Bed, child.Position, yaw) { Record = child.Record, Rotation = child.Rotation, Floor = child.Floor });
                beds++;
            }
            else if (TownBuildings.FurnitureSpot(data.Db, record, child.Position, yaw) is { } seat)
            {
                furniture.Add(seat);
            }
        }

        var home = new TownBuilding(site.Id, site.Record, site.Name, site.Position, TownBuildings.YawOf(r), entry.Module.IsShop, entry.Module.IsBar, spots)
        {
            RuntimeKey = site.Id,
            Zone = site.Zone,
            HasInterior = true,
            Furniture = furniture,
        };
        return new Built(home, shop, general, guard, beds, furniture.Count);
    }
}
