using System;
using System.Collections.Generic;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class MarketingTests
{
    [Fact]
    public void Marketing_starts_when_daily_cost_is_under_cover_and_names_the_start_call()
    {
        var api = GameApi.Live();
        var started = Marketing.Start(
            dailyCost: 100m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_seventhavenue",
            number: 26,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordStart(dir.FullName, started, 1);
            var again = Marketing.RecordStart(dir.FullName, started, 1);

            Assert.True(started.Started);
            Assert.Equal(Marketing.MarketingCover, 0.5m);
            Assert.Equal(100m, started.DailyCost);
            Assert.Equal(Marketing.StarterType, started.Type);
            Assert.Equal("ba:street_seventhavenue", started.Street);
            Assert.Equal(26, started.Number);
            Assert.Equal("Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet", started.Call);
            Assert.Equal(started.Call, api.Call("marketing start"));
            Assert.Equal(
                "marketing.started version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=26 type=" + Marketing.StarterType
                    + " dailyCost=100 call=" + started.Call
                    + " peak=0 floor90=0 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=0",
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.started ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_stops_an_active_campaign_and_names_the_stop_call()
    {
        var api = GameApi.Live();
        var stopped = Marketing.Stop(
            alreadyActive: true,
            street: "ba:street_seventhavenue",
            number: 26,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordStop(dir.FullName, stopped, 2);

            Assert.True(stopped.Stopped);
            Assert.Equal("ba:street_seventhavenue", stopped.Street);
            Assert.Equal(26, stopped.Number);
            Assert.Equal("UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency", stopped.Call);
            Assert.Equal(stopped.Call, api.Call("marketing stop"));
            Assert.Equal(
                "marketing.stopped version=" + LoadLog.Version
                    + " day=2 street=ba:street_seventhavenue number=26 call=" + stopped.Call,
                written);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.stopped ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_skips_a_cover_miss_a_second_start_and_a_blank_stop()
    {
        var api = GameApi.Live();
        var miss = Marketing.Start(
            dailyCost: 200m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_a",
            number: 1,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var atCover = Marketing.Start(
            dailyCost: 150m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_a",
            number: 1,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var again = Marketing.Start(
            dailyCost: 100m,
            gain: 300m,
            alreadyActive: true,
            street: "ba:street_a",
            number: 1,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var noCall = Marketing.Start(
            dailyCost: 100m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_a",
            number: 1,
            type: Marketing.StarterType,
            api: null,
            open: true,
            staffed: true);
        var blankStop = Marketing.Stop(alreadyActive: false, street: "ba:street_a", number: 1, api);
        var noStopCall = Marketing.Stop(alreadyActive: true, street: "ba:street_a", number: 1, api: null);

        Assert.False(miss.Started);
        Assert.False(atCover.Started);
        Assert.False(again.Started);
        Assert.False(noCall.Started);
        Assert.False(blankStop.Stopped);
        Assert.Equal("", blankStop.Call);
        Assert.False(noStopCall.Stopped);
    }

    [Fact]
    public void Marketing_a_cost_just_under_cover_starts_and_zero_gain_does_not()
    {
        var api = GameApi.Live();
        var under = Marketing.Start(
            dailyCost: 149.99m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_b",
            number: 2,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var zeroGain = Marketing.Start(
            dailyCost: 1m,
            gain: 0m,
            alreadyActive: false,
            street: "ba:street_b",
            number: 2,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);
        var blankStreet = Marketing.Start(
            dailyCost: 100m,
            gain: 300m,
            alreadyActive: false,
            street: "",
            number: 2,
            type: Marketing.StarterType,
            api,
            open: true,
            staffed: true);

        Assert.True(under.Started);
        Assert.Equal(149.99m, under.DailyCost);
        Assert.False(zeroGain.Started);
        Assert.False(blankStreet.Started);
    }

    [Fact]
    public void Marketing_stays_off_until_g1_and_g3_and_g1_wins_when_both_fail()
    {
        var api = GameApi.Live();
        var closed = Start(api, open: false, staffed: true);
        var unstaffed = Start(api, open: true, staffed: false);
        var both = Start(api, open: false, staffed: false);
        var ready = Start(api, open: true, staffed: true);

        Assert.False(closed.Started);
        Assert.Equal("g1", closed.Reason);
        Assert.False(unstaffed.Started);
        Assert.Equal("g3", unstaffed.Reason);
        Assert.False(both.Started);
        Assert.Equal("g1", both.Reason);
        Assert.True(ready.Started);
        Assert.Equal("allowed", ready.Reason);
    }

    [Fact]
    public void Marketing_holds_when_the_office_schedule_is_closed_today()
    {
        // Harvest: 1.25.20 cp_03 day 41. Law Firm 53 4th Avenue was not
        // temporarily closed, G1 stayed true, marketing.started Saturday,
        // spend.store sales=0 marketing=3000, Walk-Soak alarm_unstaffed_mkt.
        Assert.Equal(5, StoreHealth.GameWeekdayZeroMon(41));
        Assert.False(StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: false));
        Assert.True(Marketing.DoorOpen(open: true, scheduledOpen: true));
        Assert.False(Marketing.DoorOpen(open: true, scheduledOpen: false));
        Assert.False(Marketing.DoorOpen(open: false, scheduledOpen: true));
        var weekend = Marketing.Quote(
            Marketing.DoorOpen(open: true, scheduledOpen: false),
            staffed: true,
            alreadyActive: false);
        Assert.Equal("g1", weekend.Reason);
        var started = Marketing.Start(
            dailyCost: 3000m,
            gain: 8000m,
            alreadyActive: false,
            street: "ba:street_fourthavenue",
            number: 53,
            type: "SmallBillboard+MediumBillboard",
            api: GameApi.Live(),
            open: Marketing.DoorOpen(open: true, scheduledOpen: false),
            staffed: true);
        Assert.False(started.Started);
        Assert.Equal("g1", started.Reason);
    }

    [Fact]
    public void Chain_law_firm_weekend_closed_schedule_holds_marketing()
    {
        // Chain: gym cap → office diploma → law firm open → weekday G1 → Saturday schedule closed → morning health dump → marketing hold g1 → no campaign
        // Winner on Saturday: DoorOpen is false even when the office is not temporarily closed.
        Assert.True(StoreHealth.DumpDue(day: 27, lastDumpDay: 26));
        WinRun.ClearPending();
        Assert.True(SchedulePolicy.IsOffice(BusinessTypes.LawFirm));
        var hours = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, stage: 1);
        Assert.False(hours.IsDayOpen(5));
        Assert.False(hours.IsDayOpen(6));
        Assert.True(hours.IsDayOpen(0));
        var saturday = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: hours.IsDayOpen(5));
        Assert.False(saturday);
        var health = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_fourthavenue 53",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 100f,
                scheduledOpen: saturday,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { 12650.18m },
                businessType: BusinessTypes.LawFirm));
        Assert.True(health.Open);
        Assert.False(health.ScheduledOpen);
        Assert.Equal(
            "g1",
            Marketing.Gate(Marketing.DoorOpen(health.Open, health.ScheduledOpen), health.Staffed));
        Assert.Contains("g1=false", StoreHealth.Line(health));
        Assert.False(StoreHealth.DumpDue(day: 27, lastDumpDay: 27));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_store_open_staffed_marketing_allowed()
    {
        // Chain: store open → staffed → marketing allowed
        var health = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: true));
        Assert.True(health.Open);
        Assert.True(health.Staffed);

        var quote = Marketing.Quote(health.Open, health.Staffed, alreadyActive: false);
        Assert.Equal("allowed", quote.Reason);
        Assert.Equal(Marketing.StarterCost, quote.Cost);
        Assert.Equal(Marketing.StarterGain, quote.Gain);

        var run = Run.Decide(QuietRun(quote.Cost, quote.Gain));
        Assert.Equal("marketing", run.Action);

        var started = Marketing.Start(
            quote.Cost,
            quote.Gain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            type: Marketing.StarterType,
            GameApi.Live(),
            health.Open,
            health.Staffed);
        Assert.Equal("allowed", started.Reason);
        Assert.True(started.Started);
        Assert.Equal("Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet", started.Call);
    }

    [Fact]
    public void Marketing_a_missing_loan_does_not_change_the_gate()
    {
        var api = GameApi.Live();
        var withLoan = Marketing.Consider(
            hasLoan: true,
            dailyCost: Marketing.StarterCost,
            gain: Marketing.StarterGain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 41,
            type: Marketing.StarterType,
            api,
            open: false,
            staffed: false);
        var noLoan = Marketing.Consider(
            hasLoan: false,
            dailyCost: Marketing.StarterCost,
            gain: Marketing.StarterGain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 41,
            type: Marketing.StarterType,
            api,
            open: false,
            staffed: false);

        Assert.Equal("g1", withLoan.Reason);
        Assert.Equal(withLoan.Reason, noLoan.Reason);
        Assert.False(noLoan.Started);
    }

    [Fact]
    public void Chain_no_loan_closed_door_holds_and_open_staffed_store_starts()
    {
        // Chain: store open → staffed → marketing allowed
        // Winner with no loan and both gates down: g1
        var shut = StoreHealth.Assess(GymFacts(temporarilyClosed: true, cleanerStaffed: false));
        Assert.False(shut.Open);
        Assert.False(shut.Staffed);

        var heldQuote = Marketing.Quote(shut.Open, shut.Staffed, alreadyActive: false);
        Assert.Equal("g1", heldQuote.Reason);
        Assert.Equal(0m, heldQuote.Cost);

        var held = Marketing.Consider(
            hasLoan: false,
            heldQuote.Cost,
            heldQuote.Gain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 41,
            type: Marketing.StarterType,
            GameApi.Live(),
            shut.Open,
            shut.Staffed);
        Assert.Equal("g1", held.Reason);
        Assert.False(held.Started);
        Assert.Equal("tax", Run.Decide(QuietRun(heldQuote.Cost, heldQuote.Gain, taxDue: 40m)).Action);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = Marketing.RecordHeld(dir.FullName, held, 2);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=2 street=ba:street_thirdstreet number=41 reason=g1"
                    + " peak=0 floor90=0 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=0",
                line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }

        var open = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: true));
        Assert.True(open.Open);
        Assert.True(open.Staffed);
        var quote = Marketing.Quote(open.Open, open.Staffed, alreadyActive: false);
        var started = Marketing.Consider(
            hasLoan: false,
            quote.Cost,
            quote.Gain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 41,
            type: Marketing.StarterType,
            GameApi.Live(),
            open.Open,
            open.Staffed);
        Assert.Equal("allowed", started.Reason);
        Assert.True(started.Started);
        Assert.Equal("marketing", Run.Decide(QuietRun(quote.Cost, quote.Gain)).Action);
    }

    [Fact]
    public void Marketing_gate_beats_cover_and_a_hold_is_logged_once()
    {
        var api = GameApi.Live();
        var closedOverCover = Marketing.Start(
            dailyCost: 200m,
            gain: 300m,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            type: Marketing.StarterType,
            api,
            open: false,
            staffed: false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordHeld(dir.FullName, closedOverCover, 2);
            var again = Marketing.RecordHeld(dir.FullName, closedOverCover, 2);

            Assert.False(closedOverCover.Started);
            Assert.Equal("g1", closedOverCover.Reason);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=2 street=ba:street_thirdstreet number=35 reason=g1"
                    + " peak=0 floor90=0 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=0",
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.held ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_unstaffed_store_holds_marketing_and_tax_wins()
    {
        // Chain: store open → unstaffed → marketing held → tax
        var health = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: false));
        Assert.True(health.Open);
        Assert.False(health.Staffed);

        var quote = Marketing.Quote(health.Open, health.Staffed, alreadyActive: false);
        Assert.Equal("g3", quote.Reason);
        Assert.Equal(0m, quote.Cost);
        Assert.Equal(0m, quote.Gain);

        var run = Run.Decide(QuietRun(quote.Cost, quote.Gain, taxDue: 40m));
        Assert.Equal("tax", run.Action);

        var started = Marketing.Start(
            Marketing.StarterCost,
            Marketing.StarterGain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            type: Marketing.StarterType,
            GameApi.Live(),
            health.Open,
            health.Staffed);
        Assert.Equal("g3", started.Reason);
        Assert.False(started.Started);
    }

    [Fact]
    public void Marketing_an_active_open_store_quotes_no_second_campaign()
    {
        var quote = Marketing.Quote(open: true, staffed: true, alreadyActive: true);
        var started = Marketing.Start(
            Marketing.StarterCost,
            Marketing.StarterGain,
            alreadyActive: true,
            street: "ba:street_thirdstreet",
            number: 35,
            type: Marketing.StarterType,
            GameApi.Live(),
            open: true,
            staffed: true);
        var run = Run.Decide(QuietRun(quote.Cost, quote.Gain, taxDue: 40m));

        Assert.Equal(0m, quote.Cost);
        Assert.Equal(0m, quote.Gain);
        Assert.Equal("", quote.Reason);
        Assert.False(started.Started);
        Assert.Equal("", started.Reason);
        Assert.Equal("tax", run.Action);
    }

    [Fact]
    public void Chain_remembered_health_is_what_marketing_reads()
    {
        // Chain: store open → staffed → store.health → marketing allowed
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var health = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(health.Open);
            Assert.True(health.Staffed);

            var lines = StoreHealth.RecordMany(dir.FullName, new[] { health });
            var row = StoreHealth.Latest(health.Place);
            Assert.NotNull(row);
            Assert.Contains("g1=true", lines[0]);
            Assert.Contains("g3=true", lines[0]);
            Assert.True(row!.Open);
            Assert.True(row.Staffed);

            var quote = Marketing.Quote(row.Open, row.Staffed, alreadyActive: false);
            Assert.Equal("allowed", quote.Reason);
            Assert.Equal("marketing", Run.Decide(QuietRun(quote.Cost, quote.Gain)).Action);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_cliff_names_small_and_medium_internet_when_both_mixes_clear_97()
    {
        var mix = Marketing.Cheapest(75, 18, 1m, 1m);
        var internet = Marketing.PromotionTotal(75, 18, 1m, 1m, 60);
        var billboard = Marketing.PromotionTotal(75, 18, 1m, 1m, 100);

        Assert.True(internet >= Marketing.Cliff);
        Assert.True(billboard >= Marketing.Cliff);
        Assert.Equal(98, internet);
        Assert.Equal(100, billboard);
        Assert.True(mix.Chosen);
        Assert.Equal("SmallInternet+MediumInternet", mix.Types);
        Assert.Equal(350m, mix.DailyCost);
        Assert.Equal(98, mix.Promotion);
    }

    [Fact]
    public void Marketing_m1_at_40_traffic_names_large_billboard_when_the_cheaper_mix_is_short()
    {
        var shortMix = Marketing.PromotionTotal(1000, 40, 1m, 1m, 470);
        var mix = Marketing.Cheapest(1000, 40, 1m, 1m);

        Assert.Equal(87, shortMix);
        Assert.True(shortMix < Marketing.Cliff);
        Assert.Equal("LargeBillboard", mix.Types);
        Assert.Equal(6000m, mix.DailyCost);
        Assert.Equal(100, mix.Promotion);
    }

    [Fact]
    public void Marketing_d2_at_50_traffic_names_medium_internet_and_the_small_billboard()
    {
        var mix = Marketing.Cheapest(285, 50, 1m, 1m);

        Assert.Equal("MediumInternet+SmallBillboard", mix.Types);
        Assert.Equal(750m, mix.DailyCost);
        Assert.Equal(99, mix.Promotion);
    }

    [Fact]
    public void Marketing_a_cost_equal_to_half_the_gain_holds_and_a_larger_gain_starts_the_cliff()
    {
        var api = GameApi.Live();
        var exact = 4445m / 6m;
        var gain = Marketing.ProjectGain(1, exact, 18, 98, Marketing.PromotionBase);
        var held = ChooseA1(api, customers: 1, revenue: exact, peak: 10, cap: 15);
        var started = ChooseA1(api, customers: 1, revenue: exact + 1m, peak: 10, cap: 15);

        Assert.Equal(700m, gain);
        Assert.False(held.Started);
        Assert.Equal("cover", held.Reason);
        Assert.True(started.Started);
        Assert.Equal("allowed", started.Reason);
        Assert.Equal("SmallInternet+MediumInternet", started.Type);
    }

    [Fact]
    public void Marketing_peak_on_the_90_percent_line_holds_capacity_and_one_under_starts()
    {
        var api = GameApi.Live();
        var onLine = ChooseA1(api, customers: 191, revenue: 4660.4m, peak: 14, cap: 15);
        var under = ChooseA1(api, customers: 191, revenue: 4660.4m, peak: 13, cap: 15);

        Assert.False(onLine.Started);
        Assert.Equal("capacity", onLine.Reason);
        Assert.True(under.Started);
        Assert.Equal("SmallInternet+MediumInternet", under.Type);
        Assert.Equal(350m, under.DailyCost);
    }

    [Fact]
    public void Chain_staffed_store_knapsack_mix_roi_gate_marketing_started()
    {
        // Chain: staffed store → knapsack mix → ROI gate → marketing.started
        var health = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: true));
        Assert.True(health.Open);
        Assert.True(health.Staffed);
        Assert.Equal(191, health.Customers);
        Assert.Equal(4660.4m, health.Revenue);

        var mix = Marketing.Cheapest(75, 18, 1m, 1m);
        Assert.Equal("SmallInternet+MediumInternet", mix.Types);
        Assert.Equal(98, mix.Promotion);
        Assert.Equal(350m, mix.DailyCost);

        var quote = Marketing.QuoteSite(
            health.Open,
            health.Staffed,
            alreadyActive: false,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 10,
            usableCap: 15,
            customers: health.Customers,
            revenue: health.Revenue,
            promotionBase: Marketing.PromotionBase);
        Assert.Equal("allowed", quote.Reason);
        Assert.Equal(mix.Types, quote.Type);
        Assert.Equal(mix.DailyCost, quote.Cost);
        Assert.Equal(
            Marketing.ProjectGain(health.Customers, health.Revenue, 18, mix.Promotion, Marketing.PromotionBase),
            quote.Gain);
        Assert.True(quote.Cost < quote.Gain * Marketing.MarketingCover);
        Assert.Equal("marketing", Run.Decide(QuietRun(quote.Cost, quote.Gain)).Action);

        var started = Marketing.Choose(
            hasLoan: false,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            api: GameApi.Live(),
            open: health.Open,
            staffed: health.Staffed,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 10,
            usableCap: 15,
            customers: health.Customers,
            revenue: health.Revenue,
            promotionBase: Marketing.PromotionBase);
        var withLoan = Marketing.Choose(
            hasLoan: true,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            api: GameApi.Live(),
            open: health.Open,
            staffed: health.Staffed,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 10,
            usableCap: 15,
            customers: health.Customers,
            revenue: health.Revenue,
            promotionBase: Marketing.PromotionBase);
        Assert.True(started.Started);
        Assert.Equal("allowed", started.Reason);
        Assert.Equal(mix.Types, started.Type);
        Assert.Equal(350m, started.DailyCost);
        Assert.Equal(started.Type, withLoan.Type);
        Assert.Equal(started.Reason, withLoan.Reason);
        Assert.Equal("Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet", started.Call);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordStart(dir.FullName, started, 4);
            Assert.Equal(
                "marketing.started version=" + LoadLog.Version
                    + " day=4 street=ba:street_thirdstreet number=35 type=SmallInternet+MediumInternet"
                    + " dailyCost=350 call=" + started.Call
                    + " peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_staffed_store_at_the_capacity_line_holds_and_tax_wins()
    {
        // Chain: staffed store → knapsack mix → ROI gate → marketing.held
        // Winner at the 90% line: capacity
        var health = StoreHealth.Assess(GymFacts(temporarilyClosed: false, cleanerStaffed: true));
        Assert.True(health.Open);
        Assert.True(health.Staffed);

        var mix = Marketing.Cheapest(75, 18, 1m, 1m);
        Assert.Equal("SmallInternet+MediumInternet", mix.Types);
        Assert.True(mix.Promotion >= Marketing.Cliff);

        var quote = Marketing.QuoteSite(
            health.Open,
            health.Staffed,
            alreadyActive: false,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 14,
            usableCap: 15,
            customers: health.Customers,
            revenue: health.Revenue,
            promotionBase: Marketing.PromotionBase);
        Assert.Equal("capacity", quote.Reason);
        Assert.Equal(0m, quote.Cost);
        Assert.Equal(0m, quote.Gain);
        Assert.Equal("tax", Run.Decide(QuietRun(quote.Cost, quote.Gain, taxDue: 40m)).Action);

        var held = Marketing.Choose(
            hasLoan: false,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            api: GameApi.Live(),
            open: health.Open,
            staffed: health.Staffed,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 14,
            usableCap: 15,
            customers: health.Customers,
            revenue: health.Revenue,
            promotionBase: Marketing.PromotionBase);
        Assert.False(held.Started);
        Assert.Equal("capacity", held.Reason);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordHeld(dir.FullName, held, 4);
            var again = Marketing.RecordHeld(dir.FullName, held, 4);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=4 street=ba:street_thirdstreet number=35 reason=capacity"
                    + " peak=14 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
            Assert.Equal(written, again);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_a_ready_later_store_starts_its_own_campaign()
    {
        var api = GameApi.Live();
        var owned = new[]
        {
            OwnedA1("ba:street_thirdstreet", 35, alreadyActive: true),
            OwnedA1("ba:street_ninthavenue", 4, alreadyActive: false),
        };

        var next = Marketing.Next(owned, hasLoan: false, api);

        Assert.True(next.Started);
        Assert.Equal("allowed", next.Reason);
        Assert.Equal("ba:street_ninthavenue", next.Street);
        Assert.Equal(4, next.Number);
        Assert.Equal("SmallInternet+MediumInternet", next.Type);
        Assert.Equal(350m, next.DailyCost);
        Assert.Equal("Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet", next.Call);
    }

    [Fact]
    public void Marketing_two_ready_stores_start_the_first_owned_store()
    {
        var next = Marketing.Next(
            new[]
            {
                OwnedA1("ba:street_thirdstreet", 35, alreadyActive: false),
                OwnedA1("ba:street_ninthavenue", 4, alreadyActive: false),
            },
            hasLoan: false,
            GameApi.Live());

        Assert.True(next.Started);
        Assert.Equal("ba:street_thirdstreet", next.Street);
        Assert.Equal(35, next.Number);
    }

    [Fact]
    public void MarketingWatch_a_later_store_stays_due_after_the_first_store_starts()
    {
        var watch = new MarketingWatch();
        var save = new object();

        Assert.True(watch.StartDue(save, "ba:street_thirdstreet 35"));
        watch.MarkStarted(save, "ba:street_thirdstreet 35");

        Assert.False(watch.StartDue(save, "ba:street_thirdstreet 35"));
        Assert.True(watch.StartDue(save, "ba:street_ninthavenue 4"));
    }

    [Fact]
    public void MarketingWatch_start_is_due_again_after_a_weekend_stop()
    {
        // Harvest: 1.25.21 cp_03 day 52. Law Firm campaign started day 44,
        // Saturday day 48 marketing.stopped, then Monday sales with marketing=0
        // because StartDue stayed latched after the stop.
        var watch = new MarketingWatch();
        var save = new object();
        const string place = "ba:street_fourthavenue 53";

        watch.MarkStarted(save, place);
        Assert.False(watch.StartDue(save, place));
        watch.MarkStopped(save, place);
        Assert.True(watch.StartDue(save, place));
    }

    [Fact]
    public void Chain_law_firm_saturday_stop_then_monday_start_is_due()
    {
        // Chain: law firm campaign live → Saturday schedule closed → marketing.stopped → Monday door open → StartDue again
        // Winner on Monday: StartDue is true after Saturday stop, so the campaign can restart.
        WinRun.ClearPending();
        Assert.True(SchedulePolicy.IsOffice(BusinessTypes.LawFirm));
        var hours = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, stage: 1);
        Assert.False(hours.IsDayOpen(5));
        Assert.True(hours.IsDayOpen(0));
        var saturday = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: hours.IsDayOpen(5));
        var monday = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: hours.IsDayOpen(0));
        Assert.False(saturday);
        Assert.True(monday);
        Assert.Equal(
            "g1",
            Marketing.Gate(Marketing.DoorOpen(open: true, scheduledOpen: saturday), staffed: true));
        Assert.Equal(
            "allowed",
            Marketing.Gate(Marketing.DoorOpen(open: true, scheduledOpen: monday), staffed: true));

        var watch = new MarketingWatch();
        var save = new object();
        const string place = "ba:street_fourthavenue 53";
        watch.MarkStarted(save, place);
        watch.MarkStopped(save, place);
        Assert.True(watch.StartDue(save, place));
        WinRun.ClearPending();
    }

    [Fact]
    public void MarketingWatch_cover_hold_is_due_again_after_a_weekend_g1_hold()
    {
        // Harvest: 1.25.21 cp_03 day 30. Law Firm held cover on day 23, then
        // Saturday g1. Tuesday cover stayed silent, last hold stayed g1, and
        // Walk-Soak failed alarm_selling_no_mkt.
        var watch = new MarketingWatch();
        var save = new object();
        const string place = "ba:street_fourthavenue 53";

        Assert.True(watch.HoldDue(save, place, "cover"));
        watch.MarkHeld(save, place, "cover");
        Assert.False(watch.HoldDue(save, place, "cover"));

        Assert.True(watch.HoldDue(save, place, "g1"));
        watch.MarkHeld(save, place, "g1");
        Assert.False(watch.HoldDue(save, place, "g1"));
        Assert.True(watch.HoldDue(save, place, "cover"));
    }

    [Fact]
    public void Chain_law_firm_weekend_g1_then_weekday_cover_hold_is_logged_again()
    {
        // Chain: law firm weekday cover hold → Saturday schedule closed → morning health dump → marketing hold g1 → Monday door open → weekday cover hold logged again
        // Winner on Tuesday: cover is due again after Saturday g1, so Walk-Soak sees a MarketingHolds reason.
        WinRun.ClearPending();
        Assert.True(SchedulePolicy.IsOffice(BusinessTypes.LawFirm));
        var hours = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, stage: 1);
        Assert.True(hours.IsDayOpen(0));
        Assert.False(hours.IsDayOpen(5));
        var saturday = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: hours.IsDayOpen(5));
        var monday = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: hours.IsDayOpen(0));
        Assert.False(saturday);
        Assert.True(monday);

        var weekend = Marketing.Quote(
            Marketing.DoorOpen(open: true, scheduledOpen: saturday),
            staffed: true,
            alreadyActive: false);
        Assert.Equal("g1", weekend.Reason);

        var weekday = Marketing.QuoteSite(
            Marketing.DoorOpen(open: true, scheduledOpen: monday),
            staffed: true,
            alreadyActive: false,
            squareMeters: 350,
            traffic: 52,
            reachMultiplier: 1m,
            strength: 0.5m,
            peak: 8,
            usableCap: 30,
            customers: 63,
            revenue: 8631m,
            promotionBase: Marketing.PromotionBase);
        Assert.Equal("cover", weekday.Reason);

        var watch = new MarketingWatch();
        var save = new object();
        const string place = "ba:street_fourthavenue 53";
        watch.MarkHeld(save, place, "cover");
        watch.MarkHeld(save, place, "g1");
        Assert.True(watch.HoldDue(save, place, weekday.Reason));

        var owned = new[]
        {
            new MarketingStoreFacts(
                "ba:street_fourthavenue",
                53,
                open: Marketing.DoorOpen(open: true, scheduledOpen: monday),
                staffed: true,
                alreadyActive: false,
                squareMeters: 350,
                traffic: 52,
                reachMultiplier: 1m,
                strength: 0.5m,
                peak: 8,
                usableCap: 30,
                customers: 63,
                revenue: 8631m),
        };
        var due = Marketing.NextUnheld(
            owned,
            hasLoan: false,
            GameApi.Live(),
            (holdPlace, reason) => watch.HoldDue(save, holdPlace, reason));
        Assert.False(due.Started);
        Assert.Equal("cover", due.Reason);
        Assert.Equal("ba:street_fourthavenue", due.Street);
        Assert.Equal(53, due.Number);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordHeld(dir.FullName, due, 30);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=30 street=ba:street_fourthavenue number=53 reason=cover"
                    + " peak=8 floor90=27 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=30"
                    + " dailyCost=2850 gain=3272.99",
                written);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_store_n_ready_g1_g3_mix_marketing_started()
    {
        // Chain: store N ready → G1+G3 → mix → marketing.started
        // Winner when store 2 is ready and store 1 already has a campaign: store 2 start
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var store1 = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            var store2 = StoreHealth.Assess(GymFactsAt("ba:street_ninthavenue 4", temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(store1.Ready);
            Assert.True(store2.Ready);
            Assert.True(store2.Open);
            Assert.True(store2.Staffed);
            Assert.Equal("allowed", Marketing.Gate(store2.Open, store2.Staffed));

            var mix = Marketing.Cheapest(75, 18, 1m, 1m);
            Assert.Equal("SmallInternet+MediumInternet", mix.Types);
            Assert.Equal(98, mix.Promotion);
            Assert.Equal(350m, mix.DailyCost);

            StoreHealth.RecordMany(dir.FullName, new[] { store1, store2 });
            var latest1 = StoreHealth.Latest(store1.Place);
            var latest2 = StoreHealth.Latest(store2.Place);
            Assert.NotNull(latest1);
            Assert.NotNull(latest2);
            Assert.True(latest2!.Open);
            Assert.True(latest2.Staffed);

            var owned = new[]
            {
                OwnedFrom(latest1!, "ba:street_thirdstreet", 35, alreadyActive: true),
                OwnedFrom(latest2, "ba:street_ninthavenue", 4, alreadyActive: false),
            };
            var quote = Marketing.QuoteSite(
                latest2.Open,
                latest2.Staffed,
                alreadyActive: false,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 10,
                usableCap: 15,
                customers: latest2.Customers,
                revenue: latest2.Revenue,
                promotionBase: Marketing.PromotionBase);
            Assert.Equal("allowed", quote.Reason);
            Assert.Equal(mix.Types, quote.Type);
            Assert.Equal(mix.DailyCost, quote.Cost);
            Assert.Equal("marketing", Run.Decide(QuietRun(quote.Cost, quote.Gain)).Action);

            var started = Marketing.Next(owned, hasLoan: false, GameApi.Live());
            Assert.True(started.Started);
            Assert.Equal("allowed", started.Reason);
            Assert.Equal("ba:street_ninthavenue", started.Street);
            Assert.Equal(4, started.Number);
            Assert.Equal(mix.Types, started.Type);
            Assert.Equal(mix.DailyCost, started.DailyCost);
            Assert.Equal("Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet", started.Call);
            Assert.NotEqual("ba:street_thirdstreet", started.Street);

            var written = Marketing.RecordStart(dir.FullName, started, 10);
            Assert.Equal(
                "marketing.started version=" + LoadLog.Version
                    + " day=10 street=ba:street_ninthavenue number=4 type=" + mix.Types
                    + " dailyCost=350 call=" + started.Call
                    + " peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_store_three_ready_starts_after_store_two_campaigns()
    {
        // Chain: store N ready → G1+G3 → mix → marketing.started
        // Winner when store 3 is ready and stores 1 and 2 already have campaigns: store 3 start
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var store1 = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            var store2 = StoreHealth.Assess(GymFactsAt("ba:street_ninthavenue 4", temporarilyClosed: false, cleanerStaffed: true));
            var store3 = StoreHealth.Assess(GymFactsAt("ba:street_firststreet 26", temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(store1.Ready);
            Assert.True(store2.Ready);
            Assert.True(store3.Ready);
            Assert.Equal("allowed", Marketing.Gate(store3.Open, store3.Staffed));

            var mix = Marketing.Cheapest(75, 18, 1m, 1m);
            Assert.Equal("SmallInternet+MediumInternet", mix.Types);

            StoreHealth.RecordMany(dir.FullName, new[] { store1, store2, store3 });
            var latest3 = StoreHealth.Latest(store3.Place);
            Assert.NotNull(latest3);

            var started = Marketing.Next(
                new[]
                {
                    OwnedFrom(store1, "ba:street_thirdstreet", 35, alreadyActive: true),
                    OwnedFrom(store2, "ba:street_ninthavenue", 4, alreadyActive: true),
                    OwnedFrom(latest3!, "ba:street_firststreet", 26, alreadyActive: false),
                },
                hasLoan: false,
                GameApi.Live());
            Assert.True(started.Started);
            Assert.Equal("ba:street_firststreet", started.Street);
            Assert.Equal(26, started.Number);
            Assert.Equal(mix.Types, started.Type);

            var written = Marketing.RecordStart(dir.FullName, started, 13);
            Assert.Equal(
                "marketing.started version=" + LoadLog.Version
                    + " day=13 street=ba:street_firststreet number=26 type=" + mix.Types
                    + " dailyCost=350 call=" + started.Call
                    + " peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_stops_the_store_whose_live_campaign_fails_g3()
    {
        var api = GameApi.Live();
        var owned = new[]
        {
            new MarketingStoreFacts(
                "ba:street_thirdstreet",
                35,
                open: true,
                staffed: false,
                alreadyActive: true,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 10,
                usableCap: 15,
                customers: 191,
                revenue: 4660.4m),
        };

        var stopped = Marketing.NextStop(owned, api);

        Assert.True(stopped.Stopped);
        Assert.Equal("ba:street_thirdstreet", stopped.Street);
        Assert.Equal(35, stopped.Number);
        Assert.Equal("UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency", stopped.Call);
        Assert.Equal(stopped.Call, api.Call("marketing stop"));
    }

    [Fact]
    public void Marketing_keeps_a_campaign_while_that_store_still_clears_the_gates()
    {
        var stopped = Marketing.NextStop(
            new[] { OwnedA1("ba:street_thirdstreet", 35, alreadyActive: true) },
            GameApi.Live());

        Assert.False(stopped.Stopped);
        Assert.Equal("", stopped.Street);
        Assert.Equal(0, stopped.Number);
        Assert.Equal("", stopped.Call);
    }

    [Fact]
    public void Marketing_keeps_a_live_campaign_when_peak_reaches_the_capacity_line()
    {
        // Harvest 1.24.3.48.1 day 3: starter started SmallBillboard, then stopped the same day while still selling.
        var stopped = Marketing.NextStop(
            new[]
            {
                new MarketingStoreFacts(
                    "ba:street_thirdstreet",
                    35,
                    open: true,
                    staffed: true,
                    alreadyActive: true,
                    squareMeters: 75,
                    traffic: 18,
                    reachMultiplier: 1m,
                    strength: 1m,
                    peak: 14,
                    usableCap: 15,
                    customers: 109,
                    revenue: 2659.6m),
            },
            GameApi.Live());

        Assert.False(stopped.Stopped);
        Assert.Equal("", stopped.Street);
        Assert.Equal(0, stopped.Number);
    }

    [Fact]
    public void Marketing_stops_a_live_campaign_when_cover_fails()
    {
        var stopped = Marketing.NextStop(
            new[]
            {
                new MarketingStoreFacts(
                    "ba:street_thirdstreet",
                    35,
                    open: true,
                    staffed: true,
                    alreadyActive: true,
                    squareMeters: 75,
                    traffic: 18,
                    reachMultiplier: 1m,
                    strength: 1m,
                    peak: 10,
                    usableCap: 15,
                    customers: 1,
                    revenue: 1m),
            },
            GameApi.Live());

        Assert.True(stopped.Stopped);
        Assert.Equal("ba:street_thirdstreet", stopped.Street);
        Assert.Equal(35, stopped.Number);
        Assert.Equal("UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency", stopped.Call);
    }

    [Fact]
    public void Marketing_leaves_the_selling_store_on_when_last_rent_is_unstaffed()
    {
        var owned = new[]
        {
            OwnedA1("ba:street_thirdstreet", 35, alreadyActive: true),
            new MarketingStoreFacts(
                "ba:street_fourthavenue",
                23,
                open: true,
                staffed: false,
                alreadyActive: false,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 0,
                usableCap: 15,
                customers: 0,
                revenue: 0m),
        };

        var stopped = Marketing.NextStop(owned, GameApi.Live());

        Assert.False(stopped.Stopped);
        Assert.NotEqual("ba:street_thirdstreet", stopped.Street);
        Assert.NotEqual(35, stopped.Number);
        Assert.NotEqual("ba:street_fourthavenue", stopped.Street);
        Assert.NotEqual(23, stopped.Number);
    }

    [Fact]
    public void Chain_campaign_live_gate_fails_marketing_stopped()
    {
        // Chain: campaign live → gate fails → marketing.stopped
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var ready = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(ready.Open);
            Assert.True(ready.Staffed);
            Assert.Equal("allowed", Marketing.Gate(ready.Open, ready.Staffed));

            var mix = Marketing.Cheapest(75, 18, 1m, 1m);
            Assert.Equal("SmallInternet+MediumInternet", mix.Types);
            Assert.Equal(350m, mix.DailyCost);

            StoreHealth.RecordMany(dir.FullName, new[] { ready });
            var latestReady = StoreHealth.Latest(ready.Place);
            Assert.NotNull(latestReady);
            Assert.True(latestReady!.Open);
            Assert.True(latestReady.Staffed);

            var started = Marketing.Next(
                new[] { OwnedFrom(latestReady, "ba:street_thirdstreet", 35, alreadyActive: false) },
                hasLoan: false,
                GameApi.Live());
            Assert.True(started.Started);
            Assert.Equal("ba:street_thirdstreet", started.Street);
            Assert.Equal(35, started.Number);
            Assert.Equal(mix.Types, started.Type);
            Assert.Equal(mix.DailyCost, started.DailyCost);

            var startLine = Marketing.RecordStart(dir.FullName, started, 4);
            Assert.Equal(
                "marketing.started version=" + LoadLog.Version
                    + " day=4 street=ba:street_thirdstreet number=35 type=" + mix.Types
                    + " dailyCost=350 call=" + started.Call
                    + " peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                startLine);

            var failed = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: false));
            Assert.True(failed.Open);
            Assert.False(failed.Staffed);
            Assert.Equal("g3", Marketing.Gate(failed.Open, failed.Staffed));

            StoreHealth.RecordMany(dir.FullName, new[] { failed });
            var latestFailed = StoreHealth.Latest(failed.Place);
            Assert.NotNull(latestFailed);
            Assert.True(latestFailed!.Open);
            Assert.False(latestFailed.Staffed);

            var stopped = Marketing.NextStop(
                new[] { OwnedFrom(latestFailed, "ba:street_thirdstreet", 35, alreadyActive: true) },
                GameApi.Live());
            Assert.True(stopped.Stopped);
            Assert.Equal(started.Street, stopped.Street);
            Assert.Equal(started.Number, stopped.Number);
            Assert.Equal("UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency", stopped.Call);

            var stopLine = Marketing.RecordStop(dir.FullName, stopped, 5);
            Assert.Equal(
                "marketing.stopped version=" + LoadLog.Version
                    + " day=5 street=ba:street_thirdstreet number=35 call=" + stopped.Call,
                stopLine);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.stopped ")));
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_last_rent_unstaffed_leaves_the_selling_campaign_on()
    {
        // Chain: campaign live → gate fails → marketing.stopped
        // Winner when LastRent is a new unstaffed lot: leave the selling store's campaign on
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var selling = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            var lastRent = StoreHealth.Assess(GymFactsAt("ba:street_fourthavenue 23", temporarilyClosed: false, cleanerStaffed: false));
            Assert.True(selling.Ready);
            Assert.True(lastRent.Open);
            Assert.False(lastRent.Staffed);
            Assert.Equal("g3", Marketing.Gate(lastRent.Open, lastRent.Staffed));

            var mix = Marketing.Cheapest(75, 18, 1m, 1m);
            StoreHealth.RecordMany(dir.FullName, new[] { selling, lastRent });
            var latestSelling = StoreHealth.Latest(selling.Place);
            var latestLastRent = StoreHealth.Latest(lastRent.Place);
            Assert.NotNull(latestSelling);
            Assert.NotNull(latestLastRent);

            var started = Marketing.Next(
                new[] { OwnedFrom(latestSelling!, "ba:street_thirdstreet", 35, alreadyActive: false) },
                hasLoan: false,
                GameApi.Live());
            Assert.True(started.Started);
            Assert.Equal("ba:street_thirdstreet", started.Street);
            Assert.Equal(35, started.Number);
            Assert.Equal(mix.Types, started.Type);

            var startLine = Marketing.RecordStart(dir.FullName, started, 4);
            Assert.Contains("marketing.started ", startLine);
            Assert.Contains("street=ba:street_thirdstreet", startLine);
            Assert.Contains("number=35", startLine);

            var stopped = Marketing.NextStop(
                new[]
                {
                    OwnedFrom(latestSelling!, "ba:street_thirdstreet", 35, alreadyActive: true),
                    OwnedFrom(latestLastRent!, "ba:street_fourthavenue", 23, alreadyActive: false),
                },
                GameApi.Live());
            Assert.False(stopped.Stopped);
            Assert.NotEqual("ba:street_thirdstreet", stopped.Street);
            Assert.NotEqual(35, stopped.Number);
            Assert.NotEqual("ba:street_fourthavenue", stopped.Street);
            Assert.NotEqual(23, stopped.Number);
            Assert.Equal("", Marketing.RecordStop(dir.FullName, stopped, 8));
            Assert.Equal(0, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.stopped ")));
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_stops_the_failing_store_and_leaves_the_other_campaign_on()
    {
        var owned = new[]
        {
            OwnedA1("ba:street_thirdstreet", 35, alreadyActive: true),
            new MarketingStoreFacts(
                "ba:street_ninthavenue",
                4,
                open: true,
                staffed: false,
                alreadyActive: true,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 10,
                usableCap: 15,
                customers: 191,
                revenue: 4660.4m),
        };

        var stopped = Marketing.NextStop(owned, GameApi.Live());

        Assert.True(stopped.Stopped);
        Assert.Equal("ba:street_ninthavenue", stopped.Street);
        Assert.Equal(4, stopped.Number);
        Assert.NotEqual("ba:street_thirdstreet", stopped.Street);
        Assert.NotEqual(35, stopped.Number);
        Assert.Equal("UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency", stopped.Call);
    }

    [Fact]
    public void Chain_campaign_live_peak_at_capacity_leaves_selling_store_on()
    {
        // Chain: campaign live → gate fails → marketing.stopped
        // Harvest 1.24.3.48.1 day 3: campaign raised peak to the 90% line; store still open, staffed, selling.
        // Winner while G1, G3, and cover still hold: keep the campaign on.
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var ready = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(ready.Open);
            Assert.True(ready.Staffed);

            var mix = Marketing.Cheapest(75, 18, 1m, 1m);
            Assert.Equal("SmallInternet+MediumInternet", mix.Types);

            StoreHealth.RecordMany(dir.FullName, new[] { ready });
            var latestReady = StoreHealth.Latest(ready.Place);
            Assert.NotNull(latestReady);

            var started = Marketing.Next(
                new[] { OwnedFrom(latestReady!, "ba:street_thirdstreet", 35, alreadyActive: false) },
                hasLoan: false,
                GameApi.Live());
            Assert.True(started.Started);
            Assert.Equal("ba:street_thirdstreet", started.Street);
            Assert.Equal(35, started.Number);

            var startLine = Marketing.RecordStart(dir.FullName, started, 3);
            Assert.Contains("marketing.started ", startLine);

            var startQuote = Marketing.QuoteSite(
                latestReady!.Open,
                latestReady.Staffed,
                alreadyActive: false,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 14,
                usableCap: 15,
                customers: latestReady.Customers,
                revenue: latestReady.Revenue,
                promotionBase: Marketing.PromotionBase);
            Assert.Equal("capacity", startQuote.Reason);

            var stopped = Marketing.NextStop(
                new[]
                {
                    new MarketingStoreFacts(
                        "ba:street_thirdstreet",
                        35,
                        latestReady.Open,
                        latestReady.Staffed,
                        alreadyActive: true,
                        squareMeters: 75,
                        traffic: 18,
                        reachMultiplier: 1m,
                        strength: 1m,
                        peak: 14,
                        usableCap: 15,
                        customers: 109,
                        revenue: 2659.6m),
                },
                GameApi.Live());
            Assert.False(stopped.Stopped);
            Assert.NotEqual(started.Street, stopped.Street);
            Assert.NotEqual(started.Number, stopped.Number);
            Assert.Equal("", Marketing.RecordStop(dir.FullName, stopped, 3));
            Assert.Equal(0, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("marketing.stopped ")));
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Marketing_a_later_unstaffed_store_holds_g3_while_store_one_already_campaigns()
    {
        var api = GameApi.Live();
        var owned = new[]
        {
            OwnedA1("ba:street_thirdstreet", 35, alreadyActive: true),
            new MarketingStoreFacts(
                "ba:street_ninthavenue",
                4,
                open: true,
                staffed: false,
                alreadyActive: false,
                squareMeters: 75,
                traffic: 18,
                reachMultiplier: 1m,
                strength: 1m,
                peak: 10,
                usableCap: 15,
                customers: 0,
                revenue: 0m),
        };

        var next = Marketing.Next(owned, hasLoan: false, api);

        Assert.False(next.Started);
        Assert.Equal("g3", next.Reason);
        Assert.Equal("ba:street_ninthavenue", next.Street);
        Assert.Equal(4, next.Number);
    }

    [Fact]
    public void Marketing_skips_an_already_held_capacity_store_and_holds_the_later_store()
    {
        var owned = new[]
        {
            CapacityGym("ba:street_fifthavenue", 28),
            CapacityGym("ba:street_seventhavenue", 20),
        };
        var held = new HashSet<string> { "ba:street_fifthavenue 28|capacity" };

        var next = Marketing.Next(owned, hasLoan: false, GameApi.Live());
        Assert.False(next.Started);
        Assert.Equal("capacity", next.Reason);
        Assert.Equal("ba:street_fifthavenue", next.Street);
        Assert.Equal(28, next.Number);

        var due = Marketing.NextUnheld(
            owned,
            hasLoan: false,
            GameApi.Live(),
            (place, reason) => !held.Contains(place + "|" + reason));
        Assert.False(due.Started);
        Assert.Equal("capacity", due.Reason);
        Assert.Equal("ba:street_seventhavenue", due.Street);
        Assert.Equal(20, due.Number);
    }

    [Fact]
    public void Marketing_skips_an_already_held_store_and_starts_the_later_ready_store()
    {
        var owned = new[]
        {
            CapacityGym("ba:street_fifthavenue", 28),
            OwnedA1("ba:street_seventhavenue", 20, alreadyActive: false),
        };
        var due = Marketing.NextUnheld(
            owned,
            hasLoan: false,
            GameApi.Live(),
            (place, reason) => place != "ba:street_fifthavenue 28" || reason != "capacity");
        Assert.True(due.Started);
        Assert.Equal("ba:street_seventhavenue", due.Street);
        Assert.Equal(20, due.Number);
    }

    [Fact]
    public void Chain_earlier_capacity_hold_then_later_store_marketing_held()
    {
        // Chain: store N ready → G1+G3 → mix → marketing.held
        // Winner when store 2 capacity is already held: store 3 capacity.
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var store2 = StoreHealth.Assess(GymFactsAt("ba:street_fifthavenue 28", temporarilyClosed: false, cleanerStaffed: true));
            var store3 = StoreHealth.Assess(GymFactsAt("ba:street_seventhavenue 20", temporarilyClosed: false, cleanerStaffed: true));
            Assert.True(store2.Open);
            Assert.True(store2.Staffed);
            Assert.True(store3.Open);
            Assert.True(store3.Staffed);
            Assert.Equal("allowed", Marketing.Gate(store3.Open, store3.Staffed));

            StoreHealth.RecordMany(dir.FullName, new[] { store2, store3 });
            var latest2 = StoreHealth.Latest(store2.Place);
            var latest3 = StoreHealth.Latest(store3.Place);
            Assert.NotNull(latest2);
            Assert.NotNull(latest3);

            var owned = new[]
            {
                CapacityFrom(latest2!, "ba:street_fifthavenue", 28),
                CapacityFrom(latest3!, "ba:street_seventhavenue", 20),
            };
            var watch = new MarketingWatch();
            var save = new object();
            watch.MarkHeld(save, "ba:street_fifthavenue 28", "capacity");

            var due = Marketing.NextUnheld(
                owned,
                hasLoan: false,
                GameApi.Live(),
                (place, reason) => watch.HoldDue(save, place, reason));
            Assert.False(due.Started);
            Assert.Equal("capacity", due.Reason);
            Assert.Equal("ba:street_seventhavenue", due.Street);
            Assert.Equal(20, due.Number);

            var written = Marketing.RecordHeld(dir.FullName, due, 15);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=15 street=ba:street_seventhavenue number=20 reason=capacity"
                    + " peak=14 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_store_n_open_unstaffed_holds_marketing_g3()
    {
        // Chain: store N ready → G1+G3 → mix → marketing.held
        // Winner when store 2 is open and unstaffed: g3
        StoreHealth.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-mkt-" + Guid.NewGuid().ToString("N")));
        try
        {
            var store1 = StoreHealth.Assess(GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed: false, cleanerStaffed: true));
            var store2 = StoreHealth.Assess(GymFactsAt("ba:street_ninthavenue 4", temporarilyClosed: false, cleanerStaffed: false));
            Assert.True(store1.Ready);
            Assert.True(store2.Open);
            Assert.False(store2.Staffed);
            Assert.Equal("g3", Marketing.Gate(store2.Open, store2.Staffed));

            StoreHealth.RecordMany(dir.FullName, new[] { store1, store2 });
            var latest1 = StoreHealth.Latest(store1.Place);
            var latest2 = StoreHealth.Latest(store2.Place);
            Assert.NotNull(latest1);
            Assert.NotNull(latest2);

            var owned = new[]
            {
                OwnedFrom(latest1!, "ba:street_thirdstreet", 35, alreadyActive: true),
                OwnedFrom(latest2!, "ba:street_ninthavenue", 4, alreadyActive: false),
            };
            var held = Marketing.Next(owned, hasLoan: false, GameApi.Live());
            Assert.False(held.Started);
            Assert.Equal("g3", held.Reason);
            Assert.Equal("ba:street_ninthavenue", held.Street);
            Assert.Equal(4, held.Number);
            Assert.Equal("tax", Run.Decide(QuietRun(0m, 0m, taxDue: 40m)).Action);

            var written = Marketing.RecordHeld(dir.FullName, held, 10);
            Assert.Equal(
                "marketing.held version=" + LoadLog.Version
                    + " day=10 street=ba:street_ninthavenue number=4 reason=g3"
                    + " peak=10 floor90=14 peakSrc=actual_hourReports spawnPeak=0 promo=0 fitted=15",
                written);
        }
        finally
        {
            StoreHealth.Reset();
            Directory.Delete(dir.FullName, true);
        }
    }

    private static MarketingStartPick ChooseA1(ApiNote api, int customers, decimal revenue, int peak, int cap)
    {
        return Marketing.Choose(
            hasLoan: false,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            api,
            open: true,
            staffed: true,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak,
            usableCap: cap,
            customers,
            revenue,
            promotionBase: Marketing.PromotionBase);
    }

    private static MarketingStartPick Start(ApiNote api, bool open, bool staffed)
    {
        return Marketing.Start(
            dailyCost: Marketing.StarterCost,
            gain: Marketing.StarterGain,
            alreadyActive: false,
            street: "ba:street_thirdstreet",
            number: 35,
            type: Marketing.StarterType,
            api,
            open,
            staffed);
    }

    private static MarketingStoreFacts CapacityGym(string street, int number)
    {
        return new MarketingStoreFacts(
            street,
            number,
            open: true,
            staffed: true,
            alreadyActive: false,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 14,
            usableCap: 15,
            customers: 260,
            revenue: 9359.84m);
    }

    private static MarketingStoreFacts CapacityFrom(
        StoreHealth health,
        string street,
        int number)
    {
        return new MarketingStoreFacts(
            street,
            number,
            health.Open,
            health.Staffed,
            alreadyActive: false,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 14,
            usableCap: 15,
            health.Customers,
            health.Revenue);
    }

    private static MarketingStoreFacts OwnedA1(string street, int number, bool alreadyActive)
    {
        return new MarketingStoreFacts(
            street,
            number,
            open: true,
            staffed: true,
            alreadyActive,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 10,
            usableCap: 15,
            customers: 191,
            revenue: 4660.4m);
    }

    private static MarketingStoreFacts OwnedFrom(
        StoreHealth health,
        string street,
        int number,
        bool alreadyActive)
    {
        return new MarketingStoreFacts(
            street,
            number,
            health.Open,
            health.Staffed,
            alreadyActive,
            squareMeters: 75,
            traffic: 18,
            reachMultiplier: 1m,
            strength: 1m,
            peak: 10,
            usableCap: 15,
            health.Customers,
            health.Revenue);
    }

    private static StoreFacts GymFacts(bool temporarilyClosed, bool cleanerStaffed)
    {
        return GymFactsAt("ba:street_thirdstreet 35", temporarilyClosed, cleanerStaffed);
    }

    private static StoreFacts GymFactsAt(string place, bool temporarilyClosed, bool cleanerStaffed)
    {
        return new StoreFacts(
            place,
            temporarilyClosed,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed: false,
            cleanerStaffed,
            staffSatisfaction: 80f,
            scheduledOpen: true,
            dailyCustomers: 191,
            dailyRevenue: 4660.4m,
            recentOpenDayProfits: new[] { 100m, 100m, 100m },
            businessType: BusinessTypes.Gym,
            completeWorkstations: Modes.GymDesks,
            stationRequired: false);
    }

    [Fact]
    public void Marketing_record_held_keeps_the_first_line_after_the_log_is_cleared()
    {
        var pick = new MarketingStartPick(
            started: false,
            street: "ba:street_fifthavenue",
            number: 57,
            type: "",
            dailyCost: 0m,
            call: "",
            reason: "g1");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-marketing-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Marketing.RecordHeld(dir.FullName, pick, 71);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = Marketing.RecordHeld(dir.FullName, pick, 71);
            Assert.Contains("marketing.held ", written);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    private static RunFacts QuietRun(decimal marketingCost, decimal marketingGain, decimal taxDue = 0m)
    {
        return new RunFacts(
            energy: 100f,
            hunger: 100f,
            happiness: 100f,
            unmetDemandDays: 0,
            employeeState: "ok",
            hasDirt: false,
            theft: 0m,
            sales: 100m,
            unmetCustomerDemand: false,
            marketingCost,
            marketingGain,
            taxDue,
            takeoverOffer: 0m,
            takeoverDailyProfit: 0m);
    }
}
