using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class PaperBagRefillTests
{
    private const string ClothingHub = "Clothingstore Hub 7 12th Street, Lower Manhattan";
    private const string ImportHub = "Import Hub 11 23rd Street, Industry City";
    private const string GymHub = "Gym Hub 51 2nd Street, Garment District";
    private const string Flagship = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Female = "ba:itemname_classiccheapfemaleclothing";
    private const string Soda = "ba:itemname_sodacan";
    private const string Energy = "ba:itemname_energydrink";

    [Fact]
    public void TypedHub_clothing_hub_is_fed_paper_bags()
    {
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Bags));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Female));
    }

    [Fact]
    public void TypedHub_gym_hub_is_not_fed_paper_bags_or_clothing()
    {
        // Harvest: 1.25.30 routes.csv Import Hub fed paper bags and cheap clothing to Gym Hub.
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.Gym, Bags));
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.Gym, Female));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.Gym, Soda));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.Gym, Energy));
    }

    [Fact]
    public void TypedHub_clothing_paperbag_feed_uses_store_burn_not_one()
    {
        var daily = TypedHub.FeedDaily(BusinessTypes.ClothingStore, Bags, typeBurn: 68);
        Assert.Equal(68, daily);
        var feed = TypedHub.FeedLink(ClothingHub, ImportHub, Bags, daily);
        Assert.Equal(ClothingHub, feed.Store);
        Assert.Equal(ImportHub, feed.Warehouse);
        Assert.Equal(Bags, feed.Item);
        Assert.Equal(StoreConnect.SmartTarget(68), feed.Target);
        Assert.NotEqual(StoreConnect.SmartTarget(1), feed.Target);
        Assert.True(feed.Target > 9);
    }

    [Fact]
    public void Supply_clothing_flagship_paperbag_does_not_route_to_gym_hub()
    {
        // Harvest: 1.25.30 days 75-77 supply.forecast named Gym Hub for 5th Avenue 57 paper bags.
        // Winner when Gym Hub holds 9 bags and Import Hub holds 500: Import Hub.
        var list = Supply.List(
            Array.Empty<DeliveryStop>(),
            new[]
            {
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
                Hold(GymHub, "ba:street_secondstreet", 51, Soda, 2068),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Soda, 550),
            },
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(Flagship, gap.Store);
        Assert.Equal(Bags, gap.Item);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
        Assert.Equal("noplan", gap.Reason);
    }

    [Fact]
    public void Supply_clothing_flagship_paperbag_prefers_clothing_hub_over_import_hub()
    {
        var list = Supply.List(
            Array.Empty<DeliveryStop>(),
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 564),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
            },
            new[] { new GoodsNeed(Flagship, Bags) },
            Array.Empty<DailyUnits>());

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ClothingHub, gap.Warehouse);
        Assert.NotEqual(ImportHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
    }

    [Fact]
    public void TypedHub_clothing_hub_is_not_fed_gym_drinks()
    {
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Soda));
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Energy));
        Assert.True(TypedHub.PaperBagSource(ClothingHub));
        Assert.True(TypedHub.PaperBagSource(ImportHub));
        Assert.False(TypedHub.PaperBagSource(GymHub));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.FastFoodRestaurant, Bags));
    }

    [Fact]
    public void Supply_empty_clothing_hub_keeps_flagship_paperbag_on_import_hub()
    {
        // Missing unit: clothing hub bags = 0, Gym Hub bags = 9, Import Hub bags = 500.
        // Winner: Import Hub.
        var list = Supply.List(
            Array.Empty<DeliveryStop>(),
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Soda, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
            },
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
        Assert.NotEqual(ClothingHub, gap.Warehouse);
    }

    [Fact]
    public void Restock_clothing_paperbag_cover_uses_measured_burn()
    {
        Assert.Equal(Restock.Cover(68), Restock.OpeningCover(Bags, 68));
        Assert.NotEqual(Restock.Cover(Wholesaler.OpeningDailyGuess), Restock.OpeningCover(Bags, 68));
        Assert.Equal(
            68,
            Restock.SkuDaily(
                Bags,
                new[] { new DailyUnits(Flagship, Bags, 74, 68) }));
    }

    [Fact]
    public void TypedHub_does_not_feed_clothing_hub_until_import_hub_holds_refill_days()
    {
        // Harvest: 1.25.31 day 69 Import Hub paper bags were short, then the clothing hub feed wrote target=556.
        Assert.Equal(7, Supply.RefillDays);
        Assert.False(TypedHub.FeedReady(onHand: 68, daily: 68));
        Assert.False(TypedHub.FeedReady(onHand: 475, daily: 68));
        Assert.True(TypedHub.FeedReady(onHand: 476, daily: 68));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Bags));
    }

    [Fact]
    public void Restock_clothing_paperbag_cover_includes_typed_hub_feed()
    {
        // Missing unit: Import Hub must cover the flagship and the clothing-hub feed.
        var sales = new[] { new DailyUnits(Flagship, Bags, 74, 68) };
        Assert.Equal(68, Restock.SkuDaily(Bags, sales));
        Assert.Equal(136, Restock.ClothingOrderDaily(Bags, sales));
        Assert.Equal(Restock.Cover(136), Restock.OpeningCover(Bags, Restock.ClothingOrderDaily(Bags, sales)));
        Assert.NotEqual(Restock.Cover(68), Restock.OpeningCover(Bags, Restock.ClothingOrderDaily(Bags, sales)));
    }

    [Fact]
    public void Restock_paperbag_holds_count_as_durables_on_hand()
    {
        var arranged = Restock.Arrange(
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
            },
            new Dictionary<string, int> { [ImportHub] = 42 });
        var home = Assert.Single(arranged.Homes, level => level.Warehouse == ImportHub && level.Family == "durables");
        Assert.Equal(900, home.OnHand);
    }

    [Fact]
    public void TypedHub_clothing_flagship_returns_to_import_hub_when_clothing_hub_is_dry()
    {
        // Harvest: 1.25.31 days 71-72 clothing hub paper bags were dry and the flagship stayed on that hub.
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 0,
                daily: 122,
                importOnHand: 500));
        var back = TypedHub.SpokeLink(
            Flagship,
            BusinessTypes.ClothingStore,
            ClothingHub,
            ImportHub,
            typedOnHand: 0,
            daily: 122,
            item: Bags,
            currentWarehouse: ClothingHub,
            importOnHand: 500);
        Assert.NotNull(back);
        Assert.Equal(ImportHub, back!.Warehouse);
        Assert.Equal(Bags, back.Item);
    }

    [Fact]
    public void TypedHub_short_import_hub_does_not_keep_clothing_paperbag_feed()
    {
        // Harvest: 1.25.31.1 day 69 Import Hub paper bags were short (buffer=483), dump later 207.
        // Existing Import Hub → Clothingstore Hub feed stayed on routes.csv.
        Assert.False(TypedHub.KeepFeed(importOnHand: 207, daily: 69));
        Assert.False(TypedHub.KeepFeed(importOnHand: 482, daily: 69));
        Assert.True(TypedHub.KeepFeed(importOnHand: 483, daily: 69));
        var drop = TypedHub.FeedDrop(ClothingHub, ImportHub, Bags, importOnHand: 207, daily: 69);
        Assert.NotNull(drop);
        Assert.Equal(ClothingHub, drop!.Store);
        Assert.Equal(ImportHub, drop.Warehouse);
        Assert.Equal(Bags, drop.Item);
        Assert.Null(TypedHub.FeedDrop(ClothingHub, ImportHub, Bags, importOnHand: 483, daily: 69));
    }

    [Fact]
    public void TypedHub_clothing_flagship_fails_over_when_import_hub_is_below_one_day()
    {
        // Canon 04 Rule 2: Import Hub 0 < 1 × daily, Clothingstore Hub 117 ≥ max(1 × daily, 0).
        // Winner: Clothingstore Hub. Gym empty-import fallback stays gym-only.
        Assert.Equal(
            ClothingHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 117,
                daily: 117,
                importOnHand: 0));
        var failover = TypedHub.SpokeLink(
            Flagship,
            BusinessTypes.ClothingStore,
            ClothingHub,
            ImportHub,
            typedOnHand: 117,
            daily: 117,
            item: Bags,
            currentWarehouse: ImportHub,
            importOnHand: 0);
        Assert.NotNull(failover);
        Assert.Equal(ClothingHub, failover!.Warehouse);
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 8,
                daily: 4,
                importOnHand: 0));
    }

    [Fact]
    public void TypedHub_nine_bag_remnant_does_not_fail_over_when_import_hub_is_dry()
    {
        // Canon 04 Rule 2: still block a remnant pile < 1 × daily (the 9-bag case).
        // Winner: Import Hub.
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 9,
                daily: 118,
                importOnHand: 0));
        Assert.False(TypedHub.EmergencyFailover(importOnHand: 0, typedOnHand: 9, daily: 118));
        Assert.True(TypedHub.EmergencyFailover(importOnHand: 0, typedOnHand: 117, daily: 117));
    }

    [Fact]
    public void TypedHub_healthy_import_keeps_spoke_until_clothing_hub_holds_seven_days()
    {
        // Canon 04 Rule 2: keep the spoke on Import Hub until the typed hub holds ≥ 7 × daily
        // while Import Hub is healthy.
        Assert.False(TypedHub.EmergencyFailover(importOnHand: 207, typedOnHand: 117, daily: 117));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 117,
                daily: 117,
                importOnHand: 207));
        Assert.Equal(
            ClothingHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 819,
                daily: 117,
                importOnHand: 207));
    }

    [Fact]
    public void TypedHub_reattaches_wholesaler_only_when_every_hub_is_below_one_day()
    {
        // Canon 04 law 5: temporary vanilla wholesaler bridge only while every eligible
        // hub has < 1 day usable stock and the shelf will hit 0.
        Assert.True(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 9,
            daily: 118,
            shelfBags: 0));
        Assert.False(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 117,
            daily: 117,
            shelfBags: 0));
        Assert.False(TypedHub.NeedWholesalerBridge(
            importOnHand: 500,
            typedOnHand: 0,
            daily: 68,
            shelfBags: 0));
        Assert.False(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 0,
            daily: 68,
            shelfBags: 70));
        // Harvest: 1.25.31.4 day 70 flagship held 81 bags against ~118 burn.
        // Shelf below one day still hits 0 before the next 02:00 truck.
        Assert.True(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 9,
            daily: 118,
            shelfBags: 81));
        Assert.False(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 9,
            daily: 118,
            shelfBags: 118));
        Assert.True(TypedHub.DropWholesalerBridge(onHand: 476, daily: 68));
        Assert.False(TypedHub.DropWholesalerBridge(onHand: 9, daily: 68));
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_5_shelf_trim_restamp_and_day74_open_miss()
    {
        // Harvest: 1.25.31.5 days 71-72 shelf.keep keep=0 placed=12, then
        // retail.fitted wiped bags. Day 74 sold 13959 with no retail.open.
        var keep = StorageShelf.KeepFloor(
            StorageShelf.KeepTarget(need: 0, roomCanSpare: false, placed: 12),
            RetailFlagship.StorageFloor("M1"));
        Assert.Equal(12, keep);
        Assert.False(RetailFlagship.MayRestamp(
            owned: true,
            size: "M1",
            storageCount: 1,
            interior: 100,
            showcase: 0,
            totalBags: 1191));
        Assert.Equal(new[] { 8 }, FlagshipOpen.ClockCatchHours(lastHour: 2, currentHour: 9));
        Assert.False(FlagshipOpen.MayLatch(9, 8));
    }

    [Fact]
    public void Chain_fitted_flagship_shelf_trim_then_restamp_refused()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: fitted M1 with boxes=0 keeps 12 shelves and refuses restamp.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ClothingHub, Flagship, Bags, null, "") },
            new[] { Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 709) });
        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var clothingBags = Assert.Single(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags);
        Assert.Equal(709, clothingBags.Amount);

        var keep = StorageShelf.KeepFloor(
            StorageShelf.KeepTarget(need: 0, roomCanSpare: false, placed: 12),
            RetailFlagship.StorageFloor("M1"));
        var sell = StorageShelf.DecideSell(
            StorageShelf.Excess(StorageShelf.Have(placed: 12, cargo: 0, pending: 0), keep),
            cargo: 0,
            emptyPlaced: 12,
            stockedPlaced: 0,
            placed: 12,
            keep);
        Assert.Equal(12, keep);
        Assert.Equal(0, sell.Cargo + sell.EmptyPlaced);
        Assert.False(RetailFlagship.MayRestamp(
            owned: true,
            size: "M1",
            storageCount: 12,
            interior: 100,
            showcase: 1488,
            totalBags: 1191));
        Assert.True(RetailFlagship.Fitted("M1", storageCount: 12, interior: 100));
        // Missing chain: a stocked store that already lost shelves still refuses Clear.
        Assert.False(RetailFlagship.MayRestamp(
            owned: true,
            size: "M1",
            storageCount: 1,
            interior: 100,
            showcase: 451,
            totalBags: 1191));
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_4_day70_shelf_81_needs_bridge()
    {
        // Harvest: 1.25.31.4 day 70 5th Avenue 57 held 81 bags, Import Hub 0,
        // Clothingstore Hub 9, burn ~118. Bridge must attach before the shelf hits 0.
        Assert.True(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 9,
            daily: 118,
            shelfBags: 81));
        Assert.False(TypedHub.NeedWholesalerBridge(
            importOnHand: 0,
            typedOnHand: 9,
            daily: 118,
            shelfBags: 118));
    }

    [Fact]
    public void Wholesaler_clothing_paperbag_sign_succeeds_for_clothing_store()
    {
        // Harvest: 1.25.31.4 RestoreFlagshipBags used Starter.Choose(ClothingStore)
        // + StageOne(), so Signed stayed false and contract.bridge never wrote.
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_fifthavenue", 57, true, "");
        var deadLayout = Starter.Choose(
            Starter.Catalog(),
            alreadyOpen: false,
            api,
            BusinessTypes.ClothingStore);
        var dead = Wholesaler.Sign(rent, deadLayout, Wholesaler.StageOne(), alreadySigned: false, api);
        Assert.False(deadLayout.Loaded);
        Assert.False(dead.Signed);

        var layout = Wholesaler.ClothingPaperBagPick(api);
        var signed = Wholesaler.Sign(
            rent,
            layout,
            Wholesaler.ClothingPaperBagOffers(),
            alreadySigned: false,
            api);
        Assert.True(layout.Loaded);
        Assert.Equal(BusinessTypes.ClothingStore, layout.BusinessType);
        Assert.True(signed.Signed);
        Assert.Equal("ba:street_firststreet 37", signed.Wholesale);
        Assert.Equal("ba:street_fifthavenue", signed.Street);
        Assert.Equal(57, signed.Number);
        Assert.Equal(api.Call("wholesaler contract"), signed.Call);

        var bridge = Wholesaler.BridgeCatalog(BusinessTypes.ClothingStore, paperBagOnly: true);
        Assert.Equal(new[] { Bags }, bridge);
        Assert.DoesNotContain(Female, bridge);
        Assert.Contains(Female, Wholesaler.Catalog(BusinessTypes.ClothingStore));
        // Missing unit: a non-bridge clothing sign still sees the full cheap catalog.
        Assert.Contains(Female, Wholesaler.BridgeCatalog(BusinessTypes.ClothingStore, paperBagOnly: false));
        Assert.Contains(Bags, Wholesaler.BridgeCatalog(BusinessTypes.ClothingStore, paperBagOnly: false));
    }

    [Fact]
    public void TypedHub_clothing_flagship_stays_on_import_hub_when_clothing_hub_holds_117()
    {
        // Missing unit: live dump Import Hub 207, Clothingstore Hub 117, burn 117.
        // Winner: Import Hub until the clothing hub holds RefillDays.
        Assert.False(TypedHub.RebalanceReady(onHand: 117, daily: 117));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 117,
                daily: 117,
                importOnHand: 207));
        Assert.NotEqual(ClothingHub, ImportHub);
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_1_short_import_then_thin_clothing_hub()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.1.
        var day69Open = "retail.open version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=404 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day69Forecast = "supply.forecast version=1.25.31.1 day=69 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short buffer=483";
        var day70Move = "store.connected version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=942";
        var day71Open = "retail.open version=1.25.31.1 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=748 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day72Open = "retail.open version=1.25.31.1 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=687 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var feedRoute = "\"Import Hub 11 23rd Street, Industry City\",ba:street_twelfthstreet 7,ba:itemname_paperbag,,";
        Assert.Contains("totalBags=0", day69Open);
        Assert.Contains(ImportHub, day69Forecast);
        Assert.Contains("reason=short", day69Forecast);
        Assert.Contains("buffer=483", day69Forecast);
        Assert.Contains(ClothingHub, day70Move);
        Assert.Contains("target=942", day70Move);
        Assert.Contains("totalBags=0", day71Open);
        Assert.Contains("totalBags=0", day72Open);
        Assert.Contains("ba:itemname_paperbag", feedRoute);
        Assert.False(TypedHub.KeepFeed(importOnHand: 207, daily: 69));
        Assert.False(TypedHub.FeedReady(onHand: 207, daily: 69));
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_import_short_then_clothing_hub_dry()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.
        var day69 = "retail.open version=1.25.31 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=404 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day69Feed = "store.connected version=1.25.31 day=69 store=ba:street_twelfthstreet 7 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=556";
        var day70 = "store.connected version=1.25.31 day=70 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=983";
        var day71 = "retail.open version=1.25.31 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=709 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day72 = "retail.open version=1.25.31 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=656 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var clothingHold = "\"Clothingstore Hub 7 12th Street, Lower Manhattan\",ba:street_twelfthstreet,7,ba:itemname_sodacan,9";
        Assert.Contains("totalBags=0", day69);
        Assert.Contains("target=556", day69Feed);
        Assert.Contains(ClothingHub, day70);
        Assert.Contains("totalBags=0", day71);
        Assert.Contains("totalBags=0", day72);
        Assert.DoesNotContain("paperbag", clothingHold);
        Assert.False(TypedHub.FeedReady(onHand: 68, daily: 68));
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_30_gym_hub_named_and_morning_bags_zero()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.30.
        var day71 = "retail.open version=1.25.30 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=685 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day75 = "supply.forecast version=1.25.30 day=75 store=ba:street_fifthavenue 57 warehouse=Gym Hub 51 2nd Street, Garment District item=ba:itemname_paperbag reason=noplan buffer=791";
        var gymHold = "\"Gym Hub 51 2nd Street, Garment District\",ba:street_secondstreet,51,ba:itemname_paperbag,9";
        var clothingHold = "\"Clothingstore Hub 7 12th Street, Lower Manhattan\",ba:street_twelfthstreet,7,ba:itemname_sodacan,9";
        Assert.Contains("totalBags=0", day71);
        Assert.Contains(GymHub, day75);
        Assert.Contains("paperbag,9", gymHold);
        Assert.DoesNotContain("paperbag", clothingHold);
    }

    [Fact]
    public void Chain_csv_hub_parse_then_clothing_hub_paperbag_stock_then_flagship_bags()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Winner when Gym Hub holds 9 bags: Clothingstore Hub, not Gym Hub.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            Array.Empty<DeliveryStop>(),
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.Contains(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags && hold.Amount == 500);
        Assert.Contains(parsed, hold => hold.Warehouse == GymHub && hold.Item == Bags && hold.Amount == 9);

        Assert.True(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Bags));
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.Gym, Bags));
        var daily = TypedHub.FeedDaily(BusinessTypes.ClothingStore, Bags, typeBurn: 68);
        var feed = TypedHub.FeedLink(ClothingHub, ImportHub, Bags, daily);
        Assert.Equal(ClothingHub, feed.Store);
        Assert.Equal(Bags, feed.Item);
        Assert.Equal(StoreConnect.SmartTarget(68), feed.Target);

        var stocked = new[]
        {
            new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
            new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
            new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, feed.Target),
            new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
            new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
        };
        RouteDump.Write(dir.Path, Array.Empty<DeliveryStop>(), stocked);

        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });
        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ClothingHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
        Assert.True(feed.Target > 0);

        var links = StoreConnect.Connect(
            GameApi.Live(),
            Array.Empty<DeliveryStop>(),
            Supply.Stock(RouteDump.WarehousesPath(dir.Path)),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });
        var link = Assert.Single(links);
        Assert.Equal(Flagship, link.Store);
        Assert.Equal(ClothingHub, link.Warehouse);
        Assert.Equal(Bags, link.Item);
        Assert.True(link.Target > 0);
        Assert.True(feed.Target > 0);
    }

    [Fact]
    public void Chain_csv_hub_parse_then_empty_clothing_hub_keeps_import_hub_paperbag_route()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: clothing hub still holds 0 bags after parse. Winner: Import Hub, not Gym Hub.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            Array.Empty<DeliveryStop>(),
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Soda, 9),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Energy, 2578),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.DoesNotContain(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags && hold.Amount > 0);
        Assert.Contains(parsed, hold => hold.Warehouse == GymHub && hold.Item == Bags && hold.Amount == 9);

        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });
        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);

        var links = StoreConnect.Connect(
            GameApi.Live(),
            Array.Empty<DeliveryStop>(),
            parsed,
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });
        var link = Assert.Single(links);
        Assert.Equal(ImportHub, link.Warehouse);
        Assert.Equal(Bags, link.Item);
        Assert.True(link.Target > 0);
    }

    [Fact]
    public void Chain_import_hub_refill_days_then_feed_clothing_hub_then_flagship_bags()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: Import Hub short of RefillDays does not feed the clothing hub. Winner after cover: feed, then clothing hub stock, then flagship bags.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            Array.Empty<DeliveryStop>(),
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 68),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.Contains(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags && hold.Amount == 68);
        Assert.False(TypedHub.FeedReady(68, 68));

        var daily = TypedHub.FeedDaily(BusinessTypes.ClothingStore, Bags, typeBurn: 68);
        Assert.Equal(68, daily);
        Assert.False(TypedHub.FeedReady(68, daily));

        RouteDump.Write(
            dir.Path,
            Array.Empty<DeliveryStop>(),
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
            });
        parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.True(TypedHub.FeedReady(importBags.Amount, daily));
        var feed = TypedHub.FeedLink(ClothingHub, ImportHub, Bags, daily);
        Assert.Equal(ClothingHub, feed.Store);
        Assert.Equal(ImportHub, feed.Warehouse);
        Assert.Equal(Bags, feed.Item);

        var stocked = new[]
        {
            new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
            new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
            new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, feed.Target),
            new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
        };
        RouteDump.Write(dir.Path, Array.Empty<DeliveryStop>(), stocked);
        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 74, 68) });
        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ClothingHub, gap.Warehouse);
        Assert.True(feed.Target > 0);
        Assert.Equal(
            Restock.Cover(Restock.ClothingOrderDaily(Bags, new[] { new DailyUnits(Flagship, Bags, 74, 68) })),
            Restock.OpeningCover(Bags, 136));
    }

    [Fact]
    public void Chain_dry_clothing_hub_returns_flagship_paperbag_route_to_import_hub()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: clothing hub dry, Import Hub holds bags. Winner: Import Hub.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ClothingHub, Flagship, Bags, null, "") },
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.DoesNotContain(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags && hold.Amount > 0);
        Assert.Contains(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags && hold.Amount == 500);

        var back = TypedHub.SpokeLink(
            Flagship,
            BusinessTypes.ClothingStore,
            ClothingHub,
            ImportHub,
            typedOnHand: 0,
            daily: 68,
            item: Bags,
            currentWarehouse: ClothingHub,
            importOnHand: 500);
        Assert.NotNull(back);
        Assert.Equal(ImportHub, back!.Warehouse);

        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(ClothingHub, Flagship, Bags, null, "") },
            new[] { back });
        var bagRoute = Assert.Single(routes, stop => stop.Destination == Flagship && stop.Item == Bags);
        Assert.Equal(ImportHub, bagRoute.Warehouse);
        Assert.NotEqual(GymHub, bagRoute.Warehouse);
    }

    [Fact]
    public void Chain_short_import_hub_drops_existing_feed_then_thin_clothing_hub_keeps_import_route()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: Import Hub 207 bags, existing clothing-hub feed, clothing hub 117.
        // Winner: drop the feed, keep the flagship paper-bag spoke on Import Hub.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[]
            {
                new DeliveryStop(ImportHub, "ba:street_twelfthstreet 7", Bags, null, ""),
                new DeliveryStop(ImportHub, Flagship, Bags, null, ""),
            },
            new[]
            {
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
                new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 117),
                new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                new WarehouseHold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        var clothingBags = Assert.Single(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags);
        Assert.Equal(207, importBags.Amount);
        Assert.Equal(117, clothingBags.Amount);
        Assert.False(TypedHub.KeepFeed(importBags.Amount, 69));

        var drop = TypedHub.FeedDrop(ClothingHub, ImportHub, Bags, importBags.Amount, 69);
        Assert.NotNull(drop);
        Assert.Equal(ClothingHub, drop!.Store);
        Assert.Equal(Bags, drop.Item);

        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                clothingBags.Amount,
                117,
                importBags.Amount));

        var stay = TypedHub.SpokeLink(
            Flagship,
            BusinessTypes.ClothingStore,
            ClothingHub,
            ImportHub,
            clothingBags.Amount,
            117,
            Bags,
            ImportHub,
            importBags.Amount);
        Assert.Null(stay);
        Assert.NotEqual(GymHub, ImportHub);
    }

    [Fact]
    public void Supply_dry_import_hub_route_with_thin_clothing_hub_reports_dry_import_not_clothing_noplan()
    {
        // Harvest: 1.25.31.1 days 70-71 Import Hub paper bags were dry, Clothingstore Hub held 9.
        // Winner: Import Hub reason=dry. Thin clothing hub and Gym Hub lose.
        var list = Supply.List(
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            },
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 69, 118) });

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(Flagship, gap.Store);
        Assert.Equal(Bags, gap.Item);
        Assert.Equal("dry", gap.Reason);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.Equal(826, gap.Target);
        Assert.NotEqual(ClothingHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
        Assert.NotEqual("noplan", gap.Reason);
    }

    [Fact]
    public void Supply_ready_clothing_hub_still_wins_when_import_hub_paperbag_is_dry()
    {
        // Missing unit: clothing hub holds RefillDays, Import Hub paper bags are dry.
        // Winner: Clothingstore Hub.
        var list = Supply.List(
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 826),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            },
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 69, 118) });

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(ClothingHub, gap.Warehouse);
        Assert.Equal("noplan", gap.Reason);
        Assert.NotEqual(ImportHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
        Assert.True(TypedHub.RebalanceReady(826, 118));
    }

    [Fact]
    public void Restock_contract_line_names_active_next_modify_and_paperbag()
    {
        var line = Restock.ContractLine(
            69,
            ImportHub,
            "clothing",
            active: true,
            next: 71,
            modify: true,
            paperbag: 952,
            assigned: ImportHub,
            when: "restock");
        Assert.Equal(
            "restock.contract version=" + LoadLog.Version
                + " day=69 warehouse=" + ImportHub
                + " family=clothing active=true next=71 modify=true paperbag=952 assigned="
                + ImportHub
                + " hour=0 phase=restock",
            line);
        Assert.Contains("paperbag=952", line);
        Assert.DoesNotContain("paperbag=0", line);
    }

    [Fact]
    public void Restock_held_contract_when_delivery_cannot_be_modified()
    {
        var line = Restock.HeldLine(68, ImportHub, "contract");
        Assert.Equal(
            "restock.held version=" + LoadLog.Version
                + " day=68 warehouse=" + ImportHub
                + " reason=contract",
            line);
        Assert.Contains("reason=contract", line);
    }

    [Fact]
    public void PaperBag_stock_line_names_import_hub_amount_on_open()
    {
        var line = Supply.PaperBagLine(68, ImportHub, 207, "open");
        Assert.Equal(
            "hub.paperbag version=" + LoadLog.Version
                + " day=68 hour=8 phase=open warehouse=" + ImportHub
                + " amount=207",
            line);
        Assert.Contains("amount=207", line);
        Assert.DoesNotContain("amount=0", line);
    }

    [Fact]
    public void PaperBag_spoke_line_names_flagship_target_rank_and_hub_bags()
    {
        var line = Supply.SpokeLine(
            68,
            Flagship,
            ImportHub,
            Bags,
            target: 556,
            rank: 1,
            importBags: 207,
            clothingBags: 9,
            when: "open");
        Assert.Equal(
            "store.spoke version=" + LoadLog.Version
                + " day=68 store=" + Flagship
                + " warehouse=" + ImportHub
                + " item=" + Bags
                + " target=556 rank=1 importBags=207 clothingBags=9 hour=8 phase=open",
            line);
        Assert.Contains("importBags=207", line);
        Assert.Contains("warehouse=" + ImportHub, line);
        Assert.DoesNotContain(ClothingHub, line);
    }

    [Fact]
    public void PaperBagRefill_harvest_live_1_25_31_1_paused_feed_still_dry_day_69_and_71()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 second 1.25.31.1 soak.
        var day69Open = "retail.open version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=385 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day69Forecast = "supply.forecast version=1.25.31.1 day=69 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short buffer=483";
        var day69Pause = "hub.feed.paused version=1.25.31.1 day=69 store=ba:street_twelfthstreet 7 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short";
        var day69Sales = "spend.store version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 kind=retail sales=13890";
        var day69Restock = "restock.ordered version=1.25.31.1 day=69 warehouse=Import Hub 11 23rd Street, Industry City family=durables amount=3482";
        var day70Open = "retail.open version=1.25.31.1 day=70 street=ba:street_fifthavenue number=57 requirements=true showcase=900 cashier=true hours=8-22 price=0 regBags=81 totalBags=81";
        var day70Forecast = "supply.forecast version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag reason=noplan buffer=826";
        var day70Connect = "store.connected version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=950";
        var day70Sales = "spend.store version=1.25.31.1 day=70 street=ba:street_fifthavenue number=57 kind=retail sales=9188";
        var day70Restock = "restock.ordered version=1.25.31.1 day=70 warehouse=Import Hub 11 23rd Street, Industry City family=durables amount=6040";
        var day71Open = "retail.open version=1.25.31.1 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=685 cashier=true hours=8-22 price=0 regBags=0 totalBags=0";
        var day71Forecast = "supply.forecast version=1.25.31.1 day=71 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag reason=noplan buffer=560";
        Assert.Contains("totalBags=0", day69Open);
        Assert.Contains("reason=short", day69Forecast);
        Assert.Contains("buffer=483", day69Forecast);
        Assert.Contains("hub.feed.paused", day69Pause);
        Assert.Contains("sales=13890", day69Sales);
        Assert.Contains("amount=3482", day69Restock);
        Assert.Contains("totalBags=81", day70Open);
        Assert.Contains(ClothingHub, day70Forecast);
        Assert.Contains("reason=noplan", day70Forecast);
        Assert.Contains("buffer=826", day70Forecast);
        Assert.Contains("target=950", day70Connect);
        Assert.Contains("sales=9188", day70Sales);
        Assert.Contains("amount=6040", day70Restock);
        Assert.Contains("totalBags=0", day71Open);
        Assert.Contains("buffer=560", day71Forecast);

        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Soda, 259),
            });
        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 69, 118) });
        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal("dry", gap.Reason);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.Equal(826, gap.Target);
        Assert.NotEqual(ClothingHub, gap.Warehouse);
        Assert.NotEqual(GymHub, gap.Warehouse);
    }

    [Fact]
    public void Chain_dry_import_hub_with_thin_clothing_hub_keeps_dry_import_verdict_and_no_rebalance_link()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: Import Hub paper bags dry, Clothingstore Hub holds 9. Winner: dry Import Hub, no connect link.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.Contains(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags && hold.Amount == 9);
        Assert.DoesNotContain(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags && hold.Amount > 0);

        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 69, 118) });
        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal("dry", gap.Reason);
        Assert.Equal(ImportHub, gap.Warehouse);
        Assert.Equal(826, gap.Target);
        Assert.NotEqual(ClothingHub, gap.Warehouse);

        var links = StoreConnect.Connect(
            GameApi.Live(),
            Supply.Stops(RouteDump.RoutesPath(dir.Path)),
            parsed,
            new[] { new GoodsNeed(Flagship, Bags) },
            new[] { new DailyUnits(Flagship, Bags, 69, 118) });
        Assert.Empty(links);
    }

    [Fact]
    public void Chain_csv_parse_then_restock_contract_then_flagship_paperbag_spoke()
    {
        // Chain: CSV hub parse → restock contract snapshot → paper-bag spoke target.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 207),
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 400),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        var clothingBags = Assert.Single(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags);
        Assert.Equal(207, importBags.Amount);
        Assert.Equal(9, clothingBags.Amount);

        var contract = Restock.ContractLine(
            68,
            ImportHub,
            "clothing",
            active: true,
            next: 70,
            modify: true,
            paperbag: 952,
            assigned: ImportHub,
            when: "open");
        Assert.Contains("restock.contract", contract);
        Assert.Contains("paperbag=952", contract);
        Assert.Contains("next=70", contract);
        Assert.Contains("hour=8 phase=open", contract);

        var stock = Supply.PaperBagLine(68, ImportHub, importBags.Amount, "open");
        Assert.Contains("amount=207", stock);

        var spoke = Supply.SpokeLine(
            68,
            Flagship,
            ImportHub,
            Bags,
            target: 556,
            rank: 1,
            importBags: importBags.Amount,
            clothingBags: clothingBags.Amount,
            when: "open");
        Assert.Contains("store.spoke", spoke);
        Assert.Contains("target=556", spoke);
        Assert.Contains("importBags=207", spoke);
        Assert.Contains("clothingBags=9", spoke);
        Assert.Contains("warehouse=" + ImportHub, spoke);
        Assert.DoesNotContain("warehouse=" + GymHub, spoke);
    }

    [Fact]
    public void Chain_empty_import_hub_then_one_day_clothing_hub_fails_over_flagship_paperbags()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: Import Hub dry, Clothingstore Hub holds one day. Winner: Clothingstore Hub.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 117),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 200),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.Contains(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags && hold.Amount == 117);
        Assert.DoesNotContain(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags && hold.Amount > 0);

        Assert.Equal(
            ClothingHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.ClothingStore,
                ClothingHub,
                ImportHub,
                typedOnHand: 117,
                daily: 117,
                importOnHand: 0));

        var failover = TypedHub.SpokeLink(
            Flagship,
            BusinessTypes.ClothingStore,
            ClothingHub,
            ImportHub,
            typedOnHand: 117,
            daily: 117,
            item: Bags,
            currentWarehouse: ImportHub,
            importOnHand: 0);
        Assert.NotNull(failover);
        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[] { failover! });
        var bagRoute = Assert.Single(routes, stop => stop.Destination == Flagship && stop.Item == Bags);
        Assert.Equal(ClothingHub, bagRoute.Warehouse);
        Assert.NotEqual(GymHub, bagRoute.Warehouse);
        Assert.NotEqual(ImportHub, bagRoute.Warehouse);
    }

    [Fact]
    public void Chain_dry_hubs_then_wholesaler_bridge_then_drop_when_hub_holds_refill_days()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        // Missing chain: both hubs below one day and shelf 0 → wholesaler bridge; drop at RefillDays.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
                Hold(GymHub, "ba:street_secondstreet", 51, Bags, 9),
            });

        var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        Assert.Contains(parsed, hold => hold.Warehouse == ClothingHub && hold.Item == Bags && hold.Amount == 9);
        Assert.True(TypedHub.NeedWholesalerBridge(0, 9, 118, 0));
        // Day 70: shelf 81 < burn 118, both hubs below one day → bridge.
        Assert.True(TypedHub.NeedWholesalerBridge(0, 9, 118, 81));
        Assert.False(TypedHub.NeedWholesalerBridge(0, 9, 118, 118));

        var api = GameApi.Live();
        var signed = Wholesaler.Sign(
            new BuildingRent("ba:street_fifthavenue", 57, true, ""),
            Wholesaler.ClothingPaperBagPick(api),
            Wholesaler.ClothingPaperBagOffers(),
            alreadySigned: false,
            api);
        Assert.True(signed.Signed);
        Assert.Equal("ba:street_firststreet 37", signed.Wholesale);
        var bridge = Wholesaler.BridgeCatalog(BusinessTypes.ClothingStore, paperBagOnly: true);
        Assert.Equal(new[] { Bags }, bridge);

        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Bags, null, "") },
            new[]
            {
                Hold(ImportHub, "ba:street_twentythirdstreet", 11, Bags, 500),
                Hold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 9),
            });
        parsed = Supply.Stock(RouteDump.WarehousesPath(dir.Path));
        var importBags = Assert.Single(parsed, hold => hold.Warehouse == ImportHub && hold.Item == Bags);
        Assert.Equal(500, importBags.Amount);
        Assert.True(TypedHub.DropWholesalerBridge(importBags.Amount, 68));
        Assert.False(TypedHub.NeedWholesalerBridge(importBags.Amount, 9, 68, 0));
        // Missing chain: a hub still below RefillDays keeps the paper-bag bridge.
        Assert.False(TypedHub.DropWholesalerBridge(9, 68));
        Assert.True(TypedHub.NeedWholesalerBridge(0, 9, 68, 0));
    }

    private static WarehouseHold Hold(string warehouse, string street, int number, string item, int amount)
    {
        return new WarehouseHold(warehouse, street, number, item, amount);
    }

    private sealed class TempDump : IDisposable
    {
        public TempDump()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-paperbag").FullName;
            Directory.CreateDirectory(System.IO.Path.Combine(Path, "ChaoticCEO"));
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
