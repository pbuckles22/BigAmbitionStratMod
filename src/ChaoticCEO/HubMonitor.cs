using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    // Owned hubs (empty ones included) and the business type of each store.
    public sealed class HubMap
    {
        internal readonly List<KeyValuePair<string, string>> Hubs = new List<KeyValuePair<string, string>>();
        internal readonly Dictionary<string, string> Stores = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal);

        // Factory display name to canonical id, for trace rows.
        public void AddAlias(string? name, string? nodeId)
        {
            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(nodeId))
            {
                Aliases[name!] = nodeId!;
            }
        }

        public void AddHub(string? warehouse, string? nodeId)
        {
            if (!string.IsNullOrEmpty(warehouse) && !string.IsNullOrEmpty(nodeId))
            {
                Hubs.Add(new KeyValuePair<string, string>(warehouse!, nodeId!));
            }
        }

        public void AddStore(string? storeId, string? businessType)
        {
            if (!string.IsNullOrEmpty(storeId) && !string.IsNullOrEmpty(businessType))
            {
                Stores[storeId!] = businessType!;
            }
        }
    }

    // 10.6a.4h. Doctrine 07: tag inherited foreign hub stock at load, flag only new
    // foreign stock after load, and judge whether the snapshots prove a rebalance.
    // Observation only. Cargo stays where it is.
    public sealed class HubMonitor
    {
        public const string Orphan = "inherited_orphan";

        private static readonly string[] Families =
        {
            BusinessTypes.Gym,
            BusinessTypes.FastFoodRestaurant,
            BusinessTypes.CoffeeShop,
            BusinessTypes.FruitAndVegetableStore,
            BusinessTypes.LiquorStore,
            BusinessTypes.ClothingStore,
            BusinessTypes.JewelryStore,
            BusinessTypes.ElectronicsStore,
            BusinessTypes.FurnitureStore,
            BusinessTypes.CarDealership,
            BusinessTypes.Florist,
            BusinessTypes.GiftShop,
        };

        private readonly Dictionary<string, Node> _nodes = new Dictionary<string, Node>(StringComparer.Ordinal);
        private readonly List<Node> _order = new List<Node>();
        private readonly Dictionary<string, int> _inherited = new Dictionary<string, int>(StringComparer.Ordinal);
        private Dictionary<string, int> _last = new Dictionary<string, int>(StringComparer.Ordinal);
        private Dictionary<string, string> _inbound = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _baselined;
        private int _judgedDay;

        public static string NodeId(string? street, int number)
        {
            return (street ?? "") + " " + N(number);
        }

        public static string FamilyOf(string? warehouse)
        {
            var known = TypedHub.TypeFromHubName(warehouse);
            if (known.Length > 0)
            {
                return known;
            }

            var name = warehouse ?? "";
            foreach (var family in Families)
            {
                var role = TypedHub.HubRole(family);
                if (name == role || name.StartsWith(role + " ", StringComparison.Ordinal))
                {
                    return family;
                }
            }

            return "";
        }

        // Same rule the planner uses to feed and prune a typed hub.
        public static bool IsForeign(string? warehouse, string? item)
        {
            var family = FamilyOf(warehouse);
            return family.Length > 0
                && !string.IsNullOrEmpty(item)
                && Wholesaler.Catalog(family).Count > 0
                && !TypedHub.ShouldFeed(family, item);
        }

        public static string Inherited(IReadOnlyList<WarehouseHold>? holds)
        {
            var count = 0;
            var gymBags = 0;
            foreach (var hold in holds ?? Array.Empty<WarehouseHold>())
            {
                if (hold == null || hold.Amount <= 0 || !IsForeign(hold.Warehouse, hold.Item))
                {
                    continue;
                }

                count++;
                if (gymBags == 0 && hold.Item == Wholesaler.PaperBag && FamilyOf(hold.Warehouse) == BusinessTypes.Gym)
                {
                    gymBags = hold.Amount;
                }
            }

            if (count == 0)
            {
                return "";
            }

            return Orphan + (gymBags > 0 ? " gym_hub_paperbag=" + N(gymBags) : "") + " orphans=" + N(count);
        }

        // A move is proven only when the shelf and its feeding hub each hold under one
        // day and another eligible hub holds at least one day (doctrine 04 Rule 2 scale).
        public static string RebalanceReason(int feed, int shelf, int donor, int daily)
        {
            if (feed >= daily)
            {
                return "feed_covered";
            }

            if (shelf >= daily)
            {
                return "shelf_covered";
            }

            return donor >= daily ? "stranded_stock" : "no_donor";
        }

        // Spoke targets are ceil(8.05 x projected daily), so this recovers that burn.
        public static int DailyFromTarget(int target)
        {
            if (target <= 0)
            {
                return 0;
            }

            var daily = (int)Math.Floor(target / (StoreConnect.SmartDays * StoreConnect.SmartBuffer));
            if (StoreConnect.SmartTarget(daily + 1) <= target)
            {
                daily++;
            }

            return Math.Max(1, daily);
        }

        public IReadOnlyList<string> Observe(
            int day,
            int hour,
            string? phase,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<StockRow>? stores = null,
            IReadOnlyList<RouteRow>? routes = null,
            IReadOnlyList<ImportRow>? imports = null,
            HubMap? map = null)
        {
            var lines = new List<string>();
            var stamp = " version=" + LoadLog.Version + " day=" + N(day) + StockTrace.Grain(hour, phase);
            if (map != null)
            {
                foreach (var hub in map.Hubs)
                {
                    Register(lines, stamp, hub.Key, hub.Value);
                }
            }

            var now = new Dictionary<string, int>(StringComparer.Ordinal);
            var piles = new List<KeyValuePair<Node, string>>();
            foreach (var hold in holds ?? Array.Empty<WarehouseHold>())
            {
                if (hold == null || hold.Item.Length == 0 || hold.Amount <= 0)
                {
                    continue;
                }

                var node = Register(lines, stamp, hold.Warehouse, NodeId(hold.Street, hold.Number));
                var key = StockTrace.Key(node.Id, hold.Item);
                if (!now.TryGetValue(key, out var prior))
                {
                    piles.Add(new KeyValuePair<Node, string>(node, hold.Item));
                }

                now[key] = prior + hold.Amount;
            }

            var inbound = Inbound(routes, imports);
            foreach (var pile in piles)
            {
                var node = pile.Key;
                var item = pile.Value;
                if (!node.Foreign(item))
                {
                    continue;
                }

                var key = StockTrace.Key(node.Id, item);
                var amount = now[key];
                var id = " node_id=" + node.Id + " item_id=" + item + " family=" + node.Family;
                if (!_baselined)
                {
                    _inherited[key] = amount;
                    lines.Add("hub.orphan" + stamp + id + " amount=" + N(amount)
                        + " tag=" + Orphan + " action=leave warehouse=" + node.Name);
                    continue;
                }

                _last.TryGetValue(key, out var before);
                if (amount <= before)
                {
                    continue;
                }

                _inherited.TryGetValue(key, out var inherited);
                if (!inbound.TryGetValue(key, out var source) && !_inbound.TryGetValue(key, out source))
                {
                    source = "none";
                }

                lines.Add("hub.foreign" + stamp + id
                    + " before=" + N(before) + " after=" + N(amount) + " added=" + N(amount - before)
                    + " inherited=" + N(inherited) + " inbound=" + source + " warehouse=" + node.Name);
            }

            foreach (var key in new List<string>(_inherited.Keys))
            {
                now.TryGetValue(key, out var left);
                _inherited[key] = Math.Min(_inherited[key], left);
            }

            _baselined = true;
            _last = now;
            _inbound = inbound;
            if ((phase == "load" || phase == "restock") && _judgedDay != day && _order.Count > 0)
            {
                _judgedDay = day;
                Judge(lines, stamp, now, stores, routes, map);
            }

            return lines;
        }

        private void Judge(
            List<string> lines,
            string stamp,
            Dictionary<string, int> stock,
            IReadOnlyList<StockRow>? stores,
            IReadOnlyList<RouteRow>? routes,
            HubMap? map)
        {
            var shelves = StockTrace.Amounts(null, stores);
            int spokes = 0, atRisk = 0, needed = 0, split = 0;
            foreach (var route in routes ?? Array.Empty<RouteRow>())
            {
                if (route == null || route.Item.Length == 0 || _nodes.ContainsKey(route.Destination))
                {
                    continue;
                }

                var home = Find(route.Warehouse);
                var daily = DailyFromTarget(route.Target);
                if (home == null || daily <= 0)
                {
                    continue;
                }

                spokes++;
                stock.TryGetValue(StockTrace.Key(home.Id, route.Item), out var feed);
                shelves.TryGetValue(StockTrace.Key(route.Destination, route.Item), out var shelf);
                var family = home.Family;
                if (map != null && map.Stores.TryGetValue(route.Destination, out var type))
                {
                    family = type;
                }

                Node? donor = null;
                var spare = 0;
                foreach (var node in _order)
                {
                    if (node == home || !node.Serves(family, route.Item))
                    {
                        continue;
                    }

                    if (stock.TryGetValue(StockTrace.Key(node.Id, route.Item), out var held) && held > spare)
                    {
                        donor = node;
                        spare = held;
                    }
                }

                if (feed < Supply.RefillDays * daily && spare >= daily)
                {
                    split++;
                }

                var reason = RebalanceReason(feed, shelf, spare, daily);
                if (reason == "feed_covered" || reason == "shelf_covered")
                {
                    continue;
                }

                atRisk++;
                if (reason != "stranded_stock" || donor == null)
                {
                    continue;
                }

                needed++;
                lines.Add("hub.rebalance.case" + stamp
                    + " store_id=" + route.Destination + " item_id=" + route.Item
                    + " donor_id=" + donor.Id + " feed_id=" + home.Id
                    + " shelf=" + N(shelf) + " feed=" + N(feed) + " donor=" + N(spare) + " daily=" + N(daily)
                    + " reason=" + reason);
            }

            lines.Add("hub.rebalance" + stamp
                + (needed > 0 ? " verdict=needed reason=stranded_stock" : " verdict=none reason=no_stranded_stock")
                + " spokes=" + N(spokes) + " atRisk=" + N(atRisk) + " needed=" + N(needed) + " split=" + N(split)
                + (needed > 0 ? " action=report" : " action=none"));
        }

        private Dictionary<string, string> Inbound(IReadOnlyList<RouteRow>? routes, IReadOnlyList<ImportRow>? imports)
        {
            var inbound = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in imports ?? Array.Empty<ImportRow>())
            {
                var node = row == null || row.Amount <= 0 ? null : Find(row.Warehouse);
                if (node != null)
                {
                    inbound[StockTrace.Key(node.Id, row!.Item)] = "importer";
                }
            }

            foreach (var route in routes ?? Array.Empty<RouteRow>())
            {
                if (route != null && _nodes.ContainsKey(route.Destination))
                {
                    var home = Find(route.Warehouse);
                    inbound[StockTrace.Key(route.Destination, route.Item)] = home == null ? route.Warehouse : home.Id;
                }
            }

            return inbound;
        }

        private Node Register(List<string> lines, string stamp, string name, string id)
        {
            if (_nodes.TryGetValue(id, out var node))
            {
                if (node.Name == name)
                {
                    return node;
                }

                _order.Remove(node);
            }

            node = new Node(id, name);
            _nodes[id] = node;
            _order.Add(node);
            lines.Add("hub.node" + stamp + " node_id=" + id + node.Describe() + " warehouse=" + name);
            return node;
        }

        private Node? Find(string warehouse)
        {
            if (_nodes.TryGetValue(warehouse, out var direct))
            {
                return direct;
            }

            foreach (var node in _order)
            {
                if (node.Name == warehouse)
                {
                    return node;
                }
            }

            return null;
        }

        private static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class Node
        {
            private readonly List<string> _catalog;

            public Node(string id, string name)
            {
                Id = id;
                Name = name;
                Family = FamilyOf(name);
                _catalog = new List<string>(Wholesaler.Catalog(Family));
            }

            public string Id { get; }

            public string Name { get; }

            public string Family { get; }

            public bool Foreign(string item)
            {
                return _catalog.Count > 0 && !_catalog.Contains(item);
            }

            public bool Serves(string family, string item)
            {
                if (Family.Length == 0)
                {
                    return true;
                }

                return _catalog.Contains(item) && (family.Length == 0 || family == Family);
            }

            public string Describe()
            {
                if (Family.Length == 0)
                {
                    var role = Name.StartsWith("Import Hub", StringComparison.Ordinal) ? "import" : "shared";
                    return " role=" + role + " family=none catalogSrc=any catalog=all";
                }

                return " role=typed family=" + Family
                    + (_catalog.Count == 0
                        ? " catalogSrc=unwired catalog=unwired"
                        : " catalogSrc=feed catalog=" + string.Join(",", _catalog));
            }
        }
    }
}
