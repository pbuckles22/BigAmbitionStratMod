using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class StoreProfit
    {
        public StoreProfit(string store, decimal profit)
        {
            Store = store ?? "";
            Profit = profit;
        }

        public string Store { get; }

        public decimal Profit { get; }
    }

    public sealed class StoreFridge
    {
        public StoreFridge(string store, string item, int onHand)
        {
            Store = store ?? "";
            Item = item ?? "";
            OnHand = onHand;
        }

        public string Store { get; }

        public string Item { get; }

        public int OnHand { get; }
    }

    public sealed class StoreLink
    {
        public StoreLink(string store, string warehouse, string item, string add, string drop, int target = 0)
        {
            Store = store ?? "";
            Warehouse = warehouse ?? "";
            Item = item ?? "";
            Add = add ?? "";
            Drop = drop ?? "";
            Target = target;
        }

        public string Store { get; }

        public string Warehouse { get; }

        public string Item { get; }

        public string Add { get; }

        public string Drop { get; }

        public int Target { get; }
    }

    public static class StoreConnect
    {
        public const decimal SmartDays = 7m;

        public const decimal SmartBuffer = 1.15m;

        public const bool WritesLive = true;

        public static int SmartTarget(int daily)
        {
            if (daily <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling((double)(SmartDays * SmartBuffer * daily));
        }

        public static int OpeningDaily(string? item, int daily)
        {
            if (daily > 0)
            {
                return daily;
            }

            var name = item ?? "";
            if (name == Wholesaler.PaperBag)
            {
                return Wholesaler.OpeningDailyGuess;
            }

            foreach (var cheap in Wholesaler.ClothingStoreStock())
            {
                if (cheap == name)
                {
                    return Wholesaler.OpeningDailyGuess;
                }
            }

            return 1;
        }

        public static bool DropReady(int onHand, int daily, int fridge = -1)
        {
            var burn = daily > 0 ? daily : 1;
            if (fridge >= 0)
            {
                if (daily <= 0)
                {
                    return false;
                }

                if (fridge < Wholesaler.CoverOpenDays * burn)
                {
                    return false;
                }
            }

            return onHand >= Supply.RefillDays * burn;
        }

        public static bool RouteReady(int maxDestinations)
        {
            return maxDestinations > 0;
        }

        public static bool Supplied(SupplyList? list, string store, string item)
        {
            if (list == null || string.IsNullOrEmpty(store) || string.IsNullOrEmpty(item))
            {
                return false;
            }

            foreach (var name in list.Wholesaler)
            {
                if (name == store)
                {
                    return false;
                }
            }

            foreach (var gap in list.Unsupplied)
            {
                if (gap != null && gap.Store == store && gap.Item == item)
                {
                    return false;
                }
            }

            return true;
        }

        public static IReadOnlyList<StoreLink> Connect(
            ApiNote? api,
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<StoreProfit>? profits = null,
            IReadOnlyList<StoreFridge>? fridges = null)
        {
            var add = api == null ? "" : api.Call("delivery");
            var drop = api == null ? "" : api.Call("wholesaler contract drop");
            var links = new List<StoreLink>();
            if (add.Length == 0 || drop.Length == 0)
            {
                return links;
            }

            var routes = stops ?? Array.Empty<DeliveryStop>();
            var stock = holds ?? Array.Empty<WarehouseHold>();
            var history = sales ?? Array.Empty<DailyUnits>();
            foreach (var gap in Supply.List(routes, holds, needs, sales).Unsupplied)
            {
                if (gap == null || gap.Reason != "noplan" || gap.Warehouse.Length == 0)
                {
                    continue;
                }

                var daily = Daily(gap.Store, gap.Item, history);
                var onHand = OnHand(stock, gap.Warehouse, gap.Item);
                var dated = Dated(routes, gap.Store, gap.Item);
                var fridge = Fridge(fridges, gap.Store, gap.Item);
                links.Add(new StoreLink(
                    gap.Store,
                    gap.Warehouse,
                    gap.Item,
                    add,
                    dated && DropReady(onHand, daily, fridge) ? drop : "",
                    SmartTarget(OpeningDaily(gap.Item, daily))));
            }

            return Rank(links, profits);
        }

        // Doctrine 04 Rules 3 and 7: an existing spoke takes the current target
        // even while its hub is short. Spokes this cycle already moves are skipped.
        public static IReadOnlyList<StoreLink> Refresh(
            IReadOnlyList<StoreLink>? current,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<StoreLink>? moving = null)
        {
            var rows = new List<StoreLink>();
            var history = sales ?? Array.Empty<DailyUnits>();
            var skip = new HashSet<string>();
            foreach (var link in moving ?? Array.Empty<StoreLink>())
            {
                if (link != null)
                {
                    skip.Add(Key(link.Store, link.Item));
                }
            }

            var wanted = new HashSet<string>();
            foreach (var need in needs ?? Array.Empty<GoodsNeed>())
            {
                if (need != null)
                {
                    wanted.Add(Key(need.Store, need.Item));
                }
            }

            foreach (var spoke in current ?? Array.Empty<StoreLink>())
            {
                if (spoke == null || spoke.Warehouse.Length == 0)
                {
                    continue;
                }

                var key = Key(spoke.Store, spoke.Item);
                if (!wanted.Contains(key) || skip.Contains(key))
                {
                    continue;
                }

                var target = SmartTarget(Daily(spoke.Store, spoke.Item, history));
                if (target > 0 && target != spoke.Target)
                {
                    rows.Add(new StoreLink(spoke.Store, spoke.Warehouse, spoke.Item, TypedHub.DeliveryCall, "", target));
                }
            }

            return rows;
        }

        public static string RefreshLine(int day, int hour, StoreLink link, int before, string evidence)
        {
            return "route.refreshed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " hour=" + hour.ToString(CultureInfo.InvariantCulture)
                + " store=" + link.Store
                + " warehouse=" + link.Warehouse
                + " item=" + link.Item
                + " from=" + before.ToString(CultureInfo.InvariantCulture)
                + " target=" + link.Target.ToString(CultureInfo.InvariantCulture)
                + (evidence ?? "");
        }

        public static IReadOnlyList<StoreLink> Rank(
            IReadOnlyList<StoreLink>? links,
            IReadOnlyList<StoreProfit>? profits)
        {
            var rows = new List<StoreLink>();
            if (links != null)
            {
                foreach (var link in links)
                {
                    if (link != null)
                    {
                        rows.Add(link);
                    }
                }
            }

            var indexed = new List<(StoreLink Link, int Index)>();
            for (var index = 0; index < rows.Count; index++)
            {
                indexed.Add((rows[index], index));
            }

            indexed.Sort((left, right) =>
            {
                var byProfit = ProfitOf(profits, right.Link.Store).CompareTo(ProfitOf(profits, left.Link.Store));
                if (byProfit != 0)
                {
                    return byProfit;
                }

                return left.Index.CompareTo(right.Index);
            });

            var ranked = new List<StoreLink>();
            foreach (var row in indexed)
            {
                ranked.Add(row.Link);
            }

            return ranked;
        }

        public static IReadOnlyList<DeliveryStop> Apply(
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<StoreLink>? links)
        {
            var routes = stops ?? Array.Empty<DeliveryStop>();
            var actions = links ?? Array.Empty<StoreLink>();
            var dropping = new HashSet<string>();
            foreach (var link in actions)
            {
                if (link != null && link.Drop.Length > 0)
                {
                    dropping.Add(Key(link.Store, link.Item));
                }
            }

            var next = new List<DeliveryStop>();
            foreach (var stop in routes)
            {
                if (stop == null)
                {
                    continue;
                }

                if (stop.Day != null && dropping.Contains(Key(stop.Destination, stop.Item)))
                {
                    continue;
                }

                next.Add(stop);
            }

            foreach (var link in actions)
            {
                if (link == null || link.Add.Length == 0 || link.Warehouse.Length == 0)
                {
                    continue;
                }

                if (!Planned(next, link))
                {
                    next.Add(new DeliveryStop(link.Warehouse, link.Store, link.Item, null, ""));
                }
            }

            return next;
        }

        public static IReadOnlyList<DeliveryStop> Relocate(
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<StoreLink>? links)
        {
            var next = new List<DeliveryStop>(Apply(stops, links));
            var actions = links ?? Array.Empty<StoreLink>();
            foreach (var link in actions)
            {
                if (link == null || link.Store.Length == 0 || link.Item.Length == 0 || link.Warehouse.Length == 0)
                {
                    continue;
                }

                for (var index = next.Count - 1; index >= 0; index--)
                {
                    var stop = next[index];
                    if (stop == null || stop.Day != null)
                    {
                        continue;
                    }

                    if (stop.Destination == link.Store
                        && stop.Item == link.Item
                        && stop.Warehouse != link.Warehouse)
                    {
                        next.RemoveAt(index);
                    }
                }
            }

            return next;
        }

        public static string Line(int day, StoreLink link)
        {
            return "store.connected version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " store=" + link.Store
                + " warehouse=" + link.Warehouse
                + " item=" + link.Item
                + " add=" + link.Add
                + " drop=" + link.Drop
                + " target=" + link.Target.ToString(CultureInfo.InvariantCulture);
        }

        public static string SuppliedLine(int day, string warehouse, int stores)
        {
            return "warehouse.supplied version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " stores=" + stores.ToString(CultureInfo.InvariantCulture)
                + " call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination";
        }

        private static int Daily(string store, string item, IReadOnlyList<DailyUnits> days)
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

        private static int OnHand(IReadOnlyList<WarehouseHold> holds, string warehouse, string item)
        {
            var amount = 0;
            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != item)
                {
                    continue;
                }

                if (hold.Warehouse == warehouse
                    || (hold.Street.Length > 0
                        && warehouse == hold.Street + " " + hold.Number.ToString(CultureInfo.InvariantCulture)))
                {
                    amount += hold.Amount;
                }
            }

            return amount;
        }

        private static int Fridge(IReadOnlyList<StoreFridge>? fridges, string store, string item)
        {
            if (fridges == null)
            {
                return -1;
            }

            foreach (var row in fridges)
            {
                if (row != null && row.Store == store && row.Item == item)
                {
                    return row.OnHand;
                }
            }

            return -1;
        }

        private static decimal ProfitOf(IReadOnlyList<StoreProfit>? profits, string store)
        {
            if (profits == null)
            {
                return 0m;
            }

            foreach (var row in profits)
            {
                if (row != null && row.Store == store)
                {
                    return row.Profit;
                }
            }

            return 0m;
        }

        private static bool Dated(IReadOnlyList<DeliveryStop> stops, string store, string item)
        {
            foreach (var stop in stops)
            {
                if (stop != null && stop.Day != null && stop.Destination == store && stop.Item == item)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Planned(List<DeliveryStop> stops, StoreLink link)
        {
            foreach (var stop in stops)
            {
                if (stop.Day == null
                    && stop.Warehouse == link.Warehouse
                    && stop.Destination == link.Store
                    && stop.Item == link.Item)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Key(string store, string item)
        {
            return store + "\n" + item;
        }
    }

    public sealed class ConnectWatch
    {
        private object? _seen;
        private readonly HashSet<string> _logged = new HashSet<string>();
        private bool _supplied;

        public bool Supplied
        {
            get { return _supplied; }
        }

        public IReadOnlyList<string> Tick(
            string localAppData,
            object? save,
            int day,
            ApiNote? api,
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<StoreProfit>? profits = null,
            IReadOnlyList<StoreLink>? ready = null)
        {
            if (save == null)
            {
                return Array.Empty<string>();
            }

            if (!ReferenceEquals(_seen, save))
            {
                _seen = save;
                _logged.Clear();
                _supplied = false;
            }

            var links = ready ?? StoreConnect.Connect(api, stops, holds, needs, sales, profits);
            if (links.Count > 0)
            {
                RouteDump.WriteRoutes(localAppData, StoreConnect.Apply(stops, links));
            }

            var lines = new List<string>();
            var stores = new HashSet<string>();
            var warehouse = "";
            foreach (var link in links)
            {
                var key = link.Store + "\n" + link.Item + "\n" + link.Drop;
                if (!_logged.Add(key))
                {
                    continue;
                }

                lines.Add(StoreConnect.Line(day, link));
                if (link.Drop.Length == 0)
                {
                    continue;
                }

                stores.Add(link.Store);
                if (warehouse.Length == 0)
                {
                    warehouse = link.Warehouse;
                }
            }

            if (!_supplied && stores.Count > 0)
            {
                _supplied = true;
                lines.Add(StoreConnect.SuppliedLine(day, warehouse, stores.Count));
            }

            if (lines.Count == 0)
            {
                return lines;
            }

            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, string.Join(Environment.NewLine, lines) + Environment.NewLine);
            return lines;
        }
    }
}
