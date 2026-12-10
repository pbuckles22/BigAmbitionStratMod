using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class NestedCargo
    {
        public NestedCargo(string? name, int amount)
        {
            Name = name ?? "";
            Amount = amount < 0 ? 0 : amount;
        }

        public string Name { get; }

        public int Amount { get; }
    }

    public sealed class ShelfPlan
    {
        public ShelfPlan(bool stock, bool tripped, int displayCap, int boxes, string? item, string? reason, string? line)
        {
            Stock = stock;
            Tripped = tripped;
            DisplayCap = displayCap < 0 ? 0 : displayCap;
            Boxes = boxes < 0 ? 0 : boxes;
            Item = item ?? "";
            Reason = reason ?? "";
            Line = line ?? "";
        }

        public bool Stock { get; }

        public bool Tripped { get; }

        public int DisplayCap { get; }

        public int Boxes { get; }

        public string Item { get; }

        public string Reason { get; }

        public string Line { get; }
    }

    /// <summary>
    /// Shelf for the open address after the cashier is on. Walks nested cargo only.
    /// Three identical unmet heals on one item pause that item.
    /// </summary>
    public static class RemoteShelf
    {
        public const int HealStrikeMax = Audit.HealStrikeMax;

        public static int Record(int prior, bool met)
        {
            if (met)
            {
                return 0;
            }

            var next = prior < 0 ? 0 : prior;
            if (next >= HealStrikeMax)
            {
                return HealStrikeMax;
            }

            return next + 1;
        }

        public static bool Paused(int unmet)
        {
            return unmet >= HealStrikeMax;
        }

        /// <summary>
        /// Display capacity for one selling fixture when the scene cache is missing.
        /// A storage shelf or a different product contributes nothing.
        /// </summary>
        public static int UncachedCap(string? fixture, string? sold, string? item, int boxSize)
        {
            if (boxSize <= 0 || string.IsNullOrEmpty(item) || sold != item)
            {
                return 0;
            }

            if (!Wholesaler.IsSellingFixture(fixture))
            {
                return 0;
            }

            return boxSize;
        }

        public static ShelfPlan Decide(
            bool cashierApplied,
            int day,
            string? street,
            int number,
            string? item,
            int displayCap,
            IReadOnlyList<NestedCargo>? nested,
            int priorUnmet)
        {
            var name = item ?? "";
            var road = street ?? "";
            var cap = displayCap < 0 ? 0 : displayCap;
            var boxes = BoxesOf(nested, name);
            if (!cashierApplied)
            {
                return Hold(name, cap, boxes, "nocashier");
            }

            if (name.Length == 0 || road.Length == 0 || number <= 0)
            {
                return Hold(name, cap, boxes, "noentity");
            }

            if (Paused(priorUnmet))
            {
                return new ShelfPlan(
                    false,
                    true,
                    cap,
                    boxes,
                    name,
                    "heal-strike-windup",
                    BreakerLine(day, road, number, name));
            }

            if (boxes <= 0)
            {
                return Hold(name, cap, 0, "nobox");
            }

            if (cap > 0)
            {
                return Hold(name, cap, boxes, "shown");
            }

            var stocked = Wholesaler.StandCap;
            return new ShelfPlan(
                true,
                false,
                stocked,
                boxes,
                name,
                "stock",
                StockLine(day, road, number, name, stocked, boxes));
        }

        public static string Open(
            string? localAppData,
            BuildingRent? rent,
            string? cashierLine,
            int day,
            string? item,
            int displayCap,
            IReadOnlyList<NestedCargo>? nested,
            int priorUnmet)
        {
            if (rent == null || !rent.Rented || !CashierOn(cashierLine))
            {
                return "";
            }

            var plan = Decide(true, day, rent.Street, rent.Number, item, displayCap, nested, priorUnmet);
            if (!plan.Stock && !plan.Tripped)
            {
                return "";
            }

            return Append(localAppData, plan.Line);
        }

        public static string StockLine(int day, string? street, int number, string? item, int displayCap, int boxes)
        {
            return "shelf.remote version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + (item ?? "")
                + " displayCap=" + displayCap.ToString(CultureInfo.InvariantCulture)
                + " boxes=" + boxes.ToString(CultureInfo.InvariantCulture);
        }

        public static string BreakerLine(int day, string? street, int number, string? item)
        {
            return "breaker.tripped version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " slug=heal-strike-windup"
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + (item ?? "");
        }

        private static bool CashierOn(string? cashierLine)
        {
            if (string.IsNullOrEmpty(cashierLine))
            {
                return false;
            }

            return cashierLine.IndexOf("hire.cashier ", StringComparison.Ordinal) >= 0
                || cashierLine.IndexOf("cashier.shift ", StringComparison.Ordinal) >= 0;
        }

        private static int BoxesOf(IReadOnlyList<NestedCargo>? nested, string item)
        {
            if (nested == null || item.Length == 0 || item == StorageShelf.Item)
            {
                return 0;
            }

            var total = 0;
            foreach (var box in nested)
            {
                if (box != null && box.Name == item && box.Amount > 0)
                {
                    total += box.Amount;
                }
            }

            return total;
        }

        private static ShelfPlan Hold(string item, int displayCap, int boxes, string reason)
        {
            return new ShelfPlan(false, false, displayCap, boxes, item, reason, "");
        }

        private static string Append(string? localAppData, string line)
        {
            if (line.Length == 0)
            {
                return "";
            }

            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
