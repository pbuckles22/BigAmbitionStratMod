using System.Collections.Generic;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection("StockTrace")]
public class StockTraceTests
{
    private const string ClothingHub = "Clothingstore Hub 7 12th Street, Lower Manhattan";
    private const string ImportHub = "Import Hub 11 23rd Street, Industry City";
    private const string GymHub = "Gym Hub 51 2nd Street, Garment District";
    private const string Flagship = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Female = "ba:itemname_classiccheapfemaleclothing";
    private const string Soda = "ba:itemname_sodacan";

    [Fact]
    public void StockTrace_tracks_hubs_flagship_and_factory_skips_apartment_and_office()
    {
        Assert.True(StockTrace.TracksStock(BusinessTypes.Warehouse, "Import Hub"));
        Assert.True(StockTrace.TracksStock(BusinessTypes.Factory, "Jewelry Factory"));
        Assert.True(StockTrace.TracksStock(BusinessTypes.ClothingStore, "Fifth Avenue"));
        Assert.True(StockTrace.TracksStock(BusinessTypes.Gym, "Gym"));
        Assert.False(StockTrace.TracksStock(BusinessTypes.Headquarters, "HQ"));
        Assert.False(StockTrace.TracksStock(BusinessTypes.LawFirm, "Law"));
        Assert.False(StockTrace.TracksStock(BusinessTypes.Empty, ""));
        Assert.False(StockTrace.TracksStock("", "Apartment"));
        Assert.False(StockTrace.TracksStock(null, "Apartment"));
    }

    [Fact]
    public void Chain_hour_clock_tracks_flagship_stock_and_skips_office_cargo()
    {
        // Chain: hour clock due → tracked clothing store → office cargo stays out of the snapshot
        Assert.True(StockTrace.NeedScan(79, "open"));
        Assert.True(StockTrace.TracksStock(BusinessTypes.ClothingStore, "Fifth Avenue"));
        Assert.False(StockTrace.TracksStock(BusinessTypes.Headquarters, "HQ"));
        var line = StockTrace.HubLine(79, ImportHub, Bags, 1560, hour: 8, phase: "open");
        Assert.Contains(" warehouse=" + ImportHub, line);
        Assert.Contains(" amount=1560", line);
        Assert.Contains(" phase=open", line);
    }

    [Fact]
    public void Hub_stock_line_stamps_hour_and_phase_not_ambiguous_when()
    {
        var line = StockTrace.HubLine(69, ImportHub, Bags, 207, hour: 8, phase: "open");
        Assert.Equal(
            "hub.stock version=" + LoadLog.Version
                + " day=69 hour=8 phase=open warehouse=" + ImportHub
                + " item=" + Bags
                + " amount=207",
            line);
        Assert.DoesNotContain("when=open", line);
        Assert.Contains("hour=8", line);
        Assert.Contains("phase=open", line);
    }

    [Fact]
    public void Run_manifest_line_names_version_checkpoint_load_day_and_inherited_orphan()
    {
        var line = StockTrace.ManifestLine(
            version: LoadLog.Version,
            dirty: false,
            checkpoint: "cp_04_wh_retail",
            loadDay: 68,
            inherited: "inherited_orphan gym_hub_paperbag=9");
        Assert.Equal(
            "run.manifest version=" + LoadLog.Version
                + " dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            line);
        Assert.Contains("inherited=inherited_orphan gym_hub_paperbag=9", line);
        Assert.DoesNotContain("manual_clear", line);
    }

    [Fact]
    public void Restock_ordered_line_splits_start_refresh_zeroed_and_held()
    {
        var start = Restock.OrderedLine(69, ImportHub, "durables", 3482, "start");
        var refresh = Restock.OrderedLine(70, ImportHub, "durables", 6040, "refresh");
        var zeroed = Restock.OrderedLine(71, ImportHub, "durables", 0, "zeroed");
        var held = Restock.OrderedLine(72, ImportHub, "durables", 0, "held");
        Assert.StartsWith("restock.ordered ", start);
        Assert.Contains("kind=start", start);
        Assert.Contains("kind=refresh", refresh);
        Assert.Contains("kind=zeroed", zeroed);
        Assert.Contains("kind=held", held);
        Assert.Contains("amount=3482", start);
        Assert.DoesNotContain("kind=start", refresh);
    }

    [Fact]
    public void Hub_stock_line_names_warehouse_item_amount_and_when()
    {
        var line = StockTrace.HubLine(69, ImportHub, Bags, 207, "open");
        Assert.Equal(
            "hub.stock version=" + LoadLog.Version
                + " day=69 hour=8 phase=open warehouse=" + ImportHub
                + " item=" + Bags
                + " amount=207",
            line);
        Assert.Contains("amount=207", line);
        Assert.DoesNotContain("amount=0", line);
    }

    [Fact]
    public void Hub_stock_line_keeps_zero_paper_bags_so_a_dry_hub_stays_visible()
    {
        var line = StockTrace.HubLine(70, ImportHub, Bags, 0, "open");
        Assert.Contains("item=" + Bags, line);
        Assert.Contains("amount=0", line);
        Assert.Contains("warehouse=" + ImportHub, line);
    }

    [Fact]
    public void Store_stock_line_names_place_item_and_amount()
    {
        var line = StockTrace.StoreLine(72, Flagship, Bags, 0, "open");
        Assert.Equal(
            "store.stock version=" + LoadLog.Version
                + " day=72 hour=8 phase=open store=" + Flagship
                + " item=" + Bags
                + " amount=0",
            line);
        Assert.Contains("amount=0", line);
        Assert.DoesNotContain("amount=1898", line);
    }

    [Fact]
    public void Store_register_line_names_each_register_bag_count()
    {
        var line = StockTrace.RegisterLine(72, Flagship, "reg-2", 0, "open");
        Assert.Equal(
            "store.register version=" + LoadLog.Version
                + " day=72 hour=8 phase=open store=" + Flagship
                + " register=reg-2 bags=0",
            line);
        Assert.Contains("bags=0", line);
        Assert.DoesNotContain("bags=1898", line);
    }

    [Fact]
    public void Route_plan_line_names_warehouse_destination_item_and_target()
    {
        var line = StockTrace.RouteLine(69, ImportHub, Flagship, Bags, 1039, "open");
        Assert.Equal(
            "route.plan version=" + LoadLog.Version
                + " day=69 hour=8 phase=open warehouse=" + ImportHub
                + " destination=" + Flagship
                + " item=" + Bags
                + " target=1039",
            line);
        Assert.Contains("target=1039", line);
        Assert.DoesNotContain(GymHub, line);
    }

    [Fact]
    public void Import_sku_line_names_contract_amount_next_day_and_assigned_hub()
    {
        var line = StockTrace.ImportLine(
            71,
            ImportHub,
            "clothing",
            Bags,
            1898,
            next: 71,
            assigned: ImportHub,
            when: "open");
        Assert.Equal(
            "import.sku version=" + LoadLog.Version
                + " day=71 hour=8 phase=open warehouse=" + ImportHub
                + " family=clothing item=" + Bags
                + " amount=1898 next=71 assigned=" + ImportHub,
            line);
        Assert.Contains("amount=1898", line);
        Assert.Contains("next=71", line);
    }

    [Fact]
    public void Import_sku_delivered_line_names_the_inbound_sku_not_the_family_total()
    {
        var line = StockTrace.ImportDeliveredLine(72, ImportHub, Bags, 1898);
        Assert.Equal(
            "import.sku.delivered version=" + LoadLog.Version
                + " day=72 warehouse=" + ImportHub
                + " item=" + Bags
                + " amount=1898 call=Entities.ImportPartnership.DoDeliveries",
            line);
        Assert.Contains("item=" + Bags, line);
        Assert.Contains("amount=1898", line);
        Assert.DoesNotContain("amount=6367", line);
    }

    [Fact]
    public void Stock_delta_line_names_before_after_and_signed_change()
    {
        var line = StockTrace.DeltaLine(72, ImportHub, Bags, before: 0, after: 1898, "open");
        Assert.Equal(
            "stock.delta version=" + LoadLog.Version
                + " day=72 hour=8 phase=open place=" + ImportHub
                + " item=" + Bags
                + " before=0 after=1898 delta=1898",
            line);
        Assert.Contains("delta=1898", line);
        Assert.DoesNotContain("delta=0", line);
    }

    [Fact]
    public void Factory_stock_line_names_factory_item_and_amount()
    {
        var line = StockTrace.FactoryLine(69, "Factory 3 23rd Street, Industry City", "ba:itemname_goldnecklace", 120, "open");
        Assert.Equal(
            "factory.stock version=" + LoadLog.Version
                + " day=69 hour=8 phase=open factory=Factory 3 23rd Street, Industry City"
                + " item=ba:itemname_goldnecklace amount=120",
            line);
        Assert.Contains("amount=120", line);
    }

    [Fact]
    public void Truck_stock_line_names_vehicle_item_and_carried_amount()
    {
        var line = StockTrace.TruckLine(69, "truck-1", Bags, 40, "restock");
        Assert.Equal(
            "truck.stock version=" + LoadLog.Version
                + " day=69 hour=0 phase=restock truck=truck-1 item=" + Bags
                + " amount=40",
            line);
        Assert.Contains("amount=40", line);
        Assert.DoesNotContain("carried=0", line);
    }

    [Fact]
    public void Truck_stock_line_stamps_hour_2_on_the_truck_phase()
    {
        // Missing unit: 02:00 dispatch snapshot uses hour=2 phase=truck.
        Assert.Equal(2, StockTrace.HourForPhase("truck"));
        var line = StockTrace.TruckLine(69, "truck-1", Bags, 40, hour: 2, phase: "truck");
        Assert.Equal(
            "truck.stock version=" + LoadLog.Version
                + " day=69 hour=2 phase=truck truck=truck-1 item=" + Bags
                + " amount=40",
            line);
        Assert.Contains("hour=2", line);
        Assert.Contains("phase=truck", line);
        Assert.DoesNotContain("when=open", line);
    }

    [Fact]
    public void Store_sold_line_names_yesterday_units_for_the_sku()
    {
        var line = StockTrace.SoldLine(69, Flagship, Bags, 118, "open");
        Assert.Equal(
            "store.sold version=" + LoadLog.Version
                + " day=69 hour=8 phase=open store=" + Flagship
                + " item=" + Bags
                + " amount=118",
            line);
        Assert.Contains("amount=118", line);
        Assert.DoesNotContain("amount=0", line);
    }

    [Fact]
    public void Snapshot_skips_zero_non_bag_rows_and_keeps_zero_paper_bags()
    {
        var lines = StockTrace.SnapshotLines(
            70,
            "open",
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 0),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Soda, 0),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
            },
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1155, 71, ImportHub) });
        Assert.Contains(StockTrace.HubLine(70, ImportHub, Bags, 0, "open"), lines);
        Assert.Contains(StockTrace.HubLine(70, GymHub, Bags, 9, "open"), lines);
        Assert.Contains(StockTrace.HubLine(70, ClothingHub, Female, 200, "open"), lines);
        Assert.DoesNotContain(StockTrace.HubLine(70, ImportHub, Soda, 0, "open"), lines);
        Assert.Contains(StockTrace.StoreLine(70, Flagship, Bags, 0, "open"), lines);
        Assert.Contains(StockTrace.RegisterLine(70, Flagship, "reg-1", 0, "open"), lines);
        Assert.Contains(StockTrace.RouteLine(70, ImportHub, Flagship, Bags, 1039, "open"), lines);
        Assert.Contains(
            StockTrace.ImportLine(70, ImportHub, "clothing", Bags, 1155, 71, ImportHub, "open"),
            lines);
    }

    [Fact]
    public void Deltas_emit_only_when_the_same_place_and_item_changed()
    {
        var before = new Dictionary<string, int>
        {
            [StockTrace.Key(ImportHub, Bags)] = 207,
            [StockTrace.Key(Flagship, Bags)] = 0,
        };
        var after = new Dictionary<string, int>
        {
            [StockTrace.Key(ImportHub, Bags)] = 0,
            [StockTrace.Key(Flagship, Bags)] = 0,
            [StockTrace.Key(ClothingHub, Bags)] = 9,
        };
        var lines = StockTrace.Deltas(70, "open", before, after);
        Assert.Contains(StockTrace.DeltaLine(70, ImportHub, Bags, 207, 0, "open"), lines);
        Assert.Contains(StockTrace.DeltaLine(70, ClothingHub, Bags, 0, 9, "open"), lines);
        Assert.DoesNotContain(StockTrace.DeltaLine(70, Flagship, Bags, 0, 0, "open"), lines);
    }

    [Fact]
    public void Write_emits_stock_delta_on_the_next_when_after_the_baseline()
    {
        StockTrace.Reset();
        using var dir = new TempDump();
        StockTrace.Write(
            dir.Path,
            69,
            "open",
            new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207) },
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1065, 71, ImportHub) });
        StockTrace.Write(
            dir.Path,
            72,
            "open",
            new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 1898) },
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1898, 78, ImportHub) });
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains(StockTrace.DeltaLine(72, ImportHub, Bags, 207, 1898, "open"), log);
        Assert.DoesNotContain(StockTrace.DeltaLine(72, Flagship, Bags, 0, 0, "open"), log);
        StockTrace.Reset();
    }

    [Fact]
    public void Write_appends_named_stock_lines_once_per_day_and_when()
    {
        StockTrace.Reset();
        using var dir = new TempDump();
        var holds = new[]
        {
            new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
            new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
        };
        StockTrace.Write(
            dir.Path,
            69,
            "open",
            holds,
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1065, 71, ImportHub) });
        StockTrace.Write(
            dir.Path,
            69,
            "open",
            holds,
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1065, 71, ImportHub) });
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains("hub.stock version=" + LoadLog.Version + " day=69 hour=8 phase=open warehouse=" + ImportHub, log);
        Assert.Contains("store.stock version=" + LoadLog.Version + " day=69 hour=8 phase=open store=" + Flagship, log);
        Assert.Contains("store.register version=" + LoadLog.Version + " day=69 hour=8 phase=open store=" + Flagship, log);
        Assert.Contains("route.plan version=" + LoadLog.Version + " day=69 hour=8 phase=open warehouse=" + ImportHub, log);
        Assert.Contains("import.sku version=" + LoadLog.Version + " day=69 hour=8 phase=open warehouse=" + ImportHub, log);
        Assert.Equal(1, Count(log, "hub.stock version=" + LoadLog.Version + " day=69 hour=8 phase=open warehouse=" + ImportHub + " item=" + Bags));
        StockTrace.Reset();
    }

    [Fact]
    public void NeedScan_is_true_until_that_day_and_phase_write()
    {
        StockTrace.Reset();
        using var dir = new TempDump();
        Assert.True(StockTrace.NeedScan(71, "import"));
        Assert.True(StockTrace.NeedScan(71, "open"));
        StockTrace.Write(
            dir.Path,
            71,
            "import",
            new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 1947) },
            new[] { new StockRow(Flagship, Bags, 1179) },
            new[] { new RegisterRow(Flagship, "reg-1", 981) },
            null,
            null,
            hour: 8);
        Assert.False(StockTrace.NeedScan(71, "import"));
        Assert.True(StockTrace.NeedScan(71, "open"));
        StockTrace.Reset();
    }

    [Fact]
    public void Chain_hour_eight_clock_scans_once_then_writes_import_and_open()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: hour 8 writes phase=import and phase=open from one pending scan set.
        StockTrace.Reset();
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 1947) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.Equal(1947, importBags.Amount);

        Assert.Equal(new[] { "import", "open" }, FlagshipOpen.ClockPhases(8));
        Assert.Equal(new[] { "import", "open" }, StockTrace.PendingPhases(71, FlagshipOpen.ClockPhases(8)));

        var holds = new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, importBags.Amount) };
        var stores = new[] { new StockRow(Flagship, Bags, 1179) };
        var registers = new[] { new RegisterRow(Flagship, "reg-1", 981) };
        StockTrace.Write(dir.Path, 71, "import", holds, stores, registers, null, null, hour: 8);
        Assert.Equal(new[] { "open" }, StockTrace.PendingPhases(71, FlagshipOpen.ClockPhases(8)));
        StockTrace.Write(dir.Path, 71, "open", holds, stores, registers, null, null, hour: 8);
        Assert.Empty(StockTrace.PendingPhases(71, FlagshipOpen.ClockPhases(8)));

        var open = FlagshipOpen.Record(
            dir.Path, 71, "ba:street_fifthavenue", 57, true, 641, true, "8-22", 18.5m,
            hour: 8, openHour: 8, regBags: 981, totalBags: 1179);
        Assert.Contains("hour=8", open);
        Assert.Contains("totalBags=1179", open);
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Equal(1, Count(log, "hub.stock version=" + LoadLog.Version + " day=71 hour=8 phase=import warehouse=" + ImportHub + " item=" + Bags));
        Assert.Equal(1, Count(log, "hub.stock version=" + LoadLog.Version + " day=71 hour=8 phase=open warehouse=" + ImportHub + " item=" + Bags));
        StockTrace.Reset();
        FlagshipOpen.Reset();
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_2_import_hub_bags_returned_while_registers_stayed_zero()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.2. Import Hub paper bags
        // jumped to 1898 on day 72 while flagship registers stayed at 0. The log
        // named family import.delivered=6367 and hub.paperbag, not per-SKU inbound,
        // store on-hand, or overnight stock.delta.
        var day69Open = "retail.open version=1.25.31.2 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=396 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day69Hub = "hub.paperbag version=1.25.31.2 day=69 warehouse=Import Hub 11 23rd Street, Industry City amount=207 when=open";
        var day71Open = "retail.open version=1.25.31.2 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=653 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day71Sales = "spend.store version=1.25.31.2 day=71 street=ba:street_fifthavenue number=57 kind=retail sales=0";
        var day72Open = "retail.open version=1.25.31.2 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=603 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day72Hub = "hub.paperbag version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City amount=1898 when=open";
        var day72Delivered = "import.delivered version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City amount=6367 call=Entities.ImportPartnership.DoDeliveries";
        var day72Contract = "restock.contract version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City family=clothing active=true next=78 modify=true paperbag=1898 assigned=Import Hub 11 23rd Street, Industry City when=open";
        Assert.Contains("totalBags=0", day69Open);
        Assert.Contains("amount=207", day69Hub);
        Assert.Contains("totalBags=0", day71Open);
        Assert.Contains("sales=0", day71Sales);
        Assert.Contains("totalBags=0", day72Open);
        Assert.Contains("amount=1898", day72Hub);
        Assert.Contains("amount=6367", day72Delivered);
        Assert.Contains("paperbag=1898", day72Contract);
        Assert.DoesNotContain("hub.stock", day72Hub);
        Assert.DoesNotContain("import.sku.delivered", day72Delivered);
        Assert.DoesNotContain("store.register", day72Open);
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_3_open_bags_zero_while_hub_still_holds_paperbags()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.3.
        // Day 69 flagship paper bags 70→0 while Import Hub still held 207.
        // Day 71 opened dry. Day 72 retail.open logged totalBags=0, then
        // store.register later the same morning read bags=1000.
        var day69Open = "retail.open version=1.25.31.3 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=394 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day69Hub = "hub.stock version=1.25.31.3 day=69 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=207 when=open";
        var day69Delta = "stock.delta version=1.25.31.3 day=69 place=ba:street_fifthavenue 57 item=ba:itemname_paperbag before=70 after=0 delta=-70 when=open";
        var day71Open = "retail.open version=1.25.31.3 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=671 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day71Sales = "spend.store version=1.25.31.3 day=71 street=ba:street_fifthavenue number=57 kind=retail sales=0";
        var day72Open = "retail.open version=1.25.31.3 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=610 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day72Register = "store.register version=1.25.31.3 day=72 store=ba:street_fifthavenue 57 register=QEjlYyMwXk+H14mLmd1s6A== bags=1000 when=open";
        var day72Delivered = "import.sku.delivered version=1.25.31.3 day=72 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=668 call=Entities.ImportPartnership.DoDeliveries";
        Assert.Contains("totalBags=0", day69Open);
        Assert.Contains("amount=207", day69Hub);
        Assert.Contains("delta=-70", day69Delta);
        Assert.Contains("totalBags=0", day71Open);
        Assert.Contains("sales=0", day71Sales);
        Assert.Contains("totalBags=0", day72Open);
        Assert.Contains("bags=1000", day72Register);
        Assert.Contains("amount=668", day72Delivered);
    }

    [Fact]
    public void Chain_holds_then_hub_stock_then_overnight_delta_then_register_bags()
    {
        // Chain: Holds count → hub.stock snapshot → stock.delta overnight → store.register bags
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });
        var holds = RouteDump.CountHolds(
            ImportHub,
            "ba:street_twentythirdstreet",
            11,
            new[] { "ba:itemname_storagepallet" },
            new[] { new CargoAmount(Bags, 207) });
        var importBags = Assert.Single(holds);
        Assert.Equal(207, importBags.Amount);

        var open69 = StockTrace.SnapshotLines(
            69,
            "open",
            new[]
            {
                importBags,
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            },
            new[] { new StockRow(Flagship, Bags, 0) },
            new[] { new RegisterRow(Flagship, "reg-1", 0) },
            new[] { new RouteRow(ImportHub, Flagship, Bags, 1039) },
            new[] { new ImportRow(ImportHub, "clothing", Bags, 1065, 71, ImportHub) });
        Assert.Contains(StockTrace.HubLine(69, ImportHub, Bags, 207, "open"), open69);
        Assert.Contains(StockTrace.HubLine(69, GymHub, Bags, 9, "open"), open69);
        Assert.Contains(StockTrace.RegisterLine(69, Flagship, "reg-1", 0, "open"), open69);

        var before = StockTrace.Amounts(
            new[] { importBags },
            new[] { new StockRow(Flagship, Bags, 0) });
        var afterHold = Assert.Single(
            RouteDump.CountHolds(
                ImportHub,
                "ba:street_twentythirdstreet",
                11,
                new[] { "ba:itemname_storagepallet" },
                new[] { new CargoAmount(Bags, 1898) }));
        var after = StockTrace.Amounts(
            new[] { afterHold },
            new[] { new StockRow(Flagship, Bags, 0) });
        var deltas = StockTrace.Deltas(72, "open", before, after);
        Assert.Contains(StockTrace.DeltaLine(72, ImportHub, Bags, 207, 1898, "open"), deltas);
        Assert.DoesNotContain(StockTrace.DeltaLine(72, Flagship, Bags, 0, 0, "open"), deltas);

        var register = StockTrace.RegisterLine(72, Flagship, "reg-1", 0, "open");
        Assert.Contains("bags=0", register);
        Assert.Contains(Flagship, register);
        Assert.DoesNotContain("bags=1898", register);
    }

    [Fact]
    public void Chain_import_sku_then_sku_delivered_then_hub_stock_after_family_total()
    {
        // Chain: import.sku contract → import.sku.delivered paperbag → hub.stock after inbound
        var contract = StockTrace.ImportLine(
            71,
            ImportHub,
            "clothing",
            Bags,
            1898,
            next: 71,
            assigned: ImportHub,
            when: "open");
        Assert.Contains("amount=1898", contract);
        Assert.Contains("next=71", contract);

        var delivered = StockTrace.ImportDeliveredLine(72, ImportHub, Bags, 1898);
        Assert.Contains("item=" + Bags, delivered);
        Assert.Contains("amount=1898", delivered);
        Assert.DoesNotContain("amount=6367", delivered);

        var hub = StockTrace.HubLine(72, ImportHub, Bags, 1898, "open");
        Assert.Contains("amount=1898", hub);
        Assert.Contains(ImportHub, hub);
        Assert.DoesNotContain(GymHub, hub);
    }

    [Fact]
    public void Chain_load_manifest_then_hour_phase_hub_stock_then_open_hour_register()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        using var dir = new TempDump();
        var manifest = StockTrace.ManifestLine(
            LoadLog.Version,
            dirty: false,
            checkpoint: "cp_04_wh_retail",
            loadDay: 68,
            inherited: "inherited_orphan gym_hub_paperbag=9");
        Assert.Contains("run.manifest ", manifest);
        Assert.Contains("checkpoint=cp_04_wh_retail", manifest);

        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = 0;
        foreach (var hold in parsed)
        {
            if (hold.Warehouse == ImportHub && hold.Item == Bags)
            {
                importBags = hold.Amount;
            }
        }

        Assert.Equal(207, importBags);
        var hub = StockTrace.HubLine(69, ImportHub, Bags, importBags, hour: 8, phase: "open");
        Assert.Contains("hour=8", hub);
        Assert.Contains("phase=open", hub);
        Assert.Contains("amount=207", hub);
        Assert.DoesNotContain("when=open", hub);

        Assert.False(FlagshipOpen.MayLatch(0, 8));
        Assert.True(FlagshipOpen.MayLatch(8, 8));
        var register = StockTrace.RegisterLine(69, Flagship, "reg-1", 70, hour: 8, phase: "open");
        Assert.Contains("hour=8", register);
        Assert.Contains("bags=70", register);
        Assert.DoesNotContain("when=open", register);
    }

    [Fact]
    public void Chain_load_manifest_then_0200_truck_stock_then_open_hour_register()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: load manifest → 02:00 truck.stock → openHour register.
        using var dir = new TempDump();
        var manifest = StockTrace.ManifestLine(
            LoadLog.Version,
            dirty: false,
            checkpoint: "cp_04_wh_retail",
            loadDay: 68,
            inherited: "inherited_orphan gym_hub_paperbag=9");
        Assert.Contains("run.manifest ", manifest);
        Assert.Contains("inherited_orphan", manifest);

        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = 0;
        foreach (var hold in parsed)
        {
            if (hold.Warehouse == ImportHub && hold.Item == Bags)
            {
                importBags = hold.Amount;
            }
        }

        Assert.Equal(207, importBags);
        var truck = StockTrace.TruckLine(69, "truck-1", Bags, 40, hour: 2, phase: "truck");
        Assert.Contains("hour=2", truck);
        Assert.Contains("phase=truck", truck);
        Assert.Contains("amount=40", truck);

        Assert.True(FlagshipOpen.MayLatch(8, 8));
        var register = StockTrace.RegisterLine(69, Flagship, "reg-1", 70, hour: 8, phase: "open");
        Assert.Contains("hour=8", register);
        Assert.Contains("bags=70", register);
        Assert.DoesNotContain("when=open", register);
    }

    [Fact]
    public void Chain_hour8_clock_writes_import_then_open_without_duplicates()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: hour-8 clock writes phase=import then phase=open once.
        StockTrace.Reset();
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = 0;
        foreach (var hold in parsed)
        {
            if (hold.Warehouse == ImportHub && hold.Item == Bags)
            {
                importBags = hold.Amount;
            }
        }

        Assert.Equal(207, importBags);
        Assert.Equal(new[] { "import", "open" }, FlagshipOpen.ClockPhases(8));
        Assert.False(FlagshipOpen.MayLatch(9, 8));

        var holds = new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, importBags) };
        var stores = new[] { new StockRow(Flagship, Bags, 81) };
        var registers = new[] { new RegisterRow(Flagship, "reg-1", 81) };
        StockTrace.Write(dir.Path, 70, "import", holds, stores, registers, null, null, hour: 8);
        StockTrace.Write(dir.Path, 70, "open", holds, stores, registers, null, null, hour: 8);
        StockTrace.Write(dir.Path, 70, "import", holds, stores, registers, null, null, hour: 8);
        StockTrace.Write(dir.Path, 70, "open", holds, stores, registers, null, null, hour: 8);

        var open = FlagshipOpen.Record(
            dir.Path, 70, "ba:street_fifthavenue", 57, true, 392, true, "8-22", 18.5m,
            hour: 8, openHour: 8, regBags: 81, totalBags: 81);
        var again = FlagshipOpen.Record(
            dir.Path, 70, "ba:street_fifthavenue", 57, true, 392, true, "8-22", 18.5m,
            hour: 8, openHour: 8, regBags: 81, totalBags: 81);
        Assert.Equal(open, again);
        Assert.Contains("retail.open ", open);
        Assert.Contains("hour=8", open);
        Assert.Contains("totalBags=81", open);

        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains("hub.stock version=" + LoadLog.Version + " day=70 hour=8 phase=import warehouse=" + ImportHub, log);
        Assert.Contains("hub.stock version=" + LoadLog.Version + " day=70 hour=8 phase=open warehouse=" + ImportHub, log);
        Assert.Equal(1, Count(log, "hub.stock version=" + LoadLog.Version + " day=70 hour=8 phase=import warehouse=" + ImportHub + " item=" + Bags));
        Assert.Equal(1, Count(log, "hub.stock version=" + LoadLog.Version + " day=70 hour=8 phase=open warehouse=" + ImportHub + " item=" + Bags));
        Assert.Equal(1, Count(log, "retail.open "));
        StockTrace.Reset();
    }

    [Fact]
    public void Chain_skipped_hour_eight_still_writes_open_at_hour_eight()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: SkipTime 7→9 still latches retail.open at hour 8.
        StockTrace.Reset();
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 109) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.Equal(109, importBags.Amount);

        Assert.Equal(new[] { 8 }, FlagshipOpen.ClockCatchHours(lastHour: 7, currentHour: 9));
        Assert.False(FlagshipOpen.MayLatch(9, 8));
        var latchHour = FlagshipOpen.LatchHour(currentHour: 9, caughtHour: 8);
        Assert.Equal(8, latchHour);
        Assert.True(FlagshipOpen.MayLatch(latchHour, 8));

        var holds = new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, importBags.Amount) };
        var stores = new[] { new StockRow(Flagship, Bags, 908) };
        var registers = new[] { new RegisterRow(Flagship, "reg-1", 874) };
        StockTrace.Write(dir.Path, 74, "import", holds, stores, registers, null, null, hour: latchHour);
        StockTrace.Write(dir.Path, 74, "open", holds, stores, registers, null, null, hour: latchHour);
        var open = FlagshipOpen.Record(
            dir.Path, 74, "ba:street_fifthavenue", 57, true, 1387, true, "8-22", 18.5m,
            hour: latchHour, openHour: 8, regBags: 874, totalBags: 908);
        Assert.Contains("hour=8", open);
        Assert.Contains("totalBags=908", open);
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains("phase=import", log);
        Assert.Contains("phase=open", log);
        Assert.Contains("retail.open ", log);
        StockTrace.Reset();
    }

    [Fact]
    public void StockTrace_latest_sold_keeps_the_newest_day_when_history_is_unsorted()
    {
        var sold = StockTrace.LatestSold(
            Flagship,
            new[]
            {
                new StockTrace.SaleDay(70, Bags, 12),
                new StockTrace.SaleDay(85, Bags, 40),
                new StockTrace.SaleDay(84, Bags, 9),
                new StockTrace.SaleDay(85, Female, 3),
            });
        var bags = Assert.Single(sold, row => row.Item == Bags);
        var clothes = Assert.Single(sold, row => row.Item == Female);
        Assert.Equal(Flagship, bags.Place);
        Assert.Equal(40, bags.Amount);
        Assert.Equal(3, clothes.Amount);
    }

    [Fact]
    public void Chain_csv_hub_parse_then_latest_sold_then_flagship_register_bags()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        StockTrace.Reset();
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 1947) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.Equal(1947, importBags.Amount);

        var sold = StockTrace.LatestSold(
            Flagship,
            new[]
            {
                new StockTrace.SaleDay(68, Bags, 11),
                new StockTrace.SaleDay(71, Bags, 44),
                new StockTrace.SaleDay(69, Bags, 20),
            });
        var bags = Assert.Single(sold);
        Assert.Equal(44, bags.Amount);

        var holds = new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, importBags.Amount) };
        var stores = new[] { new StockRow(Flagship, Bags, 1179) };
        var registers = new[] { new RegisterRow(Flagship, "reg-1", 981) };
        StockTrace.Write(dir.Path, 71, "open", holds, stores, registers, null, null, sold: sold, hour: 8);
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains("store.register ", log);
        Assert.Contains("bags=981", log);
        Assert.Contains("store.sold ", log);
        Assert.Contains(" amount=44", log);
        StockTrace.Reset();
    }

    [Fact]
    public void Chain_csv_hub_parse_then_cashier_note_then_latest_sold_then_register_bags()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        StockTrace.Reset();
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 1947) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.Equal(1947, importBags.Amount);

        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_fifthavenue", 57, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);
        var hire = Cashier.Record(dir.Path, hired, 71);
        Assert.Contains("hire.cashier ", hire);
        Assert.False(Cashier.NeedRegisterFind(playerInside: false));

        var sold = StockTrace.LatestSold(
            Flagship,
            new[]
            {
                new StockTrace.SaleDay(68, Bags, 11),
                new StockTrace.SaleDay(71, Bags, 44),
            });
        var bags = Assert.Single(sold);
        Assert.Equal(44, bags.Amount);

        var holds = new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, importBags.Amount) };
        var stores = new[] { new StockRow(Flagship, Bags, 1179) };
        var registers = new[] { new RegisterRow(Flagship, "reg-1", 981) };
        StockTrace.Write(dir.Path, 71, "open", holds, stores, registers, null, null, sold: sold, hour: 8);
        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains("hire.cashier ", log);
        Assert.Contains("store.register ", log);
        Assert.Contains("bags=981", log);
        Assert.Contains("store.sold ", log);
        Assert.Contains(" amount=44", log);
        StockTrace.Reset();
    }

    private static WarehouseHold Hold(string warehouse, string street, int number, string item, int amount)
    {
        return new WarehouseHold(warehouse, street, number, item, amount);
    }

    private static int Count(string text, string needle)
    {
        var count = 0;
        var index = 0;
        while (true)
        {
            var found = text.IndexOf(needle, index, System.StringComparison.Ordinal);
            if (found < 0)
            {
                return count;
            }

            count++;
            index = found + needle.Length;
        }
    }

    private sealed class TempDump : System.IDisposable
    {
        public TempDump()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-stocktrace").FullName;
            Directory.CreateDirectory(System.IO.Path.Combine(Path, "ChaoticCEO"));
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
