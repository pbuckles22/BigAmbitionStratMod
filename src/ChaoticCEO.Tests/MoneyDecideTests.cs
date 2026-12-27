using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class MoneyDecideTests
{
    [Fact]
    public void Money_names_reserve_days_and_day_spend()
    {
        Assert.Equal(7, Money.ReserveDays);
        Assert.Equal(0.25m, Money.DaySpend);
        Assert.Equal(BankLoan.LoanCover, Money.LoanCover);
    }

    [Fact]
    public void Money_reserve_is_reserve_days_of_total_costs()
    {
        Assert.Equal(70m, Money.Reserve(10m));
        Assert.Equal(0m, Money.Reserve(0m));
        Assert.Equal(0m, Money.Reserve(-1m));
    }

    [Fact]
    public void Money_available_keeps_pending_imports_inside_reserve_once()
    {
        var pending = Money.DueWithin48Hours(currentDay: 21, nextDeliveryDay: 22, invoice: 200m);
        Assert.Equal(200m, pending);
        Assert.Equal(270m, Money.Reserve(10m, pending));
        Assert.Equal(4_930m, Money.Available(5_200m, 10m, pending));
        Assert.Equal(4_930m, 5_200m - Money.Reserve(10m, pending));
    }

    [Fact]
    public void Money_spend_room_is_day_spend_of_cash_above_reserve()
    {
        Assert.Equal(25m, Money.SpendRoom(cash: 170m, dailyCost: 10m));
        Assert.Equal(0m, Money.SpendRoom(cash: 70m, dailyCost: 10m));
        Assert.Equal(0m, Money.SpendRoom(cash: 69m, dailyCost: 10m));
    }

    [Fact]
    public void Money_spend_room_locks_pending_imports_due_within_48h()
    {
        var pending = Money.DueWithin48Hours(currentDay: 91, nextDeliveryDay: 92, invoice: 200m);
        Assert.Equal(200m, pending);
        Assert.Equal(270m, Money.Reserve(10m, pending));
        Assert.Equal(25m, Money.SpendRoom(cash: 170m, dailyCost: 10m));
        Assert.Equal(0m, Money.SpendRoom(cash: 170m, dailyCost: 10m, pendingImports: pending));
        Assert.Equal(7.5m, Money.SpendRoom(cash: 300m, dailyCost: 10m, pendingImports: pending));
        Assert.Equal(30m, Money.SpendRoom(cash: 300m, dailyCost: 10m, fullCapexSpend: true, pendingImports: pending));
        Assert.NotEqual(
            Money.SpendRoom(cash: 300m, dailyCost: 10m),
            Money.SpendRoom(cash: 300m, dailyCost: 10m, pendingImports: pending));
    }

    [Fact]
    public void Money_decide_stage_one_takes_a_shortfall_loan_under_loan_cover()
    {
        var pick = Money.Decide(
            1,
            cash: 1_200m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(1_000m, 80),
                new LoanOffer(14_000m, 100),
                new LoanOffer(40_000m, 100),
            },
            loan: null,
            bestPaybackRate: 0.1m);

        Assert.Equal(Money.Stage1StoreNeed, 15_000m);
        Assert.Equal(2, Money.SelfFundDays);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(14_000m, pick.Amount);
        Assert.Equal(100, pick.DailyPayment);
    }

    [Fact]
    public void Money_decide_skips_a_loan_when_cash_already_covers_stage_one()
    {
        var pick = Money.Decide(
            1,
            cash: 18_000m,
            dailyCost: 0m,
            projectedDailyProfit: 1_600m,
            offers: new[]
            {
                new LoanOffer(40_000m, 100),
            },
            loan: null,
            bestPaybackRate: 0.1m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_waits_when_two_days_of_profit_cover_the_shortfall()
    {
        var pick = Money.Decide(
            1,
            cash: 10_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_500m,
            offers: new[]
            {
                new LoanOffer(5_000m, 50),
            },
            loan: null,
            bestPaybackRate: 0.1m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_rejects_a_loan_whose_daily_payment_beats_loan_cover()
    {
        var pick = Money.Decide(
            1,
            cash: 1_000m,
            dailyCost: 10m,
            projectedDailyProfit: 100m,
            offers: new[]
            {
                new LoanOffer(2_000m, 60),
            },
            loan: null,
            bestPaybackRate: 0.1m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
        Assert.Equal(0m, pick.Amount);
    }

    [Fact]
    public void Money_decide_repays_when_interest_beats_the_best_payback_rate()
    {
        var pick = Money.Decide(
            2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: new LoanBalance(remaining: 5_000m, dailyInterest: 20, interestRate: 0.12m),
            bestPaybackRate: 0.08m);

        Assert.True(pick.Chosen);
        Assert.Equal("repay", pick.Action);
        Assert.Equal(5_000m, pick.Amount);
    }

    [Fact]
    public void Money_decide_keeps_a_loan_whose_interest_does_not_beat_payback()
    {
        var pick = Money.Decide(
            2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: Array.Empty<LoanOffer>(),
            loan: new LoanBalance(remaining: 5_000m, dailyInterest: 20, interestRate: 0.05m),
            bestPaybackRate: 0.08m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_repay_beats_a_fresh_loan_when_both_qualify()
    {
        var pick = Money.Decide(
            1,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(2_000m, 80),
            },
            loan: new LoanBalance(remaining: 1_000m, dailyInterest: 10, interestRate: 0.2m),
            bestPaybackRate: 0.05m);

        Assert.True(pick.Chosen);
        Assert.Equal("repay", pick.Action);
        Assert.Equal(1_000m, pick.Amount);
    }

    [Fact]
    public void Money_decide_stage_two_does_not_take_a_bootstrap_loan()
    {
        var pick = Money.Decide(
            2,
            cash: 50_000m,
            dailyCost: 10m,
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(2_000m, 80),
            },
            loan: null,
            bestPaybackRate: 0.1m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_skips_blank_offers_and_empty_lists()
    {
        var missing = Money.Decide(1, 1_000m, 10m, 200m, null, null, 0.1m);
        var empty = Money.Decide(1, 1_000m, 10m, 200m, Array.Empty<LoanOffer>(), null, 0.1m);

        Assert.False(missing.Chosen);
        Assert.False(empty.Chosen);
    }

    [Fact]
    public void Money_spend_room_never_spends_the_reserve()
    {
        var reserve = Money.Reserve(40m);
        Assert.Equal(280m, reserve);
        Assert.Equal(0m, Money.SpendRoom(cash: reserve, dailyCost: 40m));
        Assert.Equal(5m, Money.SpendRoom(cash: reserve + 20m, dailyCost: 40m));
    }
}
