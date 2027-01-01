using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class MarketingPeakTests
{
    [Fact]
    public void MarketingPeak_reads_yesterday_completed_hour_reports()
    {
        var read = MarketingPeak.Read(
            hasCompletedDay: true,
            hourReports: FifthAvenue57Day75Hours(),
            spawnPeak: 65);

        Assert.Equal(18, read.Peak);
        Assert.Equal(12, read.PeakHour);
        Assert.Equal(MarketingPeak.Actual, read.PeakSrc);
        Assert.Equal(65, read.SpawnPeak);
        Assert.True(read.HasCompletedHistory);
    }

    [Fact]
    public void MarketingPeak_day1_empty_history_falls_back_to_spawn()
    {
        var read = MarketingPeak.Read(
            hasCompletedDay: false,
            hourReports: Array.Empty<HourVisit>(),
            spawnPeak: 14);

        Assert.Equal(14, read.Peak);
        Assert.Equal(MarketingPeak.SpawnFallback, read.PeakSrc);
        Assert.Equal(14, read.SpawnPeak);
        Assert.False(read.HasCompletedHistory);
    }

    [Fact]
    public void MarketingPeak_completed_zero_customer_day_is_peak_zero_not_spawn()
    {
        var read = MarketingPeak.Read(
            hasCompletedDay: true,
            hourReports: Array.Empty<HourVisit>(),
            spawnPeak: 33);

        Assert.Equal(0, read.Peak);
        Assert.Equal(MarketingPeak.Actual, read.PeakSrc);
        Assert.True(read.HasCompletedHistory);
    }

    [Fact]
    public void MarketingPeak_closed_hours_are_absent_and_do_not_use_spawn()
    {
        var hours = new[]
        {
            new HourVisit(8, 17),
            new HourVisit(12, 19),
            new HourVisit(14, 18),
        };
        var read = MarketingPeak.Read(hasCompletedDay: true, hours, spawnPeak: 75);

        Assert.Equal(19, read.Peak);
        Assert.Equal(12, read.PeakHour);
        Assert.Equal(MarketingPeak.Actual, read.PeakSrc);
    }

    [Fact]
    public void Marketing_floor90_is_ceil_of_ninety_percent()
    {
        Assert.Equal(68, MarketingPeak.Floor90(75));
        Assert.Equal(45, MarketingPeak.Floor90(50));
        Assert.Equal(27, MarketingPeak.Floor90(30));
        Assert.Equal(18, MarketingPeak.Floor90(20));
        Assert.Equal(14, MarketingPeak.Floor90(15));
        Assert.Equal(97, Marketing.Cliff);
    }

    [Fact]
    public void Marketing_fifth_avenue_57_live_day68_holds_cover_on_6000_billboard()
    {
        // Live 1.25.33 day 68: M1 1,000 m2, traffic 43, reach 1.0, Lower Manhattan
        // strength 1.0, baseCustomerPromotionMultiplier 0.75, 129 customers, $11,597.
        var mix = Marketing.Cheapest(1000, 43, 1m, 1m);
        var held = Choose(FifthAvenue57(peak: 18, customers: 129, revenue: 11597m));

        Assert.Equal("LargeBillboard", mix.Types);
        Assert.Equal(6000m, mix.DailyCost);
        Assert.Equal(100, mix.Promotion);
        Assert.False(held.Started);
        Assert.Equal("cover", held.Reason);
        Assert.Equal("LargeBillboard", held.Type);
        Assert.Equal(68, held.Floor90);
        Assert.Equal(6000m, held.HeldCost);
        Assert.Equal(4622.58m, held.HeldGain);
        Assert.Equal(0m, held.DailyCost);
    }

    [Fact]
    public void Marketing_cover_hold_keeps_refused_spend_out_of_the_quote()
    {
        var quote = Marketing.QuoteSite(true, true, false, 1000, 43, 1m, 1m, 18, 75, 129, 11597m, 0.75m);

        Assert.Equal("cover", quote.Reason);
        Assert.Equal(0m, quote.Cost);
        Assert.Equal(0m, quote.Gain);
        Assert.Equal(6000m, quote.HeldCost);
        Assert.Equal(4622.58m, quote.HeldGain);
    }

    [Fact]
    public void Marketing_cover_hold_prints_campaign_cost_and_expected_gain()
    {
        var held = Choose(FifthAvenue57(peak: 18, customers: 129, revenue: 11597m));

        Assert.Equal(
            "marketing.held version=" + LoadLog.Version
                + " day=68 street=ba:street_fifthavenue number=57 reason=cover"
                + " peak=18 floor90=68 peakSrc=actual_hourReports spawnPeak=65 promo=43 fitted=75"
                + " dailyCost=6000 gain=4622.58",
            RecordHeld(held, 68));
    }

    [Fact]
    public void Marketing_cover_hold_after_zero_sales_prints_zero_gain()
    {
        var held = Choose(SyntheticA1Gym(peak: 0, customers: 0, revenue: 0m));

        Assert.EndsWith(" reason=cover peak=0 floor90=14 peakSrc=actual_hourReports spawnPeak=12 promo=18 fitted=15 dailyCost=350 gain=0", RecordHeld(held, 71));
    }

    [Fact]
    public void Marketing_synthetic_a1_gym_under_floor_starts_and_on_floor_holds()
    {
        var started = Choose(SyntheticA1Gym(peak: 10));
        var held = Choose(SyntheticA1Gym(peak: 14));

        Assert.True(started.Started);
        Assert.Equal("allowed", started.Reason);
        Assert.Equal("SmallInternet+MediumInternet", started.Type);
        Assert.Equal(350m, started.DailyCost);
        Assert.False(held.Started);
        Assert.Equal("capacity", held.Reason);
    }

    [Fact]
    public void Marketing_synthetic_law_firm_peak_45_on_50_cap_holds_capacity()
    {
        // Doctrine 07 example: peak 45 on a 50-cap lot stays a hold.
        var held = Choose(new MarketingStoreFacts(
            "fixture_lawfirm", 1, true, true, false,
            squareMeters: 660, traffic: 50, reachMultiplier: 1m, strength: 1m,
            peak: 45, usableCap: 50, customers: 368, revenue: 50416m, promotionBase: 0.75m,
            peakSrc: MarketingPeak.Actual, spawnPeak: 45, promo: 50));

        Assert.False(held.Started);
        Assert.Equal("capacity", held.Reason);
        Assert.Equal(45, held.Floor90);
    }

    [Fact]
    public void Marketing_held_and_started_print_peak_floor_and_source()
    {
        var started = Choose(SyntheticA1Gym(peak: 10));
        var held = Choose(SyntheticA1Gym(peak: 14));
        var dir = TempDir();
        try
        {
            var startLine = Marketing.RecordStart(dir.FullName, started, 90);
            var heldLine = Marketing.RecordHeld(dir.FullName, held, 90);

            Assert.EndsWith(" peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=12 promo=18 fitted=15", startLine);
            Assert.EndsWith(" reason=capacity peak=14 floor90=14 peakSrc=actual_hourReports spawnPeak=12 promo=18 fitted=15", heldLine);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_m1_3850_mix_reaches_87_not_the_97_in_the_strategy_table()
    {
        // Doctrine 01 calibration row M1 / 40% claims 97% for all three Internet
        // plus Small and Medium Billboard ($3,850, 470 reach). Tracked in TECH_DEBT.md.
        Assert.Equal(87, Marketing.PromotionTotal(1000, 40, 1m, 1m, 470));
        Assert.Equal(90, Marketing.PromotionTotal(1000, 43, 1m, 1m, 470));
        Assert.Equal(6000m, Marketing.Cheapest(1000, 40, 1m, 1m).DailyCost);
    }

    [Fact]
    public void MarketingMiss_staffed_registers_count_only_shifts_on_registers()
    {
        var staffed = MarketingMiss.StaffedRegisterCap(FifthAvenue57Registers(), FifthAvenue57Shifts());

        Assert.Equal(20, staffed);
    }

    [Fact]
    public void MarketingMiss_staffed_registers_use_the_busiest_hour_not_the_daily_total()
    {
        var registers = FifthAvenue57Registers();
        var backToBack = new[]
        {
            new RegisterShift("reg1", "a", 8, 15),
            new RegisterShift("reg2", "b", 15, 22),
        };
        var overlapping = new[]
        {
            new RegisterShift("reg1", "a", 8, 15),
            new RegisterShift("reg1", "a", 8, 15),
            new RegisterShift("reg2", "b", 12, 19),
        };

        Assert.Equal(20, MarketingMiss.StaffedRegisterCap(registers, backToBack));
        Assert.Equal(40, MarketingMiss.StaffedRegisterCap(registers, overlapping));
    }

    [Fact]
    public void MarketingMiss_no_staffed_register_keeps_fitted_capacity()
    {
        var unassigned = new[] { new RegisterShift("reg1", "", 8, 15) };
        var staffed = MarketingMiss.StaffedRegisterCap(FifthAvenue57Registers(), unassigned);

        Assert.Equal(0, staffed);
        Assert.Equal(0, MarketingMiss.StaffedRegisterCap(null, null));
        Assert.Equal(75, MarketingMiss.Usable(fitted: 75, building: 75, staffedRegisters: staffed));
        Assert.Equal(75, MarketingMiss.Usable(fitted: 0, building: 75, staffedRegisters: 0));
    }

    [Fact]
    public void MarketingMiss_usable_is_the_tighter_of_fitted_and_staffed_registers()
    {
        Assert.Equal(20, MarketingMiss.Usable(fitted: 75, building: 75, staffedRegisters: 20));
        Assert.Equal(15, MarketingMiss.Usable(fitted: 15, building: 15, staffedRegisters: 20));
        Assert.Equal(75, MarketingMiss.Usable(fitted: 75, building: 75, staffedRegisters: 80));
    }

    [Fact]
    public void MarketingMiss_one_staffed_register_clears_floor_and_keeps_cap_warning()
    {
        var full = MarketingMiss.Count(new[] { FifthAvenue57Miss(peak: 18, staffedRegisters: 20) });
        var short17 = MarketingMiss.Count(new[] { FifthAvenue57Miss(peak: 17, staffedRegisters: 20) });

        Assert.Equal(0, full.Floor);
        Assert.Equal(1, full.Cap);
        Assert.Equal(1, short17.Floor);
        Assert.Equal(1, short17.Cap);
    }

    [Fact]
    public void MarketingMiss_records_evidence_for_tightened_or_missed_stores_only()
    {
        var dir = TempDir();
        try
        {
            var tightened = MarketingMiss.Record(dir.FullName, FifthAvenue57Miss(peak: 18, staffedRegisters: 20), 68);
            var missed = MarketingMiss.Record(
                dir.FullName,
                new MarketingMissStore(BusinessTypes.LawFirm, 40, 36, 50, 50, MarketingPeak.Actual, 0, "ba:street_broadwaystreet", 21),
                76);
            var quiet = MarketingMiss.Record(
                dir.FullName,
                new MarketingMissStore(BusinessTypes.Gym, 35, 28, 30, 30, MarketingPeak.Actual, 0, "ba:street_tenthavenue", 15),
                68);

            Assert.Equal(
                "marketing.usable version=" + LoadLog.Version
                    + " day=68 street=ba:street_fifthavenue number=57 promo=43 peak=18 floor90=18 usable=20 staffed=20 fitted=75 miss=false",
                tightened);
            Assert.EndsWith(" promo=40 peak=36 floor90=45 usable=50 staffed=0 fitted=50 miss=true", missed);
            Assert.Equal("", quiet);
            Assert.Equal(2, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Length);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void MarketingMiss_day90_table_counts_floor_and_cap()
    {
        var stores = Day90Stores();
        var count = MarketingMiss.Count(stores);

        Assert.Equal(1, count.Floor);
        Assert.Equal(3, count.Cap);
        Assert.True(MarketingMiss.IsFloorMiss(promo: 43, peak: 19, usable: 75));
        Assert.False(MarketingMiss.IsFloorMiss(promo: 40, peak: 45, usable: 50));
        Assert.False(MarketingMiss.IsFloorMiss(promo: 35, peak: 29, usable: 30));
        Assert.True(MarketingMiss.IsCapMiss(promo: 40, peak: 45, fitted: 50, building: 50));
        Assert.True(MarketingMiss.IsCapMiss(promo: 35, peak: 29, fitted: 30, building: 30));
        Assert.False(MarketingMiss.IsCapMiss(promo: 47, peak: 30, fitted: 30, building: 30));
        Assert.False(MarketingMiss.IsFloorMiss(promo: 100, peak: 15, usable: 15));
        Assert.False(MarketingMiss.CustomerStore(BusinessTypes.Headquarters));
        Assert.False(MarketingMiss.CustomerStore(BusinessTypes.Factory));
        Assert.False(MarketingMiss.CustomerStore(BusinessTypes.Warehouse));
        Assert.True(MarketingMiss.CustomerStore(BusinessTypes.ClothingStore));
        Assert.True(MarketingMiss.CustomerStore(BusinessTypes.Gym));
        Assert.True(MarketingMiss.CustomerStore(BusinessTypes.LawFirm));
        Assert.True(MarketingMiss.CustomerStore(BusinessTypes.JewelryStore));
    }

    [Fact]
    public void MarketingMiss_zero_sales_day_does_not_count_as_a_floor_miss()
    {
        var peak = MarketingPeak.Read(
            hasCompletedDay: true,
            hourReports: Array.Empty<HourVisit>(),
            spawnPeak: 75);
        Assert.Equal(0, peak.Peak);
        Assert.Equal(MarketingPeak.Actual, peak.PeakSrc);

        var store = JewelryMiss(peak.Peak, staffedRegisters: 20, selling: false);
        var count = MarketingMiss.Count(new[] { store });

        Assert.Equal(0, count.Floor);
        Assert.EndsWith(" miss=false skip=zero_sales", MarketingMiss.Record("", store, 90));
        Assert.EndsWith(" status=pass reason=ok", NightHealth.Line(90, 0, 0, 0, count.Floor, count.Cap));
    }

    [Fact]
    public void MarketingMiss_unstaffed_day_does_not_count_as_a_floor_miss()
    {
        var store = JewelryMiss(peak: 0, staffedRegisters: 0, selling: false, staffed: false);
        var count = MarketingMiss.Count(new[] { store });

        Assert.Equal(0, count.Floor);
        Assert.EndsWith(" miss=false skip=g3", MarketingMiss.Record("", store, 90));
    }

    [Fact]
    public void MarketingMiss_selling_day_never_skips_g3_or_g1()
    {
        var unstaffedPulse = JewelryMiss(peak: 1, staffedRegisters: 20, selling: true, staffed: false);
        var closedPulse = JewelryMiss(peak: 1, staffedRegisters: 20, selling: true, staffed: true, open: false);

        Assert.Equal("", MarketingMiss.SkipReason(unstaffedPulse));
        Assert.Equal("", MarketingMiss.SkipReason(closedPulse));
        Assert.Equal(1, MarketingMiss.Count(new[] { unstaffedPulse }).Floor);
        Assert.Contains(" miss=true", MarketingMiss.Record("", unstaffedPulse, 86));
        Assert.DoesNotContain(" skip=", MarketingMiss.Record("", unstaffedPulse, 86));
    }

    [Fact]
    public void MarketingMiss_register_night_staffed_uses_yesterday_served_cap()
    {
        Assert.True(MarketingMiss.NightStaffed(hasRegisters: true, servedCap: 20, liveStaffed: false));
        Assert.False(MarketingMiss.NightStaffed(hasRegisters: true, servedCap: 0, liveStaffed: true));
        Assert.False(MarketingMiss.NightStaffed(hasRegisters: false, servedCap: 0, liveStaffed: false));
        Assert.True(MarketingMiss.NightStaffed(hasRegisters: false, servedCap: 0, liveStaffed: true));
    }

    [Fact]
    public void MarketingMiss_register_day_staffed_ignores_live_off_duty()
    {
        Assert.True(MarketingMiss.DayStaffed(hasRegisters: true, todayRegisterCap: 20, liveStaffed: false));
        Assert.False(MarketingMiss.DayStaffed(hasRegisters: true, todayRegisterCap: 0, liveStaffed: true));
        Assert.Equal("allowed", Marketing.Gate(open: true, staffed: MarketingMiss.DayStaffed(true, 20, false)));
        Assert.Equal("g3", Marketing.Gate(open: true, staffed: false));
    }

    [Fact]
    public void MarketingMiss_served_yesterday_zero_sales_stays_zero_sales_skip()
    {
        var store = JewelryMiss(
            peak: 0,
            staffedRegisters: 20,
            selling: false,
            staffed: MarketingMiss.NightStaffed(hasRegisters: true, servedCap: 20, liveStaffed: false));
        var count = MarketingMiss.Count(new[] { store });

        Assert.Equal(0, count.Floor);
        Assert.EndsWith(" miss=false skip=zero_sales", MarketingMiss.Record("", store, 83));
    }

    [Fact]
    public void MarketingMiss_closed_door_does_not_count_as_a_floor_miss()
    {
        var store = new MarketingMissStore(
            BusinessTypes.JewelryStore, 37, 0, 75, 75, MarketingPeak.Actual,
            0, "ba:street_eighthstreet", 9, "", selling: false, staffed: false, open: false);
        var count = MarketingMiss.Count(new[] { store });

        Assert.Equal("g1", MarketingMiss.EligibleSkip("", open: false, staffed: false, selling: false));
        Assert.Equal(0, count.Floor);
        Assert.EndsWith(" miss=false skip=g1", MarketingMiss.Record("", store, 89));
    }

    [Fact]
    public void MarketingMiss_selling_jewelry_peak_under_staffed_floor_still_fails()
    {
        var miss = MarketingMiss.Count(new[] { JewelryMiss(peak: 5, staffedRegisters: 20) });

        Assert.Equal(1, miss.Floor);
        Assert.EndsWith(" status=fail reason=marketing_miss", NightHealth.Line(92, 0, 0, 0, miss.Floor, miss.Cap));
    }

    [Fact]
    public void MarketingMiss_jewelry_keeps_the_capacity_that_served_yesterday()
    {
        MarketingMiss.Reset();
        try
        {
            MarketingMiss.RememberServed("ba:street_eighthstreet 9", 89, 0);
            MarketingMiss.RememberServed("ba:street_eighthstreet 9", 89, 20);
            Assert.Equal(0, MarketingMiss.ServedCap("ba:street_eighthstreet 9", 89, 20));
            Assert.Equal(20, MarketingMiss.ServedCap("ba:street_eighthstreet 9", 90, 20));
        }
        finally
        {
            MarketingMiss.Reset();
        }
    }

    [Fact]
    public void NightHealth_fails_when_mktMissFloor_is_live_and_prints_both_counters()
    {
        Assert.Equal("fail", NightHealth.Status(emptySlots: 0, drinkDry: 0, salesZero: 0, marketingMiss: 1));
        Assert.Equal("marketing_miss", NightHealth.Reason(emptySlots: 0, drinkDry: 0, salesZero: 0, marketingMiss: 1));

        var line = NightHealth.Line(day: 91, emptySlots: 0, drinkDry: 0, salesZero: 0, marketingMiss: 1, mktMissCap: 3);
        Assert.Contains("mktMissFloor=1", line);
        Assert.Contains("mktMissCap=3", line);
        Assert.Contains("marketingMiss=1", line);
        Assert.Contains("status=fail", line);
        Assert.Contains("reason=marketing_miss", line);
        Assert.DoesNotContain("marketingMiss=0", line);
    }

    [Fact]
    public void Chain_fifth_avenue_57_cover_hold_then_staffed_register_clears_miss_floor()
    {
        // Chain: store open → staffed → hourReports peak → 90% floor → marketing hold with evidence → staffed-register capacity → live mktMissFloor
        // Winner: cover hold on the campaign gate (fitted 75); mktMissFloor=0 on one staffed register (20).
        // Harvest: Wanda Tocco save, 1.25.32 day 75 hourReports and $14,548 revenue.
        StoreHealth.Reset();
        var dir = TempDir();
        try
        {
            var health = StoreHealth.Assess(FifthAvenue57Facts(customers: 115, revenue: 14548m));
            Assert.True(health.Open);
            Assert.True(health.Staffed);
            Assert.Equal("allowed", Marketing.Gate(health.Open, health.Staffed));

            var peak = MarketingPeak.Read(hasCompletedDay: true, FifthAvenue57Day75Hours(), spawnPeak: 65);
            Assert.Equal(18, peak.Peak);
            Assert.Equal(MarketingPeak.Actual, peak.PeakSrc);

            var watch = new MarketingWatch();
            var save = new object();
            var held = Marketing.NextUnheld(
                new[] { FifthAvenue57(peak.Peak, health.Customers, health.Revenue, health.Open, health.Staffed) },
                hasLoan: false,
                GameApi.Live(),
                (place, reason) => watch.HoldDue(save, place, reason));
            Assert.False(held.Started);
            Assert.Equal("cover", held.Reason);
            Assert.Equal(68, held.Floor90);

            var heldLine = Marketing.RecordHeld(dir.FullName, held, 76);
            Assert.Contains(" reason=cover peak=18 floor90=68 peakSrc=actual_hourReports ", heldLine);
            Assert.EndsWith(" dailyCost=6000 gain=5798.85", heldLine);

            var staffed = MarketingMiss.StaffedRegisterCap(FifthAvenue57Registers(), FifthAvenue57Shifts());
            var store = FifthAvenue57Miss(peak.Peak, staffed);
            Assert.Equal(20, store.Usable);
            Assert.Contains(" floor90=18 usable=20 staffed=20 fitted=75 miss=false", MarketingMiss.Record(dir.FullName, store, 76));

            var miss = MarketingMiss.Count(new[] { store });
            Assert.Equal(0, miss.Floor);
            Assert.Equal(1, miss.Cap);
            var healthLine = NightHealth.Record(dir.FullName, 76, 0, 0, 0, miss.Floor, miss.Cap);
            Assert.EndsWith(" mktMissFloor=0 mktMissCap=1 status=pass reason=ok", healthLine);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_fifth_avenue_57_peak_17_under_staffed_floor_fails_health()
    {
        // Chain: store open → staffed → hourReports peak → 90% floor → marketing hold with evidence → staffed-register capacity → live mktMissFloor
        // Winner: mktMissFloor=1. Harvest: 1.25.32 day 77 peak 17 and $15,900 revenue.
        StoreHealth.Reset();
        try
        {
            var health = StoreHealth.Assess(FifthAvenue57Facts(customers: 116, revenue: 15900m));
            var peak = MarketingPeak.Read(true, Hours(8, 17, 17, 17, 16, 15, 17, 17), spawnPeak: 65);
            var held = Choose(FifthAvenue57(peak.Peak, health.Customers, health.Revenue, health.Open, health.Staffed));
            Assert.Equal("cover", held.Reason);
            Assert.Equal(6337.76m, held.HeldGain);

            var staffed = MarketingMiss.StaffedRegisterCap(FifthAvenue57Registers(), FifthAvenue57Shifts());
            var miss = MarketingMiss.Count(new[] { FifthAvenue57Miss(peak.Peak, staffed) });
            Assert.Equal(1, miss.Floor);
            Assert.EndsWith(" status=fail reason=marketing_miss", NightHealth.Line(78, 0, 0, 0, miss.Floor, miss.Cap));
        }
        finally
        {
            StoreHealth.Reset();
        }
    }

    [Fact]
    public void Chain_synthetic_a1_gym_start_clears_miss_floor()
    {
        // Chain: store open → staffed → hourReports peak → 90% floor → marketing start with evidence → live mktMissFloor
        // Winner after the synthetic A1 gym reaches the 97 cliff: mktMissFloor=0.
        StoreHealth.Reset();
        var dir = TempDir();
        try
        {
            var health = StoreHealth.Assess(SyntheticA1GymFacts("fixture_a1gym 1"));
            Assert.True(health.Open);
            Assert.True(health.Staffed);

            var peak = MarketingPeak.Read(true, Hours(8, 8, 10, 9), spawnPeak: 12);
            var before = MarketingMiss.Count(new[]
            {
                new MarketingMissStore(BusinessTypes.Gym, 18, peak.Peak, 15, 15, peak.PeakSrc),
            });
            Assert.Equal(1, before.Floor);

            var started = Marketing.Next(
                new[] { SyntheticA1Gym(peak.Peak, health.Customers, health.Revenue, health.Open, health.Staffed) },
                hasLoan: false,
                GameApi.Live());
            Assert.True(started.Started);
            var startLine = Marketing.RecordStart(dir.FullName, started, 90);
            Assert.Contains("marketing.started ", startLine);
            Assert.Contains(" peak=10 floor90=14 peakSrc=actual_hourReports ", startLine);

            var promo = Marketing.Cheapest(75, 18, 1m, 1m).Promotion;
            Assert.Equal(98, promo);
            var after = MarketingMiss.Count(new[]
            {
                new MarketingMissStore(BusinessTypes.Gym, promo, peak.Peak, 15, 15, peak.PeakSrc),
            });
            Assert.Equal(0, after.Floor);
            Assert.EndsWith(" mktMissFloor=0 mktMissCap=0 status=pass reason=ok", NightHealth.Line(91, 0, 0, 0, after.Floor, after.Cap));
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void MarketingPeak_spawn_fallback_is_not_proof_the_store_is_full()
    {
        var read = MarketingPeak.Read(
            hasCompletedDay: false,
            hourReports: null,
            spawnPeak: 75);

        Assert.Equal(MarketingPeak.SpawnFallback, read.PeakSrc);
        Assert.Equal(75, read.Peak);
        Assert.False(read.HasCompletedHistory);
    }

    [Fact]
    public void Chain_day1_spawn_fallback_holds_capacity_with_tagged_source()
    {
        // Chain: store open → staffed → hourReports peak → 90% floor → marketing start or hold with evidence → live mktMissFloor
        // Winner on Day 1 with no completed hourReports: spawn_fallback capacity hold.
        StoreHealth.Reset();
        var dir = TempDir();
        try
        {
            var health = StoreHealth.Assess(SyntheticA1GymFacts("fixture_a1gym 1"));
            Assert.True(health.Open);
            Assert.True(health.Staffed);

            var peak = MarketingPeak.Read(hasCompletedDay: false, hourReports: null, spawnPeak: 14);
            Assert.Equal(MarketingPeak.SpawnFallback, peak.PeakSrc);
            Assert.Equal(14, peak.Peak);

            var held = Marketing.Choose(
                hasLoan: false,
                alreadyActive: false,
                street: "fixture_a1gym",
                number: 1,
                api: GameApi.Live(),
                open: health.Open,
                staffed: health.Staffed,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: peak.Peak,
                usableCap: 15,
                customers: health.Customers,
                revenue: health.Revenue,
                promotionBase: Marketing.PromotionBase,
                peakSrc: peak.PeakSrc,
                spawnPeak: peak.SpawnPeak,
                promo: 18);
            Assert.False(held.Started);
            Assert.Equal("capacity", held.Reason);

            var heldLine = Marketing.RecordHeld(dir.FullName, held, 1);
            Assert.Contains("peak=14", heldLine);
            Assert.Contains("floor90=14", heldLine);
            Assert.Contains("peakSrc=" + MarketingPeak.SpawnFallback, heldLine);
            Assert.Contains("reason=capacity", heldLine);

            var store = new MarketingMissStore(BusinessTypes.Gym, 18, 5, 15, 15, peak.PeakSrc);
            var miss = MarketingMiss.Count(new[] { store });
            Assert.Equal(0, miss.Floor);
            Assert.Equal("", MarketingMiss.Record(dir.FullName, store, 1));
            var healthLine = NightHealth.Line(1, 0, 0, 0, miss.Floor, miss.Cap);
            Assert.Contains("mktMissFloor=0", healthLine);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_jewelry_open_zero_sales_then_first_selling_day_miss()
    {
        // Chain: jewelry rented → empty hourReports → zero-sales skip → first selling day peak under staffed floor → live mktMissFloor
        // Winner on the rent/open days: skip=zero_sales. Winner on the first $16,917.57 day: mktMissFloor=1.
        // Harvest: 1.28.6 cp_04 day 90-92, 8th Street 9, peak=0 then peak=5.
        MarketingMiss.Reset();
        StoreHealth.Reset();
        var dir = TempDir();
        try
        {
            var rentPeak = MarketingPeak.Read(true, Array.Empty<HourVisit>(), spawnPeak: 75);
            Assert.Equal(0, rentPeak.Peak);
            Assert.Equal(MarketingPeak.Actual, rentPeak.PeakSrc);

            MarketingMiss.RememberServed("ba:street_eighthstreet 9", 89, 0);
            var rentCap = MarketingMiss.ServedCap("ba:street_eighthstreet 9", 89, 20);
            Assert.Equal(0, rentCap);

            var rentNight = JewelryMiss(rentPeak.Peak, rentCap, selling: false, staffed: false);
            var rentCount = MarketingMiss.Count(new[] { rentNight });
            Assert.Equal(0, rentCount.Floor);
            Assert.Contains(" skip=g3", MarketingMiss.Record(dir.FullName, rentNight, 90));
            Assert.EndsWith(
                " status=pass reason=ok",
                NightHealth.Record(dir.FullName, 90, 0, 0, 0, rentCount.Floor, rentCount.Cap));

            var openPeak = MarketingPeak.Read(true, Array.Empty<HourVisit>(), spawnPeak: 75);
            var openNight = JewelryMiss(openPeak.Peak, staffedRegisters: 20, selling: false);
            var openCount = MarketingMiss.Count(new[] { openNight });
            Assert.Equal(0, openCount.Floor);
            Assert.Contains(" skip=zero_sales", MarketingMiss.Record(dir.FullName, openNight, 91));
            Assert.EndsWith(
                " status=pass reason=ok",
                NightHealth.Record(dir.FullName, 91, 0, 0, 0, openCount.Floor, openCount.Cap));

            var soldPeak = MarketingPeak.Read(true, Hours(12, 5), spawnPeak: 70);
            Assert.Equal(5, soldPeak.Peak);
            var soldNight = JewelryMiss(soldPeak.Peak, staffedRegisters: 20);
            var soldCount = MarketingMiss.Count(new[] { soldNight });
            Assert.Equal(1, soldCount.Floor);
            Assert.Contains(" peak=5 floor90=18 usable=20 staffed=20 fitted=75 miss=true", MarketingMiss.Record(dir.FullName, soldNight, 92));
            Assert.EndsWith(
                " status=fail reason=marketing_miss",
                NightHealth.Record(dir.FullName, 92, 0, 0, 0, soldCount.Floor, soldCount.Cap));
        }
        finally
        {
            MarketingMiss.Reset();
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_jewelry_first_selling_day_keeps_cover_hold_and_miss_through_off_duty_pulse()
    {
        // Chain: jewelry rented → empty hourReports → zero-sales skip → first selling day peak under staffed floor → live mktMissFloor → off-duty pulse keeps miss and cover hold
        // Winner on the first selling day: cover hold stays; mktMissFloor=1. A later off-duty pulse must not skip=g3 or hold g3.
        // Harvest: 1.28.5.1 cp_04 day 85-86, 8th Street 9, sales=1879.73 peak=1 staffed=20.
        MarketingMiss.Reset();
        StoreHealth.Reset();
        var dir = TempDir();
        try
        {
            MarketingMiss.RememberServed("ba:street_eighthstreet 9", 84, 20);
            var served = MarketingMiss.ServedCap("ba:street_eighthstreet 9", 84, 20);
            Assert.Equal(20, served);

            var soldPeak = MarketingPeak.Read(true, Hours(12, 1), spawnPeak: 70);
            Assert.Equal(1, soldPeak.Peak);

            var morningStaffed = MarketingMiss.NightStaffed(hasRegisters: true, servedCap: served, liveStaffed: true);
            var soldNight = JewelryMiss(soldPeak.Peak, served, selling: true, staffed: morningStaffed);
            var soldCount = MarketingMiss.Count(new[] { soldNight });
            Assert.Equal(1, soldCount.Floor);
            Assert.Contains(
                " peak=1 floor90=18 usable=20 staffed=20 fitted=75 miss=true",
                MarketingMiss.Record(dir.FullName, soldNight, 86));
            Assert.EndsWith(
                " status=fail reason=marketing_miss",
                NightHealth.Record(dir.FullName, 86, 0, 0, 0, soldCount.Floor, soldCount.Cap));

            var watch = new MarketingWatch();
            var save = new object();
            var dayStaffed = MarketingMiss.DayStaffed(hasRegisters: true, todayRegisterCap: 20, liveStaffed: true);
            var held = Marketing.NextUnheld(
                new[] { JewelryFacts(peak: 1, customers: 1, revenue: 1879.73m, staffed: dayStaffed) },
                hasLoan: false,
                GameApi.Live(),
                (place, reason) => watch.HoldDue(save, place, reason));
            Assert.False(held.Started);
            Assert.Equal("cover", held.Reason);
            Assert.Equal(6000m, held.HeldCost);
            watch.MarkHeld(save, "ba:street_eighthstreet 9", held.Reason);
            Assert.Contains("reason=cover", Marketing.RecordHeld(dir.FullName, held, 86));
            Assert.Contains("gain=", Marketing.RecordHeld(dir.FullName, held, 86));

            var offDutyNightStaffed = MarketingMiss.NightStaffed(hasRegisters: true, servedCap: served, liveStaffed: false);
            var offDutyDayStaffed = MarketingMiss.DayStaffed(hasRegisters: true, todayRegisterCap: 20, liveStaffed: false);
            Assert.True(offDutyNightStaffed);
            Assert.True(offDutyDayStaffed);

            var laterNight = JewelryMiss(soldPeak.Peak, served, selling: true, staffed: offDutyNightStaffed);
            var laterCount = MarketingMiss.Count(new[] { laterNight });
            Assert.Equal("", MarketingMiss.SkipReason(laterNight));
            Assert.Equal(1, laterCount.Floor);
            Assert.Contains(" miss=true", MarketingMiss.Record(dir.FullName, laterNight, 86));
            Assert.DoesNotContain(" skip=g3", MarketingMiss.Record(dir.FullName, laterNight, 86));
            Assert.EndsWith(
                " status=fail reason=marketing_miss",
                NightHealth.Record(dir.FullName, 86, 0, 0, 0, laterCount.Floor, laterCount.Cap));

            var laterHold = Marketing.NextUnheld(
                new[] { JewelryFacts(peak: 1, customers: 1, revenue: 1879.73m, staffed: offDutyDayStaffed) },
                hasLoan: false,
                GameApi.Live(),
                (place, reason) => watch.HoldDue(save, place, reason));
            Assert.False(laterHold.Started);
            Assert.NotEqual("g3", laterHold.Reason);
            Assert.False(watch.HoldDue(save, "ba:street_eighthstreet 9", "cover"));
            Assert.True(watch.HoldDue(save, "ba:street_eighthstreet 9", "g3"));
        }
        finally
        {
            MarketingMiss.Reset();
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    private static DirectoryInfo TempDir()
    {
        return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-peak-" + Guid.NewGuid().ToString("N")));
    }

    private static string RecordHeld(MarketingStartPick pick, int day)
    {
        var dir = TempDir();
        try
        {
            return Marketing.RecordHeld(dir.FullName, pick, day);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    private static MarketingStartPick Choose(MarketingStoreFacts store)
    {
        return Marketing.Next(new[] { store }, hasLoan: false, GameApi.Live());
    }

    private static HourVisit[] Hours(int first, params int[] customers)
    {
        var hours = new HourVisit[customers.Length];
        for (var i = 0; i < customers.Length; i++)
        {
            hours[i] = new HourVisit(first + i, customers[i]);
        }

        return hours;
    }

    // ---- Real fixture: Clothing Store 57 5th Avenue, Wanda Tocco cp_04_wh_retail ----

    // Saved hourReports for 1.25.32 day 75 (115 customers, $14,548).
    private static HourVisit[] FifthAvenue57Day75Hours()
    {
        return Hours(8, 16, 17, 16, 17, 18, 15, 16);
    }

    private static MarketingStoreFacts FifthAvenue57(
        int peak,
        int customers,
        decimal revenue,
        bool open = true,
        bool staffed = true)
    {
        return new MarketingStoreFacts(
            "ba:street_fifthavenue",
            57,
            open,
            staffed,
            alreadyActive: false,
            squareMeters: 1000,
            traffic: 43,
            reachMultiplier: 1m,
            strength: 1m,
            peak,
            usableCap: 75,
            customers,
            revenue,
            promotionBase: 0.75m,
            peakSrc: MarketingPeak.Actual,
            spawnPeak: 65,
            promo: 43);
    }

    private static RegisterSeat[] FifthAvenue57Registers()
    {
        var cap = RegisterScale.CapEach(RegisterScale.RegisterItem);
        return new[]
        {
            new RegisterSeat("reg1", cap),
            new RegisterSeat("reg2", cap),
            new RegisterSeat("reg3", cap),
            new RegisterSeat("reg4", cap),
        };
    }

    // Saved schedule: one cashier, one cleaner, two guards.
    private static RegisterShift[] FifthAvenue57Shifts()
    {
        return new[]
        {
            new RegisterShift("cleaning", "cleaner", 8, 15),
            new RegisterShift("locker1", "guard1", 8, 15),
            new RegisterShift("locker2", "guard2", 15, 22),
            new RegisterShift("reg1", "cashier", 8, 15),
        };
    }

    private static MarketingMissStore FifthAvenue57Miss(int peak, int staffedRegisters)
    {
        return new MarketingMissStore(
            BusinessTypes.ClothingStore, 43, peak, 75, 75, MarketingPeak.Actual,
            staffedRegisters, "ba:street_fifthavenue", 57);
    }

    // Harvest: 1.28.6 8th Street 9 jewelry flagship, promo 37, fitted 75, one staffed register.
    private static MarketingMissStore JewelryMiss(
        int peak,
        int staffedRegisters,
        bool selling = true,
        bool staffed = true,
        bool open = true)
    {
        return new MarketingMissStore(
            BusinessTypes.JewelryStore, 37, peak, 75, 75, MarketingPeak.Actual,
            staffedRegisters, "ba:street_eighthstreet", 9, "", selling, staffed, open);
    }

    private static MarketingStoreFacts JewelryFacts(
        int peak,
        int customers,
        decimal revenue,
        bool open = true,
        bool staffed = true)
    {
        return new MarketingStoreFacts(
            "ba:street_eighthstreet",
            9,
            open,
            staffed,
            alreadyActive: false,
            squareMeters: 1000,
            traffic: 43,
            reachMultiplier: 1m,
            strength: 1m,
            peak,
            usableCap: 75,
            customers,
            revenue,
            promotionBase: 0.75m,
            peakSrc: MarketingPeak.Actual,
            spawnPeak: 70,
            promo: 37);
    }

    private static StoreFacts FifthAvenue57Facts(int customers, decimal revenue)
    {
        return new StoreFacts(
            "ba:street_fifthavenue 57",
            temporarilyClosed: false,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed: true,
            cleanerStaffed: true,
            staffSatisfaction: 80f,
            scheduledOpen: true,
            dailyCustomers: customers,
            dailyRevenue: revenue,
            recentOpenDayProfits: new[] { 8257m, 7736m, 8626m },
            businessType: BusinessTypes.ClothingStore);
    }

    // Doctrine 07 Day 90 audit as written, before staffed-register capacity.
    private static MarketingMissStore[] Day90Stores()
    {
        return new[]
        {
            new MarketingMissStore(BusinessTypes.ClothingStore, promo: 43, peak: 19, fitted: 75, building: 75, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.LawFirm, promo: 40, peak: 45, fitted: 50, building: 50, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Gym, promo: 35, peak: 29, fitted: 30, building: 30, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Gym, promo: 47, peak: 30, fitted: 30, building: 30, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Gym, promo: 100, peak: 15, fitted: 15, building: 15, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Headquarters, promo: 0, peak: 0, fitted: 0, building: 0, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Factory, promo: 0, peak: 0, fitted: 0, building: 0, peakSrc: MarketingPeak.Actual),
            new MarketingMissStore(BusinessTypes.Warehouse, promo: 0, peak: 0, fitted: 0, building: 0, peakSrc: MarketingPeak.Actual),
        };
    }

    // ---- Synthetic fixture: A1 gym (75 m2, 15 cap) whose $350 mix clears cover ----

    private static MarketingStoreFacts SyntheticA1Gym(
        int peak,
        int customers = 191,
        decimal revenue = 4660.4m,
        bool open = true,
        bool staffed = true)
    {
        return new MarketingStoreFacts(
            "fixture_a1gym",
            1,
            open,
            staffed,
            alreadyActive: false,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak,
            usableCap: 15,
            customers,
            revenue,
            promotionBase: Marketing.PromotionBase,
            peakSrc: MarketingPeak.Actual,
            spawnPeak: 12,
            promo: 18);
    }

    private static StoreFacts SyntheticA1GymFacts(string place)
    {
        return new StoreFacts(
            place,
            temporarilyClosed: false,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed: false,
            cleanerStaffed: true,
            staffSatisfaction: 80f,
            scheduledOpen: true,
            dailyCustomers: 191,
            dailyRevenue: 4660.4m,
            recentOpenDayProfits: new[] { 100m, 100m, 100m },
            businessType: BusinessTypes.Gym,
            completeWorkstations: Modes.GymDesks,
            stationRequired: false);
    }
}
