using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GymShiftTests
{
    [Fact]
    public void Gym_open_hours_split_into_two_eight_hour_shifts()
    {
        var gym = GymShifts.Split(6, 22);
        var gift = GymShifts.Split(8, 16);

        Assert.Equal(2, gym.Count);
        Assert.Equal(6, gym[0].From);
        Assert.Equal(14, gym[0].To);
        Assert.Equal(14, gym[1].From);
        Assert.Equal(22, gym[1].To);
        var giftWindow = Assert.Single(gift);
        Assert.Equal(8, giftWindow.From);
        Assert.Equal(16, giftWindow.To);
    }

    [Fact]
    public void Gym_shift_pair_names_a_cleaner_and_a_trainer()
    {
        var seats = GymShifts.Pair(GymShifts.Split(6, 22));

        Assert.Equal(4, seats.Count);
        Assert.Equal(6, seats[0].From);
        Assert.Equal(14, seats[0].To);
        Assert.Equal("Cleaner", seats[0].Role);
        Assert.Equal(6, seats[1].From);
        Assert.Equal(14, seats[1].To);
        Assert.Equal("ba:skill_gymtrainer", seats[1].Role);
        Assert.Equal(14, seats[2].From);
        Assert.Equal(22, seats[2].To);
        Assert.Equal("Cleaner", seats[2].Role);
        Assert.Equal(14, seats[3].From);
        Assert.Equal(22, seats[3].To);
        Assert.Equal("ba:skill_gymtrainer", seats[3].Role);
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
            var windows = GymShifts.Split(pick.OpenFrom, pick.OpenTo);
            var seats = GymShifts.Pair(windows);
            var planned = GymShifts.Record(dir.FullName, rent, 1, seats);

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("GymWholesalers", pick.Layout);
            Assert.Equal(2, windows.Count);
            Assert.Equal(pick.OpenFrom, windows[0].From);
            Assert.Equal(windows[0].To, windows[1].From);
            Assert.Equal(pick.OpenTo, windows[1].To);
            Assert.Equal(4, seats.Count);
            Assert.Contains("role=Cleaner", planned);
            Assert.Contains("role=ba:skill_gymtrainer", planned);
            Assert.Contains("from=" + windows[0].From.ToString(System.Globalization.CultureInfo.InvariantCulture), planned);
            Assert.Contains("to=" + windows[1].To.ToString(System.Globalization.CultureInfo.InvariantCulture), planned);
            Assert.Equal(planned, GymShifts.Record(dir.FullName, rent, 1, seats));
            Assert.Equal(4, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("shift.planned ", StringComparison.Ordinal)));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Gym_split_cuts_eight_hour_blocks_from_the_open_start()
    {
        var windows = GymShifts.Split(5, 21);
        var leftover = GymShifts.Split(6, 23);

        Assert.Equal(2, windows.Count);
        Assert.Equal(5, windows[0].From);
        Assert.Equal(13, windows[0].To);
        Assert.Equal(13, windows[1].From);
        Assert.Equal(21, windows[1].To);
        Assert.Equal(3, leftover.Count);
        Assert.Equal(22, leftover[2].From);
        Assert.Equal(23, leftover[2].To);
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
                File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)),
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
        var windows = GymShifts.Split(6, 22);
        var seats = GymShifts.Pair(windows);
        var first = Assert.Single(GymShifts.Assign(windows, null));
        var second = Assert.Single(GymShifts.Assign(windows, windows[1]));
        var gift = Assert.Single(GymShifts.Assign(GymShifts.Split(8, 16), null));

        Assert.Equal(4, GymShifts.People(seats));
        Assert.Equal(6, first.From);
        Assert.Equal(14, first.To);
        Assert.Equal(48, GymShifts.Hours(new GymSeat(first.From, first.To, GymShifts.CleanerRole), 6));
        Assert.Equal(14, second.From);
        Assert.Equal(22, second.To);
        Assert.Equal(48, GymShifts.Hours(new GymSeat(second.From, second.To, GymShifts.TrainerSkill), 6));
        Assert.Equal(96, GymShifts.Hours(new GymSeat(6, 22, GymShifts.CleanerRole), 6));
        Assert.Equal(8, gift.From);
        Assert.Equal(16, gift.To);
        foreach (var seat in seats)
        {
            Assert.Equal(48, GymShifts.Hours(seat, 6));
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
            var windows = GymShifts.Split(pick.OpenFrom, pick.OpenTo);
            var seats = GymShifts.Pair(windows);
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

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal(4, GymShifts.People(seats));
            Assert.Equal(2, cleaner.Count);
            Assert.Empty(cleaner.Drop);
            foreach (var seat in seats)
            {
                Assert.Equal(48, GymShifts.Hours(seat, 6));
            }
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
