using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GrowthDebtTests
{
    private const decimal StampCost = 121_540m;

    [Fact]
    public void Money_decide_stage_two_takes_a_tier_one_shortfall_under_cumulative_loan_cover()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(48_540m, 400, BankLoan.Jensen),
                new LoanOffer(48_540m, 200, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.True(CapitalQueue.HoldActive(available: 73_000m, stamp));
        Assert.Equal(48_540m, StampCost - 73_000m);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(48_540m, pick.Amount);
        Assert.Equal(200, pick.DailyPayment);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void Money_decide_stage_two_waits_when_two_days_of_profit_cover_the_tier_shortfall()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 117_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(11_540m, 80, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.Equal("self_fund", CapitalQueue.HoldReason(shortfall: 11_540m, dailyProfit: 12_000m));
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_stage_two_rejects_when_existing_plus_new_daily_beats_loan_cover()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(48_540m, 2_000, BankLoan.Vantander),
            },
            loan: new LoanBalance(remaining: 40_000m, dailyInterest: 80, interestRate: 0.05m, dailyPayment: 5_000),
            bestPaybackRate: 0.1m,
            pendingTop: stamp,
            existingDailyPayments: 5_000m);

        Assert.True(5_000 + 2_000 > 12_000m * BankLoan.LoanCover);
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_stage_two_takes_jensen_only_when_vantander_cannot_cover_the_full_shortfall()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(20_000m, 90, BankLoan.Vantander),
                new LoanOffer(48_540m, 400, BankLoan.Jensen),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.True(pick.Chosen);
        Assert.Equal(BankLoan.Jensen, pick.Bank);
        Assert.Equal(48_540m, pick.Amount);
    }

    [Fact]
    public void Money_decide_stage_two_does_not_take_a_partial_loan_when_neither_bank_covers()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(20_000m, 90, BankLoan.Vantander),
                new LoanOffer(30_000m, 140, BankLoan.Jensen),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_stage_two_does_not_borrow_for_a_tier_four_upgrade()
    {
        var upgrade = new CapitalItem(CapitalQueue.Upgrade, "dash-courier", 18_000m);
        var pick = Money.Decide(
            stage: 2,
            cash: 20_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(18_000m, 90, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: upgrade);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_stage_two_takes_a_second_note_when_the_first_loan_stays_open()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var live = new LoanBalance(remaining: 15_500m, dailyInterest: 40, interestRate: 0.05m, dailyPayment: 80);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(48_540m, 200, BankLoan.Vantander),
            },
            loan: live,
            bestPaybackRate: 0.1m,
            pendingTop: stamp,
            existingDailyPayments: 80m);

        Assert.True(80 + 200 <= 12_000m * BankLoan.LoanCover);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(48_540m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void Money_decide_stage_three_takes_a_tier_two_hub_shortfall()
    {
        var hub = new CapitalItem(CapitalQueue.Bottleneck, "clothing-hub", 40_000m);
        var pick = Money.Decide(
            stage: 3,
            cash: 20_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 8_000m,
            offers: new[]
            {
                new LoanOffer(27_000m, 120, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: hub);

        Assert.Equal(27_000m, 40_000m - 13_000m);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(27_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void BankLoan_fulfill_takes_a_second_note_when_the_first_is_still_open()
    {
        var offers = new[]
        {
            new LoanOffer(48_540m, 200, BankLoan.Vantander),
        };
        var pick = BankLoan.Fulfill(
            "loan 48540",
            offers,
            alreadyBorrowed: true,
            GameApi.Live(),
            existingDailyPayments: 80m);

        Assert.True(pick.Taken);
        Assert.Equal(48_540m, pick.Amount);
        Assert.Equal(200, pick.DailyPayment);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void BankLoan_take_rejects_when_existing_plus_new_daily_beats_loan_cover()
    {
        var taken = BankLoan.Take(
            projectedDailyProfit: 12_000m,
            offers: new[] { new LoanOffer(48_540m, 2_000, BankLoan.Vantander) },
            alreadyBorrowed: true,
            GameApi.Live(),
            existingDailyPayments: 5_000m);

        Assert.False(taken.Taken);
    }

    [Fact]
    public void BankLoan_max_borrowable_shrinks_when_a_live_note_already_exists()
    {
        var open = BankLoan.MaxBorrowable(
            bankMaxTotal: 100_000f,
            remainingAtBank: 0f,
            remainingTotal: 0f,
            wealthBeforeLoans: 80_000f,
            dailyIncome: 12_000f,
            paybackDays: 20,
            tutorialFloorActive: false);
        var stacked = BankLoan.MaxBorrowable(
            bankMaxTotal: 100_000f,
            remainingAtBank: 40_000f,
            remainingTotal: 40_000f,
            wealthBeforeLoans: 80_000f,
            dailyIncome: 12_000f,
            paybackDays: 20,
            tutorialFloorActive: false);

        Assert.Equal(80_000, open);
        Assert.Equal(40_000, stacked);
        Assert.True(stacked < open);
    }

    [Fact]
    public void BankLoanWatch_retries_a_denied_take_on_the_next_day()
    {
        var watch = new BankLoanWatch();
        var save = new object();

        Assert.True(watch.Due(save, 37));
        watch.Mark(save, 37);
        Assert.False(watch.Due(save, 37));
        Assert.True(watch.Due(save, 38));
    }

    [Fact]
    public void Money_decide_holds_lump_sum_repay_while_a_tier_one_stamp_is_pending()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: new[]
            {
                new LoanOffer(48_540m, 200, BankLoan.Vantander),
            },
            loan: new LoanBalance(remaining: 5_000m, dailyInterest: 40, interestRate: 0.20m, dailyPayment: 80),
            bestPaybackRate: 0.05m,
            pendingTop: stamp,
            existingDailyPayments: 80m);

        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(48_540m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void CapexHold_stays_loan_denied_when_no_bank_covers_the_tier_shortfall()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var pick = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers: Array.Empty<LoanOffer>(),
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.False(pick.Chosen);
        Assert.Equal("loan_denied", CapitalQueue.HoldReason(shortfall: 48_540m, dailyProfit: 12_000m));

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-growth-hold-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = CapitalQueue.RecordHold(dir.FullName, 37, stamp, available: 73_000m, dailyProfit: 12_000m);
            Assert.Equal(
                "capex.held version=" + LoadLog.Version
                + " day=37 target=m1-stamp tier=1 shortfall=48540 reason=loan_denied",
                line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_tier_one_shortfall_loan_cover_vantander_loan_taken()
    {
        // Chain: pending M1 stamp (Tier 1) → earmark cash → Tier 1 shortfall → cumulative LoanCover check → Vantander take → loan.taken
        // Winner when Vantander and Jensen both cover the stamp shortfall: Vantander Bank.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0));
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var top = CapitalQueue.Top(new[] { stamp });
        Assert.Equal("m1-stamp", top!.Target);
        Assert.True(CapitalQueue.HoldActive(available: 73_000m, top));
        Assert.False(CapitalQueue.CanSpend(
            cash: 80_000m,
            reserve: 7_000m,
            cost: VehicleTier.CourierPrice,
            top,
            CapitalQueue.Upgrade));

        var offers = new[]
        {
            new LoanOffer(48_540m, 400, BankLoan.Jensen),
            new LoanOffer(48_540m, 200, BankLoan.Vantander),
        };
        var money = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top);
        Assert.True(money.Chosen);
        Assert.Equal("loan", money.Action);
        Assert.Equal(BankLoan.Vantander, money.Bank);
        Assert.Equal(48_540m, money.Amount);
        Assert.True(money.DailyPayment <= 12_000m * BankLoan.LoanCover);

        var step = WinRun.Next(
            stage: 2,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: "",
            sites: null,
            cash: 80_000m,
            reserve: 7_000m,
            money: money,
            run: null);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 48540", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(48_540m, pick.Amount);
        Assert.Equal(200, pick.DailyPayment);
        Assert.Equal(BankLoan.Vantander, pick.Bank);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-growth-take-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 37);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=37 amount=48540 ", line);
            Assert.Contains("dailyPayment=200 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_tier_one_shortfall_jensen_when_vantander_cannot_cover()
    {
        // Chain: pending M1 stamp (Tier 1) → earmark cash → Tier 1 shortfall → cumulative LoanCover check → Jensen take → loan.taken
        // Winner when Vantander cannot cover the full stamp shortfall: Jensen Capital.
        WinRun.ClearPending();
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var top = CapitalQueue.Top(new[] { stamp });
        Assert.Equal("m1-stamp", top!.Target);

        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Vantander),
            new LoanOffer(48_540m, 400, BankLoan.Jensen),
        };
        var money = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top);
        Assert.True(money.Chosen);
        Assert.Equal(BankLoan.Jensen, money.Bank);
        Assert.Equal(48_540m, money.Amount);

        var step = WinRun.Next(
            stage: 2,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: "",
            sites: null,
            cash: 80_000m,
            reserve: 7_000m,
            money: money,
            run: null);
        Assert.Equal("loan 48540", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(BankLoan.Jensen, pick.Bank);
        Assert.Equal(48_540m, pick.Amount);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-growth-jensen-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 37);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=37 amount=48540 ", line);
            Assert.Contains("dailyPayment=400 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_loan_denied_keeps_capex_hold_and_retries_the_next_day()
    {
        // Chain: pending M1 stamp (Tier 1) → Tier 1 shortfall → LoanCover miss → loan_denied → CapExHold → next-day retry
        // Winner on day 37: hold. Day 38 retries the same stamp shortfall.
        WinRun.ClearPending();
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", StampCost);
        var top = CapitalQueue.Top(new[] { stamp });
        Assert.Equal(CapitalQueue.InFlight, top!.Tier);

        var deniedOffers = new[]
        {
            new LoanOffer(48_540m, 2_000, BankLoan.Vantander),
        };
        var denied = Money.Decide(
            stage: 2,
            cash: 80_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 12_000m,
            deniedOffers,
            loan: new LoanBalance(remaining: 40_000m, dailyInterest: 80, interestRate: 0.05m, dailyPayment: 5_000),
            bestPaybackRate: 0.1m,
            pendingTop: top,
            existingDailyPayments: 5_000m);
        Assert.False(denied.Chosen);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-growth-retry-" + Guid.NewGuid().ToString("N")));
        try
        {
            var hold = CapitalQueue.RecordHold(dir.FullName, 37, top, available: 73_000m, dailyProfit: 12_000m);
            Assert.Contains("capex.held version=" + LoadLog.Version + " day=37 target=m1-stamp ", hold);
            Assert.Contains("reason=loan_denied", hold);
            Assert.False(CapitalQueue.CanSpend(
                cash: 80_000m,
                reserve: 7_000m,
                cost: 40_000m,
                top,
                CapitalQueue.Bottleneck));

            var watch = new BankLoanWatch();
            var save = new object();
            Assert.True(watch.Due(save, 37));
            watch.Mark(save, 37);
            Assert.False(watch.Due(save, 37));
            Assert.True(watch.Due(save, 38));

            var retryOffers = new[]
            {
                new LoanOffer(48_540m, 200, BankLoan.Vantander),
            };
            var retry = Money.Decide(
                stage: 2,
                cash: 80_000m,
                dailyCost: 1_000m,
                projectedDailyProfit: 12_000m,
                retryOffers,
                loan: new LoanBalance(remaining: 39_000m, dailyInterest: 80, interestRate: 0.05m, dailyPayment: 80),
                bestPaybackRate: 0.1m,
                pendingTop: top,
                existingDailyPayments: 80m);
            Assert.True(retry.Chosen);
            Assert.Equal("loan", retry.Action);
            Assert.Equal(48_540m, retry.Amount);

            var step = WinRun.Next(
                stage: 2,
                opens: Array.Empty<OpenCandidate>(),
                pendingOpen: "",
                sites: null,
                cash: 80_000m,
                reserve: 7_000m,
                money: retry,
                run: null);
            Assert.Equal("loan 48540", step.Detail);

            var pick = BankLoan.Fulfill(
                step.Detail,
                retryOffers,
                alreadyBorrowed: true,
                GameApi.Live(),
                existingDailyPayments: 80m);
            Assert.True(pick.Taken);
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 38);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=38 amount=48540 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }
}
