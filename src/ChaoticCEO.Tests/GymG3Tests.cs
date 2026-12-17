using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GymG3Tests
{
    [Fact]
    public void Unstaffed_gym_with_cleaner_and_satisfaction_is_Staffed_without_a_register()
    {
        Assert.False(FitOut.CashierNeeded(BusinessTypes.Gym));
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, template.Archetype);
        Assert.Empty(template.StationShifts);

        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: true,
            satisfaction: 80f,
            stationRequired: template.StationShifts.Count > 0));

        Assert.True(health.Staffed);
        Assert.True(health.Open);
        Assert.True(health.Stocked);
        Assert.Equal("", Stall.FailedGate(health));
    }

    [Fact]
    public void Unstaffed_gym_without_a_cleaner_stays_unstaffed()
    {
        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: false,
            satisfaction: 80f,
            stationRequired: false));

        Assert.False(health.Staffed);
        Assert.Equal("g3", Stall.FailedGate(health));
        Assert.Equal("restaff", StoreHeal.Decide(health).Action);
    }

    [Fact]
    public void Unstaffed_gym_below_the_satisfaction_floor_stays_unstaffed()
    {
        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: true,
            satisfaction: 49f,
            stationRequired: false));

        Assert.False(health.Staffed);
        Assert.Equal("g3", Stall.FailedGate(health));
    }

    [Fact]
    public void Staffed_gym_still_needs_specialists()
    {
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 2, gymStaffed: true);
        Assert.Equal(2, template.StationShifts.Count);

        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: true,
            satisfaction: 80f,
            stationRequired: template.StationShifts.Count > 0));

        Assert.True(FitOut.CashierNeeded(BusinessTypes.Gym) == false);
        Assert.False(health.Staffed);
        Assert.Equal("g3", Stall.FailedGate(health));
        Assert.Equal("restaff", StoreHeal.Decide(health).Action);
    }

    [Fact]
    public void Gift_shop_without_a_register_stays_unstaffed()
    {
        Assert.True(FitOut.CashierNeeded(BusinessTypes.GiftShop));
        var health = StoreHealth.Assess(new StoreFacts(
            "ba:street_seventhavenue 30",
            temporarilyClosed: false,
            Wholesaler.GiftShopWholesalersStock().ToArray(),
            GiftCargo(),
            registerStaffed: false,
            cleanerStaffed: true,
            staffSatisfaction: 80f,
            scheduledOpen: true,
            dailyCustomers: 12,
            dailyRevenue: 400m,
            recentOpenDayProfits: new[] { 80m, 90m, 100m },
            businessType: BusinessTypes.GiftShop,
            stationRequired: true));

        Assert.False(health.Staffed);
        Assert.Equal("g3", Stall.FailedGate(health));
    }

    [Fact]
    public void Unstaffed_gym_empty_trainer_warning_does_not_zero_cleaner_satisfaction()
    {
        // Harvest 1.24.3.28 live: 47 3rd Street hired a cleaner, hours stayed 0-24, g3 stayed false.
        // Vanilla BusinessHelper.HasMissingRequiredEmployee ignores cleaning stations and wants a
        // Default trainer on the fitness planning board. Unstaffed gyms have none, so
        // warnedLastHourAboutNoEmployee stays true and Satisfaction returned 0.
        var sat = StoreStaff.Satisfaction(
            registerStaffed: false,
            cleanerStaffed: true,
            warnedNoEmployee: true,
            new[] { 80f },
            businessType: BusinessTypes.Gym,
            stationRequired: false);

        Assert.Equal(80f, sat);
        Assert.True(sat >= StoreHealthGate.SatisfactionFloor);
    }

    [Fact]
    public void Staffed_gym_empty_station_warning_still_zeros_satisfaction()
    {
        var sat = StoreStaff.Satisfaction(
            registerStaffed: true,
            cleanerStaffed: true,
            warnedNoEmployee: true,
            new[] { 80f },
            businessType: BusinessTypes.Gym,
            stationRequired: true);

        Assert.Equal(0f, sat);
    }

    [Fact]
    public void Unstaffed_gym_satisfaction_reads_cleaner_staff_without_a_register()
    {
        var sat = StoreStaff.Satisfaction(
            registerStaffed: false,
            cleanerStaffed: true,
            warnedNoEmployee: false,
            new[] { 80f, 70f },
            businessType: BusinessTypes.Gym,
            stationRequired: false);

        Assert.Equal(75f, sat);
        Assert.Equal(
            0f,
            StoreStaff.Satisfaction(
                registerStaffed: false,
                cleanerStaffed: true,
                warnedNoEmployee: false,
                new[] { 100f }));
    }

    [Fact]
    public void Chain_gym_open_cleaner_G3_no_stuck_pause()
    {
        // Chain: gym open → cleaner → G3 → no stuck pause
        var api = GameApi.Live();
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        Assert.Equal(BusinessTypes.Gym, pick.BusinessType);

        var template = SchedulePolicy.ForBusiness(pick.BusinessType, 1, gymStaffed: false);
        Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, template.Archetype);
        Assert.Equal(0, template.OpenHour);
        Assert.Equal(24, template.CloseHour);
        Assert.Empty(template.StationShifts);
        Assert.NotNull(template.CleanerShift);

        var shifts = new[]
        {
            new StaffShift("cleaner-1", "clean-item", StaffShift.Cleaner),
        };
        var sensed = StoreStaff.FromShifts(shifts, warnedNoEmployee: false);
        Assert.True(sensed.CleanerStaffed);
        Assert.False(sensed.RegisterStaffed);

        var stationRequired = template.StationShifts.Count > 0;
        var sat = StoreStaff.Satisfaction(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            warnedNoEmployee: true,
            new[] { 80f },
            pick.BusinessType,
            stationRequired);
        Assert.True(sat >= StoreHealthGate.SatisfactionFloor);

        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: sensed.RegisterStaffed,
            cleanerStaffed: sensed.CleanerStaffed,
            satisfaction: sat,
            stationRequired: stationRequired,
            place: "ba:street_thirdstreet 35"));

        Assert.True(health.Staffed);
        Assert.True(health.Ready);
        Assert.Equal("", Stall.FailedGate(health));
        Assert.False(StoreHeal.Decide(health).Chosen);
        Assert.True(StoreHealthGate.ExpansionAllowed(new[] { health }));

        var stall = Stall.Decide(health, Stall.StuckDays, new[] { "restaff" });
        Assert.False(stall.Chosen);
        Assert.False(stall.Pause);
        Assert.DoesNotContain("gate=g3", Stall.PauseLine(health.Place, stall.Gate));
    }

    [Fact]
    public void Chain_live_unstaffed_gym_warning_cleaner_G3_ready()
    {
        // Missing chain: gym open → cleaner hire → empty-trainer warning → G3 → Ready
        // Harvest: 1.24.3.28 47 3rd Street, cleaners=1, g3=false, day-7 stuck gate=g3.
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        var stationRequired = StoreHealth.StationRequired(
            BusinessTypes.Gym,
            template.OpenHour,
            template.CloseHour);
        Assert.False(stationRequired);

        var shifts = new[]
        {
            new StaffShift("cleaner-1", "clean-item", StaffShift.Cleaner),
        };
        var sensed = StoreStaff.FromShifts(shifts, warnedNoEmployee: true);
        Assert.True(sensed.CleanerStaffed);

        var sat = StoreStaff.Satisfaction(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            warnedNoEmployee: true,
            new[] { 80f },
            BusinessTypes.Gym,
            stationRequired);
        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: sensed.RegisterStaffed,
            cleanerStaffed: sensed.CleanerStaffed,
            satisfaction: sat,
            stationRequired: stationRequired,
            place: "ba:street_thirdstreet 47"));

        Assert.True(health.Staffed);
        Assert.True(health.Ready);
        Assert.Equal("", Stall.FailedGate(health));
        Assert.False(Stall.Decide(health, Stall.StuckDays, new[] { "restaff" }).Pause);
    }

    [Fact]
    public void Chain_staffed_gym_without_specialists_still_stalls_on_G3()
    {
        // Missing chain: gym open → staffed hours → cleaner only → G3 false → stuck pause
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 2, gymStaffed: true);
        Assert.Equal(6, template.OpenHour);
        Assert.Equal(20, template.CloseHour);
        Assert.Equal(2, template.StationShifts.Count);

        var shifts = new[]
        {
            new StaffShift("cleaner-1", "clean-item", StaffShift.Cleaner),
        };
        var sensed = StoreStaff.FromShifts(shifts, warnedNoEmployee: false);
        Assert.True(sensed.CleanerStaffed);
        Assert.False(sensed.RegisterStaffed);

        var stationRequired = template.StationShifts.Count > 0;
        var sat = StoreStaff.Satisfaction(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            warnedNoEmployee: false,
            new[] { 80f },
            BusinessTypes.Gym,
            stationRequired);

        var health = StoreHealth.Assess(GymFacts(
            registerStaffed: sensed.RegisterStaffed,
            cleanerStaffed: sensed.CleanerStaffed,
            satisfaction: sat,
            stationRequired: stationRequired,
            place: "ba:street_thirdstreet 35"));

        Assert.False(health.Staffed);
        Assert.False(health.Ready);
        Assert.Equal("g3", Stall.FailedGate(health));
        Assert.Equal("restaff", StoreHeal.Decide(health).Action);

        var stall = Stall.Decide(health, Stall.StuckDays, new[] { "restaff" });
        Assert.True(stall.Chosen);
        Assert.True(stall.Pause);
        Assert.Equal("g3", stall.Gate);
        var line = Stall.PauseLine(health.Place, stall.Gate);
        Assert.Contains("reason=stuck", line);
        Assert.Contains("gate=g3", line);
        Assert.Contains("place=" + health.Place, line);
    }

    [Fact]
    public void Unstaffed_gym_stays_closed_until_the_cleaner_shift_has_an_employee()
    {
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, template.Archetype);
        Assert.False(SchedulePolicy.AcceptsCustomers(template, cleanerOnShift: false));
        Assert.True(SchedulePolicy.AcceptsCustomers(template, cleanerOnShift: true));
    }

    [Fact]
    public void Gift_shop_and_a_trainer_gym_still_open_without_the_unstaffed_hold()
    {
        var gift = SchedulePolicy.ForBusiness(BusinessTypes.GiftShop, 1);
        Assert.NotEqual(ScheduleArchetype.UnstaffedAlwaysOpen, gift.Archetype);
        Assert.True(SchedulePolicy.AcceptsCustomers(gift, cleanerOnShift: false));

        var trainers = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 2, gymStaffed: true);
        Assert.Equal(ScheduleArchetype.TwoShiftExtended, trainers.Archetype);
        Assert.True(SchedulePolicy.AcceptsCustomers(trainers, cleanerOnShift: false));
    }

    [Fact]
    public void Closed_unstaffed_gym_keeps_g4_false_when_yesterday_still_has_sales()
    {
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        var held = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: false,
            satisfaction: 80f,
            stationRequired: false,
            place: "ba:street_seventhavenue 22",
            temporarilyClosed: !SchedulePolicy.AcceptsCustomers(template, false),
            customers: 264,
            revenue: 8205m));
        var line = StoreHealth.Line(held);
        Assert.Contains("g3=false", line);
        Assert.Contains("g4=false", line);
        Assert.False(held.Selling);
        Assert.Equal("g1", Stall.FailedGate(held));
    }

    [Fact]
    public void Chain_store2_rented_ops_g3_staffed_ready()
    {
        // Chain: store2 rented → ops step → g3 staffed → ready
        var starter = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: true,
            satisfaction: 80f,
            stationRequired: false,
            place: "ba:street_thirdstreet 41"));
        Assert.True(starter.Ready);

        var seventh = new SiteCandidate(
            "ba:street_seventhavenue",
            22,
            familyOnStreet: 0,
            traffic: 40m,
            dailyRent: 30m,
            cost: 2000m);
        var rented = Where.DecideLaterStore(
            new[] { seventh },
            new[] { true },
            cash: 20000m,
            reserve: 0m);
        Assert.True(rented.Chosen);
        Assert.Equal("ba:street_seventhavenue", rented.Street);
        Assert.Equal(22, rented.Number);

        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, template.Archetype);
        Assert.False(SchedulePolicy.AcceptsCustomers(template, cleanerOnShift: false));

        var place = rented.Street + " 22";
        var waiting = FitOut.Decide(
            new[] { starter },
            place,
            FitOut.Progress(BusinessTypes.Gym, true, false, false, false, false));
        Assert.True(waiting.Chosen);
        Assert.Equal("ops", waiting.Step);
        var fitLine = FitOut.Line(waiting, 6);
        Assert.Contains("step=ops", fitLine);
        Assert.Contains("chosen=true", fitLine);

        var held = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: false,
            satisfaction: 80f,
            stationRequired: false,
            place: place,
            temporarilyClosed: !SchedulePolicy.AcceptsCustomers(template, false),
            customers: 0,
            revenue: 0m));
        Assert.False(held.Open);
        Assert.False(held.Staffed);
        Assert.False(held.Selling);
        Assert.Equal("g1", Stall.FailedGate(held));

        var shifts = new[]
        {
            new StaffShift("cleaner-2", "clean-item", StaffShift.Cleaner),
        };
        var sensed = StoreStaff.FromShifts(shifts, warnedNoEmployee: true);
        Assert.True(sensed.CleanerStaffed);
        Assert.True(SchedulePolicy.AcceptsCustomers(template, sensed.CleanerStaffed));
        var sat = StoreStaff.Satisfaction(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            warnedNoEmployee: true,
            new[] { 80f },
            BusinessTypes.Gym,
            stationRequired: false);
        var open = StoreHealth.Assess(GymFacts(
            registerStaffed: sensed.RegisterStaffed,
            cleanerStaffed: sensed.CleanerStaffed,
            satisfaction: sat,
            stationRequired: false,
            place: place,
            temporarilyClosed: !SchedulePolicy.AcceptsCustomers(template, sensed.CleanerStaffed),
            customers: 264,
            revenue: 8205m));
        Assert.True(open.Staffed);
        Assert.True(open.Selling);
        Assert.True(open.Ready);
        Assert.Equal("", Stall.FailedGate(open));
        var healthLine = StoreHealth.Line(open);
        Assert.Contains("g3=true", healthLine);
        Assert.Contains("ready=true", healthLine);
    }

    [Fact]
    public void Chain_store2_ops_repeats_while_closed_so_it_does_not_sell_unstaffed()
    {
        // Missing chain: store2 rented → ops step repeats → g4=false → cleaner → g3=true
        // Winner while the cleaner shift is empty: g4=false (the store is closed, not selling).
        var starter = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: true,
            satisfaction: 80f,
            stationRequired: false,
            place: "ba:street_thirdstreet 41"));
        var place = "ba:street_seventhavenue 22";
        var template = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
        var bare = FitOut.Progress(BusinessTypes.Gym, true, false, false, false, false);
        var day6 = FitOut.Decide(new[] { starter }, place, bare);
        var day7 = FitOut.Decide(new[] { starter }, place, bare);
        Assert.Equal("ops", day6.Step);
        Assert.Equal("ops", day7.Step);
        Assert.Contains("step=ops", FitOut.Line(day7, 7));

        var held = StoreHealth.Assess(GymFacts(
            registerStaffed: false,
            cleanerStaffed: false,
            satisfaction: 80f,
            stationRequired: false,
            place: place,
            temporarilyClosed: !SchedulePolicy.AcceptsCustomers(template, false),
            customers: 0,
            revenue: 0m));
        var heldLine = StoreHealth.Line(held);
        Assert.Contains("g3=false", heldLine);
        Assert.Contains("g4=false", heldLine);
        Assert.Equal("g1", Stall.FailedGate(held));

        var sensed = StoreStaff.FromShifts(
            new[] { new StaffShift("cleaner-2", "clean-item", StaffShift.Cleaner) },
            warnedNoEmployee: true);
        var sat = StoreStaff.Satisfaction(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            warnedNoEmployee: true,
            new[] { 80f },
            BusinessTypes.Gym,
            false);
        var staffed = StoreHealth.Assess(GymFacts(
            sensed.RegisterStaffed,
            sensed.CleanerStaffed,
            sat,
            stationRequired: false,
            place: place,
            temporarilyClosed: !SchedulePolicy.AcceptsCustomers(template, sensed.CleanerStaffed),
            customers: 264,
            revenue: 8205m));
        Assert.True(staffed.Staffed);
        Assert.Contains("g3=true", StoreHealth.Line(staffed));
        Assert.True(staffed.Ready);
    }

    [Fact]
    public void Nocleaner_miss_counts_as_opening_ops_and_a_fixture_miss_does_not()
    {
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "nocleaner-ops-" + Guid.NewGuid().ToString("N")));
        try
        {
            var rent = new BuildingRent("ba:street_thirdstreet", 35, true, "");
            var pick = new StoreOpsPick(true, "Cleaner", "", false, "", "", "");
            var blocked = StoreOps.Miss(dir.FullName, pick, rent, 1, "noitems");
            Assert.Contains("reason=noitems", blocked);
            Assert.False(CeoLedger.TryOps(out _, out _, out _));

            CeoLedger.Clear();
            var missed = StoreOps.Miss(dir.FullName, pick, rent, 1, "nocleaner");
            Assert.Contains("reason=nocleaner", missed);
            Assert.True(CeoLedger.TryOps(out var street, out var number, out var skipped));
            Assert.Equal(rent.Street, street);
            Assert.Equal(rent.Number, number);
            Assert.False(skipped);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_closed_gym_nocleaner_releases_day1_skip_and_stays_shut()
    {
        // Chain: layout.loaded → ops.missed nocleaner → opening done → settle → skip allowed
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "nocleaner-skip-" + Guid.NewGuid().ToString("N")));
        try
        {
            var rent = new BuildingRent("ba:street_thirdstreet", 35, true, "rent");
            var chosen = Starter.Choose(
                Starter.StageOne(),
                alreadyOpen: false,
                GameApi.Live(),
                BusinessTypes.Gym);
            var loaded = Starter.Record(dir.FullName, chosen, rent, 1);
            Assert.Contains("layout.loaded ", loaded);
            Assert.True(CeoLedger.TryOpeningLayout(out var street, out var number, out var layoutSkipped));
            Assert.Equal(rent.Street, street);
            Assert.Equal(rent.Number, number);
            Assert.False(layoutSkipped);

            var hours = SchedulePolicy.ForBusiness(BusinessTypes.Gym, 1, gymStaffed: false);
            Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, hours.Archetype);
            Assert.False(SchedulePolicy.AcceptsCustomers(hours, cleanerOnShift: false));

            var missed = StoreOps.Miss(
                dir.FullName,
                new StoreOpsPick(true, "Cleaner", "", false, "", "", ""),
                rent,
                1,
                "nocleaner");
            Assert.Contains("reason=nocleaner", missed);
            Assert.True(CeoLedger.TryOps(out _, out _, out var opsSkipped));
            Assert.False(opsSkipped);

            var needsContract = TimeAdvance.NeedsContract(BusinessTypes.Gym);
            var opening = TimeAdvance.StarterOpeningDone(
                layout: true,
                ops: true,
                contract: false,
                needsContract);
            Assert.True(opening);
            Assert.Equal(
                "settle",
                TimeAdvance.Day1SkipHoldReason(true, true, false, settleFrames: 0, needsContract));

            var watch = new TimeAdvanceWatch();
            watch.NoteOpening(opening);
            for (var i = 0; i < TimeAdvance.OpeningSettleFrames; i++)
            {
                watch.NoteOpening(opening);
            }

            var settled = TimeAdvance.OpeningSettled(opening, watch.OpeningSettleFrames);
            Assert.True(settled);
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, opening, settled));
            Assert.False(SchedulePolicy.AcceptsCustomers(hours, cleanerOnShift: false));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    private static StoreFacts GymFacts(
        bool registerStaffed,
        bool cleanerStaffed,
        float satisfaction,
        bool stationRequired,
        string place = "ba:street_thirdstreet 35",
        bool temporarilyClosed = false,
        int customers = 191,
        decimal revenue = 4660.4m)
    {
        return new StoreFacts(
            place,
            temporarilyClosed,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed,
            cleanerStaffed,
            satisfaction,
            scheduledOpen: true,
            customers,
            revenue,
            recentOpenDayProfits: new[] { 4591.714m, 4701.178m, 4773.748m },
            businessType: BusinessTypes.Gym,
            completeWorkstations: Modes.GymDesks,
            stationRequired: stationRequired);
    }

    private static IReadOnlyDictionary<string, int> GiftCargo()
    {
        return new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["ba:itemname_cheapgift"] = 50,
            ["ba:itemname_cheapflower"] = 50,
            ["ba:itemname_sodacan"] = 50,
            ["ba:itemname_paperbag"] = 50,
            ["ba:itemname_umbrella"] = 50,
        };
    }
}
