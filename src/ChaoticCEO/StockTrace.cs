using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ChaoticCEO
{
    public sealed class StockRow
    {
        public StockRow(string place, string item, int amount)
        {
            Place = place ?? "";
            Item = item ?? "";
            Amount = amount;
        }

        public string Place { get; }

        public string Item { get; }

        public int Amount { get; }
    }

    public sealed class RegisterRow
    {
        public RegisterRow(string store, string register, int bags)
        {
            Store = store ?? "";
            Register = register ?? "";
            Bags = bags;
        }

        public string Store { get; }

        public string Register { get; }

        public int Bags { get; }
    }

    public sealed class RouteRow
    {
        public RouteRow(string warehouse, string destination, string item, int target)
        {
            Warehouse = warehouse ?? "";
            Destination = destination ?? "";
            Item = item ?? "";
            Target = target;
        }

        public string Warehouse { get; }

        public string Destination { get; }

        public string Item { get; }

        public int Target { get; }
    }

    public sealed class ImportRow
    {
        public ImportRow(
            string warehouse,
            string family,
            string item,
            int amount,
            int next,
            string assigned)
        {
            Warehouse = warehouse ?? "";
            Family = family ?? "";
            Item = item ?? "";
            Amount = amount;
            Next = next;
            Assigned = assigned ?? "";
        }

        public string Warehouse { get; }

        public string Family { get; }

        public string Item { get; }

        public int Amount { get; }

        public int Next { get; }

        public string Assigned { get; }
    }

    public sealed class TruckRow
    {
        public TruckRow(string truck, string item, int amount)
        {
            Truck = truck ?? "";
            Item = item ?? "";
            Amount = amount;
        }

        public string Truck { get; }

        public string Item { get; }

        public int Amount { get; }
    }

    public static class StockTrace
    {
        public sealed class SaleDay
        {
            public SaleDay(int day, string item, int amount)
            {
                Day = day;
                Item = item ?? "";
                Amount = amount;
            }

            public int Day { get; }

            public string Item { get; }

            public int Amount { get; }
        }

        private static readonly HashSet<string> Written = new HashSet<string>();
        private static readonly Dictionary<string, int> LastAmounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private static HubMonitor Monitor = new HubMonitor();

        public static int HourForPhase(string? phase)
        {
            var tag = phase ?? "";
            if (tag == "open" || tag == "import")
            {
                return 8;
            }

            if (tag == "truck")
            {
                return 2;
            }

            if (tag == "close")
            {
                return 22;
            }

            return 0;
        }

        public static string Grain(int hour, string? phase)
        {
            return " hour=" + hour.ToString(CultureInfo.InvariantCulture)
                + " phase=" + (phase ?? "");
        }

        public static string ManifestLine(
            string version,
            bool dirty,
            string checkpoint,
            int loadDay,
            string inherited)
        {
            return "run.manifest version=" + (version ?? "")
                + " dirty=" + (dirty ? "true" : "false")
                + " checkpoint=" + (checkpoint ?? "")
                + " loadDay=" + loadDay.ToString(CultureInfo.InvariantCulture)
                + " inherited=" + (inherited ?? "");
        }

        public static string HubLine(int day, string warehouse, string item, int amount, string when)
        {
            return HubLine(day, warehouse, item, amount, HourForPhase(when), when ?? "");
        }

        public static string HubLine(int day, string warehouse, string item, int amount, int hour, string phase)
        {
            return "hub.stock version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " warehouse=" + (warehouse ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string StoreLine(int day, string store, string item, int amount, string when)
        {
            return StoreLine(day, store, item, amount, HourForPhase(when), when ?? "");
        }

        public static string StoreLine(int day, string store, string item, int amount, int hour, string phase)
        {
            return "store.stock version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " store=" + (store ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string RegisterLine(int day, string store, string register, int bags, string when)
        {
            return RegisterLine(day, store, register, bags, HourForPhase(when), when ?? "");
        }

        public static string RegisterLine(int day, string store, string register, int bags, int hour, string phase)
        {
            return "store.register version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " store=" + (store ?? "")
                + " register=" + (register ?? "")
                + " bags=" + bags.ToString(CultureInfo.InvariantCulture);
        }

        public static string RouteLine(
            int day,
            string warehouse,
            string destination,
            string item,
            int target,
            string when)
        {
            return RouteLine(day, warehouse, destination, item, target, HourForPhase(when), when ?? "");
        }

        public static string RouteLine(
            int day,
            string warehouse,
            string destination,
            string item,
            int target,
            int hour,
            string phase)
        {
            return "route.plan version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " warehouse=" + (warehouse ?? "")
                + " destination=" + (destination ?? "")
                + " item=" + (item ?? "")
                + " target=" + target.ToString(CultureInfo.InvariantCulture);
        }

        public static string ImportLine(
            int day,
            string warehouse,
            string family,
            string item,
            int amount,
            int next,
            string assigned,
            string when)
        {
            return ImportLine(day, warehouse, family, item, amount, next, assigned, HourForPhase(when), when ?? "");
        }

        public static string ImportLine(
            int day,
            string warehouse,
            string family,
            string item,
            int amount,
            int next,
            string assigned,
            int hour,
            string phase)
        {
            return "import.sku version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " warehouse=" + (warehouse ?? "")
                + " family=" + (family ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture)
                + " next=" + next.ToString(CultureInfo.InvariantCulture)
                + " assigned=" + (assigned ?? "");
        }

        public static string ImportDeliveredLine(int day, string warehouse, string item, int amount)
        {
            return "import.sku.delivered version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture)
                + " call=Entities.ImportPartnership.DoDeliveries";
        }

        public static string DeltaLine(
            int day,
            string place,
            string item,
            int before,
            int after,
            string when)
        {
            return DeltaLine(day, place, item, before, after, HourForPhase(when), when ?? "");
        }

        public static string DeltaLine(
            int day,
            string place,
            string item,
            int before,
            int after,
            int hour,
            string phase)
        {
            return "stock.delta version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " place=" + (place ?? "")
                + " item=" + (item ?? "")
                + " before=" + before.ToString(CultureInfo.InvariantCulture)
                + " after=" + after.ToString(CultureInfo.InvariantCulture)
                + " delta=" + (after - before).ToString(CultureInfo.InvariantCulture);
        }

        public static string FactoryLine(int day, string factory, string item, int amount, string when)
        {
            return FactoryLine(day, factory, item, amount, HourForPhase(when), when ?? "");
        }

        public static string FactoryLine(int day, string factory, string item, int amount, int hour, string phase)
        {
            return "factory.stock version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " factory=" + (factory ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string TruckLine(int day, string truck, string item, int amount, string when)
        {
            return TruckLine(day, truck, item, amount, HourForPhase(when), when ?? "");
        }

        public static string TruckLine(int day, string truck, string item, int amount, int hour, string phase)
        {
            return "truck.stock version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " truck=" + (truck ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string SoldLine(int day, string store, string item, int amount, string when)
        {
            return SoldLine(day, store, item, amount, HourForPhase(when), when ?? "");
        }

        public static string SoldLine(int day, string store, string item, int amount, int hour, string phase)
        {
            return "store.sold version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + Grain(hour, phase)
                + " store=" + (store ?? "")
                + " item=" + (item ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string Key(string place, string item)
        {
            return (place ?? "") + "\n" + (item ?? "");
        }

        public static bool Keep(string? item, int amount)
        {
            if (amount > 0)
            {
                return true;
            }

            return item == Wholesaler.PaperBag;
        }

        public static IReadOnlyList<string> SnapshotLines(
            int day,
            string when,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<StockRow>? stores,
            IReadOnlyList<RegisterRow>? registers,
            IReadOnlyList<RouteRow>? routes,
            IReadOnlyList<ImportRow>? imports,
            IReadOnlyList<StockRow>? factories = null,
            IReadOnlyList<TruckRow>? trucks = null,
            IReadOnlyList<StockRow>? sold = null,
            int hour = -1)
        {
            var stampHour = hour >= 0 ? hour : HourForPhase(when);
            var phase = when ?? "";
            var lines = new List<string>();
            if (holds != null)
            {
                foreach (var hold in holds)
                {
                    if (hold == null || !Keep(hold.Item, hold.Amount))
                    {
                        continue;
                    }

                    lines.Add(HubLine(day, hold.Warehouse, hold.Item, hold.Amount, stampHour, phase));
                }
            }

            AddStock(lines, day, phase, stampHour, stores);
            if (registers != null)
            {
                foreach (var row in registers)
                {
                    if (row == null)
                    {
                        continue;
                    }

                    lines.Add(RegisterLine(day, row.Store, row.Register, row.Bags, stampHour, phase));
                }
            }

            if (routes != null)
            {
                foreach (var row in routes)
                {
                    if (row == null || string.IsNullOrEmpty(row.Item))
                    {
                        continue;
                    }

                    lines.Add(RouteLine(day, row.Warehouse, row.Destination, row.Item, row.Target, stampHour, phase));
                }
            }

            if (imports != null)
            {
                foreach (var row in imports)
                {
                    if (row == null || !Keep(row.Item, row.Amount))
                    {
                        continue;
                    }

                    lines.Add(ImportLine(
                        day,
                        row.Warehouse,
                        row.Family,
                        row.Item,
                        row.Amount,
                        row.Next,
                        row.Assigned,
                        stampHour,
                        phase));
                }
            }

            if (factories != null)
            {
                foreach (var row in factories)
                {
                    if (row == null || !Keep(row.Item, row.Amount))
                    {
                        continue;
                    }

                    lines.Add(FactoryLine(day, row.Place, row.Item, row.Amount, stampHour, phase));
                }
            }

            if (trucks != null)
            {
                foreach (var row in trucks)
                {
                    if (row == null || row.Amount <= 0 || string.IsNullOrEmpty(row.Item))
                    {
                        continue;
                    }

                    lines.Add(TruckLine(day, row.Truck, row.Item, row.Amount, stampHour, phase));
                }
            }

            if (sold != null)
            {
                foreach (var row in sold)
                {
                    if (row == null || row.Amount <= 0 || string.IsNullOrEmpty(row.Item))
                    {
                        continue;
                    }

                    lines.Add(SoldLine(day, row.Place, row.Item, row.Amount, stampHour, phase));
                }
            }

            return lines;
        }

        public static Dictionary<string, int> Amounts(
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<StockRow>? stores,
            IReadOnlyList<StockRow>? factories = null,
            IReadOnlyList<TruckRow>? trucks = null)
        {
            var amounts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (holds != null)
            {
                foreach (var hold in holds)
                {
                    if (hold == null || string.IsNullOrEmpty(hold.Item))
                    {
                        continue;
                    }

                    AddAmount(amounts, hold.Warehouse, hold.Item, hold.Amount);
                }
            }

            AddRows(amounts, stores);
            AddRows(amounts, factories);
            if (trucks != null)
            {
                foreach (var row in trucks)
                {
                    if (row == null || string.IsNullOrEmpty(row.Item))
                    {
                        continue;
                    }

                    AddAmount(amounts, row.Truck, row.Item, row.Amount);
                }
            }

            return amounts;
        }

        public static IReadOnlyList<string> Deltas(
            int day,
            string when,
            IReadOnlyDictionary<string, int>? before,
            IReadOnlyDictionary<string, int>? after,
            int hour = -1)
        {
            var stampHour = hour >= 0 ? hour : HourForPhase(when);
            var lines = new List<string>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            if (before != null)
            {
                foreach (var key in before.Keys)
                {
                    keys.Add(key);
                }
            }

            if (after != null)
            {
                foreach (var key in after.Keys)
                {
                    keys.Add(key);
                }
            }

            foreach (var key in keys)
            {
                var prior = 0;
                var next = 0;
                if (before != null)
                {
                    before.TryGetValue(key, out prior);
                }

                if (after != null)
                {
                    after.TryGetValue(key, out next);
                }

                if (prior == next)
                {
                    continue;
                }

                Split(key, out var place, out var item);
                lines.Add(DeltaLine(day, place, item, prior, next, stampHour, when ?? ""));
            }

            return lines;
        }

        public static void Write(
            string localAppData,
            int day,
            string when,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<StockRow>? stores,
            IReadOnlyList<RegisterRow>? registers,
            IReadOnlyList<RouteRow>? routes,
            IReadOnlyList<ImportRow>? imports,
            IReadOnlyList<StockRow>? factories = null,
            IReadOnlyList<TruckRow>? trucks = null,
            IReadOnlyList<StockRow>? sold = null,
            int hour = -1,
            HubMap? map = null)
        {
            if (string.IsNullOrEmpty(localAppData) || day <= 0)
            {
                return;
            }

            var stampHour = hour >= 0 ? hour : HourForPhase(when);
            var stamp = Stamp(day, when ?? "");
            if (!Written.Add(stamp))
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var text = new StringBuilder();
            var now = Amounts(holds, stores, factories, trucks);
            IReadOnlyList<string> deltas = LastAmounts.Count > 0
                ? Deltas(day, when ?? "", LastAmounts, now, stampHour)
                : Array.Empty<string>();
            var marker = LogRouter.Snapshot(
                localAppData, day, stampHour, when ?? "", holds, stores, registers, routes, imports, factories, trucks, sold, deltas, map);
            if (marker != null)
            {
                text.Append(marker);
                text.Append(Environment.NewLine);
            }
            else
            {
                foreach (var line in SnapshotLines(
                    day,
                    when ?? "",
                    holds,
                    stores,
                    registers,
                    routes,
                    imports,
                    factories,
                    trucks,
                    sold,
                    stampHour))
                {
                    text.Append(line);
                    text.Append(Environment.NewLine);
                }

                foreach (var line in deltas)
                {
                    text.Append(line);
                    text.Append(Environment.NewLine);
                }
            }

            LastAmounts.Clear();
            foreach (var pair in now)
            {
                LastAmounts[pair.Key] = pair.Value;
            }

            foreach (var line in Monitor.Observe(day, stampHour, when, holds, stores, routes, imports, map))
            {
                text.Append(line);
                text.Append(Environment.NewLine);
            }

            if (text.Length > 0)
            {
                LoadLog.AppendRaw(path, text.ToString());
            }
        }

        public static bool TracksStock(string? businessType, string? businessName)
        {
            _ = businessName;
            if (string.IsNullOrEmpty(businessType))
            {
                return false;
            }

            if (businessType == GameIds.BusinessFactory || businessType == GameIds.BusinessWarehouse)
            {
                return true;
            }

            var family = StoreFamily.For(businessType);
            return family != null && family != "office";
        }

        public static bool NeedScan(int day, string when)
        {
            if (day <= 0)
            {
                return false;
            }

            return !Written.Contains(Stamp(day, when));
        }

        public static IReadOnlyList<string> PendingPhases(int day, IReadOnlyList<string>? phases)
        {
            var pending = new List<string>();
            if (phases == null)
            {
                return pending;
            }

            foreach (var phase in phases)
            {
                if (phase == "truck" || phase == "import" || phase == "open" || phase == "close" || phase == "restock" || phase == "load")
                {
                    if (NeedScan(day, phase))
                    {
                        pending.Add(phase);
                    }
                }
            }

            return pending;
        }

        public static List<StockRow> LatestSold(string? place, IReadOnlyList<SaleDay>? days)
        {
            var latest = new Supply.LatestSales();
            if (days != null)
            {
                foreach (var row in days)
                {
                    if (row == null)
                    {
                        continue;
                    }

                    latest.Add(row.Item, row.Day, row.Amount);
                }
            }

            var sold = new List<StockRow>();
            foreach (var tick in latest.Ticks())
            {
                sold.Add(new StockRow(place ?? "", tick.Item, tick.Units));
            }

            return sold;
        }

        public static void Reset()
        {
            Written.Clear();
            LastAmounts.Clear();
            Monitor = new HubMonitor();
            EdgeDiff.Reset();
        }

        private static string Stamp(int day, string when)
        {
            return day.ToString(CultureInfo.InvariantCulture) + "\n" + (when ?? "");
        }

        private static void AddStock(
            List<string> lines,
            int day,
            string phase,
            int hour,
            IReadOnlyList<StockRow>? rows)
        {
            if (rows == null)
            {
                return;
            }

            foreach (var row in rows)
            {
                if (row == null || !Keep(row.Item, row.Amount))
                {
                    continue;
                }

                lines.Add(StoreLine(day, row.Place, row.Item, row.Amount, hour, phase));
            }
        }

        private static void AddRows(Dictionary<string, int> amounts, IReadOnlyList<StockRow>? rows)
        {
            if (rows == null)
            {
                return;
            }

            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Item))
                {
                    continue;
                }

                AddAmount(amounts, row.Place, row.Item, row.Amount);
            }
        }

        private static void AddAmount(Dictionary<string, int> amounts, string place, string item, int amount)
        {
            var key = Key(place, item);
            amounts.TryGetValue(key, out var prior);
            amounts[key] = prior + amount;
        }

        private static void Split(string key, out string place, out string item)
        {
            var cut = (key ?? "").IndexOf('\n');
            if (cut < 0)
            {
                place = key ?? "";
                item = "";
                return;
            }

            var text = key ?? "";
            place = text.Substring(0, cut);
            item = text.Substring(cut + 1);
        }
    }
}
