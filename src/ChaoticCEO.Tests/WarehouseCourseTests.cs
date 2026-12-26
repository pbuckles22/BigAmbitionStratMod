using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class WarehouseCourseTests
{
    [Fact]
    public void WarehouseCourse_build_3682_has_no_warehouse_diploma()
    {
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.Equal("", SchoolCatalog.WarehouseCourseRequired);
        Assert.False(SchoolCatalog.EnrollsWarehouseImport());
        Assert.Equal("", CourseTake.Diploma("warehouse-import"));
        Assert.Equal("", CourseTake.Diploma("warehouse"));
        Assert.False(CourseTake.Enroll("warehouse-import", 19, "ba:street_thirdstreet", 41).Enroll);
        Assert.Equal("warehouse-import", CourseGate.Slug("Warehouse/Import"));
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
        Assert.Equal("product-manufacturing", SchoolCatalog.FactoryCourseSlug);
        Assert.Equal(
            new[]
            {
                "BasicHr",
                "MarketDemands",
                "Headquarters",
                "OfficeBusinesses",
                "ProductManufacturing",
            },
            SchoolCatalog.SchoolDiplomas);
    }

    [Fact]
    public void WarehouseCourse_game_api_records_warehouse_needs_no_diploma()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("ba:businesstype_warehouse", note);
        Assert.Contains("courseRequired` `Undefined`", note);
        Assert.Contains("DiplomaName.ProductManufacturing", note);
        Assert.Contains("10.5e.1", note);
        Assert.Contains("10.6a.2", note);
        Assert.Contains("no warehouse diploma", note);
    }

    [Fact]
    public void WarehouseCourse_does_not_take_product_manufacturing_before_warehouse()
    {
        Assert.False(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: true, diplomaDone: true));
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.NotEqual(SchoolCatalog.FactoryCourseSlug, SchoolCatalog.RequiredBeforeWarehouse());
        var enrolled = CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 19, "", 0);
        Assert.False(enrolled.Enroll);
        Assert.Equal("", enrolled.Course);
        Assert.Equal("ProductManufacturing", CourseTake.Diploma("product-manufacturing"));
    }

    [Fact]
    public void WarehouseCourse_market_demands_still_maps_and_food_safety_stays_off_the_school_ladder()
    {
        Assert.Equal("MarketDemands", CourseTake.Diploma("market-demands"));
        Assert.Equal("Headquarters", CourseTake.Diploma("headquarters"));
        Assert.Equal("OfficeBusinesses", CourseTake.Diploma("office-businesses"));
        Assert.Equal("FoodSafetyCourse", CourseTake.Diploma("food-safety-course"));
        Assert.DoesNotContain("FoodSafetyCourse", SchoolCatalog.SchoolDiplomas);
        Assert.DoesNotContain("WarehouseImport", SchoolCatalog.SchoolDiplomas);
        Assert.False(SchoolCatalog.EnrollsWarehouseImport());
    }

    [Fact]
    public void Chain_office_diploma_warehouse_catalog_no_diploma_required()
    {
        // Chain: gym cap → office diploma → warehouse catalog → no diploma required
        // Winner after the office diploma: empty warehouse course. Product Manufacturing stays for factories.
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

        Assert.True(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: false));
        var office = CourseTake.Enroll(OfficeLeap.DiplomaSlug, 16, "ba:street_thirdstreet", 41);
        Assert.True(office.Enroll);
        Assert.Equal("office-businesses", office.Course);

        var held = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: OfficeLeap.DiplomaCourse,
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.NotEqual("open", held.Kind);
        Assert.NotEqual("where", held.Kind);

        Assert.False(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: true));
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        var warehouse = CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 19, "", 0);
        Assert.False(warehouse.Enroll);
        Assert.False(CourseTake.Enroll("warehouse-import", 19, "", 0).Enroll);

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
        Assert.NotEqual("product-manufacturing", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
    }

    [Fact]
    public void Chain_unfinished_office_diploma_still_holds_when_warehouse_needs_no_course()
    {
        // Chain: gym cap → office diploma → warehouse catalog → no diploma required
        // Winner while the office diploma is unfinished: office-businesses. Warehouse catalog does not skip that hold.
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

        Assert.True(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: false));
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());

        var held = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: OfficeLeap.DiplomaCourse,
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.NotEqual("open", held.Kind);
        Assert.NotEqual("where", held.Kind);
        Assert.Equal("office-businesses", CourseGate.Slug(OfficeLeap.DiplomaCourse));
        Assert.False(CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 16, "", 0).Enroll);
    }

    [Fact]
    public void Chain_market_demands_hold_wins_over_empty_warehouse_course()
    {
        // Chain: gym cap → office diploma → warehouse catalog → no diploma required
        // Winner while Market Demands is unfinished: market-demands. The empty warehouse course does not clear that hold.
        WinRun.ClearPending();
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.Equal("market-demands", CourseGate.Slug("Market Demands"));

        var held = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: ThreeReadyGyms(),
            requiredCourse: "Market Demands",
            ownedLots: ThreeGyms(),
            officeLeap: true);
        Assert.NotEqual("open", held.Kind);
        Assert.NotEqual("where", held.Kind);
        Assert.False(held.Chosen);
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
