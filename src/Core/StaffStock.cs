using System.Reflection;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;

namespace OutpostServices.Core;

/// <summary>
/// The trader's stock in the building's storages (test16, author 18.12: in KenshiShop the stock appeared with the storages and was renewed each
/// week). Meitou stocks a housed trader only in its home's stock containers (TradeSystem.MakeShop / Shop.ForBuilding: the home's TownFixtures with
/// HoldsShopStock, their goods the registered Fixture's Contents); a player-built storage keeps its goods as its machine's storage and gets no
/// fixture with a grid (FixtureRegistry.RegisterPlayerBuilding). So each NPC-owned storage of the building gets a fixture whose Contents is that
/// machine's own storage (registered through Meitou's internal IndexBuilding, under "&lt;site&gt;@os_stock"), listed as a general storage (13) of the
/// trader's home; Meitou then fills, sells from and restocks them by the template. Logged: OS_STOCK_BOX, OS_STOCK_HOME, OS_STOCK_SHOP, OS_STOCK_FILL.
/// </summary>
public static class StaffStock
{
    static readonly MethodInfo? Index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly HashSet<string> Registered = new(StringComparer.Ordinal);

    /// <summary>The home with the building's NPC storages as stock containers; the same home when it has them, or when no storage has a machine yet.</summary>
    public static StaffHome.Built Ensure(World world, BuildSite site, StaffHome.Built built, int faction, string building)
    {
        if (built.Home.Fixtures.Count > 0) return built;

        string key = site.Id + "@os_stock";
        var fixtures = new List<Fixture>();
        var town = new List<TownFixture>();
        int skipped = 0;
        foreach (var child in world.Buildings.All)
        {
            if (!string.Equals(child.Parent, site.Id, StringComparison.Ordinal) || child.Destroyed || !child.Complete) continue;
            if (world.Machines.Find(child.Id) is not { Storage: { } storage }) continue;
            if (child.Owner != faction)
            {
                skipped++;
                continue;
            }

            string id = child.Id + "@os_stock";
            float yaw = TownBuildings.YawOf(child.Rotation);
            if (world.Fixtures.Find(id) is null)
                fixtures.Add(new Fixture
                {
                    Id = id, Building = key, Kind = FixtureKind.Container, RecordId = child.Record, Owner = child.Owner,
                    Position = child.Position, Yaw = yaw, Contents = storage, Function = TownBuildings.GeneralStorageFunction,
                });
            town.Add(new TownFixture(id, child.Record, false, child.Position, yaw)
            {
                Function = TownBuildings.GeneralStorageFunction, StorageWidth = storage.Width, StorageHeight = storage.Height, Floor = child.Floor,
            });
            OsLog.Info("STOCK_BOX", $"building={building} site={site.Id} box={child.Id} record={child.Record} size={storage.Width}x{storage.Height}"
                + $" items={storage.Items.Count}");
        }

        if (town.Count == 0) return built;
        if (fixtures.Count > 0)
        {
            if (Index is null)
            {
                OsLog.Error("STOCK_HOME", $"building={building} site={site.Id} reason=no-IndexBuilding (Meitou changed)");
                return built;
            }

            Index.Invoke(world.Fixtures, [key, fixtures]);
            Registered.Add(key);
        }

        OsLog.Info("STOCK_HOME", $"building={building} site={site.Id} boxes={town.Count} registered={fixtures.Count} player_storages_skipped={skipped}");
        return built with { Home = built.Home with { Fixtures = town } };
    }

    /// <summary>
    /// test17 (log 23:02): Meitou made the trader's shop right after the spawn, before the mod gave it a home, so it was a squad shop
    /// (TradeSystem.MakeShop: no home building, a squad stock) and stays one. When the home has stock containers and the shop is not over them, the
    /// shop is dropped; Meitou's next StockSquad makes it over the home's containers and fills them (the squad shop's rolled goods go). OS_STOCK_RESET.
    /// </summary>
    public static void Reset(Meitou.Simulation.Factions.Squad squad, TownBuilding home, string building)
    {
        if (home.Fixtures.Count == 0 || squad.Shop is not { } shop || string.Equals(shop.Building, home.Key, StringComparison.Ordinal)) return;

        OsLog.Info("STOCK_RESET", $"building={building} squad={squad.Id} old_shop={shop.Building ?? "squad"} old_goods={shop.Stock.Items.Count}"
            + $" fills={shop.Fills} home={home.Key} boxes={home.Fixtures.Count}");
        squad.Shop = null;
        Seen.Remove(squad.Id);
    }

    static readonly Dictionary<int, (int Fills, long Next)> Seen = [];

    /// <summary>Logs the trader's shop when it appears and each fill (count of goods in its boxes).</summary>
    public static void Watch(World world, Meitou.Simulation.Factions.Squad squad, string building)
    {
        if (squad.Shop is not { } shop) return;
        if (Seen.TryGetValue(squad.Id, out var was) && was.Fills == shop.Fills && was.Next == shop.NextRestockTick) return;

        int goods = 0;
        foreach (var id in shop.Containers)
            if (world.Fixtures.Find(id) is { Contents: { } grid }) goods += grid.Items.Count;
        OsLog.Info(Seen.ContainsKey(squad.Id) ? "STOCK_FILL" : "STOCK_SHOP", $"building={building} squad={squad.Id} home_shop={shop.Building ?? "-"}"
            + $" boxes={shop.Containers.Count} goods={goods} fills={shop.Fills} next_restock_tick={shop.NextRestockTick} now={world.Tick}");
        Seen[squad.Id] = (shop.Fills, shop.NextRestockTick);
    }
}
