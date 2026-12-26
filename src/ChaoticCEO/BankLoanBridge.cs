using System.Collections.Generic;
using Buildings;
using Entities;
using Helpers;
using Player.SaveSystem;
using SpecialServices.Bank;

namespace ChaoticCEO
{
    public static class BankLoanBridge
    {
        public static bool HasLoan()
        {
            var current = SaveGameManager.Current;
            return current?.Loans != null && current.Loans.Count > 0;
        }

        public static IReadOnlyList<LoanBalance> LiveLoans()
        {
            var rows = new List<LoanBalance>();
            var current = SaveGameManager.Current;
            if (current?.Loans == null)
            {
                return rows;
            }

            foreach (var loan in current.Loans)
            {
                if (loan == null || loan.remainingAmount <= 0f)
                {
                    continue;
                }

                var remaining = (decimal)loan.remainingAmount;
                var rate = loan.dailyInterest <= 0 || remaining <= 0m
                    ? 0m
                    : (decimal)loan.dailyInterest / remaining;
                rows.Add(new LoanBalance(remaining, loan.dailyInterest, rate, loan.dailyPayment));
            }

            return rows;
        }

        public static IReadOnlyList<LoanOffer> Offers(
            decimal projectedDailyProfit,
            decimal fullCapexShortfall = 0m,
            decimal existingDailyPayments = 0m)
        {
            var offers = new List<LoanOffer>();
            var current = SaveGameManager.Current;
            if (current == null || projectedDailyProfit <= 0m)
            {
                return offers;
            }

            var cover = BankLoan.CoverRoom(projectedDailyProfit, existingDailyPayments);
            foreach (var bank in Banks())
            {
                if (bank.address == null || bank.settings == null)
                {
                    continue;
                }

                var max = MaxBorrowable(current, bank.address, bank.settings);
                if (max < (int)BankLoan.MinimumAmount)
                {
                    continue;
                }

                var candidates = new[] { (int)BankLoan.MinimumAmount, max / 2, max };
                foreach (var amount in candidates)
                {
                    if (amount < (int)BankLoan.MinimumAmount)
                    {
                        continue;
                    }

                    var daily = LoanHelper.CalculateDailyPayment(amount, bank.settings);
                    if (daily <= 0 || daily > cover)
                    {
                        continue;
                    }

                    offers.Add(new LoanOffer(amount, daily, bank.name));
                }

                var sized = BankLoan.CapexAmount(fullCapexShortfall, max);
                if (sized <= 0)
                {
                    continue;
                }

                var sizedDaily = LoanHelper.CalculateDailyPayment(sized, bank.settings);
                if (sizedDaily <= 0 || sizedDaily > cover)
                {
                    continue;
                }

                offers = new List<LoanOffer>(BankLoan.WithCapexOffer(offers, fullCapexShortfall, sizedDaily, bank.name, max));
            }

            return offers;
        }

        public static bool Take(LoanTakePick? pick)
        {
            if (pick == null || !pick.Taken || pick.Amount < BankLoan.MinimumAmount)
            {
                return false;
            }

            var current = SaveGameManager.Current;
            var bank = BankNamed(pick.Bank);
            if (current == null || bank.address == null || bank.settings == null)
            {
                return false;
            }

            try
            {
                if (current.Loans == null)
                {
                    current.Loans = new List<Loan>();
                }

                var amount = (float)pick.Amount;
                var maxBorrowable = MaxBorrowable(current, bank.address, bank.settings);
                if (amount > maxBorrowable)
                {
                    return false;
                }

                var interest = LoanHelper.CalculateDailyInterestPayment(amount, bank.settings);
                var loan = new Loan(amount, interest, pick.DailyPayment, bank.address);
                current.Loans.Add(loan);
                var data = new Dictionary<string, string>
                {
                    {
                        "businessName",
                        BuildingHelper.GetBuildingRegistration(bank.address)?.BusinessName ?? "Bank"
                    },
                };
                var info = new TransactionInfo("ba:transaction_loanpayout", data, isTaxDeductible: false);
                GameManager.ChangeMoneySafe(amount, info, null, null, force: true);
                GameEvent.Invoke(GameIds.EventNewLoan);
                SaveGameManager.MarkChange();
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "BankLoanBridge.Take.1", "");
                return false;
            }
        }

        // Build 3682 stacks notes: BankDialog.LoanRequest always Loans.Add
        // (.decompiled/BigAmbitions/Dialogs/BankDialog.cs:218-240). A second take
        // is denied only when this bank or the global economy cap is exhausted.
        // Mirrors LoanEntryUi.PayOffLoan (.decompiled/BigAmbitions/LoanEntryUi.cs:119-132).
        // That method is private on the loan HUD, so this bridge applies the same full-principal cash hit.
        public static bool Repay(LoanRepayPick? pick)
        {
            if (pick == null || !pick.Repaid || pick.Amount <= 0m)
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current?.Loans == null || current.Loans.Count == 0)
            {
                return false;
            }

            try
            {
                var loan = current.Loans[0];
                if (loan == null || loan.remainingAmount <= 0f)
                {
                    return false;
                }

                var remaining = loan.remainingAmount;
                if ((float)pick.Amount + 0.01f < remaining)
                {
                    return false;
                }

                var amount = remaining;
                var bankName = BuildingHelper.GetBuildingRegistration(loan.bankAddress)?.BusinessName ?? "Bank";
                var info = new TransactionInfo(
                    "ba:transaction_loanpayoff",
                    new Dictionary<string, string> { { "businessName", bankName } },
                    isTaxDeductible: false);
                if (!GameManager.ChangeMoneySafe(-amount, info, null, null, force: false, showNotification: true))
                {
                    return false;
                }

                loan.remainingAmount -= amount;
                if (loan.remainingAmount <= 0f)
                {
                    current.Loans.Remove(loan);
                    GameEvent.Invoke("ba:gameevent_loanpaid");
                }

                SaveGameManager.MarkChange();
                return loan.remainingAmount <= 0f || !current.Loans.Contains(loan);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "BankLoanBridge.Repay.1", "");
                return false;
            }
        }

        private static int MaxBorrowable(GameInstance current, Address bankAddress, BankSettings settings)
        {
            var remainingTotal = 0f;
            var remainingAtBank = 0f;
            if (current.Loans != null)
            {
                foreach (var loan in current.Loans)
                {
                    if (loan == null)
                    {
                        continue;
                    }

                    remainingTotal += loan.remainingAmount;
                    if (loan.bankAddress == bankAddress)
                    {
                        remainingAtBank += loan.remainingAmount;
                    }
                }
            }

            var wealthBeforeLoans = PlayerHelper.GetPersonalWealth().WealthBeforeLoans;
            var dailyIncome = PlayerHelper.CalculateDailyIncome();
            var paybackDays = LoanHelper.CalculatePayBackDays(settings);
            var tutorialFloorActive = TutorialHelper.IsTutorialEnabled()
                && (current.CompletedQuestEntries == null
                    || !current.CompletedQuestEntries.Contains("tutorial_quest_establish_first_business_objective_1"));
            return BankLoan.MaxBorrowable(
                settings.maxTotalLoanAmount,
                remainingAtBank,
                remainingTotal,
                wealthBeforeLoans,
                dailyIncome,
                paybackDays,
                tutorialFloorActive);
        }

        private static (Address? address, BankSettings? settings) FirstBank()
        {
            foreach (var bank in Banks())
            {
                return (bank.address, bank.settings);
            }

            return (null, null);
        }

        private static (Address? address, BankSettings? settings, string name) BankNamed(string? name)
        {
            (Address? address, BankSettings? settings, string name) fallback = (null, null, "");
            foreach (var bank in Banks())
            {
                if (fallback.address == null)
                {
                    fallback = bank;
                }

                if (!string.IsNullOrEmpty(name) && bank.name == name)
                {
                    return bank;
                }
            }

            return string.IsNullOrEmpty(name) ? fallback : (null, null, "");
        }

        private static List<(Address address, BankSettings settings, string name)> Banks()
        {
            var rows = new List<(Address address, BankSettings settings, string name)>();
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration?.Address == null)
                {
                    continue;
                }

                var settings = LoanHelper.GetBankSettings(registration.Address);
                if (settings == null)
                {
                    continue;
                }

                rows.Add((registration.Address, settings, registration.BusinessName ?? ""));
            }

            return rows;
        }
    }
}
