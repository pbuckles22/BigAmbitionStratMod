using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ChaoticCEO
{
    public sealed class CargoAmount
    {
        public CargoAmount(string item, int amount)
        {
            Item = item ?? "";
            Amount = amount;
        }

        public string Item { get; }

        public int Amount { get; }
    }

    public sealed class StoreFacts
    {
        public StoreFacts(
            string place,
            bool temporarilyClosed,
            IReadOnlyList<string>? neededItems,
            IReadOnlyDictionary<string, int>? cargoOnHand,
            bool registerStaffed,
            bool cleanerStaffed,
            float staffSatisfaction,
            bool scheduledOpen,
            int dailyCustomers,
            decimal dailyRevenue,
            IReadOnlyList<decimal>? recentOpenDayProfits,
            string? businessType = null,
            int stylingStations = 0,
            int completeWorkstations = 0,
            bool stationRequired = true,
            bool bare = false)
        {
            Place = place ?? "";
            TemporarilyClosed = temporarilyClosed;
            NeededItems = neededItems ?? Array.Empty<string>();
            CargoOnHand = cargoOnHand ?? new Dictionary<string, int>();
            RegisterStaffed = registerStaffed;
            CleanerStaffed = cleanerStaffed;
            StaffSatisfaction = staffSatisfaction;
            ScheduledOpen = scheduledOpen;
            DailyCustomers = dailyCustomers;
            DailyRevenue = dailyRevenue;
            RecentOpenDayProfits = recentOpenDayProfits ?? Array.Empty<decimal>();
            BusinessType = businessType ?? "";
            StylingStations = stylingStations;
            CompleteWorkstations = completeWorkstations;
            StationRequired = stationRequired;
            Bare = bare;
        }

        public string Place { get; }

        public bool TemporarilyClosed { get; }

        public IReadOnlyList<string> NeededItems { get; }

        public IReadOnlyDictionary<string, int> CargoOnHand { get; }

        public bool RegisterStaffed { get; }

        public bool CleanerStaffed { get; }

        public float StaffSatisfaction { get; }

        public bool ScheduledOpen { get; }

        public int DailyCustomers { get; }

        public decimal DailyRevenue { get; }

        public IReadOnlyList<decimal> RecentOpenDayProfits { get; }

        public string BusinessType { get; }

        public int StylingStations { get; }

        public int CompleteWorkstations { get; }

        public bool StationRequired { get; }

        public bool Bare { get; }
    }

    public sealed class DaySales
    {
        public DaySales(int customers, decimal revenue)
        {
            Customers = customers;
            Revenue = revenue;
        }

        public int Customers { get; }

        public decimal Revenue { get; }
    }

    public sealed class StoreHealth
    {
        private static readonly HashSet<string> _seenLines = new HashSet<string>(StringComparer.Ordinal);

        private static object? _seenSave;

        private static int _profitDay = int.MinValue;

        private static StatementIndex? _profitIndex;

        private static readonly Dictionary<string, ReadyHold> _ready =
            new Dictionary<string, ReadyHold>(StringComparer.Ordinal);

        private static readonly Dictionary<string, StoreHealth> _latest =
            new Dictionary<string, StoreHealth>(StringComparer.Ordinal);

        public static int IndexBuilds { get; private set; }

        public static int Appends { get; private set; }

        public static void Reset()
        {
            _seenLines.Clear();
            _seenSave = null;
            _latest.Clear();
            IndexBuilds = 0;
            Appends = 0;
            ClearScale();
        }

        public static void ResetIfNewSave(object? save)
        {
            if (save == null || ReferenceEquals(_seenSave, save))
            {
                return;
            }

            _seenLines.Clear();
            _seenSave = save;
            _latest.Clear();
            ClearScale();
        }

        private static void ClearScale()
        {
            _profitDay = int.MinValue;
            _profitIndex = null;
            _ready.Clear();
        }

        public StoreHealth(
            bool open,
            bool stocked,
            bool staffed,
            bool selling,
            bool profitable,
            string place = "",
            int customers = 0,
            decimal revenue = 0m,
            IReadOnlyList<decimal>? recentOpenDayProfits = null,
            bool untyped = false,
            bool heldClosed = false,
            bool scheduledOpen = true)
        {
            Open = open;
            Stocked = stocked;
            Staffed = staffed;
            Selling = selling;
            Profitable = profitable;
            Place = place ?? "";
            Customers = customers;
            Revenue = revenue;
            RecentOpenDayProfits = recentOpenDayProfits ?? Array.Empty<decimal>();
            Untyped = untyped;
            HeldClosed = heldClosed;
            ScheduledOpen = scheduledOpen;
        }

        public bool Open { get; }

        public bool Stocked { get; }

        public bool Staffed { get; }

        public bool Selling { get; }

        public bool Profitable { get; }

        public string Place { get; }

        public int Customers { get; }

        public decimal Revenue { get; }

        public IReadOnlyList<decimal> RecentOpenDayProfits { get; }

        public bool Untyped { get; }

        public bool HeldClosed { get; }

        public bool ScheduledOpen { get; }

        public bool Ready => Open && Stocked && Staffed && Selling && Profitable;

        public static StoreHealth Healthy(string place = "")
        {
            return new StoreHealth(true, true, true, true, true, place);
        }

        /// <summary>
        /// The store's own schedule for today decides scheduledOpen. A bare lot never counts as open.
        /// todayIsOpen is ScheduleDay.isOpen from BuildingHelper.GetTodaySchedule (null when no day).
        /// Vanilla BusinessHelper.IsBusinessOpen reads the same day; temporarilyClosed stays on G1.
        /// </summary>
        public static bool ScheduledOpenToday(bool bare, bool? todayIsOpen)
        {
            return !bare && todayIsOpen == true;
        }

        // Morning health must land before marketing. A new day dumps once.
        public static bool DumpDue(int day, int lastDumpDay)
        {
            return day > 0 && day != lastDumpDay;
        }

        // Doctrine 04 Rule 4. Store open is 08:00, after 02:00 trucks settle.
        public const int OpenDumpHour = 8;

        public static bool OpenDumpDue(int day, int hour, int lastOpenDumpDay, bool anyUnstocked)
        {
            return day > 0 && hour >= OpenDumpHour && day != lastOpenDumpDay && anyUnstocked;
        }

        public static bool AnyUnstocked()
        {
            foreach (var row in _latest.Values)
            {
                if (row != null && !row.Stocked)
                {
                    return true;
                }
            }

            return false;
        }

        // 10.5-cash.5a. Unstaffed gym (no cashier, no station seats) is G3 on cleaner + satisfaction.
        // A staffed gym still needs specialists. Retail still needs a register.
        public static bool StationRequired(string? businessType, int openHour, int closeHour)
        {
            if ((businessType ?? "") == BusinessTypes.Gym
                && !FitOut.CashierNeeded(businessType)
                && closeHour - openHour != SchedulePolicy.GoldenDailyHours)
            {
                return false;
            }

            return true;
        }

        public static bool StaffedProof(StoreFacts? facts)
        {
            if (facts == null)
            {
                return false;
            }

            var stationOk = !NeedsStation(facts) || facts.RegisterStaffed;
            return stationOk
                && facts.CleanerStaffed
                && facts.StaffSatisfaction >= StoreHealthGate.SatisfactionFloor;
        }

        public static StoreHealth Assess(StoreFacts? facts)
        {
            if (facts == null)
            {
                return new StoreHealth(false, false, false, false, false);
            }

            if (facts.Bare)
            {
                return new StoreHealth(
                    !facts.TemporarilyClosed,
                    false,
                    false,
                    false,
                    false,
                    facts.Place,
                    facts.DailyCustomers,
                    facts.DailyRevenue,
                    facts.RecentOpenDayProfits,
                    untyped: true,
                    scheduledOpen: false);
            }

            var open = !facts.TemporarilyClosed;
            var stocked = ReadStocked(facts);
            var staffed = StaffedProof(facts);
            // A closed door is not a selling day, even when yesterday's customers are still on the facts.
            var selling = open
                && (!facts.ScheduledOpen
                    || (facts.DailyCustomers > 0 && facts.DailyRevenue > 0m));
            var profitable = ProfitableProof(facts.RecentOpenDayProfits);
            return new StoreHealth(
                open,
                stocked,
                staffed,
                selling,
                profitable,
                facts.Place,
                facts.DailyCustomers,
                facts.DailyRevenue,
                facts.RecentOpenDayProfits,
                heldClosed: facts.TemporarilyClosed
                    && string.Equals(facts.BusinessType, BusinessTypes.ClothingStore, StringComparison.OrdinalIgnoreCase),
                scheduledOpen: facts.ScheduledOpen);
        }

        private static bool NeedsStation(StoreFacts facts)
        {
            if (!FitOut.CashierNeeded(facts.BusinessType)
                && facts.BusinessType == BusinessTypes.Gym
                && !facts.StationRequired)
            {
                return false;
            }

            return true;
        }

        private static bool ReadStocked(StoreFacts facts)
        {
            var shelves = facts.NeededItems.Count == 0
                ? facts.BusinessType.Length == 0
                    || Modes.Of(facts.BusinessType) != BusinessMode.Retail
                : FixtureCargoProof(facts.NeededItems, facts.CargoOnHand);
            if (facts.BusinessType.Length == 0)
            {
                return shelves;
            }

            facts.CargoOnHand.TryGetValue(Modes.HairCare, out var hair);
            return Modes.Stocked(
                Modes.Of(facts.BusinessType),
                shelves,
                hair,
                facts.StylingStations,
                facts.CompleteWorkstations,
                facts.BusinessType);
        }

        public static DaySales CompletedDaySales(
            int todayCustomers,
            decimal todayRevenue,
            int priorCustomers,
            decimal priorRevenue)
        {
            if (todayCustomers <= 0
                && todayRevenue <= 0m
                && (priorCustomers > 0 || priorRevenue > 0m))
            {
                return new DaySales(priorCustomers, priorRevenue);
            }

            return new DaySales(todayCustomers, todayRevenue);
        }

        public static DaySales OrderDaySales(int totalCustomers, decimal totalRevenue)
        {
            if (totalCustomers < 0)
            {
                totalCustomers = 0;
            }

            if (totalRevenue < 0m)
            {
                totalRevenue = 0m;
            }

            return new DaySales(totalCustomers, totalRevenue);
        }

        public static IReadOnlyList<decimal> StatementProfits(
            IReadOnlyList<FinancialDay>? days,
            string? street,
            int number,
            int currentDay)
        {
            var name = street ?? "";
            if (days == null || days.Count == 0 || name.Length == 0 || number <= 0)
            {
                return Array.Empty<decimal>();
            }

            var rows = new List<(int Day, decimal Profit)>();
            foreach (var day in days)
            {
                if (day == null || day.Day <= 0 || day.Rows == null)
                {
                    continue;
                }

                if (currentDay > 0 && day.Day > currentDay)
                {
                    continue;
                }

                foreach (var row in day.Rows)
                {
                    if (row == null || row.Street != name || row.Number != number)
                    {
                        continue;
                    }

                    rows.Add((day.Day, (decimal)row.Profit));
                }
            }

            if (rows.Count == 0)
            {
                return Array.Empty<decimal>();
            }

            rows.Sort((left, right) => left.Day.CompareTo(right.Day));
            var profits = new decimal[rows.Count];
            for (var index = 0; index < rows.Count; index++)
            {
                profits[index] = rows[index].Profit;
            }

            return profits;
        }

        public static IReadOnlyList<decimal> DropIncompleteTail(
            IReadOnlyList<decimal>? incomes,
            int todayUnits)
        {
            if (incomes == null || incomes.Count == 0)
            {
                return Array.Empty<decimal>();
            }

            if (todayUnits > 0 || incomes[incomes.Count - 1] != 0m)
            {
                return incomes;
            }

            var kept = new decimal[incomes.Count - 1];
            for (var index = 0; index < kept.Length; index++)
            {
                kept[index] = incomes[index];
            }

            return kept;
        }

        public static bool FixtureCargoProof(
            IReadOnlyList<string>? neededItems,
            IReadOnlyDictionary<string, int>? cargoOnHand)
        {
            if (neededItems == null || neededItems.Count == 0 || cargoOnHand == null)
            {
                return false;
            }

            foreach (var item in neededItems)
            {
                if (string.IsNullOrEmpty(item))
                {
                    continue;
                }

                if (!cargoOnHand.TryGetValue(item, out var count) || count <= 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static IReadOnlyDictionary<string, int> CountCargoAmounts(IEnumerable<CargoAmount>? rows)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (rows == null)
            {
                return counts;
            }

            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Item) || row.Amount <= 0)
                {
                    continue;
                }

                counts.TryGetValue(row.Item, out var prior);
                counts[row.Item] = prior + row.Amount;
            }

            return counts;
        }

        public static string Line(StoreHealth? health)
        {
            if (health == null)
            {
                return "store.health version=" + CeoNote.Version
                    + " place= g1=false g2=false g3=false g4=false g5=false ready=false"
                    + " customers=0 revenue=0 profits=";
            }

            // Marketing G1 is a selling door today. A closed schedule is g1=false
            // even when the store is not temporarily closed.
            var doorOpen = health.Untyped
                ? health.Open
                : health.Open && health.ScheduledOpen;
            return "store.health version=" + CeoNote.Version
                + " place=" + health.Place
                + " g1=" + Flag(doorOpen)
                + " g2=" + Flag(health.Stocked)
                + " g3=" + Flag(health.Staffed)
                + " g4=" + Flag(health.Selling)
                + " g5=" + Flag(health.Profitable)
                + " ready=" + Flag(health.Ready)
                + (health.Untyped ? " gate=layout" : "")
                + " customers=" + health.Customers.ToString(CultureInfo.InvariantCulture)
                + " revenue=" + FormatAmount(health.Revenue)
                + " profits=" + FormatProfits(health.RecentOpenDayProfits);
        }

        public static string Record(string localAppData, StoreHealth? health)
        {
            var line = Line(health);
            var key = (localAppData ?? "") + "\n" + line;
            if (!_seenLines.Add(key))
            {
                return line;
            }
            var path = CeoNote.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Appends++;
            CeoNote.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        public static StatementIndex IndexForDay(IReadOnlyList<FinancialDay>? days, int currentDay)
        {
            if (_profitIndex != null && _profitDay == currentDay)
            {
                return _profitIndex;
            }

            IndexBuilds++;
            _profitIndex = StatementIndex.Build(days, currentDay);
            _profitDay = currentDay;
            return _profitIndex;
        }

        public static IReadOnlyList<decimal> LookupProfits(StatementIndex? index, string? street, int number)
        {
            if (index == null || string.IsNullOrEmpty(street) || number <= 0)
            {
                return Array.Empty<decimal>();
            }

            return index.Find(street, number);
        }

        public static IReadOnlyList<int> LookupDays(StatementIndex? index, string? street, int number)
        {
            if (index == null || string.IsNullOrEmpty(street) || number <= 0)
            {
                return Array.Empty<int>();
            }

            return index.FindDays(street, number);
        }

        // Mirrors TimeHelper.GetDayOfWeek(int): (dayNumber - 1) % 7, Monday = 0.
        public static int GameWeekdayZeroMon(int day)
        {
            if (day <= 0)
            {
                return -1;
            }

            return (day - 1) % 7;
        }

        public static IReadOnlyList<decimal> OpenScheduleProfits(
            IReadOnlyList<int>? days,
            IReadOnlyList<decimal>? profits,
            int openDayMask)
        {
            if (profits == null || profits.Count == 0)
            {
                return Array.Empty<decimal>();
            }

            if (days == null || days.Count != profits.Count)
            {
                return profits;
            }

            var kept = new List<decimal>(profits.Count);
            for (var index = 0; index < profits.Count; index++)
            {
                var weekday = GameWeekdayZeroMon(days[index]);
                if (weekday >= 0 && weekday < 7 && (openDayMask & (1 << weekday)) != 0)
                {
                    kept.Add(profits[index]);
                }
            }

            return kept;
        }

        public static void Remember(IReadOnlyList<StoreHealth?>? rows)
        {
            _latest.Clear();
            if (rows == null)
            {
                return;
            }

            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Place))
                {
                    continue;
                }

                _latest[row.Place] = row;
            }
        }

        public static StoreHealth? Latest(string? place)
        {
            if (string.IsNullOrEmpty(place))
            {
                return null;
            }

            _latest.TryGetValue(place, out var row);
            return row;
        }

        public static IReadOnlyList<string> RecordMany(string localAppData, IReadOnlyList<StoreHealth?>? rows)
        {
            Remember(rows);
            var fresh = new List<string>();
            if (rows == null || rows.Count == 0)
            {
                return fresh;
            }

            var block = new StringBuilder();
            foreach (var health in rows)
            {
                var line = Line(health);
                var key = (localAppData ?? "") + "\n" + line;
                if (!_seenLines.Add(key))
                {
                    continue;
                }
                fresh.Add(line);
                block.Append(line);
                block.Append(Environment.NewLine);
            }

            if (fresh.Count == 0)
            {
                return fresh;
            }

            var path = CeoNote.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Appends++;
            CeoNote.AppendRaw(path, block.ToString());
            return fresh;
        }

        public static StoreHealth? ReuseReady(string? place, int day, int headcount, bool closed)
        {
            if (string.IsNullOrEmpty(place) || !_ready.TryGetValue(place, out var held))
            {
                return null;
            }

            if (held.Row.Ready && held.Day == day && held.Headcount == headcount && held.Closed == closed)
            {
                return held.Row;
            }

            return null;
        }

        public static void KeepReady(string? place, StoreHealth? row, int day, int headcount, bool closed)
        {
            if (string.IsNullOrEmpty(place))
            {
                return;
            }

            if (row != null && row.Ready)
            {
                _ready[place] = new ReadyHold(row, day, headcount, closed);
                return;
            }

            _ready.Remove(place);
        }

        private static bool ProfitableProof(IReadOnlyList<decimal> openDayProfits)
        {
            if (openDayProfits == null || openDayProfits.Count == 0)
            {
                return false;
            }

            if (openDayProfits[openDayProfits.Count - 1] <= 0m)
            {
                return false;
            }

            var take = Math.Min(StoreHealthGate.ProfitProofDays, openDayProfits.Count);
            var sum = 0m;
            for (var index = openDayProfits.Count - take; index < openDayProfits.Count; index++)
            {
                sum += openDayProfits[index];
            }

            return sum > 0m;
        }

        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        private static string FormatAmount(decimal amount)
        {
            var rounded = Math.Round(amount, 4, MidpointRounding.ToEven);
            if (rounded == Math.Truncate(rounded))
            {
                return ((long)rounded).ToString(CultureInfo.InvariantCulture);
            }

            return rounded.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string FormatProfits(IReadOnlyList<decimal> profits)
        {
            if (profits == null || profits.Count == 0)
            {
                return "";
            }

            var take = Math.Min(StoreHealthGate.ProfitProofDays, profits.Count);
            var start = profits.Count - take;
            var parts = new string[take];
            for (var index = 0; index < take; index++)
            {
                parts[index] = FormatAmount(profits[start + index]);
            }

            return string.Join("|", parts);
        }

        private sealed class ReadyHold
        {
            public ReadyHold(StoreHealth row, int day, int headcount, bool closed)
            {
                Row = row;
                Day = day;
                Headcount = headcount;
                Closed = closed;
            }

            public StoreHealth Row { get; }

            public int Day { get; }

            public int Headcount { get; }

            public bool Closed { get; }
        }
    }

    public sealed class StatementIndex
    {
        private readonly Dictionary<string, decimal[]> _rows;

        private readonly Dictionary<string, int[]> _days;

        private StatementIndex(Dictionary<string, decimal[]> rows, Dictionary<string, int[]> days)
        {
            _rows = rows;
            _days = days;
        }

        public static StatementIndex Empty { get; } = new StatementIndex(
            new Dictionary<string, decimal[]>(),
            new Dictionary<string, int[]>());

        public static StatementIndex Build(IReadOnlyList<FinancialDay>? days, int currentDay)
        {
            if (days == null || days.Count == 0)
            {
                return Empty;
            }

            var buckets = new Dictionary<string, List<(int Day, decimal Profit)>>(StringComparer.Ordinal);
            foreach (var day in days)
            {
                if (day == null || day.Day <= 0 || day.Rows == null)
                {
                    continue;
                }

                if (currentDay > 0 && day.Day > currentDay)
                {
                    continue;
                }

                foreach (var row in day.Rows)
                {
                    if (row == null || row.Street.Length == 0 || row.Number <= 0)
                    {
                        continue;
                    }

                    var key = Key(row.Street, row.Number);
                    if (!buckets.TryGetValue(key, out var list))
                    {
                        list = new List<(int Day, decimal Profit)>();
                        buckets[key] = list;
                    }

                    list.Add((day.Day, (decimal)row.Profit));
                }
            }

            if (buckets.Count == 0)
            {
                return Empty;
            }

            var rows = new Dictionary<string, decimal[]>(buckets.Count, StringComparer.Ordinal);
            var dayRows = new Dictionary<string, int[]>(buckets.Count, StringComparer.Ordinal);
            foreach (var pair in buckets)
            {
                var list = pair.Value;
                list.Sort((left, right) => left.Day.CompareTo(right.Day));
                var profits = new decimal[list.Count];
                var dayNumbers = new int[list.Count];
                for (var index = 0; index < list.Count; index++)
                {
                    profits[index] = list[index].Profit;
                    dayNumbers[index] = list[index].Day;
                }

                rows[pair.Key] = profits;
                dayRows[pair.Key] = dayNumbers;
            }

            return new StatementIndex(rows, dayRows);
        }

        public IReadOnlyList<decimal> Find(string street, int number)
        {
            if (_rows.TryGetValue(Key(street, number), out var profits))
            {
                return profits;
            }

            return Array.Empty<decimal>();
        }

        public IReadOnlyList<int> FindDays(string street, int number)
        {
            if (_days.TryGetValue(Key(street, number), out var days))
            {
                return days;
            }

            return Array.Empty<int>();
        }

        private static string Key(string street, int number)
        {
            return street + "\n" + number.ToString(CultureInfo.InvariantCulture);
        }
    }

    public sealed class StoreHealPick
    {
        public StoreHealPick(string action, bool chosen)
        {
            Action = action ?? "";
            Chosen = chosen;
        }

        public string Action { get; }

        public bool Chosen { get; }

        public static StoreHealPick None()
        {
            return new StoreHealPick("", false);
        }
    }

    public static class StoreHeal
    {
        public static StoreHealPick Decide(StoreHealth? health)
        {
            if (health == null || health.Untyped)
            {
                return StoreHealPick.None();
            }

            if (!health.Open)
            {
                return new StoreHealPick("reopen", true);
            }

            if (!health.Stocked)
            {
                return new StoreHealPick("restock", true);
            }

            if (!health.Staffed)
            {
                return new StoreHealPick("restaff", true);
            }

            if (!health.Selling)
            {
                return new StoreHealPick("prices", true);
            }

            if (!health.Profitable)
            {
                return new StoreHealPick("hold", true);
            }

            return StoreHealPick.None();
        }
    }

    public static class StoreHealthGate
    {
        public const int ProfitProofDays = 3;

        public const float SatisfactionFloor = 50f;

        public static bool ExpansionAllowed(IReadOnlyList<StoreHealth>? owned)
        {
            if (owned == null || owned.Count == 0)
            {
                return true;
            }

            foreach (var store in owned)
            {
                if (store == null || !store.Ready)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
