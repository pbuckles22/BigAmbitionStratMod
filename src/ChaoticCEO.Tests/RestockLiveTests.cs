using System.Collections.Generic;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class RestockLiveTests
{
    private const string HqStreet = "ba:street_thirdavenue";
    private const int HqNumber = 12;
    private const string HqAddress = "ba:street_thirdavenue 12";
    private const string WarehouseStreet = "ba:street_twentythirdstreet";
    private const int WarehouseNumber = 11;
    private const string Gift = "ba:itemname_cheapgift";
    private const string GiftShop = "ba:street_fifthavenue 36";

    [Fact]
    public void Restock_prime_cover_is_8_25_days_of_burn()
    {
        Assert.Equal(8.25m, Restock.PrimeDays);
        Assert.Equal(33, Restock.Cover(daily: 4));
        Assert.Equal(50, Restock.Cover(daily: 6));
        Assert.NotEqual(Supply.RefillDays * 4, Restock.Cover(daily: 4));

        var orders = Restock.Order(
            GameApi.Live(),
            new[]
            {
                new WarehouseLevel("W1", "food", onHand: 10, daily: 4, ordered: false),
                new WarehouseLevel("W2", "food", onHand: 33, daily: 4, ordered: false),
                new WarehouseLevel("W3", "food", onHand: 1, daily: 4, ordered: true),
            });

        var ordered = Assert.Single(orders);
        Assert.Equal("W1", ordered.Warehouse);
        Assert.Equal(23, ordered.Amount);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder",
            ordered.Start);
        Assert.False(PurchasingStaff.WritesOrder);
    }

    [Fact]
    public void Restock_monday_lock_holds_when_cash_is_one_dollar_short()
    {
        var held = Restock.MondayLock(cash: 999m, invoice: 1_000m, freePallets: 42, neededPallets: 1);

        Assert.False(held.Allowed);
        Assert.Equal("cash", held.Reason);
        Assert.False(Restock.CanStart(held));
    }

    [Fact]
    public void Restock_monday_lock_holds_when_free_pallets_cannot_take_the_order()
    {
        Assert.Equal(60, Restock.PalletBoxes);
        Assert.Equal(1, Restock.PalletsNeeded(60));
        Assert.Equal(2, Restock.PalletsNeeded(61));

        var held = Restock.MondayLock(cash: 5_000m, invoice: 1_000m, freePallets: 0, neededPallets: 1);

        Assert.False(held.Allowed);
        Assert.Equal("pallets", held.Reason);
        Assert.False(Restock.CanStart(held));
    }

    [Fact]
    public void Restock_monday_lock_allows_start_when_cash_and_pallets_cover()
    {
        var open = Restock.MondayLock(cash: 1_000m, invoice: 1_000m, freePallets: 2, neededPallets: 2);

        Assert.True(open.Allowed);
        Assert.Equal("", open.Reason);
        Assert.True(Restock.CanStart(open));
        Assert.True(Restock.Delivered(onHandBefore: 10, onHandAfter: 33, ordered: 23));
        Assert.False(Restock.Delivered(onHandBefore: 10, onHandAfter: 10, ordered: 23));
    }

    [Fact]
    public void Restock_monday_lock_names_cash_when_cash_and_pallets_are_both_short()
    {
        var held = Restock.MondayLock(cash: 10m, invoice: 1_000m, freePallets: 0, neededPallets: 2);

        Assert.False(held.Allowed);
        Assert.Equal("cash", held.Reason);
    }

    [Fact]
    public void Money_reserve_includes_pending_import_invoice_once()
    {
        Assert.Equal(48, Money.ImportDueHours);
        Assert.Equal(200m, Money.DueWithin48Hours(currentDay: 20, nextDeliveryDay: 22, invoice: 200m));
        Assert.Equal(0m, Money.DueWithin48Hours(currentDay: 19, nextDeliveryDay: 22, invoice: 200m));

        Assert.Equal(270m, Money.Reserve(dailyCost: 10m, pendingImports: 200m));
        Assert.Equal(70m, Money.Reserve(10m));
        Assert.Equal(4_930m, Money.Available(cash: 5_200m, dailyCost: 10m, pendingImports: 200m));
        Assert.NotEqual(4_730m, Money.Available(cash: 5_200m, dailyCost: 10m, pendingImports: 200m));
    }

    [Fact]
    public void Restock_unnamed_warehouse_dump_keys_by_street_and_number()
    {
        Assert.Equal(
            "ba:street_twentythirdstreet 11",
            Restock.DumpWarehouse(
                GameIds.BusinessWarehouse,
                "",
                WarehouseStreet,
                WarehouseNumber));
        Assert.Equal(
            "W7",
            Restock.DumpWarehouse(
                GameIds.BusinessWarehouse,
                "W7",
                "ba:street_fourthstreet",
                46));
        Assert.Equal(
            "",
            Restock.DumpWarehouse(
                BusinessTypes.Gym,
                "",
                WarehouseStreet,
                WarehouseNumber));
        Assert.Equal(
            "",
            Restock.DumpWarehouse(
                GameIds.BusinessWarehouse,
                "",
                "",
                0));
    }

    [Fact]
    public void Restock_empty_pallet_warehouse_takes_food_from_gym_drink_burn()
    {
        var key = Restock.DumpWarehouse(
            GameIds.BusinessWarehouse,
            "",
            WarehouseStreet,
            WarehouseNumber);
        var arranged = Restock.Arrange(
            System.Array.Empty<WarehouseHold>(),
            new Dictionary<string, int> { [key] = 42 });
        var home = Assert.Single(arranged.Homes);
        Assert.Equal(key, home.Warehouse);
        Assert.Equal("", home.Family);
        Assert.Equal(42, home.Shelves);

        var burned = Restock.WithBurn(
            arranged.Homes,
            System.Array.Empty<DeliveryStop>(),
            new[]
            {
                new DailyUnits("ba:street_twentyfirststreet 15", "ba:itemname_energydrink", 22, 6),
            },
            null);
        var seated = Assert.Single(burned);
        Assert.Equal("food", seated.Family);
        Assert.Equal(6, seated.Daily);

        var order = Assert.Single(Restock.Order(GameApi.Live(), burned));
        Assert.Equal(key, order.Warehouse);
        Assert.Equal("food", order.Family);
        Assert.Equal(50, order.Amount);
        Assert.Equal(Restock.Cover(6), order.Amount);
    }

    [Fact]
    public void Restock_empty_pallet_warehouse_with_no_drink_sales_stays_unordered()
    {
        var key = Restock.DumpWarehouse(
            GameIds.BusinessWarehouse,
            "",
            WarehouseStreet,
            WarehouseNumber);
        var arranged = Restock.Arrange(
            System.Array.Empty<WarehouseHold>(),
            new Dictionary<string, int> { [key] = 42 });
        var burned = Restock.WithBurn(
            arranged.Homes,
            System.Array.Empty<DeliveryStop>(),
            System.Array.Empty<DailyUnits>(),
            null);

        Assert.Equal("", Assert.Single(burned).Family);
        Assert.Equal(0, Assert.Single(burned).Daily);
        Assert.Empty(Restock.Order(GameApi.Live(), burned));
    }

    [Fact]
    public void Harvest_live_1_25_13_food_restock_orders_gym_drink_skus_not_burger()
    {
        var sales = new[]
        {
            new DailyUnits("ba:street_twentyfirststreet 15", "ba:itemname_energydrink", 22, 6),
            new DailyUnits("ba:street_twentyfirststreet 15", "ba:itemname_sodacan", 22, 4),
            new DailyUnits("ba:street_broadwaystreet 19", "ba:itemname_energydrink", 22, 5),
        };
        var catalog = new[]
        {
            "ba:itemname_burger",
            "ba:itemname_energydrink",
            "ba:itemname_sodacan",
            "ba:itemname_apple",
        };

        var sold = Restock.StoreSkus("food", sales);
        Assert.Equal(new[] { "ba:itemname_energydrink", "ba:itemname_sodacan" }, sold);
        Assert.DoesNotContain("ba:itemname_burger", sold);

        var picked = Restock.SoldOnCatalog(sold, catalog);
        Assert.Equal(new[] { "ba:itemname_energydrink", "ba:itemname_sodacan" }, picked);
        Assert.NotEqual("ba:itemname_burger", picked[0]);
        Assert.Equal(11, Restock.SkuDaily("ba:itemname_energydrink", sales));
        Assert.Equal(4, Restock.SkuDaily("ba:itemname_sodacan", sales));
        Assert.Equal(0, Restock.SkuDaily("ba:itemname_burger", sales));
    }

    [Fact]
    public void Chain_lm_bound_then_burn_then_8_25_order_then_cash_pallet_lock_then_import_delivered()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → burn → 8.25d order → cash/pallet lock → import delivered
        // Winner: cash short holds the Monday lock even when pallets are free. ConnectStores stays 10.5f.4.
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
        var paBind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            new PurchasingPerson("pa-1", 24f, candidate: false, seated: true),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, paBind.Step);
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind(paBind.ImportStreet, paBind.ImportNumber, paBind.EmployeeId),
        }));
        Assert.False(PurchasingStaff.WritesOrder);

        var hire = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            System.Array.Empty<LogisticsBind>(),
            new LogisticsPerson("lm-1", 24f, candidate: true, seated: false),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Hire, hire.Step);

        var bind = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            System.Array.Empty<LogisticsBind>(),
            new LogisticsPerson("lm-1", 24f, candidate: false, seated: true),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(bind.WarehouseStreet, bind.WarehouseNumber, bind.EmployeeId),
        }));
        Assert.False(LogisticsStaff.WritesDestinations);

        var burn = Restock.FamilyBurn(
            "specialty",
            "W1",
            System.Array.Empty<DeliveryStop>(),
            new[] { new DailyUnits(GiftShop, Gift, 21, 6) });
        Assert.Equal(6, burn);

        var order = Assert.Single(Restock.Order(
            GameApi.Live(),
            new[] { new WarehouseLevel("W1", "specialty", onHand: 0, daily: burn, ordered: false) }));
        Assert.Equal(50, order.Amount);
        Assert.Equal(Restock.Cover(burn), order.Amount);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder",
            order.Start);

        var invoice = 1_000m;
        var pending = Money.DueWithin48Hours(currentDay: 21, nextDeliveryDay: 22, invoice: invoice);
        Assert.Equal(invoice, pending);
        var reserve = Money.Reserve(dailyCost: 500m, pendingImports: pending);
        Assert.Equal(Money.Reserve(500m) + pending, reserve);
        Assert.Equal(80_000m - reserve, Money.Available(80_000m, 500m, pending));

        var needed = Restock.PalletsNeeded(order.Amount);
        Assert.Equal(1, needed);
        var held = Restock.MondayLock(cash: invoice - 1m, invoice: invoice, freePallets: 42, neededPallets: needed);
        Assert.False(held.Allowed);
        Assert.Equal("cash", held.Reason);
        Assert.False(Restock.CanStart(held));
        Assert.False(Restock.Delivered(onHandBefore: 0, onHandAfter: 0, ordered: order.Amount));

        var open = Restock.MondayLock(cash: 80_000m, invoice: invoice, freePallets: 42, neededPallets: needed);
        Assert.True(open.Allowed);
        Assert.True(Restock.CanStart(open));
        Assert.True(Restock.Delivered(onHandBefore: 0, onHandAfter: order.Amount, ordered: order.Amount));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_unnamed_empty_warehouse_then_drink_burn_then_8_25_order()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → cash/pallet lock → import delivered
        // Winner: unnamed empty I1 is keyed by street and number, then takes food from gym drink sales. ConnectStores stays 10.5f.4.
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
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind("ba:street_pier", 1, "pa-1"),
        }));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
        }));

        var key = Restock.DumpWarehouse(
            GameIds.BusinessWarehouse,
            "",
            WarehouseStreet,
            WarehouseNumber);
        Assert.Equal("ba:street_twentythirdstreet 11", key);
        Assert.Equal(key, WarehouseFill.Key("", WarehouseStreet, WarehouseNumber));

        var arranged = Restock.Arrange(
            System.Array.Empty<WarehouseHold>(),
            new Dictionary<string, int> { [key] = WarehouseFit.PalletCount(IndustrialI1Placed()) });
        var burned = Restock.WithBurn(
            arranged.Homes,
            System.Array.Empty<DeliveryStop>(),
            new[]
            {
                new DailyUnits("ba:street_twentyfirststreet 15", "ba:itemname_energydrink", 22, 6),
            },
            null);
        var seated = Assert.Single(burned);
        Assert.Equal(key, seated.Warehouse);
        Assert.Equal("food", seated.Family);
        Assert.Equal(6, seated.Daily);

        var order = Assert.Single(Restock.Order(GameApi.Live(), burned));
        Assert.Equal(key, order.Warehouse);
        Assert.Equal(50, order.Amount);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder",
            order.Start);

        var open = Restock.MondayLock(
            cash: 80_000m,
            invoice: 1_000m,
            freePallets: 42,
            neededPallets: Restock.PalletsNeeded(order.Amount));
        Assert.True(open.Allowed);
        Assert.True(Restock.CanStart(open));
        Assert.True(Restock.Delivered(onHandBefore: 0, onHandAfter: order.Amount, ordered: order.Amount));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_full_pallets_hold_the_monday_lock_and_skip_delivery()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → burn → 8.25d order → cash/pallet lock → import delivered
        // Winner: full pallets hold the Monday lock when cash covers the invoice.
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

        var burn = Restock.FamilyBurn(
            "specialty",
            "W1",
            System.Array.Empty<DeliveryStop>(),
            new[] { new DailyUnits(GiftShop, Gift, 21, 6) });
        var order = Assert.Single(Restock.Order(
            GameApi.Live(),
            new[] { new WarehouseLevel("W1", "specialty", onHand: 0, daily: burn, ordered: false) }));
        Assert.Equal(50, order.Amount);

        var held = Restock.MondayLock(
            cash: 80_000m,
            invoice: 1_000m,
            freePallets: 0,
            neededPallets: Restock.PalletsNeeded(order.Amount));
        Assert.False(held.Allowed);
        Assert.Equal("pallets", held.Reason);
        Assert.False(Restock.CanStart(held));
        Assert.False(Restock.Delivered(onHandBefore: 0, onHandAfter: 0, ordered: order.Amount));
        WinRun.ClearPending();
    }

    private static LogisticsWarehouse[] OneWarehouse()
    {
        return new[] { new LogisticsWarehouse(WarehouseStreet, WarehouseNumber, factory: false) };
    }

    private static PurchasingImporter[] RetailImporters()
    {
        return new[]
        {
            new PurchasingImporter("ba:street_pier", 1, false, new[] { "food" }),
            new PurchasingImporter("ba:street_pier", 2, false, new[] { "food", "specialty" }),
            new PurchasingImporter("ba:street_pier", 3, false, new[] { "food", "durables" }),
            new PurchasingImporter("ba:street_pier", 4, false, new[] { "specialty", "durables" }),
        };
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
}
