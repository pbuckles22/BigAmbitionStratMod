using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class FactoryRawCapTests
{
    private const string Own = "pier7-own";

    [Fact]
    public void SizeRawOrder_counts_pending_pier7_invoice()
    {
        // avail before pending = 307,000 - 7,000 = 300,000. Pair costs 300.
        var input = Input(cash: 307_000m, daily: 1_000f);
        input.Invoices = new[]
        {
            new RawInvoice(Own, 92, 350_000m, lines: new[]
            {
                new RawInvoiceLine(FactoryFit.UncutGems, 200_000m),
                new RawInvoiceLine(FactoryFit.MetalBand, 100_000m),
                new RawInvoiceLine("ba:itemname_uncutgemscheap", 50_000m),
            }),
            new RawInvoice("pier7-second", 92, 40_000m, lines: new[]
            {
                new RawInvoiceLine(FactoryFit.MetalBand, 40_000m),
            }),
        };

        var plan = FactoryRawCap.Plan(input);

        Assert.Equal(90_000m, plan.Pending);
        Assert.Equal(210_000m, plan.Order.Available);
        Assert.Equal(700, plan.Order.GemsBuy);
        Assert.Equal(700, plan.Order.BandsBuy);
        Assert.Equal(210_000m, plan.Order.Invoice);
    }

    [Fact]
    public void Resizing_the_same_order_twice_does_not_count_itself()
    {
        var input = Input(cash: 307_000m, daily: 1_000f);
        var first = FactoryRawCap.Plan(input);
        input.Invoices = new[]
        {
            new RawInvoice(Own, 92, first.Order.Invoice, lines: new[]
            {
                new RawInvoiceLine(FactoryFit.UncutGems, 200_000m),
                new RawInvoiceLine(FactoryFit.MetalBand, 100_000m),
            }),
        };

        var second = FactoryRawCap.Plan(input);

        Assert.Equal(1_000, first.Order.GemsBuy);
        Assert.Equal(0m, second.Pending);
        Assert.Equal(first.Order.Invoice, second.Order.Invoice);
    }

    [Fact]
    public void Other_pending_keeps_the_48_hour_window_and_skips_inactive_contracts()
    {
        var invoices = new[]
        {
            new RawInvoice("hub", 92, 100_000m),
            new RawInvoice("idle", 92, 50_000m, active: false),
        };
        Assert.Equal(0m, FactoryRawCap.OtherPending(invoices, Own, today: 89, dueDay: 92));
        Assert.Equal(100_000m, FactoryRawCap.OtherPending(invoices, Own, today: 90, dueDay: 92));
        Assert.Equal(100_000m, FactoryRawCap.OtherPending(invoices, Own, today: 92, dueDay: 92));
        Assert.Equal(0m, FactoryRawCap.OtherPending(null, Own, today: 92, dueDay: 92));
    }

    [Fact]
    public void Monday_reserve_uses_the_costliest_day_of_the_past_week()
    {
        var days = new[]
        {
            Day(84, 90_000f), // eight days back: outside the week
            Day(85, 30_000f),
            Day(89, 36_000f),
            Day(90, 11_000f),
            Day(91, 11_000f),
            Day(92, 99_000f), // today is not complete
        };
        Assert.Equal(36_000m, FactoryRawCap.WeekPeakCost(days, today: 92, loanPayments: 0m));
        Assert.Equal(36_500m, FactoryRawCap.WeekPeakCost(days, today: 92, loanPayments: 500m));
        Assert.Equal(
            41_000m,
            FactoryRawCap.WeekPeakCost(days, 92, 0m, new Dictionary<int, decimal> { [90] = 30_000m }));
        Assert.Equal(500m, FactoryRawCap.WeekPeakCost(null, 92, 500m));
    }

    [Fact]
    public void SizeRawOrder_names_the_binding_cap()
    {
        var full = Size(cash: 2_000_000m);
        Assert.Equal("none", full.RawCapBy);
        Assert.Equal(1_512_000m, full.Need);
        Assert.Equal(7_000m, full.Reserve);
        Assert.Equal(1_993_000m, full.Available);

        var capped = Size(cash: 307_000m);
        Assert.Equal("cash_reserve", capped.RawCapBy);
        Assert.Equal("cash", capped.Cap);

        var under = Size(cash: 5_000m);
        Assert.Equal("cash_reserve", under.RawCapBy);
        Assert.Equal(-2_000m, under.Available);

        Assert.Equal("mov", Size(cash: 2_000_000m, gems: 5039, bands: 5039, floor: 1_000m).RawCapBy);
        // Both rules match: the minimum order is what zeroed the buy.
        var both = Size(cash: 7_600m, floor: 1_000m);
        Assert.Equal("mov", both.RawCapBy);
        Assert.Equal(0, both.GemsBuy);
        Assert.Equal("none", Size(cash: 0m, gems: 5040, bands: 5040).RawCapBy);
    }

    [Fact]
    public void Capped_target_allows_for_stock_burned_before_delivery()
    {
        var input = Input(cash: 307_000m, daily: 1_000f);
        input.Hour = 2; // six hours to 08:00 = 180 units
        input.GemsOnHand = 500;
        input.BandsOnHand = 500;

        var plan = FactoryRawCap.Plan(input);

        Assert.Equal(1_000, plan.Order.GemsBuy);
        Assert.Equal(1_320, plan.Order.GemsAmount);
        Assert.Equal(1_320, plan.Order.BandsAmount);

        input.Cash = 5_000_000m;
        var open = FactoryRawCap.Plan(input);
        Assert.Equal("none", open.Order.RawCapBy);
        Assert.Equal(5040, open.Order.GemsAmount);
        Assert.Equal(4540, open.Order.GemsBuy);
    }

    [Fact]
    public void Burn_before_delivery_can_turn_an_affordable_buy_into_a_clip()
    {
        var input = Input(cash: 37_000m, daily: 1_000f); // 100 pairs affordable
        input.GemsOnHand = 4990;
        input.BandsOnHand = 4990;
        Assert.Equal("none", FactoryRawCap.Plan(input).Order.RawCapBy);

        input.Hour = 4; // 120 more units needed by 08:00
        var plan = FactoryRawCap.Plan(input);
        Assert.Equal("cash_reserve", plan.Order.RawCapBy);
        Assert.Equal(170, plan.GemsNeed);
        Assert.Equal(4970, plan.Order.GemsAmount);
    }

    [Fact]
    public void Clip_evidence_prints_each_sku_with_live_debt()
    {
        WithLog(dir =>
        {
            var input = Input(cash: 310_500m, daily: 1_000f);
            input.Loans = new[] { new LoanBalance(100_000m, 100, 0.001m, 400) };
            var plan = FactoryRawCap.Plan(input);
            FactoryRawCap.Record(dir, input, plan);

            var lines = Lines(dir);
            var capped = lines.Where(l => l.StartsWith("factory.raw.capped ")).ToArray();
            Assert.Equal(2, capped.Length);
            Assert.Equal(
                "factory.raw.capped version=" + LoadLog.Version
                + " day=92 street=ba:street_fourthstreet number=46 item=ba:itemname_uncutgemsexpensive due=92"
                + " avail=300000 need=1008000 needTotal=1512000 reserve=10500 pending=0"
                + " rawCapBy=cash_reserve needUnits=5040 buy=1000 invoice=200000"
                + " debt=100000 loanPayDay=500 suppressed=0",
                capped[0]);
            Assert.Contains("item=ba:itemname_metalband due=92 avail=300000 need=504000 ", capped[1]);
            Assert.EndsWith(" due=92 rawCapBy=cash_reserve", lines.Single(l => l.StartsWith("factory.raw.ordered ")));
        });
    }

    [Fact]
    public void Uncapped_buy_writes_no_clip_line_and_missing_loan_read_is_omitted()
    {
        WithLog(dir =>
        {
            var open = Input(cash: 5_000_000m, daily: 1_000f);
            FactoryRawCap.Record(dir, open, FactoryRawCap.Plan(open));
            Assert.EndsWith(" due=92 rawCapBy=none", Assert.Single(Lines(dir)));

            var capped = Input(cash: 307_000m, daily: 1_000f);
            capped.Loans = null;
            FactoryRawCap.Record(dir, capped, FactoryRawCap.Plan(capped));
            var clip = Lines(dir).First(l => l.StartsWith("factory.raw.capped "));
            Assert.DoesNotContain("debt=", clip);
            Assert.DoesNotContain("loanPayDay=", clip);
        });
    }

    [Fact]
    public void Clip_evidence_dedups_within_a_day_and_counts_repeats()
    {
        WithLog(dir =>
        {
            var input = Input(cash: 307_000m, daily: 1_000f);
            input.Today = 90;
            for (var i = 0; i < 3; i++)
            {
                input.Cash += 1_000m;
                FactoryRawCap.Record(dir, input, FactoryRawCap.Plan(input));
            }

            Assert.Equal(2, Clips(dir).Length);
            input.Today = 91;
            FactoryRawCap.Record(dir, input, FactoryRawCap.Plan(input));
            Assert.Equal(4, Clips(dir).Length);
            Assert.EndsWith("suppressed=2", Clips(dir)[2]);

            // After delivery the same day's decision belongs to next week's buy.
            input.DueDay = 99;
            FactoryRawCap.Record(dir, input, FactoryRawCap.Plan(input));
            Assert.Equal(6, Clips(dir).Length);
            Assert.Contains(" due=99 ", Clips(dir)[4]);
            Assert.EndsWith("suppressed=0", Clips(dir)[4]);
        });
    }

    [Fact]
    public void Harvest_1_25_27_day_85_sunday_reserve_no_longer_sets_the_buy()
    {
        // Live 1.25.27: 2,592 pairs for 729,466.54 from 796,237.60 cash with 37,841.19 other imports.
        var input = Input(cash: 796_237.60m, daily: 0f);
        input.Today = 85;
        input.DueDay = 85;
        input.GemsUnit = 140.715m;
        input.BandsUnit = 140.715m;
        input.Days = new[]
        {
            Day(78, 22132f), Day(79, 25538f), Day(80, 26277f), Day(81, 26483f),
            Day(82, 27201f), Day(83, 4206f), Day(84, 4111f),
        };
        input.Invoices = new[] { new RawInvoice("hub", 85, 37_841.19m) };

        var plan = FactoryRawCap.Plan(input);

        Assert.Equal(27_201m, plan.DailyCost);
        var left = input.Cash - plan.Pending - plan.Order.Invoice;
        Assert.Equal(0, Audit.CashBelowReserve(left, 24_600.05m));
        Assert.Equal(1, Audit.CashBelowReserve(27_667.69m, 24_600.05m));
        Assert.Equal(2018, plan.Order.GemsBuy);
    }

    [Fact]
    public void Chain_weekly_raw_cover_available_cap_monday_cash_then_clip_evidence()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Monday cash stays at or above reserve → clip evidence
        // Winner on Monday day 92: the week's costliest day (36,171) sets the reserve. Sunday's 11,022 loses.
        WithLog(dir =>
        {
            var hours = RunningFactoryHours();
            var input = LiveDay92(hours);
            var plan = FactoryRawCap.Plan(input);
            FactoryRawCap.Record(dir, input, plan);

            Assert.Equal(5040, plan.Order.Target);
            Assert.Equal(36_171m, plan.DailyCost);
            Assert.Equal(175_263m, plan.Pending);
            Assert.Equal(Money.Available(820_996m, 36_171m, 175_263m), plan.Order.Available);
            Assert.Equal(392_536m, plan.Order.Available);
            Assert.Equal(1557, plan.Order.GemsBuy);
            Assert.Equal(392_364m, plan.Order.Invoice);

            var mondayCash = 820_996m - 175_263m - plan.Order.Invoice;
            Assert.Equal(253_369m, mondayCash);
            var tuesdayCost = DailyCost.From(new[] { Day(92, 34_151f) }, 93, 0m, 0m);
            Assert.Equal(0, Audit.CashBelowReserve(mondayCash, tuesdayCost));

            var clip = Clips(dir)[0];
            Assert.Equal("392536", Field(clip, "avail"));
            Assert.Equal("635040", Field(clip, "need"));
            Assert.Equal("253197", Field(clip, "reserve"));
            Assert.Equal("cash_reserve", Field(clip, "rawCapBy"));
            Assert.Equal("0", Field(clip, "debt"));
        });
    }

    [Fact]
    public void Chain_funded_week_buys_full_cover_without_clip_evidence()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Monday cash stays at or above reserve → clip evidence
        // Winner with enough cash: the full 5,040 week. No clip line is written.
        WithLog(dir =>
        {
            var input = LiveDay92(RunningFactoryHours());
            input.Cash = 2_000_000m;
            var plan = FactoryRawCap.Plan(input);
            FactoryRawCap.Record(dir, input, plan);

            Assert.Equal(5040, plan.Order.GemsBuy);
            Assert.Equal(1_270_080m, plan.Order.Invoice);
            Assert.Equal(0, Audit.CashBelowReserve(2_000_000m - 175_263m - plan.Order.Invoice, 34_151m));
            Assert.Equal("none", Field(Assert.Single(Lines(dir)), "rawCapBy"));
        });
    }

    [Fact]
    public void Chain_second_pier7_invoice_clips_an_otherwise_funded_week()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → units produced → weekly raw cover → Available cap → Monday cash stays at or above reserve → clip evidence
        // Winner: the other Pier 7 contract's invoice is reserved first and the raw buy is clipped.
        WithLog(dir =>
        {
            var input = LiveDay92(RunningFactoryHours());
            input.Cash = 2_000_000m;
            input.Invoices = input.Invoices!.Append(new RawInvoice("pier7-second", 92, 553_577m, lines: new[]
            {
                new RawInvoiceLine(FactoryFit.UncutGems, 553_577m),
            })).ToArray();
            var plan = FactoryRawCap.Plan(input);
            FactoryRawCap.Record(dir, input, plan);

            Assert.Equal(728_840m, plan.Pending);
            Assert.Equal(4039, plan.Order.GemsBuy);
            Assert.Equal(0, Audit.CashBelowReserve(2_000_000m - plan.Pending - plan.Order.Invoice, 36_171m));
            Assert.Equal("728840", Field(Clips(dir)[0], "pending"));
        });
    }

    private static int RunningFactoryHours()
    {
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(PurchasingStaff.FactoryRawReady(new[] { new PurchasingBind("ba:street_pier", 7, "pa-5") }));
        Assert.True(FactoryStaff.Staffed(hoursOpen: true, workers: 4, shiftHours: 6, weeklyHours: 42, bound: 4, trainingTarget: 100));
        Assert.True(FactoryStaff.Produced(units: 1765));
        return FactoryFit.ScheduledOpenHoursPerWeek(openDays: 7, openHour: 0, closeHour: 24);
    }

    // Live 1.25.34 Monday day 92, rounded to whole dollars.
    private static RawCapInput LiveDay92(int hours)
    {
        return new RawCapInput
        {
            Today = 92,
            Hour = 6,
            DueDay = 92,
            ContractId = Own,
            Street = "ba:street_fourthstreet",
            Number = 46,
            Stations = 1,
            OpenHoursPerWeek = hours,
            GemsUnit = 126m,
            BandsUnit = 126m,
            Cash = 820_996m,
            Days = new[]
            {
                Day(85, 31499f), Day(86, 35087f), Day(87, 35504f), Day(88, 35757f),
                Day(89, 36171f), Day(90, 11019f), Day(91, 11022f),
            },
            Loans = Array.Empty<LoanBalance>(),
            Invoices = new[]
            {
                new RawInvoice("hub-a", 92, 171_792m),
                new RawInvoice("hub-b", 92, 3_471m),
                new RawInvoice(Own, 92, 578_558m, lines: new[]
                {
                    new RawInvoiceLine(FactoryFit.UncutGems, 289_279m),
                    new RawInvoiceLine(FactoryFit.MetalBand, 289_279m),
                }),
            },
        };
    }

    private static RawCapInput Input(decimal cash, float daily)
    {
        return new RawCapInput
        {
            Today = 92,
            Hour = 8,
            DueDay = 92,
            ContractId = Own,
            Street = "ba:street_fourthstreet",
            Number = 46,
            Stations = 1,
            OpenHoursPerWeek = 168,
            GemsUnit = 200m,
            BandsUnit = 100m,
            Cash = cash,
            Days = new[] { Day(89, daily), Day(90, daily), Day(91, daily) },
            Loans = Array.Empty<LoanBalance>(),
        };
    }

    private static FactoryRawOrder Size(decimal cash, int gems = 0, int bands = 0, decimal floor = 0m)
    {
        return FactoryFit.SizeRawOrder(1, 30, 168, gems, bands, 200m, 100m, cash, 1_000m, 0m, floor);
    }

    private static FinancialDay Day(int day, float wages)
    {
        return new FinancialDay(day, new[] { new StatementRow("ba:street_broadwaystreet", 21, 0f, 0f, wages, 0f, 0f, 0f, 0f) });
    }

    private static string[] Lines(string dir) => LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir));

    private static string[] Clips(string dir) => Lines(dir).Where(l => l.StartsWith("factory.raw.capped ")).ToArray();

    private static string Field(string line, string key)
    {
        return line.Split(' ').Single(p => p.StartsWith(key + "=", StringComparison.Ordinal)).Substring(key.Length + 1);
    }

    private static void WithLog(Action<string> body)
    {
        FactoryRawCap.Reset();
        var dir = Path.Combine(Path.GetTempPath(), "raw-cap-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        try
        {
            body(dir);
        }
        finally
        {
            FactoryRawCap.Reset();
        }
    }
}
