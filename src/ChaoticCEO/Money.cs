using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class MoneyPick
    {
        public MoneyPick(string action, decimal amount, int dailyPayment, bool chosen, string bank = "")
        {
            Action = action ?? "";
            Amount = amount;
            DailyPayment = dailyPayment;
            Chosen = chosen;
            Bank = bank ?? "";
        }

        public string Action { get; }

        public decimal Amount { get; }

        public int DailyPayment { get; }

        public bool Chosen { get; }

        public string Bank { get; }

        public static MoneyPick None()
        {
            return new MoneyPick("", 0m, 0, false);
        }
    }

    public static class Money
    {
        public const int ReserveDays = 7;

        public const int ImportDueHours = 48;

        public const decimal DaySpend = 0.25m;

        public const decimal LoanCover = BankLoan.LoanCover;

        public const decimal Stage1StoreNeed = 15_000m;

        public const int SelfFundDays = 2;

        public static decimal ProjectedProfit(decimal profit)
        {
            return profit > 0m ? profit : 0m;
        }

        public static decimal Reserve(decimal dailyCost, decimal pendingImports = 0m)
        {
            var days = dailyCost > 0m ? dailyCost * ReserveDays : 0m;
            var imports = pendingImports > 0m ? pendingImports : 0m;
            return days + imports;
        }

        public static decimal DueWithin48Hours(int currentDay, int nextDeliveryDay, decimal invoice)
        {
            if (invoice <= 0m || currentDay <= 0 || nextDeliveryDay <= 0)
            {
                return 0m;
            }

            var gap = nextDeliveryDay - currentDay;
            if (gap < 0 || gap > 2)
            {
                return 0m;
            }

            return invoice;
        }

        public static decimal SpendRoom(
            decimal cash,
            decimal dailyCost,
            bool fullCapexSpend = false,
            decimal pendingImports = 0m)
        {
            var above = cash - Reserve(dailyCost, pendingImports);
            if (above <= 0m)
            {
                return 0m;
            }

            return fullCapexSpend ? above : above * DaySpend;
        }

        public static decimal Available(decimal cash, decimal dailyCost, decimal pendingImports = 0m)
        {
            return cash - Reserve(dailyCost, pendingImports);
        }

        public static bool LumpSumReady(
            decimal cash,
            decimal dailyCost,
            decimal remaining,
            decimal pendingImports = 0m,
            bool higherRoiQueued = false)
        {
            if (remaining <= 0m || higherRoiQueued)
            {
                return false;
            }

            return Available(cash, dailyCost, pendingImports) >= remaining;
        }

        public static bool FullCapexTakeQueued(
            decimal cash,
            decimal dailyCost,
            decimal fullCapexNeed,
            int ownedStores,
            decimal pendingImports = 0m)
        {
            return ownedStores >= 1
                && fullCapexNeed > 0m
                && Available(cash, dailyCost, pendingImports) < fullCapexNeed;
        }

        public static bool GrowthEligible(CapitalItem? pendingTop)
        {
            return pendingTop != null
                && pendingTop.Cost > 0m
                && pendingTop.Target.Length > 0
                && pendingTop.Tier >= CapitalQueue.InFlight
                && pendingTop.Tier <= CapitalQueue.Growth;
        }

        public static decimal ExistingDailyPayments(
            LoanBalance? loan,
            decimal existingDailyPayments = 0m)
        {
            if (existingDailyPayments > 0m)
            {
                return existingDailyPayments;
            }

            if (loan != null && loan.Remaining > 0m && loan.DailyPayment > 0)
            {
                return loan.DailyPayment;
            }

            return 0m;
        }

        public static MoneyPick Decide(
            int stage,
            decimal cash,
            decimal dailyCost,
            decimal projectedDailyProfit,
            IReadOnlyList<LoanOffer>? offers,
            LoanBalance? loan,
            decimal bestPaybackRate,
            decimal fullCapexNeed = 0m,
            int ownedStores = 0,
            decimal pendingImports = 0m,
            bool higherRoiQueued = false,
            CapitalItem? pendingTop = null,
            decimal existingDailyPayments = 0m,
            decimal continuitySpend = 0m)
        {
            var growth = GrowthEligible(pendingTop);
            if (loan != null && loan.Remaining > 0m)
            {
                var queued = higherRoiQueued
                    || growth
                    || FullCapexTakeQueued(cash, dailyCost, fullCapexNeed, ownedStores, pendingImports);
                if (loan.InterestRate > bestPaybackRate
                    && LumpSumReady(cash, dailyCost, loan.Remaining, pendingImports, queued))
                {
                    return new MoneyPick("repay", loan.Remaining, 0, true);
                }

                if (!growth)
                {
                    return MoneyPick.None();
                }
            }

            if (offers == null || projectedDailyProfit <= 0m)
            {
                return MoneyPick.None();
            }

            if (!growth && stage != 1)
            {
                return MoneyPick.None();
            }

            var available = LoanAvailable(cash, dailyCost, pendingImports, continuitySpend);
            var target = LoanTarget(pendingTop, fullCapexNeed, ownedStores);
            if (available >= target)
            {
                return MoneyPick.None();
            }

            var shortfall = target - available;
            if (projectedDailyProfit * SelfFundDays >= shortfall)
            {
                return MoneyPick.None();
            }

            var existing = ExistingDailyPayments(loan, existingDailyPayments);
            var cover = projectedDailyProfit * LoanCover - existing;
            if (cover <= 0m)
            {
                return MoneyPick.None();
            }

            var requireFull = growth || (ownedStores >= 1 && fullCapexNeed > 0m);
            LoanOffer? winner = null;
            foreach (var offer in offers)
            {
                if (offer == null
                    || offer.Amount < BankLoan.MinimumAmount
                    || offer.DailyPayment <= 0
                    || offer.DailyPayment > cover)
                {
                    continue;
                }

                if (requireFull && offer.Amount < shortfall)
                {
                    continue;
                }

                if (offer.Amount < shortfall && winner != null && winner.Amount >= shortfall)
                {
                    continue;
                }

                if (winner == null
                    || BetterOffer(offer, winner, shortfall, requireFull))
                {
                    winner = offer;
                }
            }

            if (winner == null)
            {
                return MoneyPick.None();
            }

            return new MoneyPick("loan", winner.Amount, winner.DailyPayment, true, winner.Bank);
        }

        // Why Decide refused a loan that was in play. Empty when none was wanted.
        internal static string LoanRefusal(
            int stage,
            decimal cash,
            decimal dailyCost,
            decimal projectedDailyProfit,
            IReadOnlyList<LoanOffer>? offers,
            LoanBalance? loan,
            decimal fullCapexNeed,
            int ownedStores,
            decimal pendingImports,
            CapitalItem? pendingTop,
            decimal existingDailyPayments,
            decimal continuitySpend = 0m)
        {
            var growth = GrowthEligible(pendingTop);
            if (!growth && (stage != 1 || (loan != null && loan.Remaining > 0m)))
            {
                return "";
            }

            var shortfall = LoanTarget(pendingTop, fullCapexNeed, ownedStores)
                - LoanAvailable(cash, dailyCost, pendingImports, continuitySpend);
            if (shortfall <= 0m)
            {
                return "";
            }

            if (projectedDailyProfit <= 0m)
            {
                return "no_profit";
            }

            if (projectedDailyProfit * SelfFundDays >= shortfall)
            {
                return "self_fund";
            }

            // Live banks drop offers above cover, so an empty list is checked after cover.
            if (projectedDailyProfit * LoanCover - ExistingDailyPayments(loan, existingDailyPayments) <= 0m)
            {
                return "loan_cover";
            }

            return offers == null || offers.Count == 0 ? "no_offer" : "no_offer_fits";
        }

        internal static decimal LoanAvailable(
            decimal cash,
            decimal dailyCost,
            decimal pendingImports,
            decimal continuitySpend)
        {
            var available = Available(cash, dailyCost, pendingImports);
            if (continuitySpend <= 0m)
            {
                return available;
            }

            return JewelryFlagship.DurableAvailable(available, continuitySpend);
        }

        internal static decimal LoanTarget(CapitalItem? pendingTop, decimal fullCapexNeed, int ownedStores)
        {
            return GrowthEligible(pendingTop)
                ? pendingTop!.Cost
                : ownedStores >= 1 && fullCapexNeed > 0m ? fullCapexNeed : Stage1StoreNeed;
        }

        private static bool BetterOffer(LoanOffer offer, LoanOffer winner, decimal shortfall, bool requireFull)
        {
            if (requireFull)
            {
                var offerBank = BankRank(offer.Bank);
                var winnerBank = BankRank(winner.Bank);
                if (offerBank != winnerBank)
                {
                    return offerBank < winnerBank;
                }
            }

            if (winner.Amount < shortfall && offer.Amount >= shortfall)
            {
                return true;
            }

            if (offer.Amount >= shortfall
                && winner.Amount >= shortfall
                && offer.Amount < winner.Amount)
            {
                return true;
            }

            return offer.Amount < shortfall && offer.Amount > winner.Amount;
        }

        private static int BankRank(string? bank)
        {
            if (bank == BankLoan.Vantander)
            {
                return 0;
            }

            if (bank == BankLoan.Jensen)
            {
                return 1;
            }

            return 2;
        }
    }
}
