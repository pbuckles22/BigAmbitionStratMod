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
        private static readonly HashSet<string> ContractOnce = new HashSet<string>();
        private static readonly HashSet<string> HeldContractOnce = new HashSet<string>();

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
            IReadOnlyList<WarehouseLevel>? levels,
            IReadOnlyList<DailyUnits>? sales = null,
            IReadOnlyList<GoodsNeed>? needs = null)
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
                StockTraceBridge.NoteImportSkus(localAppData, current);
                LogClothingContract(localAppData, current, levels, "restock");
                var orders = Restock.Order(GameApi.Live(), levels);
                if (orders.Count == 0)
                {
                    RefreshActive(localAppData, current, levels, sales, needs);
                    PlaceClothing(localAppData, current, levels, sales, needs);
                    PlaceJewelry(localAppData, current, levels, sales, needs);
                    return;
                }

                var cash = (decimal)current.Money;
                foreach (var order in orders)
                {
                    if (order == null)
                    {
                        continue;
                    }

                    Place(localAppData, current, order, DailyOf(levels, order.Warehouse), cash, sales, needs);
                }

                PlaceClothing(localAppData, current, levels, sales, needs);
                PlaceJewelry(localAppData, current, levels, sales, needs);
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
            decimal cash,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            var warehouse = FindWarehouse(current, order.Warehouse);
            if (warehouse == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "warehouse"));
                return;
            }

            var sold = Restock.StoreSkus(order.Family, sales);
            var partnership = FindPartnership(current, order.Family, sold);
            if (partnership == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "importer"));
                return;
            }

            if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive)
            {
                LogHeldContract(localAppData, current.Day, order.Warehouse);
                return;
            }

            partnership.AddMissingImportProducts();
            var previousTarget = partnership.isTarget;
            var previousRepeat = partnership.isRepeatingOrder;
            var snapshot = Snapshot(partnership);
            var assigned = AssignSold(partnership, warehouse, order.Family, sales, daily, order.Amount, needs);
            if (assigned.Count == 0)
            {
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, "sku"));
                return;
            }

            partnership.isTarget = true;
            partnership.isRepeatingOrder = true;

            var invoice = (decimal)partnership.NextDeliveryTotal;
            var needed = 0;
            foreach (var product in assigned)
            {
                needed += Restock.PalletsNeeded(product.amount, BoxSize(product.itemName));
            }

            var free = FreePallets(warehouse);
            var gate = Restock.MondayLock(cash, invoice, free, needed);
            if (!Restock.CanStart(gate))
            {
                Restore(partnership, snapshot);
                partnership.isTarget = previousTarget;
                partnership.isRepeatingOrder = previousRepeat;
                Record(localAppData, Restock.HeldLine(current.Day, order.Warehouse, gate.Reason));
                Record(localAppData, Restock.OrderedLine(current.Day, order.Warehouse, order.Family, 0, "held"));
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
                Record(localAppData, Restock.Line(current.Day, order) + DemandProjection.FamilyEvidence(sales, order.Family));
            }
        }

        private static void RefreshActive(
            string? localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel> levels,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            foreach (var level in levels)
            {
                if (level == null || level.Family.Length == 0)
                {
                    continue;
                }

                var warehouse = FindWarehouse(current, level.Warehouse);
                var sold = Restock.StoreSkus(level.Family, sales);
                var partnership = FindPartnership(current, level.Family, sold);
                if (warehouse == null || partnership == null || !partnership.isActive)
                {
                    continue;
                }

                if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay))
                {
                    continue;
                }

                partnership.AddMissingImportProducts();
                var assigned = AssignSold(
                    partnership,
                    warehouse,
                    level.Family,
                    sales,
                    level.Daily,
                    Restock.Cover(level.Daily),
                    needs);
                if (assigned.Count == 0)
                {
                    if (!string.IsNullOrEmpty(localAppData)
                        && OrderedOnce.Add(level.Warehouse + "\nzeroed\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
                    {
                        Record(
                            localAppData,
                            Restock.OrderedLine(current.Day, level.Warehouse, level.Family, 0, "zeroed"));
                    }

                    continue;
                }

                partnership.isTarget = true;
                partnership.isRepeatingOrder = true;
                SaveGameManager.MarkChange();
                if (!string.IsNullOrEmpty(localAppData)
                    && OrderedOnce.Add(level.Warehouse + "\nrefresh\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
                {
                    Record(
                        localAppData,
                        Restock.OrderedLine(
                            current.Day,
                            level.Warehouse,
                            level.Family,
                            Restock.Cover(level.Daily),
                            "refresh") + DemandProjection.FamilyEvidence(sales, level.Family));
                }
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

        private static void PlaceClothing(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel> levels,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            if (!Restock.NeedsClothing(needs) || levels == null)
            {
                return;
            }

            WarehouseLevel? home = null;
            foreach (var level in levels)
            {
                if (level != null && level.Warehouse.Length > 0)
                {
                    home = level;
                    break;
                }
            }

            if (home == null)
            {
                return;
            }

            var warehouse = FindWarehouse(current, home.Warehouse);
            var partnership = FindClothingPartnership(current);
            if (warehouse == null || partnership == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, "importer"));
                return;
            }

            if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive)
            {
                LogHeldContract(localAppData, current.Day, home.Warehouse);
                return;
            }

            partnership.AddMissingImportProducts();
            var previousTarget = partnership.isTarget;
            var previousRepeat = partnership.isRepeatingOrder;
            var snapshot = Snapshot(partnership);
            var assigned = AssignClothing(partnership, warehouse, sales, needs);
            if (assigned.Count == 0)
            {
                Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, "sku"));
                return;
            }

            partnership.isTarget = true;
            partnership.isRepeatingOrder = true;
            if (Restock.ShouldStartClothingDelivery(partnership.isActive))
            {
                var invoice = (decimal)partnership.NextDeliveryTotal;
                var needed = 0;
                foreach (var product in assigned)
                {
                    needed += Restock.PalletsNeeded(product.amount, BoxSize(product.itemName));
                }

                var cash = (decimal)current.Money;
                var gate = Restock.MondayLock(cash, invoice, FreePallets(warehouse), needed);
                if (!Restock.CanStart(gate))
                {
                    Restore(partnership, snapshot);
                    partnership.isTarget = previousTarget;
                    partnership.isRepeatingOrder = previousRepeat;
                    Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, gate.Reason));
                    return;
                }

                partnership.isActive = true;
                partnership.nextDeliveryDay = DeliveryHelper.GetNextDeliveryDay();
            }

            SaveGameManager.MarkChange();
            if (OrderedOnce.Add(home.Warehouse + "\nclothing\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
            {
                var amount = 0;
                foreach (var product in assigned)
                {
                    amount += product.amount;
                }

                Record(
                    localAppData,
                    Restock.Line(
                        current.Day,
                        new RestockOrder(
                            home.Warehouse,
                            "durables",
                            amount,
                            GameApi.Live().Call("purchasing plan"),
                            GameApi.Live().Call("importer order")))
                        + DemandProjection.FamilyEvidence(sales, "durables"));
            }
        }

        private static ImportPartnership? FindClothingPartnership(GameInstance current)
        {
            if (current.importPartnerships == null)
            {
                return null;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || string.IsNullOrEmpty(partnership.employeeInstanceId))
                {
                    continue;
                }

                partnership.AddMissingImportProducts();
                if (Restock.SellsCheapGarment(Catalog(partnership)))
                {
                    return partnership;
                }
            }

            return null;
        }

        private static void PlaceJewelry(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel> levels,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            if (!Restock.NeedsJewelry(needs) || levels == null)
            {
                return;
            }

            WarehouseLevel? home = null;
            foreach (var level in levels)
            {
                if (level != null && level.Warehouse.Length > 0)
                {
                    home = level;
                    break;
                }
            }

            if (home == null)
            {
                return;
            }

            var warehouse = FindWarehouse(current, home.Warehouse);
            var partnership = FindJewelryPartnership(current);
            if (warehouse == null || partnership == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, "importer"));
                return;
            }

            if (!DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive)
            {
                LogHeldContract(localAppData, current.Day, home.Warehouse);
                return;
            }

            partnership.AddMissingImportProducts();
            var previousTarget = partnership.isTarget;
            var previousRepeat = partnership.isRepeatingOrder;
            var snapshot = Snapshot(partnership);
            var assigned = AssignJewelry(partnership, warehouse, sales, needs);
            if (assigned.Count == 0)
            {
                Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, "sku"));
                return;
            }

            partnership.isTarget = true;
            partnership.isRepeatingOrder = true;
            if (Restock.ShouldStartClothingDelivery(partnership.isActive))
            {
                var invoice = (decimal)partnership.NextDeliveryTotal;
                var needed = 0;
                foreach (var product in assigned)
                {
                    needed += Restock.PalletsNeeded(product.amount, BoxSize(product.itemName));
                }

                var cash = (decimal)current.Money;
                var gate = Restock.MondayLock(cash, invoice, FreePallets(warehouse), needed);
                if (!Restock.CanStart(gate))
                {
                    Restore(partnership, snapshot);
                    partnership.isTarget = previousTarget;
                    partnership.isRepeatingOrder = previousRepeat;
                    Record(localAppData, Restock.HeldLine(current.Day, home.Warehouse, gate.Reason));
                    return;
                }

                partnership.isActive = true;
                partnership.nextDeliveryDay = DeliveryHelper.GetNextDeliveryDay();
            }

            SaveGameManager.MarkChange();
            if (OrderedOnce.Add(home.Warehouse + "\njewelry\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
            {
                var amount = 0;
                foreach (var product in assigned)
                {
                    amount += product.amount;
                }

                Record(
                    localAppData,
                    Restock.Line(
                        current.Day,
                        new RestockOrder(
                            home.Warehouse,
                            "durables",
                            amount,
                            GameApi.Live().Call("purchasing plan"),
                            GameApi.Live().Call("importer order")))
                        + DemandProjection.FamilyEvidence(sales, "durables"));
            }
        }

        private static ImportPartnership? FindJewelryPartnership(GameInstance current)
        {
            if (current.importPartnerships == null)
            {
                return null;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || string.IsNullOrEmpty(partnership.employeeInstanceId))
                {
                    continue;
                }

                partnership.AddMissingImportProducts();
                if (Restock.SellsCheapJewelry(Catalog(partnership)))
                {
                    return partnership;
                }
            }

            return null;
        }

        private static List<ImportProduct> AssignJewelry(
            ImportPartnership partnership,
            BuildingRegistration warehouse,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            var assigned = new List<ImportProduct>();
            var picked = Restock.JewelryOnCatalog(Catalog(partnership), needs);
            if (picked.Count == 0 || partnership.products == null)
            {
                return assigned;
            }

            foreach (var product in partnership.products)
            {
                if (product == null || string.IsNullOrEmpty(product.itemName))
                {
                    continue;
                }

                var wanted = false;
                foreach (var item in picked)
                {
                    if (item == product.itemName)
                    {
                        wanted = true;
                        break;
                    }
                }

                if (!wanted)
                {
                    continue;
                }

                var skuDaily = Restock.SkuDaily(product.itemName, sales);
                var cover = Restock.OpeningCover(product.itemName, skuDaily);
                product.amount = cover > 0 ? cover : Restock.Cover(Wholesaler.OpeningDailyGuess);
                product.assignedWarehouse = warehouse.Address;
                assigned.Add(product);
            }

            return assigned;
        }

        private static List<ImportProduct> AssignClothing(
            ImportPartnership partnership,
            BuildingRegistration warehouse,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<GoodsNeed>? needs)
        {
            var assigned = new List<ImportProduct>();
            var picked = Restock.ClothingOnCatalog(Catalog(partnership), needs);
            if (picked.Count == 0 || partnership.products == null)
            {
                return assigned;
            }

            foreach (var product in partnership.products)
            {
                if (product == null || string.IsNullOrEmpty(product.itemName))
                {
                    continue;
                }

                var wanted = false;
                foreach (var item in picked)
                {
                    if (item == product.itemName)
                    {
                        wanted = true;
                        break;
                    }
                }

                if (!wanted)
                {
                    continue;
                }

                var skuDaily = Restock.ClothingOrderDaily(product.itemName, sales);
                var cover = Restock.OpeningCover(product.itemName, skuDaily);
                product.amount = cover > 0 ? cover : Restock.Cover(Wholesaler.OpeningDailyGuess);
                product.assignedWarehouse = warehouse.Address;
                assigned.Add(product);
            }

            return assigned;
        }

        private static ImportPartnership? FindPartnership(
            GameInstance current,
            string family,
            IReadOnlyList<string>? sold = null)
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
                if (sold != null && sold.Count > 0)
                {
                    if (Restock.SoldOnCatalog(sold, Catalog(partnership)).Count > 0)
                    {
                        return partnership;
                    }
                }
                else if (PickProduct(partnership, family) != null)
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

        private static List<string> Catalog(ImportPartnership partnership)
        {
            var rows = new List<string>();
            if (partnership.products == null)
            {
                return rows;
            }

            foreach (var product in partnership.products)
            {
                if (product == null || string.IsNullOrEmpty(product.itemName) || rows.Contains(product.itemName))
                {
                    continue;
                }

                rows.Add(product.itemName);
            }

            return rows;
        }

        private static List<ImportProduct> AssignSold(
            ImportPartnership partnership,
            BuildingRegistration warehouse,
            string family,
            IReadOnlyList<DailyUnits>? sales,
            int daily,
            int fallbackAmount,
            IReadOnlyList<GoodsNeed>? needs = null)
        {
            var assigned = new List<ImportProduct>();
            var picked = Restock.OpeningSkus(family, sales, Catalog(partnership), needs);
            if (picked.Count == 0)
            {
                var product = PickProduct(partnership, family);
                if (product == null)
                {
                    return assigned;
                }

                var cover = Restock.Cover(daily);
                product.amount = cover > 0 ? cover : fallbackAmount;
                product.assignedWarehouse = warehouse.Address;
                assigned.Add(product);
                return assigned;
            }

            foreach (var product in partnership.products)
            {
                if (product == null || string.IsNullOrEmpty(product.itemName))
                {
                    continue;
                }

                var wanted = false;
                foreach (var item in picked)
                {
                    if (item == product.itemName)
                    {
                        wanted = true;
                        break;
                    }
                }

                if (!wanted)
                {
                    if (product.assignedWarehouse != null
                        && product.assignedWarehouse.streetName == warehouse.StreetName
                        && product.assignedWarehouse.streetNumber == warehouse.StreetNumber)
                    {
                        product.amount = 0;
                    }

                    continue;
                }

                var skuDaily = Restock.SkuDaily(product.itemName, sales);
                if (Restock.NeedsClothing(needs) && IsClothingSku(product.itemName))
                {
                    skuDaily = Restock.ClothingOrderDaily(product.itemName, sales);
                }

                var cover = Restock.OpeningCover(product.itemName, skuDaily);
                product.amount = cover > 0 ? cover : fallbackAmount;
                product.assignedWarehouse = warehouse.Address;
                assigned.Add(product);
            }

            return assigned;
        }

        private static List<(ImportProduct Product, int Amount, Address? Warehouse)> Snapshot(
            ImportPartnership partnership)
        {
            var rows = new List<(ImportProduct Product, int Amount, Address? Warehouse)>();
            if (partnership.products == null)
            {
                return rows;
            }

            foreach (var product in partnership.products)
            {
                if (product == null)
                {
                    continue;
                }

                rows.Add((product, product.amount, product.assignedWarehouse));
            }

            return rows;
        }

        private static void Restore(
            ImportPartnership partnership,
            List<(ImportProduct Product, int Amount, Address? Warehouse)> snapshot)
        {
            _ = partnership;
            foreach (var row in snapshot)
            {
                row.Product.amount = row.Amount;
                row.Product.assignedWarehouse = row.Warehouse;
            }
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

                    if (family.Length == 0 || Restock.HoldFamily(cargo.itemName) == family)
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

        private static bool IsClothingSku(string? itemName)
        {
            var name = itemName ?? "";
            foreach (var item in Wholesaler.Catalog(BusinessTypes.ClothingStore))
            {
                if (item == name)
                {
                    return true;
                }
            }

            return false;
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

        public static void LogClothingContract(
            string? localAppData,
            GameInstance current,
            string warehouse,
            string when)
        {
            if (current == null || string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(warehouse))
            {
                return;
            }

            var key = warehouse + "\n" + current.Day.ToString(CultureInfo.InvariantCulture) + "\n" + (when ?? "");
            if (!ContractOnce.Add(key))
            {
                return;
            }

            var partnership = FindClothingPartnership(current);
            if (partnership == null)
            {
                Record(localAppData, Restock.HeldLine(current.Day, warehouse, "importer"));
                return;
            }

            var paperbag = 0;
            var assigned = "";
            if (partnership.products != null)
            {
                foreach (var product in partnership.products)
                {
                    if (product == null || product.itemName != Wholesaler.PaperBag)
                    {
                        continue;
                    }

                    paperbag = product.amount;
                    assigned = AssignedWarehouseName(current, product.assignedWarehouse);
                    break;
                }
            }

            Record(
                localAppData,
                Restock.ContractLine(
                    current.Day,
                    warehouse,
                    "clothing",
                    partnership.isActive,
                    partnership.nextDeliveryDay,
                    DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay),
                    paperbag,
                    assigned,
                    when ?? ""));
        }

        private static void LogClothingContract(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseLevel> levels,
            string when)
        {
            var warehouse = "";
            if (levels != null)
            {
                foreach (var level in levels)
                {
                    if (level != null && level.Warehouse.Length > 0)
                    {
                        warehouse = level.Warehouse;
                        break;
                    }
                }
            }

            LogClothingContract(localAppData, current, warehouse, when);
        }

        private static void LogHeldContract(string localAppData, int day, string warehouse)
        {
            var key = (warehouse ?? "") + "\n" + day.ToString(CultureInfo.InvariantCulture);
            if (!HeldContractOnce.Add(key))
            {
                return;
            }

            Record(localAppData, Restock.HeldLine(day, warehouse ?? "", "contract"));
        }

        private static string AssignedWarehouseName(GameInstance current, Address? address)
        {
            if (current.BuildingRegistrations == null || address == null)
            {
                return "";
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || registration.StreetName != address.streetName
                    || registration.StreetNumber != address.streetNumber)
                {
                    continue;
                }

                var key = Restock.DumpWarehouse(
                    registration.businessTypeName,
                    registration.BusinessName,
                    registration.StreetName,
                    registration.StreetNumber);
                return key.Length > 0 ? key : Place(registration);
            }

            return (address.streetName ?? "") + " " + address.streetNumber.ToString(CultureInfo.InvariantCulture);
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

            LoadLog.AppendRaw(path, line + Environment.NewLine);
        }
    }
}
