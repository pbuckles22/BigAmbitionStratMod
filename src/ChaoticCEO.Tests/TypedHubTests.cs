using System.Collections.Generic;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class TypedHubTests
{
    private const string ImportStreet = "ba:street_twentythirdstreet";
    private const int ImportNumber = 11;
    private const string ImportHub = "ba:street_twentythirdstreet 11";
    private const string GymHub = "ba:street_fifthavenue 8";
    private const string Gym = "ba:street_thirdstreet 54";
    private const string Soda = "ba:itemname_sodacan";
    private const string Energy = "ba:itemname_energydrink";

    [Fact]
    public void TypedHub_busy_is_route_stops_against_the_four_to_eight_limit()
    {
        Assert.Equal(0.85m, TypedHub.Busy);
        Assert.Equal(Open.TruckBusy, TypedHub.Busy);
        Assert.Equal(4, TypedHub.FreightBaseStops);
        Assert.Equal(4, TypedHub.MaxStops(TypedHub.FreightBaseStops, logisticsSkill: 0f));
        Assert.Equal(6, TypedHub.MaxStops(TypedHub.FreightBaseStops, logisticsSkill: 50f));
        Assert.Equal(8, TypedHub.MaxStops(TypedHub.FreightBaseStops, logisticsSkill: 100f));
        Assert.Equal(0, TypedHub.MaxStops(baseStops: 0, logisticsSkill: 100f));
        Assert.Equal(0.375m, TypedHub.BusyFraction(stopsUsed: 3, maxStops: 8));
        Assert.Equal(0.85m, TypedHub.BusyFraction(stopsUsed: 85, maxStops: 100));
        Assert.False(TypedHub.IsBusy(stopsUsed: 3, maxStops: 8));
        Assert.False(TypedHub.IsBusy(stopsUsed: 85, maxStops: 100));
        Assert.True(TypedHub.IsBusy(stopsUsed: 86, maxStops: 100));
        Assert.True(TypedHub.IsBusy(stopsUsed: 7, maxStops: 8));
        Assert.Equal(0m, TypedHub.BusyFraction(stopsUsed: 3, maxStops: 0));
        Assert.False(TypedHub.IsBusy(stopsUsed: 3, maxStops: 0));
    }

    [Fact]
    public void TypedHub_first_warehouse_still_rejects_h_series()
    {
        Assert.True(WarehouseRent.IsHardReject("H1", bays: 1));
        Assert.True(TypedHub.IsTypedSize("H1", bays: 1));
        Assert.True(TypedHub.IsTypedSize("H2", bays: 1));
        Assert.True(TypedHub.IsTypedSize("H3", bays: 1));
        Assert.False(TypedHub.IsTypedSize("I1", bays: 2));
        Assert.True(TypedHub.IsImportSize("I1", bays: 2));
        Assert.True(TypedHub.IsImportSize("P1", bays: 2));
        Assert.True(TypedHub.IsImportSize("Q1", bays: 2));
        Assert.False(TypedHub.IsImportSize("H1", bays: 1));
        Assert.True(TypedHub.KeepExistingImport("I1", bays: 2));
        Assert.False(TypedHub.ShouldRentImport(importHubOwned: true));
        Assert.True(TypedHub.ShouldRentImport(importHubOwned: false));
    }

    [Fact]
    public void TypedHub_spawns_one_hub_per_goods_type_after_the_warehouse_is_supplied()
    {
        Assert.True(TypedHub.NeedsGoodsHub(BusinessTypes.Gym));
        Assert.False(TypedHub.NeedsGoodsHub(BusinessTypes.LawFirm));
        Assert.False(TypedHub.Stage3Ready(warehouseSupplied: false));
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.False(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: false,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        Assert.False(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.LawFirm,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        Assert.False(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: true,
            stopsUsed: 3,
            maxStops: 8));
        Assert.False(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: true,
            stopsUsed: 85,
            maxStops: 100));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: true,
            stopsUsed: 7,
            maxStops: 8));
    }

    [Fact]
    public void TypedHub_picks_h1_then_h2_then_h3_and_ignores_two_bay_lots()
    {
        var h3 = Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H3", 1, 180m, 3_600m);
        var h2 = Lot("ba:street_secondstreet", 8, "ba:neighborhood_murrayhill", "H2", 1, 220m, 4_400m);
        var h1 = Lot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", "H1", 1, 300m, 6_000m);
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_industrycity", "I1", 2, 700m, 14_000m);
        var pick = TypedHub.PickTyped(new[] { h3, h2, i1, h1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("H1", pick.Size);
        Assert.Equal(1, pick.Bays);
        Assert.Equal("ba:street_fifthavenue", pick.Street);
        Assert.Equal(8, pick.Number);

        var fallback = TypedHub.PickTyped(new[] { h3, h2, i1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(fallback.Chosen);
        Assert.Equal("H2", fallback.Size);

        var none = TypedHub.PickTyped(new[] { i1 }, cash: 80_000m, reserve: 3_500m);
        Assert.False(none.Chosen);
        Assert.Equal("no-lot", none.Reason);

        var cashHold = TypedHub.PickTyped(new[] { h1 }, cash: 4_000m, reserve: 3_500m);
        Assert.False(cashHold.Chosen);
        Assert.Equal("cash", cashHold.Reason);
    }

    [Fact]
    public void TypedHub_holds_rent_when_cash_covers_the_lot_but_not_stamp_and_truck()
    {
        // Harvest: 1.25.20.1 cp_03 day 40. Flagship left cash 87511 reserve 71147.
        // Clothing hub 9th Street 13 rented, then warehouse.fit.missed reason=cash.
        var lot = Lot("ba:street_ninthstreet", 13, "ba:neighborhood_lowermanhattan", "H1", 1, 300m, 6_000m);
        var hold = TypedHub.PickTyped(
            new[] { lot },
            cash: 87_511.78m,
            reserve: 71_147.5498m,
            stampDue: 50_000m,
            truckDue: WarehouseFill.Cost(VehicleTier.DashPrice, WarehouseFill.DeliveryFee));
        Assert.False(hold.Chosen);
        Assert.Equal("cash", hold.Reason);

        var ready = TypedHub.PickTyped(
            new[] { lot },
            cash: 236_279.8m,
            reserve: 41_068.5544m,
            stampDue: 50_000m,
            truckDue: WarehouseFill.Cost(VehicleTier.DashPrice, WarehouseFill.DeliveryFee));
        Assert.True(ready.Chosen);
        Assert.Equal("H1", ready.Size);
        Assert.Equal("ba:street_ninthstreet", ready.Street);
        Assert.Equal(13, ready.Number);
    }

    [Fact]
    public void Chain_flagship_cash_then_typed_hub_holds_until_stamp_and_truck()
    {
        // Chain: warehouse.supplied → spawn typed hub → stamp H Industrial → fill 1-bay slot → pick M1 75-cap → rent clothing flagship → stamp Competitive → clothing type needs hub → hold hub rent until Industrial stamp and Dash truck
        // Winner: day-40 cash 87511 after the flagship covers the H1 lot and still holds.
        WinRun.ClearPending();
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        Assert.True(TypedHub.NeedsGoodsHub(BusinessTypes.ClothingStore));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.ClothingStore,
            typeHasHub: false,
            stopsUsed: 1,
            maxStops: 8));
        var held = TypedHub.PickTyped(
            new[] { Lot("ba:street_ninthstreet", 13, "ba:neighborhood_lowermanhattan", "H1", 1, 300m, 6_000m) },
            cash: 87_511.78m,
            reserve: 71_147.5498m,
            stampDue: 50_000m,
            truckDue: WarehouseFill.Cost(VehicleTier.DashPrice, WarehouseFill.DeliveryFee));
        Assert.False(held.Chosen);
        Assert.Equal("cash", held.Reason);
        WinRun.ClearPending();
    }

    [Fact]
    public void TypedHub_import_pick_prefers_industry_city_p1_then_q1()
    {
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m);
        var q1 = Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "Q1", 2, 900m, 18_000m);
        var p1 = Lot("ba:street_secondstreet", 9, "ba:neighborhood_industrycity", "P1", 2, 800m, 16_000m);
        var pick = TypedHub.PickImport(new[] { i1, q1, p1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("P1", pick.Size);
        Assert.Equal("ba:street_secondstreet", pick.Street);

        var qOnly = TypedHub.PickImport(new[] { i1, q1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(qOnly.Chosen);
        Assert.Equal("Q1", qOnly.Size);
    }

    [Fact]
    public void TypedHub_keeps_gym_stores_on_the_import_hub_until_the_typed_hub_holds_refill_days()
    {
        Assert.Equal(7, Supply.RefillDays);
        Assert.False(TypedHub.RebalanceReady(onHand: 27, daily: 4));
        Assert.True(TypedHub.RebalanceReady(onHand: 28, daily: 4));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 27,
                daily: 4));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 28,
                daily: 4));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.LawFirm,
                GymHub,
                ImportHub,
                typedOnHand: 28,
                daily: 4));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 8,
                daily: 4,
                importOnHand: 0));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 8,
                daily: 4,
                importOnHand: 40));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 0,
                daily: 4,
                importOnHand: 0));
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", TypedHub.RentCall);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            TypedHub.DeliveryCall);
    }

    [Fact]
    public void TypedHub_energy_rebalance_waits_until_the_fridge_holds_two_days()
    {
        Assert.Equal(2, Wholesaler.CoverOpenDays);
        Assert.False(TypedHub.RebalanceReady(onHand: 938, daily: 134, fridge: 74));
        Assert.False(TypedHub.RebalanceReady(onHand: 938, daily: 134, fridge: 267));
        Assert.True(TypedHub.RebalanceReady(onHand: 938, daily: 134, fridge: 268));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 938,
                daily: 134,
                fridge: 74));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 938,
                daily: 134,
                fridge: 268));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 100,
                daily: 166,
                fridge: 400));
    }

    [Fact]
    public void TypedHub_cover_on_hand_follows_the_energy_home_hub()
    {
        Assert.Equal(
            0,
            TypedHub.CoverOnHand(GymHub, GymHub, typedOnHand: 0, importOnHand: 1200));
        Assert.Equal(
            1200,
            TypedHub.CoverOnHand(ImportHub, GymHub, typedOnHand: 0, importOnHand: 1200));
        Assert.Equal(
            938,
            TypedHub.CoverOnHand(GymHub, GymHub, typedOnHand: 938, importOnHand: 40));
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 429,
            hubOnHand: TypedHub.CoverOnHand(GymHub, GymHub, typedOnHand: 0, importOnHand: 1200),
            daily: 103));
        Assert.False(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 429,
            hubOnHand: TypedHub.CoverOnHand(ImportHub, GymHub, typedOnHand: 0, importOnHand: 1200),
            daily: 103));
    }

    [Fact]
    public void TypedHub_energy_on_hand_does_not_borrow_soda_stock()
    {
        Assert.False(TypedHub.RebalanceReady(onHand: 27, daily: 166, fridge: 400));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 27,
                daily: 166,
                fridge: 400));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 28,
                daily: 4,
                fridge: 8));
    }

    [Fact]
    public void TypedHub_importer_restock_stays_on_the_two_bay_hub()
    {
        Assert.True(TypedHub.RestockHome("I1", bays: 2));
        Assert.True(TypedHub.RestockHome("I3", bays: 2));
        Assert.True(TypedHub.RestockHome("P1", bays: 2));
        Assert.True(TypedHub.RestockHome("Q1", bays: 2));
        Assert.False(TypedHub.RestockHome("H1", bays: 1));
        Assert.False(TypedHub.RestockHome("H2", bays: 1));
        Assert.Equal(
            "Gym Hub 8 5th Avenue, Garment District",
            TypedHub.HubName(
                BusinessTypes.Gym,
                "ba:neighborhood_garmentdistrict",
                "ba:street_fifthavenue",
                8));
        Assert.True(TypedHub.OwnsHub(BusinessTypes.Gym, BusinessTypes.Gym));
        Assert.True(TypedHub.OwnsHub("Gym Hub 8 5th Avenue, Garment District", BusinessTypes.Gym));
        Assert.False(TypedHub.OwnsHub(BusinessTypes.Gym, "ba:businesstype_fastfoodrestaurant"));
        Assert.False(TypedHub.OwnsHub("Gym Hub 8 5th Avenue, Garment District", "ba:businesstype_fastfoodrestaurant"));
        Assert.True(TypedHub.OwnsHub("", BusinessTypes.Gym));
    }

    [Fact]
    public void TypedHub_industrial_floors_match_the_vanilla_h_and_p_layouts()
    {
        Assert.Equal(24, WarehouseFit.PalletFloor("H1"));
        Assert.Equal(32, WarehouseFit.PalletFloor("H2"));
        Assert.Equal(40, WarehouseFit.PalletFloor("H3"));
        Assert.Equal(56, WarehouseFit.PalletFloor("P1"));
        Assert.Equal(60, WarehouseFit.PalletFloor("Q1"));
        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: "H1", palletCount: 0));
        Assert.True(WarehouseFit.Fitted("H1", 24));
        Assert.False(WarehouseFit.Fitted("H1", 23));
        Assert.Equal(42, WarehouseFit.PalletFloor("I1"));
        Assert.Equal(39, WarehouseFit.PalletFloor("I3"));
    }

    [Fact]
    public void Chain_warehouse_supplied_then_spawn_gym_hub_then_rebalance_routes()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes
        // Winner: first warehouse stays I1. Gym hub is H1. Law Firm gets no hub. Stores stay on the import hub until the gym hub holds RefillDays.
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

        var first = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m),
                Lot(ImportStreet, ImportNumber, "ba:neighborhood_industrycity", "I1", 2, 700m, 14_000m, traffic: 20m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(first.Chosen);
        Assert.Equal("I1", first.Size);
        Assert.Equal(2, first.Bays);
        Assert.True(TypedHub.KeepExistingImport(first.Size, first.Bays));
        Assert.False(TypedHub.ShouldRentImport(importHubOwned: true));

        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(ImportStreet, ImportNumber, "lm-1"),
        }));

        var sales = new[] { new DailyUnits(Gym, Soda, 21, 4) };
        var holds = new[] { new WarehouseHold(ImportHub, ImportStreet, ImportNumber, Soda, 28) };
        var links = StoreConnect.Connect(
            GameApi.Live(),
            new[] { new DeliveryStop("ba:street_firststreet 37", Gym, Soda, 1016, "") },
            holds,
            new[] { new GoodsNeed(Gym, Soda) },
            sales);
        Assert.Equal("Entities.DeliveryContract.Remove", Assert.Single(links).Drop);

        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.False(TypedHub.IsBusy(stopsUsed: 3, maxStops: TypedHub.MaxStops(4, 100f)));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        Assert.False(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.LawFirm,
            typeHasHub: false,
            stopsUsed: 1,
            maxStops: 8));

        var hub = TypedHub.PickTyped(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "I1", 2, 700m, 14_000m),
                Lot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", "H1", 1, 300m, 6_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(hub.Chosen);
        Assert.Equal("H1", hub.Size);
        Assert.Equal(1, hub.Bays);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", TypedHub.RentCall);
        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: hub.Size, palletCount: 0));
        Assert.Equal(24, WarehouseFit.PalletFloor(hub.Size));
        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: hub.Bays));

        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(BusinessTypes.Gym, GymHub, ImportHub, typedOnHand: 8, daily: 4));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(BusinessTypes.Gym, GymHub, ImportHub, typedOnHand: 28, daily: 4));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_busy_typed_hub_spawns_a_second_hub_and_first_rent_still_rejects_h()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → typed hub busy → spawn second typed hub
        // Winner: 7 of 8 stops is busy and opens a second H hub. An H-only first-rent list still misses.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.IsHardReject("H1", 1));
        var firstMiss = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", "H1", 1, 300m, 6_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.False(firstMiss.Chosen);
        Assert.Equal("h-series", firstMiss.Reason);

        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: true,
            stopsUsed: 7,
            maxStops: 8));
        var second = TypedHub.PickTyped(
            new[]
            {
                Lot("ba:street_secondstreet", 9, "ba:neighborhood_murrayhill", "H2", 1, 280m, 5_600m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(second.Chosen);
        Assert.Equal("H2", second.Size);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_cash_short_typed_hub_does_not_rent_after_warehouse_supplied()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub holds cash
        // Winner: Stage 3 is ready and the gym type has no hub, but cash under the H1 cost holds the rent.
        WinRun.ClearPending();
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        var held = TypedHub.PickTyped(
            new[]
            {
                Lot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", "H1", 1, 300m, 6_000m),
            },
            cash: 4_000m,
            reserve: 3_500m);
        Assert.False(held.Chosen);
        Assert.Equal("cash", held.Reason);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_supplied_gyms_stay_on_import_until_the_typed_hub_holds_refill_days()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → gyms stay on import hub → typed hub holds RefillDays → rebalance store routes → importer restock stays on import hub
        // Winner: H1 with 27 of daily 4 keeps gyms on I1. Winner after 28: gyms move to H1. Importer still orders into I1, not H1.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        var first = WarehouseRent.Pick(
            new[]
            {
                Lot(ImportStreet, ImportNumber, "ba:neighborhood_industrycity", "I1", 2, 700m, 14_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.Equal("I1", first.Size);
        Assert.True(TypedHub.KeepExistingImport(first.Size, first.Bays));

        var sales = new[] { new DailyUnits(Gym, Soda, 21, 4) };
        var holds = new[]
        {
            new WarehouseHold(ImportHub, ImportStreet, ImportNumber, Soda, 28),
            new WarehouseHold(GymHub, "ba:street_fifthavenue", 8, Soda, 27),
        };
        var links = StoreConnect.Connect(
            GameApi.Live(),
            new[] { new DeliveryStop(ImportHub, Gym, Soda, null, "") },
            holds,
            new[] { new GoodsNeed(Gym, Soda) },
            sales);
        Assert.Empty(links);
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));

        var hub = TypedHub.PickTyped(
            new[] { Lot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", "H1", 1, 300m, 6_000m) },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.Equal("H1", hub.Size);
        Assert.True(WarehouseFit.Fitted("H1", 24));
        Assert.True(TypedHub.RestockHome("I1", 2));
        Assert.False(TypedHub.RestockHome(hub.Size, hub.Bays));

        var importHolds = TypedHub.ImportHolds(holds, ImportHub);
        var arranged = Restock.Arrange(importHolds, new Dictionary<string, int> { [ImportHub] = 42 });
        var burned = Restock.WithBurn(
            arranged.Homes,
            new[] { new DeliveryStop(ImportHub, Gym, Soda, null, "") },
            sales,
            ordered: null);
        var order = Assert.Single(Restock.Order(GameApi.Live(), burned));
        Assert.Equal(ImportHub, order.Warehouse);

        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(BusinessTypes.Gym, GymHub, ImportHub, typedOnHand: 27, daily: 4));
        var stay = TypedHub.SpokeLink(
            Gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 27,
            daily: 4,
            item: Soda,
            currentWarehouse: ImportHub);
        Assert.Null(stay);

        var feed = TypedHub.FeedLink(GymHub, ImportHub, Soda, daily: 4);
        Assert.Equal(GymHub, feed.Store);
        Assert.Equal(ImportHub, feed.Warehouse);
        Assert.Equal(TypedHub.DeliveryCall, feed.Add);
        Assert.Equal(StoreConnect.SmartTarget(4), feed.Target);

        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(BusinessTypes.Gym, GymHub, ImportHub, typedOnHand: 28, daily: 4));
        Assert.Equal(
            GymHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 8,
                daily: 4,
                importOnHand: 0));
        var emptyImport = TypedHub.SpokeLink(
            Gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 8,
            daily: 4,
            item: Soda,
            currentWarehouse: ImportHub,
            importOnHand: 0);
        Assert.NotNull(emptyImport);
        Assert.Equal(GymHub, emptyImport!.Warehouse);
        var moved = TypedHub.SpokeLink(
            Gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 28,
            daily: 4,
            item: Soda,
            currentWarehouse: ImportHub);
        Assert.NotNull(moved);
        Assert.Equal(Gym, moved!.Store);
        Assert.Equal(GymHub, moved.Warehouse);
        Assert.Equal(TypedHub.DeliveryCall, moved.Add);

        var restockStops = TypedHub.RestockStops(
            new[] { new DeliveryStop(GymHub, Gym, Soda, null, "") },
            ImportHub,
            new[] { GymHub });
        Assert.Equal(ImportHub, Assert.Single(restockStops).Warehouse);
        Assert.Equal(12, Restock.FamilyBurn(
            "food",
            ImportHub,
            restockStops,
            new[] { new DailyUnits(Gym, Soda, 21, 12) }));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_gym_hub_energy_refill_then_two_day_fridge_then_restore_if_gym_hub_dry()
    {
        // Chain: warehouse.supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → gym hub holds energy RefillDays → fridge holds two-day energy → drop wholesaler / energy spoke on Gym Hub → restore if gym hub energy is dry
        // Winner: 10th Avenue energy fridge 74 with daily 134 stays on the import hub. Winner after the spoke moves: restore reads gym hub energy, not import hub energy.
        WinRun.ClearPending();
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            businessType: BusinessTypes.Gym,
            typeHasHub: false,
            stopsUsed: 3,
            maxStops: 8));
        Assert.False(TypedHub.RebalanceReady(onHand: 938, daily: 134, fridge: 74));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 938,
                daily: 134,
                fridge: 74));
        var stay = TypedHub.SpokeLink(
            Gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 938,
            daily: 134,
            item: Energy,
            currentWarehouse: ImportHub,
            fridge: 74);
        Assert.Null(stay);

        Assert.True(TypedHub.RebalanceReady(onHand: 938, daily: 134, fridge: 268));
        var moved = TypedHub.SpokeLink(
            Gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 938,
            daily: 134,
            item: Energy,
            currentWarehouse: ImportHub,
            fridge: 268);
        Assert.NotNull(moved);
        Assert.Equal(GymHub, moved!.Warehouse);
        Assert.Equal(Energy, moved.Item);

        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(ImportHub, Gym, Energy, null, "") },
            new[] { moved });
        var energyRoute = Assert.Single(routes, stop => stop.Destination == Gym && stop.Item == Energy);
        Assert.Equal(GymHub, energyRoute.Warehouse);

        var dryGymHub = TypedHub.CoverOnHand(GymHub, GymHub, typedOnHand: 0, importOnHand: 1200);
        Assert.Equal(0, dryGymHub);
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 429,
            hubOnHand: dryGymHub,
            daily: 103));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_dry_gym_hub_energy_returns_the_spoke_to_the_import_hub()
    {
        // Chain: warehouse.supplied → import hub delivers to typed hub → rebalance store routes → gym hub energy falls under RefillDays → spoke returns to import hub → fridge can still refill
        const string gym = "ba:street_fifthavenue 23";
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.Equal(
            ImportHub,
            TypedHub.HomeWarehouse(
                BusinessTypes.Gym,
                GymHub,
                ImportHub,
                typedOnHand: 100,
                daily: 166,
                importOnHand: 800,
                fridge: 400));
        var back = TypedHub.SpokeLink(
            gym,
            BusinessTypes.Gym,
            GymHub,
            ImportHub,
            typedOnHand: 100,
            daily: 166,
            item: Energy,
            currentWarehouse: GymHub,
            importOnHand: 800,
            fridge: 400);
        Assert.NotNull(back);
        Assert.Equal(ImportHub, back!.Warehouse);
        var routes = StoreConnect.Relocate(
            new[] { new DeliveryStop(GymHub, gym, Energy, null, "") },
            new[] { back });
        var energyRoute = Assert.Single(routes, stop => stop.Destination == gym && stop.Item == Energy);
        Assert.Equal(ImportHub, energyRoute.Warehouse);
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
