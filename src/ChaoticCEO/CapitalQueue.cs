using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class CapitalItem
    {
        public CapitalItem(int tier, string target, decimal cost)
        {
            Tier = tier;
            Target = target ?? "";
            Cost = cost > 0m ? cost : 0m;
        }

        public int Tier { get; }

        public string Target { get; }

        public decimal Cost { get; }
    }

    // 10.5-capex.1. Shared earmark for non-operating spends. Growth borrowing is 10.5-capex.2.
    public static class CapitalQueue
    {
        public const int Survival = 0;

        public const int InFlight = 1;

        public const int Bottleneck = 2;

        public const int Growth = 3;

        public const int Upgrade = 4;

        public const int Opportunistic = 5;

        public const int Payoff = 6;

        public static bool NeedStampDue(
            bool unfitted,
            int flagships,
            bool gymHubReady,
            bool headquartersDiploma)
        {
            if (unfitted)
            {
                return true;
            }

            return flagships == 0
                && RetailFlagship.ShouldRent(gymHubReady, headquartersDiploma, flagships);
        }

        public static bool QueueFactoryStamp(bool factoryOwned, bool fitted, decimal stampDue)
        {
            return factoryOwned && !fitted && stampDue > 0m;
        }

        public static CapitalItem? FactoryStamp(decimal stampDue)
        {
            if (stampDue <= 0m)
            {
                return null;
            }

            return new CapitalItem(InFlight, "factory-stamp", stampDue);
        }

        public static CapitalItem? Top(IReadOnlyList<CapitalItem>? pending)
        {
            if (pending == null || pending.Count == 0)
            {
                return null;
            }

            CapitalItem? best = null;
            foreach (var item in pending)
            {
                if (item == null || item.Cost <= 0m || item.Target.Length == 0)
                {
                    continue;
                }

                if (best == null
                    || item.Tier < best.Tier
                    || (item.Tier == best.Tier && item.Cost > best.Cost))
                {
                    best = item;
                }
            }

            return best;
        }

        public static decimal Available(decimal cash, decimal reserve)
        {
            var value = cash - reserve;
            return value > 0m ? value : 0m;
        }

        public static decimal Spendable(decimal available, CapitalItem? top, int spenderTier)
        {
            if (top == null || spenderTier <= top.Tier)
            {
                return available;
            }

            var left = available - top.Cost;
            return left > 0m ? left : 0m;
        }

        public static bool CanSpend(
            decimal cash,
            decimal reserve,
            decimal cost,
            CapitalItem? top,
            int spenderTier)
        {
            if (cost <= 0m)
            {
                return true;
            }

            return Spendable(Available(cash, reserve), top, spenderTier) >= cost;
        }

        public static bool HoldActive(decimal available, CapitalItem? top)
        {
            return top != null && top.Cost > available;
        }

        public static string HoldReason(decimal shortfall, decimal dailyProfit)
        {
            if (shortfall < 0m)
            {
                shortfall = 0m;
            }

            if (dailyProfit > 0m && shortfall <= dailyProfit * Money.SelfFundDays)
            {
                return "self_fund";
            }

            return "loan_denied";
        }

        public static string HoldLine(
            int day,
            string target,
            int tier,
            decimal shortfall,
            string reason)
        {
            return "capex.held version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " target=" + (target ?? "")
                + " tier=" + tier.ToString(CultureInfo.InvariantCulture)
                + " shortfall=" + shortfall.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string RecordHold(
            string? localAppData,
            int day,
            CapitalItem? top,
            decimal available,
            decimal dailyProfit)
        {
            if (top == null || !HoldActive(available, top))
            {
                return "";
            }

            var shortfall = top.Cost - available;
            var line = HoldLine(
                day,
                top.Target,
                top.Tier,
                shortfall,
                HoldReason(shortfall, dailyProfit));
            return AppendOnce(localAppData, line);
        }

        private static string AppendOnce(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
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

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }
    }
}
