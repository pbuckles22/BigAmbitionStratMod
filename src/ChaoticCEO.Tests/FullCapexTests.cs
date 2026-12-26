using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class FullCapexTests
{
    [Fact]
    public void FullCapex_need_is_deposit_fitout_seedstock_and_three_days_wages()
    {
        Assert.Equal(2, Money.SelfFundDays);
        Assert.Equal("Vantander Bank", BankLoan.Vantander);
        Assert.Equal("Jensen Capital", BankLoan.Jensen);
        Assert.Equal(17_100m, FullCapex.Need(deposit: 8_000m, fitOut: 6_000m, seedStock: 2_500m, dailyWages: 200m));
        Assert.Equal(0m, FullCapex.Need(deposit: -1m, fitOut: -1m, seedStock: -1m, dailyWages: -1m));
        Assert.Equal(17_100m, FullCapex.ForSite(
            upfrontCost: 14_092m,
            deposit: 8_000m,
            fitOut: 6_000m,
            seedStock: 2_500m,
            dailyWages: 200m));
        Assert.Equal(16_500m, FullCapex.ForSite(
            upfrontCost: 14_092m,
            deposit: 8_000m,
            fitOut: 6_000m,
            seedStock: 2_500m,
            dailyWages: 0m));
        Assert.Equal(56.5119m, FullCapex.WagesForNextStore(empireWages: 56.5119m, ownedStores: 1));
        Assert.Equal(56.5119m, FullCapex.WagesForNextStore(empireWages: 113.0238m, ownedStores: 2));
    }

    [Fact]
    public void BankLoan_gym_setup_is_ready_after_ops_without_a_cashier()
    {
        Assert.True(BankLoan.SetupReady(opsSeen: true, cashierSeen: false));
        Assert.True(BankLoan.SetupReady(opsSeen: false, cashierSeen: true));
        Assert.False(BankLoan.SetupReady(opsSeen: false, cashierSeen: false));
    }

    [Fact]
    public void WinRun_holds_the_later_rent_when_cash_is_short_and_money_does_not_loan()
    {
        WinRun.ClearPending();
        WinRun.NotePending(BusinessTypes.Gym);
        var proven = ReadyGym();
        var thirty = ThirtyCapLot();
        var owned = StarterOwned();

        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 20_000m,
            reserve: 0m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 20_000m);
        Assert.True(scored.Chosen);

        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 20_000m,
            reserve: 0m,
            money: MoneyPick.None(),
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 20_000m);

        Assert.NotEqual("where", step.Kind);
        Assert.Equal(BusinessTypes.Gym, WinRun.PendingOpen);
        WinRun.ClearPending();
    }

    [Fact]
    public void Money_decide_after_store_one_sizes_the_loan_to_full_capex_need()
    {
        var need = FullCapex.Need(deposit: 8_000m, fitOut: 6_000m, seedStock: 2_500m, dailyWages: 200m);
        var pick = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 100m,
            projectedDailyProfit: 1_200m,
            offers: new[]
            {
                new LoanOffer(12_000m, 80, BankLoan.Vantander),
                new LoanOffer(40_000m, 200, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: need,
            ownedStores: 1);

        Assert.Equal(17_100m, need);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(12_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void Money_decide_prefers_vantander_when_both_banks_cover_the_shortfall()
    {
        var pick = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_000m,
            offers: new[]
            {
                new LoanOffer(20_000m, 90, BankLoan.Jensen),
                new LoanOffer(20_000m, 70, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);

        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(20_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void Money_decide_takes_jensen_only_when_vantander_cannot_cover_the_full_shortfall()
    {
        var pick = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_000m,
            offers: new[]
            {
                new LoanOffer(5_000m, 40, BankLoan.Vantander),
                new LoanOffer(20_000m, 120, BankLoan.Jensen),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);

        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(20_000m, pick.Amount);
        Assert.Equal(BankLoan.Jensen, pick.Bank);
    }

    [Fact]
    public void Money_decide_does_not_take_a_partial_loan_when_neither_bank_covers()
    {
        var pick = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_000m,
            offers: new[]
            {
                new LoanOffer(5_000m, 40, BankLoan.Vantander),
                new LoanOffer(6_000m, 50, BankLoan.Jensen),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_waits_when_two_days_of_profit_cover_the_full_capex_shortfall()
    {
        var pick = Money.Decide(
            stage: 1,
            cash: 20_000m,
            dailyCost: 0m,
            projectedDailyProfit: 1_200m,
            offers: new[]
            {
                new LoanOffer(5_000m, 40, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_decide_rejects_a_full_capex_loan_whose_daily_payment_beats_loan_cover()
    {
        var pick = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 200m,
            offers: new[]
            {
                new LoanOffer(20_000m, 120, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
    }

    [Fact]
    public void Money_spend_room_exempts_a_fresh_full_capex_target_spend()
    {
        Assert.Equal(25m, Money.SpendRoom(cash: 170m, dailyCost: 10m));
        Assert.Equal(100m, Money.SpendRoom(cash: 170m, dailyCost: 10m, fullCapexSpend: true));
    }

    [Fact]
    public void Where_score_later_store_keeps_a_thirty_cap_when_loan_room_covers_full_capex()
    {
        var owned = new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };
        var thirty = new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 22_000m);

        var cashOnly = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);
        var withLoan = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 20_000m);

        Assert.False(cashOnly.Chosen);
        Assert.True(withLoan.Chosen);
        Assert.Equal("ba:street_broadway", withLoan.Street);
        Assert.Equal(22, withLoan.Number);
    }

    [Fact]
    public void Playbook_takes_the_full_capex_loan_before_the_unaffordable_rent()
    {
        WinRun.ClearPending();
        WinRun.NotePending(BusinessTypes.Gym);
        var money = new MoneyPick("loan", 20_000m, 70, true, BankLoan.Vantander);
        var thirty = new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 22_000m);
        var owned = new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };

        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedLots: owned,
            loanRoom: 20_000m);

        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 20000", step.Detail);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_roi_unlock_site_score_full_capex_vantander_loan_taken()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken
        // Winner when Vantander and Jensen both cover: Vantander Bank.
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var proven = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_thirdstreet 54",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 1600m,
                recentOpenDayProfits: new[] { 120m, 80m },
                businessType: BusinessTypes.Gym,
                completeWorkstations: Modes.GymDesks));
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };
        var thirty = new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 22_000m);
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 20_000m);
        Assert.True(scored.Chosen);
        Assert.Equal(22, scored.Number);

        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Jensen),
            new LoanOffer(20_000m, 70, BankLoan.Vantander),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.True(money.Chosen);
        Assert.Equal(BankLoan.Vantander, money.Bank);
        Assert.Equal(20_000m, money.Amount);

        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedLots: owned,
            loanRoom: 20_000m);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 20000", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(20_000m, pick.Amount);
        Assert.Equal(70, pick.DailyPayment);
        Assert.Equal(BankLoan.Vantander, pick.Bank);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-fullcapex-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 6);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=6 amount=20000 ", line);
            Assert.Contains("dailyPayment=70 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_full_capex_shortfall_jensen_when_vantander_cannot_cover()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → Jensen → loan.taken
        // Winner when Vantander cannot cover the full shortfall: Jensen Capital.
        WinRun.ClearPending();
        var offers = new[]
        {
            new LoanOffer(5_000m, 40, BankLoan.Vantander),
            new LoanOffer(20_000m, 120, BankLoan.Jensen),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_000m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Jensen, money.Bank);
        Assert.Equal(20_000m, money.Amount);

        WinRun.NotePending(BusinessTypes.Gym);
        var thirty = new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 22_000m);
        var owned = new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 8_000m,
            reserve: 0m,
            money: money,
            run: null,
            ownedLots: owned,
            loanRoom: 20_000m);
        Assert.Equal("loan 20000", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(BankLoan.Jensen, pick.Bank);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_roi_unlock_site_score_self_fund_wait_holds_the_rent()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → SelfFundDays wait → no rent
        // Winner while two days of profit cover the shortfall: wait.
        WinRun.ClearPending();
        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 20_000m,
            reserve: 0m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 20_000m);
        Assert.True(scored.Chosen);
        Assert.Equal(22, scored.Number);

        var money = Money.Decide(
            stage: 1,
            cash: 20_000m,
            dailyCost: 0m,
            projectedDailyProfit: 1_200m,
            offers: new[] { new LoanOffer(20_000m, 70, BankLoan.Vantander) },
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.False(money.Chosen);

        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 20_000m,
            reserve: 0m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 20_000m);
        Assert.NotEqual("where", step.Kind);
        Assert.NotEqual("money", step.Kind);
        Assert.Equal(BusinessTypes.Gym, WinRun.PendingOpen);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_gym_ops_full_capex_vantander_fulfill_beats_the_largest_offer()
    {
        // Chain: gym ops → ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken
        // Winner when the pulse Take would grab 40000 and Money.Decide sized 20000: Vantander 20000.
        Assert.True(BankLoan.SetupReady(opsSeen: true, cashierSeen: false));

        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 40_000m);
        Assert.True(scored.Chosen);

        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Jensen),
            new LoanOffer(20_000m, 70, BankLoan.Vantander),
            new LoanOffer(40_000m, 140, BankLoan.Vantander),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Vantander, money.Bank);
        Assert.Equal(20_000m, money.Amount);

        var largest = BankLoan.Take(1_200m, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.Equal(40_000m, largest.Amount);

        WinRun.ClearPending();
        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 40_000m);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 20000", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(20_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-fullcapex-ops-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 6);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=6 amount=20000 ", line);
            Assert.Contains("dailyPayment=70 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_gym_ops_full_capex_loan_taken_cost_read_loan()
    {
        // Chain: gym ops → ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken → cost.read loan
        // Winner when the pulse Take would grab 40000 and Money.Decide sized 20000: Vantander 20000, then cost.read loan=70.
        Assert.True(BankLoan.SetupReady(opsSeen: true, cashierSeen: false));

        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 40_000m);
        Assert.True(scored.Chosen);

        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Jensen),
            new LoanOffer(20_000m, 70, BankLoan.Vantander),
            new LoanOffer(40_000m, 140, BankLoan.Vantander),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Vantander, money.Bank);
        Assert.Equal(20_000m, money.Amount);

        var largest = BankLoan.Take(1_200m, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.Equal(40_000m, largest.Amount);

        WinRun.ClearPending();
        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 40_000m);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 20000", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(20_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
        Assert.Equal(70, pick.DailyPayment);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-fullcapex-cost-" + Guid.NewGuid().ToString("N")));
        try
        {
            var taken = BankLoan.RecordTake(dir.FullName, pick, day: 6);
            var live = new LoanBalance(
                remaining: pick.Amount,
                dailyInterest: 0,
                interestRate: 0m,
                dailyPayment: pick.DailyPayment);
            var payments = DailyCost.FromLoans(new[] { live });
            var parts = DailyCost.Read(Array.Empty<FinancialDay>(), today: 7, loanPayments: payments, truckCost: 0m);
            var costLine = DailyCost.Record(dir.FullName, DailyCost.Line(7, cash: 12_000m, parts));
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=6 amount=20000 ", taken);
            Assert.Contains("dailyPayment=70 ", taken);
            Assert.Equal(70m, payments);
            Assert.Equal(70m, parts.Loan);
            Assert.NotEqual(0m, parts.Loan);
            Assert.Contains("loan=70", costLine);
            Assert.DoesNotContain("loan=0", costLine);
            Assert.Contains(taken, log);
            Assert.Contains(costLine, log);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void BankLoan_capex_amount_is_the_full_shortfall_when_the_bank_can_lend_it()
    {
        Assert.Equal(17_101, BankLoan.CapexAmount(shortfall: 17_100.4m, maxBorrowable: 50_000));
        Assert.Equal(0, BankLoan.CapexAmount(shortfall: 17_100m, maxBorrowable: 12_000));
        Assert.Equal(0, BankLoan.CapexAmount(shortfall: 400m, maxBorrowable: 50_000));
    }

    [Fact]
    public void Money_decide_sizes_the_full_capex_loan_to_the_shortfall_not_half_max()
    {
        var offers = BankLoan.WithCapexOffer(
            new[]
            {
                new LoanOffer(500m, 10, BankLoan.Vantander),
                new LoanOffer(25_000m, 90, BankLoan.Vantander),
                new LoanOffer(50_000m, 180, BankLoan.Vantander),
            },
            shortfall: 17_100m,
            dailyPayment: 70,
            bank: BankLoan.Vantander);
        var pick = Money.Decide(
            stage: 1,
            cash: 8_000m,
            dailyCost: 0m,
            projectedDailyProfit: 2_000m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 25_100m,
            ownedStores: 1);

        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(17_100m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void BankLoan_with_capex_offer_skips_the_shortfall_when_the_bank_max_cannot_cover()
    {
        var offers = BankLoan.WithCapexOffer(
            new[]
            {
                new LoanOffer(500m, 10, BankLoan.Vantander),
                new LoanOffer(6_000m, 40, BankLoan.Vantander),
                new LoanOffer(12_000m, 80, BankLoan.Vantander),
            },
            shortfall: 17_100m,
            dailyPayment: 70,
            bank: BankLoan.Vantander);

        Assert.Equal(3, offers.Count);
        Assert.Equal(12_000m, offers[2].Amount);
    }

    [Fact]
    public void FullCapex_fresh_spend_stays_open_until_the_later_gym_is_ready()
    {
        Assert.True(FullCapex.FreshSpend(hasLoan: true, laterGymNeedsSetup: true));
        Assert.False(FullCapex.FreshSpend(hasLoan: true, laterGymNeedsSetup: false));
        Assert.False(FullCapex.FreshSpend(hasLoan: false, laterGymNeedsSetup: true));
    }

    [Fact]
    public void Chain_full_capex_shortfall_sized_vantander_offer_loan_taken()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → sized offer → Vantander → loan.taken
        // Winner when half-max is 25000 and the shortfall is 15500: Vantander 15500.
        WinRun.ClearPending();
        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 50_000m);
        Assert.True(scored.Chosen);

        var offers = BankLoan.WithCapexOffer(
            new[]
            {
                new LoanOffer(500m, 10, BankLoan.Jensen),
                new LoanOffer(25_000m, 110, BankLoan.Jensen),
                new LoanOffer(50_000m, 220, BankLoan.Jensen),
                new LoanOffer(500m, 8, BankLoan.Vantander),
                new LoanOffer(25_000m, 90, BankLoan.Vantander),
                new LoanOffer(50_000m, 180, BankLoan.Vantander),
            },
            shortfall: 15_500m,
            dailyPayment: 70,
            bank: BankLoan.Vantander);
        offers = BankLoan.WithCapexOffer(
            offers,
            shortfall: 15_500m,
            dailyPayment: 95,
            bank: BankLoan.Jensen);

        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Vantander, money.Bank);
        Assert.Equal(15_500m, money.Amount);

        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 50_000m);
        Assert.Equal("money", step.Kind);
        Assert.Equal("loan 15500", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(15_500m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-fullcapex-sized-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 6);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=6 amount=15500 ", line);
            Assert.Contains("dailyPayment=70 ", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_full_capex_shortfall_sized_jensen_when_vantander_cannot_cover()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → sized offer → Jensen → loan.taken
        // Winner when Vantander max is 12000 and the shortfall is 15500: Jensen 15500.
        WinRun.ClearPending();
        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 50_000m);
        Assert.True(scored.Chosen);

        var offers = BankLoan.WithCapexOffer(
            new[]
            {
                new LoanOffer(500m, 8, BankLoan.Vantander),
                new LoanOffer(6_000m, 30, BankLoan.Vantander),
                new LoanOffer(12_000m, 55, BankLoan.Vantander),
            },
            shortfall: 15_500m,
            dailyPayment: 70,
            bank: BankLoan.Vantander);
        offers = BankLoan.WithCapexOffer(
            offers,
            shortfall: 15_500m,
            dailyPayment: 95,
            bank: BankLoan.Jensen,
            maxBorrowable: 50_000);

        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Jensen, money.Bank);
        Assert.Equal(15_500m, money.Amount);

        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 50_000m);
        Assert.Equal("loan 15500", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        Assert.Equal(BankLoan.Jensen, pick.Bank);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_loan_taken_fresh_full_capex_rack_spend_clears_day_spend()
    {
        // Chain: ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken → rack spend
        // Winner when DaySpend would hold a 2500 rack: fresh Full-CAPEX spend room.
        WinRun.ClearPending();
        var proven = ReadyGym();
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            GymCover.Seed(26.16m).Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = StarterOwned();
        var thirty = ThirtyCapLot();
        var scored = Where.ScoreLaterStore(
            new[] { thirty },
            owned,
            cash: 10_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym,
            loanRoom: 20_000m);
        Assert.True(scored.Chosen);

        var offers = new[]
        {
            new LoanOffer(20_000m, 90, BankLoan.Jensen),
            new LoanOffer(20_000m, 70, BankLoan.Vantander),
        };
        var money = Money.Decide(
            stage: 1,
            cash: 10_000m,
            dailyCost: 500m,
            projectedDailyProfit: 1_200m,
            offers,
            loan: null,
            bestPaybackRate: 0.1m,
            fullCapexNeed: 22_000m,
            ownedStores: 1);
        Assert.Equal(BankLoan.Vantander, money.Bank);

        WinRun.NotePending(BusinessTypes.Gym);
        var step = WinRun.Next(
            stage: 1,
            opens: Array.Empty<OpenCandidate>(),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { thirty },
            cash: 10_000m,
            reserve: 3_500m,
            money: money,
            run: null,
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, GymCover.Seed(26.16m).Price, 26.16m),
            },
            ownedLots: owned,
            loanRoom: 20_000m);
        Assert.Equal("loan 20000", step.Detail);

        var pick = BankLoan.Fulfill(step.Detail, offers, alreadyBorrowed: false, GameApi.Live());
        Assert.True(pick.Taken);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-fullcapex-rack-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = BankLoan.RecordTake(dir.FullName, pick, day: 6);
            Assert.Contains("loan.taken version=" + LoadLog.Version + " day=6 amount=20000 ", line);

            var cashAfterLoan = 10_000m;
            var dailyCost = 500m;
            var clipped = Money.SpendRoom(cashAfterLoan, dailyCost);
            var exempt = FullCapex.FreshSpend(hasLoan: true, laterGymNeedsSetup: true);
            var room = Money.SpendRoom(cashAfterLoan, dailyCost, fullCapexSpend: exempt);
            Assert.Equal(1_625m, clipped);
            Assert.True(exempt);
            Assert.Equal(6_500m, room);

            var held = StorageRack.Order(
                "ba:street_broadway",
                22,
                target: 200,
                fixtureCap: 200,
                spendRoom: clipped,
                pending: false,
                floorRoom: true,
                GameApi.Live());
            var ordered = StorageRack.Order(
                "ba:street_broadway",
                22,
                target: 200,
                fixtureCap: 200,
                spendRoom: room,
                pending: false,
                floorRoom: true,
                GameApi.Live());
            Assert.False(held.Ordered);
            Assert.True(ordered.Ordered);
            Assert.Equal(StorageRack.Item, ordered.Item);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            WinRun.ClearPending();
        }
    }

    private static StoreHealth ReadyGym()
    {
        return StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_thirdstreet 54",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 1600m,
                recentOpenDayProfits: new[] { 120m, 80m },
                businessType: BusinessTypes.Gym,
                completeWorkstations: Modes.GymDesks));
    }

    private static OwnedLot[] StarterOwned()
    {
        return new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };
    }

    private static SiteCandidate ThirtyCapLot()
    {
        return new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 22_000m);
    }
}
