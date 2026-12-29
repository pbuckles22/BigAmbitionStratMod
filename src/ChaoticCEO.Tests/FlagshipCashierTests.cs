using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class FlagshipCashierTests
{
    private const string Street = "ba:street_fifthavenue";
    private const string District = "ba:neighborhood_lowermanhattan";

    [Fact]
    public void FlagshipOpen_two_shifts_cover_8_to_22()
    {
        var template = FlagshipOpen.CashierTemplate();

        Assert.Equal(ScheduleArchetype.TwoShiftExtended, template.Archetype);
        Assert.Equal(8, template.OpenHour);
        Assert.Equal(22, template.CloseHour);
        Assert.Equal(SchedulePolicy.AllDaysMask, template.OpenDayMask);
        Assert.Equal(new[] { "8-15", "15-22" }, template.StationShifts.Select(w => w.StartHour + "-" + w.EndHour));
        Assert.All(template.StationShifts, w => Assert.Equal(49, w.WeeklyHours));

        var plan = Plan(new[] { new RegisterShift("reg1", "ann", 8, 15) }, new[] { "ann", "ben" }, Hours(8, 10, 12));
        Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 ben" }, Seats(plan));
        Assert.Equal("8-22", plan.Cover);
        Assert.Equal(2, plan.CoverShifts);
        Assert.Equal(49, plan.MaxWeeklyHours);
        Assert.Equal(0, plan.OpenSeats);
    }

    [Fact]
    public void RegisterScale_extra_register_needs_strictly_more_than_85_percent()
    {
        Assert.Equal(1, RegisterScale.StaffedRegisters(customers: 0, register1Cap: 20, placed: 4, buildingCap: 75));
        Assert.Equal(1, RegisterScale.StaffedRegisters(17, 20, 4, 75));
        Assert.Equal(2, RegisterScale.StaffedRegisters(18, 20, 4, 75));
        Assert.Equal(2, RegisterScale.StaffedRegisters(34, 20, 4, 75));
        Assert.Equal(3, RegisterScale.StaffedRegisters(35, 20, 4, 75));
        Assert.Equal(3, RegisterScale.StaffedRegisters(60, 20, 4, 75));
        Assert.Equal(2, RegisterScale.StaffedRegisters(26, 30, 4, 75));
    }

    [Fact]
    public void RegisterScale_extra_registers_stop_at_placed_registers_and_building_room()
    {
        Assert.Equal(0, RegisterScale.StaffedRegisters(40, 20, 0, 75));
        Assert.Equal(1, RegisterScale.StaffedRegisters(40, 20, 1, 75));
        Assert.Equal(2, RegisterScale.StaffedRegisters(40, 20, 2, 75));
        Assert.Equal(2, RegisterScale.StaffedRegisters(40, 20, 4, 40));
        Assert.Equal(1, RegisterScale.StaffedRegisters(40, 0, 4, 75));
    }

    [Fact]
    public void FlagshipOpen_scales_each_shift_on_its_own_busiest_hour()
    {
        var plan = Plan(null, new[] { "a", "b", "c", "d" }, new[] { new HourVisit(12, 19), new HourVisit(18, 12), new HourVisit(22, 70) });

        Assert.Equal(new[] { "reg1 8-15 a", "reg1 15-22 b", "reg2 8-15 c" }, Seats(plan));
        Assert.Equal(2, plan.WantedRegisters);
        Assert.Equal(2, plan.StaffedRegisters);
        Assert.Equal(40, plan.StaffedCap);
        Assert.Equal(new[] { "d" }, plan.Released);
    }

    [Fact]
    public void FlagshipOpen_fills_register_one_before_extra_registers()
    {
        var posted = new[]
        {
            new RegisterShift("reg1", "ann", 8, 15),
            new RegisterShift("reg2", "cat", 8, 15),
        };
        var plan = Plan(posted, new[] { "ann", "cat" }, Hours(8, 19));

        Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 cat", "reg2 8-15 " }, Seats(plan));
        Assert.Equal(1, plan.OpenSeats);
        Assert.Equal(1, plan.StaffedRegisters);
        Assert.Equal(2, plan.WantedRegisters);
    }

    [Fact]
    public void FlagshipOpen_keeps_incumbents_and_reports_no_change()
    {
        var posted = new[]
        {
            new RegisterShift("reg3", "ann", 8, 15),
            new RegisterShift("reg3", "ben", 15, 22),
            new RegisterShift("reg2", "cat", 15, 22),
        };
        var plan = Plan(posted, new[] { "cat", "ben", "ann" }, new[] { new HourVisit(18, 19) });

        Assert.Equal(new[] { "reg3 8-15 ann", "reg3 15-22 ben", "reg2 15-22 cat" }, Seats(plan));
        Assert.False(plan.Changed);
    }

    [Fact]
    public void FlagshipOpen_harvest_dirty_four_register_schedule_collapses_to_one_seat()
    {
        // Harvest: 1.25.31.2 posted one cashier on four registers at 8-16.
        var posted = new[] { "reg1", "reg2", "reg3", "reg4" }
            .Select(id => new RegisterShift(id, "ann", 8, 16))
            .Append(new RegisterShift("reg1", "gone", 15, 22))
            .ToArray();
        var plan = Plan(posted, new[] { "ann" }, null);

        Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 " }, Seats(plan));
        Assert.True(plan.Changed);
        Assert.Equal("8-15", plan.Cover);
        Assert.Equal(49, plan.MaxWeeklyHours);
    }

    [Fact]
    public void FlagshipOpen_moves_register_one_off_a_dry_register()
    {
        var registers = new[] { new RegisterBagStock("reg1", 0), new RegisterBagStock("reg2", 300) };
        var posted = new[] { new RegisterShift("reg1", "ann", 8, 15), new RegisterShift("reg1", "ben", 15, 22) };
        var plan = FlagshipOpen.PlanCashiers(registers, 20, 75, posted, new[] { "ann", "ben" }, null);

        Assert.Equal(new[] { "reg2 8-15 ann", "reg2 15-22 ben" }, Seats(plan));
        Assert.True(plan.Changed);
    }

    [Fact]
    public void FlagshipOpen_prefers_candidates_without_conflicting_schedule_demands()
    {
        Assert.True(FlagshipOpen.FitsFullWeek(new[] { "ba:jobdemand_fulltime", "ba:jobdemand_sofa" }));
        Assert.True(FlagshipOpen.FitsFullWeek(null));
        Assert.False(FlagshipOpen.FitsFullWeek(new[] { "ba:jobdemand_fulltime", "ba:jobdemand_freeweekends" }));
        Assert.False(FlagshipOpen.FitsFullWeek(new[] { "ba:jobdemand_fivedaysweek" }));
        Assert.False(FlagshipOpen.FitsFullWeek(new[] { "ba:jobdemand_fourdaysweek" }));
    }

    [Fact]
    public void FlagshipOpen_no_nightshifts_cashier_routes_to_morning_and_swaps_flexible_teammate()
    {
        // Build 3682: nonights covers 22-04, outside 8-22. noevenings (18-22) is the late-shift conflict.
        Assert.False(FlagshipOpen.FitsWindow(new[] { FlagshipOpen.NoNights }, 20, 24));
        Assert.True(FlagshipOpen.FitsWindow(new[] { FlagshipOpen.NoNights }, 15, 22));

        var demands = Demands(("eve", FlagshipOpen.NoEvenings));
        var swapped = PlanWith(new[] { new RegisterShift("reg1", "ann", 8, 15) }, new[] { "ann", "eve" }, null, demands);
        Assert.Equal(new[] { "reg1 8-15 eve", "reg1 15-22 ann" }, Seats(swapped));

        var moved = PlanWith(
            new[] { new RegisterShift("reg1", "ann", 8, 15), new RegisterShift("reg1", "eve", 15, 22) },
            new[] { "ann", "eve" },
            null,
            demands);
        Assert.Equal(new[] { "reg1 8-15 eve", "reg1 15-22 ann" }, Seats(moved));
        Assert.False(PlanWith(moved.Shifts(), new[] { "ann", "eve" }, null, demands).Changed);

        var late = PlanWith(null, new[] { "ann", "max" }, null, Demands(("max", FlagshipOpen.NoMornings)));
        Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 max" }, Seats(late));

        // Hiring matches the vacant window only.
        var open = PlanWith(new[] { new RegisterShift("reg1", "ann", 8, 15) }, new[] { "ann" }, null, demands);
        var pool = Demands(("eve", FlagshipOpen.NoEvenings), ("noon", FlagshipOpen.NoAfternoons), ("max", FlagshipOpen.NoMornings));
        Assert.Equal(new[] { "max" }, FlagshipOpen.MatchCandidates(open.Vacancies(), new[] { "eve", "noon", "ben", "max" }, pool));
        Assert.Equal(0, FlagshipOpen.BootstrapRank(new[] { FlagshipOpen.NoNights }));
        Assert.Equal(1, FlagshipOpen.BootstrapRank(new[] { FlagshipOpen.NoEvenings }));
        Assert.Equal(-1, FlagshipOpen.BootstrapRank(new[] { FlagshipOpen.NoAfternoons }));
    }

    [Fact]
    public void FlagshipOpen_free_weekends_and_day_cap_demands_rejected_from_49h_seats()
    {
        var capped = new[] { FlagshipOpen.FreeWeekends, FlagshipOpen.FiveDaysWeek, FlagshipOpen.FourDaysWeek, FlagshipOpen.Max40Hours };
        var vacant = Plan(null, Array.Empty<string>(), null).Vacancies();
        foreach (var demand in capped)
        {
            var demands = Demands(("off", demand));
            Assert.False(FlagshipOpen.FitsFullWeek(demands["off"]));
            Assert.Empty(FlagshipOpen.MatchCandidates(vacant, new[] { "off" }, demands));

            var plan = PlanWith(new[] { new RegisterShift("reg1", "off", 8, 15) }, new[] { "off", "ann" }, null, demands);
            Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 " }, Seats(plan));
            Assert.Equal(new[] { "off" }, plan.Released);
        }

        // A sole cashier keeps weekdays only until a replacement arrives.
        var sole = PlanWith(null, new[] { "off" }, null, Demands(("off", FlagshipOpen.FreeWeekends)));
        Assert.Single(sole.ShiftsOn(4));
        Assert.Empty(sole.ShiftsOn(5));
        Assert.Equal(35, sole.MaxWeeklyHours);
        Assert.Equal(2, sole.OpenSeats);
    }

    [Fact]
    public void AgencyHire_pool_hire_is_logged_and_leaves_open_orders_alone()
    {
        var order = AgencyHire.Decide(true, true, false, false, false, 500000m, 68, 8, false, Cashier.Skill, "batch", Street, 57, 1);
        var line = AgencyHire.PoolHired(68, Street, 57, Cashier.Skill, "flagship", "ann");

        Assert.StartsWith("agency.hired ", line);
        Assert.Contains(" agency=pool price=0 ", line);
        Assert.EndsWith(" employee=ann", line);
        Assert.Single(AgencyHire.OpenOrders(new[] { order.Line, line }));
    }

    [Fact]
    public void FlagshipOpen_retries_open_seats_once_per_hour_while_open()
    {
        Assert.True(FlagshipOpen.RetryCashiers(openSeats: 2, hour: 9, lastHour: 8));
        Assert.False(FlagshipOpen.RetryCashiers(2, 9, 9));
        Assert.False(FlagshipOpen.RetryCashiers(0, 9, 8));
        Assert.False(FlagshipOpen.RetryCashiers(2, 7, -1));
        Assert.False(FlagshipOpen.RetryCashiers(2, 22, 21));
    }

    [Fact]
    public void FlagshipOpen_cashier_line_prints_cover_demand_and_served_hours()
    {
        var plan = Plan(null, new[] { "a", "b" }, Day75());

        Assert.Equal(
            "retail.cashiers version=" + LoadLog.Version
                + " day=76 hour=8 street=ba:street_fifthavenue number=57 district=" + District
                + " hours=8-22 days=7 cover=8-22 shifts=2 registers=1 wanted=2 cashiers=2 open=1"
                + " peak=18 cap1=20 busy=17 served=8-15 weekly=49",
            FlagshipOpen.CashierLine(76, 8, Street, 57, District, plan));
    }

    [Fact]
    public void FlagshipOpen_no_registers_or_visits_plans_nothing_extra()
    {
        var none = FlagshipOpen.PlanCashiers(null, 20, 75, null, new[] { "ann" }, null);
        Assert.Empty(none.Seats);
        Assert.Equal("none", none.Cover);
        Assert.Equal(0, none.MaxWeeklyHours);
        Assert.Equal(new[] { "ann" }, none.Released);

        var fresh = Plan(null, Array.Empty<string>(), null);
        Assert.Equal(1, fresh.WantedRegisters);
        Assert.Equal(2, fresh.OpenSeats);
        Assert.Equal("none", fresh.Served);
    }

    [Fact]
    public void Chain_quiet_day_releases_extra_cashier_and_scores_served_capacity()
    {
        // Chain: cp_04 load → two-shift register cover → extra register above 85% → quiet day releases it → marketing re-check
        // Winner when yesterday fell to 17: one register, and the night check still reads the 40 that served it.
        FlagshipOpen.Reset();
        try
        {
            var crew = new[] { "ann", "ben", "cat" };
            var busy = Plan(null, crew, Day75());
            var quiet = Hours(8, 15, 17, 16);
            var next = Plan(busy.Shifts(), crew, quiet);
            Assert.Equal(new[] { "cat" }, next.Released);

            var roster = new List<HeadcountSeat>(next.Seats.Select(s => new HeadcountSeat(s.EmployeeId, Cashier.Skill, 15m, true, "s 57", s.Label)))
            {
                new HeadcountSeat("cat", Cashier.Skill, 15m, false, "s 57", ""),
            };
            Assert.Equal(new[] { "cat" }, Headcount.Cashier(71, roster, 2).Drop);

            MarketingMiss.RememberServed("s 57", 70, MarketingMiss.StaffedRegisterCap(RegisterSeats(), busy.Shifts()));
            var cap = MarketingMiss.ServedCap("s 57", 70, MarketingMiss.StaffedRegisterCap(RegisterSeats(), next.Shifts()));
            Assert.Equal(40, cap);
            var peak = MarketingPeak.Read(true, quiet, 65);
            var miss = MarketingMiss.Count(new[]
            {
                new MarketingMissStore(BusinessTypes.ClothingStore, 43, peak.Peak, 75, 75, peak.PeakSrc, cap),
            });
            Assert.EndsWith(" status=fail reason=marketing_miss", NightHealth.Line(71, 0, 0, 0, miss.Floor, miss.Cap));
        }
        finally
        {
            FlagshipOpen.Reset();
        }
    }

    [Fact]
    public void MarketingMiss_skips_scheduled_closed_days()
    {
        Assert.Equal("closed_today", MarketingMiss.ClosedSkip(openToday: false, openYesterday: true));
        Assert.Equal("closed_yesterday", MarketingMiss.ClosedSkip(true, false));
        Assert.Equal("", MarketingMiss.ClosedSkip(true, true));

        var saturday = Broadway(peak: 31, closed: "closed_today");
        var count = MarketingMiss.Count(new[] { saturday });
        Assert.Equal(0, count.Floor);
        Assert.Equal(0, count.Cap);
        Assert.EndsWith(" miss=false skip=closed_today", MarketingMiss.Record("", saturday, 69));
        Assert.Equal(1, MarketingMiss.Count(new[] { Broadway(31, "") }).Floor);
    }

    [Fact]
    public void MarketingMiss_keeps_the_capacity_that_served_yesterday()
    {
        FlagshipOpen.Reset();
        try
        {
            Assert.Equal(40, MarketingMiss.ServedCap("s 57", 69, 40));
            MarketingMiss.RememberServed("s 57", 69, 20);
            MarketingMiss.RememberServed("s 57", 69, 40);
            Assert.Equal(20, MarketingMiss.ServedCap("s 57", 69, 40));
            Assert.Equal(40, MarketingMiss.ServedCap("s 57", 70, 40));
        }
        finally
        {
            FlagshipOpen.Reset();
        }
    }

    [Fact]
    public void Chain_cp04_load_two_shift_cover_extra_register_then_marketing_and_supply()
    {
        // Chain: cp_04 load → two-shift register cover → extra register above 85% → marketing and supply re-check
        // Winner when yesterday peaked at 18 on a 20/hour register: staff register #2.
        // Real inputs: 1.25.32 day 75 hourReports (115 customers, $14,548) and the
        // 1.25.33 cp_04 bag stock (70 on the shelf, 207 in Import Hub, 9 in the clothing hub).
        // The re-check here uses that same measured day; later demand is only known live.
        FlagshipOpen.Reset();
        var dir = Path.Combine(Path.GetTempPath(), "flagship-cashiers-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var loaded = new[] { new RegisterShift("reg1", "ann", 8, 15) };
            var load = Plan(loaded, new[] { "ann" }, Day75());
            Assert.Equal("8-15", load.Cover);
            Assert.Equal(2, load.OpenSeats);

            var order = AgencyHire.Decide(true, true, false, false, false, 500000m, 68, 8, false, Cashier.Skill, "batch", Street, 57, load.OpenSeats);
            Assert.True(order.Order);
            Assert.Equal(2, order.Candidates);
            Assert.Equal(69, order.DueDay);

            var open = FlagshipOpen.Record(dir, 68, Street, 57, true, 561, FlagshipOpen.TodayRegister(Staff(load)), "8-22", 0m, 70, 70);
            Assert.Contains(" cashier=true hours=8-22 ", open);

            var staffed = Plan(load.Shifts(), new[] { "ann", "ben", "cat" }, Day75());
            Assert.Equal(new[] { "reg1 8-15 ann", "reg1 15-22 ben", "reg2 8-15 cat" }, Seats(staffed));
            var line = FlagshipOpen.RecordCashiers(dir, 69, 8, Street, 57, District, staffed);
            Assert.Contains(" cover=8-22 shifts=2 registers=2 wanted=2 cashiers=3 open=0 peak=18 cap1=20 busy=17 ", line);

            var roster = staffed.Seats
                .Select(s => new HeadcountSeat(s.EmployeeId, Cashier.Skill, 15m, true, Street + " 57", s.Label))
                .ToList();
            var held = Headcount.Cashier(70, roster, 2);
            Assert.Equal(3, held.Count);
            Assert.Empty(held.Drop);

            var measured = Day75();
            var peak = MarketingPeak.Read(true, measured, 65);
            var burn = measured.Sum(h => h.Customers);
            Assert.Equal(115, burn);
            MarketingMiss.RememberServed(Street + " 57", 68, MarketingMiss.StaffedRegisterCap(RegisterSeats(), load.Shifts()));
            var planned = MarketingMiss.StaffedRegisterCap(RegisterSeats(), staffed.Shifts());
            Assert.Equal(40, planned);
            var cap = MarketingMiss.ServedCap(Street + " 57", 68, planned);
            Assert.Equal(20, cap);

            var quote = Marketing.QuoteSite(true, true, false, 1000, 43, 1m, 1m, peak.Peak, 75, burn, 14548m, 0.75m);
            Assert.Equal("cover", quote.Reason);
            Assert.Equal(5798.85m, quote.HeldGain);
            var miss = MarketingMiss.Count(new[]
            {
                new MarketingMissStore(BusinessTypes.ClothingStore, 43, peak.Peak, 75, 75, peak.PeakSrc, cap, Street, 57),
            });
            Assert.EndsWith(" mktMissFloor=0 mktMissCap=1 status=pass reason=ok", NightHealth.Line(69, 0, 0, 0, miss.Floor, miss.Cap));

            Assert.False(TypedHub.NeedWholesalerBridge(207, 9, burn, 70));
            Assert.True(TypedHub.NeedWholesalerBridge(0, 9, burn, 79));
        }
        finally
        {
            Directory.Delete(dir, true);
            FlagshipOpen.Reset();
        }
    }

    [Fact]
    public void Chain_synthetic_busier_day_after_extra_register_starts_marketing()
    {
        // Chain: cp_04 load → two-shift register cover → extra register above 85% → marketing and supply re-check
        // Synthetic fixture: made-up visits and revenue after the extra register opens.
        // Winner when projected gain clears the $6,000 billboard: the campaign starts.
        var staffed = Plan(null, new[] { "ann", "ben", "cat" }, Day75());
        var nextDay = Hours(8, 30, 32, 31, 33, 37, 30, 31, 30, 29, 28, 30, 31, 29, 25);
        var peak = MarketingPeak.Read(true, nextDay, 65);
        var cap = MarketingMiss.StaffedRegisterCap(RegisterSeats(), staffed.Shifts());
        Assert.Equal(40, cap);
        var burn = nextDay.Sum(h => h.Customers);
        Assert.Equal(426, burn);

        var quote = Marketing.QuoteSite(true, true, false, 1000, 43, 1m, 1m, peak.Peak, 75, burn, 48000m, 0.75m);
        Assert.Equal("allowed", quote.Reason);
        var promo = Marketing.Cheapest(1000, 43, 1m, 1m).Promotion;
        var miss = MarketingMiss.Count(new[]
        {
            new MarketingMissStore(BusinessTypes.ClothingStore, promo, peak.Peak, 75, 75, peak.PeakSrc, cap, "fixture_m1", 1),
        });
        Assert.EndsWith(" mktMissFloor=0 mktMissCap=0 status=pass reason=ok", NightHealth.Line(70, 0, 0, 0, miss.Floor, miss.Cap));

        Assert.False(TypedHub.NeedWholesalerBridge(998, 970, burn, 900));
        Assert.True(TypedHub.NeedWholesalerBridge(100, 0, burn, 200));
    }

    [Fact]
    public void Chain_broadway_weekend_closed_days_keep_health_passing()
    {
        // Chain: weekday office template → g1 or cover hold → closed-day skip → health.check pass
        // Harvest: live 1.25.33 days 69-71 at Law Firm 21 Broadway.
        // Winner on Saturday: closed_today beats the peak-31 floor miss.
        var office = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, Stage.Scale);
        var peaks = new[] { 31, 0, 0 };
        for (var i = 0; i < 3; i++)
        {
            var today = (5 + i) % 7;
            var yesterday = (today + 6) % 7;
            var gate = Marketing.Gate(Marketing.DoorOpen(true, office.IsDayOpen(today)), true);
            Assert.Equal(i < 2 ? "g1" : "allowed", gate);

            var skip = MarketingMiss.ClosedSkip(office.IsDayOpen(today), office.IsDayOpen(yesterday));
            Assert.Equal(i < 2 ? "closed_today" : "closed_yesterday", skip);
            var miss = MarketingMiss.Count(new[] { Broadway(peaks[i], skip) });
            Assert.EndsWith(" status=pass reason=ok", NightHealth.Line(69 + i, 0, 0, 0, miss.Floor, miss.Cap));
        }
    }

    private static CashierCoverPlan Plan(IReadOnlyList<RegisterShift>? posted, string[] roster, IReadOnlyList<HourVisit>? yesterday)
    {
        var registers = new[]
        {
            new RegisterBagStock("reg1", 800),
            new RegisterBagStock("reg2", 180),
            new RegisterBagStock("reg3", 10),
            new RegisterBagStock("reg4", 0),
        };
        return FlagshipOpen.PlanCashiers(registers, 20, 75, posted, roster, yesterday);
    }

    private static CashierCoverPlan PlanWith(
        IReadOnlyList<RegisterShift>? posted,
        string[] roster,
        IReadOnlyList<HourVisit>? yesterday,
        IReadOnlyDictionary<string, IReadOnlyList<string>> demands)
    {
        var registers = new[] { new RegisterBagStock("reg1", 800), new RegisterBagStock("reg2", 180) };
        return FlagshipOpen.PlanCashiers(registers, 20, 75, posted, roster, yesterday, demands);
    }

    private static Dictionary<string, IReadOnlyList<string>> Demands(params (string Id, string Demand)[] rows)
    {
        return rows.ToDictionary(r => r.Id, r => (IReadOnlyList<string>)new[] { AgencyHire.FullTimeDemand, r.Demand });
    }

    private static string[] Seats(CashierCoverPlan plan)
    {
        return plan.Seats.Select(s => s.RegisterId + " " + s.StartHour + "-" + s.EndHour + " " + s.EmployeeId).ToArray();
    }

    private static StaffShift[] Staff(CashierCoverPlan plan)
    {
        return plan.Shifts().Select(s => new StaffShift(s.EmployeeId, s.ItemId, StaffShift.Register)).ToArray();
    }

    private static RegisterSeat[] RegisterSeats()
    {
        return new[] { "reg1", "reg2", "reg3", "reg4" }.Select(id => new RegisterSeat(id, 20)).ToArray();
    }

    private static MarketingMissStore Broadway(int peak, string closed)
    {
        return new MarketingMissStore(BusinessTypes.LawFirm, 40, peak, 50, 50, MarketingPeak.Actual, 0, "ba:street_broadwaystreet", 21, closed);
    }

    // Saved hourReports for 1.25.32 day 75.
    private static HourVisit[] Day75()
    {
        return Hours(8, 16, 17, 16, 17, 18, 15, 16);
    }

    private static HourVisit[] Hours(int first, params int[] customers)
    {
        return customers.Select((c, i) => new HourVisit(first + i, c)).ToArray();
    }
}
