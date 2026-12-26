using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class StageOneScaleTests
{
    [Theory]
    [InlineData("ba:neighborhood_lowermanhattan", 5, true)]
    [InlineData("Lower Manhattan", 4, true)]
    [InlineData("ba:neighborhood_industrycity", 6, true)]
    [InlineData("Industry City", 3, true)]
    [InlineData("ba:neighborhood_thehamptons", 8, true)]
    [InlineData("The Hamptons", 2, true)]
    [InlineData("ba:neighborhood_garmentdistrict", 0, true)]
    [InlineData("ba:neighborhood_garmentdistrict", 1, true)]
    [InlineData("ba:neighborhood_garmentdistrict", 2, false)]
    [InlineData("ba:neighborhood_hellskitchen", 2, false)]
    [InlineData("ba:neighborhood_murrayhill", 2, false)]
    [InlineData("ba:neighborhood_midtown", 2, false)]
    public void DistrictAllowed_allows_any_count_in_safe_districts_and_caps_contested_at_two(
        string neighborhood,
        int tradingBusinesses,
        bool expected)
    {
        Assert.Equal(expected, Where.DistrictAllowed(neighborhood, tradingBusinesses));
    }

    [Fact]
    public void DecideStageOne_skips_contested_district_at_cap_and_picks_safe_district()
    {
        var sites = new[]
        {
            new SiteCandidate(
                "ba:street_seventhavenue",
                15,
                familyOnStreet: 2,
                traffic: 100m,
                dailyRent: 10m,
                cost: 0m,
                neighborhood: "ba:neighborhood_garmentdistrict",
                businessesInNeighborhood: Where.ContestedPeaceCap),
            new SiteCandidate(
                "ba:street_broadway",
                22,
                familyOnStreet: 0,
                traffic: 20m,
                dailyRent: 40m,
                cost: 0m,
                neighborhood: "ba:neighborhood_lowermanhattan",
                businessesInNeighborhood: 4),
        };

        var pick = Where.DecideStageOne(sites, cash: 20_000m, reserve: 3_500m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal(22, pick.Number);
    }

    [Fact]
    public void DecideStageOne_prefers_street_cluster_and_keeps_later_lot_on_tie()
    {
        var clustered = new[]
        {
            new SiteCandidate("ba:street_first", 1, familyOnStreet: 0, traffic: 80m, dailyRent: 10m, cost: 0m, "Lower Manhattan", 1),
            new SiteCandidate("ba:street_second", 2, familyOnStreet: Where.SiteClusterMin, traffic: 20m, dailyRent: 40m, cost: 0m, "Lower Manhattan", 1),
        };
        var clusterPick = Where.DecideStageOne(clustered, cash: 20_000m, reserve: 3_500m);
        Assert.Equal("ba:street_second", clusterPick.Street);

        var tied = new[]
        {
            new SiteCandidate("ba:street_first", 1, familyOnStreet: 0, traffic: 20m, dailyRent: 40m, cost: 0m, "Lower Manhattan", 1),
            new SiteCandidate("ba:street_second", 2, familyOnStreet: 0, traffic: 20m, dailyRent: 40m, cost: 0m, "Lower Manhattan", 1),
        };
        var tiePick = Where.DecideStageOne(tied, cash: 20_000m, reserve: 3_500m);
        Assert.Equal("ba:street_second", tiePick.Street);
        Assert.Equal(2, tiePick.Number);
    }

    [Fact]
    public void RecordDecided_writes_open_decided_once_with_where_and_why()
    {
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-OpenDecided-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = Open.RecordDecided(root, 6, "ba:businesstype_gym", "ba:street_broadway_22", "stage1_gym");
            var second = Open.RecordDecided(root, 6, "ba:businesstype_gym", "ba:street_broadway_22", "stage1_gym");

            Assert.Contains("open.decided version=" + LoadLog.Version, first);
            Assert.Contains("day=6 type=ba:businesstype_gym where=ba:street_broadway_22 why=stage1_gym", first);
            Assert.Equal(first, second);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(root)));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void NormalizedRent_floors_zero_rent_so_live_lots_are_not_dropped_by_where()
    {
        var lot = new SiteCandidate(
            "ba:street_seventhavenue",
            30,
            familyOnStreet: 0,
            traffic: 20m,
            dailyRent: Where.NormalizedRent(0m),
            cost: 0m,
            neighborhood: "ba:neighborhood_thehamptons",
            businessesInNeighborhood: 1);

        var pick = Where.DecideStageOne(new[] { lot }, cash: 20_000m, reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_seventhavenue", pick.Street);
        Assert.Equal(30, pick.Number);
    }

    [Theory]
    [InlineData(true, false, "ba:buildingtype_retail", "ba:buildingtype_retail", true)]
    [InlineData(true, false, "ba:buildingtype_warehouse", "ba:buildingtype_retail", false)]
    [InlineData(true, false, "ba:buildingtype_residential", "ba:buildingtype_retail", false)]
    [InlineData(false, false, "ba:buildingtype_retail", "ba:buildingtype_retail", false)]
    [InlineData(true, true, "ba:buildingtype_retail", "ba:buildingtype_retail", false)]
    [InlineData(true, false, null, "ba:buildingtype_retail", false)]
    [InlineData(true, false, "ba:buildingtype_retail", "", false)]
    public void StoreLot_IsRentable_follows_the_game_for_rent_filter(
        bool available, bool rented, string? lotType, string? wanted, bool expected)
    {
        // Game rule: CityMapFilters.ApplyFilters -> AvailableForRent && BuildingType in the shown set.
        Assert.Equal(expected, StoreLot.IsRentable(available, rented, lotType, wanted));
    }

    [Fact]
    public void Chain_game_rentable_rule_then_where_then_open_decided_never_picks_apartment_or_warehouse()
    {
        // Chain: game rentable rule -> Where.DecideStageOne -> open.decided
        // Harvest 1.22.2.2 soak: the best traffic-per-rent lots were a warehouse and an apartment.
        // Only the retail lot is shown by the game's "for rent" filter for a Gym.
        const string wanted = "ba:buildingtype_retail";
        var lots = new[]
        {
            (Street: "ba:street_seventhavenue", Number: 2, Type: "ba:buildingtype_warehouse", Rent: 1m, Traffic: 200m, Hood: "ba:neighborhood_industrycity", Avail: true),
            (Street: "ba:street_3rdstreet", Number: 45, Type: "ba:buildingtype_residential", Rent: 1m, Traffic: 200m, Hood: "ba:neighborhood_thehamptons", Avail: true),
            (Street: "ba:street_broadway", Number: 22, Type: "ba:buildingtype_retail", Rent: 40m, Traffic: 20m, Hood: "ba:neighborhood_thehamptons", Avail: true),
        };

        var rentable = lots
            .Where(lot => StoreLot.IsRentable(lot.Avail, rentedByPlayer: false, lot.Type, wanted))
            .Select(lot => new SiteCandidate(
                lot.Street,
                lot.Number,
                familyOnStreet: 0,
                traffic: lot.Traffic,
                dailyRent: lot.Rent,
                cost: 0m,
                neighborhood: lot.Hood,
                businessesInNeighborhood: 1))
            .ToList();

        var pick = Where.DecideStageOne(rentable, cash: 20_000m, reserve: 3_500m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal(22, pick.Number);

        var root = Path.Combine(Path.GetTempPath(), "ceo-rentable-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            var logged = Open.RecordDecided(root, 4, "ba:businesstype_gym", pick.Street + "_" + pick.Number, "stage1_gym");
            Assert.Contains("where=ba:street_broadway_22 why=stage1_gym", logged);
            Assert.DoesNotContain("seventhavenue", logged);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_ready_gate_where_money_open_ready()
    {
        // Chain: ready → gate → where → money → open → ready
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-Stage1Scale-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store1 = StoreHealth.Assess(
                new StoreFacts(
                    place: "ba:street_seventhavenue 15",
                    temporarilyClosed: false,
                    neededItems: Array.Empty<string>(),
                    cargoOnHand: new Dictionary<string, int>(),
                    registerStaffed: true,
                    cleanerStaffed: true,
                    staffSatisfaction: 90f,
                    scheduledOpen: true,
                    dailyCustomers: 30,
                    dailyRevenue: 1600m,
                    recentOpenDayProfits: new[] { 1200m, 1250m, 1300m },
                    businessType: "ba:businesstype_gym",
                    completeWorkstations: Modes.GymDesks));
            Assert.True(store1.Ready);
            Assert.True(StoreHealthGate.ExpansionAllowed(new[] { store1 }));

            var opens = Open.StageOneCandidates(Starter.Catalog(), null, pendingOpen: "");
            var openPick = Open.Decide(1, opens, truckLoadFraction: 0m, ownedHealth: new[] { store1 });
            Assert.True(openPick.Chosen);
            Assert.Equal("ba:businesstype_gym", openPick.Type);

            var reserve = Money.Reserve(dailyCost: 500m);
            Assert.Equal(3_500m, reserve);
            var moneyPick = Money.Decide(
                stage: 1,
                cash: 25_000m,
                dailyCost: 500m,
                projectedDailyProfit: 1300m,
                offers: Array.Empty<LoanOffer>(),
                loan: null,
                bestPaybackRate: 0.10m);
            Assert.False(moneyPick.Chosen);

            var sites = new[]
            {
                new SiteCandidate("ba:street_ninthavenue", 10, 0, 50m, 20m, 0m, "ba:neighborhood_hellskitchen", 2),
                new SiteCandidate("ba:street_broadway", 22, 0, 20m, 40m, 0m, "ba:neighborhood_lowermanhattan", 3),
            };
            var step = WinRun.Next(
                stage: 1,
                opens: opens,
                pendingOpen: openPick.Type,
                sites: sites,
                cash: 25_000m,
                reserve: reserve,
                money: moneyPick,
                run: RunPick.None(),
                ownedHealth: new[] { store1 });
            Assert.True(step.Chosen);
            Assert.Equal("where", step.Kind);
            Assert.Equal("ba:street_broadway 22", step.Detail);

            var logged = Open.RecordDecided(root, 6, openPick.Type, "ba:street_broadway_22", "stage1_gym");
            Assert.Contains("open.decided version=" + LoadLog.Version, logged);
            Assert.Contains("where=ba:street_broadway_22", logged);
            Assert.Contains("why=stage1_gym", logged);

            var store2 = StoreHealth.Assess(
                new StoreFacts(
                    place: "ba:street_broadway 22",
                    temporarilyClosed: false,
                    neededItems: Array.Empty<string>(),
                    cargoOnHand: new Dictionary<string, int>(),
                    registerStaffed: true,
                    cleanerStaffed: true,
                    staffSatisfaction: 90f,
                    scheduledOpen: true,
                    dailyCustomers: 28,
                    dailyRevenue: 1550m,
                    recentOpenDayProfits: new[] { 1100m, 1200m, 1250m },
                    businessType: openPick.Type,
                    completeWorkstations: Modes.GymDesks));
            Assert.True(store2.Ready);
            Assert.True(StoreHealthGate.ExpansionAllowed(new[] { store1, store2 }));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(19, true)]
    [InlineData(20, false)]
    public void CourseRun_IsSchoolOpen_matches_school_hours(int hour, bool expected)
    {
        Assert.Equal(expected, CourseRun.IsSchoolOpen(hour));
    }

    [Fact]
    public void Chain_midnight_course_miss_then_daytime_school_open_takes_market_demands()
    {
        // Chain: bare store course gate -> midnight miss (reason=hours) -> daytime IsSchoolOpen -> CourseRun.Decide takes course
        // Harvest 1.24.2.18 soak: Store #2 rented day 4 at midnight, TryFitOut only ran on day.rolled (hour=0/2),
        // so market-demands failed with reason=hours every day and Store #2 stayed bare until breaker.tripped.
        Assert.False(CourseRun.IsSchoolOpen(0));
        var midnight = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 12_000m,
            hour: 0,
            pricePerHour: 100,
            requiredMinutes: 60,
            day: 5,
            street: "ba:street_tenthavenue",
            number: 19);
        Assert.False(midnight.Take);
        Assert.Equal("hours", midnight.Reason);

        Assert.True(CourseRun.IsSchoolOpen(CourseRun.OpenHour));
        var daytime = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 12_000m,
            hour: CourseRun.OpenHour,
            pricePerHour: 100,
            requiredMinutes: 60,
            day: 5,
            street: "ba:street_tenthavenue",
            number: 19);
        Assert.True(daytime.Take);
        Assert.Equal("market-demands", daytime.Course);
    }

    [Fact]
    public void Chain_store_ready_market_demands_then_store_two_rent()
    {
        // Chain: store 1 ready → market-demands → store 2 rent
        WinRun.ClearPending();
        var store1 = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_twentyfirststreet 17",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 5089.05m,
                recentOpenDayProfits: new[] { 1200m, 1250m, 1300m },
                businessType: "ba:businesstype_gym",
                completeWorkstations: Modes.GymDesks));
        Assert.True(store1.Ready);
        Assert.True(StoreHealthGate.ExpansionAllowed(new[] { store1 }));

        var early = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 25_000m,
            hour: 0,
            pricePerHour: 100,
            requiredMinutes: 60,
            day: 4,
            street: "ba:street_twentyfirststreet",
            number: 17);
        Assert.False(early.Take);
        Assert.Equal("hours", early.Reason);
        Assert.Equal("market-demands", early.StillRequired);

        var sites = new[]
        {
            new SiteCandidate("ba:street_seventhavenue", 30, familyOnStreet: 0, traffic: 20m, dailyRent: 10m, cost: 5_000m),
        };
        var reserve = Money.Reserve(dailyCost: 500m);
        var blocked = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: reserve,
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { store1 },
            requiredCourse: early.StillRequired);
        // Winner while the course is unfinished: market-demands. The rent step stays unchosen.
        Assert.NotEqual("where", blocked.Kind);

        var taken = CourseRun.Decide(
            autopilot: true,
            course: early.StillRequired,
            cash: 25_000m,
            hour: CourseRun.OpenHour,
            pricePerHour: 100,
            requiredMinutes: 60,
            day: 4,
            street: "ba:street_twentyfirststreet",
            number: 17);
        Assert.True(taken.Take);
        Assert.Equal("taken", taken.Reason);
        Assert.Contains("course=market-demands", taken.Line);
        Assert.Equal("", taken.StillRequired);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: reserve,
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { store1 },
            requiredCourse: taken.StillRequired);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_seventhavenue 30", rent.Detail);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_store_ready_course_studied_then_next_day_rents_store_two()
    {
        // Chain: store 1 ready → market-demands studied → next day taken → store 2 rent
        WinRun.ClearPending();
        var store1 = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_twentyfirststreet 15",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 4923.36m,
                recentOpenDayProfits: new[] { 1200m, 1250m, 1300m },
                businessType: "ba:businesstype_gym",
                completeWorkstations: Modes.GymDesks));
        Assert.True(store1.Ready);
        Assert.True(CourseRun.IsSchoolOpen(9));

        var studied = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 25_000m,
            hour: 9,
            pricePerHour: 80,
            requiredMinutes: 720,
            day: 3,
            street: "ba:street_twentyfirststreet",
            number: 15);
        Assert.False(studied.Take);
        Assert.Equal("studied", studied.Reason);
        Assert.Equal(660, studied.SessionMinutes);
        Assert.Contains("course.studied", studied.Line);
        Assert.Contains("done=660/720", studied.Line);

        var sites = new[]
        {
            new SiteCandidate("ba:street_seventhavenue", 22, familyOnStreet: 0, traffic: 20m, dailyRent: 10m, cost: 5_000m),
        };
        var held = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(dailyCost: 500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { store1 },
            requiredCourse: studied.StillRequired);
        // Winner while the course is unfinished: market-demands. The rent stays unchosen.
        Assert.NotEqual("where", held.Kind);
        Assert.False(held.Chosen);

        var taken = CourseRun.Decide(
            autopilot: true,
            course: studied.StillRequired,
            cash: 25_000m,
            hour: 10,
            pricePerHour: 80,
            requiredMinutes: 720,
            day: 4,
            street: "ba:street_twentyfirststreet",
            number: 15,
            studiedMinutes: studied.SessionMinutes);
        Assert.True(taken.Take);
        Assert.Equal("", taken.StillRequired);
        Assert.Contains("course.taken", taken.Line);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(dailyCost: 500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { store1 },
            requiredCourse: taken.StillRequired);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_seventhavenue 22", rent.Detail);
        WinRun.ClearPending();
    }
}
