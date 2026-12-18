using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class LoanPayoffTests
{
    [Fact]
    public void Money_decide_repay_names_the_lump_sum_payoff_call()
    {
        var loan = CoveringLoan();
        var pick = Money.Decide(
            stage: 2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: loan,
            bestPaybackRate: 0.08m);
        var repaid = BankLoan.Repay(
            loan,
            bestPaybackRate: 0.08m,
            GameApi.Live(),
            cash: 50_000m,
            dailyCost: 10m);

        Assert.True(pick.Chosen);
        Assert.Equal("repay", pick.Action);
        Assert.Equal(loan.Remaining, pick.Amount);
        Assert.True(repaid.Repaid);
        Assert.Equal(loan.Remaining, repaid.Amount);
        Assert.Equal("LoanEntryUi.PayOffLoan", repaid.Call);
        Assert.Equal(repaid.Call, GameApi.Live().Call("loan repay"));
        Assert.Equal("loan repay", Autopilot.CallKey(new PlaybookStep("money", "repay 5000", true)));
        Assert.Equal(repaid.Call, Autopilot.Call(new PlaybookStep("money", "repay 5000", true), GameApi.Live()));
        Assert.Equal("Dialogs.BankDialog.LoanRequest", Autopilot.Call(new PlaybookStep("money", "loan 2000", true), GameApi.Live()));
    }

    [Fact]
    public void Money_decide_holds_lump_sum_when_cash_after_reserve_misses_principal()
    {
        var loan = CoveringLoan();
        var pick = Money.Decide(
            stage: 2,
            cash: 5_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: loan,
            bestPaybackRate: 0.08m);
        var repaid = BankLoan.Repay(
            loan,
            bestPaybackRate: 0.08m,
            GameApi.Live(),
            cash: 5_000m,
            dailyCost: 10m);

        Assert.Equal(70m, Money.Reserve(10m));
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
        Assert.Equal(0m, pick.Amount);
        Assert.False(repaid.Repaid);
        Assert.Equal("", repaid.Call);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, repaid));
    }

    [Fact]
    public void Money_decide_holds_lump_sum_when_a_full_capex_take_is_queued()
    {
        // Winner when a Full-CAPEX take is still queued: hold the lump-sum payoff.
        var loan = CoveringLoan();
        var pick = Money.Decide(
            stage: 1,
            cash: 20_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers: new[]
            {
                new LoanOffer(20_000m, 70, BankLoan.Vantander),
            },
            loan: loan,
            bestPaybackRate: 0.08m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        var repaid = BankLoan.Repay(
            loan,
            bestPaybackRate: 0.08m,
            GameApi.Live(),
            cash: 20_000m,
            dailyCost: 500m,
            higherRoiQueued: true);

        Assert.Equal(3_500m, Money.Reserve(500m));
        Assert.False(pick.Chosen);
        Assert.NotEqual("repay", pick.Action);
        Assert.Equal("", pick.Action);
        Assert.False(repaid.Repaid);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, repaid));
    }

    [Fact]
    public void BankLoan_repay_refuses_a_partial_amount()
    {
        var loan = CoveringLoan();
        var partial = BankLoan.FulfillRepay(
            "repay 1000",
            loan,
            cash: 50_000m,
            dailyCost: 10m,
            api: GameApi.Live());
        var lump = BankLoan.FulfillRepay(
            "repay 5000",
            loan,
            cash: 50_000m,
            dailyCost: 10m,
            api: GameApi.Live());

        Assert.False(partial.Repaid);
        Assert.Equal("", partial.Call);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, partial));
        Assert.True(lump.Repaid);
        Assert.Equal(5_000m, lump.Amount);
        Assert.Equal("LoanEntryUi.PayOffLoan", lump.Call);
        Assert.Equal(0m, BankLoan.PrincipalAfter(loan, lump));
    }

    [Fact]
    public void Chain_money_decide_repay_payoffloan_principal_zero()
    {
        // Chain: Money.Decide repay → PayOffLoan → principal 0
        WinRun.ClearPending();
        var loan = CoveringLoan();
        var money = Money.Decide(
            stage: 2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: loan,
            bestPaybackRate: 0.08m);
        Assert.True(money.Chosen);
        Assert.Equal("repay", money.Action);
        Assert.Equal(5_000m, money.Amount);

        var step = WinRun.Next(
            stage: 2,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: "",
            sites: null,
            cash: 50_000m,
            reserve: Money.Reserve(10m),
            money: money,
            run: null);
        Assert.Equal("money", step.Kind);
        Assert.Equal("repay 5000", step.Detail);
        Assert.Equal("LoanEntryUi.PayOffLoan", Autopilot.Call(step, GameApi.Live()));

        var pick = BankLoan.FulfillRepay(
            step.Detail,
            loan,
            cash: 50_000m,
            dailyCost: 10m,
            api: GameApi.Live());
        Assert.True(pick.Repaid);
        Assert.Equal(5_000m, pick.Amount);
        Assert.Equal("LoanEntryUi.PayOffLoan", pick.Call);

        var remaining = BankLoan.PrincipalAfter(loan, pick);
        Assert.Equal(0m, remaining);

        using var dir = new TempLog();
        var line = BankLoan.RecordRepay(dir.Path, pick, day: 8);
        Assert.Contains("loan.repaid version=" + LoadLog.Version + " day=8 amount=5000 ", line);
        Assert.Contains("call=LoanEntryUi.PayOffLoan", line);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_full_capex_take_queued_holds_lump_sum_payoff()
    {
        // Chain: Money.Decide repay → PayOffLoan → principal 0
        // Winner when a Full-CAPEX take is still queued: hold the lump-sum payoff.
        WinRun.ClearPending();
        WinRun.NotePending(BusinessTypes.Gym);
        var loan = CoveringLoan();
        var money = Money.Decide(
            stage: 1,
            cash: 20_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers: new[]
            {
                new LoanOffer(20_000m, 70, BankLoan.Vantander),
            },
            loan: loan,
            bestPaybackRate: 0.08m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: null,
            cash: 20_000m,
            reserve: Money.Reserve(500m),
            money: money,
            run: null);
        var pick = BankLoan.FulfillRepay(
            step.Detail,
            loan,
            cash: 20_000m,
            dailyCost: 500m,
            higherRoiQueued: true,
            api: GameApi.Live());

        Assert.False(money.Chosen);
        Assert.NotEqual("repay", money.Action);
        Assert.NotEqual("repay 5000", step.Detail);
        Assert.False(pick.Repaid);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, pick));
        WinRun.ClearPending();
    }

    [Fact]
    public void Money_decide_holds_lump_sum_when_pending_imports_eat_the_surplus()
    {
        var loan = CoveringLoan();
        var pick = Money.Decide(
            stage: 2,
            cash: 5_200m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: loan,
            bestPaybackRate: 0.08m,
            pendingImports: 200m);
        var repaid = BankLoan.Repay(
            loan,
            bestPaybackRate: 0.08m,
            GameApi.Live(),
            cash: 5_200m,
            dailyCost: 10m,
            pendingImports: 200m);

        Assert.Equal(70m, Money.Reserve(10m));
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
        Assert.False(repaid.Repaid);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, repaid));
    }

    [Fact]
    public void Money_decide_holds_lump_sum_when_hq_office_or_warehouse_is_queued()
    {
        var loan = CoveringLoan();
        var hq = Money.Decide(
            stage: 2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: loan,
            bestPaybackRate: 0.08m,
            higherRoiQueued: true);
        var repaid = BankLoan.Repay(
            loan,
            bestPaybackRate: 0.08m,
            GameApi.Live(),
            cash: 50_000m,
            dailyCost: 10m,
            higherRoiQueued: true);

        Assert.False(hq.Chosen);
        Assert.Equal("", hq.Action);
        Assert.False(repaid.Repaid);
        Assert.Equal(5_000m, BankLoan.PrincipalAfter(loan, repaid));
    }

    [Fact]
    public void Chain_payoff_clears_cost_read_loan()
    {
        // Chain: loan.taken → cost.read loan → Money.Decide repay → PayOffLoan → principal 0 → cost.read loan
        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Jensen),
            new LoanOffer(5_000m, 40, BankLoan.Vantander),
        };
        var taken = BankLoan.Fulfill("loan 5000", offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(taken.Taken);
        Assert.Equal(5_000m, taken.Amount);

        var live = new LoanBalance(
            remaining: taken.Amount,
            dailyInterest: 20,
            interestRate: 0.12m,
            dailyPayment: taken.DailyPayment);
        var before = DailyCost.FromLoans(new[] { live });
        Assert.Equal(60m, before);

        var money = Money.Decide(
            stage: 2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: live,
            bestPaybackRate: 0.08m);
        var pick = BankLoan.FulfillRepay(
            "repay " + money.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            live,
            cash: 50_000m,
            dailyCost: 10m,
            api: GameApi.Live());
        var remaining = BankLoan.PrincipalAfter(live, pick);
        var paidOff = new LoanBalance(remaining, dailyInterest: 0, interestRate: 0m, dailyPayment: 0);
        var after = DailyCost.FromLoans(remaining <= 0m ? Array.Empty<LoanBalance>() : new[] { paidOff });
        var parts = DailyCost.Read(Array.Empty<FinancialDay>(), today: 9, loanPayments: after, truckCost: 0m);

        using var dir = new TempLog();
        BankLoan.RecordTake(dir.Path, taken, day: 6);
        var repaidLine = BankLoan.RecordRepay(dir.Path, pick, day: 8);
        var costLine = DailyCost.Record(dir.Path, DailyCost.Line(9, cash: 45_000m, parts));

        Assert.True(money.Chosen);
        Assert.Equal("repay", money.Action);
        Assert.True(pick.Repaid);
        Assert.Equal("LoanEntryUi.PayOffLoan", pick.Call);
        Assert.Equal(0m, remaining);
        Assert.Equal(0m, after);
        Assert.Equal(0m, parts.Loan);
        Assert.Contains("loan.repaid ", repaidLine);
        Assert.Contains("loan=0", costLine);
    }

    private static LoanBalance CoveringLoan()
    {
        return new LoanBalance(remaining: 5_000m, dailyInterest: 20, interestRate: 0.12m, dailyPayment: 40);
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-payoff").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
