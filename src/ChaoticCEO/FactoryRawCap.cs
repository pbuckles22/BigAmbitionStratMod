using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class RawInvoiceLine
    {
        public RawInvoiceLine(string item, decimal total)
        {
            Item = item ?? "";
            Total = total;
        }

        public string Item { get; }

        public decimal Total { get; }
    }

    public sealed class RawInvoice
    {
        public RawInvoice(
            string contractId,
            int dueDay,
            decimal total,
            bool active = true,
            IReadOnlyList<RawInvoiceLine>? lines = null)
        {
            ContractId = contractId ?? "";
            DueDay = dueDay;
            Total = total;
            Active = active;
            Lines = lines ?? Array.Empty<RawInvoiceLine>();
        }

        public string ContractId { get; }

        public int DueDay { get; }

        public decimal Total { get; }

        public bool Active { get; }

        public IReadOnlyList<RawInvoiceLine> Lines { get; }
    }

    public sealed class RawCapInput
    {
        public int Today { get; set; }

        public int Hour { get; set; }

        public int DueDay { get; set; }

        public string ContractId { get; set; } = "";

        public string Street { get; set; } = "";

        public int Number { get; set; }

        public int Stations { get; set; }

        public int OpenHoursPerWeek { get; set; }

        public int GemsOnHand { get; set; }

        public int BandsOnHand { get; set; }

        public decimal GemsUnit { get; set; }

        public decimal BandsUnit { get; set; }

        public decimal Cash { get; set; }

        public decimal MinOrderValue { get; set; } = FactoryFit.MinOrderValue;

        public IReadOnlyList<FinancialDay>? Days { get; set; }

        public IReadOnlyDictionary<int, decimal>? UnassignedWages { get; set; }

        // Null means the loan read is unavailable, so debt evidence is left out.
        public IReadOnlyList<LoanBalance>? Loans { get; set; }

        public IReadOnlyList<RawInvoice>? Invoices { get; set; }
    }

    public sealed class RawCapPlan
    {
        public RawCapPlan(FactoryRawOrder order, decimal dailyCost, decimal pending, int gemsNeed, int bandsNeed)
        {
            Order = order;
            DailyCost = dailyCost;
            Pending = pending;
            GemsNeed = gemsNeed;
            BandsNeed = bandsNeed;
        }

        public FactoryRawOrder Order { get; }

        public decimal DailyCost { get; }

        public decimal Pending { get; }

        public int GemsNeed { get; }

        public int BandsNeed { get; }
    }

    // 10.6a.4d. Factory raw buys clip on Money.Available (01, 04) and log the clip (07).
    public static class FactoryRawCap
    {
        public const string NoCap = "none";

        public const string CashReserve = "cash_reserve";

        public const string MinOrder = "mov";

        // Entities.DeliveryHelper.DeliveryHour.
        public const int DeliveryHour = 8;

        private sealed class Seen
        {
            public int Day;
            public int Due;
            public int Suppressed;
        }

        private static readonly object Gate = new object();

        private static readonly Dictionary<string, Seen> Emitted = new Dictionary<string, Seen>(StringComparer.Ordinal);

        // Monday's "yesterday" is Sunday, when offices are closed. The costliest
        // day of the past week stands in for the weekday cost the next audit reads.
        public static decimal WeekPeakCost(
            IReadOnlyList<FinancialDay>? days,
            int today,
            decimal loanPayments,
            IReadOnlyDictionary<int, decimal>? unassignedWages = null)
        {
            var peak = DailyCost.From(null, today, loanPayments, 0m);
            for (var day = today - Money.ReserveDays; day < today; day++)
            {
                var unassigned = 0m;
                if (unassignedWages != null)
                {
                    unassignedWages.TryGetValue(day, out unassigned);
                }

                var cost = DailyCost.From(days, day + 1, loanPayments, 0m, unassigned);
                if (cost > peak)
                {
                    peak = cost;
                }
            }

            return peak;
        }

        // Every other invoice due within 48h. On the contract being resized only
        // the raw lines about to be overwritten are left out.
        public static decimal OtherPending(
            IReadOnlyList<RawInvoice>? invoices,
            string contractId,
            int today,
            int dueDay)
        {
            var total = 0m;
            if (invoices == null)
            {
                return total;
            }

            foreach (var invoice in invoices)
            {
                if (invoice == null)
                {
                    continue;
                }

                if (invoice.ContractId == contractId)
                {
                    var kept = 0m;
                    foreach (var line in invoice.Lines)
                    {
                        if (line != null && !FactoryFit.IsRawSku(line.Item) && line.Total > 0m)
                        {
                            kept += line.Total;
                        }
                    }

                    total += Money.DueWithin48Hours(today, dueDay, kept);
                    continue;
                }

                if (invoice.Active)
                {
                    total += Money.DueWithin48Hours(today, invoice.DueDay, invoice.Total);
                }
            }

            return total;
        }

        public static RawCapPlan Plan(RawCapInput input)
        {
            var daily = WeekPeakCost(input.Days, input.Today, DailyCost.FromLoans(input.Loans), input.UnassignedWages);
            var pending = OtherPending(input.Invoices, input.ContractId, input.Today, input.DueDay);
            var gems = input.GemsOnHand;
            var bands = input.BandsOnHand;
            var order = Size(input, gems, bands, daily, pending);

            // isTarget buys amount − on-hand at 08:00, so stock burned after this
            // tick would be charged on top of a capped buy.
            var burn = BurnBeforeDelivery(input);
            if (burn > 0 && (gems > 0 || bands > 0))
            {
                var gemsLeft = Math.Max(0, gems - burn);
                var bandsLeft = Math.Max(0, bands - burn);
                var ahead = Size(input, gemsLeft, bandsLeft, daily, pending);
                if (ahead.RawCapBy != NoCap)
                {
                    gems = gemsLeft;
                    bands = bandsLeft;
                    order = ahead;
                }
            }

            return new RawCapPlan(
                order,
                daily,
                pending,
                FactoryFit.RawBuy(order.Target, gems),
                FactoryFit.RawBuy(order.Target, bands));
        }

        public static IReadOnlyList<string> Record(string? localAppData, RawCapInput input, RawCapPlan plan)
        {
            var written = new List<string>();
            if (string.IsNullOrEmpty(localAppData))
            {
                return written;
            }

            var order = plan.Order;
            var ordered = FactoryFit.RawOrderLine(
                input.Today,
                input.Street,
                input.Number,
                order.Target,
                input.GemsOnHand,
                input.BandsOnHand,
                order.GemsAmount,
                order.BandsAmount,
                order.Invoice,
                input.Cash,
                order.Cap)
                + " due=" + Int(input.DueDay)
                + " rawCapBy=" + order.RawCapBy;
            var path = LoadLog.CeoLogPath(localAppData!);
            if (LoadLog.NoteOnce(path, ordered))
            {
                written.Add(ordered);
            }

            if (order.RawCapBy == NoCap)
            {
                return written;
            }

            Clip(path, input, plan, FactoryFit.UncutGems, plan.GemsNeed, order.GemsBuy, input.GemsUnit, written);
            Clip(path, input, plan, FactoryFit.MetalBand, plan.BandsNeed, order.BandsBuy, input.BandsUnit, written);
            return written;
        }

        public static void Reset()
        {
            lock (Gate)
            {
                Emitted.Clear();
            }
        }

        private static FactoryRawOrder Size(RawCapInput input, int gems, int bands, decimal daily, decimal pending)
        {
            return FactoryFit.SizeRawOrder(
                input.Stations,
                FactoryFit.RecipeBurnPerHour,
                input.OpenHoursPerWeek,
                gems,
                bands,
                input.GemsUnit,
                input.BandsUnit,
                input.Cash,
                daily,
                pending,
                input.MinOrderValue);
        }

        private static int BurnBeforeDelivery(RawCapInput input)
        {
            var hours = (input.DueDay - input.Today) * 24 + DeliveryHour - input.Hour;
            if (hours <= 0 || hours > Money.ImportDueHours + DeliveryHour || input.OpenHoursPerWeek <= 0)
            {
                return 0;
            }

            return FactoryFit.WeeklyRawTarget(input.Stations, FactoryFit.RecipeBurnPerHour, hours);
        }

        private static void Clip(
            string path,
            RawCapInput input,
            RawCapPlan plan,
            string item,
            int need,
            int buy,
            decimal unit,
            List<string> written)
        {
            if (buy >= need)
            {
                return;
            }

            var order = plan.Order;
            var key = path + "\n" + input.Street + " " + Int(input.Number) + "\n" + item + "\n" + order.RawCapBy;
            int suppressed;
            lock (Gate)
            {
                if (!Emitted.TryGetValue(key, out var seen))
                {
                    seen = new Seen { Day = int.MinValue };
                    Emitted[key] = seen;
                }

                if (seen.Day == input.Today && seen.Due == input.DueDay)
                {
                    seen.Suppressed++;
                    return;
                }

                suppressed = seen.Suppressed;
                seen.Day = input.Today;
                seen.Due = input.DueDay;
                seen.Suppressed = 0;
            }

            var price = unit > 0m ? unit : 0m;
            var line = "factory.raw.capped version=" + LoadLog.Version
                + " day=" + Int(input.Today)
                + " street=" + input.Street
                + " number=" + Int(input.Number)
                + " item=" + item
                + " due=" + Int(input.DueDay)
                + " avail=" + Cash(order.Available)
                + " need=" + Cash(need * price)
                + " needTotal=" + Cash(order.Need)
                + " reserve=" + Cash(order.Reserve)
                + " pending=" + Cash(plan.Pending)
                + " rawCapBy=" + order.RawCapBy
                + " needUnits=" + Int(need)
                + " buy=" + Int(buy)
                + " invoice=" + Cash(buy * price);
            if (input.Loans != null)
            {
                var debt = 0m;
                foreach (var loan in input.Loans)
                {
                    if (loan != null && loan.Remaining > 0m)
                    {
                        debt += loan.Remaining;
                    }
                }

                line += " debt=" + Cash(debt) + " loanPayDay=" + Cash(DailyCost.FromLoans(input.Loans));
            }

            line += " suppressed=" + Int(suppressed);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            written.Add(line);
        }

        private static string Int(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Cash(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
