using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class BankLoanTests
{
    [Fact]
    public void BankLoan_takes_the_largest_cover_fit_and_names_the_take_call()
    {
        var api = GameApi.Live();
        var taken = BankLoan.Take(
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(400m, 10),
                new LoanOffer(500m, 20),
                new LoanOffer(900m, 90),
                new LoanOffer(2000m, 100),
                new LoanOffer(3000m, 101),
            },
            alreadyBorrowed: false,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-loan-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = BankLoan.RecordTake(dir.FullName, taken, 1);
            var again = BankLoan.RecordTake(dir.FullName, taken, 1);

            Assert.True(taken.Taken);
            Assert.Equal(2000m, taken.Amount);
            Assert.Equal(100, taken.DailyPayment);
            Assert.Equal(BankLoan.LoanCover, 0.5m);
            Assert.Equal("Dialogs.BankDialog.LoanRequest", taken.Call);
            Assert.Equal(taken.Call, api.Call("loan"));
            Assert.Equal(
                "loan.taken version=" + LoadLog.Version
                    + " day=1 amount=2000 dailyPayment=100 call=" + taken.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("loan.taken ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void BankLoan_a_later_equal_amount_wins()
    {
        var api = GameApi.Live();
        var taken = BankLoan.Take(
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(2000m, 100),
                new LoanOffer(2000m, 80),
            },
            alreadyBorrowed: false,
            api);

        Assert.True(taken.Taken);
        Assert.Equal(2000m, taken.Amount);
        Assert.Equal(80, taken.DailyPayment);
    }

    [Fact]
    public void BankLoan_skips_a_second_take_and_a_cover_miss_and_repays_when_interest_beats_payback()
    {
        var api = GameApi.Live();
        var again = BankLoan.Take(
            projectedDailyProfit: 200m,
            offers: new[] { new LoanOffer(2000m, 100) },
            alreadyBorrowed: true,
            api);
        var miss = BankLoan.Take(
            projectedDailyProfit: 100m,
            offers: new[] { new LoanOffer(2000m, 100), new LoanOffer(400m, 10) },
            alreadyBorrowed: false,
            api);
        var tiny = BankLoan.Take(
            projectedDailyProfit: 200m,
            offers: new[] { new LoanOffer(400m, 10) },
            alreadyBorrowed: false,
            api);
        var noCall = BankLoan.Take(
            projectedDailyProfit: 200m,
            offers: new[] { new LoanOffer(2000m, 100) },
            alreadyBorrowed: false,
            api: null);
        var repaid = BankLoan.Repay(
            new LoanBalance(1000m, dailyInterest: 40, interestRate: 0.20m),
            bestPaybackRate: 0.10m,
            api);
        var kept = BankLoan.Repay(
            new LoanBalance(1000m, dailyInterest: 5, interestRate: 0.05m),
            bestPaybackRate: 0.10m,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-loan-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = BankLoan.RecordRepay(dir.FullName, repaid, 1);

            Assert.True(again.Taken);
            Assert.Equal(2000m, again.Amount);
            Assert.False(miss.Taken);
            Assert.False(tiny.Taken);
            Assert.False(noCall.Taken);
            Assert.True(repaid.Repaid);
            Assert.Equal(1000m, repaid.Amount);
            Assert.Equal("LoanEntryUi.PayOffLoan", repaid.Call);
            Assert.Equal(repaid.Call, api.Call("loan repay"));
            Assert.False(kept.Repaid);
            Assert.Equal("", kept.Call);
            Assert.Equal(
                "loan.repaid version=" + LoadLog.Version
                    + " day=1 amount=1000 call=" + repaid.Call,
                written);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("loan.repaid ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void BankLoan_MaxBorrowable_enforces_economy_and_remaining_bank_caps()
    {
        // Economy cap binds when wealth + income*payback*0.25 is below bank max.
        Assert.Equal(10000, BankLoan.MaxBorrowable(
            bankMaxTotal: 50000f,
            remainingAtBank: 0f,
            remainingTotal: 0f,
            wealthBeforeLoans: 10000f,
            dailyIncome: 100f,
            paybackDays: 30,
            tutorialFloorActive: false));

        // Income term beats wealth when larger: 1000 * 60 * 0.25 = 15000, minus 3000 existing = 12000.
        Assert.Equal(12000, BankLoan.MaxBorrowable(
            bankMaxTotal: 50000f,
            remainingAtBank: 3000f,
            remainingTotal: 3000f,
            wealthBeforeLoans: 5000f,
            dailyIncome: 1000f,
            paybackDays: 60,
            tutorialFloorActive: false));

        // Bank remaining room binds when lower than economy cap: 20000 - 16000 = 4000.
        Assert.Equal(4000, BankLoan.MaxBorrowable(
            bankMaxTotal: 20000f,
            remainingAtBank: 16000f,
            remainingTotal: 16000f,
            wealthBeforeLoans: 40000f,
            dailyIncome: 0f,
            paybackDays: 30,
            tutorialFloorActive: false));

        // Tutorial floor of 15500 applies before first business quest completes.
        Assert.Equal(15500, BankLoan.MaxBorrowable(
            bankMaxTotal: 50000f,
            remainingAtBank: 0f,
            remainingTotal: 0f,
            wealthBeforeLoans: 2000f,
            dailyIncome: 0f,
            paybackDays: 30,
            tutorialFloorActive: true));
    }

    [Fact]
    public void GameIds_newloan_and_newmarketing_events_match_vanilla_ids()
    {
        Assert.Equal("ba:gameevent_newloan", GameIds.EventNewLoan);
        Assert.Equal("ba:gameevent_newmarketing", GameIds.EventNewMarketing);
    }

    [Fact]
    public void Chain_max_borrowable_caps_loan_offer_before_BankLoan_Take_and_RecordTake()
    {
        // Chain: BankLoan.MaxBorrowable -> LoanOffer -> BankLoan.Take -> BankLoan.RecordTake -> GameIds.EventNewLoan
        var api = GameApi.Live();
        var max = BankLoan.MaxBorrowable(
            bankMaxTotal: 50000f,
            remainingAtBank: 0f,
            remainingTotal: 0f,
            wealthBeforeLoans: 6000f,
            dailyIncome: 200f,
            paybackDays: 30,
            tutorialFloorActive: false);
        Assert.Equal(6000, max);

        var offers = new[]
        {
            new LoanOffer(BankLoan.MinimumAmount, 25),
            new LoanOffer(max / 2, 100),
            new LoanOffer(max, 200),
        };
        var pick = BankLoan.Take(projectedDailyProfit: 500m, offers, alreadyBorrowed: false, api);
        Assert.True(pick.Taken);
        Assert.Equal(6000m, pick.Amount);
        Assert.Equal("ba:gameevent_newloan", GameIds.EventNewLoan);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-loan-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 3);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=3 amount=6000 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void BankLoan_fulfill_day5_loan_15500_when_that_offer_is_open()
    {
        // Harvest: autopilot.action detail=loan 15500 named Dialogs.BankDialog.LoanRequest
        // and cash did not rise. LoanRequest is a dialog entry. The take is this offer.
        var api = GameApi.Live();
        var offers = new[]
        {
            new LoanOffer(500m, 10),
            new LoanOffer(7750m, 40),
            new LoanOffer(15500m, 80),
        };
        var taken = BankLoan.Fulfill("loan 15500", offers, alreadyBorrowed: false, api);
        var repeat = BankLoan.Fulfill("loan 15500", offers, alreadyBorrowed: true, api);
        var overCap = BankLoan.Fulfill(
            "loan 15500",
            new[] { new LoanOffer(500m, 10), new LoanOffer(10000m, 50) },
            alreadyBorrowed: false,
            api);
        var day6 = BankLoan.Fulfill(
            "loan 17055",
            new[] { new LoanOffer(500m, 10), new LoanOffer(8527m, 40), new LoanOffer(17055m, 90) },
            alreadyBorrowed: false,
            api);

        Assert.True(taken.Taken);
        Assert.Equal(15500m, taken.Amount);
        Assert.Equal(80, taken.DailyPayment);
        Assert.Equal("Dialogs.BankDialog.LoanRequest", taken.Call);
        var repay = BankLoan.Fulfill("repay 15500", offers, alreadyBorrowed: false, api);
        var noCall = BankLoan.Fulfill("loan 15500", offers, alreadyBorrowed: false, api: null);

        Assert.True(repeat.Taken);
        Assert.Equal(15500m, repeat.Amount);
        Assert.False(overCap.Taken);
        Assert.False(repay.Taken);
        Assert.False(noCall.Taken);
        Assert.True(day6.Taken);
        Assert.Equal(17055m, day6.Amount);
        Assert.Equal(90, day6.DailyPayment);
    }

    [Fact]
    public void Chain_money_decide_playbook_loan_15500_fulfills_and_records_loan_taken()
    {
        // Chain: Money.Decide → WinRun.Next → BankLoan.Fulfill → BankLoan.RecordTake
        var offers = new[]
        {
            new LoanOffer(500m, 10),
            new LoanOffer(7750m, 40),
            new LoanOffer(15500m, 80),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 5700m,
            dailyCost: 100m,
            projectedDailyProfit: 200m,
            offers,
            loan: null,
            bestPaybackRate: 1m);
        Assert.True(money.Chosen);
        Assert.Equal("loan", money.Action);
        Assert.Equal(15500m, money.Amount);

        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: "",
            sites: null,
            cash: 5700m,
            reserve: Money.Reserve(100m),
            money: money,
            run: null);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 15500", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(15500m, pick.Amount);
        Assert.Equal(80, pick.DailyPayment);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-loan-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 5);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=5 amount=15500 ", line);
            Assert.Contains("dailyPayment=80 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
