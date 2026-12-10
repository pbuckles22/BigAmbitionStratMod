using ChaoticCEO;

namespace ChaoticCEO.Tests;

// 19.4.12: Sec 4 Finding 3 — shared constant pairs alias one canonical owner so they cannot drift.
public class SharedConstantsTests
{
    [Fact]
    public void Reserve_days_matches_between_money_and_audit()
    {
        Assert.Equal(7, Money.ReserveDays);
        Assert.Equal(Money.ReserveDays, Audit.ReserveDays);
    }

    [Fact]
    public void Heal_cap_matches_between_audit_and_supply_night()
    {
        Assert.Equal(10, Audit.HealCap);
        Assert.Equal(Audit.HealCap, SupplyNight.HealCap);
    }

    [Fact]
    public void Heal_strike_max_matches_between_audit_and_remote_shelf()
    {
        Assert.Equal(3, Audit.HealStrikeMax);
        Assert.Equal(Audit.HealStrikeMax, RemoteShelf.HealStrikeMax);
    }

    [Fact]
    public void Close_limit_matches_between_advisor_and_overlay()
    {
        Assert.Equal(10, Advisor.CloseLimit);
        Assert.Equal(Advisor.CloseLimit, Overlay.CloseLimit);
    }

    [Fact]
    public void Payback_max_matches_between_real_estate_and_rival_takeover()
    {
        Assert.Equal(365, RealEstate.PaybackMax);
        Assert.Equal(RealEstate.PaybackMax, RivalTakeover.PaybackMax);
    }

    [Fact]
    public void Remote_hours_match_between_remote_ops_and_remote_cashier()
    {
        Assert.Equal(8, RemoteOps.StartHour);
        Assert.Equal(16, RemoteOps.EndHour);
        Assert.Equal(RemoteOps.StartHour, RemoteCashier.StartHour);
        Assert.Equal(RemoteOps.EndHour, RemoteCashier.EndHour);
    }

    [Fact]
    public void Reserve_days_chain_agrees_between_money_and_audit_cash_check()
    {
        // Chain: Money.ReserveDays → Money.Reserve → Audit.ReserveDays → Audit.CashBelowReserve
        const decimal dailyCost = 100m;
        var reserve = Money.Reserve(dailyCost);

        Assert.Equal(0, Audit.CashBelowReserve(reserve, dailyCost));
        Assert.Equal(1, Audit.CashBelowReserve(reserve - 1m, dailyCost));
    }

    [Fact]
    public void Payback_max_chain_agrees_between_real_estate_and_rival_takeover()
    {
        // Chain: RealEstate.PaybackMax → RivalTakeover.PaybackMax → RivalTakeover.BeatsPayback
        const decimal dailyProfit = 100m;
        var exactBoundary = dailyProfit * RealEstate.PaybackMax;

        Assert.True(RivalTakeover.BeatsPayback(exactBoundary, dailyProfit));
        Assert.False(RivalTakeover.BeatsPayback(exactBoundary - 1m, dailyProfit));
    }
}
