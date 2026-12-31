using System.Diagnostics;

namespace ChaoticCEO.Tests;

[Collection("StockTrace")]
public class HubMonitorTests
{
    private const string ClothingHub = "Clothingstore Hub 7 12th Street, Lower Manhattan";
    private const string ImportHub = "Import Hub 11 23rd Street, Industry City";
    private const string GymHub = "Gym Hub 51 2nd Street, Garment District";
    private const string ClothingId = "ba:street_twelfthstreet 7";
    private const string ImportId = "ba:street_twentythirdstreet 11";
    private const string GymId = "ba:street_secondstreet 51";
    private const string Flagship = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Female = "ba:itemname_classiccheapfemaleclothing";
    private const string Soda = "ba:itemname_sodacan";
    private const string Energy = "ba:itemname_energydrink";
    private const string V = LoadLog.Version;

    [Fact]
    public void HubMonitor_tags_load_leftovers_inherited_orphan()
    {
        var lines = new HubMonitor().Observe(68, 3, "load", new[] { Gym(Bags, 9), Gym(Female, 9), Gym(Soda, 2133) });
        Assert.Equal(
            new[]
            {
                "hub.orphan version=" + V + " day=68 hour=3 phase=load node_id=" + GymId + " item_id=" + Bags
                    + " family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse=" + GymHub,
                "hub.orphan version=" + V + " day=68 hour=3 phase=load node_id=" + GymId + " item_id=" + Female
                    + " family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse=" + GymHub,
            },
            Named(lines, "hub.orphan"));
        Assert.Empty(Named(lines, "hub.foreign"));
        Assert.DoesNotContain(lines, line => line.Contains("manual_clear"));
    }

    [Fact]
    public void Harvest_1_25_35_cp04_seven_inherited_piles_are_all_orphans()
    {
        // Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.35. run.manifest named only
        // gym_hub_paperbag=9 while seven foreign piles of 9 sat on two hubs.
        var holds = new List<WarehouseHold> { Gym(Energy, 2274), Gym(Soda, 2133), Cloth(Energy, 9), Cloth(Soda, 9) };
        foreach (var item in Wholesaler.ClothingStoreStock())
        {
            holds.Add(Gym(item, 9));
            holds.Add(Cloth(item, 9));
            holds.Add(Import(item, 207));
        }

        var monitor = new HubMonitor();
        Assert.Equal(7, Named(monitor.Observe(68, 3, "load", holds), "hub.orphan").Count);
        Assert.Empty(Named(monitor.Observe(69, 0, "restock", holds), "hub.foreign"));
        Assert.Equal("inherited_orphan gym_hub_paperbag=9 orphans=7", HubMonitor.Inherited(holds));
    }

    [Fact]
    public void HubMonitor_manifest_counts_orphans_without_gym_bags()
    {
        Assert.Equal("inherited_orphan orphans=1", HubMonitor.Inherited(new[] { Cloth(Soda, 9) }));
        Assert.Equal("", HubMonitor.Inherited(new[] { Import(Soda, 9), Gym(Soda, 9) }));
        Assert.Equal("", HubMonitor.Inherited(null));
    }

    [Fact]
    public void HubMonitor_registers_each_hub_once_with_canonical_id_and_catalog()
    {
        var monitor = new HubMonitor();
        var holds = new[] { Gym(Soda, 5), Import(Soda, 5) };
        var nodes = Named(monitor.Observe(68, 3, "load", holds), "hub.node");
        Assert.Equal(
            "hub.node version=" + V + " day=68 hour=3 phase=load node_id=" + GymId
                + " role=typed family=ba:businesstype_gym catalogSrc=feed catalog=" + Energy + "," + Soda
                + " warehouse=" + GymHub,
            nodes[0]);
        Assert.Contains("role=import family=none catalogSrc=any catalog=all ", nodes[1]);
        Assert.Empty(Named(monitor.Observe(68, 8, "open", holds), "hub.node"));
    }

    [Fact]
    public void HubMonitor_hub_without_a_known_catalog_is_unwired_and_flags_nothing()
    {
        var jewelry = new WarehouseHold("Jewelrystore Hub 3 1st Street, Midtown", "ba:street_firststreet", 3, Soda, 50);
        var lines = new HubMonitor().Observe(68, 3, "load", new[] { jewelry });
        Assert.Contains("role=typed family=ba:businesstype_jewelrystore catalogSrc=feed ", Assert.Single(Named(lines, "hub.node")));
        Assert.Contains("ba:itemname_expensivejewelry", Assert.Single(Named(lines, "hub.node")));
        Assert.DoesNotContain("catalogSrc=unwired", Assert.Single(Named(lines, "hub.node")));
        Assert.Single(Named(lines, "hub.orphan"));
    }

    [Fact]
    public void HubMonitor_recognizes_other_catalogued_hub_names()
    {
        Assert.Equal(BusinessTypes.GiftShop, HubMonitor.FamilyOf(TypedHub.HubName(BusinessTypes.GiftShop) + " 4 1st Street"));
        Assert.Equal("", HubMonitor.FamilyOf(ImportHub));
        Assert.Equal("", HubMonitor.FamilyOf("My Warehouse"));
        Assert.Equal("", HubMonitor.FamilyOf(null));
    }

    [Fact]
    public void HubMonitor_flags_only_the_new_units_added_after_load()
    {
        var monitor = new HubMonitor();
        monitor.Observe(68, 3, "load", new[] { Gym(Bags, 9) });
        var routes = new[] { new RouteRow(ImportHub, GymId, Bags, 40) };
        var map = new HubMap();
        map.AddHub(ImportHub, ImportId);
        var lines = monitor.Observe(69, 2, "truck", new[] { Gym(Bags, 40), Gym(Female, 12) }, routes: routes, map: map);
        var foreign = Named(lines, "hub.foreign");
        Assert.Equal(
            "hub.foreign version=" + V + " day=69 hour=2 phase=truck node_id=" + GymId + " item_id=" + Bags
                + " family=ba:businesstype_gym before=9 after=40 added=31 inherited=9 inbound=" + ImportId
                + " warehouse=" + GymHub,
            foreign[0]);
        Assert.Contains("item_id=" + Female + " family=ba:businesstype_gym before=0 after=12 added=12 inherited=0 inbound=none ", foreign[1]);
        Assert.Empty(Named(monitor.Observe(69, 8, "open", new[] { Gym(Bags, 40), Gym(Female, 12) }), "hub.foreign"));
    }

    [Fact]
    public void HubMonitor_remembers_an_inbound_route_dropped_before_the_snapshot()
    {
        var monitor = new HubMonitor();
        monitor.Observe(68, 3, "load", new[] { Import(Bags, 100), Gym(Soda, 5) }, routes: new[] { new RouteRow(ImportHub, GymId, Bags, 40) });
        var line = Assert.Single(Named(monitor.Observe(69, 2, "restock", new[] { Gym(Soda, 5), Gym(Bags, 40) }), "hub.foreign"));
        Assert.Contains(" inbound=" + ImportId + " ", line);
    }

    [Fact]
    public void HubMonitor_names_an_import_contract_as_inbound()
    {
        var monitor = new HubMonitor();
        monitor.Observe(68, 3, "load", new[] { Gym(Soda, 5) });
        var imports = new[] { new ImportRow(GymHub, "durables", Bags, 100, 71, GymHub) };
        var line = Assert.Single(Named(monitor.Observe(71, 8, "import", new[] { Gym(Bags, 100) }, imports: imports), "hub.foreign"));
        Assert.Contains(" inbound=importer ", line);
    }

    [Fact]
    public void HubMonitor_shrinking_orphan_is_quiet_and_regrowth_is_new()
    {
        var monitor = new HubMonitor();
        monitor.Observe(68, 3, "load", new[] { Gym(Bags, 9), Gym(Soda, 5) });
        Assert.Empty(Named(monitor.Observe(69, 2, "truck", new[] { Gym(Bags, 4), Gym(Soda, 5) }), "hub.foreign"));
        var line = Assert.Single(Named(monitor.Observe(70, 2, "truck", new[] { Gym(Bags, 6) }), "hub.foreign"));
        Assert.Contains("before=4 after=6 added=2 inherited=4 ", line);
        monitor.Observe(71, 2, "truck", new[] { Gym(Soda, 5) });
        line = Assert.Single(Named(monitor.Observe(72, 2, "truck", new[] { Gym(Bags, 3) }), "hub.foreign"));
        Assert.Contains("before=0 after=3 added=3 inherited=0 ", line);
    }

    [Fact]
    public void HubMonitor_family_stock_and_import_hub_growth_are_never_foreign()
    {
        var monitor = new HubMonitor();
        monitor.Observe(68, 3, "load", new[] { Gym(Soda, 5) });
        var lines = monitor.Observe(71, 8, "import", new[] { Gym(Soda, 500), Import(Bags, 900), Import(Soda, 900), Cloth(Female, 300) });
        Assert.Empty(Named(lines, "hub.foreign"));
    }

    [Fact]
    public void HubMonitor_foreign_stock_on_a_hub_opened_after_an_empty_load_is_new()
    {
        var monitor = new HubMonitor();
        Assert.Empty(monitor.Observe(1, 8, "load", Array.Empty<WarehouseHold>()));
        var lines = monitor.Observe(30, 2, "truck", new[] { Gym(Bags, 9) });
        Assert.Empty(Named(lines, "hub.orphan"));
        Assert.Contains("added=9 inherited=0", Assert.Single(Named(lines, "hub.foreign")));
    }

    [Theory]
    [InlineData(100, 0, 5000, 100, "feed_covered")]
    [InlineData(100, 5000, 100, 100, "feed_covered")]
    [InlineData(99, 100, 5000, 100, "shelf_covered")]
    [InlineData(99, 99, 99, 100, "no_donor")]
    [InlineData(99, 99, 100, 100, "stranded_stock")]
    [InlineData(0, 0, 2826, 562, "stranded_stock")]
    public void HubMonitor_rebalance_needs_a_dry_shelf_a_dry_feed_and_a_usable_donor(int feed, int shelf, int donor, int daily, string reason)
    {
        Assert.Equal(reason, HubMonitor.RebalanceReason(feed, shelf, donor, daily));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(129)]
    [InlineData(562)]
    [InlineData(1272)]
    public void HubMonitor_daily_recovers_the_burn_behind_a_smart_target(int daily)
    {
        Assert.Equal(daily, HubMonitor.DailyFromTarget(StoreConnect.SmartTarget(daily)));
    }

    [Fact]
    public void Harvest_1_25_35_day_75_stranded_bags_do_not_prove_a_move()
    {
        // Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.35 day 75. Import Hub held 0 bags
        // and Clothingstore Hub 2826, but the flagship shelf still held 3040.
        var lines = new HubMonitor().Observe(
            75, 1, "restock",
            new[] { Gym(Bags, 9), Cloth(Bags, 2826) },
            new[] { new StockRow(Flagship, Bags, 3040) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 4525) },
            map: Map());
        Assert.Equal(
            "hub.rebalance version=" + V + " day=75 hour=1 phase=restock verdict=none reason=no_stranded_stock"
                + " spokes=1 atRisk=0 needed=0 split=1 action=none",
            Assert.Single(Named(lines, "hub.rebalance")));
    }

    [Fact]
    public void HubMonitor_proven_move_names_donor_feed_and_evidence()
    {
        var lines = new HubMonitor().Observe(
            75, 1, "restock",
            new[] { Cloth(Bags, 2826) },
            new[] { new StockRow(Flagship, Bags, 100) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 4525), new RouteRow(ImportHub, ClothingId, Bags, 4525) },
            map: Map());
        Assert.Equal(
            "hub.rebalance.case version=" + V + " day=75 hour=1 phase=restock store_id=" + Flagship + " item_id=" + Bags
                + " donor_id=" + ClothingId + " feed_id=" + ImportId
                + " shelf=100 feed=0 donor=2826 daily=562 reason=stranded_stock",
            Assert.Single(Named(lines, "hub.rebalance.case")));
        Assert.Contains("verdict=needed reason=stranded_stock spokes=1 atRisk=1 needed=1 split=1 action=report", Assert.Single(Named(lines, "hub.rebalance")));
    }

    [Fact]
    public void HubMonitor_foreign_piles_and_other_families_are_never_donors()
    {
        var map = Map();
        map.AddHub("Fast Food Hub 2 1st Street", "ba:street_firststreet 2");
        var lines = new HubMonitor().Observe(
            75, 1, "restock",
            new[] { Gym(Bags, 5000), new WarehouseHold("Fast Food Hub 2 1st Street", "ba:street_firststreet", 2, Bags, 5000) },
            Array.Empty<StockRow>(),
            new[] { new RouteRow(ImportHub, Flagship, Bags, 805) },
            map: map);
        Assert.Contains("verdict=none reason=no_stranded_stock spokes=1 atRisk=1 needed=0", Assert.Single(Named(lines, "hub.rebalance")));
    }

    [Fact]
    public void HubMonitor_judges_rebalance_once_a_day_after_the_planner()
    {
        var monitor = new HubMonitor();
        var holds = new[] { Import(Bags, 5) };
        Assert.Single(Named(monitor.Observe(68, 3, "load", holds), "hub.rebalance"));
        Assert.Empty(Named(monitor.Observe(68, 8, "open", holds), "hub.rebalance"));
        Assert.Empty(Named(monitor.Observe(69, 2, "truck", holds), "hub.rebalance"));
        Assert.Single(Named(monitor.Observe(69, 2, "restock", holds), "hub.rebalance"));
        Assert.Empty(Named(monitor.Observe(69, 3, "restock", holds), "hub.rebalance"));
    }

    [Fact]
    public void Chain_hub_stock_snapshot_offline_foreign_bug_file_then_rebalance_only_if_needed()
    {
        // Chain: hub.stock snapshot → offline foreign SKU bug file → rebalance only if needed
        // Winner when an inherited pile grows: the added units are foreign, the inherited units stay orphaned.
        StockTrace.Reset();
        var dir = Directory.CreateTempSubdirectory("chaotic-hubmon").FullName;
        try
        {
            var routes = new[] { new RouteRow(ImportHub, Flagship, Bags, 4525) };
            var load = Holds(207, 2826, 9);
            LoadLog.Append(LoadLog.CeoLogPath(dir), StockTrace.ManifestLine(V, false, "cp_04_wh_retail", 68, HubMonitor.Inherited(load)));
            StockTrace.Write(dir, 68, "load", load, new[] { new StockRow(Flagship, Bags, 3040) }, null, routes, null, hour: 3, map: Map());

            var batch = new EdgeBatch(69, 0, "restock", "Live");
            batch.Record(
                EdgeDiff.Apply,
                Array.Empty<Edge>(),
                new[] { new Edge(ImportId, GymId, Bags, 40, 1, EdgeDiff.HubToHub) });
            batch.Flush(dir);

            StockTrace.Write(dir, 69, "restock", Holds(0, 2826, 40), new[] { new StockRow(Flagship, Bags, 3040) }, null, routes, null, hour: 0, map: Map());
            var quiet = Report(dir);
            Assert.Contains("hub.bugs status=bugs orphans=1 foreign=1 rebalance=none", quiet.Output);
            Assert.Contains("| 69 | restock | " + GymId + " | " + Bags + " | 9 | 40 | 31 | 9 | " + ImportId + " |", quiet.File);
            Assert.Contains("route_add", quiet.File);

            StockTrace.Write(dir, 70, "restock", Holds(0, 2826, 40), new[] { new StockRow(Flagship, Bags, 200) }, null, routes, null, hour: 0, map: Map());
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir));
            Assert.Contains("hub.stock version=" + V + " day=70 hour=0 phase=restock warehouse=" + GymHub + " item=" + Bags + " amount=40", log);
            Assert.Contains("day=70 hour=0 phase=restock verdict=needed reason=stranded_stock", log);
            var proven = Report(dir);
            Assert.Contains("foreign=1 rebalance=needed", proven.Output);
            Assert.Contains("| 70 | " + Flagship + " | " + Bags + " | " + ClothingId + " | " + ImportId + " | 200 | 0 | 2826 | 562 |", proven.File);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void HubMonitor_daily_round_trips_for_every_burn_up_to_5000()
    {
        // Missing unit: double rounding in SmartTarget must not shift the recovered burn.
        for (var daily = 1; daily <= 5000; daily++)
        {
            Assert.Equal(daily, HubMonitor.DailyFromTarget(StoreConnect.SmartTarget(daily)));
        }

        Assert.Equal(0, HubMonitor.DailyFromTarget(0));
    }

    [Fact]
    public void Chain_reload_rebaselines_new_foreign_stock_as_inherited()
    {
        // Chain: hub.stock snapshot → offline foreign SKU bug file → rebalance only if needed
        // Missing chain: a second load in the same process starts a fresh baseline.
        StockTrace.Reset();
        var dir = Directory.CreateTempSubdirectory("chaotic-hubmon").FullName;
        try
        {
            var routes = new[] { new RouteRow(ImportHub, Flagship, Bags, 4525) };
            var shelf = new[] { new StockRow(Flagship, Bags, 3040) };
            LoadLog.Append(LoadLog.CeoLogPath(dir), StockTrace.ManifestLine(V, false, "cp_04_wh_retail", 68, ""));
            StockTrace.Write(dir, 68, "load", Holds(5000, 0, 0), shelf, null, routes, null, hour: 3, map: Map());
            StockTrace.Write(dir, 69, "restock", Holds(5000, 0, 20), shelf, null, routes, null, hour: 0, map: Map());
            Assert.Contains("orphans=0 foreign=1 ", Report(dir).Output);

            StockTrace.Reset();
            var again = Holds(5000, 0, 20);
            LoadLog.Append(LoadLog.CeoLogPath(dir), StockTrace.ManifestLine(V, false, "manual", 69, HubMonitor.Inherited(again)));
            StockTrace.Write(dir, 69, "load", again, shelf, null, routes, null, hour: 5, map: Map());
            StockTrace.Write(dir, 70, "restock", again, shelf, null, routes, null, hour: 0, map: Map());
            Assert.Contains("inherited=inherited_orphan gym_hub_paperbag=20 orphans=1", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir)));
            Assert.Contains("status=clean orphans=1 foreign=0 rebalance=none", Report(dir).Output);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    private static List<WarehouseHold> Holds(int import, int clothing, int gym)
    {
        var rows = new List<WarehouseHold>();
        rows.AddRange(RouteDump.CountHolds(ImportHub, "ba:street_twentythirdstreet", 11, Array.Empty<string>(), new[] { new CargoAmount(Bags, import) }));
        rows.AddRange(RouteDump.CountHolds(ClothingHub, "ba:street_twelfthstreet", 7, Array.Empty<string>(), new[] { new CargoAmount(Bags, clothing) }));
        rows.AddRange(RouteDump.CountHolds(GymHub, "ba:street_secondstreet", 51, Array.Empty<string>(), new[] { new CargoAmount(Bags, gym) }));
        return rows;
    }

    private static HubMap Map()
    {
        var map = new HubMap();
        map.AddHub(ImportHub, ImportId);
        map.AddHub(ClothingHub, ClothingId);
        map.AddHub(GymHub, GymId);
        map.AddStore(Flagship, BusinessTypes.ClothingStore);
        return map;
    }

    private static (string Output, string File) Report(string dir)
    {
        var log = LoadLog.CeoLogPath(dir);
        LoadLog.Close(log);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "script", "game_build.py")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var start = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(root!.FullName, "script", "Report-HubBugs.py"));
        start.ArgumentList.Add("--log");
        start.ArgumentList.Add(log);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
        return (output, File.ReadAllText(Path.Combine(dir, "ChaoticCEO", "hub_bugs.md")));
    }

    private static void Cleanup(string dir)
    {
        StockTrace.Reset();
        LoadLog.CloseUnder(dir);
        Directory.Delete(dir, recursive: true);
    }

    private static List<string> Named(IReadOnlyList<string> lines, string name)
    {
        return lines.Where(line => line.StartsWith(name + " ", StringComparison.Ordinal)).ToList();
    }

    private static WarehouseHold Gym(string item, int amount) => new WarehouseHold(GymHub, "ba:street_secondstreet", 51, item, amount);

    private static WarehouseHold Cloth(string item, int amount) => new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, item, amount);

    private static WarehouseHold Import(string item, int amount) => new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, item, amount);
}
