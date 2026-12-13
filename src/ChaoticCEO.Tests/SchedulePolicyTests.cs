using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class SchedulePolicyTests
{
    private const string Gym = "ba:businesstype_gym";
    private const string Gift = "ba:businesstype_giftshop";
    private const string Law = "ba:businesstype_lawfirm";

    [Fact]
    public void Office_closes_weekends_and_fits_single_full_time()
    {
        var law = SchedulePolicy.ForBusiness(Law, 1);
        var trimmed = SchedulePolicy.ForBusiness(Law, 2, forceNoOvertimeOffice: true);
        var web = SchedulePolicy.ForBusiness("ba:businesstype_webdevelopmentagency", 1);
        var travel = SchedulePolicy.ForBusiness("ba:businesstype_travelagency", 3);

        Assert.Equal(ScheduleArchetype.WeekdayOffice, law.Archetype);
        Assert.Equal(SchedulePolicy.MonToFriMask, law.OpenDayMask);
        Assert.Equal(8, law.OpenHour);
        Assert.Equal(17, law.CloseHour);
        Assert.Equal(45, Assert.Single(law.StationShifts).WeeklyHours);
        Assert.False(law.IsDayOpen(5));
        Assert.False(law.IsDayOpen(6));
        Assert.Equal(16, trimmed.CloseHour);
        Assert.Equal(40, Assert.Single(trimmed.StationShifts).WeeklyHours);
        Assert.Equal(ScheduleArchetype.WeekdayOffice, web.Archetype);
        Assert.Equal(45, Assert.Single(travel.StationShifts).WeeklyHours);
    }

    [Fact]
    public void Stage1_retail_preserves_mon_sat_8_to_16_baseline()
    {
        var gift = SchedulePolicy.ForBusiness(Gift, 1);
        var florist = SchedulePolicy.ForBusiness("ba:businesstype_florist", 1);
        var food = SchedulePolicy.ForBusiness("ba:businesstype_fastfoodrestaurant", 1);
        var coffee = SchedulePolicy.ForBusiness("ba:businesstype_coffeeshop", 1);

        Assert.Equal(ScheduleArchetype.OneShiftRetail, gift.Archetype);
        Assert.Equal(8, gift.OpenHour);
        Assert.Equal(16, gift.CloseHour);
        Assert.Equal(SchedulePolicy.MonToSatMask, gift.OpenDayMask);
        Assert.Equal(48, Assert.Single(gift.StationShifts).WeeklyHours);
        Assert.Equal(48, Assert.Single(florist.StationShifts).WeeklyHours);
        Assert.Equal(48, Assert.Single(food.StationShifts).WeeklyHours);
        Assert.Equal(6, coffee.OpenHour);
        Assert.Equal(14, coffee.CloseHour);
        Assert.Equal(48, Assert.Single(coffee.StationShifts).WeeklyHours);
    }

    [Fact]
    public void Stage2_retail_uses_14_hour_golden_ratio_two_back_to_back_49_hour_shifts()
    {
        var coffee = SchedulePolicy.ForBusiness("ba:businesstype_coffeeshop", 2);
        var food = SchedulePolicy.ForBusiness("ba:businesstype_fastfoodrestaurant", 2);
        var liquor = SchedulePolicy.ForBusiness("ba:businesstype_liquorstore", 2);
        var gift = SchedulePolicy.ForBusiness(Gift, 2);

        Assert.Equal(6, coffee.OpenHour);
        Assert.Equal(20, coffee.CloseHour);
        Assert.Equal(7, food.OpenHour);
        Assert.Equal(21, food.CloseHour);
        Assert.Equal(9, liquor.OpenHour);
        Assert.Equal(23, liquor.CloseHour);
        Assert.Equal(8, gift.OpenHour);
        Assert.Equal(22, gift.CloseHour);
        foreach (var store in new[] { coffee, food, liquor, gift })
        {
            Assert.Equal(ScheduleArchetype.TwoShiftExtended, store.Archetype);
            Assert.Equal(SchedulePolicy.GoldenDailyHours, store.CloseHour - store.OpenHour);
            Assert.Equal(2, store.StationShifts.Count);
            Assert.Equal(store.StationShifts[0].EndHour, store.StationShifts[1].StartHour);
            Assert.Equal(49, store.StationShifts[0].WeeklyHours);
            Assert.Equal(49, store.StationShifts[1].WeeklyHours);
            Assert.True(SchedulePolicy.LegalShift(store.StationShifts[0].StartHour, store.StationShifts[0].EndHour));
        }
    }

    [Fact]
    public void Gym_unstaffed_is_24x7_staffed_is_14_hour_golden_ratio()
    {
        var unstaffed = SchedulePolicy.ForBusiness(Gym, 1, gymStaffed: false);
        var staffed = SchedulePolicy.ForBusiness(Gym, 2, gymStaffed: true);

        Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, unstaffed.Archetype);
        Assert.Equal(0, unstaffed.OpenHour);
        Assert.Equal(24, unstaffed.CloseHour);
        Assert.Equal(SchedulePolicy.AllDaysMask, unstaffed.OpenDayMask);
        Assert.Empty(unstaffed.StationShifts);
        Assert.Equal(6, unstaffed.CleanerShift?.DailyHours);
        Assert.Equal(ScheduleArchetype.TwoShiftExtended, staffed.Archetype);
        Assert.Equal(6, staffed.OpenHour);
        Assert.Equal(20, staffed.CloseHour);
        Assert.Equal(2, staffed.StationShifts.Count);
        Assert.Equal(49, staffed.StationShifts[0].WeeklyHours);
        Assert.NotEqual(5, staffed.OpenHour);
        Assert.NotEqual(24, staffed.CloseHour);
    }

    [Fact]
    public void Staffed_gym_14h_is_two_49h_blocks_never_three_8h()
    {
        var staffed = SchedulePolicy.ForBusiness(Gym, 2, gymStaffed: true);
        var parts = SchedulePolicy.Partition(staffed.OpenHour, staffed.CloseHour, staffed.OpenDayMask);

        Assert.Equal(6, staffed.OpenHour);
        Assert.Equal(20, staffed.CloseHour);
        Assert.Equal(2, parts.Count);
        Assert.Equal(6, parts[0].StartHour);
        Assert.Equal(13, parts[0].EndHour);
        Assert.Equal(13, parts[1].StartHour);
        Assert.Equal(20, parts[1].EndHour);
        Assert.Equal(7, parts[0].DailyHours);
        Assert.Equal(7, parts[1].DailyHours);
        Assert.Equal(49, parts[0].WeeklyHours);
        Assert.Equal(49, parts[1].WeeklyHours);
        Assert.NotEqual(3, parts.Count);
        Assert.NotEqual(8, parts[0].DailyHours);
        foreach (var part in parts)
        {
            Assert.True(part.WeeklyHours <= SchedulePolicy.FtHireMax);
        }
    }

    [Fact]
    public void Partition_refuses_8h_cutter_on_19h_or_24h_staffed_windows()
    {
        var overnight = SchedulePolicy.Partition(5, 24, SchedulePolicy.AllDaysMask);
        var always = SchedulePolicy.Partition(0, 24, SchedulePolicy.AllDaysMask);
        var leftover = SchedulePolicy.Partition(6, 22, SchedulePolicy.AllDaysMask);

        Assert.Empty(overnight);
        Assert.Empty(always);
        Assert.Empty(leftover);
    }

    [Fact]
    public void Chain_open_hours_partition_then_weekly_hours()
    {
        // Chain: open hours → partition → weekly hours
        var staffed = SchedulePolicy.ForBusiness(Gym, 2, gymStaffed: true);
        var parts = SchedulePolicy.Partition(staffed.OpenHour, staffed.CloseHour, staffed.OpenDayMask);
        var gift = SchedulePolicy.ForBusiness(Gift, 1);
        var giftParts = SchedulePolicy.Partition(gift.OpenHour, gift.CloseHour, gift.OpenDayMask);

        Assert.Equal(6, staffed.OpenHour);
        Assert.Equal(20, staffed.CloseHour);
        Assert.Equal(staffed.StationShifts.Count, parts.Count);
        Assert.Equal(staffed.StationShifts[0].StartHour, parts[0].StartHour);
        Assert.Equal(staffed.StationShifts[0].EndHour, parts[0].EndHour);
        Assert.Equal(49, parts[0].WeeklyHours);
        Assert.Equal(49, parts[1].WeeklyHours);
        Assert.Equal(8, gift.OpenHour);
        Assert.Equal(16, gift.CloseHour);
        Assert.Equal(48, Assert.Single(giftParts).WeeklyHours);
        Assert.True(giftParts[0].WeeklyHours <= SchedulePolicy.FtHireMax);
    }

    [Fact]
    public void Chain_open_hours_partition_weekly_hours_then_gym_seats()
    {
        // Chain: open hours → partition → weekly hours → gym seats
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var unstaffed = SchedulePolicy.ForBusiness(opened.Type, 1, gymStaffed: false);
        var staffed = SchedulePolicy.ForBusiness(opened.Type, 2, gymStaffed: true);
        var parts = SchedulePolicy.Partition(staffed.OpenHour, staffed.CloseHour, staffed.OpenDayMask);
        var seats = GymShifts.Staff(staffed);

        Assert.Equal(Gym, opened.Type);
        Assert.Empty(unstaffed.StationShifts);
        Assert.Empty(SchedulePolicy.Partition(unstaffed.OpenHour, unstaffed.CloseHour, unstaffed.OpenDayMask));
        Assert.Equal(2, parts.Count);
        Assert.Equal(3, seats.Count);
        foreach (var seat in seats.Where(item => item.Role == GymShifts.TrainerSkill))
        {
            Assert.Equal(7, seat.To - seat.From);
            Assert.True(GymShifts.Hours(seat, parts[0].OpenDaysCount) <= SchedulePolicy.FtHireMax);
            Assert.Equal(49, GymShifts.Hours(seat, parts[0].OpenDaysCount));
        }

        Assert.Equal(GymShifts.TrainerSkill, seats[0].Role);
        Assert.Equal(6, seats[0].From);
        Assert.Equal(13, seats[0].To);
        Assert.Equal(GymShifts.CleanerRole, seats[2].Role);
        Assert.Equal(10, seats[2].From);
        Assert.Equal(16, seats[2].To);
    }

    [Fact]
    public void Cleaner_shift_is_decoupled_from_14_hour_store_window()
    {
        var gift = SchedulePolicy.ForBusiness(Gift, 2);
        var gym = SchedulePolicy.ForBusiness(Gym, 2, gymStaffed: true);

        Assert.Equal(6, gift.CleanerShift?.DailyHours);
        Assert.True(gift.CleanerShift!.WeeklyHours <= 42);
        Assert.Equal(6, gym.CleanerShift?.DailyHours);
        Assert.True(gym.CleanerShift!.WeeklyHours <= 42);
        Assert.Equal(10, gym.CleanerShift.StartHour);
        Assert.Equal(16, gym.CleanerShift.EndHour);
        Assert.NotEqual(gym.StationShifts[0].StartHour, gym.CleanerShift.StartHour);
        Assert.NotEqual(gym.StationShifts[0].EndHour, gym.CleanerShift.EndHour);
        Assert.NotEqual(gift.CloseHour - gift.OpenHour, gift.CleanerShift.DailyHours);
    }

    [Fact]
    public void All_templates_satisfy_shift_integrity_bounds()
    {
        var types = new[]
        {
            Law,
            Gift,
            Gym,
            "ba:businesstype_cinema",
            "ba:businesstype_nightclub",
            "ba:businesstype_coffeeshop",
            "ba:businesstype_liquorstore",
        };
        foreach (var type in types)
        {
            foreach (var stage in new[] { 1, 2 })
            {
                var template = SchedulePolicy.ForBusiness(type, stage, gymStaffed: type == Gym && stage > 1);
                Assert.True(SchedulePolicy.LegalShift(template.OpenHour, template.CloseHour), type);
                foreach (var shift in template.StationShifts)
                {
                    Assert.True(SchedulePolicy.LegalShift(shift.StartHour, shift.EndHour), type);
                }

                if (template.CleanerShift != null)
                {
                    Assert.True(
                        SchedulePolicy.LegalShift(template.CleanerShift.StartHour, template.CleanerShift.EndHour),
                        type);
                }
            }
        }
    }

    [Fact]
    public void Can_mutate_schedule_blocks_midweek_staffed_changes()
    {
        Assert.True(SchedulePolicy.CanMutateSchedule(isInitialFitOut: true, staffedCount: 4, dayOfWeekZeroMon: 3));
        Assert.True(SchedulePolicy.CanMutateSchedule(isInitialFitOut: false, staffedCount: 0, dayOfWeekZeroMon: 4));
        Assert.True(SchedulePolicy.CanMutateSchedule(isInitialFitOut: false, staffedCount: 2, dayOfWeekZeroMon: 0));
        Assert.False(SchedulePolicy.CanMutateSchedule(isInitialFitOut: false, staffedCount: 2, dayOfWeekZeroMon: 1));
        Assert.False(SchedulePolicy.CanMutateSchedule(isInitialFitOut: false, staffedCount: 1, dayOfWeekZeroMon: 6));
    }

    [Fact]
    public void Chain_business_type_schedule_template_then_hours()
    {
        // Chain: business type → schedule template → hours
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var template = SchedulePolicy.ForBusiness(opened.Type, 1, gymStaffed: false);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live());
        var gift = SchedulePolicy.ForBusiness(Gift, 1);

        Assert.Equal(Gym, opened.Type);
        Assert.Equal(Gym, pick.BusinessType);
        Assert.Equal(template.OpenHour, pick.OpenFrom);
        Assert.Equal(template.CloseHour, pick.OpenTo);
        Assert.Equal(0, pick.OpenFrom);
        Assert.Equal(24, pick.OpenTo);
        Assert.Empty(template.StationShifts);
        Assert.Equal(8, gift.OpenHour);
        Assert.Equal(16, gift.CloseHour);
        Assert.Equal("GymWholesalers", pick.Layout);
    }

    [Fact]
    public void Chain_business_type_schedule_template_hours_then_layout_stamp()
    {
        // Chain: business type → schedule template → hours → layout stamp
        using var dir = new TempLog();
        var api = GameApi.Live();
        var template = SchedulePolicy.ForBusiness(Gym, 1, gymStaffed: false);
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var rented = Rent.Record(dir.Path, rent, 1);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        var stamped = Starter.Stamp(dir.Path, pick, rent, 1);
        var applied = SchedulePolicy.Record(dir.Path, pick, rent, 1, template);

        Assert.Contains("building.rented ", rented);
        Assert.Equal(0, template.OpenHour);
        Assert.Equal(24, template.CloseHour);
        Assert.Equal(pick.OpenFrom, template.OpenHour);
        Assert.Equal(pick.OpenTo, template.CloseHour);
        Assert.Contains("open=0-24", stamped);
        Assert.Contains("schedule.applied ", applied);
        Assert.Contains("archetype=UnstaffedAlwaysOpen", applied);
        Assert.Contains("hours=0-24", applied);
        Assert.Contains("shifts=0", applied);
        Assert.DoesNotContain("open=5-24", stamped);
        Assert.DoesNotContain("open=6-22", stamped);
        Assert.Equal(applied, SchedulePolicy.Record(dir.Path, pick, rent, 1, template));
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-schedule-policy").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
