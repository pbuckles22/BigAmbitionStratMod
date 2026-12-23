using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BigAmbitions.Items;
using BigAmbitions.Tags;
using Buildings;
using Entities;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class RestockBridge
    {
        private static readonly Dictionary<string, int> LastOnHand = new Dictionary<string, int>();
        private static readonly HashSet<string> OrderedOnce = new HashSet<string>();
        private static readonly HashSet<string> DeliveredOnce = new HashSet<string>();

        public static decimal PendingDue(GameInstance? current)
        {
            if (current?.importPartnerships == null)
            {
                return 0m;
            }

            var total = 0m;
            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || !partnership.isActive)
                {
                    continue;
                }

                total += Money.DueWithin48Hours(
                    current.Day,
                    partnership.nextDeliveryDay,
                    (decimal)partnership.NextDeliveryTotal);
            }

            return total;
        }

        public static void Live(
            string? localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel>? levels)
        {
            if (current == null || string.IsNullOrEmpty(localAppData) || levels == null)
            {
                return;
            }

            try
            {
                if (!PurchasingStaffBridge.ImporterBound(current) || !WarehouseBound(current))
                {
                    return;
                }

                NoteDeliveries(localAppData, current, levels);
                var orders = Restock.Order(GameApi.Live(), levels);
                if (orders.Count == 0)
                {
                    RefreshActive(current, levels);
                    return;
                }

                var cash = (decimal)current.Money;
                foreach (var order in orders)
                {
                    if (order == null)
                    {
                        continue;
                    }

                    Place(localAppData, current, order, DailyOf(levels, order.Warehouse), cash);
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RestockBridge.Live.1", "");
            }
        }

        private static void Place(
            string localAppData,
            GameInstance current,
            RestockOrder order,
            int daily,
            decimal cash)
        {
            var warehouse = FindWarehouse(current, order.Warehouse);
            if (warehouse == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "warehouse"));
                return;
            }

            var partnership = FindPartnership(current, order.Family);
            if (partnership == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "importer"));
                return;
            }

            if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive)
            {
                return;
            }

            partnership.AddMissingImportProducts();
            var product = PickProduct(partnership, order.Family);
            if (product == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "sku"));
                return;
            }

            var previousAmount = product.amount;
            var previousWarehouse = product.assignedWarehouse;
            var previousTarget = partnership.isTarget;
            var previousRepeat = partnership.isRepeatingOrder;
            var cover = Restock.Cover(daily);
            if (cover <= 0)
            {
                cover = order.Amount;
            }

            product.amount = cover;
            product.assignedWarehouse = warehouse.Address;
            partnership.isTarget = true;
            partnership.isRepeatingOrder = true;

            var invoice = (decimal)partnership.NextDeliveryTotal;
            var boxSize = BoxSize(product.itemName);
            var needed = Restock.PalletsNeeded(order.Amount, boxSize);
            var free = FreePallets(warehouse);
            var gate = Restock.MondayLock(cash, invoice, free, needed);
            if (!Restock.CanStart(gate))
            {
                product.amount = previousAmount;
                product.assignedWarehouse = previousWarehouse;
                partnership.isTarget = previousTarget;
                partnership.isRepeatingOrder = previousRepeat;
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, gate.Reason));
                return;
            }

            // PurchasingAgentPlanUI.StartOrder writes isActive and nextDeliveryDay
            // (.decompiled/.../PurchasingAgentPlanUI.cs:235-256).
            partnership.isActive = true;
            partnership.nextDeliveryDay = DeliveryHelper.GetNextDeliveryDay();
            SaveGameManager.MarkChange();
            LastOnHand[order.Warehouse] = FamilyOnHand(warehouse, order.Family);
            if (OrderedOnce.Add(order.Warehouse + "\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
            {
                Record(localAppData, Restock.Line(current.Day, order));
            }
        }

        private static void RefreshActive(GameInstance current, IReadOnlyList<WarehouseLevel> levels)
        {
            foreach (var level in levels)
            {
                if (level == null || level.Family.Length == 0)
                {
                    continue;
                }

                var warehouse = FindWarehouse(current, level.Warehouse);
                var partnership = FindPartnership(current, level.Family);
                if (warehouse == null || partnership == null || !partnership.isActive)
                {
                    continue;
                }

                if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay))
                {
                    continue;
                }

                partnership.AddMissingImportProducts();
                var product = PickProduct(partnership, level.Family);
                if (product == null)
                {
                    continue;
                }

                product.amount = Restock.Cover(level.Daily);
                product.assignedWarehouse = warehouse.Address;
                partnership.isTarget = true;
                partnership.isRepeatingOrder = true;
                SaveGameManager.MarkChange();
            }
        }

        private static void NoteDeliveries(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel> levels)
        {
            foreach (var level in levels)
            {
                if (level == null || level.Warehouse.Length == 0)
                {
                    continue;
                }

                var warehouse = FindWarehouse(current, level.Warehouse);
                if (warehouse == null)
                {
                    continue;
                }

                var onHand = FamilyOnHand(warehouse, level.Family);
                if (LastOnHand.TryGetValue(level.Warehouse, out var before)
                    && Restock.Delivered(before, onHand, onHand - before)
                    && DeliveredOnce.Add(level.Warehouse + "\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
                {
                    Record(localAppData, Restock.DeliveredLine(current.Day, level.Warehouse, onHand - before));
                }

                LastOnHand[level.Warehouse] = onHand;
            }
        }

        private static int DailyOf(IReadOnlyList<WarehouseLevel> levels, string warehouse)
        {
            foreach (var level in levels)
            {
                if (level != null && level.Warehouse == warehouse)
                {
                    return level.Daily;
                }
            }

            return 0;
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

        private static BuildingRegistration? FindWarehouse(GameInstance current, string name)
        {
            if (current.BuildingRegistrations == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != BusinessTypes.Warehouse)
                {
                    continue;
                }

                if (registration.BusinessName == name
                    || Place(registration) == name)
                {
                    return registration;
                }
            }

            return null;
        }

        private static ImportPartnership? FindPartnership(GameInstance current, string family)
        {
            if (current.importPartnerships == null)
            {
                return null;
            }

            ImportPartnership? fallback = null;
            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || string.IsNullOrEmpty(partnership.employeeInstanceId))
                {
                    continue;
                }

                partnership.AddMissingImportProducts();
                if (PickProduct(partnership, family) != null)
                {
                    return partnership;
                }

                if (fallback == null)
                {
                    fallback = partnership;
                }
            }

            return fallback;
        }

        private static ImportProduct? PickProduct(ImportPartnership partnership, string family)
        {
            if (partnership.products == null)
            {
                return null;
            }

            foreach (var product in partnership.products)
            {
                if (product == null || string.IsNullOrEmpty(product.itemName))
                {
                    continue;
                }

                if (Advisor.CargoFamily(product.itemName) == family)
                {
                    return product;
                }
            }

            return null;
        }

        private static int FamilyOnHand(BuildingRegistration warehouse, string family)
        {
            var total = 0;
            if (warehouse.itemInstances == null)
            {
                return 0;
            }

            var seen = new HashSet<string>();
            foreach (var item in warehouse.itemInstances.Values)
            {
                if (item?.cargoInstances == null)
                {
                    continue;
                }

                foreach (var cargo in item.cargoInstances)
                {
                    if (cargo == null || string.IsNullOrEmpty(cargo.itemName) || !seen.Add(cargo.itemName))
                    {
                        continue;
                    }

                    if (family.Length == 0 || Advisor.CargoFamily(cargo.itemName) == family)
                    {
                        total += BuildingHelper.CountResourcesInPallets(warehouse.Address, cargo.itemName);
                    }
                }
            }

            return total;
        }

        private static int FreePallets(BuildingRegistration warehouse)
        {
            var free = 0;
            if (warehouse.itemInstances == null)
            {
                return 0;
            }

            foreach (var item in warehouse.itemInstances.Values)
            {
                if (item?.ItemCached == null || !item.ItemCached.HasTag(TagRef.Itemtag.iswarehousestorage))
                {
                    continue;
                }

                var cap = item.ItemCached.cargoCapacity;
                var used = item.cargoInstances == null ? 0 : item.cargoInstances.Count;
                if (cap > used)
                {
                    free += cap - used;
                }
            }

            return free;
        }

        private static int BoxSize(string itemName)
        {
            try
            {
                var item = ItemsGetter.GetByName(itemName);
                if (item != null && item.boxSize > 0)
                {
                    return item.boxSize;
                }
            }
            catch (Exception)
            {
            }

            return Restock.PalletBoxes;
        }

        private static string Place(BuildingRegistration warehouse)
        {
            return (warehouse.StreetName ?? "") + " " + warehouse.StreetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static void Record(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + Environment.NewLine);
        }
    }
}
