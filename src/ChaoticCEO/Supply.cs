using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class GoodsNeed
    {
        public GoodsNeed(string store, string item)
        {
            Store = store ?? "";
            Item = item ?? "";
        }

        public string Store { get; }

        public string Item { get; }
    }

    public sealed class DailyUnits
    {
        public DailyUnits(string store, string item, int day, int units, bool open = true, DemandEstimate? estimate = null)
        {
            Estimate = estimate;
            Store = store ?? "";
            Item = item ?? "";
            Day = day;
            Units = units;
            Open = open;
        }

        public string Store { get; }

        public string Item { get; }

        public int Day { get; }

        public int Units { get; }

        public bool Open { get; }

        // Set when DemandProjection raised Units above the raw sales day.
        public DemandEstimate? Estimate { get; }
    }

    public sealed class SaleTick
    {
        public SaleTick(string item, int day, int units)
        {
            Item = item ?? "";
            Day = day;
            Units = units;
        }

        public string Item { get; }

        public int Day { get; }

        public int Units { get; }
    }

    public sealed class StoreRecord
    {
        public StoreRecord(
            string? businessName,
            bool rentedByPlayer,
            bool ownedByPlayer,
            string? rivalId,
            string? businessType,
            string? place)
        {
            BusinessName = businessName ?? "";
            RentedByPlayer = rentedByPlayer;
            OwnedByPlayer = ownedByPlayer;
            RivalId = rivalId ?? "";
            BusinessType = businessType ?? "";
            Place = place ?? "";
        }

        public string BusinessName { get; }

        public bool RentedByPlayer { get; }

        public bool OwnedByPlayer { get; }

        public string RivalId { get; }

        public string BusinessType { get; }

        public string Place { get; }
    }

    public sealed class SupplyGap
    {
        public SupplyGap(string store, string warehouse, string item, string reason, int target = 0)
        {
            Store = store ?? "";
            Warehouse = warehouse ?? "";
            Item = item ?? "";
            Reason = reason ?? "";
            Target = target;
        }

        public string Store { get; }

        public string Warehouse { get; }

        public string Item { get; }

        public string Reason { get; }

        public int Target { get; }
    }

    public sealed class SupplyList
    {
        public SupplyList(IReadOnlyList<string> wholesaler, IReadOnlyList<SupplyGap> unsupplied)
        {
            Wholesaler = wholesaler ?? Array.Empty<string>();
            Unsupplied = unsupplied ?? Array.Empty<SupplyGap>();
        }

        public IReadOnlyList<string> Wholesaler { get; }

        public IReadOnlyList<SupplyGap> Unsupplied { get; }
    }

    public sealed class SupplyPick
    {
        public SupplyPick(string source, string warehouse, bool dropContract, bool chosen)
        {
            Source = source ?? "";
            Warehouse = warehouse ?? "";
            DropContract = dropContract;
            Chosen = chosen;
        }

        public string Source { get; }

        public string Warehouse { get; }

        public bool DropContract { get; }

        public bool Chosen { get; }

        public static SupplyPick None()
        {
            return new SupplyPick("", "", false, false);
        }
    }

    public static class Supply
    {
        public const int RefillDays = 7;

        public static SupplyPick Decide(
            int stage,
            string? store,
            string? item,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<DeliveryStop>? stops)
        {
            var place = store ?? "";
            var cargo = item ?? "";
            if (place.Length == 0 || cargo.Length == 0)
            {
                return SupplyPick.None();
            }

            if (stage <= 1)
            {
                return new SupplyPick("wholesaler", "", false, true);
            }

            var stock = holds ?? Array.Empty<WarehouseHold>();
            var routes = stops ?? Array.Empty<DeliveryStop>();
            var recurring = PlannedWarehouse(place, cargo, routes);
            if (recurring.Length > 0)
            {
                return new SupplyPick("warehouse", recurring, HoldsItem(stock, cargo), true);
            }

            var hub = HoldingWarehouse(stock, cargo);
            if (hub.Length > 0)
            {
                return new SupplyPick("warehouse", hub, true, true);
            }

            return new SupplyPick("wholesaler", "", false, true);
        }

        public static bool NeedsRefill(int onHand, int dailyBurn)
        {
            if (dailyBurn <= 0)
            {
                return false;
            }

            return onHand < OrderTarget(dailyBurn);
        }

        public static int OrderTarget(int dailyBurn)
        {
            if (dailyBurn <= 0)
            {
                return 0;
            }

            return RefillDays * dailyBurn;
        }

        private static string PlannedWarehouse(string store, string item, IReadOnlyList<DeliveryStop> stops)
        {
            foreach (var stop in stops)
            {
                if (stop == null
                    || stop.Day != null
                    || stop.Destination != store
                    || stop.Item != item
                    || stop.Warehouse.Length == 0)
                {
                    continue;
                }

                return stop.Warehouse;
            }

            return "";
        }

        private static string HoldingWarehouse(IReadOnlyList<WarehouseHold> holds, string item)
        {
            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != item || hold.Amount <= 0 || hold.Warehouse.Length == 0)
                {
                    continue;
                }

                return hold.Warehouse;
            }

            return "";
        }

        private static bool HoldsItem(IReadOnlyList<WarehouseHold> holds, string item)
        {
            return HoldingWarehouse(holds, item).Length > 0;
        }

        public static SupplyList List(
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? days)
        {
            var routes = stops ?? Array.Empty<DeliveryStop>();
            var stock = holds ?? Array.Empty<WarehouseHold>();
            var wanted = needs ?? Array.Empty<GoodsNeed>();
            var history = days ?? Array.Empty<DailyUnits>();
            var wholesaler = new List<string>();
            var gaps = new List<SupplyGap>();
            foreach (var need in wanted)
            {
                if (need == null || need.Store.Length == 0 || need.Item.Length == 0)
                {
                    continue;
                }

                var verdict = Decide(need, routes, stock, wanted, history);
                if (verdict.Kind == "wholesaler")
                {
                    if (!wholesaler.Contains(need.Store))
                    {
                        wholesaler.Add(need.Store);
                    }

                    continue;
                }

                if (verdict.Kind == "supplied")
                {
                    continue;
                }

                gaps.Add(new SupplyGap(need.Store, verdict.Warehouse, need.Item, verdict.Kind, verdict.Target));
            }

            return new SupplyList(wholesaler, gaps);
        }

        public static SupplyList FromDump(
            string? routesCsv,
            string? warehousesCsv,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? days)
        {
            return List(ReadStops(routesCsv), ReadHolds(warehousesCsv), needs, days);
        }

        public static IReadOnlyList<DeliveryStop> Stops(string? path)
        {
            return ReadStops(path);
        }

        public static IReadOnlyList<WarehouseHold> Stock(string? path)
        {
            return ReadHolds(path);
        }

        public static bool PlayerStore(string? businessName, bool rentedByPlayer, bool ownedByPlayer, string? rivalId)
        {
            if (string.IsNullOrEmpty(businessName) || !string.IsNullOrEmpty(rivalId))
            {
                return false;
            }

            return rentedByPlayer || ownedByPlayer;
        }

        // 19.4.4: `catalog` is the game's product list for the business type (BusinessTypeHelper.GetAllProducts).
        // A catalog product joins the sold list only when the store sold it (a tick with units > 0).
        // Unpriced and never-sold catalog items create no need, so no new zero-burn gap.
        public static void FromBuilding(
            List<GoodsNeed> needs,
            List<DailyUnits> burn,
            StoreRecord? store,
            IReadOnlyList<string>? items,
            IReadOnlyList<SaleTick>? ticks,
            IReadOnlyList<string>? catalog = null)
        {
            if (store == null
                || !PlayerStore(store.BusinessName, store.RentedByPlayer, store.OwnedByPlayer, store.RivalId))
            {
                return;
            }

            FromStore(needs, burn, store.BusinessType, store.Place, items, ticks, catalog);
        }

        public static void FromStore(
            List<GoodsNeed> needs,
            List<DailyUnits> burn,
            string? businessType,
            string? place,
            IReadOnlyList<string>? items,
            IReadOnlyList<SaleTick>? ticks,
            IReadOnlyList<string>? catalog = null)
        {
            if (needs == null || burn == null || string.IsNullOrEmpty(place))
            {
                return;
            }

            var sold = new List<string>();
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (Sellable(item) && !sold.Contains(item))
                    {
                        sold.Add(item);
                    }
                }
            }

            if (catalog != null)
            {
                foreach (var item in catalog)
                {
                    if (Sellable(item) && !sold.Contains(item) && SoldAny(ticks, item))
                    {
                        sold.Add(item);
                    }
                }
            }

            if (businessType == BusinessTypes.Hairdresser && !sold.Contains(Modes.HairCare))
            {
                sold.Add(Modes.HairCare);
            }

            if (businessType == BusinessTypes.ClothingStore)
            {
                foreach (var item in Wholesaler.Catalog(BusinessTypes.ClothingStore))
                {
                    if (!string.IsNullOrEmpty(item) && !sold.Contains(item))
                    {
                        sold.Add(item);
                    }
                }
            }

            foreach (var item in sold)
            {
                var have = false;
                foreach (var need in needs)
                {
                    if (need != null && need.Store == place && need.Item == item)
                    {
                        have = true;
                        break;
                    }
                }

                if (!have)
                {
                    needs.Add(new GoodsNeed(place, item));
                }
            }

            if (ticks == null)
            {
                return;
            }

            var latestDay = new Dictionary<string, int>(StringComparer.Ordinal);
            var latestUnits = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var tick in ticks)
            {
                if (tick == null || tick.Units <= 0 || !sold.Contains(tick.Item))
                {
                    continue;
                }

                if (!latestDay.TryGetValue(tick.Item, out var day) || tick.Day >= day)
                {
                    latestDay[tick.Item] = tick.Day;
                    latestUnits[tick.Item] = tick.Units;
                }
            }

            foreach (var item in sold)
            {
                if (!latestUnits.TryGetValue(item, out var units))
                {
                    continue;
                }

                burn.Add(new DailyUnits(place, item, latestDay[item], units));
            }
        }

        public sealed class LatestSales
        {
            private readonly Dictionary<string, SaleTick> _rows = new Dictionary<string, SaleTick>(StringComparer.Ordinal);

            public void Add(string? item, int day, int units)
            {
                if (string.IsNullOrEmpty(item) || units <= 0)
                {
                    return;
                }

                if (!_rows.TryGetValue(item, out var have) || day >= have.Day)
                {
                    _rows[item] = new SaleTick(item, day, units);
                }
            }

            public List<SaleTick> Ticks()
            {
                var ticks = new List<SaleTick>(_rows.Count);
                foreach (var tick in _rows.Values)
                {
                    ticks.Add(tick);
                }

                return ticks;
            }
        }

        public static void Collect(List<GoodsNeed> needs, string? businessType, string? place)
        {
            if (needs == null || string.IsNullOrEmpty(businessType) || string.IsNullOrEmpty(place))
            {
                return;
            }

            if (businessType == BusinessTypes.Hairdresser)
            {
                needs.Add(new GoodsNeed(place, Modes.HairCare));
                return;
            }

            if (businessType == BusinessTypes.Gym)
            {
                foreach (var item in GymDrinks.Stock())
                {
                    needs.Add(new GoodsNeed(place, item));
                }

                return;
            }

            var family = StoreFamily.For(businessType);
            if (family != "food" && family != "durables" && family != "specialty")
            {
                return;
            }

            foreach (var item in Advisor.Items(family))
            {
                needs.Add(new GoodsNeed(place, item));
            }
        }

        private static Verdict Decide(
            GoodsNeed need,
            IReadOnlyList<DeliveryStop> stops,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<GoodsNeed> needs,
            IReadOnlyList<DailyUnits> days)
        {
            var piles = Piles(holds, need.Item);
            var positive = new List<Pile>();
            foreach (var pile in piles)
            {
                if (pile.Amount > 0)
                {
                    positive.Add(pile);
                }
            }

            var connections = new List<Pile>();
            foreach (var pile in positive)
            {
                if (Connected(need.Store, need.Item, pile, stops))
                {
                    connections.Add(pile);
                }
            }

            var burn = Burn(need.Store, need.Item, days);
            var target = HoldTarget(burn);
            var hub = SingleFamilyHub(need.Item, holds);
            if (connections.Count > 0)
            {
                foreach (var pile in connections)
                {
                    if (Covers(pile, need.Item, stops, needs, days))
                    {
                        return new Verdict("supplied", pile.Name, target);
                    }
                }

                return new Verdict("short", Best(connections).Name, target);
            }

            var oneDay = burn > 0 ? burn : 1;
            if (Dated(need, stops))
            {
                if (hub != null && hub.Amount >= oneDay)
                {
                    return new Verdict("noplan", hub.Name, target);
                }

                return new Verdict("wholesaler", "", 0);
            }

            var dry = PlanWarehouse(need, piles, stops);
            var dryOnHand = 0;
            if (dry != null)
            {
                foreach (var pile in piles)
                {
                    if (pile != null && pile.Matches(dry))
                    {
                        dryOnHand = pile.Amount;
                    }
                }
            }
            if (hub != null
                && TypedHub.TypeFromHubName(hub.Name).Length > 0
                && TypedHub.EmergencyFailover(dryOnHand, hub.Amount, burn))
            {
                return new Verdict("noplan", hub.Name, target);
            }

            if (dry != null
                && TypedHub.TypeFromHubName(dry).Length == 0
                && (hub == null
                    || (TypedHub.TypeFromHubName(hub.Name).Length > 0
                        && !TypedHub.RebalanceReady(hub.Amount, burn))))
            {
                return new Verdict("dry", dry, target);
            }

            if (hub != null)
            {
                return new Verdict("noplan", hub.Name, target);
            }

            if (dry != null)
            {
                return new Verdict("dry", dry, target);
            }

            return new Verdict("noplan", "", target);
        }

        public static string PaperBagLine(int day, string warehouse, int amount, string when)
        {
            return "hub.paperbag version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + StockTrace.Grain(StockTrace.HourForPhase(when), when)
                + " warehouse=" + (warehouse ?? "")
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture);
        }

        public static string SpokeLine(
            int day,
            string store,
            string warehouse,
            string item,
            int target,
            int rank,
            int importBags,
            int clothingBags,
            string when)
        {
            return "store.spoke version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " store=" + (store ?? "")
                + " warehouse=" + (warehouse ?? "")
                + " item=" + (item ?? "")
                + " target=" + target.ToString(CultureInfo.InvariantCulture)
                + " rank=" + rank.ToString(CultureInfo.InvariantCulture)
                + " importBags=" + importBags.ToString(CultureInfo.InvariantCulture)
                + " clothingBags=" + clothingBags.ToString(CultureInfo.InvariantCulture)
                + StockTrace.Grain(StockTrace.HourForPhase(when), when);
        }

        private static bool SoldAny(IReadOnlyList<SaleTick>? ticks, string item)
        {
            if (ticks == null)
            {
                return false;
            }

            foreach (var tick in ticks)
            {
                if (tick != null && tick.Item == item && tick.Units > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Sellable(string? item)
        {
            if (string.IsNullOrEmpty(item) || item == Modes.HairCare)
            {
                return item == Modes.HairCare;
            }

            var family = Advisor.CargoFamily(item);
            return family == "food" || family == "durables" || family == "specialty";
        }

        private static int Burn(string store, string item, IReadOnlyList<DailyUnits> days)
        {
            var burn = 0;
            var latest = int.MinValue;
            foreach (var day in days)
            {
                if (day == null || day.Store != store || day.Item != item || !day.Open || day.Units <= 0)
                {
                    continue;
                }

                if (day.Day >= latest)
                {
                    latest = day.Day;
                    burn = day.Units;
                }
            }

            return burn;
        }

        private static int HoldTarget(int burn)
        {
            if (burn <= 0)
            {
                return 0;
            }

            return RefillDays * burn;
        }

        private static HubPick? SingleFamilyHub(string item, IReadOnlyList<WarehouseHold> holds)
        {
            var paperBag = item == Wholesaler.PaperBag;
            var family = paperBag ? "durables" : Advisor.CargoFamily(item);
            if (!paperBag && (string.IsNullOrEmpty(family) || family == "unknown"))
            {
                return null;
            }

            var familyAmounts = new Dictionary<string, Dictionary<string, int>>();
            var amounts = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (var hold in holds)
            {
                if (hold == null || hold.Amount <= 0)
                {
                    continue;
                }

                var bagHold = hold.Item == Wholesaler.PaperBag;
                var cargo = bagHold ? "" : Advisor.CargoFamily(hold.Item) ?? "";
                if (!bagHold && (cargo.Length == 0 || cargo == "unknown"))
                {
                    continue;
                }

                var name = hold.Warehouse.Length > 0
                    ? hold.Warehouse
                    : hold.Street + " " + hold.Number.ToString(CultureInfo.InvariantCulture);
                if (!familyAmounts.TryGetValue(name, out var set))
                {
                    set = new Dictionary<string, int>();
                    familyAmounts[name] = set;
                    order.Add(name);
                }

                if (!bagHold)
                {
                    set[cargo] = set.TryGetValue(cargo, out var have) ? have + hold.Amount : hold.Amount;
                }

                if (hold.Item != item)
                {
                    continue;
                }

                amounts[name] = amounts.TryGetValue(name, out var itemHave) ? itemHave + hold.Amount : hold.Amount;
            }

            HubPick? best = null;
            var bestPure = false;
            foreach (var name in order)
            {
                if (!amounts.TryGetValue(name, out var amount) || amount <= 0)
                {
                    continue;
                }

                var cargo = familyAmounts[name];
                if (paperBag)
                {
                    if (!PaperBagHub(cargo) || !TypedHub.PaperBagSource(name))
                    {
                        continue;
                    }
                }
                else if (!IsMajorityFamily(cargo, family ?? ""))
                {
                    continue;
                }

                var pure = cargo.Count == 1;
                if (best == null
                    || (pure && !bestPure)
                    || (pure == bestPure && amount >= best.Amount))
                {
                    best = new HubPick(name, amount);
                    bestPure = pure;
                }
            }

            return best;
        }

        private static bool PaperBagHub(Dictionary<string, int> cargo)
        {
            if (cargo.Count == 0)
            {
                return true;
            }

            return IsMajorityFamily(cargo, "food")
                || IsMajorityFamily(cargo, "durables")
                || IsMajorityFamily(cargo, "specialty");
        }

        private static bool IsMajorityFamily(Dictionary<string, int> cargo, string family)
        {
            if (!cargo.TryGetValue(family, out var mine) || mine <= 0)
            {
                return false;
            }

            foreach (var pair in cargo)
            {
                if (pair.Key == family)
                {
                    continue;
                }

                if (pair.Value > mine)
                {
                    return false;
                }

                if (pair.Value == mine && FamilyRank(pair.Key) < FamilyRank(family))
                {
                    return false;
                }
            }

            return true;
        }

        private static int FamilyRank(string family)
        {
            if (family == "food")
            {
                return 0;
            }

            if (family == "durables")
            {
                return 1;
            }

            if (family == "specialty")
            {
                return 2;
            }

            if (family == "service")
            {
                return 3;
            }

            return 4;
        }

        private static bool Covers(
            Pile pile,
            string item,
            IReadOnlyList<DeliveryStop> stops,
            IReadOnlyList<GoodsNeed> needs,
            IReadOnlyList<DailyUnits> days)
        {
            long required = 0;
            var any = false;
            foreach (var need in needs)
            {
                if (need == null || need.Item != item || need.Store.Length == 0)
                {
                    continue;
                }

                if (!Connected(need.Store, item, pile, stops))
                {
                    continue;
                }

                any = true;
                var burn = Burn(need.Store, item, days);
                if (burn <= 0)
                {
                    return false;
                }

                required += (long)RefillDays * burn;
            }

            return any && pile.Amount >= required;
        }

        private static bool Connected(string store, string item, Pile pile, IReadOnlyList<DeliveryStop> stops)
        {
            foreach (var stop in stops)
            {
                if (stop == null || stop.Day != null || stop.Destination != store || stop.Item != item)
                {
                    continue;
                }

                if (pile.Matches(stop.Warehouse))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Dated(GoodsNeed need, IReadOnlyList<DeliveryStop> stops)
        {
            foreach (var stop in stops)
            {
                if (stop != null
                    && stop.Day != null
                    && stop.Destination == need.Store
                    && stop.Item == need.Item)
                {
                    return true;
                }
            }

            return false;
        }

        private static string? PlanWarehouse(GoodsNeed need, List<Pile> piles, IReadOnlyList<DeliveryStop> stops)
        {
            string? name = null;
            foreach (var stop in stops)
            {
                if (stop == null || stop.Day != null || stop.Destination != need.Store || stop.Item != need.Item)
                {
                    continue;
                }

                name = stop.Warehouse;
                foreach (var pile in piles)
                {
                    if (pile.Matches(stop.Warehouse))
                    {
                        name = pile.Name;
                    }
                }
            }

            return name;
        }

        private static Pile Best(List<Pile> piles)
        {
            var best = piles[0];
            for (var i = 1; i < piles.Count; i++)
            {
                if (piles[i].Amount >= best.Amount)
                {
                    best = piles[i];
                }
            }

            return best;
        }

        private static List<Pile> Piles(IReadOnlyList<WarehouseHold> holds, string item)
        {
            var piles = new List<Pile>();
            var index = new Dictionary<string, int>();
            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != item)
                {
                    continue;
                }

                var address = hold.Street + " " + hold.Number.ToString(CultureInfo.InvariantCulture);
                var name = hold.Warehouse.Length > 0 ? hold.Warehouse : address;
                if (!index.TryGetValue(name, out var at))
                {
                    index[name] = piles.Count;
                    piles.Add(new Pile(name, address, hold.Amount));
                    continue;
                }

                piles[at].Add(address, hold.Amount);
            }

            return piles;
        }

        private static List<DeliveryStop> ReadStops(string? path)
        {
            var stops = new List<DeliveryStop>();
            foreach (var line in Lines(path))
            {
                var cells = Csv.Stops(line);
                if (cells.Length < 3)
                {
                    continue;
                }

                int? day = null;
                if (cells.Length > 3
                    && cells[3].Length > 0
                    && int.TryParse(cells[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    day = parsed;
                }

                var truck = cells.Length > 4 ? cells[4] : "";
                stops.Add(new DeliveryStop(cells[0], cells[1], cells[2], day, truck));
            }

            return stops;
        }

        private static List<WarehouseHold> ReadHolds(string? path)
        {
            var holds = new List<WarehouseHold>();
            foreach (var line in Lines(path))
            {
                var cells = Csv.Holds(line);
                if (cells.Length < 5)
                {
                    continue;
                }

                if (!int.TryParse(cells[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                    || !int.TryParse(cells[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount))
                {
                    continue;
                }

                holds.Add(new WarehouseHold(cells[0], cells[1], number, cells[3], amount));
            }

            return holds;
        }

        private static IEnumerable<string> Lines(string? path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                yield break;
            }

            foreach (var line in LoadLog.ReadAllLines(path))
            {
                if (line.Length == 0 || line.StartsWith("warehouse,", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return line;
            }
        }

        private sealed class Pile
        {
            private readonly List<string> addresses = new List<string>();

            public Pile(string name, string address, int amount)
            {
                Name = name;
                Amount = amount;
                addresses.Add(address);
            }

            public string Name { get; }

            public int Amount { get; private set; }

            public void Add(string address, int amount)
            {
                Amount += amount;
                if (!addresses.Contains(address))
                {
                    addresses.Add(address);
                }
            }

            public bool Matches(string warehouse)
            {
                if (warehouse == Name)
                {
                    return true;
                }

                foreach (var address in addresses)
                {
                    if (warehouse == address)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private sealed class HubPick
        {
            public HubPick(string name, int amount)
            {
                Name = name ?? "";
                Amount = amount;
            }

            public string Name { get; }

            public int Amount { get; }
        }

        private readonly struct Verdict
        {
            public Verdict(string kind, string warehouse, int target)
            {
                Kind = kind;
                Warehouse = warehouse ?? "";
                Target = target;
            }

            public string Kind { get; }

            public string Warehouse { get; }

            public int Target { get; }
        }
    }
}
