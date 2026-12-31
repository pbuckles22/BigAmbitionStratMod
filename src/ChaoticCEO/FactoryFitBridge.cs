using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using Buildings.BuildingTypes.Special.FurnitureStore;
using BusinessLayoutSets;
using Entities;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class FactoryFitBridge
    {
        private static readonly PriceMemo StampMemo = new PriceMemo();

        public static decimal StampPrice(BuildingRegistration? factory)
        {
            if (factory == null)
            {
                return 0m;
            }

            var size = SizeOf(factory);
            var live = StampMemo.Read(() => LoadStampPrice(factory));
            return live > 0m ? live : FactoryFit.StampDue(size);
        }

        public static bool Fitted(BuildingRegistration? factory)
        {
            if (factory == null)
            {
                return false;
            }

            var size = SizeOf(factory);
            Count(factory, out var pallets, out var jewelry, out var expensive);
            return FactoryFit.Fitted(size, pallets, jewelry, expensive);
        }

        public static bool Live(
            BuildingRegistration factory,
            decimal cash,
            decimal reserve,
            out int pallets,
            out int jewelry,
            out string reason)
        {
            pallets = 0;
            jewelry = 0;
            reason = "";
            if (factory == null || factory.BuildingCached == null)
            {
                reason = "no-lot";
                return false;
            }

            try
            {
                var size = SizeOf(factory);
                Count(factory, out pallets, out jewelry, out var expensive);
                if (FactoryFit.Fitted(size, pallets, jewelry, expensive))
                {
                    AssignRecipes(factory);
                    Count(factory, out pallets, out jewelry, out expensive);
                    return FactoryFit.Fitted(size, pallets, jewelry, expensive);
                }

                if (!FactoryFit.ShouldFit(factoryOwned: true, size, pallets, jewelry, expensive))
                {
                    reason = "size";
                    return false;
                }

                var sold = Sold(factory);
                var stampDue = StampPrice(factory);
                if (!FactoryFit.NeedsLayoutLoad(
                    factoryOwned: true,
                    size,
                    pallets,
                    jewelry,
                    expensive,
                    cash,
                    reserve,
                    stampDue,
                    sold))
                {
                    reason = "cash";
                    return false;
                }

                var buildingType = factory.BuildingCached.BuildingType ?? "";
                if (buildingType.Length == 0)
                {
                    reason = "no-layout";
                    return false;
                }

                var sizeInfo = new BuildingSizeInfo(factory);
                var business = string.IsNullOrEmpty(factory.businessTypeName)
                    ? FactoryFit.BusinessType
                    : factory.businessTypeName;
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    buildingType,
                    sizeInfo,
                    business);
                var design = FactoryFit.PickDesign(names);
                if (design.Length == 0)
                {
                    reason = "no-layout";
                    return false;
                }

                // Remote stamp. LoadBusinessLayoutSet needs the player inside.
                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    design,
                    buildingType,
                    sizeInfo,
                    business);
                if (set?.Items == null)
                {
                    reason = "no-layout";
                    return false;
                }

                KeepJewelryLine(set, size);
                CountLayout(set, out var layoutPallets, out var layoutJewelry);
                if (!FactoryFit.Fitted(size, layoutPallets, layoutJewelry, layoutJewelry))
                {
                    reason = "pallets";
                    return false;
                }

                var layoutPrice = (decimal)set.GetValuation();
                sold = Sold(factory);
                var price = FactoryFit.Price(layoutPrice, sold);
                if (!FactoryFit.ShouldStamp(
                    factoryOwned: true,
                    size,
                    pallets,
                    jewelry,
                    expensive,
                    cash,
                    reserve,
                    layoutPrice,
                    sold))
                {
                    reason = "cash";
                    return false;
                }

                TransactionInfo? pay = null;
                if (price > 0m)
                {
                    pay = new TransactionInfo(
                        "ba:transaction_itempurchase",
                        new Dictionary<string, string>
                        {
                            { "address", factory.Address.ToFormattedString() },
                        });
                    if (!GameManager.ChangeMoneySafe(
                        -(float)price,
                        pay,
                        null,
                        factory.Address,
                        force: false,
                        showNotification: false))
                    {
                        reason = "cash";
                        return false;
                    }
                }

                Clear(factory);
                BusinessLayoutSetHelper.InsertLayoutSet(factory, set, false, false);
                RestorePad(factory);
                AssignRecipes(factory);
                Count(factory, out pallets, out jewelry, out expensive);
                if (!FactoryFit.Fitted(size, pallets, jewelry, expensive))
                {
                    if (pay != null)
                    {
                        GameManager.ChangeMoneySafe((float)price, pay);
                    }

                    reason = "pallets";
                    return false;
                }

                SaveGameManager.MarkChange();
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FactoryFitBridge.Live.1", "");
                reason = "stamp";
                return false;
            }
        }

        public static decimal ContinuityRawDue(GameInstance? current)
        {
            if (current?.importPartnerships == null || current.BuildingRegistrations == null)
            {
                return 0m;
            }

            BuildingRegistration? factory = null;
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == FactoryFit.BusinessType)
                {
                    factory = registration;
                    break;
                }
            }

            if (factory == null || !Fitted(factory))
            {
                return 0m;
            }

            var partnership = FindPier7(current);
            if (partnership == null
                || string.IsNullOrEmpty(partnership.employeeInstanceId)
                || partnership.products == null)
            {
                return 0m;
            }

            try
            {
                Count(factory, out _, out var jewelry, out _);
                var hours = OpenHours(factory);
                var gemsOnHand = RawOnHand(factory, FactoryFit.UncutGems);
                var bandsOnHand = RawOnHand(factory, FactoryFit.MetalBand);
                var discount = (decimal)partnership.GetDiscount;
                var gemsUnit = 0m;
                var bandsUnit = 0m;
                foreach (var product in partnership.products)
                {
                    if (product == null || !FactoryFit.IsRawSku(product.itemName))
                    {
                        continue;
                    }

                    var unit = (decimal)product.Price * discount;
                    if (product.itemName == FactoryFit.UncutGems)
                    {
                        gemsUnit = unit;
                    }
                    else
                    {
                        bandsUnit = unit;
                    }
                }

                var locked = !DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive;
                var input = new RawCapInput
                {
                    Today = current.Day,
                    Hour = current.Hour,
                    DueDay = locked ? partnership.nextDeliveryDay : DeliveryHelper.GetNextDeliveryDay(),
                    ContractId = partnership.id ?? "",
                    Street = factory.StreetName ?? "",
                    Number = factory.StreetNumber,
                    Stations = jewelry,
                    OpenHoursPerWeek = hours,
                    GemsOnHand = gemsOnHand,
                    BandsOnHand = bandsOnHand,
                    GemsUnit = gemsUnit,
                    BandsUnit = bandsUnit,
                    Cash = (decimal)current.Money,
                    Days = LiveDump.Days(current),
                    UnassignedWages = UnassignedWages(current),
                    Loans = BankLoanBridge.LiveLoans(),
                    Invoices = Invoices(current, partnership),
                };
                var invoice = FactoryRawCap.Plan(input).Order.Invoice;
                return invoice > 0m ? invoice : 0m;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FactoryFitBridge.ContinuityRawDue.1", "");
                return 0m;
            }
        }

        public static void EnsureRaw(string? localAppData, GameInstance current, BuildingRegistration factory)
        {
            if (current?.importPartnerships == null || factory == null)
            {
                return;
            }

            var partnership = FindPier7(current);
            if (partnership == null || string.IsNullOrEmpty(partnership.employeeInstanceId))
            {
                return;
            }

            try
            {
                partnership.AddMissingImportProducts();
                if (partnership.products == null)
                {
                    return;
                }

                Count(factory, out _, out var jewelry, out _);
                var hours = OpenHours(factory);
                var gemsOnHand = RawOnHand(factory, FactoryFit.UncutGems);
                var bandsOnHand = RawOnHand(factory, FactoryFit.MetalBand);
                var discount = (decimal)partnership.GetDiscount;
                var gemsUnit = 0m;
                var bandsUnit = 0m;
                foreach (var product in partnership.products)
                {
                    if (product == null || !FactoryFit.IsRawSku(product.itemName))
                    {
                        continue;
                    }

                    var unit = (decimal)product.Price * discount;
                    if (product.itemName == FactoryFit.UncutGems)
                    {
                        gemsUnit = unit;
                    }
                    else
                    {
                        bandsUnit = unit;
                    }
                }

                var locked = !DeliveryHelper.CanModifyContract(partnership.nextDeliveryDay) && partnership.isActive;
                var input = new RawCapInput
                {
                    Today = current.Day,
                    Hour = current.Hour,
                    DueDay = locked ? partnership.nextDeliveryDay : DeliveryHelper.GetNextDeliveryDay(),
                    ContractId = partnership.id ?? "",
                    Street = factory.StreetName ?? "",
                    Number = factory.StreetNumber,
                    Stations = jewelry,
                    OpenHoursPerWeek = hours,
                    GemsOnHand = gemsOnHand,
                    BandsOnHand = bandsOnHand,
                    GemsUnit = gemsUnit,
                    BandsUnit = bandsUnit,
                    Cash = (decimal)current.Money,
                    Days = LiveDump.Days(current),
                    UnassignedWages = UnassignedWages(current),
                    Loans = BankLoanBridge.LiveLoans(),
                    Invoices = Invoices(current, partnership),
                };
                var plan = FactoryRawCap.Plan(input);
                var sized = plan.Order;

                var assigned = 0;
                foreach (var product in partnership.products)
                {
                    if (product == null || !FactoryFit.IsRawSku(product.itemName))
                    {
                        continue;
                    }

                    product.amount = product.itemName == FactoryFit.UncutGems
                        ? sized.GemsAmount
                        : sized.BandsAmount;
                    product.assignedWarehouse = factory.Address;
                    assigned++;
                }

                if (assigned == 0)
                {
                    return;
                }

                partnership.isTarget = true;
                FactoryRawCap.Record(localAppData, input, plan);

                if (locked)
                {
                    SaveGameManager.MarkChange();
                    return;
                }

                partnership.isRepeatingOrder = true;
                // PurchasingAgentPlanUI.StartOrder writes isActive and nextDeliveryDay
                // (.decompiled/.../PurchasingAgentPlanUI.cs:235-256).
                partnership.isActive = true;
                partnership.nextDeliveryDay = input.DueDay;
                SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FactoryFitBridge.EnsureRaw.1", localAppData ?? "");
            }
        }

        private static List<RawInvoice> Invoices(GameInstance current, ImportPartnership own)
        {
            var rows = new List<RawInvoice>();
            foreach (var other in current.importPartnerships)
            {
                if (other == null)
                {
                    continue;
                }

                if (other == own)
                {
                    var kept = new List<RawInvoiceLine>();
                    foreach (var product in own.products)
                    {
                        // Same filter as ImportPartnership.NextDeliveryTotal.
                        if (product == null
                            || product.amount <= 0
                            || FactoryFit.IsRawSku(product.itemName)
                            || ProductMarketHelper.IsProductInMarketEvent(product.itemName, MarketEventType.ProductBackorder))
                        {
                            continue;
                        }

                        kept.Add(new RawInvoiceLine(product.itemName, (decimal)own.GetImportProductTotalPrice(product)));
                    }

                    rows.Add(new RawInvoice(own.id ?? "", own.nextDeliveryDay, 0m, own.isActive, kept));
                    continue;
                }

                if (other.isActive && Money.DueWithin48Hours(current.Day, other.nextDeliveryDay, 1m) > 0m)
                {
                    rows.Add(new RawInvoice(other.id ?? "", other.nextDeliveryDay, (decimal)other.NextDeliveryTotal));
                }
            }

            return rows;
        }

        private static Dictionary<int, decimal> UnassignedWages(GameInstance current)
        {
            var wages = new Dictionary<int, decimal>();
            if (current.financialSummaries == null)
            {
                return wages;
            }

            foreach (var summary in current.financialSummaries)
            {
                if (summary != null && summary.dayNumber >= current.Day - Money.ReserveDays)
                {
                    wages[summary.dayNumber] = (decimal)summary.totalUnassignedStaffWages;
                }
            }

            return wages;
        }

        public static void CountForFit(
            BuildingRegistration factory,
            out int pallets,
            out int jewelry,
            out int expensive)
        {
            Count(factory, out pallets, out jewelry, out expensive);
        }

        public static string SizeOf(BuildingRegistration factory)
        {
            var sizeId = factory.BuildingCached?.BuildingSize ?? "";
            var version = factory.BuildingCached?.BuildingVersion ?? 1;
            return WarehouseRent.SizeCode(sizeId, version);
        }

        public static bool Pier7Bound(GameInstance? current)
        {
            var partnership = FindPier7(current);
            return partnership != null && !string.IsNullOrEmpty(partnership.employeeInstanceId);
        }

        private static ImportPartnership? FindPier7(GameInstance? current)
        {
            if (current?.importPartnerships == null)
            {
                return null;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership?.importAddress == null)
                {
                    continue;
                }

                if (partnership.importAddress.streetName == FactoryFit.PierStreet
                    && partnership.importAddress.streetNumber == FactoryFit.RawPier)
                {
                    return partnership;
                }
            }

            return null;
        }

        private static void AssignRecipes(BuildingRegistration factory)
        {
            if (factory.itemInstances == null)
            {
                return;
            }

            foreach (var item in factory.itemInstances.Values)
            {
                var station = item as FactoryWorkstationInstance;
                if (station == null)
                {
                    continue;
                }

                // BizManFactoryValidWorkstationPanel.OnRecipeDropdownOptionChanged
                // writes FactoryWorkstationInstance.selectedRecipeId.
                if (FactoryFit.NeedsRecipe(station.workstationType, station.selectedRecipeId))
                {
                    station.selectedRecipeId = FactoryFit.ExpensiveRecipe;
                }
            }
        }

        private static int OpenHours(BuildingRegistration factory)
        {
            if (factory?.scheduleDays == null)
            {
                return 0;
            }

            var hours = 0;
            foreach (var day in factory.scheduleDays)
            {
                if (day == null || !day.isOpen || day.openingHourSlots == null)
                {
                    continue;
                }

                foreach (var slot in day.openingHourSlots)
                {
                    if (slot == null || slot.endingHour <= slot.startingHour)
                    {
                        continue;
                    }

                    hours += slot.endingHour - slot.startingHour;
                }
            }

            return hours;
        }

        private static int RawOnHand(BuildingRegistration factory, string itemName)
        {
            try
            {
                return BuildingHelper.CountResourcesInPallets(factory.Address, itemName);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void Count(
            BuildingRegistration factory,
            out int pallets,
            out int jewelry,
            out int expensive)
        {
            pallets = 0;
            jewelry = 0;
            expensive = 0;
            if (factory.itemInstances == null)
            {
                return;
            }

            foreach (var item in factory.itemInstances.Values)
            {
                if (item == null)
                {
                    continue;
                }

                if (item.itemName == FactoryFit.Pallet)
                {
                    pallets++;
                }

                var station = item as FactoryWorkstationInstance;
                if (station != null && station.workstationType == FactoryFit.JewelryWorkstation)
                {
                    jewelry++;
                    if (station.selectedRecipeId == FactoryFit.ExpensiveRecipe)
                    {
                        expensive++;
                    }
                }
            }
        }

        private static decimal LoadStampPrice(BuildingRegistration factory)
        {
            try
            {
                if (factory.BuildingCached == null)
                {
                    return 0m;
                }

                var buildingType = factory.BuildingCached.BuildingType ?? "";
                if (buildingType.Length == 0)
                {
                    return 0m;
                }

                var size = SizeOf(factory);
                var sizeInfo = new BuildingSizeInfo(factory);
                var business = string.IsNullOrEmpty(factory.businessTypeName)
                    ? FactoryFit.BusinessType
                    : factory.businessTypeName;
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    buildingType,
                    sizeInfo,
                    business);
                var design = FactoryFit.PickDesign(names);
                if (design.Length == 0)
                {
                    return 0m;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    design,
                    buildingType,
                    sizeInfo,
                    business);
                if (set?.Items == null)
                {
                    return 0m;
                }

                KeepJewelryLine(set, size);
                return (decimal)set.GetValuation();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FactoryFitBridge.StampPrice.1", "");
                return 0m;
            }
        }

        private static void KeepJewelryLine(BusinessLayoutSet set, string size)
        {
            if (set.Items == null)
            {
                return;
            }

            var keepIds = new HashSet<string>(StringComparer.Ordinal);
            var jewelrySeen = 0;
            foreach (var item in set.Items)
            {
                var factoryItem = item as FactoryItem;
                if (factoryItem == null
                    || !string.Equals(
                        factoryItem.workstationType,
                        FactoryFit.JewelryWorkstation,
                        StringComparison.Ordinal)
                    || FactoryFit.KeepJewelryCount(jewelrySeen, size) <= 0)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(factoryItem.id))
                {
                    keepIds.Add(factoryItem.id);
                }

                if (factoryItem.stackedItems != null)
                {
                    foreach (var child in factoryItem.stackedItems)
                    {
                        if (child != null && !string.IsNullOrEmpty(child.childId))
                        {
                            keepIds.Add(child.childId);
                        }
                    }
                }

                factoryItem.selectedRecipeId = FactoryFit.ExpensiveRecipe;
                jewelrySeen++;
            }

            var kept = new List<BusinessLayoutSets.Item>();
            foreach (var item in set.Items)
            {
                if (item == null)
                {
                    continue;
                }

                var factoryItem = item as FactoryItem;
                var workstation = factoryItem?.workstationType;
                var jewelryChild = (!string.IsNullOrEmpty(item.id) && keepIds.Contains(item.id))
                    || (!string.IsNullOrEmpty(item.parentId) && keepIds.Contains(item.parentId));
                if (FactoryFit.KeepLayoutItem(item.itemName, workstation, jewelryChild)
                    && (factoryItem == null
                        || !string.Equals(
                            factoryItem.workstationType,
                            FactoryFit.JewelryWorkstation,
                            StringComparison.Ordinal)
                        || (!string.IsNullOrEmpty(item.id) && keepIds.Contains(item.id))))
                {
                    kept.Add(item);
                }
            }

            set.Items.Clear();
            set.Items.AddRange(kept);
        }

        private static void CountLayout(BusinessLayoutSet set, out int pallets, out int jewelry)
        {
            pallets = 0;
            jewelry = 0;
            if (set.Items == null)
            {
                return;
            }

            foreach (var item in set.Items)
            {
                if (item == null)
                {
                    continue;
                }

                if (item.itemName == FactoryFit.Pallet)
                {
                    pallets++;
                }

                var factoryItem = item as FactoryItem;
                if (factoryItem != null && factoryItem.workstationType == FactoryFit.JewelryWorkstation)
                {
                    jewelry++;
                }
            }
        }

        private static decimal Sold(BuildingRegistration factory)
        {
            var sold = 0m;
            if (factory.itemInstances == null)
            {
                return sold;
            }

            foreach (var item in factory.itemInstances.Values)
            {
                if (item != null)
                {
                    sold += (decimal)item.GetSellingPrice();
                }
            }

            return sold;
        }

        private static void Clear(BuildingRegistration factory)
        {
            if (factory.itemInstances == null)
            {
                return;
            }

            var items = new List<ItemInstance>(factory.itemInstances.Values);
            foreach (var item in items)
            {
                if (item != null)
                {
                    factory.RemoveItemInstanceFromBuilding(item);
                }
            }
        }

        private static void RestorePad(BuildingRegistration factory)
        {
            var placed = new List<string>();
            if (factory.itemInstances != null)
            {
                foreach (var item in factory.itemInstances.Values)
                {
                    if (item != null && !string.IsNullOrEmpty(item.itemName))
                    {
                        placed.Add(item.itemName);
                    }
                }
            }

            if (!WarehouseFit.NeedsPad(placed))
            {
                VehicleHelper.AddHandTruckSpawnersToBuildingIfNeeded(factory);
                VehicleHelper.AddFlatbedSpawnersToBuildingIfNeeded(factory);
                return;
            }

            if (!HasItem(placed, WarehouseFit.DeliverySpot))
            {
                try
                {
                    FurnitureDeliveryHelper.CreateDeliverySpotInstance(factory);
                }
                catch (Exception ex)
                {
                    CrashTrace.Seen(ex, "FactoryFitBridge.RestorePad.1", WarehouseFit.DeliverySpot);
                }
            }

            VehicleHelper.AddFlatbedSpawnersToBuildingIfNeeded(factory);
            VehicleHelper.AddHandTruckSpawnersToBuildingIfNeeded(factory);
        }

        private static bool HasItem(List<string> placed, string name)
        {
            foreach (var item in placed)
            {
                if (item == name)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
