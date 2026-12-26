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
/// machine's own storage (registered through Meitou's internal IndexBuilding; test37: under the storage's own site id), listed as a general storage (13) of the
/// trader's home; Meitou then fills, sells from and restocks them by the template. Logged: OS_STOCK_BOX, OS_STOCK_HOME, OS_STOCK_SHOP, OS_STOCK_FILL.
/// </summary>
public static class StaffStock
{
    static readonly MethodInfo? Index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    // test19 (author 18.12): the bindings are checked once 2 seconds (60 ticks) after they are made, then once a game day.
    const int FirstCheckTicks = 60;
    const double CheckEveryHours = 24;
    /// <summary>The traders' <c>vendors refresh time</c> in OutpostServices.mod (300, 303, 305, 307, 309, 313).</summary>
    const float RefreshHours = 24;
    static readonly Dictionary<string, (long Tick, double Hours)> Due = new(StringComparer.Ordinal);

    /// <summary>
    /// The home with the building's NPC storages as stock containers; the same home when it has them, or when no storage has a machine yet.
    /// test37 (log 14:11, Meitou LockSystem.SyncPlayerBuildings): at every change of the player's buildings Meitou unregisters each fixture
    /// building whose key is no standing player site with the same record, so the old "&lt;site&gt;@os_stock" key went with the next building or
    /// furniture placed (stale=29, then no boxes for the shop's fill). Each storage's fixture is now registered under its own site's id, with
    /// that site's record as host, which SyncPlayerBuildings keeps. test38: a storage Meitou already holds fixtures for (a lock fixture with no grid)
    /// keeps them first in its list, ours after them (Bind).
    /// </summary>
    public static StaffHome.Built Ensure(World world, BuildSite site, StaffHome.Built built, int faction, string building)
    {
        if (built.Home.Fixtures.Count > 0) return built;
        if (Index is null)
        {
            OsLog.Error("STOCK_HOME", $"building={building} site={site.Id} reason=no-IndexBuilding (Meitou changed)");
            return built;
        }

        string key = site.Id + "@os_stock";
        var town = new List<TownFixture>();
        int skipped = 0, registered = 0, engine = 0;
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
            {
                // test38 (log 22:42: Meitou keeps a lock fixture with no grid for 28 of the 29 bar storages): ours joins the storage's list after
                // Meitou's, which stays first and keeps the list (SyncPlayerBuildings reads the first).
                int engineHere = Bind(world, child, Make(id, child, storage, child.Owner));
                if (engineHere > 0) engine++;
                registered++;
            }

            town.Add(new TownFixture(id, child.Record, false, child.Position, yaw)
            {
                Function = TownBuildings.GeneralStorageFunction, StorageWidth = storage.Width, StorageHeight = storage.Height, Floor = child.Floor,
            });
            OsLog.Info("STOCK_BOX", $"building={building} site={site.Id} box={child.Id} record={child.Record} size={storage.Width}x{storage.Height}"
                + $" items={storage.Items.Count}");
        }

        if (town.Count == 0) return built;
        if (registered > 0) Due[key] = (world.Tick + FirstCheckTicks, double.NaN);
        OsLog.Info("STOCK_HOME", $"building={building} site={site.Id} boxes={town.Count} registered={registered} key=own-site"
            + $" player_storages_skipped={skipped} beside_engine_fixtures={engine}");
        return built with { Home = built.Home with { Fixtures = town } };
    }

    /// <summary>
    /// test38: puts the stock fixture into the storage's own list: Meitou's fixtures there (a lock fixture with no grid) stay, first and as they
    /// are (the same objects), ours after them; an old one of ours is replaced. Meitou's public Unregister, then its internal IndexBuilding.
    /// Returns how many of Meitou's fixtures the storage has.
    /// </summary>
    static int Bind(World world, BuildSite child, Fixture ours)
    {
        var kept = world.Fixtures.OfBuilding(child.Id).Where(f => !string.Equals(f.Id, ours.Id, StringComparison.Ordinal)).ToList();
        if (world.Fixtures.OfBuilding(child.Id).Any()) world.Fixtures.Unregister(child.Id);
        Index!.Invoke(world.Fixtures, [child.Id, new List<Fixture>(kept) { ours }]);
        return kept.Count;
    }

    /// <summary>A stock fixture of a storage: under the storage's own site id, that site's record as host (kept by SyncPlayerBuildings).</summary>
    static Fixture Make(string id, BuildSite child, Meitou.Simulation.Items.Inventory storage, int owner) => new()
    {
        Id = id, Building = child.Id, HostRecordId = child.Record, Kind = FixtureKind.Container, RecordId = child.Record, Owner = owner,
        Position = child.Position, Yaw = TownBuildings.YawOf(child.Rotation), Contents = storage, Function = TownBuildings.GeneralStorageFunction,
    };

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

        int stale = 0, rebound = 0, fixtureGoods = 0, machineGoods = 0, missing = 0;
        var fresh = new List<(BuildSite Child, Fixture Fx)>();
        foreach (var tf in home.Fixtures)
        {
            string child = tf.Id[..^"@os_stock".Length];
            var storage = world.Machines.Find(child)?.Storage;
            var fx = world.Fixtures.Find(tf.Id);
            fixtureGoods += fx?.Contents?.Items.Count ?? 0;
            machineGoods += storage?.Items.Count ?? 0;
            if (storage is null || world.Buildings.Find(child) is not { } at) continue;
            if (fx is not null && ReferenceEquals(fx.Contents, storage)) continue;
            stale++;
            if (fx is null) missing++;
            fresh.Add((at, Make(tf.Id, at, storage, at.Owner)));
        }

        OsLog.Info("STOCK_CHECK", $"building={building} home={home.Key} boxes={home.Fixtures.Count} stale={stale} missing={missing}"
            + $" storage_changed={stale - missing} trader_sees={fixtureGoods} in_storages={machineGoods} tick={world.Tick} hours={world.GameHours:F2}"
            + $" next_hours={world.GameHours + CheckEveryHours:F2}");
        if (stale == 0) return;
        if (Index is null)
        {
            OsLog.Error("STOCK_REBIND", $"building={building} reason=no-IndexBuilding (Meitou changed)");
            return;
        }

        foreach (var (child, fx) in fresh)
        {
            Bind(world, child, fx);
            rebound++;
        }

        OsLog.Info("STOCK_REBIND", $"building={building} home={home.Key} stale={stale} rebound={rebound} goods={machineGoods}");
    }

    /// <summary>
    /// test35: a new world (new game or load) starts with no bindings: the static records of the world before (check times,
    /// logged goods and shops) are cleared, so they are not taken for this world's.
    /// </summary>
    public static void NewWorld()
    {
        int stale = Due.Count + LastGoods.Count + Seen.Count;
        Due.Clear();
        LastGoods.Clear();
        Seen.Clear();
        if (stale > 0) OsLog.Info("STOCK_NEW_WORLD", $"cleared={stale}");
    }

    /// <summary>
    /// test32 (leaving the town): the building's stock fixtures go (test37: each storage's own key, Meitou's public Unregister); the goods stay in
    /// the storages.
    /// </summary>
    public static bool Drop(World world, string siteId)
    {
        Due.Remove(siteId + "@os_stock");
        int dropped = 0;
        foreach (var child in world.Buildings.All.ToArray())
        {
            if (!string.Equals(child.Parent, siteId, StringComparison.Ordinal)) continue;
            string id = child.Id + "@os_stock";
            var list = world.Fixtures.OfBuilding(child.Id).ToList();
            if (!list.Any(f => string.Equals(f.Id, id, StringComparison.Ordinal))) continue;
            world.Fixtures.Unregister(child.Id);
            var kept = list.Where(f => !string.Equals(f.Id, id, StringComparison.Ordinal)).ToList();
            if (kept.Count > 0 && Index is not null) Index.Invoke(world.Fixtures, [child.Id, kept]);   // Meitou's own stay
            dropped++;
        }

        return dropped > 0;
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
            // test66 (author 26.12: every shop restocks each day): a save keeps the deadline of its last fill, up to a week ahead under the old
            // template time, so it is brought no further than the template's time from now.
            moved.NextRestockTick = Math.Min(shop.NextRestockTick,
                world.Tick + (long)(RefreshHours / Meitou.Simulation.Bodies.BodySystem.HoursPerTick));
            moved.RestockWaits = shop.RestockWaits;
            squad.Shop = moved;
            OsLog.Info("STOCK_TRANSFER", $"building={building} squad={squad.Id} old_shop={shop.Building ?? "squad"} old_goods={shop.Stock.Items.Count}"
                + $" boxes={moved.Containers.Count} goods={goods} fills={moved.Fills} next_restock_tick={moved.NextRestockTick} saved_restock_tick={shop.NextRestockTick} now={world.Tick}");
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
