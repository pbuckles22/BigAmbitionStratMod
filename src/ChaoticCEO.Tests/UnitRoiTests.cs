using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class UnitRoiTests
{
    [Fact]
    public void UnitRoi_two_profitable_days_name_days_when_one_day_is_short()
    {
        // 120 and 80 are profitable. The middle day is short, so two profitable days do not unlock.
        // Winner: days.
        var seed = GymCover.Seed(26.16m);
        var pick = UnitRoi.Decide(
            open: true,
            stocked: true,
            staffed: true,
            selling: true,
            weeklyHours: SchedulePolicy.FtHireMax,
            cover: seed.Price,
            market: 26.16m,
            openDayProfits: new[] { 120m, -1m, 80m },
            hard: false);

        Assert.True(seed.Chosen);
        Assert.NotEqual(GymCover.LaborEight, seed.Price);
        Assert.False(pick.Unlock);
        Assert.Equal("days", pick.Reason);
    }

    [Fact]
    public void UnitRoi_hard_holds_at_two_profitable_days_and_unlocks_on_the_third()
    {
        // Winner on Hard with two profitable days: days. The third day is the one that unlocks.
        var seed = GymCover.Seed(26.16m);
        var two = UnitRoi.Decide(
            open: true,
            stocked: true,
            staffed: true,
            selling: true,
            weeklyHours: SchedulePolicy.FtHireMax,
            cover: seed.Price,
            market: 26.16m,
            openDayProfits: new[] { 120m, 80m },
            hard: true);
        var three = UnitRoi.Decide(
            open: true,
            stocked: true,
            staffed: true,
            selling: true,
            weeklyHours: SchedulePolicy.FtHireMax,
            cover: seed.Price,
            market: 26.16m,
            openDayProfits: new[] { 90m, 120m, 80m },
            hard: true);

        Assert.False(two.Unlock);
        Assert.Equal("days", two.Reason);
        Assert.True(three.Unlock);
        Assert.Equal("roi", three.Reason);
    }

    [Fact]
    public void UnitRoi_fifty_hours_holds_while_a_forty_nine_hour_week_stays_legal()
    {
        // Winner when the week is over 49h and the days are already profitable: hours.
        var seed = GymCover.Seed(26.16m);
        var week = new List<ShiftHours>();
        for (var day = 0; day < 7; day++)
        {
            week.Add(new ShiftHours("trainer", 8));
        }

        var over = UnitRoi.Decide(
            open: true,
            stocked: true,
            staffed: true,
            selling: true,
            weeklyHours: UnitRoi.BusiestWeek(week),
            cover: seed.Price,
            market: 26.16m,
            openDayProfits: new[] { 120m, 80m },
            hard: false);
        var legal = UnitRoi.Decide(
            open: true,
            stocked: true,
            staffed: true,
            selling: true,
            weeklyHours: SchedulePolicy.FtHireMax,
            cover: seed.Price,
            market: 26.16m,
            openDayProfits: new[] { 120m, 80m },
            hard: false);

        Assert.Equal(56, UnitRoi.BusiestWeek(week));
        Assert.False(over.Unlock);
        Assert.Equal("hours", over.Reason);
        Assert.True(legal.Unlock);
        Assert.Equal("roi", legal.Reason);
    }

    [Fact]
    public void Chain_ready_unit_roi_next_rent()
    {
        // Chain: ready → unit ROI → next rent
        // Winner when one day is short: days
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var shortStore = ReadyGym(new[] { 120m, -1m, 80m });
        Assert.True(shortStore.Open);
        Assert.True(shortStore.Stocked);
        Assert.True(shortStore.Staffed);
        Assert.True(shortStore.Selling);

        var heldRoi = UnitRoi.Decide(
            shortStore.Open,
            shortStore.Stocked,
            shortStore.Staffed,
            shortStore.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            shortStore.RecentOpenDayProfits,
            hard: false);
        Assert.Equal("days", heldRoi.Reason);
        Assert.False(heldRoi.Unlock);

        var sites = LaterSites();
        var held = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { shortStore },
            roiStores: new[]
            {
                new UnitRoiStore(shortStore, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            });
        Assert.NotEqual("where", held.Kind);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-roi-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = UnitRoi.Record(dir.FullName, heldRoi, 6, "ba:street_seventhavenue", 15);
            Assert.Equal(
                "roi.held version=" + LoadLog.Version
                    + " day=6 street=ba:street_seventhavenue number=15 reason=days",
                written);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }

        var proven = ReadyGym(new[] { 120m, 80m });
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.Equal("roi", unlocked.Reason);
        Assert.True(unlocked.Unlock);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            });
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_seventhavenue 30", rent.Detail);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_ready_unit_roi_next_rent_holds_the_eight_dollar_cover()
    {
        // Chain: ready → unit ROI → next rent
        // Winner when the cover is still $8 and a day is short: price
        WinRun.ClearPending();
        var shortStore = ReadyGym(new[] { 120m, -1m, 80m });
        Assert.True(shortStore.Open);
        Assert.True(shortStore.Stocked);
        Assert.True(shortStore.Staffed);
        Assert.True(shortStore.Selling);

        var heldRoi = UnitRoi.Decide(
            shortStore.Open,
            shortStore.Stocked,
            shortStore.Staffed,
            shortStore.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.LaborEight,
            26.16m,
            shortStore.RecentOpenDayProfits,
            hard: false);
        Assert.Equal("price", heldRoi.Reason);
        Assert.False(heldRoi.Unlock);

        var sites = LaterSites();
        var held = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { shortStore },
            roiStores: new[]
            {
                new UnitRoiStore(shortStore, SchedulePolicy.FtHireMax, GymCover.LaborEight, 26.16m),
            });
        Assert.NotEqual("where", held.Kind);

        var seed = GymCover.Seed(26.16m);
        var proven = ReadyGym(new[] { 120m, 80m });
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.Equal("roi", unlocked.Reason);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, "ba:businesstype_gym"),
            pendingOpen: "ba:businesstype_gym",
            sites: sites,
            cash: 25_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            });
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_seventhavenue 30", rent.Detail);
        WinRun.ClearPending();
    }

    private static StoreHealth ReadyGym(decimal[] profits)
    {
        return StoreHealth.Assess(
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
                recentOpenDayProfits: profits,
                businessType: "ba:businesstype_gym",
                completeWorkstations: Modes.GymDesks));
    }

    private static SiteCandidate[] LaterSites()
    {
        return new[]
        {
            new SiteCandidate(
                "ba:street_seventhavenue",
                30,
                familyOnStreet: 0,
                traffic: 20m,
                dailyRent: 10m,
                cost: 5_000m),
        };
    }
}
