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
        // Harvest 1.24.3.21.2 live: 47 3rd Street hired a cleaner, hours stayed 0-24, g3 stayed false.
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
        // Harvest: 1.24.3.21.2 47 3rd Street, cleaners=1, g3=false, day-7 stuck gate=g3.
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

    private static StoreFacts GymFacts(
        bool registerStaffed,
        bool cleanerStaffed,
        float satisfaction,
        bool stationRequired,
        string place = "ba:street_thirdstreet 35")
    {
        return new StoreFacts(
            place,
            temporarilyClosed: false,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed,
            cleanerStaffed,
            satisfaction,
            scheduledOpen: true,
            dailyCustomers: 191,
            dailyRevenue: 4660.4m,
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
