using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class WarehouseRentTests
{
    [Fact]
    public void WarehouseRent_starts_only_when_non_gym_retail_path_is_ready()
    {
        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 2,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: false,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: false,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: false,
            lawFirmReady: false));
        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: false));
        Assert.True(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.False(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: true));
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.False(WarehouseRent.NeedHealthScan(warehouseOwned: true));
        Assert.True(WarehouseRent.NeedHealthScan(warehouseOwned: false));
        Assert.False(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
    }

    [Fact]
    public void WarehouseRent_holds_until_cp03_office_checkpoint_exists()
    {
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.False(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
    }

    [Fact]
    public void WarehouseRent_hard_rejects_h_series_and_one_bay_lots()
    {
        Assert.Equal("H1", WarehouseRent.SizeCode("ba:buildingsize_h", 1));
        Assert.Equal("I1", WarehouseRent.SizeCode("ba:buildingsize_i", 1));
        Assert.Equal("I3", WarehouseRent.SizeCode("ba:buildingsize_i", 3));
        Assert.True(WarehouseRent.IsHardReject("H1", bays: 1));
        Assert.True(WarehouseRent.IsHardReject("H3", bays: 1));
        Assert.True(WarehouseRent.IsHardReject("I1", bays: 1));
        Assert.False(WarehouseRent.IsHardReject("I1", bays: 2));
        Assert.False(WarehouseRent.IsHardReject("I3", bays: 2));

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H1", 1, 200m, 4_000m),
                Lot("ba:street_secondstreet", 8, "ba:neighborhood_garmentdistrict", "H3", 1, 180m, 3_600m),
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.False(pick.Chosen);
        Assert.Equal("h-series", pick.Reason);
    }

    [Fact]
    public void WarehouseRent_prefers_i1_then_i3_and_ignores_foot_traffic()
    {
        var cheaperI3 = Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 90m);
        var dearerI1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 10m);
        var pick = WarehouseRent.Pick(
            new[] { cheaperI3, dearerI1 },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);

        var i3Only = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H1", 1, 200m, 4_000m),
                cheaperI3,
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.True(i3Only.Chosen);
        Assert.Equal("I3", i3Only.Size);
        Assert.Equal("ba:street_fifthavenue", i3Only.Street);
        Assert.Equal(10, i3Only.Number);
    }

    [Fact]
    public void WarehouseRent_holds_when_cash_cannot_cover_the_two_bay_lot()
    {
        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m),
            },
            cash: 10_000m,
            reserve: 3_500m);
        Assert.False(pick.Chosen);
        Assert.Equal("cash", pick.Reason);
    }

    [Fact]
    public void WarehouseRent_does_not_use_legacy_family_home_decide_for_the_first_rent()
    {
        var legacy = Warehouses.Decide(
            family: "specialty",
            enteringFamily: true,
            hasStockWithoutHome: false,
            homes: new[] { new WarehouseLevel("W1", "", 10, 0, false, shelves: 10) },
            trucksBusy: false);
        Assert.True(legacy.Chosen);
        Assert.Equal("home", legacy.Action);

        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_murrayhill", "I1", 2, 700m, 14_000m),
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.NotEqual(legacy.Warehouse, pick.Street);
    }

    [Fact]
    public void WarehouseRent_falls_back_to_i2_only_when_i1_and_i3_are_absent()
    {
        var i2 = Lot("ba:street_seventhavenue", 6, "ba:neighborhood_industrycity", "I2", 2, 500m, 10_000m);
        var pick = WarehouseRent.Pick(new[] { i2 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("I2", pick.Size);
        Assert.Equal("ba:street_seventhavenue", pick.Street);

        var withI3 = WarehouseRent.Pick(
            new[]
            {
                i2,
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 650m, 13_000m),
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.True(withI3.Chosen);
        Assert.Equal("I3", withI3.Size);
        Assert.Equal("ba:street_fifthavenue", withI3.Street);
    }

    [Fact]
    public void WarehouseRent_waits_until_the_top_bar_exists()
    {
        Assert.False(WarehouseRent.Ready(cityReady: false, topBarReady: true));
        Assert.False(WarehouseRent.Ready(cityReady: true, topBarReady: false));
        Assert.False(WarehouseRent.Ready(cityReady: false, topBarReady: false));
        Assert.True(WarehouseRent.Ready(cityReady: true, topBarReady: true));
        Assert.False(WarehouseRent.DaytimeDue(day: 23, lastDay: 0, ready: false));
        Assert.True(WarehouseRent.DaytimeDue(day: 23, lastDay: 0, ready: true));
        Assert.False(WarehouseRent.DaytimeDue(day: 23, lastDay: 23, ready: true));
        Assert.False(WarehouseRent.DaytimeDue(day: 0, lastDay: 0, ready: true));
    }

    [Fact]
    public void WarehouseRent_game_api_records_size_and_bays()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5e.2", note);
        Assert.Contains("Buildings.Building.BuildingSize", note);
        Assert.Contains("BuildingVersion", note);
        Assert.Contains("numberOfVehicleSlots", note);
        Assert.Contains("ba:buildingsize_i", note);
    }

    [Fact]
    public void Chain_retail_trigger_two_bay_pick_then_rent()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → 2-bay I1/I3 pick → rent
        // Winner after a ready Law Firm: I1 in Garment. H1 is rejected. Traffic does not win.
        WinRun.ClearPending();
        var gyms = ThreeReadyGyms();
        var owned = ThreeGyms();
        var fifty = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);
        var seed = GymCover.Seed(26.16m);
        var roi = new[]
        {
            new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
        };

        var gymHold = Where.ScoreLaterStore(
            new[] { fifty },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.Equal("gymcap", gymHold.Reason);

        Assert.False(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: true));
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.False(CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 19, "", 0).Enroll);

        var afterOffice = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: SchoolCatalog.RequiredBeforeWarehouse(),
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("open", afterOffice.Kind);
        Assert.Equal(BusinessTypes.LawFirm, afterOffice.Detail);

        Assert.False(WarehouseRent.RetailPathStarted(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: false));
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));

        var h1 = Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m);
        var i3 = Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 70m);
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m);
        var pick = WarehouseRent.Pick(new[] { h1, i3, i1 }, cash: 80_000m, reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.True(Rent.CanAfford(80_000m, 7_000, 6_000, 700));
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", WarehouseRent.RentCall);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_load_waits_for_top_bar_then_rents_the_two_bay_lot()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent
        // Winner before cp_03 exists: hold. Daytime rent must not dirty the office checkpoint.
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
        Assert.False(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));

        var waiting = WarehouseRent.Ready(cityReady: true, topBarReady: false);
        Assert.False(waiting);
        Assert.False(WarehouseRent.DaytimeDue(day: 23, lastDay: 0, ready: waiting));

        var ready = WarehouseRent.Ready(cityReady: true, topBarReady: true);
        Assert.True(ready);
        Assert.True(WarehouseRent.DaytimeDue(day: 23, lastDay: 0, ready: ready));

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
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", WarehouseRent.RentCall);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_warehouse_owned_skips_health_scan_and_does_not_rent_again()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → skip health scan → no second rent
        // Winner after the I1 rent: warehouseOwned. The health scan stays off and ShouldRent is false.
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
        Assert.True(WarehouseRent.NeedHealthScan(warehouseOwned: false));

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
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", WarehouseRent.RentCall);

        var scans = 0;
        if (WarehouseRent.NeedHealthScan(warehouseOwned: true))
        {
            scans++;
        }

        Assert.Equal(0, scans);
        Assert.False(WarehouseRent.NeedHealthScan(warehouseOwned: true));
        Assert.False(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: true));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_gyms_only_never_reach_the_warehouse_pick()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → 2-bay I1/I3 pick → rent
        // Winner while the Law Firm is missing: hold. The I1 lot stays unrented.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.False(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: false,
            lawFirmReady: false,
            warehouseOwned: false));
        Assert.True(WarehouseRent.IsHardReject("H1", 1));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_h_series_only_lots_do_not_rent_after_the_retail_trigger()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → 2-bay I1/I3 pick → rent
        // Winner when every vacant warehouse is H-series: h-series. No rent call.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H1", 1, 200m, 4_000m),
                Lot("ba:street_secondstreet", 9, "ba:neighborhood_murrayhill", "H2", 1, 220m, 4_400m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.False(pick.Chosen);
        Assert.Equal("h-series", pick.Reason);
        Assert.Equal("", pick.Street);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_i3_wins_over_cheaper_i2_after_the_retail_trigger()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → 2-bay I1/I3 pick → rent
        // Winner when I1 is absent: I3. A cheaper I2 does not win.
        WinRun.ClearPending();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            ThreeGyms(),
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_seventhavenue", 6, "ba:neighborhood_industrycity", "I2", 2, 450m, 9_000m),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_murrayhill", "I3", 2, 680m, 13_600m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I3", pick.Size);
        Assert.Equal(2, pick.Bays);
        Assert.Equal("ba:street_fifthavenue", pick.Street);
        Assert.Equal(10, pick.Number);
        WinRun.ClearPending();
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

    private static StoreHealth[] ThreeReadyGyms()
    {
        return new[]
        {
            ReadyGym("ba:street_thirdstreet 54"),
            ReadyGym("ba:street_broadway 22"),
            ReadyGym("ba:street_fifthavenue 8"),
        };
    }

    private static StoreHealth ReadyGym(string place)
    {
        return StoreHealth.Assess(
            new StoreFacts(
                place: place,
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 1600m,
                recentOpenDayProfits: new[] { 120m, 80m },
                businessType: BusinessTypes.Gym,
                completeWorkstations: Modes.GymDesks));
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
