using System;
using System.Collections.Generic;
using System.Globalization;
using BigAmbitions.Items;
using Buildings;
using Buildings.Office.Headquarters;
using Entities;
using Streets;

namespace ChaoticCEO
{
    // Story 10.5f.4. Live destination writes for ConnectStores. AddDestination on the plan screen
    // only appends an empty row; this bridge writes deliveryTargetAddress and stockTargets the way
    // the destination UI does after that append, then drops a wholesaler item with DeliveryContract.Remove.
    public static partial class ConnectBridge
    {
        public static IReadOnlyList<StoreProfit> Profits(GameInstance? current)
        {
            var rows = new List<StoreProfit>();
            if (current?.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0)
                {
                    continue;
                }

                rows.Add(new StoreProfit(Place(building), LastProfit(building)));
            }

            return rows;
        }

        public static void Live(
            string? localAppData,
            GameInstance current,
            IReadOnlyList<StoreLink>? links)
        {
            if (current == null || string.IsNullOrEmpty(localAppData) || links == null || links.Count == 0)
            {
                return;
            }

            if (!StoreConnect.WritesLive || !WarehouseBound(current))
            {
                return;
            }

            Begin(current, "Live");
            try
            {
                foreach (var link in links)
                {
                    if (link == null || link.Add.Length == 0 || link.Warehouse.Length == 0)
                    {
                        continue;
                    }

                    Apply(current, link, EdgeDiff.Memory.Gate(link.Store, link.Item));
                }

                PruneForeignFeeds(current);
                RankPlans(current);
                SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.Live.1", "");
            }
            finally
            {
                End(localAppData);
            }
        }

        // Doctrine 04 Rule 3: rewrite targets on spokes that stay where they are.
        public static void Refresh(
            string localAppData,
            GameInstance current,
            IReadOnlyList<GoodsNeed> needs,
            IReadOnlyList<DailyUnits> sales,
            IReadOnlyList<StoreLink>? moving)
        {
            if (current?.logisticsManagerPlans == null || !StoreConnect.WritesLive || !WarehouseBound(current))
            {
                return;
            }

            try
            {
                var spokes = new List<StoreLink>();
                var before = new Dictionary<string, int>();
                foreach (var plan in current.logisticsManagerPlans)
                {
                    if (plan?.destinations == null
                        || plan.isFactory
                        || plan.targetAddress == null
                        || string.IsNullOrEmpty(plan.assignedEmployeeId))
                    {
                        continue;
                    }

                    var home = FindWarehouse(current, plan.targetAddress);
                    if (home == null)
                    {
                        continue;
                    }

                    var key = Restock.DumpWarehouse(home.businessTypeName, home.BusinessName, home.StreetName, home.StreetNumber);
                    foreach (var destination in plan.destinations)
                    {
                        if (destination?.deliveryTargetAddress == null || destination.stockTargets == null)
                        {
                            continue;
                        }

                        var store = Place(destination.deliveryTargetAddress);
                        foreach (var row in destination.stockTargets)
                        {
                            if (row != null && !string.IsNullOrEmpty(row.itemName))
                            {
                                spokes.Add(new StoreLink(store, key, row.itemName, "", "", row.targetAmount));
                                before[store + "\n" + row.itemName] = row.targetAmount;
                            }
                        }
                    }
                }

                var refreshed = StoreConnect.Refresh(spokes, needs, sales, moving);
                if (refreshed.Count == 0)
                {
                    return;
                }

                var path = LoadLog.CeoLogPath(localAppData);
                Begin(current, "Refresh");
                foreach (var link in refreshed)
                {
                    var evidence = DemandProjection.Evidence(sales, link.Store, link.Item);
                    Apply(current, link, " reason=refresh" + evidence);
                    var line = StoreConnect.RefreshLine(
                        current.Day,
                        current.Hour,
                        link,
                        before[link.Store + "\n" + link.Item],
                        evidence);
                    LoadLog.AppendRaw(path, line + Environment.NewLine);
                }

                RankPlans(current);
                SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.Refresh.1", "");
            }
            finally
            {
                End(localAppData);
            }
        }

        public static IReadOnlyList<StoreLink> DropFeeds(
            GameInstance current,
            IReadOnlyList<StoreLink>? drops,
            string? localAppData = null)
        {
            var removed = new List<StoreLink>();
            if (current == null || drops == null || drops.Count == 0)
            {
                return removed;
            }

            if (!StoreConnect.WritesLive || !WarehouseBound(current))
            {
                return removed;
            }

            Begin(current, "DropFeeds");
            try
            {
                foreach (var drop in drops)
                {
                    if (drop == null || drop.Store.Length == 0 || drop.Warehouse.Length == 0 || drop.Item.Length == 0)
                    {
                        continue;
                    }

                    var before = Edges(current, drop.Store, drop.Item);
                    if (DropFeed(current, drop))
                    {
                        removed.Add(drop);
                    }

                    Diff(EdgeDiff.DropFeed, before, Edges(current, drop.Store, drop.Item), EdgeDiff.Memory.Gate(drop.Store, drop.Item));
                }

                PruneForeignFeeds(current);
                SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.DropFeeds.1", "");
            }
            finally
            {
                End(localAppData);
            }

            return removed;
        }

        private static bool DropFeed(GameInstance current, StoreLink drop)
        {
            var plan = PlanFor(current, drop.Warehouse);
            if (plan == null)
            {
                return false;
            }

            Split(drop.Store, out var street, out var number);
            if (street.Length == 0 || number <= 0)
            {
                return false;
            }

            MoveFromOtherPlans(current, plan, street, number, drop.Item);
            var destination = Destination(plan, street, number);
            if (destination?.stockTargets == null)
            {
                return false;
            }

            var had = false;
            foreach (var row in destination.stockTargets)
            {
                if (row != null && row.itemName == drop.Item)
                {
                    had = true;
                    break;
                }
            }

            if (!had)
            {
                return false;
            }

            DropPlanItem(destination, drop.Item);
            if (destination.stockTargets.Count == 0)
            {
                plan.destinations?.Remove(destination);
            }

            return true;
        }

        private static void Apply(GameInstance current, StoreLink link, string gate)
        {
            var before = Edges(current, link.Store, link.Item);
            var blocked = WriteRoute(current, link, out var plan);
            if (blocked.Length > 0)
            {
                var changed = Diff(EdgeDiff.Apply, before, Edges(current, link.Store, link.Item), blocked);
                if (changed == 0 && Batch != null)
                {
                    Batch.Blocked(
                        plan == null ? link.Warehouse : Place(plan.targetAddress),
                        link.Store,
                        link.Item,
                        KindTo(link.Store),
                        link.Target,
                        blocked);
                }

                return;
            }

            Diff(EdgeDiff.Apply, before, Edges(current, link.Store, link.Item), gate);
            if (link.Drop.Length > 0)
            {
                Split(link.Store, out var street, out var number);
                DropItem(current, street, number, link.Item, "");
            }
        }

        // Returns the gate that refused the write, or empty when the route was written.
        private static string WriteRoute(GameInstance current, StoreLink link, out LogisticsManagerPlan? plan)
        {
            plan = PlanFor(current, link.Warehouse);
            if (plan == null)
            {
                return " reason=no_plan";
            }

            Split(link.Store, out var street, out var number);
            if (street.Length == 0 || number <= 0)
            {
                return " reason=bad_address";
            }

            if (!StoreConnect.RouteReady(plan.MaxDestinations))
            {
                return EdgeGate.Cap(plan.destinations == null ? 0 : plan.destinations.Count, plan.MaxDestinations);
            }

            MoveFromOtherPlans(current, plan, street, number, link.Item);
            var destination = Destination(plan, street, number);
            if (destination == null)
            {
                if (plan.destinations == null)
                {
                    plan.destinations = new List<LogisticsManagerPlanDestination>();
                }

                if (plan.destinations.Count >= plan.MaxDestinations)
                {
                    return EdgeGate.Cap(plan.destinations.Count, plan.MaxDestinations);
                }

                destination = new LogisticsManagerPlanDestination
                {
                    isUiCollapsed = false,
                    deliveryTargetAddress = new Address(street, number),
                    stockTargets = new List<ItemAmountTarget>(),
                };
                plan.destinations.Add(destination);
            }

            WriteTarget(destination, link.Item, link.Target);
            return "";
        }

        private static void WriteTarget(LogisticsManagerPlanDestination destination, string item, int target)
        {
            if (destination.stockTargets == null)
            {
                destination.stockTargets = new List<ItemAmountTarget>();
            }

            var amount = target > 0 ? target : 1;
            foreach (var row in destination.stockTargets)
            {
                if (row != null && row.itemName == item)
                {
                    row.targetAmount = amount;
                    return;
                }
            }

            destination.stockTargets.Add(new ItemAmountTarget(item, amount));
        }

        public static void DropStoreItem(
            GameInstance current,
            string street,
            int number,
            string item,
            string? localAppData = null,
            string phase = "restock",
            string gate = "")
        {
            Begin(current, "DropStoreItem", phase);
            try
            {
                DropItem(current, street, number, item, gate);
            }
            finally
            {
                End(localAppData);
            }
        }

        private static void DropItem(GameInstance current, string street, int number, string item, string gate)
        {
            if (current.DeliveryContracts == null)
            {
                return;
            }

            var before = ContractEdges(current, street, number, item);
            RemoveContractItem(current, street, number, item);
            Diff(EdgeDiff.DropItem, before, ContractEdges(current, street, number, item), gate);
        }

        private static void RemoveContractItem(GameInstance current, string street, int number, string item)
        {
            var finished = new List<DeliveryContract>();
            foreach (var contract in current.DeliveryContracts)
            {
                if (contract == null
                    || contract.items == null
                    || contract.businessAddress == null
                    || contract.businessAddress.streetName != street
                    || contract.businessAddress.streetNumber != number
                    || !DeliveryHelper.CanModifyContract(contract.nextDeliveryDay))
                {
                    continue;
                }

                var leaving = new List<DeliveryContractItem>();
                foreach (var row in contract.items)
                {
                    if (row != null && row.itemName == item)
                    {
                        leaving.Add(row);
                    }
                }

                foreach (var row in leaving)
                {
                    contract.items.Remove(row);
                }

                if (contract.items.Count == 0)
                {
                    finished.Add(contract);
                }
            }

            foreach (var contract in finished)
            {
                contract.Remove();
            }
        }

        private static void PruneForeignFeeds(GameInstance current)
        {
            if (current.logisticsManagerPlans == null)
            {
                return;
            }

            var before = Edges(current, null, null);
            PruneFeeds(current);
            Diff(EdgeDiff.PruneForeignFeeds, before, Edges(current, null, null), "");
        }

        private static void PruneFeeds(GameInstance current)
        {
            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan?.destinations == null)
                {
                    continue;
                }

                for (var index = plan.destinations.Count - 1; index >= 0; index--)
                {
                    var destination = plan.destinations[index];
                    if (destination?.deliveryTargetAddress == null)
                    {
                        continue;
                    }

                    var building = FindWarehouse(current, destination.deliveryTargetAddress);
                    if (building == null)
                    {
                        continue;
                    }

                    var type = TypedHub.TypeFromHubName(building.BusinessName);
                    if (type.Length == 0 || destination.stockTargets == null)
                    {
                        continue;
                    }

                    for (var row = destination.stockTargets.Count - 1; row >= 0; row--)
                    {
                        var target = destination.stockTargets[row];
                        if (target == null || TypedHub.ShouldFeed(type, target.itemName))
                        {
                            continue;
                        }

                        destination.stockTargets.RemoveAt(row);
                    }

                    if (destination.stockTargets.Count == 0)
                    {
                        plan.destinations.RemoveAt(index);
                    }
                }
            }
        }

        public static void SettleAfterDrop(GameInstance current, string? localAppData = null)
        {
            if (current == null)
            {
                return;
            }

            Begin(current, "SettleAfterDrop");
            try
            {
                RankPlans(current);
            }
            finally
            {
                End(localAppData);
            }

            SaveGameManager.MarkChange();
        }

        private static void RankPlans(GameInstance current)
        {
            if (current.logisticsManagerPlans == null)
            {
                return;
            }

            var before = Edges(current, null, null);
            SortPlans(current);
            Diff(EdgeDiff.RankPlans, before, Edges(current, null, null), "");
        }

        private static void SortPlans(GameInstance current)
        {
            var profits = Profits(current);
            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan?.destinations == null || plan.destinations.Count < 2)
                {
                    continue;
                }

                plan.destinations.Sort((left, right) =>
                {
                    var leftStore = left?.deliveryTargetAddress == null
                        ? ""
                        : Place(left.deliveryTargetAddress);
                    var rightStore = right?.deliveryTargetAddress == null
                        ? ""
                        : Place(right.deliveryTargetAddress);
                    return ProfitOf(profits, rightStore).CompareTo(ProfitOf(profits, leftStore));
                });
            }
        }

        private static void MoveFromOtherPlans(
            GameInstance current,
            LogisticsManagerPlan home,
            string street,
            int number,
            string item)
        {
            if (current.logisticsManagerPlans == null)
            {
                return;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || plan.isFactory || ReferenceEquals(plan, home) || plan.destinations == null)
                {
                    continue;
                }

                for (var index = plan.destinations.Count - 1; index >= 0; index--)
                {
                    var destination = plan.destinations[index];
                    if (destination?.deliveryTargetAddress == null)
                    {
                        continue;
                    }

                    if (destination.deliveryTargetAddress.streetName != street
                        || destination.deliveryTargetAddress.streetNumber != number)
                    {
                        continue;
                    }

                    DropPlanItem(destination, item);
                    if (destination.stockTargets == null || destination.stockTargets.Count == 0)
                    {
                        plan.destinations.RemoveAt(index);
                    }
                }
            }
        }

        private static void DropPlanItem(LogisticsManagerPlanDestination destination, string item)
        {
            if (destination.stockTargets == null || string.IsNullOrEmpty(item))
            {
                return;
            }

            for (var index = destination.stockTargets.Count - 1; index >= 0; index--)
            {
                var row = destination.stockTargets[index];
                if (row != null && row.itemName == item)
                {
                    destination.stockTargets.RemoveAt(index);
                }
            }
        }

        private static LogisticsManagerPlanDestination? Destination(
            LogisticsManagerPlan plan,
            string street,
            int number)
        {
            if (plan.destinations == null)
            {
                return null;
            }

            foreach (var destination in plan.destinations)
            {
                if (destination?.deliveryTargetAddress == null)
                {
                    continue;
                }

                if (destination.deliveryTargetAddress.streetName == street
                    && destination.deliveryTargetAddress.streetNumber == number)
                {
                    return destination;
                }
            }

            return null;
        }

        private static LogisticsManagerPlan? PlanFor(GameInstance current, string warehouse)
        {
            if (current.logisticsManagerPlans == null || current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null
                    || plan.isFactory
                    || plan.targetAddress == null
                    || string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    continue;
                }

                var building = FindWarehouse(current, plan.targetAddress);
                if (building == null)
                {
                    continue;
                }

                var key = Restock.DumpWarehouse(
                    building.businessTypeName,
                    building.BusinessName,
                    building.StreetName,
                    building.StreetNumber);
                if (key == warehouse || Place(building) == warehouse)
                {
                    return plan;
                }
            }

            return null;
        }

        private static BuildingRegistration? FindWarehouse(GameInstance current, Address address)
        {
            if (current.BuildingRegistrations == null || address == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || building.StreetName != address.streetName
                    || building.StreetNumber != address.streetNumber)
                {
                    continue;
                }

                return building;
            }

            return null;
        }

        private static bool WarehouseBound(GameInstance current)
        {
            if (current.logisticsManagerPlans == null)
            {
                return false;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || plan.isFactory || plan.targetAddress == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(plan.assignedEmployeeId)
                    && !string.IsNullOrEmpty(plan.targetAddress.streetName)
                    && plan.targetAddress.streetNumber > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static decimal LastProfit(BuildingRegistration building)
        {
            if (building.orderHistory == null)
            {
                return 0m;
            }

            OrderHistoryEntry? latest = null;
            foreach (var entry in building.orderHistory)
            {
                if (entry == null)
                {
                    continue;
                }

                if (latest == null || entry.dayNumber > latest.dayNumber)
                {
                    latest = entry;
                }
            }

            if (latest?.itemSales == null)
            {
                return 0m;
            }

            decimal profit = 0m;
            foreach (var sale in latest.itemSales)
            {
                if (sale == null)
                {
                    continue;
                }

                profit += (decimal)(sale.totalPrice - sale.totalWholesalePrice);
            }

            return profit;
        }

        private static decimal ProfitOf(IReadOnlyList<StoreProfit> profits, string store)
        {
            foreach (var row in profits)
            {
                if (row != null && row.Store == store)
                {
                    return row.Profit;
                }
            }

            return 0m;
        }

        private static string Place(BuildingRegistration building)
        {
            return (building.StreetName ?? "") + " " + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static string Place(Address address)
        {
            return (address.streetName ?? "") + " " + address.streetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static void Split(string destination, out string street, out int number)
        {
            street = destination ?? "";
            number = 0;
            var split = street.LastIndexOf(' ');
            if (split <= 0)
            {
                return;
            }

            if (!int.TryParse(
                    street.Substring(split + 1),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var parsed)
                || parsed <= 0)
            {
                return;
            }

            number = parsed;
            street = street.Substring(0, split);
        }
    }
}
