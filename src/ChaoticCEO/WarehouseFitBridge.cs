using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using Buildings.BuildingTypes.Special.FurnitureStore;
using BusinessLayoutSets;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class WarehouseFitBridge
    {
        public static bool Live(
            BuildingRegistration warehouse,
            decimal cash,
            decimal reserve,
            out int pallets,
            out string reason)
        {
            pallets = 0;
            reason = "";
            if (warehouse == null || warehouse.BuildingCached == null)
            {
                reason = "no-lot";
                return false;
            }

            try
            {
                var size = SizeOf(warehouse);
                pallets = CountPallets(warehouse);
                if (WarehouseFit.Fitted(size, pallets) && !WarehouseFit.NeedsPad(PlacedNames(warehouse)))
                {
                    return true;
                }

                if (!WarehouseFit.ShouldFit(warehouseOwned: true, size, pallets)
                    && !WarehouseFit.Fitted(size, pallets))
                {
                    reason = "size";
                    return false;
                }

                if (WarehouseFit.Fitted(size, pallets))
                {
                    RestorePad(warehouse);
                    return !WarehouseFit.NeedsPad(PlacedNames(warehouse));
                }

                var buildingType = warehouse.BuildingCached.BuildingType ?? "";
                if (buildingType.Length == 0)
                {
                    reason = "no-layout";
                    return false;
                }

                var sizeInfo = new BuildingSizeInfo(warehouse);
                var business = string.IsNullOrEmpty(warehouse.businessTypeName)
                    ? BusinessTypes.Warehouse
                    : warehouse.businessTypeName;
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    buildingType,
                    sizeInfo,
                    business);
                var design = WarehouseFit.PickDesign(names);
                if (design.Length == 0)
                {
                    reason = "no-layout";
                    return false;
                }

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

                var layoutPallets = CountLayoutPallets(set);
                if (!WarehouseFit.Fitted(size, layoutPallets))
                {
                    reason = "pallets";
                    return false;
                }

                var layoutPrice = (decimal)set.GetValuation();
                var sold = Sold(warehouse);
                var price = WarehouseFit.Price(layoutPrice, sold);
                if (!WarehouseFit.ShouldStamp(
                    warehouseOwned: true,
                    size,
                    pallets,
                    cash,
                    reserve,
                    layoutPrice,
                    sold))
                {
                    reason = "cash";
                    return false;
                }

                var pads = SnapshotPad(warehouse);
                TransactionInfo? pay = null;
                if (price > 0m)
                {
                    pay = new TransactionInfo(
                        "ba:transaction_itempurchase",
                        new Dictionary<string, string>
                        {
                            { "address", warehouse.Address.ToFormattedString() },
                        });
                    if (!GameManager.ChangeMoneySafe(
                        -(float)price,
                        pay,
                        null,
                        warehouse.Address,
                        force: false,
                        showNotification: false))
                    {
                        reason = "cash";
                        return false;
                    }
                }

                Clear(warehouse);
                BusinessLayoutSetHelper.InsertLayoutSet(warehouse, set, false, false);
                RestorePad(warehouse, pads);
                VehicleHelper.AddHandTruckSpawnersToBuildingIfNeeded(warehouse);
                VehicleHelper.AddFlatbedSpawnersToBuildingIfNeeded(warehouse);
                pallets = CountPallets(warehouse);
                if (!WarehouseFit.Fitted(size, pallets))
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
                CrashTrace.Seen(ex, "WarehouseFitBridge.Live.1", "");
                reason = "stamp";
                return false;
            }
        }

        public static bool NeedsPad(BuildingRegistration? warehouse)
        {
            return WarehouseFit.NeedsPad(PlacedNames(warehouse));
        }

        public static int CountPallets(BuildingRegistration? warehouse)
        {
            return WarehouseFit.PalletCount(PlacedNames(warehouse));
        }

        public static string SizeOf(BuildingRegistration warehouse)
        {
            var sizeId = warehouse.BuildingCached?.BuildingSize ?? "";
            var version = warehouse.BuildingCached?.BuildingVersion ?? 1;
            return WarehouseRent.SizeCode(sizeId, version);
        }

        public static decimal IndustrialPrice(string? size)
        {
            try
            {
                var code = (size ?? "").Trim().ToUpperInvariant();
                if (code.Length < 2)
                {
                    return 0m;
                }

                var letter = code.Substring(0, 1).ToLowerInvariant();
                if (!int.TryParse(code.Substring(1), out var version) || version <= 0)
                {
                    return 0m;
                }

                var sizeInfo = new BuildingSizeInfo("ba:buildingsize_" + letter, version);
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    "ba:buildingtype_warehouse",
                    sizeInfo,
                    BusinessTypes.Warehouse);
                var design = WarehouseFit.PickDesign(names);
                if (design.Length == 0)
                {
                    return 0m;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    design,
                    "ba:buildingtype_warehouse",
                    sizeInfo,
                    BusinessTypes.Warehouse);
                if (set?.Items == null)
                {
                    return 0m;
                }

                return (decimal)set.GetValuation();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "WarehouseFitBridge.IndustrialPrice.1", size ?? "");
                return 0m;
            }
        }

        private static int CountLayoutPallets(BusinessLayoutSet set)
        {
            var names = new List<string>();
            if (set.Items == null)
            {
                return 0;
            }

            foreach (var item in set.Items)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemName))
                {
                    names.Add(item.itemName);
                }
            }

            return WarehouseFit.PalletCount(names);
        }

        private static List<string> PlacedNames(BuildingRegistration? warehouse)
        {
            var placed = new List<string>();
            if (warehouse?.itemInstances == null)
            {
                return placed;
            }

            foreach (var item in warehouse.itemInstances.Values)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemName))
                {
                    placed.Add(item.itemName);
                }
            }

            return placed;
        }

        private static decimal Sold(BuildingRegistration warehouse)
        {
            var sold = 0m;
            if (warehouse.itemInstances == null)
            {
                return sold;
            }

            foreach (var item in warehouse.itemInstances.Values)
            {
                if (item != null)
                {
                    sold += (decimal)item.GetSellingPrice();
                }
            }

            return sold;
        }

        private static void Clear(BuildingRegistration warehouse)
        {
            if (warehouse.itemInstances == null)
            {
                return;
            }

            var items = new List<ItemInstance>(warehouse.itemInstances.Values);
            foreach (var item in items)
            {
                if (item != null)
                {
                    warehouse.RemoveItemInstanceFromBuilding(item);
                }
            }
        }

        private static List<PadItem> SnapshotPad(BuildingRegistration warehouse)
        {
            var pads = new List<PadItem>();
            if (warehouse.itemInstances == null)
            {
                return pads;
            }

            foreach (var item in warehouse.itemInstances.Values)
            {
                if (item == null || string.IsNullOrEmpty(item.itemName))
                {
                    continue;
                }

                if (item.itemName == WarehouseFit.DeliverySpot
                    || item.itemName == WarehouseFit.Flatbed
                    || item.itemName == DeliveryPad.Truck)
                {
                    pads.Add(new PadItem(item.itemName, item.position, item.yRotation));
                }
            }

            return pads;
        }

        private static void RestorePad(BuildingRegistration warehouse, List<PadItem>? pads = null)
        {
            var placed = PlacedNames(warehouse);
            if (!WarehouseFit.NeedsPad(placed)
                && HasItem(placed, DeliveryPad.Truck))
            {
                return;
            }

            if (pads != null)
            {
                foreach (var pad in pads)
                {
                    if (!HasItem(PlacedNames(warehouse), pad.Name))
                    {
                        Place(warehouse, pad);
                    }
                }
            }

            placed = PlacedNames(warehouse);
            if (!HasItem(placed, WarehouseFit.DeliverySpot))
            {
                try
                {
                    FurnitureDeliveryHelper.CreateDeliverySpotInstance(warehouse);
                }
                catch (Exception ex)
                {
                    CrashTrace.Seen(ex, "WarehouseFitBridge.RestorePad.1", WarehouseFit.DeliverySpot);
                }
            }

            VehicleHelper.AddFlatbedSpawnersToBuildingIfNeeded(warehouse);
            VehicleHelper.AddHandTruckSpawnersToBuildingIfNeeded(warehouse);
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

        private static void Place(BuildingRegistration warehouse, PadItem pad)
        {
            var placed = ItemHelper.InitializeNewInstance(pad.Name);
            if (placed == null)
            {
                return;
            }

            placed.position = pad.Position;
            placed.yRotation = pad.Yaw;
            warehouse.AddItemInstanceToBuilding(placed);
        }

        private sealed class PadItem
        {
            public PadItem(string name, SerializableVector3 position, float yaw)
            {
                Name = name ?? "";
                Position = position;
                Yaw = yaw;
            }

            public string Name { get; }

            public SerializableVector3 Position { get; }

            public float Yaw { get; }
        }
    }
}
