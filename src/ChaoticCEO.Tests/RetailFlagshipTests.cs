using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class RetailFlagshipTests
{
    [Fact]
    public void RetailFlagship_waits_until_typed_hubs_are_ready()
    {
        Assert.False(RetailFlagship.Ready(hubTyped: false));
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        Assert.False(RetailFlagship.ShouldRent(
            hubTyped: false,
            headquartersDiploma: true,
            flagshipCount: 0));
        Assert.False(RetailFlagship.ShouldRent(
            hubTyped: true,
            headquartersDiploma: false,
            flagshipCount: 0));
        Assert.True(RetailFlagship.ShouldRent(
            hubTyped: true,
            headquartersDiploma: true,
            flagshipCount: 0));
        Assert.True(RetailFlagship.ShouldRent(
            hubTyped: true,
            headquartersDiploma: true,
            flagshipCount: 1));
        Assert.Equal(BusinessTypes.ClothingStore, RetailFlagship.Type);
        Assert.Equal("ba:businesstype_jewelrystore", BusinessTypes.JewelryStore);
        Assert.False(SkuScope.IsBusinessAllowed(BusinessTypes.ElectronicsStore, factoryPipeline: false));
        Assert.True(SkuScope.IsBusinessAllowed(BusinessTypes.ClothingStore, factoryPipeline: false));
        Assert.Equal(75, RetailFlagship.Capacity);
        Assert.Equal("M1", RetailFlagship.Size);
    }

    [Fact]
    public void RetailFlagship_picks_one_m1_in_a_safe_district_and_caps_contested_at_two()
    {
        Assert.True(RetailFlagship.IsFlagshipLot("M1", capacity: 75));
        Assert.False(RetailFlagship.IsFlagshipLot("C1", capacity: 30));
        Assert.False(RetailFlagship.IsFlagshipLot("M1", capacity: 50));
        Assert.False(RetailFlagship.IsFlagshipLot("A1", capacity: 15));

        var owned = ThreeGymsAndLaw();
        var pick = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_thirdstreet", 4, "ba:neighborhood_garmentdistrict", "C1", 30, 80m, 8_000m, trading: 1),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "M1", 75, 90m, 40_000m, trading: 2),
                Lot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 36_000m, trading: 1),
                Lot("ba:street_eighthavenue", 6, "ba:neighborhood_thehamptons", "M1", 75, 70m, 50_000m, trading: 0),
            },
            owned,
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(pick.Chosen);
        Assert.Equal("M1", pick.Size);
        Assert.Equal("ba:street_eighthavenue", pick.Street);
        Assert.Equal(6, pick.Number);
        Assert.Equal("ba:neighborhood_thehamptons", pick.Neighborhood);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", RetailFlagship.RentCall);

        var contestedFull = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "M1", 75, 90m, 40_000m, trading: 2),
            },
            owned,
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(contestedFull.Chosen);
        Assert.Equal("peace", contestedFull.Reason);

        var duplicate = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_broadway", 18, "ba:neighborhood_lowermanhattan", "M1", 75, 60m, 36_000m, trading: 1),
            },
            WithClothing("ba:neighborhood_lowermanhattan"),
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(duplicate.Chosen);
        Assert.Equal("duplicate", duplicate.Reason);

        var contestedOpen = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "M1", 75, 90m, 40_000m, trading: 1),
            },
            owned,
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(contestedOpen.Chosen);
        Assert.Equal("ba:neighborhood_murrayhill", contestedOpen.Neighborhood);
    }

    [Fact]
    public void RetailFlagship_stamps_competitive_with_backroom_storage_and_full_interior()
    {
        Assert.Equal("Competitive", RetailFlagship.Design);
        Assert.Equal("Competitive", RetailFlagship.PickDesign(new[] { "Cheap", "Competitive", "Expensive" }));
        Assert.Equal("", RetailFlagship.PickDesign(new[] { "Cheap", "Expensive" }));
        Assert.Equal("ba:itemname_storageshelf", RetailFlagship.Storage);
        Assert.Equal(12, RetailFlagship.StorageFloor("M1"));
        Assert.Equal(0, RetailFlagship.StorageFloor("C1"));
        Assert.Equal(100, RetailFlagship.InteriorFloor);
        Assert.Equal(12, RetailFlagship.StorageCount(ClothingM1Placed()));
        Assert.False(RetailFlagship.Fitted("M1", storageCount: 11, interior: 100));
        Assert.False(RetailFlagship.Fitted("M1", storageCount: 12, interior: 83));
        Assert.True(RetailFlagship.Fitted("M1", storageCount: 12, interior: 100));
        Assert.True(RetailFlagship.NeedsFinish(83));
        Assert.False(RetailFlagship.NeedsFinish(100));
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0));
        Assert.False(RetailFlagship.ShouldFit(
            owned: false,
            size: "M1",
            storageCount: 0,
            interior: 0));
        Assert.False(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 12,
            interior: 100));
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 12,
            interior: 83));
    }

    [Fact]
    public void MayRestamp_refuses_clear_when_flagship_is_stocked()
    {
        // Harvest: 1.25.31.5 day 72 restamp ran after registers held 1,191 bags
        // and showcases were stocked, because storage had been sold below 12.
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 1,
            interior: 100));
        Assert.False(RetailFlagship.MayRestamp(
            owned: true,
            size: "M1",
            storageCount: 1,
            interior: 100,
            showcase: 451,
            totalBags: 1191));
        Assert.False(RetailFlagship.MayClear(showcase: 451, totalBags: 0, interior: 100));
        Assert.False(RetailFlagship.MayClear(showcase: 0, totalBags: 1191, interior: 100));
        Assert.True(RetailFlagship.MayRestamp(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0,
            showcase: 0,
            totalBags: 0));
    }

    [Fact]
    public void RetailFlagship_closed_m1_is_not_a_g1_stall()
    {
        // Harvest: 1.25.21 cp_03 day 43. Closed 5th Avenue 57 wrote
        // autopilot.paused reason=stuck gate=g1. Guards stay 10.5-rb.2.
        Assert.True(RetailFlagship.HoldClosed(
            type: BusinessTypes.ClothingStore,
            size: "M1",
            capacity: 75,
            temporarilyClosed: true));
        Assert.False(RetailFlagship.HoldClosed(
            type: BusinessTypes.Gym,
            size: "C1",
            capacity: 30,
            temporarilyClosed: true));
        Assert.False(RetailFlagship.HoldClosed(
            type: BusinessTypes.ClothingStore,
            size: "M1",
            capacity: 75,
            temporarilyClosed: false));
        var held = StoreHealth.Assess(new StoreFacts(
            "ba:street_fifthavenue 57",
            temporarilyClosed: true,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed: false,
            cleanerStaffed: false,
            staffSatisfaction: 80f,
            scheduledOpen: false,
            dailyCustomers: 0,
            dailyRevenue: 0m,
            recentOpenDayProfits: new[] { -453m, -453m, -453m },
            businessType: BusinessTypes.ClothingStore));
        Assert.False(held.Open);
        Assert.True(held.HeldClosed);
        Assert.Equal("", Stall.FailedGate(held));
        Assert.False(Stall.Decide(held, Stall.StuckDays, Array.Empty<string>()).Pause);
    }

    [Fact]
    public void RetailFlagship_holds_when_cash_cannot_cover_the_layout_after_reserve()
    {
        Assert.Equal(90_000m, RetailFlagship.Price(layout: 100_000m, sold: 10_000m));
        Assert.True(RetailFlagship.Afford(price: 90_000m, cash: 280_871.8m, reserve: 3_500m));
        Assert.False(RetailFlagship.Afford(price: 90_000m, cash: 92_000m, reserve: 3_500m));
        Assert.False(RetailFlagship.ShouldStamp(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0,
            cash: 92_000m,
            reserve: 3_500m,
            layoutPrice: 100_000m,
            sold: 10_000m));
        Assert.True(RetailFlagship.ShouldStamp(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0,
            cash: 280_871.8m,
            reserve: 3_500m,
            layoutPrice: 100_000m,
            sold: 10_000m));
        var shortCash = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 36_000m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 20_000m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(shortCash.Chosen);
        Assert.Equal("cash", shortCash.Reason);
    }

    [Fact]
    public void RetailFlagship_holds_rent_when_cash_covers_the_lot_but_not_the_competitive_stamp()
    {
        // Harvest: 1.25.21 cp_03 day 31. 5th Avenue 57 rented, then retail.missed reason=cash.
        // Day-30 cash 236368.5; gym-hub Industrial stamp ran first. Lot cost alone still cleared.
        var hold = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 57, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 28_383m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 173_203m,
            reserve: 40_909.85m,
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(hold.Chosen);
        Assert.Equal("cash", hold.Reason);

        var ready = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 57, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 28_383m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 210_000m,
            reserve: 40_909.85m,
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(ready.Chosen);
        Assert.Equal("ba:street_fifthavenue", ready.Street);
        Assert.Equal(57, ready.Number);

        var noLayout = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 57, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 28_383m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 210_000m,
            reserve: 40_909.85m,
            stampDue: 0m,
            finishDue: 8_000m);
        Assert.False(noLayout.Chosen);
        Assert.Equal("no-layout", noLayout.Reason);
    }

    [Fact]
    public void RetailFlagship_holds_rent_when_cash_covers_the_stamp_but_not_interior_finish()
    {
        // Harvest: 1.25.21 cp_03 day 31. 11th Street 21 rented, stamp paid 121540, then retail.missed reason=cash.
        // Finish never paid ba:transaction_interiordesigner. Day-31 cash 43449 after stamp sat under reserve 44601.
        var hold = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_eleventhstreet", 21, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 17_403m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 200_000m,
            reserve: 41_510m,
            stampDue: 121_540m,
            finishDue: 25_000m);
        Assert.False(hold.Chosen);
        Assert.Equal("cash", hold.Reason);

        var ready = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_eleventhstreet", 21, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 17_403m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 230_000m,
            reserve: 41_510m,
            stampDue: 121_540m,
            finishDue: 25_000m);
        Assert.True(ready.Chosen);
        Assert.Equal(21, ready.Number);
        Assert.False(RetailFlagship.Afford(price: 25_000m, cash: 43_449.38m, reserve: 44_600.79m));
    }

    [Fact]
    public void RetailFlagship_skips_starter_fitout_on_the_closed_m1_clothing_store()
    {
        // Harvest: 1.25.21 day 31–38 layout.missed LoadBusinessLayoutSet on closed 5th Avenue 57.
        Assert.True(RetailFlagship.SkipStarterFitOut(
            BusinessTypes.ClothingStore,
            "M1",
            capacity: 75));
        Assert.False(RetailFlagship.SkipStarterFitOut(
            BusinessTypes.Gym,
            "C1",
            capacity: 30));
        Assert.False(RetailFlagship.SkipStarterFitOut(
            BusinessTypes.ClothingStore,
            "C1",
            capacity: 30));
        Assert.Equal("", Modes.FitOut(BusinessTypes.ClothingStore));
    }

    [Fact]
    public void RetailFlagship_records_remote_insert_and_rejects_inside_load_and_firm_booking()
    {
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout",
            RetailFlagship.LayoutCall);
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            RetailFlagship.StampCall);
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            RetailFlagship.StampCall);
        Assert.NotEqual("BuildingRegistration.Stamp", RetailFlagship.StampCall);
        Assert.DoesNotContain("InteriorInstallationFirmContract", RetailFlagship.StampCall);
        Assert.False(RetailFlagship.BlocksSkipTime());
        Assert.False(RetailFlagship.UsesRetailShelfExpansion());

        var rented = RetailFlagship.RentLine(
            day: 36,
            street: "ba:street_broadway",
            number: 22,
            size: "M1",
            neighborhood: "ba:neighborhood_lowermanhattan",
            type: BusinessTypes.ClothingStore);
        Assert.Contains("retail.rented", rented);
        Assert.Contains("version=" + LoadLog.Version, rented);
        Assert.Contains("size=M1", rented);
        Assert.Contains("type=" + BusinessTypes.ClothingStore, rented);
        Assert.Contains("call=" + RetailFlagship.RentCall, rented);

        var fitted = RetailFlagship.FitLine(
            day: 36,
            street: "ba:street_broadway",
            number: 22,
            size: "M1",
            design: "Competitive",
            storage: 12,
            interior: 100);
        Assert.Contains("retail.fitted", fitted);
        Assert.Contains("design=Competitive", fitted);
        Assert.Contains("storage=12", fitted);
        Assert.Contains("interior=100", fitted);
        Assert.Contains("call=" + RetailFlagship.StampCall, fitted);
        Assert.DoesNotContain("LoadBusinessLayoutSet", fitted);

        var miss = RetailFlagship.MissLine(36, "cash");
        Assert.Contains("retail.missed", miss);
        Assert.Contains("reason=cash", miss);
    }

    [Fact]
    public void RetailFlagship_game_api_records_the_remote_m1_stamp()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5-rb.1", note);
        Assert.Contains("GetInteriorDesignLayout", note);
        Assert.Contains("InsertLayoutSet", note);
        Assert.Contains("Competitive", note);
        Assert.Contains("ba:buildingtype_retail", note);
        Assert.Contains("M1", note);
        Assert.DoesNotContain(
            "| factory / retail blueprint book | **10.6a.3**, **10.5-rb.1** |",
            note);
        var live = GameApi.Live();
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout+BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            live.Call("retail blueprint"));
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            live.Call("retail blueprint"));
    }

    [Fact]
    public void Chain_hub_typed_then_m1_flagship_stamp_then_interior_100()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → rent clothing flagship → stamp Competitive → backroom storage → interior 100
        // Winner after hub_typed: Lower Manhattan M1 clothing. Murray Hill at cap 2 stays closed. Interior 83 still needs finish.
        WinRun.ClearPending();
        var owned = ThreeGymsAndLaw();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.True(TypedHub.IsTypedSize("H1", bays: 1));
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        Assert.True(RetailFlagship.ShouldRent(
            hubTyped: true,
            headquartersDiploma: true,
            flagshipCount: 0));

        var pick = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "M1", 75, 90m, 40_000m, trading: 2),
                Lot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 36_000m, trading: 1),
                Lot("ba:street_thirdstreet", 4, "ba:neighborhood_lowermanhattan", "C1", 30, 40m, 8_000m, trading: 1),
            },
            owned,
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal("M1", pick.Size);
        Assert.Equal(BusinessTypes.ClothingStore, RetailFlagship.Type);
        Assert.Equal("Competitive", RetailFlagship.PickDesign(new[] { "Cheap", "Competitive" }));
        Assert.True(RetailFlagship.HoldClosed(
            BusinessTypes.ClothingStore,
            "M1",
            75,
            temporarilyClosed: true));
        Assert.True(RetailFlagship.ShouldStamp(
            owned: true,
            size: pick.Size,
            storageCount: 0,
            interior: 0,
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            layoutPrice: 110_000m,
            sold: 2_000m));
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            RetailFlagship.StampCall);

        var placed = ClothingM1Placed();
        Assert.Equal(12, RetailFlagship.StorageCount(placed));
        Assert.True(RetailFlagship.NeedsFinish(83));
        Assert.False(RetailFlagship.Fitted(pick.Size, 12, 83));
        Assert.True(RetailFlagship.Fitted(pick.Size, RetailFlagship.StorageCount(placed), 100));
        Assert.False(RetailFlagship.UsesRetailShelfExpansion());
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_unready_hub_never_rents_the_m1_flagship()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → rent clothing flagship → stamp Competitive → backroom storage → interior 100
        // Winner while typed hubs are still open: hold. M1 rent stays off.
        WinRun.ClearPending();
        Assert.False(RetailFlagship.Ready(hubTyped: false));
        Assert.False(RetailFlagship.ShouldRent(
            hubTyped: false,
            headquartersDiploma: true,
            flagshipCount: 0));
        var pick = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 36_000m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(pick.Chosen);
        Assert.False(RetailFlagship.ShouldRent(
            hubTyped: false,
            headquartersDiploma: true,
            flagshipCount: 0));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_contested_cap_holds_the_m1_when_no_safe_lot_is_open()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → rent clothing flagship → stamp Competitive → backroom storage → interior 100
        // Winner when Murray Hill already has 2 trading stores: peace hold. No M1 rent.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        var pick = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "M1", 75, 90m, 40_000m, trading: 2),
            },
            ThreeGymsAndLaw(),
            cash: 280_871.8m,
            reserve: Money.Reserve(500m),
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(pick.Chosen);
        Assert.Equal("peace", pick.Reason);
        Assert.False(RetailFlagship.Fitted("M1", 0, 0));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_rent_holds_until_cash_covers_the_competitive_stamp()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → stamp Competitive → backroom storage → interior 100
        // Winner when cash covers the M1 deposit but not Competitive valuation: cash hold. Stamp stays off.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        Assert.True(RetailFlagship.ShouldRent(
            hubTyped: true,
            headquartersDiploma: true,
            flagshipCount: 0));
        var hold = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 57, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 28_383m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 173_203m,
            reserve: 40_909.85m,
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.False(hold.Chosen);
        Assert.Equal("cash", hold.Reason);
        Assert.False(RetailFlagship.ShouldStamp(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0,
            cash: 155_191.8m,
            reserve: 44_728.35m,
            layoutPrice: 121_540m,
            sold: 0m));
        Assert.True(RetailFlagship.SkipStarterFitOut(
            BusinessTypes.ClothingStore,
            "M1",
            capacity: 75));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_stamp_cash_ready_then_rent_then_skip_starter_fitout()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → stamp Competitive → backroom storage → interior 100
        // Winner after stamp cash is ready: rent the Lower Manhattan M1, then skip starter LoadBusinessLayoutSet.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        var pick = RetailFlagship.Pick(
            new[]
            {
                Lot("ba:street_fifthavenue", 57, "ba:neighborhood_lowermanhattan", "M1", 75, 55m, 28_383m, trading: 1),
            },
            ThreeGymsAndLaw(),
            cash: 210_000m,
            reserve: 40_909.85m,
            stampDue: 121_540m,
            finishDue: 8_000m);
        Assert.True(pick.Chosen);
        Assert.Equal(57, pick.Number);
        Assert.True(RetailFlagship.ShouldStamp(
            owned: true,
            size: pick.Size,
            storageCount: 0,
            interior: 0,
            cash: 181_617m,
            reserve: 40_909.85m,
            layoutPrice: 121_540m,
            sold: 0m));
        Assert.True(RetailFlagship.SkipStarterFitOut(
            BusinessTypes.ClothingStore,
            pick.Size,
            capacity: 75));
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            RetailFlagship.StampCall);
        WinRun.ClearPending();
    }

    private static string[] ClothingM1Placed()
    {
        var placed = new List<string>
        {
            "ba:itemname_cashregister",
            "ba:itemname_cleaningstation",
            "ba:itemname_groundplant",
        };
        for (var i = 0; i < 12; i++)
        {
            placed.Add("ba:itemname_storageshelf");
        }

        return placed.ToArray();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }

    private static RetailLot Lot(
        string street,
        int number,
        string neighborhood,
        string size,
        int capacity,
        decimal traffic,
        decimal cost,
        int trading)
    {
        return new RetailLot(
            street,
            number,
            neighborhood,
            size,
            capacity,
            traffic,
            dailyRent: 400m,
            cost,
            trading);
    }

    private static OwnedLot[] ThreeGymsAndLaw()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 8, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_secondavenue", 16, "ba:neighborhood_lowermanhattan", BusinessTypes.LawFirm, true, 50),
        };
    }

    private static OwnedLot[] WithClothing(string neighborhood)
    {
        var owned = new List<OwnedLot>(ThreeGymsAndLaw())
        {
            new OwnedLot("ba:street_broadway", 22, neighborhood, BusinessTypes.ClothingStore, true, 75),
        };
        return owned.ToArray();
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
