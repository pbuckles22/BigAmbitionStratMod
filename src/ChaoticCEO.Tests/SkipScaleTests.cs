using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class SkipScaleTests
{
    [Fact]
    public void StoreHealth_line_keeps_the_full_tail_and_prints_the_last_three_profits()
    {
        var health = StoreHealth.Assess(Facts(openDayProfits: new[] { 10m, 20m, 80m, 90m, 100m }));
        var line = StoreHealth.Line(health);

        Assert.Equal(new[] { 10m, 20m, 80m, 90m, 100m }, health.RecentOpenDayProfits);
        Assert.EndsWith("profits=80|90|100", line);
    }

    [Fact]
    public void StoreHealth_indexes_statement_profits_once_per_day()
    {
        StoreHealth.Reset();
        var days = Days();
        StoreHealth.IndexForDay(days, 5);
        StoreHealth.IndexForDay(days, 5);
        Assert.Equal(1, StoreHealth.IndexBuilds);
        StoreHealth.IndexForDay(days, 6);
        Assert.Equal(2, StoreHealth.IndexBuilds);
    }

    [Fact]
    public void StoreHealth_index_keeps_each_store_on_its_own_row()
    {
        StoreHealth.Reset();
        var index = StoreHealth.IndexForDay(Days(), 5);
        var seventh = StoreHealth.LookupProfits(index, "ba:street_seventhavenue", 22);
        var third = StoreHealth.LookupProfits(index, "ba:street_thirdstreet", 41);

        Assert.Equal(new[] { 10m, 20m, 80m, 90m, 100m }, seventh);
        Assert.Equal(new[] { 40m }, third);
        Assert.Empty(StoreHealth.LookupProfits(index, "ba:street_seventhavenue", 99));
    }

    [Fact]
    public void Chain_statement_index_proves_g5_and_the_health_line_shows_the_last_three()
    {
        // Chain: financial days → statement index → Assess g5 → health line shows the last 3 profits
        StoreHealth.Reset();
        var index = StoreHealth.IndexForDay(Days(), 5);
        var profits = StoreHealth.LookupProfits(index, "ba:street_seventhavenue", 22);
        var health = StoreHealth.Assess(Facts(openDayProfits: profits));
        var line = StoreHealth.Line(health);

        Assert.Equal(new[] { 10m, 20m, 80m, 90m, 100m }, profits);
        Assert.True(health.Profitable);
        Assert.EndsWith("profits=80|90|100", line);
    }

    [Fact]
    public void Chain_a_lot_that_is_not_for_rent_skips_the_offer_then_fails_the_lot_check()
    {
        // Chain: StoreLot.IsRentable → Rent offer step skipped → IsLotRentable
        // Winner: not for rent. The offer is not asked.
        var rentable = StoreLot.IsRentable(false, false, "ba:buildingtype_office", "ba:buildingtype_office");
        var calls = 0;
        var screen = Rent.ScreenLot(
            availableForRent: false,
            rentedByPlayer: false,
            lotBuildingType: "ba:buildingtype_office",
            wantedBuildingType: "ba:buildingtype_office",
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: false,
            ownerIsActiveSpecialRival: false,
            starterOffer: () =>
            {
                calls++;
                return true;
            });
        var lot = Rent.IsLotRentable(
            false,
            false,
            true,
            false,
            false,
            false,
            hasStarterOffer: screen.AskedOffer);

        Assert.False(rentable);
        Assert.Equal(0, calls);
        Assert.False(screen.AskedOffer);
        Assert.False(screen.Accepted);
        Assert.False(lot);
    }

    [Fact]
    public void Rent_asks_for_an_offer_and_rejects_the_lot_when_the_starter_is_missing()
    {
        // Winner: no starter offer.
        var calls = 0;
        var screen = Rent.ScreenLot(
            availableForRent: true,
            rentedByPlayer: false,
            lotBuildingType: "ba:buildingtype_office",
            wantedBuildingType: "ba:buildingtype_office",
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: false,
            ownerIsActiveSpecialRival: false,
            starterOffer: () =>
            {
                calls++;
                return false;
            });

        Assert.True(screen.Rentable);
        Assert.Equal(1, calls);
        Assert.True(screen.AskedOffer);
        Assert.False(screen.Accepted);
    }

    [Fact]
    public void Chain_a_shift_cleaner_is_on_station_without_a_second_read()
    {
        // Chain: shift list → Cleaner.OnStation → no second cleaner read
        var shifts = StoreStaff.FromShifts(
            new[] { new StaffShift("cleaner-1", "station-1", StaffShift.Cleaner) },
            warnedNoEmployee: false);
        var reads = 0;
        var probe = StoreStaff.CleanerOnStation(shifts.CleanerStaffed, () =>
        {
            reads++;
            return false;
        });
        var onStation = Cleaner.OnStation(shifts.CleanerStaffed, controllerStaffed: false);

        Assert.True(shifts.CleanerStaffed);
        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.True(probe.Staffed);
        Assert.Equal(onStation, probe.Staffed);
    }

    [Fact]
    public void Chain_an_unstaffed_gym_does_not_read_the_register()
    {
        // Chain: unstaffed gym → CashierNeeded → StationRequired → no register read
        var cashierNeeded = FitOut.CashierNeeded(BusinessTypes.Gym);
        var stationRequired = StoreHealth.StationRequired(BusinessTypes.Gym, 0, 24);
        var reads = 0;
        var probe = StoreStaff.RegisterOnDuty(
            shiftRegister: false,
            cashierNeeded: cashierNeeded,
            stationRequired: stationRequired,
            employeeCount: 0,
            liveRead: () =>
            {
                reads++;
                return true;
            });

        Assert.False(cashierNeeded);
        Assert.False(stationRequired);
        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.False(probe.Staffed);
    }

    [Fact]
    public void Register_read_stays_when_a_golden_hours_gym_still_needs_a_station()
    {
        // Winner: station still required.
        var stationRequired = StoreHealth.StationRequired(BusinessTypes.Gym, 6, 20);
        var reads = 0;
        var probe = StoreStaff.RegisterOnDuty(
            shiftRegister: false,
            cashierNeeded: false,
            stationRequired: stationRequired,
            employeeCount: 0,
            liveRead: () =>
            {
                reads++;
                return false;
            });

        Assert.True(stationRequired);
        Assert.Equal(1, reads);
        Assert.True(probe.ReadLive);
        Assert.False(probe.Staffed);
    }

    [Fact]
    public void StoreHealth_two_changed_rows_append_as_one_write()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ceo-skip-scale-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            var first = StoreHealth.Healthy("ba:street_a 1");
            var second = StoreHealth.Healthy("ba:street_b 2");
            StoreHealth.RecordMany(dir, new[] { first, second });
            StoreHealth.RecordMany(dir, new[] { first, second });

            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir));
            Assert.Equal(1, StoreHealth.Appends);
            Assert.Equal(2, lines.Length);
            Assert.Contains("place=ba:street_a 1", lines[0]);
            Assert.Contains("place=ba:street_b 2", lines[1]);
        }
        finally
        {
            StoreHealth.Reset();
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void StoreHealth_reuses_a_ready_row_until_headcount_changes()
    {
        StoreHealth.Reset();
        var ready = StoreHealth.Healthy("ba:street_seventhavenue 22");
        StoreHealth.KeepReady(ready.Place, ready, day: 6, headcount: 2, closed: false);

        Assert.True(ready.Ready);
        Assert.Same(ready, StoreHealth.ReuseReady(ready.Place, 6, 2, false));
        Assert.Null(StoreHealth.ReuseReady(ready.Place, 6, 3, false));
    }

    [Fact]
    public void StoreHealth_rebuilds_a_ready_row_when_the_closed_flag_changes()
    {
        StoreHealth.Reset();
        var ready = StoreHealth.Healthy("ba:street_seventhavenue 22");
        StoreHealth.KeepReady(ready.Place, ready, day: 6, headcount: 2, closed: false);

        Assert.Null(StoreHealth.ReuseReady(ready.Place, 6, 2, true));
        Assert.Same(ready, StoreHealth.ReuseReady(ready.Place, 6, 2, false));
    }

    [Fact]
    public void Chain_indexed_profits_keep_a_real_zero_and_fail_g5()
    {
        // Chain: financial days → statement index → DropIncompleteTail → Assess g5
        // Winner: the newest day is a real zero, so the store is not profitable.
        StoreHealth.Reset();
        var index = StoreHealth.IndexForDay(
            new[]
            {
                Day(1, "ba:street_seventhavenue", 22, 80f),
                Day(2, "ba:street_seventhavenue", 22, 90f),
                Day(3, "ba:street_seventhavenue", 22, 0f),
            },
            3);
        var raw = StoreHealth.LookupProfits(index, "ba:street_seventhavenue", 22);
        var profits = StoreHealth.DropIncompleteTail(raw, todayUnits: 4);
        var health = StoreHealth.Assess(Facts(profits));

        Assert.Equal(new[] { 80m, 90m, 0m }, profits);
        Assert.False(health.Profitable);
        Assert.False(health.Ready);
    }

    private static StoreFacts Facts(IReadOnlyList<decimal> openDayProfits)
    {
        return new StoreFacts(
            "ba:street_seventhavenue 22",
            temporarilyClosed: false,
            neededItems: Array.Empty<string>(),
            cargoOnHand: null,
            registerStaffed: true,
            cleanerStaffed: true,
            staffSatisfaction: 80f,
            scheduledOpen: true,
            dailyCustomers: 12,
            dailyRevenue: 400m,
            recentOpenDayProfits: openDayProfits);
    }

    private static FinancialDay[] Days()
    {
        return new[]
        {
            Day(1, "ba:street_seventhavenue", 22, 10f),
            Day(2, "ba:street_seventhavenue", 22, 20f),
            Day(3, "ba:street_seventhavenue", 22, 80f),
            Day(4, "ba:street_seventhavenue", 22, 90f),
            Day(5, "ba:street_seventhavenue", 22, 100f),
            Day(5, "ba:street_thirdstreet", 41, 40f),
            Day(6, "ba:street_seventhavenue", 22, 999f),
        };
    }

    private static FinancialDay Day(int day, string street, int number, float profit)
    {
        return new FinancialDay(day, new[] { new StatementRow(street, number, profit, 0f, 0f, 0f, 0f, 0f, profit) });
    }
}
