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
    static readonly MethodInfo? Remove = typeof(FixtureRegistry).GetMethod("RemoveBuilding", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly HashSet<string> Registered = new(StringComparer.Ordinal);
    // test19 (author 18.12): the bindings are checked once 2 seconds (60 ticks) after they are made, then once a game day.
    const int FirstCheckTicks = 60;
    const double CheckEveryHours = 24;
    static readonly Dictionary<string, (long Tick, double Hours)> Due = new(StringComparer.Ordinal);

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
            Due[key] = (world.Tick + FirstCheckTicks, double.NaN);
        }

        OsLog.Info("STOCK_HOME", $"building={building} site={site.Id} boxes={town.Count} registered={fixtures.Count} player_storages_skipped={skipped}");
        return built with { Home = built.Home with { Fixtures = town } };
    }

    /// <summary>
    /// test19 (log 23:18: 323 goods at the registration after a load, 0 by tick 60 with nothing done by the mod, while the storages held them in the
    /// game): checks that each stock fixture's Contents is still its machine's storage, once 2 seconds after the registration and then once a game
    /// day; when one is not, the building's fixtures are made again over the machines' storages now (Meitou's internal RemoveBuilding, then
    /// IndexBuilding). OS_STOCK_CHECK, OS_STOCK_REBIND.
    /// </summary>
    public static void Check(World world, BuildSite site, TownBuilding home, string building)
    {
        string key = site.Id + "@os_stock";
        if (home.Fixtures.Count == 0 || !Due.TryGetValue(key, out var due)) return;
        bool firstDue = double.IsNaN(due.Hours);
        if (firstDue ? world.Tick < due.Tick : world.GameHours < due.Hours) return;
        Due[key] = (0, world.GameHours + CheckEveryHours);

        int stale = 0, fixtureGoods = 0, machineGoods = 0;
        var fresh = new List<Fixture>();
        foreach (var tf in home.Fixtures)
        {
            string child = tf.Id[..^"@os_stock".Length];
            var storage = world.Machines.Find(child)?.Storage;
            var fx = world.Fixtures.Find(tf.Id);
            fixtureGoods += fx?.Contents?.Items.Count ?? 0;
            machineGoods += storage?.Items.Count ?? 0;
            if (storage is null) continue;
            if (fx is null || !ReferenceEquals(fx.Contents, storage)) stale++;
            var at = world.Buildings.Find(child);
            fresh.Add(new Fixture
            {
                Id = tf.Id, Building = key, Kind = FixtureKind.Container, RecordId = tf.RecordId, Owner = at?.Owner ?? fx?.Owner ?? -1,
                Position = tf.Position, Yaw = tf.Yaw, Contents = storage, Function = TownBuildings.GeneralStorageFunction,
            });
        }

        OsLog.Info("STOCK_CHECK", $"building={building} home={home.Key} boxes={home.Fixtures.Count} stale={stale} trader_sees={fixtureGoods}"
            + $" in_storages={machineGoods} tick={world.Tick} hours={world.GameHours:F2} next_hours={world.GameHours + CheckEveryHours:F2}");
        if (stale == 0) return;
        if (Remove is null || Index is null)
        {
            OsLog.Error("STOCK_REBIND", $"building={building} reason=no-RemoveBuilding/IndexBuilding (Meitou changed)");
            return;
        }

        Remove.Invoke(world.Fixtures, [world, key]);
        Index.Invoke(world.Fixtures, [key, fresh]);
        OsLog.Info("STOCK_REBIND", $"building={building} home={home.Key} stale={stale} rebound={fresh.Count} goods={machineGoods}");
    }

    /// <summary>
    /// test35: a new world (new game or load) starts with no bindings: the static records of the world before (registered keys, check times,
    /// logged goods and shops) are cleared, so they are not taken for this world's.
    /// </summary>
    public static void NewWorld()
    {
        int stale = Registered.Count + Due.Count + LastGoods.Count + Seen.Count;
        Registered.Clear();
        Due.Clear();
        LastGoods.Clear();
        Seen.Clear();
        if (stale > 0) OsLog.Info("STOCK_NEW_WORLD", $"cleared={stale}");
    }

    /// <summary>test32 (leaving the town): the building's stock fixtures go (Meitou's internal RemoveBuilding); the goods stay in the storages.</summary>
    public static bool Drop(World world, string siteId)
    {
        string key = siteId + "@os_stock";
        Due.Remove(key);
        bool had = Registered.Remove(key) | world.Fixtures.OfBuilding(key).Any();
        if (!had || Remove is null) return false;
        Remove.Invoke(world.Fixtures, [world, key]);
        return true;
    }

    /// <summary>
    /// The trader's shop over the home's stock containers. Meitou makes it as a squad shop when it is made, or restored from a save, before the mod
    /// gives the squad its home (TradeSystem.MakeShop, ShopSave: no home building then), and keeps it so. test17 dropped it every time; after a load
    /// that made Meitou roll a new first fill over the saved goods (log 23:08). test18: while the containers hold goods (a load), the shop moves onto
    /// them keeping its fill count, restock time and wait, as Meitou moves a shop to a squad's new home (TradeSystem.MovedShop): OS_STOCK_TRANSFER;
    /// while they are empty (just built), it is dropped so Meitou makes it over them and fills them: OS_STOCK_RESET.
    /// </summary>
    public static void Reset(World world, Meitou.Simulation.Factions.Squad squad, TownBuilding home, string building)
    {
        if (home.Fixtures.Count == 0 || squad.Shop is not { } shop || string.Equals(shop.Building, home.Key, StringComparison.Ordinal)) return;

        int goods = Goods(world, home);
        if (goods > 0 && Meitou.Simulation.Trading.Shop.ForBuilding(home, shop.Terms) is { } moved)
        {
            moved.Fills = shop.Fills;
            moved.NextRestockTick = shop.NextRestockTick;
            moved.RestockWaits = shop.RestockWaits;
            squad.Shop = moved;
            OsLog.Info("STOCK_TRANSFER", $"building={building} squad={squad.Id} old_shop={shop.Building ?? "squad"} old_goods={shop.Stock.Items.Count}"
                + $" boxes={moved.Containers.Count} goods={goods} fills={moved.Fills} next_restock_tick={moved.NextRestockTick} now={world.Tick}");
            return;
        }

        OsLog.Info("STOCK_RESET", $"building={building} squad={squad.Id} old_shop={shop.Building ?? "squad"} old_goods={shop.Stock.Items.Count}"
            + $" fills={shop.Fills} home={home.Key} boxes={home.Fixtures.Count} goods={goods}");
        squad.Shop = null;
        Seen.Remove(squad.Id);
    }

    /// <summary>The items in the home's stock containers (registered ones).</summary>
    static int Goods(World world, TownBuilding home)
    {
        int goods = 0;
        foreach (var f in home.Fixtures)
            if (world.Fixtures.Find(f.Id) is { Contents: { } grid }) goods += grid.Items.Count;
        return goods;
    }

    static readonly Dictionary<string, int> LastGoods = new(StringComparer.Ordinal);

    /// <summary>Logs the items in the home's stock containers whenever their count changes, with the tick (OS_STOCK_GOODS).</summary>
    public static void WatchGoods(World world, TownBuilding home, string building)
    {
        if (home.Fixtures.Count == 0) return;
        int goods = Goods(world, home);
        bool known = LastGoods.TryGetValue(home.Key, out int was);
        if (known && was == goods) return;
        LastGoods[home.Key] = goods;
        OsLog.Info("STOCK_GOODS", $"building={building} home={home.Key} goods={goods} was={(known ? was.ToString() : "-")} tick={world.Tick}"
            + $" hours={world.GameHours:F2}");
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
        // test20: a real fill (the fill count grew) is OS_STOCK_FILL; only the restock tick changed (a load counts ticks anew) is OS_STOCK_SCHEDULE.
        string kind = !Seen.TryGetValue(squad.Id, out var before) ? "STOCK_SHOP" : shop.Fills != before.Fills ? "STOCK_FILL" : "STOCK_SCHEDULE";
        OsLog.Info(kind, $"building={building} squad={squad.Id} home_shop={shop.Building ?? "-"}"
            + $" boxes={shop.Containers.Count} goods={goods} fills={shop.Fills} next_restock_tick={shop.NextRestockTick} now={world.Tick}");
        Seen[squad.Id] = (shop.Fills, shop.NextRestockTick);
    }
}
