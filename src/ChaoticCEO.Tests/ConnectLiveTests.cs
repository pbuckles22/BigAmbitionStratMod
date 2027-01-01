using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class ConnectLiveTests
{
    private const string HqStreet = "ba:street_thirdavenue";
    private const int HqNumber = 12;
    private const string HqAddress = "ba:street_thirdavenue 12";
    private const string WarehouseStreet = "ba:street_twentythirdstreet";
    private const int WarehouseNumber = 11;
    private const string Gift = "ba:itemname_cheapgift";
    private const string GiftShop = "ba:street_fifthavenue 36";
    private const string OtherShop = "ba:street_sixthavenue 12";
    private const string Wholesaler = "ba:street_firststreet 37";
    private const string Hub = "W2";

    [Fact]
    public void Connect_smart_delivery_target_is_seven_day_burn_times_1_15()
    {
        Assert.Equal(7m, StoreConnect.SmartDays);
        Assert.Equal(1.15m, StoreConnect.SmartBuffer);
        Assert.Equal(33, StoreConnect.SmartTarget(daily: 4));
        Assert.Equal(49, StoreConnect.SmartTarget(daily: 6));
        Assert.Equal(0, StoreConnect.SmartTarget(daily: 0));
        Assert.Equal(ChaoticCEO.Wholesaler.OpeningDailyGuess, StoreConnect.OpeningDaily("ba:itemname_classiccheapfemaleclothing", 0));
        Assert.Equal(ChaoticCEO.Wholesaler.OpeningDailyGuess, StoreConnect.OpeningDaily("ba:itemname_paperbag", 0));
        Assert.Equal(1, StoreConnect.OpeningDaily("ba:itemname_cheapgift", 0));
        Assert.Equal(FactoryConnect.JewelryOpeningDaily, StoreConnect.OpeningDaily("ba:itemname_cheapjewelry", 0));
        Assert.Equal(
            StoreConnect.SmartTarget(FactoryConnect.JewelryOpeningDaily),
            StoreConnect.SmartTarget(StoreConnect.OpeningDaily("ba:itemname_cheapjewelry", 0)));
        Assert.True(StoreConnect.SmartTarget(StoreConnect.OpeningDaily("ba:itemname_cheapjewelry", 0)) > 9);
        Assert.Equal(4, StoreConnect.OpeningDaily("ba:itemname_classiccheapfemaleclothing", 4));
        Assert.NotEqual(Restock.Cover(daily: 6), StoreConnect.SmartTarget(daily: 6));
        Assert.NotEqual(Supply.RefillDays * 6, StoreConnect.SmartTarget(daily: 6));
        Assert.True(StoreConnect.WritesLive);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            GameApi.Live().Call("delivery"));
        Assert.Equal("Entities.DeliveryContract.Remove", GameApi.Live().Call("wholesaler contract drop"));
        Assert.False(LogisticsStaff.WritesDestinations);
        Assert.False(StoreConnect.RouteReady(maxDestinations: 0));
        Assert.True(StoreConnect.RouteReady(maxDestinations: 4));
        Assert.True(StoreConnect.RouteReady(maxDestinations: 8));
    }

    [Fact]
    public void Connect_keeps_the_wholesaler_until_the_hub_holds_refill_days()
    {
        var api = GameApi.Live();
        var stops = new[] { Contract(Wholesaler, GiftShop, Gift) };
        var holds = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 8) };
        var needs = new[] { new GoodsNeed(GiftShop, Gift) };
        var sales = new[] { new DailyUnits(GiftShop, Gift, 21, 4) };

        Assert.Equal(7, Supply.RefillDays);
        Assert.False(StoreConnect.DropReady(onHand: 8, daily: 4));
        Assert.False(StoreConnect.DropReady(onHand: 27, daily: 4));
        Assert.True(StoreConnect.DropReady(onHand: 28, daily: 4));
        Assert.False(StoreConnect.DropReady(onHand: 28, daily: 4, fridge: 3));
        Assert.False(StoreConnect.DropReady(onHand: 28, daily: 4, fridge: 4));
        Assert.True(StoreConnect.DropReady(onHand: 28, daily: 4, fridge: 8));
        Assert.False(StoreConnect.DropReady(onHand: 28, daily: 0, fridge: 8));

        var links = StoreConnect.Connect(api, stops, holds, needs, sales);

        var added = Assert.Single(links);
        Assert.Equal(GiftShop, added.Store);
        Assert.Equal(Hub, added.Warehouse);
        Assert.Equal("", added.Drop);
        Assert.Equal(StoreConnect.SmartTarget(4), added.Target);
        var routes = StoreConnect.Apply(stops, links);
        Assert.Contains(routes, stop => stop.Destination == GiftShop && stop.Warehouse == Wholesaler && stop.Day == 1016);
        Assert.Contains(
            routes,
            stop => stop.Destination == GiftShop && stop.Warehouse == Hub && stop.Item == Gift && stop.Day == null);
    }

    [Fact]
    public void Connect_drops_the_wholesaler_only_after_the_hub_holds_refill_days()
    {
        var api = GameApi.Live();
        var stops = new[] { Contract(Wholesaler, GiftShop, Gift) };
        var holds = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 28) };
        var needs = new[] { new GoodsNeed(GiftShop, Gift) };
        var sales = new[] { new DailyUnits(GiftShop, Gift, 21, 4) };

        var links = StoreConnect.Connect(api, stops, holds, needs, sales);

        var dropped = Assert.Single(links);
        Assert.Equal(GiftShop, dropped.Store);
        Assert.Equal(Hub, dropped.Warehouse);
        Assert.Equal(Gift, dropped.Item);
        Assert.Equal(StoreConnect.SmartTarget(4), dropped.Target);
        Assert.Equal("Entities.DeliveryContract.Remove", dropped.Drop);
        var thin = StoreConnect.Connect(
            api,
            stops,
            holds,
            needs,
            sales,
            fridges: new[] { new StoreFridge(GiftShop, Gift, 3) });
        Assert.Equal("", Assert.Single(thin).Drop);
        var oneDay = StoreConnect.Connect(
            api,
            stops,
            holds,
            needs,
            sales,
            fridges: new[] { new StoreFridge(GiftShop, Gift, 4) });
        Assert.Equal("", Assert.Single(oneDay).Drop);
        var noHistory = StoreConnect.Connect(
            api,
            stops,
            holds,
            needs,
            sales: null,
            fridges: new[] { new StoreFridge(GiftShop, Gift, 8) });
        Assert.Equal("", Assert.Single(noHistory).Drop);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            dropped.Add);
        var routes = StoreConnect.Apply(stops, links);
        Assert.DoesNotContain(routes, stop => stop.Item == Gift && stop.Day != null);
        Assert.Contains(
            routes,
            stop => stop.Destination == GiftShop && stop.Warehouse == Hub && stop.Item == Gift && stop.Day == null);
    }

    [Fact]
    public void Connect_ranks_destinations_highest_profit_first()
    {
        var api = GameApi.Live();
        var holds = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 40) };
        var needs = new[]
        {
            new GoodsNeed(OtherShop, Gift),
            new GoodsNeed(GiftShop, Gift),
        };
        var sales = new[]
        {
            new DailyUnits(OtherShop, Gift, 21, 4),
            new DailyUnits(GiftShop, Gift, 21, 4),
        };
        var profits = new[]
        {
            new StoreProfit(OtherShop, 100m),
            new StoreProfit(GiftShop, 900m),
        };

        var links = StoreConnect.Connect(api, Array.Empty<DeliveryStop>(), holds, needs, sales, profits);
        var ranked = StoreConnect.Rank(links, profits);

        Assert.Equal(2, ranked.Count);
        Assert.Equal(GiftShop, ranked[0].Store);
        Assert.Equal(OtherShop, ranked[1].Store);
        Assert.Equal(900m, profits[1].Profit);
        Assert.True(profits[1].Profit > profits[0].Profit);
    }

    [Fact]
    public void ConnectWatch_retries_on_a_later_day_after_the_hub_is_stocked()
    {
        using var dir = new TempConnect();
        var save = new object();
        var watch = new ConnectWatch();
        var api = GameApi.Live();
        var stops = new[] { Contract(Wholesaler, GiftShop, Gift) };
        var empty = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 3) };
        var stocked = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 28) };
        var needs = new[] { new GoodsNeed(GiftShop, Gift) };
        var sales = new[] { new DailyUnits(GiftShop, Gift, 21, 4) };

        var first = watch.Tick(dir.Path, save, 21, api, stops, empty, needs, sales);
        var later = watch.Tick(dir.Path, save, 30, api, stops, stocked, needs, sales);

        Assert.Empty(first);
        var connected = Assert.Single(later, line => line.StartsWith("store.connected "));
        Assert.Contains("store.connected ", connected);
        Assert.Contains(" day=30 ", connected);
        Assert.Contains(" drop=" + api.Call("wholesaler contract drop"), connected);
        Assert.Contains(" target=" + StoreConnect.SmartTarget(4), connected);
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Contains(log, line => line.StartsWith("warehouse.supplied "));
        Assert.Contains("stores=1", Assert.Single(log, line => line.StartsWith("warehouse.supplied ")));
    }

    [Fact]
    public void ConnectWatch_does_not_mark_the_warehouse_supplied_until_the_wholesaler_drops()
    {
        using var dir = new TempConnect();
        var save = new object();
        var watch = new ConnectWatch();
        var api = GameApi.Live();
        var stops = new[] { Contract(Wholesaler, GiftShop, Gift) };
        var shortHub = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 8) };
        var stocked = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 28) };
        var needs = new[] { new GoodsNeed(GiftShop, Gift) };
        var sales = new[] { new DailyUnits(GiftShop, Gift, 21, 4) };

        var added = watch.Tick(dir.Path, save, 21, api, stops, shortHub, needs, sales);
        var dropped = watch.Tick(dir.Path, save, 30, api, stops, stocked, needs, sales);

        var first = Assert.Single(added, line => line.StartsWith("store.connected "));
        Assert.Contains(" drop= ", first);
        Assert.DoesNotContain(added, line => line.StartsWith("warehouse.supplied "));
        var later = Assert.Single(dropped, line => line.StartsWith("store.connected "));
        Assert.Contains(" drop=" + api.Call("wholesaler contract drop"), later);
        Assert.Contains(dropped, line => line.StartsWith("warehouse.supplied "));
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Single(log, line => line.StartsWith("warehouse.supplied "));
    }

    [Fact]
    public void Chain_import_delivered_then_hub_stocked_then_add_destination_then_drop_wholesaler_then_zero_stockout()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → cash/pallet lock → import delivered → hub stocked → add destination → drop wholesaler → zero stockout
        // Winner: hub stock of 8 with daily 4 keeps the wholesaler; hub stock of 28 drops it. Smart Delivery target is 33.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(WarehouseRent.Ready(cityReady: true, topBarReady: true));

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 70m),
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);

        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        var placed = IndustrialI1Placed();
        Assert.Equal(42, WarehouseFit.PalletCount(placed));
        Assert.True(WarehouseFit.Fitted(pick.Size, WarehouseFit.PalletCount(placed)));

        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: pick.Bays));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.True(VehicleTier.MorningDue(day: 21, lastCheckDay: 20));

        var family = PurchasingStaff.Family(new[]
        {
            BusinessTypes.Gym,
            BusinessTypes.LawFirm,
            BusinessTypes.FastFoodRestaurant,
        });
        Assert.Equal("food", family);
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind("ba:street_pier", 1, "pa-1"),
        }));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
        }));
        Assert.False(LogisticsStaff.WritesDestinations);
        Assert.False(StoreConnect.RouteReady(maxDestinations: 0));
        Assert.True(StoreConnect.RouteReady(maxDestinations: 8));

        var burn = Restock.FamilyBurn(
            "specialty",
            Hub,
            System.Array.Empty<DeliveryStop>(),
            new[] { new DailyUnits(GiftShop, Gift, 21, 4) });
        Assert.Equal(4, burn);
        var order = Assert.Single(Restock.Order(
            GameApi.Live(),
            new[] { new WarehouseLevel(Hub, "specialty", onHand: 0, daily: burn, ordered: false) }));
        Assert.Equal(Restock.Cover(burn), order.Amount);
        Assert.True(Restock.Delivered(onHandBefore: 0, onHandAfter: order.Amount, ordered: order.Amount));

        var shortHub = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 8) };
        var shortLinks = StoreConnect.Connect(
            GameApi.Live(),
            new[] { Contract(Wholesaler, GiftShop, Gift) },
            shortHub,
            new[] { new GoodsNeed(GiftShop, Gift) },
            new[] { new DailyUnits(GiftShop, Gift, 21, 4) });
        var kept = Assert.Single(shortLinks);
        Assert.Equal("", kept.Drop);

        var stocked = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 28) };
        var links = StoreConnect.Connect(
            GameApi.Live(),
            new[] { Contract(Wholesaler, GiftShop, Gift) },
            stocked,
            new[] { new GoodsNeed(GiftShop, Gift) },
            new[] { new DailyUnits(GiftShop, Gift, 21, 4) });
        var dropped = Assert.Single(links);
        Assert.Equal(StoreConnect.SmartTarget(4), dropped.Target);
        Assert.Equal("Entities.DeliveryContract.Remove", dropped.Drop);

        var routes = StoreConnect.Apply(new[] { Contract(Wholesaler, GiftShop, Gift) }, links);
        var list = Supply.List(
            routes,
            stocked,
            new[] { new GoodsNeed(GiftShop, Gift) },
            new[] { new DailyUnits(GiftShop, Gift, 21, 4) });
        Assert.DoesNotContain(list.Unsupplied, gap => gap.Store == GiftShop && gap.Item == Gift);
        Assert.DoesNotContain(GiftShop, list.Wholesaler);
        Assert.True(StoreConnect.WritesLive);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_short_hub_does_not_drop_the_wholesaler_or_mark_the_store_supplied()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → cash/pallet lock → import delivered → hub stocked stays short → wholesaler kept
        // Winner: one day of hub stock is not RefillDays, so the dated contract stays.
        WinRun.ClearPending();
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.Equal("I1", pick.Size);
        Assert.True(WarehouseFit.Fitted(pick.Size, WarehouseFit.PalletCount(IndustrialI1Placed())));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
        }));
        Assert.True(Restock.Delivered(onHandBefore: 0, onHandAfter: 33, ordered: 33));

        var stops = new[] { Contract(Wholesaler, GiftShop, Gift) };
        var holds = new[] { Hold(Hub, "ba:street_gift", 2, Gift, 8) };
        var needs = new[] { new GoodsNeed(GiftShop, Gift) };
        var sales = new[] { new DailyUnits(GiftShop, Gift, 21, 4) };
        var links = StoreConnect.Connect(GameApi.Live(), stops, holds, needs, sales);
        var routes = StoreConnect.Apply(stops, links);
        var list = Supply.List(routes, holds, needs, sales);

        var added = Assert.Single(links);
        Assert.Equal("", added.Drop);
        Assert.Contains(routes, stop => stop.Destination == GiftShop && stop.Warehouse == Wholesaler && stop.Day == 1016);
        Assert.False(StoreConnect.DropReady(onHand: 8, daily: 4));
        Assert.False(StoreConnect.Supplied(list, GiftShop, Gift));
        WinRun.ClearPending();
    }

    [Fact]
    public void Harvest_live_1_25_13_burger_hub_does_not_connect_gym_soda()
    {
        var gym = "ba:street_thirdstreet 54";
        var soda = GymDrinks.Soda;
        var stops = new[] { Contract(Wholesaler, gym, soda) };
        var holds = new[] { Hold(Hub, WarehouseStreet, WarehouseNumber, "ba:itemname_burger", 5115) };
        var needs = new[] { new GoodsNeed(gym, soda) };
        var sales = new[] { new DailyUnits(gym, soda, 21, 6) };

        var links = StoreConnect.Connect(GameApi.Live(), stops, holds, needs, sales);
        var list = Supply.List(stops, holds, needs, sales);

        Assert.Empty(links);
        Assert.Contains(gym, list.Wholesaler);
        Assert.DoesNotContain(list.Unsupplied, gap => gap.Store == gym && gap.Item == soda && gap.Reason == "noplan");
    }

    [Fact]
    public void Connect_moves_gym_soda_onto_the_food_hub_after_refill_days()
    {
        var gym = "ba:street_thirdstreet 54";
        var soda = GymDrinks.Soda;
        var api = GameApi.Live();
        var stops = new[] { Contract(Wholesaler, gym, soda) };
        var holds = new[] { Hold(Hub, WarehouseStreet, WarehouseNumber, soda, 42) };
        var needs = new[] { new GoodsNeed(gym, soda) };
        var sales = new[] { new DailyUnits(gym, soda, 21, 6) };

        Assert.True(StoreConnect.DropReady(onHand: 42, daily: 6));
        var links = StoreConnect.Connect(api, stops, holds, needs, sales);
        var dropped = Assert.Single(links);
        Assert.Equal(gym, dropped.Store);
        Assert.Equal(Hub, dropped.Warehouse);
        Assert.Equal(soda, dropped.Item);
        Assert.Equal(StoreConnect.SmartTarget(6), dropped.Target);
        Assert.Equal("Entities.DeliveryContract.Remove", dropped.Drop);
    }

    [Fact]
    public void Chain_import_delivered_then_gym_soda_connect_then_zero_stockout()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → cash/pallet lock → import delivered → hub stocked → gym soda destination → drop wholesaler → zero stockout
        // Winner: gym soda leaves the wholesaler only after the food hub holds RefillDays.
        WinRun.ClearPending();
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
        }));
        Assert.True(Restock.Delivered(onHandBefore: 0, onHandAfter: 50, ordered: 50));

        var gym = "ba:street_thirdstreet 54";
        var soda = GymDrinks.Soda;
        var stops = new[] { Contract(Wholesaler, gym, soda) };
        var holds = new[] { Hold(Hub, WarehouseStreet, WarehouseNumber, soda, 42) };
        var needs = new[] { new GoodsNeed(gym, soda) };
        var sales = new[] { new DailyUnits(gym, soda, 21, 6) };
        var links = StoreConnect.Connect(GameApi.Live(), stops, holds, needs, sales);
        var routes = StoreConnect.Apply(stops, links);
        var list = Supply.List(routes, holds, needs, sales);

        Assert.Equal("Entities.DeliveryContract.Remove", Assert.Single(links).Drop);
        Assert.DoesNotContain(routes, stop => stop.Item == soda && stop.Day != null);
        Assert.DoesNotContain(list.Unsupplied, gap => gap.Store == gym && gap.Item == soda);
        Assert.DoesNotContain(gym, list.Wholesaler);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_drink_sales_then_sku_order_then_unit_holds_then_gym_soda_connect()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → gym soda destination → drop wholesaler → zero stockout
        // Winner: a burger-first importer catalog still orders gym drinks; pallet unit amounts, not box rows, feed Connect.
        WinRun.ClearPending();
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
        }));

        var gym = "ba:street_thirdstreet 54";
        var soda = GymDrinks.Soda;
        var sales = new[]
        {
            new DailyUnits(gym, soda, 21, 6),
            new DailyUnits(gym, GymDrinks.EnergyDrink, 21, 6),
        };
        var sold = Restock.StoreSkus("food", sales);
        var picked = Restock.SoldOnCatalog(
            sold,
            new[] { "ba:itemname_burger", GymDrinks.EnergyDrink, soda });
        Assert.Equal(new[] { soda, GymDrinks.EnergyDrink }, sold);
        Assert.DoesNotContain("ba:itemname_burger", picked);

        var holds = RouteDump.CountHolds(
            Hub,
            WarehouseStreet,
            WarehouseNumber,
            new[] { "ba:itemname_palletshelf" },
            new[] { new CargoAmount(soda, 42) });
        Assert.Equal(42, Assert.Single(holds).Amount);

        var stops = new[] { Contract(Wholesaler, gym, soda) };
        var needs = new[] { new GoodsNeed(gym, soda) };
        var links = StoreConnect.Connect(GameApi.Live(), stops, holds, needs, sales);
        var routes = StoreConnect.Apply(stops, links);
        var list = Supply.List(routes, holds, needs, sales);

        Assert.Equal("Entities.DeliveryContract.Remove", Assert.Single(links).Drop);
        Assert.DoesNotContain(routes, stop => stop.Item == soda && stop.Day != null);
        Assert.DoesNotContain(list.Unsupplied, gap => gap.Store == gym && gap.Item == soda);
        Assert.DoesNotContain(gym, list.Wholesaler);
        WinRun.ClearPending();
    }

    private static DeliveryStop Contract(string warehouse, string destination, string item)
    {
        return new DeliveryStop(warehouse, destination, item, 1016, "");
    }

    private static WarehouseHold Hold(string warehouse, string street, int number, string item, int amount)
    {
        return new WarehouseHold(warehouse, street, number, item, amount);
    }

    private static string[] IndustrialI1Placed()
    {
        var placed = new List<string>
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_flatbedspawner",
            "ba:itemname_handtruckspawner",
        };
        for (var i = 0; i < 42; i++)
        {
            placed.Add("ba:itemname_palletshelf");
        }

        return placed.ToArray();
    }

    private static WarehouseLot Lot(
        string street,
        int number,
        string neighborhood,
        string size,
        int bays,
        decimal dailyRent,
        decimal cost,
        decimal traffic = 40m)
    {
        return new WarehouseLot(street, number, neighborhood, size, bays, dailyRent, cost, traffic);
    }

    private static OwnedLot[] ThreeGyms()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
        };
    }

    [Fact]
    public void Connect_moving_soda_keeps_energy_on_the_import_hub()
    {
        const string energy = "ba:itemname_energydrink";
        const string soda = "ba:itemname_sodacan";
        const string gym = "ba:street_fifthavenue 23";
        const string importHub = "Import Hub 12 5th Street, Murray Hill";
        const string gymHub = "Gym Hub 8 12th Street, Lower Manhattan";
        var stops = new[]
        {
            new DeliveryStop(importHub, gym, energy, null, ""),
            new DeliveryStop(importHub, gym, soda, null, ""),
        };
        var moved = new StoreLink(
            gym,
            gymHub,
            soda,
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            "",
            StoreConnect.SmartTarget(4));

        var routes = StoreConnect.Relocate(stops, new[] { moved });

        Assert.Contains(
            routes,
            stop => stop.Destination == gym && stop.Warehouse == importHub && stop.Item == energy);
        Assert.Contains(
            routes,
            stop => stop.Destination == gym && stop.Warehouse == gymHub && stop.Item == soda);
        Assert.DoesNotContain(
            routes,
            stop => stop.Destination == gym && stop.Warehouse == importHub && stop.Item == soda);
    }

    [Fact]
    public void Chain_typed_hub_soda_move_keeps_the_energy_route()
    {
        // Chain: warehouse.supplied → gym hub holds soda RefillDays → rebalance soda → import hub still delivers energy → gym fridge stays stocked.
        const string energy = "ba:itemname_energydrink";
        const string soda = "ba:itemname_sodacan";
        const string gym = "ba:street_fifthavenue 23";
        const string importHub = "Import Hub 12 5th Street, Murray Hill";
        const string gymHub = "Gym Hub 8 12th Street, Lower Manhattan";
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.Equal(
            gymHub,
            TypedHub.HomeWarehouse(BusinessTypes.Gym, gymHub, importHub, typedOnHand: 28, daily: 4));
        var moved = TypedHub.SpokeLink(
            gym,
            BusinessTypes.Gym,
            gymHub,
            importHub,
            typedOnHand: 28,
            daily: 4,
            item: soda,
            currentWarehouse: importHub);
        Assert.NotNull(moved);

        var routes = StoreConnect.Relocate(
            new[]
            {
                new DeliveryStop(importHub, gym, energy, null, ""),
                new DeliveryStop(importHub, gym, soda, null, ""),
            },
            new[] { moved! });

        Assert.Contains(
            routes,
            stop => stop.Destination == gym && stop.Warehouse == importHub && stop.Item == energy && stop.Day == null);
        Assert.DoesNotContain(
            routes,
            stop => stop.Destination == gym && stop.Item == energy && stop.Warehouse == gymHub);
        var sodaRoute = Assert.Single(routes, stop => stop.Destination == gym && stop.Item == soda);
        Assert.Equal(gymHub, sodaRoute.Warehouse);
    }

    [Fact]
    public void Chain_empty_import_hub_keeps_the_gym_spoke_on_the_typed_hub()
    {
        // Chain: warehouse.supplied → gym hub holds some soda → import hub soda is 0 → spoke stays on gym hub → fridge can still refill.
        const string soda = "ba:itemname_sodacan";
        const string gym = "ba:street_thirdstreet 60";
        const string importHub = "Import Hub 12 5th Street, Murray Hill";
        const string gymHub = "Gym Hub 8 12th Street, Lower Manhattan";
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.Equal(
            gymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                gymHub,
                importHub,
                typedOnHand: 8,
                daily: 4,
                importOnHand: 0));
        var moved = TypedHub.SpokeLink(
            gym,
            BusinessTypes.Gym,
            gymHub,
            importHub,
            typedOnHand: 8,
            daily: 4,
            item: soda,
            currentWarehouse: importHub,
            importOnHand: 0);
        Assert.NotNull(moved);
        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(importHub, gym, soda, null, "") },
            new[] { moved! });
        var sodaRoute = Assert.Single(routes, stop => stop.Destination == gym && stop.Item == soda);
        Assert.Equal(gymHub, sodaRoute.Warehouse);
        Assert.True(StoreConnect.DropReady(onHand: 28, daily: 4, fridge: 8));
    }

    [Fact]
    public void Chain_typed_hub_energy_move_waits_for_two_day_fridge()
    {
        // Chain: warehouse.supplied → gym hub holds energy RefillDays → fridge holds two-day energy → rebalance energy → gym fridge stays stocked
        const string energy = "ba:itemname_energydrink";
        const string gym = "ba:street_tenthavenue 2";
        const string importHub = "Import Hub 12 5th Street, Murray Hill";
        const string gymHub = "Gym Hub 8 12th Street, Lower Manhattan";
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.Equal(
            importHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                gymHub,
                importHub,
                typedOnHand: 938,
                daily: 134,
                fridge: 74));
        var stay = TypedHub.SpokeLink(
            gym,
            BusinessTypes.Gym,
            gymHub,
            importHub,
            typedOnHand: 938,
            daily: 134,
            item: energy,
            currentWarehouse: importHub,
            fridge: 74);
        Assert.Null(stay);
        Assert.Equal(
            gymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                gymHub,
                importHub,
                typedOnHand: 938,
                daily: 134,
                fridge: 268));
        var moved = TypedHub.SpokeLink(
            gym,
            BusinessTypes.Gym,
            gymHub,
            importHub,
            typedOnHand: 938,
            daily: 134,
            item: energy,
            currentWarehouse: importHub,
            fridge: 268);
        Assert.NotNull(moved);
        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(importHub, gym, energy, null, "") },
            new[] { moved! });
        var energyRoute = Assert.Single(routes, stop => stop.Destination == gym && stop.Item == energy);
        Assert.Equal(gymHub, energyRoute.Warehouse);
        Assert.False(StoreConnect.DropReady(onHand: 938, daily: 134, fridge: 74));
        Assert.True(StoreConnect.DropReady(onHand: 938, daily: 134, fridge: 268));
    }

    private static SiteCandidate OfficeLot(
        string street,
        int number,
        string neighborhood,
        int capacity)
    {
        return new SiteCandidate(
            street,
            number,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 40m,
            cost: 8_000m,
            neighborhood: neighborhood,
            businessesInNeighborhood: 0,
            capacity: capacity,
            fullCapexNeed: 8_000m);
    }

    private sealed class TempConnect : IDisposable
    {
        public TempConnect()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-connect").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
