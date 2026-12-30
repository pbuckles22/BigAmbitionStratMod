using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class CostParts
    {
        public CostParts(
            decimal wages,
            decimal rent,
            decimal marketing,
            decimal loan,
            decimal truck,
            decimal unassigned)
        {
            Wages = NonNegative(wages);
            Rent = NonNegative(rent);
            Marketing = NonNegative(marketing);
            Loan = NonNegative(loan);
            Truck = NonNegative(truck);
            Unassigned = NonNegative(unassigned);
            Daily = Wages + Rent + Marketing + Loan + Truck + Unassigned;
        }

        public decimal Wages { get; }

        public decimal Rent { get; }

        public decimal Marketing { get; }

        public decimal Loan { get; }

        public decimal Truck { get; }

        public decimal Unassigned { get; }

        public decimal Daily { get; }

        private static decimal NonNegative(decimal value)
        {
            return value > 0m ? value : 0m;
        }
    }

    public static class DailyCost
    {
        public static CostParts Read(
            IReadOnlyList<FinancialDay>? days,
            int today,
            decimal loanPayments,
            decimal truckCost,
            decimal unassignedWages = 0m)
        {
            decimal wages = 0m;
            decimal rent = 0m;
            decimal marketing = 0m;
            if (days != null)
            {
                var yesterday = today - 1;
                foreach (var day in days)
                {
                    if (day == null || day.Day != yesterday || day.Rows == null)
                    {
                        continue;
                    }

                    foreach (var row in day.Rows)
                    {
                        if (row == null)
                        {
                            continue;
                        }

                        wages += NonNegative(row.Wages);
                        rent += NonNegative(row.Rent);
                        marketing += NonNegative(row.Marketing);
                    }
                }
            }

            return new CostParts(wages, rent, marketing, loanPayments, truckCost, unassignedWages);
        }

        public static decimal From(
            IReadOnlyList<FinancialDay>? days,
            int today,
            decimal loanPayments,
            decimal truckCost,
            decimal unassignedWages = 0m)
        {
            return Read(days, today, loanPayments, truckCost, unassignedWages).Daily;
        }

        // Mirrors Helpers.LoanHelper.RunDaily: dailyInterest + min(dailyPayment, remainingAmount).
        public static decimal FromLoans(IReadOnlyList<LoanBalance>? loans)
        {
            if (loans == null)
            {
                return 0m;
            }

            decimal total = 0m;
            foreach (var loan in loans)
            {
                if (loan == null || loan.Remaining <= 0m)
                {
                    continue;
                }

                var principal = loan.DailyPayment > loan.Remaining
                    ? loan.Remaining
                    : loan.DailyPayment;
                if (principal < 0m)
                {
                    principal = 0m;
                }

                var interest = loan.DailyInterest > 0 ? loan.DailyInterest : 0;
                total += interest + principal;
            }

            return total;
        }

        public static string Line(int day, decimal cash, CostParts parts)
        {
            var cost = parts ?? new CostParts(0m, 0m, 0m, 0m, 0m, 0m);
            return "cost.read version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " cash=" + Format(cash)
                + " wages=" + Format(cost.Wages)
                + " rent=" + Format(cost.Rent)
                + " marketing=" + Format(cost.Marketing)
                + " loan=" + Format(cost.Loan)
                + " truck=" + Format(cost.Truck)
                + " unassigned=" + Format(cost.Unassigned)
                + " daily=" + Format(cost.Daily)
                + " reserve=" + Format(Money.Reserve(cost.Daily));
        }

        public static string Record(string? localAppData, string line)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(line))
            {
                return line ?? "";
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        public static IReadOnlyList<string> RecordRoll(string? localAppData, IReadOnlyList<string>? lines)
        {
            return RecordMany(localAppData, lines);
        }

        public static IReadOnlyList<string> RecordMany(string? localAppData, IReadOnlyList<string>? lines)
        {
            if (lines == null || lines.Count == 0)
            {
                return Array.Empty<string>();
            }

            var written = new List<string>();
            var block = new System.Text.StringBuilder();
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                written.Add(line);
                block.Append(line);
                block.Append(Environment.NewLine);
            }

            if (written.Count == 0 || string.IsNullOrEmpty(localAppData))
            {
                return written;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, block.ToString());
            return written;
        }

        private static decimal NonNegative(float value)
        {
            if (value <= 0f)
            {
                return 0m;
            }

            return (decimal)value;
        }

        private static string Format(decimal value)
        {
            var rounded = decimal.Round(value, 4, MidpointRounding.ToEven);
            if (rounded == decimal.Truncate(rounded))
            {
                return decimal.Truncate(rounded).ToString(CultureInfo.InvariantCulture);
            }

            return rounded.ToString("0.####", CultureInfo.InvariantCulture);
        }
    }
}
