using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GymShiftTests
{
    [Fact]
    public void Gym_open_hours_split_into_two_seven_hour_golden_shifts()
    {
        var gym = GymShifts.Split(6, 20);
        var gift = GymShifts.Split(8, 16);

        Assert.Equal(2, gym.Count);
        Assert.Equal(6, gym[0].From);
        Assert.Equal(13, gym[0].To);
        Assert.Equal(13, gym[1].From);
        Assert.Equal(20, gym[1].To);
        Assert.Equal(7, gym[0].To - gym[0].From);
        Assert.Equal(7, gym[1].To - gym[1].From);
        var giftWindow = Assert.Single(gift);
        Assert.Equal(8, giftWindow.From);
        Assert.Equal(16, giftWindow.To);
        Assert.Empty(GymShifts.Split(0, 24));
        Assert.Empty(GymShifts.Split(5, 24));
        Assert.Empty(GymShifts.Split(6, 22));
    }

    [Fact]
    public void Staffed_gym_cleaner_is_one_6h_midday_not_two_7h_station_copies()
    {
        var staffed = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
        var seats = GymShifts.Staff(staffed);
        var cleaners = seats.Where(seat => seat.Role == GymShifts.CleanerRole).ToList();
        var trainers = seats.Where(seat => seat.Role == GymShifts.TrainerSkill).ToList();

        Assert.Equal(6, staffed.OpenHour);
        Assert.Equal(20, staffed.CloseHour);
        Assert.Equal(2, trainers.Count);
        Assert.Equal(6, trainers[0].From);
        Assert.Equal(13, trainers[0].To);
        Assert.Equal(13, trainers[1].From);
        Assert.Equal(20, trainers[1].To);
        var cleaner = Assert.Single(cleaners);
        Assert.Equal(10, cleaner.From);
        Assert.Equal(16, cleaner.To);
        Assert.Equal(6, cleaner.To - cleaner.From);
        Assert.NotEqual(7, cleaner.To - cleaner.From);
        Assert.DoesNotContain(cleaners, seat => seat.From == 6 && seat.To == 13);
        Assert.DoesNotContain(cleaners, seat => seat.From == 13 && seat.To == 20);
        Assert.Equal(36, GymShifts.Hours(cleaner, staffed.CleanerShift!.OpenDaysCount));
        Assert.True(GymShifts.Hours(cleaner, staffed.CleanerShift.OpenDaysCount) <= SchedulePolicy.FtHireMax);
    }

    [Fact]
    public void Gym_shift_pair_names_a_cleaner_and_a_trainer()
    {
        var staffed = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
        var seats = GymShifts.Staff(staffed);

        Assert.Equal(3, seats.Count);
        Assert.Equal(6, seats[0].From);
        Assert.Equal(13, seats[0].To);
        Assert.Equal("ba:skill_gymtrainer", seats[0].Role);
        Assert.Equal(13, seats[1].From);
        Assert.Equal(20, seats[1].To);
        Assert.Equal("ba:skill_gymtrainer", seats[1].Role);
        Assert.Equal(10, seats[2].From);
        Assert.Equal(16, seats[2].To);
        Assert.Equal("Cleaner", seats[2].Role);
    }

    [Fact]
    public void Chain_rent_gym_catalog_plans_the_shift_pair()
    {
        // Chain: rent → gym catalog → shifts
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gym-shifts-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var template = SchedulePolicy.ForBusiness(pick.BusinessType, 1, gymStaffed: false);
            var planned = GymShifts.Record(dir.FullName, rent, 1, GymShifts.Pair(template.StationShifts.Count == 0
                ? Array.Empty<GymWindow>()
                : GymShifts.Split(pick.OpenFrom, pick.OpenTo)));

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("GymWholesalers", pick.Layout);
            Assert.Equal(0, pick.OpenFrom);
            Assert.Equal(24, pick.OpenTo);
            Assert.Equal(ScheduleArchetype.UnstaffedAlwaysOpen, template.Archetype);
            Assert.Empty(template.StationShifts);
            Assert.Equal(6, template.CleanerShift?.DailyHours);
            Assert.Equal("", planned);
            Assert.DoesNotContain(
                LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)),
                line => line.StartsWith("shift.planned ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_staffed_gym_open_hours_partition_to_planned_49h_seats()
    {
        // Chain: open hours → partition → weekly hours → shift.planned
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gym-staffed-shifts-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var template = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
            var parts = SchedulePolicy.Partition(template.OpenHour, template.CloseHour, template.OpenDayMask);
            var seats = GymShifts.Staff(template);
            var planned = GymShifts.Record(dir.FullName, rent, 1, seats);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("building.rented ", rented);
            Assert.Equal(6, template.OpenHour);
            Assert.Equal(20, template.CloseHour);
            Assert.Equal(49, parts[0].WeeklyHours);
            Assert.Equal(49, parts[1].WeeklyHours);
            Assert.Contains("shift.planned ", planned);
            Assert.Contains("from=6 to=13 role=ba:skill_gymtrainer", planned);
            Assert.Contains("from=13 to=20 role=ba:skill_gymtrainer", planned);
            Assert.Contains("from=10 to=16 role=Cleaner", planned);
            Assert.DoesNotContain("from=6 to=13 role=Cleaner", planned);
            Assert.DoesNotContain("from=6 to=14", planned);
            Assert.DoesNotContain("from=14 to=22", planned);
            Assert.Equal(3, lines.Count(line => line.StartsWith("shift.planned ", StringComparison.Ordinal)));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Gym_split_never_cuts_eight_hour_blocks_on_a_14h_window()
    {
        var golden = GymShifts.Split(6, 20);
        var overnight = GymShifts.Split(5, 21);

        Assert.Equal(2, golden.Count);
        Assert.Equal(7, golden[0].To - golden[0].From);
        Assert.Equal(7, golden[1].To - golden[1].From);
        Assert.NotEqual(8, golden[0].To - golden[0].From);
        Assert.Empty(overnight);
        Assert.Empty(GymShifts.Split(6, 23));
        Assert.Empty(GymShifts.Split(22, 6));
    }

    [Fact]
    public void Chain_rent_gift_catalog_keeps_one_cleaner_shift()
    {
        // Chain: rent → gift catalog → one shift
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gift-shift-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 26, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var windows = GymShifts.Split(pick.OpenFrom, pick.OpenTo);
            var seats = GymShifts.Pair(windows);
            var planned = GymShifts.Record(dir.FullName, rent, 1, seats);

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_giftshop", pick.BusinessType);
            var window = Assert.Single(windows);
            Assert.Equal(pick.OpenFrom, window.From);
            Assert.Equal(pick.OpenTo, window.To);
            Assert.Equal("Cleaner", seats[0].Role);
            Assert.Equal("", planned);
            Assert.DoesNotContain(
                LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)),
                line => line.StartsWith("shift.planned ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Gym_one_person_takes_one_window()
    {
        var staffed = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
        var windows = GymShifts.From(staffed.StationShifts);
        var seats = GymShifts.Staff(staffed);
        var first = Assert.Single(GymShifts.Assign(windows, null));
        var second = Assert.Single(GymShifts.Assign(windows, windows[1]));
        var gift = Assert.Single(GymShifts.Assign(GymShifts.Split(8, 16), null));
        var cleaner = Assert.Single(seats, seat => seat.Role == GymShifts.CleanerRole);

        Assert.Equal(3, GymShifts.People(seats));
        Assert.Equal(6, first.From);
        Assert.Equal(13, first.To);
        Assert.Equal(49, GymShifts.Hours(new GymSeat(first.From, first.To, GymShifts.TrainerSkill), 7));
        Assert.Equal(13, second.From);
        Assert.Equal(20, second.To);
        Assert.Equal(49, GymShifts.Hours(new GymSeat(second.From, second.To, GymShifts.TrainerSkill), 7));
        Assert.Equal(98, GymShifts.Hours(new GymSeat(6, 20, GymShifts.CleanerRole), 7));
        Assert.Equal(36, GymShifts.Hours(cleaner, staffed.CleanerShift!.OpenDaysCount));
        Assert.Equal(8, gift.From);
        Assert.Equal(16, gift.To);
        foreach (var seat in seats.Where(item => item.Role == GymShifts.TrainerSkill))
        {
            Assert.Equal(49, GymShifts.Hours(seat, 7));
            Assert.True(GymShifts.Hours(seat, 7) <= SchedulePolicy.FtHireMax);
        }
    }

    [Fact]
    public void Chain_gym_staffed_cleaner_shift_then_headcount()
    {
        // Chain: gym staffed → cleaner shift → headcount
        var staffed = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
        var seats = GymShifts.Staff(staffed);
        var roster = new List<HeadcountSeat>();
        foreach (var seat in seats)
        {
            if (seat.Role != GymShifts.CleanerRole)
            {
                continue;
            }

            var window = new GymWindow(seat.From, seat.To);
            roster.Add(new HeadcountSeat(
                GymShifts.Label(window),
                Cleaner.Skill,
                0m,
                true,
                "ba:street_seventhavenue 20",
                GymShifts.Label(window)));
        }

        var cleaner = Headcount.Cleaner(Headcount.Cashier(1, roster), roster);
        var stationHours = staffed.StationShifts.Sum(shift => shift.DailyHours);

        Assert.Equal(ScheduleArchetype.TwoShiftExtended, staffed.Archetype);
        Assert.NotNull(staffed.CleanerShift);
        Assert.Equal(10, staffed.CleanerShift!.StartHour);
        Assert.Equal(16, staffed.CleanerShift.EndHour);
        Assert.NotEqual(stationHours, staffed.CleanerShift.DailyHours);
        Assert.Equal(1, cleaner.Count);
        Assert.Empty(cleaner.Drop);
        Assert.Equal("10-16", cleaner.Keep);
        Assert.Equal(36, GymShifts.Hours(
            new GymSeat(staffed.CleanerShift.StartHour, staffed.CleanerShift.EndHour, GymShifts.CleanerRole),
            staffed.CleanerShift.OpenDaysCount));
    }

    [Fact]
    public void Chain_gym_staffed_cleaner_shift_headcount_then_shift_planned()
    {
        // Chain: gym staffed → cleaner shift → headcount → shift.planned
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gym-cleaner-staff-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 20, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var staffed = SchedulePolicy.ForBusiness("ba:businesstype_gym", 2, gymStaffed: true);
            var seats = GymShifts.Staff(staffed);
            var roster = new List<HeadcountSeat>();
            foreach (var seat in seats.Where(item => item.Role == GymShifts.CleanerRole))
            {
                var window = new GymWindow(seat.From, seat.To);
                roster.Add(new HeadcountSeat(
                    GymShifts.Label(window),
                    Cleaner.Skill,
                    0m,
                    true,
                    "ba:street_seventhavenue 20",
                    GymShifts.Label(window)));
            }

            var cleaner = Headcount.Cleaner(Headcount.Cashier(1, roster), roster);
            var held = Headcount.Record(dir.FullName, Headcount.Cashier(1, roster), cleaner);
            var planned = GymShifts.Record(dir.FullName, rent, 1, seats);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));
            var cleanerPlans = lines.Where(line =>
                line.StartsWith("shift.planned ", StringComparison.Ordinal)
                && line.Contains(" role=Cleaner", StringComparison.Ordinal)).ToList();
            var trainerPlans = lines.Where(line =>
                line.StartsWith("shift.planned ", StringComparison.Ordinal)
                && line.Contains(" role=" + GymShifts.TrainerSkill, StringComparison.Ordinal)).ToList();

            Assert.Contains("building.rented ", rented);
            Assert.Equal(1, cleaner.Count);
            Assert.Contains("cleaners=1", held);
            Assert.Contains("shift.planned ", planned);
            Assert.Single(cleanerPlans);
            Assert.Contains("from=10 to=16 role=Cleaner", planned);
            Assert.DoesNotContain("from=6 to=13 role=Cleaner", planned);
            Assert.DoesNotContain("from=13 to=20 role=Cleaner", planned);
            Assert.Equal(2, trainerPlans.Count);
            Assert.Contains("from=6 to=13 role=" + GymShifts.TrainerSkill, planned);
            Assert.Contains("from=13 to=20 role=" + GymShifts.TrainerSkill, planned);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_gym_shifts_keep_one_cleaner_per_window()
    {
        // Chain: rent → gym catalog → shifts → one cleaner per window
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gym-people-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 20, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var template = SchedulePolicy.ForBusiness(pick.BusinessType, 1, gymStaffed: false);
            var roster = new List<HeadcountSeat>();
            if (template.CleanerShift != null)
            {
                var window = new GymWindow(template.CleanerShift.StartHour, template.CleanerShift.EndHour);
                roster.Add(new HeadcountSeat(
                    GymShifts.Label(window),
                    Cleaner.Skill,
                    0m,
                    true,
                    "ba:street_seventhavenue 20",
                    GymShifts.Label(window)));
            }

            var cleaner = Headcount.Cleaner(Headcount.Cashier(1, roster), roster);

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Empty(template.StationShifts);
            Assert.Equal(1, cleaner.Count);
            Assert.Empty(cleaner.Drop);
            Assert.Equal(36, GymShifts.Hours(
                new GymSeat(template.CleanerShift!.StartHour, template.CleanerShift.EndHour, GymShifts.CleanerRole),
                6));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
