using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChaoticCEO
{
    // The operating setup behind one store-day: staffed hours, staffed
    // register-hours, customers the setup can serve, and promotion.
    public sealed class StoreSetup
    {
        public StoreSetup(int startHour, int endHour, int registerHours, int throughput = 0, int promo = 0)
        {
            StartHour = startHour;
            EndHour = endHour;
            RegisterHours = Math.Max(0, registerHours);
            Throughput = Math.Max(0, throughput);
            Promo = promo;
        }

        public int StartHour { get; }

        public int EndHour { get; }

        public int Hours => EndHour > StartHour ? EndHour - StartHour : 0;

        public int RegisterHours { get; }

        // Customers per day after the building cap. 0 means unknown.
        public int Throughput { get; }

        public int Promo { get; }

        public StoreSetup WithPromo(int promo)
        {
            return new StoreSetup(StartHour, EndHour, RegisterHours, Throughput, promo);
        }

        public bool Same(StoreSetup? other)
        {
            return other != null
                && other.StartHour == StartHour
                && other.EndHour == EndHour
                && other.RegisterHours == RegisterHours
                && other.Throughput == Throughput
                && other.Promo == Promo;
        }
    }

    public sealed class DemandDay
    {
        public DemandDay(int day, int units, int servedHours, bool stockedOut, StoreSetup? setup)
        {
            Day = day;
            Units = Math.Max(0, units);
            ServedHours = Math.Max(0, servedHours);
            StockedOut = stockedOut;
            Setup = setup ?? new StoreSetup(0, 0, 0);
        }

        public int Day { get; }

        public int Units { get; }

        public int ServedHours { get; }

        public bool StockedOut { get; }

        public StoreSetup Setup { get; }

        public bool Censored => StockedOut || (Setup.Hours > 0 && ServedHours < Setup.Hours);
    }

    public sealed class DemandEstimate
    {
        public DemandEstimate(
            int rawBurn,
            int uncensoredBurn,
            int projectedBurn,
            decimal capacityFactor,
            decimal marketingLift,
            string scaleReason)
        {
            RawBurn = rawBurn;
            UncensoredBurn = uncensoredBurn;
            ProjectedBurn = projectedBurn;
            CapacityFactor = capacityFactor;
            MarketingLift = marketingLift;
            ScaleReason = scaleReason ?? "";
        }

        public int RawBurn { get; }

        public int UncensoredBurn { get; }

        public int ProjectedBurn { get; }

        public decimal CapacityFactor { get; }

        public decimal MarketingLift { get; }

        public string ScaleReason { get; }
    }

    public sealed class RunwayStock
    {
        public RunwayStock(string item, int storeOnHand, int hubOnHand, IReadOnlyList<DemandDay>? days)
        {
            Item = item ?? "";
            StoreOnHand = Math.Max(0, storeOnHand);
            HubOnHand = Math.Max(0, hubOnHand);
            Days = days ?? Array.Empty<DemandDay>();
        }

        public string Item { get; }

        public int StoreOnHand { get; }

        public int HubOnHand { get; }

        public IReadOnlyList<DemandDay> Days { get; }
    }

    public sealed class RunwayVerdict
    {
        public RunwayVerdict(bool covered, string item, int onHand, int need, int days, decimal lift, int targetPromo)
        {
            Covered = covered;
            Item = item ?? "";
            OnHand = onHand;
            Need = need;
            Days = days;
            Lift = lift;
            TargetPromo = targetPromo;
        }

        public bool Covered { get; }

        public string Item { get; }

        public int OnHand { get; }

        public int Need { get; }

        public int Days { get; }

        public decimal Lift { get; }

        public int TargetPromo { get; }

        public string Evidence => " onHand=" + OnHand.ToString(CultureInfo.InvariantCulture)
            + " need=" + Need.ToString(CultureInfo.InvariantCulture)
            + " days=" + Days.ToString(CultureInfo.InvariantCulture)
            + " lift=" + Lift.ToString("0.###", CultureInfo.InvariantCulture)
            + " item=" + Item;
    }

    // Importer-only stock a store can draw on until the next post-import truck.
    public sealed class SupplyRunway
    {
        public SupplyRunway(
            IReadOnlyList<RunwayStock>? stock,
            int days,
            StoreSetup live,
            decimal promotionBase,
            bool afterTruck = false)
        {
            AfterTruck = afterTruck;
            Stock = stock ?? Array.Empty<RunwayStock>();
            Days = Math.Max(1, days);
            Live = live ?? new StoreSetup(0, 0, 0);
            PromotionBase = promotionBase;
        }

        public IReadOnlyList<RunwayStock> Stock { get; }

        public int Days { get; }

        public StoreSetup Live { get; }

        public decimal PromotionBase { get; }

        // Doctrine 04 Rule 1: once today's 02:00 truck has left, hub stock
        // cannot reach the store until tomorrow.
        public bool AfterTruck { get; }

        public RunwayVerdict ForPromo(int targetPromo)
        {
            return Check(Live.WithPromo(targetPromo));
        }

        // The tightest SKU decides. No importer-only stock means nothing to hold for.
        public RunwayVerdict Check(StoreSetup planned)
        {
            RunwayVerdict? worst = null;
            var worstGap = int.MinValue;
            foreach (var row in Stock)
            {
                if (row == null)
                {
                    continue;
                }

                var estimate = DemandProjection.ProjectedDaily(row.Days, planned, PromotionBase);
                if (estimate.ProjectedBurn <= 0)
                {
                    continue;
                }

                var onHand = row.StoreOnHand + row.HubOnHand;
                var need = estimate.ProjectedBurn * Days;
                if (AfterTruck && onHand >= need && row.StoreOnHand < estimate.ProjectedBurn)
                {
                    onHand = row.StoreOnHand;
                    need = estimate.ProjectedBurn;
                }
                var gap = need - onHand;
                if (worst != null && gap <= worstGap)
                {
                    continue;
                }

                worstGap = gap;
                worst = new RunwayVerdict(
                    onHand >= need,
                    row.Item,
                    onHand,
                    need,
                    Days,
                    estimate.CapacityFactor * estimate.MarketingLift,
                    planned.Promo);
            }

            return worst ?? new RunwayVerdict(true, "", 0, 0, Days, 1m, planned.Promo);
        }
    }

    // 10.6a.4j. Doctrine 04 Rule 7: supply is sized from uncensored demand,
    // scaled for planned hours, registers, and marketing.
    public static class DemandProjection
    {
        public const string SupplyRunwayReason = "supply_runway";

        public const string Censored = "censored";

        public const string Capacity = "capacity";

        public const string MarketingReason = "marketing";

        public static DemandEstimate ProjectedDaily(
            IReadOnlyList<DemandDay>? days,
            StoreSetup? planned,
            decimal promotionBase = Marketing.PromotionBase)
        {
            var rows = new List<DemandDay>();
            foreach (var day in days ?? Array.Empty<DemandDay>())
            {
                if (day != null && day.Units > 0)
                {
                    rows.Add(day);
                }
            }

            if (rows.Count == 0)
            {
                return new DemandEstimate(0, 0, 0, 1m, 1m, "");
            }

            rows.Sort((a, b) => b.Day.CompareTo(a.Day));
            var latest = rows[0];
            var target = planned ?? latest.Setup;
            var best = Scale(latest, target, promotionBase);
            if (!latest.Censored)
            {
                return best;
            }

            // A dry day never shrinks the next order. Each earlier day is scaled
            // from its own setup, back to the most recent uncensored open day.
            for (var i = 1; i < rows.Count; i++)
            {
                var earlier = Scale(rows[i], target, promotionBase);
                if (earlier.ProjectedBurn > best.ProjectedBurn)
                {
                    best = earlier;
                }

                if (!rows[i].Censored)
                {
                    break;
                }
            }

            return new DemandEstimate(
                latest.Units,
                Math.Max(latest.Units, best.UncensoredBurn),
                best.ProjectedBurn,
                best.CapacityFactor,
                best.MarketingLift,
                Reason(best.ProjectedBurn > latest.Units, best.CapacityFactor, best.MarketingLift));
        }

        public static decimal CapacityFactor(StoreSetup? baseline, StoreSetup? planned)
        {
            if (baseline == null || planned == null)
            {
                return 1m;
            }

            decimal factor;
            if (baseline.RegisterHours > 0 && planned.RegisterHours > 0)
            {
                factor = (decimal)planned.RegisterHours / baseline.RegisterHours;
                if (baseline.Throughput > 0 && planned.Throughput > 0)
                {
                    factor = Math.Min(factor, (decimal)planned.Throughput / baseline.Throughput);
                }
            }
            else if (baseline.RegisterHours == 0 && planned.RegisterHours == 0
                && baseline.Hours > 0 && planned.Hours > 0)
            {
                factor = (decimal)planned.Hours / baseline.Hours;
            }
            else
            {
                return 1m;
            }

            return Math.Max(1m, factor);
        }

        public static decimal MarketingLift(int baselinePromo, int targetPromo, decimal promotionBase)
        {
            var before = promotionBase + (Marketing.PromotionLift * (baselinePromo / 100m));
            var after = promotionBase + (Marketing.PromotionLift * (targetPromo / 100m));
            if (before <= 0m || after <= before)
            {
                return 1m;
            }

            return after / before;
        }

        // Doctrine 04 Rule 1: a Monday 08:00 import reaches the store on Tuesday's 02:00 truck.
        public static int DaysUntilPostImportTruck(int currentDay, int nextImportDay)
        {
            return Math.Max(1, (nextImportDay + 1) - currentDay);
        }

        // The Monday import that still has to reach the hub. Day 1 is a Monday.
        // DeliveryHelper.GetNextDeliveryDay skips this Monday during the lock, so
        // the runway reads the calendar instead.
        public static int NextImportDay(int day, int hour)
        {
            var weekday = ((day - 1) % 7 + 7) % 7;
            if (weekday == 0)
            {
                return hour < 8 ? day : day + 7;
            }

            return day + (7 - weekday);
        }

        public static int NextModifiableImportDay(int day, int hour)
        {
            var weekday = ((day - 1) % 7 + 7) % 7;
            if (weekday == 0)
            {
                return day + 7;
            }

            var next = day + (7 - weekday);
            return weekday == 6 && hour >= 20 ? next + 7 : next;
        }

        // Goods no wholesaler can bring in before the next import.
        public static bool ImporterOnly(string? businessType, string? item)
        {
            if (string.IsNullOrEmpty(item)
                || item == Wholesaler.PaperBag
                || businessType == BusinessTypes.Gym
                || !TypedHub.NeedsGoodsHub(businessType))
            {
                return false;
            }

            if (businessType == BusinessTypes.ClothingStore)
            {
                return true;
            }

            var catalog = Wholesaler.Catalog(businessType);
            if (catalog.Count == 0)
            {
                // Food stores without a listed catalog still buy from wholesalers.
                return StoreFamily.For(businessType) == "durables";
            }

            foreach (var offer in catalog)
            {
                if (offer == item)
                {
                    return false;
                }
            }

            return true;
        }

        public static StoreSetup SetupOf(
            IReadOnlyList<RegisterSeat>? registers,
            IReadOnlyList<RegisterShift>? shifts,
            int buildingCap,
            int promo,
            int openHour = 0,
            int closeHour = 0)
        {
            var first = 24;
            var last = 0;
            var registerHours = 0;
            var throughput = 0;
            var working = new HashSet<string>(StringComparer.Ordinal);
            for (var hour = 0; hour < 24; hour++)
            {
                var cap = 0;
                working.Clear();
                foreach (var register in registers ?? Array.Empty<RegisterSeat>())
                {
                    foreach (var shift in shifts ?? Array.Empty<RegisterShift>())
                    {
                        if (register != null
                            && shift != null
                            && shift.EmployeeId.Length > 0
                            && shift.ItemId == register.Id
                            && hour >= shift.StartHour
                            && hour < shift.EndHour
                            && working.Add(shift.EmployeeId))
                        {
                            registerHours++;
                            cap += register.CustomersPerHour;
                            first = Math.Min(first, hour);
                            last = hour + 1;
                            break;
                        }
                    }
                }

                throughput += buildingCap > 0 ? Math.Min(buildingCap, cap) : cap;
            }

            return registerHours > 0
                ? new StoreSetup(first, last, registerHours, throughput, promo)
                : new StoreSetup(openHour, closeHour, 0, 0, promo);
        }

        // hourReports only hold hours with a paid order, so a quiet hour is not
        // proof of a stockout. Served hours end early only on a stockout day.
        public static int ServedHours(StoreSetup setup, IReadOnlyList<HourVisit>? visits, bool stockedOut)
        {
            if (!stockedOut || setup.RegisterHours <= 0)
            {
                return setup.Hours;
            }

            var last = -1;
            foreach (var visit in visits ?? Array.Empty<HourVisit>())
            {
                if (visit.Customers > 0 && visit.Hour >= setup.StartHour && visit.Hour < setup.EndHour)
                {
                    last = Math.Max(last, visit.Hour);
                }
            }

            return last < 0 ? setup.Hours : last + 1 - setup.StartHour;
        }

        // One store-SKU history with the setup and stockout each day ran under.
        public static IReadOnlyList<DemandDay> History(
            DemandMemory memory,
            string place,
            string item,
            IReadOnlyList<SaleTick>? ticks,
            IReadOnlyDictionary<int, IReadOnlyList<HourVisit>>? visits,
            StoreSetup live)
        {
            var rows = new List<DemandDay>();
            foreach (var tick in ticks ?? Array.Empty<SaleTick>())
            {
                if (tick == null || tick.Item != item || tick.Units <= 0)
                {
                    continue;
                }

                var setup = memory.SetupFor(place, tick.Day, live);
                var seen = memory.Find(place, tick.Day);
                var dry = seen != null && (seen.Dry.Contains(item) || seen.Dry.Contains(Wholesaler.PaperBag));
                IReadOnlyList<HourVisit>? hours = null;
                visits?.TryGetValue(tick.Day, out hours);
                rows.Add(new DemandDay(tick.Day, tick.Units, ServedHours(setup, hours, dry), dry, setup));
            }

            return rows;
        }

        // SKUs that ended the day empty. Bags count only where the store sells them.
        // Only goods known to sit in store fixtures qualify.
        public static IReadOnlyList<string> DryItems(
            string? businessType,
            IEnumerable<string>? sold,
            IReadOnlyDictionary<string, int>? cargo)
        {
            var dry = new List<string>();
            var catalog = new HashSet<string>(Wholesaler.Catalog(businessType), StringComparer.Ordinal);
            var durables = StoreFamily.For(businessType) == "durables";
            foreach (var item in sold ?? Array.Empty<string>())
            {
                if (!string.IsNullOrEmpty(item)
                    && (durables || catalog.Contains(item))
                    && !dry.Contains(item)
                    && (cargo == null || !cargo.TryGetValue(item, out var left) || left <= 0))
                {
                    dry.Add(item);
                }
            }

            return dry;
        }

        public static int RunwayDays(int day, int hour)
        {
            return DaysUntilPostImportTruck(day, NextImportDay(day, hour));
        }

        // Rewrite one store's raw burn rows in place.
        public static void ProjectStore(
            List<DailyUnits> sales,
            DemandMemory memory,
            string place,
            IReadOnlyList<SaleTick>? ticks,
            IReadOnlyDictionary<int, IReadOnlyList<HourVisit>>? visits,
            StoreSetup live,
            decimal promotionBase)
        {
            var planned = memory.Planned(place, live);
            for (var i = 0; i < sales.Count; i++)
            {
                if (sales[i] != null && sales[i].Store == place)
                {
                    var days = History(memory, place, sales[i].Item, ticks, visits, live);
                    sales[i] = Project(sales[i], ProjectedDaily(days, planned, promotionBase));
                }
            }
        }

        public static DailyUnits Project(DailyUnits raw, DemandEstimate estimate)
        {
            return estimate.ProjectedBurn > raw.Units
                ? new DailyUnits(raw.Store, raw.Item, raw.Day, estimate.ProjectedBurn, raw.Open, estimate)
                : raw;
        }

        public static string Evidence(DemandEstimate? estimate)
        {
            if (estimate == null || estimate.ProjectedBurn <= estimate.RawBurn)
            {
                return "";
            }

            return Fields(estimate.RawBurn, estimate.ProjectedBurn, estimate.ScaleReason);
        }

        public static string Evidence(IReadOnlyList<DailyUnits>? sales, string? store, string? item)
        {
            foreach (var row in sales ?? Array.Empty<DailyUnits>())
            {
                if (row != null && row.Store == store && row.Item == item)
                {
                    return Evidence(row.Estimate);
                }
            }

            return "";
        }

        // restock.ordered covers a whole family, so sum the rows behind it.
        public static string FamilyEvidence(IReadOnlyList<DailyUnits>? sales, string? family)
        {
            var raw = 0;
            var projected = 0;
            var reasons = new List<string>();
            foreach (var row in sales ?? Array.Empty<DailyUnits>())
            {
                if (row == null || !row.Open || row.Units <= 0 || Restock.HoldFamily(row.Item) != family)
                {
                    continue;
                }

                projected += row.Units;
                raw += row.Estimate == null ? row.Units : row.Estimate.RawBurn;
                foreach (var reason in (row.Estimate?.ScaleReason ?? "").Split(','))
                {
                    if (reason.Length > 0 && !reasons.Contains(reason))
                    {
                        reasons.Add(reason);
                    }
                }
            }

            return projected > raw ? Fields(raw, projected, string.Join(",", reasons)) : "";
        }

        private static string Fields(int raw, int projected, string reason)
        {
            return " rawBurn=" + raw.ToString(CultureInfo.InvariantCulture)
                + " projBurn=" + projected.ToString(CultureInfo.InvariantCulture)
                + " scaleReason=" + reason;
        }

        private static DemandEstimate Scale(DemandDay day, StoreSetup planned, decimal promotionBase)
        {
            var uncensored = day.Units;
            if (day.Censored && day.ServedHours > 0 && day.ServedHours < day.Setup.Hours)
            {
                uncensored = Ceil((decimal)day.Units * day.Setup.Hours / day.ServedHours);
            }

            var capacity = CapacityFactor(day.Setup, planned);
            var lift = MarketingLift(day.Setup.Promo, planned.Promo, promotionBase);
            var projected = Ceil(uncensored * capacity * lift);
            return new DemandEstimate(
                day.Units,
                uncensored,
                projected,
                capacity,
                lift,
                Reason(uncensored > day.Units, capacity, lift));
        }

        private static string Reason(bool censored, decimal capacity, decimal lift)
        {
            var reasons = new List<string>();
            if (censored)
            {
                reasons.Add(Censored);
            }

            if (capacity > 1m)
            {
                reasons.Add(Capacity);
            }

            if (lift > 1m)
            {
                reasons.Add(MarketingReason);
            }

            return string.Join(",", reasons);
        }

        private static int Ceil(decimal value)
        {
            return (int)Math.Ceiling(Math.Round(value, 6));
        }
    }

    public sealed class DemandMemoryDay
    {
        public DemandMemoryDay(int day, StoreSetup setup)
        {
            Day = day;
            Setup = setup;
        }

        public int Day { get; }

        public StoreSetup Setup { get; internal set; }

        public bool Closed { get; internal set; }

        public HashSet<string> Dry { get; } = new HashSet<string>(StringComparer.Ordinal);
    }

    // The game keeps no past schedule, promotion, or stockout. This memory rides
    // in GameInstance.modData so it follows the save across reloads.
    public sealed class DemandMemory
    {
        public const int KeepDays = 10;

        private readonly Dictionary<string, Store> _stores = new Dictionary<string, Store>(StringComparer.Ordinal);

        public bool Dirty { get; set; }

        public bool Knows(string place)
        {
            return _stores.TryGetValue(place, out var store) && store.Days.Count > 0;
        }

        public DemandMemoryDay? Find(string place, int day)
        {
            foreach (var row in Of(place).Days)
            {
                if (row.Day == day)
                {
                    return row;
                }
            }

            return null;
        }

        public void Observe(string place, int day, StoreSetup setup)
        {
            var store = Of(place);
            var row = Find(place, day);
            if (row != null)
            {
                if (!row.Closed && !row.Setup.Same(setup))
                {
                    row.Setup = setup;
                    Dirty = true;
                }

                return;
            }

            store.Days.Add(new DemandMemoryDay(day, setup));
            store.Days.Sort((a, b) => a.Day.CompareTo(b.Day));
            while (store.Days.Count > KeepDays)
            {
                store.Days.RemoveAt(0);
            }

            Dirty = true;
        }

        public void Close(string place, int day, IEnumerable<string> dry)
        {
            var row = Find(place, day);
            if (row == null || row.Closed)
            {
                return;
            }

            row.Closed = true;
            foreach (var item in dry)
            {
                row.Dry.Add(item);
            }

            Dirty = true;
        }

        // Days before the first snapshot ran on the setup found at load.
        public StoreSetup SetupFor(string place, int day, StoreSetup live)
        {
            StoreSetup? found = null;
            foreach (var row in Of(place).Days)
            {
                if (found == null || row.Day <= day)
                {
                    found = row.Setup;
                }
            }

            return found ?? live;
        }

        public void QueueCapacity(string place, StoreSetup? setup)
        {
            var store = Of(place);
            if ((setup == null && store.Queued == null) || (setup != null && setup.Same(store.Queued)))
            {
                return;
            }

            store.Queued = setup;
            Dirty = true;
        }

        public StoreSetup? QueuedCapacity(string place)
        {
            return Of(place).Queued;
        }

        // untilDay is the truck that brings the first import this hold can size.
        public void QueuePromo(string place, int promo, int untilDay)
        {
            var store = Of(place);
            if (store.QueuedPromo == promo && store.PromoUntil > 0)
            {
                return;
            }

            store.QueuedPromo = promo;
            store.PromoUntil = store.PromoUntil > 0 ? store.PromoUntil : untilDay;
            Dirty = true;
        }

        // Keep the queued campaign in step with today's marketing quote.
        // A closed or unstaffed moment does not cancel a pending pre-order.
        public void TrackPromo(string place, MarketingQuote quote, int day, int hour)
        {
            if (quote.Reason == DemandProjection.SupplyRunwayReason && quote.Runway != null)
            {
                QueuePromo(place, quote.Runway.TargetPromo, NextModifiableTruck(day, hour));
            }
            else if (quote.Reason != "g1" && quote.Reason != "g3")
            {
                ClearPromo(place);
            }
        }

        private static int NextModifiableTruck(int day, int hour)
        {
            return DemandProjection.NextModifiableImportDay(day, hour) + 1;
        }

        public void ClearPromo(string place)
        {
            var store = Of(place);
            if (store.QueuedPromo == 0)
            {
                return;
            }

            store.QueuedPromo = 0;
            store.PromoUntil = 0;
            Dirty = true;
        }

        public int QueuedPromo(string place)
        {
            return Of(place).QueuedPromo;
        }

        public int PromoUntil(string place)
        {
            return Of(place).PromoUntil;
        }

        // Supply plans for what is live plus whatever waits behind supply_runway.
        public StoreSetup Planned(string place, StoreSetup live)
        {
            var store = Of(place);
            var setup = store.Queued != null && store.Queued.RegisterHours > live.RegisterHours ? store.Queued : live;
            return setup.WithPromo(Math.Max(live.Promo, store.QueuedPromo));
        }

        public string Serialize()
        {
            var text = new StringBuilder();
            foreach (var pair in _stores)
            {
                var store = pair.Value;
                text.Append("S|").Append(pair.Key).Append('|')
                    .Append(N(store.QueuedPromo)).Append('|')
                    .Append(N(store.PromoUntil)).Append('|')
                    .Append(store.Queued == null ? "" : Pack(store.Queued)).Append('\n');
                foreach (var row in store.Days)
                {
                    text.Append("D|").Append(pair.Key).Append('|')
                        .Append(N(row.Day)).Append('|')
                        .Append(Pack(row.Setup)).Append('|')
                        .Append(row.Closed ? "1" : "0").Append('|')
                        .Append(string.Join(",", row.Dry)).Append('\n');
                }
            }

            return text.ToString();
        }

        public static DemandMemory Parse(string? text)
        {
            var memory = new DemandMemory();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var cells = line.Split('|');
                try
                {
                    if (cells[0] == "S" && cells.Length == 5)
                    {
                        var store = memory.Of(cells[1]);
                        store.QueuedPromo = I(cells[2]);
                        store.PromoUntil = I(cells[3]);
                        store.Queued = cells[4].Length == 0 ? null : Unpack(cells[4]);
                    }
                    else if (cells[0] == "D" && cells.Length == 6)
                    {
                        var row = new DemandMemoryDay(I(cells[2]), Unpack(cells[3])) { Closed = cells[4] == "1" };
                        foreach (var item in cells[5].Split(','))
                        {
                            if (item.Length > 0)
                            {
                                row.Dry.Add(item);
                            }
                        }

                        memory.Of(cells[1]).Days.Add(row);
                    }
                }
                catch (FormatException)
                {
                    // A damaged row is dropped; the next snapshot rebuilds it.
                }
            }

            return memory;
        }

        private Store Of(string place)
        {
            if (!_stores.TryGetValue(place, out var store))
            {
                store = new Store();
                _stores[place] = store;
            }

            return store;
        }

        private static string Pack(StoreSetup s)
        {
            return N(s.StartHour) + "," + N(s.EndHour) + "," + N(s.RegisterHours) + "," + N(s.Throughput) + "," + N(s.Promo);
        }

        private static StoreSetup Unpack(string text)
        {
            var c = text.Split(',');
            if (c.Length != 5)
            {
                throw new FormatException(text);
            }

            return new StoreSetup(I(c[0]), I(c[1]), I(c[2]), I(c[3]), I(c[4]));
        }

        private static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static int I(string text)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new FormatException(text);
        }

        private sealed class Store
        {
            public List<DemandMemoryDay> Days { get; } = new List<DemandMemoryDay>();

            public StoreSetup? Queued { get; set; }

            public int QueuedPromo { get; set; }

            public int PromoUntil { get; set; }
        }
    }
}
