using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class LoanOffer
    {
        public LoanOffer(decimal amount, int dailyPayment, string bank = "")
        {
            Amount = amount;
            DailyPayment = dailyPayment;
            Bank = bank ?? "";
        }

        public decimal Amount { get; }

        public int DailyPayment { get; }

        public string Bank { get; }
    }

    public sealed class LoanBalance
    {
        public LoanBalance(decimal remaining, int dailyInterest, decimal interestRate, int dailyPayment = 0)
        {
            Remaining = remaining;
            DailyInterest = dailyInterest;
            InterestRate = interestRate;
            DailyPayment = dailyPayment;
        }

        public decimal Remaining { get; }

        public int DailyInterest { get; }

        public decimal InterestRate { get; }

        public int DailyPayment { get; }
    }

    public sealed class LoanTakePick
    {
        public LoanTakePick(bool taken, decimal amount, int dailyPayment, string call, string bank = "")
        {
            Taken = taken;
            Amount = amount;
            DailyPayment = dailyPayment;
            Call = call ?? "";
            Bank = bank ?? "";
        }

        public bool Taken { get; }

        public decimal Amount { get; }

        public int DailyPayment { get; }

        public string Call { get; }

        public string Bank { get; }
    }

    public sealed class LoanRepayPick
    {
        public LoanRepayPick(bool repaid, decimal amount, string call)
        {
            Repaid = repaid;
            Amount = amount;
            Call = call ?? "";
        }

        public bool Repaid { get; }

        public decimal Amount { get; }

        public string Call { get; }
    }

    public static class BankLoan
    {
        public const decimal LoanCover = 0.5m;

        public const decimal MinimumAmount = 500m;

        public const string Vantander = "Vantander Bank";

        public const string Jensen = "Jensen Capital";

        public const float TutorialEconomyFloor = 15500f;

        // Mirrors BankDialog.LoanRequest + GetEconomyMaxLoanAmount (.decompiled/BigAmbitions/Dialogs/BankDialog.cs:218-229, 346-359).
        public static int MaxBorrowable(
            float bankMaxTotal,
            float remainingAtBank,
            float remainingTotal,
            float wealthBeforeLoans,
            float dailyIncome,
            int paybackDays,
            bool tutorialFloorActive)
        {
            var bankRoom = System.Math.Max(0f, bankMaxTotal - remainingAtBank);
            var economyBase = tutorialFloorActive ? TutorialEconomyFloor : 0f;
            if (wealthBeforeLoans > economyBase)
            {
                economyBase = wealthBeforeLoans;
            }

            var incomeCap = dailyIncome * paybackDays * 0.25f;
            if (incomeCap > economyBase)
            {
                economyBase = incomeCap;
            }

            var economyRoom = (float)System.Math.Floor(System.Math.Max(0f, economyBase - remainingTotal));
            return (int)System.Math.Floor(System.Math.Min(bankRoom, economyRoom));
        }

        public static bool SoakUnlocked(bool saveHasLoan, bool logRecorded)
        {
            return saveHasLoan || logRecorded;
        }

        public static bool SetupReady(bool opsSeen, bool cashierSeen)
        {
            return opsSeen || cashierSeen;
        }

        public static int CapexAmount(decimal shortfall, int maxBorrowable)
        {
            if (maxBorrowable < (int)MinimumAmount || shortfall < MinimumAmount)
            {
                return 0;
            }

            var need = (int)System.Math.Ceiling(shortfall);
            if (need < (int)MinimumAmount || need > maxBorrowable)
            {
                return 0;
            }

            return need;
        }

        public static IReadOnlyList<LoanOffer> WithCapexOffer(
            IReadOnlyList<LoanOffer>? offers,
            decimal shortfall,
            int dailyPayment,
            string? bank,
            int maxBorrowable = 0)
        {
            var rows = new List<LoanOffer>();
            var max = maxBorrowable > 0 ? maxBorrowable : 0;
            var name = bank ?? "";
            if (offers != null)
            {
                foreach (var offer in offers)
                {
                    if (offer == null)
                    {
                        continue;
                    }

                    rows.Add(offer);
                    if (offer.Bank == name && offer.Amount > max)
                    {
                        max = (int)offer.Amount;
                    }
                }
            }

            var sized = CapexAmount(shortfall, max);
            if (sized <= 0 || dailyPayment <= 0 || name.Length == 0)
            {
                return rows;
            }

            foreach (var offer in rows)
            {
                if (offer.Bank == name && offer.Amount == sized)
                {
                    return rows;
                }
            }

            rows.Add(new LoanOffer(sized, dailyPayment, name));
            return rows;
        }

        public static decimal CoverRoom(decimal projectedDailyProfit, decimal existingDailyPayments = 0m)
        {
            var room = projectedDailyProfit * LoanCover - (existingDailyPayments > 0m ? existingDailyPayments : 0m);
            return room > 0m ? room : 0m;
        }

        public static decimal SumDailyPayments(IReadOnlyList<LoanBalance>? loans)
        {
            var total = 0m;
            if (loans == null)
            {
                return total;
            }

            foreach (var loan in loans)
            {
                if (loan == null || loan.Remaining <= 0m || loan.DailyPayment <= 0)
                {
                    continue;
                }

                total += loan.DailyPayment;
            }

            return total;
        }

        public static LoanTakePick Take(
            decimal projectedDailyProfit,
            IReadOnlyList<LoanOffer>? offers,
            bool alreadyBorrowed,
            ApiNote? api,
            decimal existingDailyPayments = 0m)
        {
            _ = alreadyBorrowed;
            var call = api == null ? "" : api.Call("loan");
            if (offers == null || call.Length == 0 || projectedDailyProfit <= 0m)
            {
                return NoneTake();
            }

            var cover = CoverRoom(projectedDailyProfit, existingDailyPayments);
            LoanOffer? winner = null;
            foreach (var offer in offers)
            {
                if (offer == null
                    || offer.Amount < MinimumAmount
                    || offer.DailyPayment <= 0
                    || offer.DailyPayment > cover)
                {
                    continue;
                }

                if (winner == null || offer.Amount >= winner.Amount)
                {
                    winner = offer;
                }
            }

            if (winner == null)
            {
                return NoneTake();
            }

            return new LoanTakePick(true, winner.Amount, winner.DailyPayment, call, winner.Bank);
        }

        // Playbook detail "loan 15500" is the offer Money.Decide already chose.
        // Dialogs.BankDialog.LoanRequest only opens the dialog; it does not pay out.
        public static LoanTakePick Fulfill(
            string? detail,
            IReadOnlyList<LoanOffer>? offers,
            bool alreadyBorrowed,
            ApiNote? api,
            decimal existingDailyPayments = 0m,
            decimal projectedDailyProfit = 0m)
        {
            _ = alreadyBorrowed;
            var call = api == null ? "" : api.Call("loan");
            if (offers == null || call.Length == 0 || string.IsNullOrEmpty(detail))
            {
                return NoneTake();
            }

            const string prefix = "loan ";
            if (!detail.StartsWith(prefix, System.StringComparison.Ordinal))
            {
                return NoneTake();
            }

            if (!decimal.TryParse(
                detail.Substring(prefix.Length),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var amount))
            {
                return NoneTake();
            }

            LoanOffer? winner = null;
            foreach (var offer in offers)
            {
                if (offer == null
                    || offer.Amount != amount
                    || offer.Amount < MinimumAmount
                    || offer.DailyPayment <= 0)
                {
                    continue;
                }

                if (winner == null
                    || (offer.Bank == Vantander && winner.Bank != Vantander)
                    || (offer.Bank == winner.Bank && offer.DailyPayment < winner.DailyPayment))
                {
                    winner = offer;
                }
            }

            if (winner == null)
            {
                return NoneTake();
            }

            if (projectedDailyProfit > 0m
                && winner.DailyPayment > CoverRoom(projectedDailyProfit, existingDailyPayments))
            {
                return NoneTake();
            }

            return new LoanTakePick(true, winner.Amount, winner.DailyPayment, call, winner.Bank);
        }

        public static LoanRepayPick Repay(
            LoanBalance? loan,
            decimal bestPaybackRate,
            ApiNote? api,
            decimal? cash = null,
            decimal dailyCost = 0m,
            decimal pendingImports = 0m,
            bool higherRoiQueued = false)
        {
            var call = api == null ? "" : api.Call("loan repay");
            if (loan == null || loan.Remaining <= 0m || call.Length == 0)
            {
                return NoneRepay();
            }

            if (loan.InterestRate <= bestPaybackRate)
            {
                return NoneRepay();
            }

            if (cash.HasValue
                && !Money.LumpSumReady(cash.Value, dailyCost, loan.Remaining, pendingImports, higherRoiQueued))
            {
                return NoneRepay();
            }

            return new LoanRepayPick(true, loan.Remaining, call);
        }

        // Playbook detail "repay 5000" is the 100% lump sum Money.Decide already chose.
        public static LoanRepayPick FulfillRepay(
            string? detail,
            LoanBalance? loan,
            decimal cash,
            decimal dailyCost,
            ApiNote? api,
            decimal pendingImports = 0m,
            bool higherRoiQueued = false)
        {
            if (loan == null || string.IsNullOrEmpty(detail))
            {
                return NoneRepay();
            }

            const string prefix = "repay ";
            if (!detail.StartsWith(prefix, System.StringComparison.Ordinal))
            {
                return NoneRepay();
            }

            if (!decimal.TryParse(
                detail.Substring(prefix.Length),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var amount))
            {
                return NoneRepay();
            }

            if (amount != loan.Remaining)
            {
                return NoneRepay();
            }

            var call = api == null ? "" : api.Call("loan repay");
            if (call.Length == 0
                || !Money.LumpSumReady(cash, dailyCost, loan.Remaining, pendingImports, higherRoiQueued))
            {
                return NoneRepay();
            }

            return new LoanRepayPick(true, loan.Remaining, call);
        }

        public static decimal PrincipalAfter(LoanBalance? loan, LoanRepayPick? pick)
        {
            if (loan == null)
            {
                return 0m;
            }

            if (pick != null
                && pick.Repaid
                && pick.Amount == loan.Remaining
                && pick.Call == "LoanEntryUi.PayOffLoan")
            {
                return 0m;
            }

            return loan.Remaining;
        }

        public static string RecordTake(string localAppData, LoanTakePick? pick, int day)
        {
            if (pick == null || !pick.Taken)
            {
                return "";
            }

            var line = "loan.taken version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " amount=" + pick.Amount.ToString(CultureInfo.InvariantCulture)
                + " dailyPayment=" + pick.DailyPayment.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordRepay(string localAppData, LoanRepayPick? pick, int day)
        {
            if (pick == null || !pick.Repaid)
            {
                return "";
            }

            var line = "loan.repaid version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " amount=" + pick.Amount.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }

        private static LoanTakePick NoneTake()
        {
            return new LoanTakePick(false, 0m, 0, "");
        }

        private static LoanRepayPick NoneRepay()
        {
            return new LoanRepayPick(false, 0m, "");
        }
    }

    public sealed class BankLoanWatch
    {
        private object? _seen;

        private int _day = -1;

        public bool Due(object? save)
        {
            return Due(save, 0);
        }

        public bool Due(object? save, int day)
        {
            return save != null && (!ReferenceEquals(_seen, save) || _day != day);
        }

        public void Mark(object? save)
        {
            Mark(save, 0);
        }

        public void Mark(object? save, int day)
        {
            _seen = save;
            _day = day;
        }
    }

    public sealed class BankRepayWatch
    {
        private object? _seen;

        private int _day = -1;

        public bool Due(object? save, int day)
        {
            return save != null && (!ReferenceEquals(_seen, save) || _day != day);
        }

        public void Mark(object? save, int day)
        {
            _seen = save;
            _day = day;
        }
    }
}
