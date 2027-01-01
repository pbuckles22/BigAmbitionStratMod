using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class FactoryConnectTests
{
    private const string HqStreet = "ba:street_thirdavenue";
    private const int HqNumber = 12;
    private const string HqAddress = "ba:street_thirdavenue 12";
    private const string FactoryStreet = "ba:street_fourthstreet";
    private const int FactoryNumber = 46;
    private const string HubStreet = "ba:street_fifthavenue";
    private const int HubNumber = 8;
    private const string JewelryHub = "Jewelrystore Hub 8 5th Avenue, Midtown";
    private const string JewelryStore = "ba:street_broadway 12";
    private const string ClothingFlagship = "ba:street_fifthavenue 57";
    private const string Jewelry = "ba:itemname_expensivejewelry";
    private const string CheapJewelry = "ba:itemname_cheapjewelry";
    private const string PaperBag = "ba:itemname_paperbag";
    private const string Clothing = "ba:itemname_classiccheapfemaleclothing";

    [Fact]
    public void FactoryConnect_holds_until_the_factory_has_produced_jewelry()
    {
        Assert.False(FactoryConnect.PipelineReady(factoryProduced: false));
        Assert.True(FactoryConnect.PipelineReady(factoryProduced: true));
        Assert.False(FactoryConnect.ShouldRentJewelryHub(factoryProduced: false, jewelryHubOwned: false));
        Assert.True(FactoryConnect.ShouldRentJewelryHub(factoryProduced: true, jewelryHubOwned: false));
        Assert.False(FactoryConnect.ShouldRentJewelryHub(factoryProduced: true, jewelryHubOwned: true));
        Assert.Equal(LogisticsStep.None, Decide(factoryProduced: false, person: Seated()).Step);
        Assert.Equal(Jewelry, FactoryConnect.JewelryItem);
        Assert.Equal(FactoryStaff.JewelryItem, FactoryConnect.JewelryItem);
        Assert.True(FactoryConnect.WritesDestinations);
        Assert.False(LogisticsStaff.WritesDestinations);
        Assert.Equal("ChaoticCEO.Core", typeof(FactoryConnect).Assembly.GetName().Name);
        Assert.Equal("ChaoticCEO.Core", typeof(JewelryFlagship).Assembly.GetName().Name);
        Assert.Equal("ChaoticCEO.Link", typeof(FactoryConnectBridge).Assembly.GetName().Name);
        Assert.Equal("ChaoticCEO.Link", typeof(JewelryFlagshipBridge).Assembly.GetName().Name);
    }

    [Fact]
    public void FactoryConnect_fills_a_factory_truck_after_the_jewelry_stamp()
    {
        Assert.False(FactoryConnect.ShouldFillTruck(factoryFitted: false, slotFilled: false));
        Assert.True(FactoryConnect.ShouldFillTruck(factoryFitted: true, slotFilled: false));
        Assert.False(FactoryConnect.ShouldFillTruck(factoryFitted: true, slotFilled: true));
        Assert.True(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
    }

    [Fact]
    public void FactoryConnect_jewelry_store_emits_catalog_needs_before_any_sale()
    {
        var needs = new List<GoodsNeed>();
        var burn = new List<DailyUnits>();
        Supply.FromStore(
            needs,
            burn,
            BusinessTypes.JewelryStore,
            JewelryStore,
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Contains(needs, need => need.Item == Jewelry);
        Assert.Contains(needs, need => need.Item == CheapJewelry);
        Assert.Contains(needs, need => need.Item == PaperBag);
        Assert.DoesNotContain(needs, need => need.Item == Clothing);
        Assert.True(FactoryConnect.ShouldSeedPrice(Jewelry, currentPrice: 0m));
        Assert.False(FactoryConnect.ShouldSeedPrice(Jewelry, currentPrice: 1200m));
        Assert.False(FactoryConnect.ShouldSeedPrice(Clothing, currentPrice: 0m));
    }

    [Fact]
    public void FactoryConnect_skips_starter_fitout_on_the_m1_jewelry_flagship()
    {
        Assert.True(JewelryFlagship.SkipStarterFitOut(BusinessTypes.JewelryStore, "M1", capacity: 75));
        Assert.False(JewelryFlagship.SkipStarterFitOut(BusinessTypes.JewelryStore, "C1", capacity: 30));
        Assert.True(RetailFlagship.SkipStarterFitOut(BusinessTypes.ClothingStore, "M1", capacity: 75));
        Assert.False(JewelryFlagship.SkipStarterFitOut(BusinessTypes.ClothingStore, "M1", capacity: 75));
    }

    [Fact]
    public void FactoryConnect_hires_one_factory_manager_and_skips_the_warehouse_lot()
    {
        var pick = Decide(
            person: Seated("lm-factory"),
            warehouses: new[]
            {
                Warehouse(FactoryStreet, FactoryNumber),
                new LogisticsWarehouse("ba:street_twentythirdstreet", 11, factory: false),
            });
        Assert.Equal(LogisticsStep.Bind, pick.Step);
        Assert.Equal(FactoryStreet, pick.WarehouseStreet);
        Assert.Equal(FactoryNumber, pick.WarehouseNumber);
        Assert.NotEqual(11, pick.WarehouseNumber);
        Assert.True(pick.WritesDestinations);
        Assert.Contains("factory.bound", pick.BoundLine);
        Assert.Contains("isFactory=true", pick.BoundLine);
        Assert.DoesNotContain("warehouse.bound", pick.BoundLine);
    }

    [Fact]
    public void FactoryConnect_destination_is_the_jewelry_hub_not_a_retail_store()
    {
        Assert.True(FactoryConnect.IsFactoryDestination(jewelryHub: true, retailStore: false));
        Assert.False(FactoryConnect.IsFactoryDestination(jewelryHub: false, retailStore: true));
        Assert.False(FactoryConnect.CanDeliverToStore());
        var dest = FactoryConnect.HubDestination(
            FactoryStreet,
            FactoryNumber,
            JewelryHub,
            HubStreet,
            HubNumber,
            daily: 30);
        Assert.Equal(JewelryHub, dest.Store);
        Assert.Equal(FactoryStreet + " " + FactoryNumber, dest.Warehouse);
        Assert.Equal(Jewelry, dest.Item);
        Assert.Equal(StoreConnect.SmartTarget(30), dest.Target);
        Assert.NotEqual(ClothingFlagship, dest.Store);
        Assert.NotEqual(JewelryStore, dest.Store);
    }

    [Fact]
    public void FactoryConnect_jewelry_catalog_feeds_expensive_jewelry_and_rejects_clothing()
    {
        var catalog = Wholesaler.Catalog(BusinessTypes.JewelryStore);
        Assert.Contains(CheapJewelry, catalog);
        Assert.Contains(Jewelry, catalog);
        Assert.Contains(PaperBag, catalog);
        Assert.DoesNotContain(Clothing, catalog);
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, Jewelry));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, PaperBag));
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, Clothing));
        Assert.False(TypedHub.ShouldFeed(BusinessTypes.ClothingStore, Jewelry));
        Assert.False(FactoryConnect.ImportHubFeeds(Jewelry));
        Assert.True(FactoryConnect.ImportHubFeeds(PaperBag));
        Assert.True(FactoryConnect.ImportHubFeeds(CheapJewelry));
        var jewelryDrop = TypedHub.FeedDrop(
            "ba:street_twelfthstreet 26",
            "Import Hub 11 23rd Street, Industry City",
            Jewelry,
            importOnHand: 0,
            daily: 1);
        Assert.NotNull(jewelryDrop);
        Assert.False(FactoryConnect.ImportHubFeeds(jewelryDrop!.Item));
        Assert.Equal(BusinessTypes.JewelryStore, TypedHub.TypeFromHubName(JewelryHub));
        Assert.Equal("Jewelrystore Hub", TypedHub.HubName(BusinessTypes.JewelryStore));
        Assert.True(TypedHub.NeedsGoodsHub(BusinessTypes.JewelryStore));
    }

    [Fact]
    public void FactoryConnect_clothing_flagship_does_not_take_the_jewelry_spoke()
    {
        var api = GameApi.Live();
        var holds = new[]
        {
            new WarehouseHold(JewelryHub, HubStreet, HubNumber, Jewelry, 210),
        };
        var needs = new[]
        {
            new GoodsNeed(JewelryStore, Jewelry),
            new GoodsNeed(ClothingFlagship, Jewelry),
        };
        var sales = new[]
        {
            new DailyUnits(JewelryStore, Jewelry, 90, 4),
        };
        var links = FactoryConnect.RetailLinks(
            api,
            holds,
            needs,
            sales,
            jewelryStores: new[] { JewelryStore });
        var jewelry = Assert.Single(links);
        Assert.Equal(JewelryStore, jewelry.Store);
        Assert.Equal(JewelryHub, jewelry.Warehouse);
        Assert.Equal(Jewelry, jewelry.Item);
        Assert.Equal(StoreConnect.SmartTarget(4), jewelry.Target);
        Assert.DoesNotContain(links, link => link.Store == ClothingFlagship);
    }

    [Fact]
    public void FactoryConnect_jewelry_spoke_takes_jewelrystore_hub_over_the_import_hub()
    {
        var links = FactoryConnect.RetailLinks(
            GameApi.Live(),
            new[]
            {
                new WarehouseHold("Import Hub 11 23rd Street, Industry City", "ba:street_twentythirdstreet", 11, Jewelry, 400),
                new WarehouseHold(JewelryHub, HubStreet, HubNumber, Jewelry, 210),
            },
            new[] { new GoodsNeed(JewelryStore, Jewelry) },
            new[] { new DailyUnits(JewelryStore, Jewelry, 90, 4) },
            jewelryStores: new[] { JewelryStore });
        var jewelry = Assert.Single(links);
        Assert.Equal(JewelryHub, jewelry.Warehouse);
        Assert.NotEqual("Import Hub 11 23rd Street, Industry City", jewelry.Warehouse);
        Assert.Equal(StoreConnect.SmartTarget(4), jewelry.Target);
    }

    [Fact]
    public void FactoryConnect_rents_one_jewelry_flagship_after_the_hub_exists()
    {
        Assert.False(FactoryConnect.ShouldRentJewelryFlagship(
            jewelryHubOwned: false,
            jewelryFlagshipOwned: false));
        Assert.True(FactoryConnect.ShouldRentJewelryFlagship(
            jewelryHubOwned: true,
            jewelryFlagshipOwned: false));
        Assert.False(FactoryConnect.ShouldRentJewelryFlagship(
            jewelryHubOwned: true,
            jewelryFlagshipOwned: true));
        Assert.Equal(BusinessTypes.JewelryStore, FactoryConnect.FlagshipType);
        Assert.Equal("M1", FactoryConnect.FlagshipSize);
        Assert.Equal("Competitive", FactoryConnect.FlagshipDesign);
        Assert.NotEqual(RetailFlagship.Type, FactoryConnect.FlagshipType);
    }

    [Fact]
    public void JewelryFlagship_skips_queue_quote_until_the_hub_or_an_unfitted_flagship()
    {
        Assert.False(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: false,
            flagshipCount: 0,
            unfitted: false));
        Assert.True(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false));
        Assert.True(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: true,
            flagshipCount: 1,
            unfitted: true));
        Assert.False(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: true,
            flagshipCount: 1,
            unfitted: false));
        Assert.Equal("ChaoticCEO.Core", typeof(JewelryFlagship).Assembly.GetName().Name);
    }

    [Fact]
    public void JewelryFlagship_queues_tier_three_rent_after_the_hub_exists()
    {
        Assert.False(JewelryFlagship.TryQueue(
            jewelryHubOwned: false,
            flagshipCount: 0,
            unfitted: false,
            lotCost: 40_000m,
            stampDue: 252_870m,
            finishDue: 0m,
            out _,
            out _,
            out _));
        Assert.True(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false,
            lotCost: 40_000m,
            stampDue: 252_870m,
            finishDue: 1_200m,
            out var tier,
            out var target,
            out var cost));
        Assert.Equal(JewelryFlagship.Growth, tier);
        Assert.Equal(JewelryFlagship.RentTarget, target);
        Assert.Equal(294_070m, cost);
        Assert.Equal(CapitalQueue.Growth, tier);
        Assert.Equal("ChaoticCEO.Core", typeof(JewelryFlagship).Assembly.GetName().Name);
        Assert.False(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 1,
            unfitted: false,
            lotCost: 40_000m,
            stampDue: 252_870m,
            finishDue: 0m,
            out _,
            out _,
            out _));
        Assert.Equal(35_000m, JewelryFlagship.CheapestLegalLotCost(
            new[]
            {
                new RetailLot("ba:street_fifthavenue", 12, "ba:neighborhood_lowermanhattan", "M1", 75, 0.6m, 1_000m, 48_000m, 0),
                new RetailLot("ba:street_broadway", 8, "ba:neighborhood_lowermanhattan", "M1", 75, 0.4m, 900m, 35_000m, 0),
                new RetailLot("ba:street_thirdstreet", 4, "ba:neighborhood_garmentdistrict", "C1", 30, 0.5m, 400m, 12_000m, 0),
            },
            System.Array.Empty<OwnedLot>()));
    }

    [Fact]
    public void JewelryFlagship_queues_tier_one_stamp_when_the_flagship_is_unfitted()
    {
        Assert.True(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 1,
            unfitted: true,
            lotCost: 40_000m,
            stampDue: 252_870m,
            finishDue: 1_200m,
            out var tier,
            out var target,
            out var cost));
        Assert.Equal(JewelryFlagship.InFlight, tier);
        Assert.Equal(JewelryFlagship.StampTarget, target);
        Assert.Equal(254_070m, cost);
        Assert.Equal(CapitalQueue.InFlight, tier);
        Assert.NotEqual(40_000m, cost);
    }

    [Fact]
    public void JewelryFlagship_keeps_factory_raws_above_the_m1_queue()
    {
        Assert.True(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false,
            lotCost: 0m,
            stampDue: 252_870m,
            finishDue: 0m,
            out var tier,
            out var target,
            out var cost));
        var jewelry = CapitalQueue.Top(new[] { new CapitalItem(tier, target, cost) });
        Assert.NotNull(jewelry);
        Assert.Equal("jewelry-m1", jewelry!.Target);

        const decimal cash = 224_356.86m;
        const decimal reserve = 40_000m;
        const decimal rawDue = 184_313.01485520m;
        Assert.True(CapitalQueue.CanSpend(
            cash,
            reserve,
            rawDue,
            jewelry,
            CapitalQueue.Survival));
        Assert.False(CapitalQueue.CanSpend(
            cash,
            reserve,
            WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m),
            jewelry,
            CapitalQueue.Upgrade));
        Assert.True(CapitalQueue.HoldActive(CapitalQueue.Available(cash, reserve), jewelry));
    }

    [Fact]
    public void Harvest_day_87_raw_clip_makes_the_jewelry_shortfall_ineligible_for_self_fund()
    {
        // Harvest: 1.27.2 Wanda Tocco cp_04 day 87. Stamp 252870, morning Available 184356.86,
        // factory raw clip ~184313, profit 74328. Naive shortfall looks self-fundable.
        const decimal stamp = 252_870m;
        const decimal avail = 184_356.86m;
        const decimal rawDue = 184_313.01485520m;
        const decimal profit = 74_328m;
        const decimal dailyCost = 1_000m;
        var cash = avail + Money.Reserve(dailyCost);
        var naiveShortfall = stamp - avail;
        Assert.True(naiveShortfall <= profit * Money.SelfFundDays);
        Assert.True(JewelryFlagship.LooksSelfFundable(naiveShortfall, profit));

        var durable = JewelryFlagship.DurableAvailable(avail, rawDue);
        var durableShortfall = stamp - durable;
        Assert.True(durable < 50m);
        Assert.True(durableShortfall > profit * JewelryFlagship.SelfFundDays);
        Assert.False(JewelryFlagship.LooksSelfFundable(durableShortfall, profit));
        Assert.Equal(Money.SelfFundDays, JewelryFlagship.SelfFundDays);

        var top = new CapitalItem(CapitalQueue.Growth, JewelryFlagship.RentTarget, stamp);
        var skipped = Money.Decide(
            stage: 2,
            cash,
            dailyCost,
            profit,
            offers: new[] { new LoanOffer(260_000m, 200, BankLoan.Vantander) },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top);
        Assert.False(skipped.Chosen);
        Assert.Equal("self_fund", Money.LoanRefusal(
            2,
            cash,
            dailyCost,
            profit,
            new[] { new LoanOffer(260_000m, 200, BankLoan.Vantander) },
            null,
            0m,
            0,
            0m,
            top,
            0m));

        var borrowed = Money.Decide(
            stage: 2,
            cash,
            dailyCost,
            profit,
            offers: new[] { new LoanOffer(260_000m, 200, BankLoan.Vantander) },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top,
            continuitySpend: rawDue);
        Assert.True(borrowed.Chosen);
        Assert.Equal("loan", borrowed.Action);
        Assert.Equal(260_000m, borrowed.Amount);
        Assert.NotEqual("self_fund", Money.LoanRefusal(
            2,
            cash,
            dailyCost,
            profit,
            new[] { new LoanOffer(260_000m, 200, BankLoan.Vantander) },
            null,
            0m,
            0,
            0m,
            top,
            0m,
            continuitySpend: rawDue));

        // Harvest: day 90 morning Available 230619.06 still under stamp 252870.
        // Naive shortfall 22250.94 is inside two days of 40542 profit; raw clip ~230598
        // leaves durable Available near zero, so the same SelfFundDays gate must borrow.
        const decimal day90Avail = 230_619.06m;
        const decimal day90Raw = 230_598m;
        const decimal day90Profit = 40_542m;
        var day90Naive = stamp - day90Avail;
        Assert.True(day90Naive <= day90Profit * Money.SelfFundDays);
        Assert.False(JewelryFlagship.LooksSelfFundable(
            stamp - JewelryFlagship.DurableAvailable(day90Avail, day90Raw),
            day90Profit));
    }

    [Fact]
    public void JewelryFlagship_cash_miss_logs_need_stamp_and_avail()
    {
        var line = JewelryFlagship.MissLine(
            87,
            "cash",
            need: 252_870m,
            stamp: 252_870m,
            avail: 184_356.86m);
        Assert.StartsWith("retail.missed ", line);
        Assert.Contains("reason=cash", line);
        Assert.Contains("need=252870", line);
        Assert.Contains("stamp=252870", line);
        Assert.Contains("avail=184356.86", line);
        Assert.Contains("day=87", line);
        var clothing = RetailFlagship.MissLine(36, "cash");
        Assert.Contains("reason=cash", clothing);
        Assert.DoesNotContain("need=", clothing);
    }

    [Fact]
    public void FactoryConnect_live_requires_hub_stock_and_retail_shelf_stock()
    {
        Assert.False(FactoryConnect.Live(hubUnits: 0, shelfUnits: 12));
        Assert.False(FactoryConnect.Live(hubUnits: 40, shelfUnits: 0));
        Assert.True(FactoryConnect.Live(hubUnits: 40, shelfUnits: 12));
        var line = FactoryConnect.LiveLine(91, FactoryStreet, FactoryNumber, hubUnits: 40, shelfUnits: 12);
        Assert.Contains("factory.live", line);
        Assert.Contains("hub=40", line);
        Assert.Contains("shelf=12", line);
        Assert.Contains("item=" + Jewelry, line);
    }

    [Fact]
    public void Chain_factory_output_then_jewelry_hub_then_retail_shelf()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Factory LM → Jewelry hub → jewelry M1 queued → raw clip keeps durable avail under stamp → loan not skipped as self_fund → retail shelf
        // Winner: the factory plan delivers expensive jewelry to Jewelrystore Hub. The clothing flagship and a direct store destination lose. Self-fund on the naive stamp shortfall loses to the durable shortfall after the Tier 0 raw clip.
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
        Assert.True(FactoryStaff.Produced(units: 30));
        Assert.True(FactoryConnect.PipelineReady(factoryProduced: true));
        Assert.True(FactoryConnect.ShouldRentJewelryHub(factoryProduced: true, jewelryHubOwned: false));
        Assert.Equal("Jewelrystore Hub", TypedHub.HubName(BusinessTypes.JewelryStore));
        Assert.False(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: false,
            flagshipCount: 0,
            unfitted: false));

        var warehousePick = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            new[]
            {
                new LogisticsWarehouse(FactoryStreet, FactoryNumber, factory: true),
                new LogisticsWarehouse("ba:street_twentythirdstreet", 11, factory: false),
            },
            System.Array.Empty<LogisticsBind>(),
            Seated("lm-wh"),
            90,
            HqStreet,
            HqNumber);
        Assert.Equal(11, warehousePick.WarehouseNumber);
        Assert.NotEqual(FactoryNumber, warehousePick.WarehouseNumber);

        var factoryPick = Decide(person: Seated("lm-factory"));
        Assert.Equal(LogisticsStep.Bind, factoryPick.Step);
        Assert.Equal(FactoryNumber, factoryPick.WarehouseNumber);
        Assert.Contains("isFactory=true", factoryPick.BoundLine);

        var dest = FactoryConnect.HubDestination(
            FactoryStreet,
            FactoryNumber,
            JewelryHub,
            HubStreet,
            HubNumber,
            daily: 30);
        Assert.Equal(JewelryHub, dest.Store);
        Assert.Equal(Jewelry, dest.Item);
        Assert.False(FactoryConnect.CanDeliverToStore());
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, Jewelry));
        Assert.False(FactoryConnect.ImportHubFeeds(Jewelry));

        Assert.True(FactoryConnect.ShouldRentJewelryFlagship(
            jewelryHubOwned: true,
            jewelryFlagshipOwned: false));
        Assert.True(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false));
        Assert.True(FactoryConnect.ShouldFillTruck(factoryFitted: true, slotFilled: false));
        Assert.Equal("ChaoticCEO.Core", typeof(FactoryConnect).Assembly.GetName().Name);
        var jewelryNeeds = new List<GoodsNeed>();
        Supply.FromStore(
            jewelryNeeds,
            new List<DailyUnits>(),
            BusinessTypes.JewelryStore,
            JewelryStore,
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Contains(jewelryNeeds, need => need.Item == Jewelry);
        var links = FactoryConnect.RetailLinks(
            GameApi.Live(),
            new[] { new WarehouseHold(JewelryHub, HubStreet, HubNumber, Jewelry, 210) },
            new[] { new GoodsNeed(JewelryStore, Jewelry) },
            new[] { new DailyUnits(JewelryStore, Jewelry, 90, 4) },
            jewelryStores: new[] { JewelryStore });
        var shelf = Assert.Single(links);
        Assert.Equal(JewelryStore, shelf.Store);
        Assert.Equal(JewelryHub, shelf.Warehouse);
        var importWins = FactoryConnect.RetailLinks(
            GameApi.Live(),
            new[]
            {
                new WarehouseHold("Import Hub 11 23rd Street, Industry City", "ba:street_twentythirdstreet", 11, Jewelry, 400),
                new WarehouseHold(JewelryHub, HubStreet, HubNumber, Jewelry, 210),
            },
            new[] { new GoodsNeed(JewelryStore, Jewelry) },
            new[] { new DailyUnits(JewelryStore, Jewelry, 90, 4) },
            jewelryStores: new[] { JewelryStore });
        Assert.Equal(JewelryHub, Assert.Single(importWins).Warehouse);
        Assert.True(FactoryConnect.Live(hubUnits: 210, shelfUnits: 33));
        Assert.Contains("factory.live", FactoryConnect.LiveLine(91, FactoryStreet, FactoryNumber, 210, 33));

        Assert.True(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false,
            lotCost: 0m,
            stampDue: 252_870m,
            finishDue: 0m,
            out var queueTier,
            out var queueTarget,
            out var queueCost));
        var queued = CapitalQueue.Top(new[] { new CapitalItem(queueTier, queueTarget, queueCost) });
        Assert.Equal("jewelry-m1", queued!.Target);
        Assert.True(CapitalQueue.CanSpend(
            cash: 224_356.86m,
            reserve: 40_000m,
            cost: 184_313.01485520m,
            queued,
            CapitalQueue.Survival));

        const decimal day87Avail = 184_356.86m;
        const decimal day87Raw = 184_313.01485520m;
        const decimal day87Profit = 74_328m;
        var day87Cash = day87Avail + Money.Reserve(1_000m);
        var durableAvail = JewelryFlagship.DurableAvailable(day87Avail, day87Raw);
        Assert.True(252_870m - day87Avail <= day87Profit * Money.SelfFundDays);
        Assert.False(JewelryFlagship.LooksSelfFundable(252_870m - durableAvail, day87Profit));
        var loan = Money.Decide(
            stage: 2,
            day87Cash,
            dailyCost: 1_000m,
            day87Profit,
            offers: new[] { new LoanOffer(260_000m, 200, BankLoan.Vantander) },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: queued,
            continuitySpend: day87Raw);
        Assert.True(loan.Chosen);
        Assert.Equal("loan", loan.Action);

        var afterLoan = day87Cash + loan.Amount - day87Raw;
        var pick = JewelryFlagship.Pick(
            new[]
            {
                new RetailLot(
                    "ba:street_fifthavenue",
                    12,
                    "ba:neighborhood_lowermanhattan",
                    "M1",
                    75,
                    0.5m,
                    1_000m,
                    0m,
                    0),
            },
            System.Array.Empty<OwnedLot>(),
            afterLoan,
            Money.Reserve(1_000m),
            stampDue: 252_870m,
            finishDue: 0m);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_fifthavenue", pick.Street);
        var miss = JewelryFlagship.MissLine(87, "cash", 252_870m, 252_870m, day87Avail);
        Assert.Contains("need=252870", miss);
        Assert.Contains("stamp=252870", miss);
        Assert.Contains("avail=184356.86", miss);
    }

    [Fact]
    public void Chain_named_jewelry_store_then_hub_stock_then_retail_spoke()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Factory LM → Jewelry hub → jewelry M1 named → retail shelf
        // Winner: a named jewelry store takes Jewelrystore Hub stock. A blank BusinessName loses, and an Import Hub jewelry feed drop loses to the factory_out route.
        Assert.True(FactoryConnect.PipelineReady(factoryProduced: true));
        Assert.True(FactoryConnect.ShouldRentJewelryHub(factoryProduced: true, jewelryHubOwned: false));
        Assert.True(FactoryConnect.ShouldRentJewelryFlagship(
            jewelryHubOwned: true,
            jewelryFlagshipOwned: false));
        var blank = "";
        Assert.False(Supply.PlayerStore(blank, rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
        var name = Starter.BusinessName(
            BusinessTypes.JewelryStore,
            "ba:neighborhood_lowermanhattan",
            "ba:street_eighthstreet",
            9);
        Assert.Equal("Jewelry Store 9 8th Street, Lower Manhattan", name);
        Assert.True(Supply.PlayerStore(name, rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
        var jewelryNeeds = new List<GoodsNeed>();
        Supply.FromBuilding(
            jewelryNeeds,
            new List<DailyUnits>(),
            new StoreRecord(
                name,
                rentedByPlayer: true,
                ownedByPlayer: false,
                rivalId: null,
                BusinessTypes.JewelryStore,
                "ba:street_eighthstreet 9"),
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Contains(jewelryNeeds, need => need.Item == Jewelry);
        var unnamedNeeds = new List<GoodsNeed>();
        Supply.FromBuilding(
            unnamedNeeds,
            new List<DailyUnits>(),
            new StoreRecord(
                blank,
                rentedByPlayer: true,
                ownedByPlayer: false,
                rivalId: null,
                BusinessTypes.JewelryStore,
                "ba:street_eighthstreet 9"),
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Empty(unnamedNeeds);
        var links = FactoryConnect.RetailLinks(
            GameApi.Live(),
            new[] { new WarehouseHold(JewelryHub, HubStreet, HubNumber, Jewelry, 242) },
            jewelryNeeds,
            System.Array.Empty<DailyUnits>(),
            jewelryStores: new[] { "ba:street_eighthstreet 9" });
        var shelf = Assert.Single(links);
        Assert.Equal("ba:street_eighthstreet 9", shelf.Store);
        Assert.Equal(JewelryHub, shelf.Warehouse);
        Assert.Equal(Jewelry, shelf.Item);
        Assert.False(FactoryConnect.ImportHubFeeds(Jewelry));
        Assert.True(FactoryConnect.Live(hubUnits: 242, shelfUnits: 12));
    }

    [Fact]
    public void Chain_jewelry_need_then_cheap_import_then_hub_feed_then_g2()
    {
        // Chain: jewelry flagship rented → cheapjewelry need → skip garment importer → Bluestone cheapjewelry → jewelry hub feed → shelf cargo → g2 true
        var needs = new List<GoodsNeed>();
        var burn = new List<DailyUnits>();
        Supply.FromStore(
            needs,
            burn,
            BusinessTypes.JewelryStore,
            "ba:street_eighthstreet 9",
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Contains(needs, need => need.Item == CheapJewelry);

        var unitedOcean = new[]
        {
            Clothing,
            PaperBag,
        };
        var bluestone = new[]
        {
            PaperBag,
            CheapJewelry,
        };
        var clothingAndJewelry = new List<GoodsNeed>(needs)
        {
            new GoodsNeed("ba:street_fifthavenue 57", Clothing),
        };
        Assert.Equal(-1, Restock.JewelryImporter(new IReadOnlyList<string>[] { unitedOcean }));
        Assert.Equal(1, Restock.JewelryImporter(new IReadOnlyList<string>[] { unitedOcean, bluestone }));
        var opening = Restock.OpeningSkus(
            "durables",
            System.Array.Empty<DailyUnits>(),
            bluestone,
            clothingAndJewelry);
        Assert.Contains(CheapJewelry, opening);
        Assert.DoesNotContain(Jewelry, opening);
        Assert.DoesNotContain(Clothing, opening);
        Assert.Equal(
            Restock.Cover(FactoryConnect.JewelryOpeningDaily),
            Restock.OpeningCover(CheapJewelry, 0));
        Assert.Equal(
            StoreConnect.SmartTarget(FactoryConnect.JewelryOpeningDaily),
            StoreConnect.SmartTarget(StoreConnect.OpeningDaily(CheapJewelry, 0)));
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, CheapJewelry));
        Assert.True(FactoryConnect.ImportHubFeeds(CheapJewelry));

        var stocked = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                FactoryConnect.JewelryCatalog(),
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [CheapJewelry] = 25,
                    [Jewelry] = 355,
                    [PaperBag] = 392,
                },
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 43,
                dailyRevenue: 86843.68m,
                recentOpenDayProfits: new[] { 92196.76m, 90144.04m, 80191.85m },
                businessType: BusinessTypes.JewelryStore));
        // Winner: g2 true once cheap jewelry sits with expensive jewelry and bags.
        Assert.True(stocked.Stocked);
        Assert.NotEqual("g2", Stall.FailedGate(stocked));
    }

    [Fact]
    public void Chain_missing_cheapjewelry_keeps_jewelry_g2_false_and_stalls()
    {
        // Chain: jewelry flagship rented → cheapjewelry need → import cheapjewelry → empty cheap shelf → g2 false → stuck
        var needs = new List<GoodsNeed>();
        Supply.FromStore(
            needs,
            new List<DailyUnits>(),
            BusinessTypes.JewelryStore,
            "ba:street_eighthstreet 9",
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        var opening = Restock.OpeningSkus(
            "durables",
            System.Array.Empty<DailyUnits>(),
            new[] { PaperBag, CheapJewelry },
            needs);
        var emptyCheap = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                FactoryConnect.JewelryCatalog(),
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [CheapJewelry] = 0,
                    [Jewelry] = 355,
                    [PaperBag] = 392,
                },
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 43,
                dailyRevenue: 86843.68m,
                recentOpenDayProfits: new[] { 92196.76m, 90144.04m, 80191.85m },
                businessType: BusinessTypes.JewelryStore));
        // Winner: missing cheap jewelry. Expensive jewelry sales do not clear g2.
        Assert.Contains(CheapJewelry, opening);
        Assert.False(emptyCheap.Stocked);
        Assert.Equal("g2", Stall.FailedGate(emptyCheap));
        var pause = Stall.Decide(emptyCheap, Stall.StuckDays, new[] { "restock" });
        Assert.True(pause.Pause);
    }

    [Fact]
    public void Chain_jewelry_midnight_zero_then_post_truck_73_clears_g2_and_avoids_stuck()
    {
        // Chain: jewelry flagship rented → cheapjewelry need → skip garment importer → Bluestone cheapjewelry → jewelry hub feed → midnight g2 false → hour 2 shelf 73 → hour 8 g2 true → stall clear
        var tempDir = Path.Combine(Path.GetTempPath(), "ceo-jewelry-open-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            Stall.Clear();
            var needs = new List<GoodsNeed>();
            Supply.FromStore(
                needs,
                new List<DailyUnits>(),
                BusinessTypes.JewelryStore,
                "ba:street_eighthstreet 9",
                System.Array.Empty<string>(),
                System.Array.Empty<SaleTick>(),
                FactoryConnect.JewelryCatalog());
            Assert.Contains(needs, need => need.Item == CheapJewelry);

            var midnight = JewelryShelf(cheap: 0);
            StoreHealth.RecordMany(tempDir, new[] { midnight });
            Assert.False(midnight.Stocked);
            Assert.True(StoreHealth.AnyUnstocked());
            Assert.False(StoreHealth.OpenDumpDue(day: 95, hour: 0, lastOpenDumpDay: 94, anyUnstocked: true));
            Assert.False(Stall.Track(tempDir, midnight, day: 95, hour: 0).Pause);

            var open = JewelryShelf(cheap: 73);
            Assert.True(StoreHealth.OpenDumpDue(day: 95, hour: 8, lastOpenDumpDay: 94, anyUnstocked: StoreHealth.AnyUnstocked()));
            StoreHealth.RecordMany(tempDir, new[] { open });
            // Winner: hour 8 post-truck cargo. Midnight g2=false does not pause.
            Assert.True(open.Stocked);
            Assert.False(StoreHealth.AnyUnstocked());
            Assert.False(Stall.Track(tempDir, open, day: 95, hour: 8).Pause);
            Assert.NotEqual("g2", Stall.FailedGate(open));
        }
        finally
        {
            StoreHealth.Reset();
            Stall.Clear();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_jewelry_still_zero_after_post_truck_open_still_pauses_stuck()
    {
        // Chain: jewelry flagship rented → cheapjewelry need → import cheapjewelry → empty cheap shelf → hour 8 still g2 false → stuck
        var tempDir = Path.Combine(Path.GetTempPath(), "ceo-jewelry-stuck-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            Stall.Clear();
            var empty = JewelryShelf(cheap: 0);
            Assert.True(StoreHealth.OpenDumpDue(day: 95, hour: 8, lastOpenDumpDay: 94, anyUnstocked: true));
            StoreHealth.RecordMany(tempDir, new[] { empty });
            Stall.Track(tempDir, empty, day: 93, hour: 8);
            Stall.Track(tempDir, empty, day: 94, hour: 8);
            var remedy = Stall.Track(tempDir, empty, day: 95, hour: 8);
            Assert.Equal("restock", remedy.Action);
            Stall.Track(tempDir, empty, day: 96, hour: 8);
            Stall.Track(tempDir, empty, day: 97, hour: 8);
            var pause = Stall.Track(tempDir, empty, day: 98, hour: 8);
            // Winner: missing cheap jewelry after open still pauses. Hour 8 does not weaken the SKU lock.
            Assert.True(pause.Pause);
            Assert.Equal("g2", pause.Gate);
        }
        finally
        {
            StoreHealth.Reset();
            Stall.Clear();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_jewelry_opening_cover_holds_cheap_shelf_from_day_93_through_day_99()
    {
        // Chain: jewelry flagship rented → cheapjewelry need → skip garment importer → Bluestone cheapjewelry → Import Hub → jewelry hub feed → shelf cargo → g2 true → days 93-99 cheap shelf hold
        const int liveBurn = 69;
        var needs = new List<GoodsNeed>();
        Supply.FromStore(
            needs,
            new List<DailyUnits>(),
            BusinessTypes.JewelryStore,
            "ba:street_eighthstreet 9",
            System.Array.Empty<string>(),
            System.Array.Empty<SaleTick>(),
            FactoryConnect.JewelryCatalog());
        Assert.Contains(needs, need => need.Item == CheapJewelry);
        var unitedOcean = new[] { Clothing, PaperBag };
        var bluestone = new[] { PaperBag, CheapJewelry };
        Assert.Equal(-1, Restock.JewelryImporter(new IReadOnlyList<string>[] { unitedOcean }));
        Assert.Equal(1, Restock.JewelryImporter(new IReadOnlyList<string>[] { unitedOcean, bluestone }));
        var opening = Restock.OpeningSkus(
            "durables",
            System.Array.Empty<DailyUnits>(),
            bluestone,
            needs);
        Assert.Contains(CheapJewelry, opening);
        Assert.True(TypedHub.ShouldFeed(BusinessTypes.JewelryStore, CheapJewelry));
        Assert.True(FactoryConnect.ImportHubFeeds(CheapJewelry));

        var cover = Restock.OpeningCover(CheapJewelry, 0);
        var spoke = StoreConnect.SmartTarget(StoreConnect.OpeningDaily(CheapJewelry, 0));
        Assert.True(cover > Restock.Cover(Wholesaler.OpeningDailyGuess));
        Assert.True(spoke > 9);
        Assert.True(cover >= spoke);

        var hub = cover;
        var shelf = 0;
        var daily = 0;
        for (var day = 93; day <= 99; day++)
        {
            var target = StoreConnect.SmartTarget(StoreConnect.OpeningDaily(CheapJewelry, daily));
            var need = target - shelf;
            if (need > 0)
            {
                var moved = need < hub ? need : hub;
                shelf += moved;
                hub -= moved;
            }

            var open = JewelryShelf(cheap: shelf);
            Assert.True(shelf > 0, "day " + day + " hour 8 shelf");
            Assert.True(open.Stocked);
            Assert.NotEqual("g2", Stall.FailedGate(open));
            shelf -= liveBurn;
            Assert.True(shelf >= 0, "day " + day + " close shelf");
            daily = liveBurn;
        }

        // Winner: week cover. 207 with a 9-unit spoke stockouts on day 93.
        Assert.True(cover > 207);
        var thinHub = Restock.Cover(Wholesaler.OpeningDailyGuess);
        var thinSpoke = StoreConnect.SmartTarget(1);
        var thinShelf = thinSpoke < thinHub ? thinSpoke : thinHub;
        Assert.Equal(9, thinSpoke);
        thinShelf -= thinSpoke;
        Assert.Equal(0, thinShelf);
        Assert.False(JewelryShelf(cheap: thinShelf).Stocked);
    }

    [Fact]
    public void Chain_direct_factory_to_store_loses_to_the_jewelry_hub()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Factory LM → Jewelry hub → retail shelf
        // Winner when both destinations match: Jewelrystore Hub. A jewelry store is not a factory destination.
        Assert.True(FactoryConnect.IsFactoryDestination(jewelryHub: true, retailStore: false));
        Assert.False(FactoryConnect.IsFactoryDestination(jewelryHub: false, retailStore: true));
        Assert.False(FactoryConnect.CanDeliverToStore());
        var dest = FactoryConnect.HubDestination(
            FactoryStreet,
            FactoryNumber,
            JewelryHub,
            HubStreet,
            HubNumber,
            daily: 30);
        Assert.Equal(JewelryHub, dest.Store);
        Assert.NotEqual(JewelryStore, dest.Store);
        Assert.NotEqual(ClothingFlagship, dest.Store);
    }

    private static LogisticsPick Decide(
        bool factoryProduced = true,
        IReadOnlyList<LogisticsWarehouse>? warehouses = null,
        IReadOnlyList<LogisticsBind>? binds = null,
        LogisticsPerson? person = null)
    {
        return FactoryConnect.Decide(
            factoryProduced,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            warehouses ?? new[] { Warehouse(FactoryStreet, FactoryNumber) },
            binds ?? System.Array.Empty<LogisticsBind>(),
            person,
            90,
            HqStreet,
            HqNumber);
    }

    private static LogisticsPerson Seated(string id = "lm-factory", float skill = 22f)
    {
        return new LogisticsPerson(id, skill, candidate: false, seated: true);
    }

    private static LogisticsWarehouse Warehouse(string street, int number)
    {
        return new LogisticsWarehouse(street, number, factory: true);
    }

    private static StoreHealth JewelryShelf(int cheap)
    {
        return StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                FactoryConnect.JewelryCatalog(),
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [CheapJewelry] = cheap,
                    [Jewelry] = 355,
                    [PaperBag] = 392,
                },
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 53,
                dailyRevenue: 100493m,
                recentOpenDayProfits: new[] { 14472.42m, 98117.14m, 93364.61m },
                businessType: BusinessTypes.JewelryStore));
    }
}
