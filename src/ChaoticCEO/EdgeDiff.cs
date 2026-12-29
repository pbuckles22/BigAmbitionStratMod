using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChaoticCEO
{
    // One live supply edge, keyed by canonical ids.
    public sealed class Edge
    {
        public Edge(string from, string to, string item, int target, int rank, string kind, int next = 0)
        {
            From = from ?? "";
            To = to ?? "";
            Item = item ?? "";
            Target = target;
            Rank = rank;
            Kind = kind ?? "";
            Next = next;
        }

        public string From { get; }

        public string To { get; }

        public string Item { get; }

        public int Target { get; }

        public int Rank { get; }

        public string Kind { get; }

        public int Next { get; }

        internal string Key => From + "\n" + To + "\n" + Item;
    }

    // 10.6a.4h. Doctrine 07: one generic before/after record for every ConnectBridge mutator.
    public static class EdgeDiff
    {
        public const string Apply = "Apply";
        public const string DropFeed = "DropFeed";
        public const string PruneForeignFeeds = "PruneForeignFeeds";
        public const string DropItem = "DropItem";
        public const string RankPlans = "RankPlans";

        public const string HubToStore = "hub_to_store";
        public const string HubToHub = "hub_to_hub";
        public const string FactoryOut = "factory_out";
        public const string Wholesaler = "wholesaler_to_store";

        // Survives across calls in one loaded game.
        public static EdgeMemory Memory { get; private set; } = new EdgeMemory();

        public static void Reset()
        {
            Memory = new EdgeMemory();
        }

        internal static string DefaultGate(string mutator)
        {
            switch (mutator)
            {
                case DropFeed: return " reason=short";
                case PruneForeignFeeds: return " reason=foreign_sku";
                case DropItem: return " reason=drop_ready";
                case RankPlans: return " reason=profit_rank";
                default: return " reason=connect";
            }
        }

        internal static string Removal(string mutator)
        {
            switch (mutator)
            {
                case DropFeed: return "route_pause";
                case PruneForeignFeeds: return "route_prune";
                case DropItem: return "contract_drop";
                default: return "route_drop_cap";
            }
        }
    }

    public sealed class EdgeMemory
    {
        private readonly Dictionary<string, string> _gates = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _blocked = new HashSet<string>(StringComparer.Ordinal);
        private int _day;

        public void ClearGates()
        {
            _gates.Clear();
        }

        public void Note(string to, string item, string gate)
        {
            _gates[StockTrace.Key(to, item)] = gate ?? "";
        }

        public string Gate(string to, string item)
        {
            return _gates.TryGetValue(StockTrace.Key(to, item), out var gate) ? gate : "";
        }

        internal bool FirstBlock(int day, string key)
        {
            if (day != _day)
            {
                _day = day;
                _blocked.Clear();
            }

            return _blocked.Add(key);
        }
    }

    // Both sides of the predicate behind an edge change.
    public static class EdgeGate
    {
        public static string Spoke(string? businessType, int importOnHand, int typedOnHand, int daily, int fridge = -1)
        {
            const string typed = "typed";
            var home = TypedHub.HomeWarehouse(businessType, typed, "import", typedOnHand, daily, importOnHand, fridge);
            var reason = "typed_short";
            if (home == typed)
            {
                reason = TypedHub.RebalanceReady(typedOnHand, daily, fridge)
                    ? "rebalance_ready"
                    : TypedHub.EmergencyFailover(importOnHand, typedOnHand, daily) ? "emergency_failover" : "import_empty";
            }

            return " reason=" + reason + " importOnHand=" + N(importOnHand) + " typedOnHand=" + N(typedOnHand)
                + Cover(daily) + (fridge >= 0 ? " fridge=" + N(fridge) : "");
        }

        public static string Feed(int importOnHand, int daily)
        {
            return (TypedHub.FeedReady(importOnHand, daily) ? " reason=feed_ready" : " reason=short")
                + " importOnHand=" + N(importOnHand) + Cover(daily);
        }

        public static string Drop(int onHand, int daily)
        {
            return " reason=drop_ready onHand=" + N(onHand) + Cover(daily);
        }

        public static string Cap(int stops, int maxStops)
        {
            return " reason=stop_cap stops=" + N(stops) + " maxStops=" + N(maxStops);
        }

        private static string Cover(int daily)
        {
            var burn = daily > 0 ? daily : 1;
            return " daily=" + N(burn) + " need=" + N(Supply.RefillDays * burn);
        }

        internal static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    public sealed class EdgeBatch
    {
        private readonly List<string> _lines = new List<string>();
        private readonly EdgeMemory _memory;
        private readonly string _head;
        private readonly string _entry;
        private readonly int _day;
        private int _flushed;

        public EdgeBatch(int day, int hour, string phase, string entry, EdgeMemory? memory = null)
        {
            _day = day;
            _entry = entry ?? "";
            _memory = memory ?? new EdgeMemory();
            _head = "edge_diff version=" + LoadLog.Version + " day=" + EdgeGate.N(day) + StockTrace.Grain(hour, phase);
        }

        public IReadOnlyList<string> Lines => _lines;

        public int Record(string mutator, IReadOnlyList<Edge> before, IReadOnlyList<Edge> after, string? gate = null)
        {
            var start = _lines.Count;
            var why = string.IsNullOrEmpty(gate) ? EdgeDiff.DefaultGate(mutator) : gate!;
            if (mutator == EdgeDiff.RankPlans)
            {
                Ranks(before, after, why);
                return _lines.Count - start;
            }

            var old = Index(before);
            var now = Index(after);
            var added = new List<Edge>();
            foreach (var edge in after)
            {
                if (!old.TryGetValue(edge.Key, out var prior))
                {
                    added.Add(edge);
                }
                else if (prior.Target != edge.Target)
                {
                    Add("route_target_change", "WriteTarget", prior, edge, why);
                }
            }

            foreach (var edge in before)
            {
                if (now.ContainsKey(edge.Key))
                {
                    continue;
                }

                var moved = mutator == EdgeDiff.Apply
                    ? added.Find(next => next.To == edge.To && next.Item == edge.Item)
                    : null;
                if (moved != null)
                {
                    added.Remove(moved);
                    Add("route_move", "MoveFromOtherPlans", edge, moved, why);
                }
                else
                {
                    Add(EdgeDiff.Removal(mutator), mutator, edge, null, why);
                }
            }

            foreach (var edge in added)
            {
                Add("route_add", mutator, null, edge, why);
            }

            return _lines.Count - start;
        }

        public void Blocked(string from, string to, string item, string kind, int target, string gate)
        {
            if (!_memory.FirstBlock(_day, from + "\n" + to + "\n" + item))
            {
                return;
            }

            _lines.Add(_head + " action=route_blocked caller=ConnectBridge.Apply entry=" + _entry
                + " kind=" + kind + " to_id=" + to + " item_id=" + item
                + " from_before=none from_after=none target_before=0 target_after=0 rank_before=0 rank_after=0"
                + " wanted=" + from + " wantedTarget=" + EdgeGate.N(target) + gate);
        }

        public void Flush(string? localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || _flushed >= _lines.Count)
            {
                return;
            }

            var text = new StringBuilder();
            for (; _flushed < _lines.Count; _flushed++)
            {
                text.Append(_lines[_flushed]).Append(Environment.NewLine);
            }

            LoadLog.AppendRaw(LoadLog.CeoLogPath(localAppData!), text.ToString());
        }

        private void Ranks(IReadOnlyList<Edge> before, IReadOnlyList<Edge> after, string why)
        {
            var old = new Dictionary<string, Edge>(StringComparer.Ordinal);
            foreach (var edge in before)
            {
                old[edge.From + "\n" + edge.To] = edge;
            }

            foreach (var edge in after)
            {
                var key = edge.From + "\n" + edge.To;
                if (old.TryGetValue(key, out var prior))
                {
                    old.Remove(key);
                    if (prior.Rank != edge.Rank)
                    {
                        Add("plan_rank", EdgeDiff.RankPlans, prior, edge, why, "all");
                    }
                }
            }
        }

        private void Add(string action, string caller, Edge? before, Edge? after, string why, string? item = null)
        {
            var any = (after ?? before)!;
            _lines.Add(_head + " action=" + action + " caller=ConnectBridge." + caller + " entry=" + _entry
                + " kind=" + any.Kind + " to_id=" + any.To + " item_id=" + (item ?? any.Item)
                + " from_before=" + (before == null ? "none" : before.From)
                + " from_after=" + (after == null ? "none" : after.From)
                + " target_before=" + EdgeGate.N(item != null || before == null ? 0 : before.Target)
                + " target_after=" + EdgeGate.N(item != null || after == null ? 0 : after.Target)
                + " rank_before=" + EdgeGate.N(before == null ? 0 : before.Rank)
                + " rank_after=" + EdgeGate.N(after == null ? 0 : after.Rank)
                + (any.Next > 0 ? " next=" + EdgeGate.N(any.Next) : "")
                + why);
        }

        private static Dictionary<string, Edge> Index(IReadOnlyList<Edge> edges)
        {
            var index = new Dictionary<string, Edge>(StringComparer.Ordinal);
            foreach (var edge in edges)
            {
                index[edge.Key] = edge;
            }

            return index;
        }
    }
}
