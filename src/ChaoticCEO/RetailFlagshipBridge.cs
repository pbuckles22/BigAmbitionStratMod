using System;
using System.Collections.Generic;
using BigAmbitions.InteriorDesigner.InteriorElements;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using BusinessLayoutSets;
using Helpers;
using InteriorDesign;
using Streets;

namespace ChaoticCEO
{
    public static class RetailFlagshipBridge
    {
        private static readonly PriceMemoMap StampMemos = new PriceMemoMap();

        private static readonly PriceMemoMap FinishMemos = new PriceMemoMap();

        private static readonly IntMemo ScoreMemos = new IntMemo();

        public static void Reset()
        {
            StampMemos.Reset();
            FinishMemos.Reset();
            ScoreMemos.Reset();
        }

        public static bool Live(
            BuildingRegistration store,
            decimal cash,
            decimal reserve,
            out int storage,
            out int interior,
            out string reason)
        {
            storage = 0;
            interior = 0;
            reason = "";
            if (store == null || store.BuildingCached == null)
            {
                reason = "no-lot";
                return false;
            }

            try
            {
                var size = SizeOf(store);
                storage = CountStorage(store);
                interior = Score(store);
                if (RetailFlagship.Fitted(size, storage, interior))
                {
                    return true;
                }

                if (!RetailFlagship.ShouldFit(owned: true, size, storage, interior)
                    && !RetailFlagship.Fitted(size, storage, interior))
                {
                    reason = "size";
                    return false;
                }

                if (storage < RetailFlagship.StorageFloor(size))
                {
                    if (!RetailFlagship.MayClear(ShowcaseStock(store), TotalBags(store), interior))
                    {
                        reason = "stocked";
                    }
                    else
                    {
                        var storeType = string.IsNullOrEmpty(store.businessTypeName)
                            ? RetailFlagship.Type
                            : store.businessTypeName;
                        var finishDue = FinishPrice(storeType);
                        var stampDue = CompetitivePrice(storeType);
                        if (!RetailFlagship.Afford(stampDue + finishDue, cash, reserve))
                        {
                            reason = "cash";
                            return false;
                        }

                        if (!Stamp(store, cash, reserve, out reason))
                        {
                            return false;
                        }

                        cash = SaveGameManager.Current != null
                            ? (decimal)SaveGameManager.Current.Money
                            : cash;
                    }
                }

                storage = CountStorage(store);
                interior = Score(store);
                if (RetailFlagship.NeedsFinish(interior))
                {
                    if (!Finish(store, cash, reserve, out reason))
                    {
                        return false;
                    }
                }

                storage = CountStorage(store);
                interior = Score(store);
                if (!RetailFlagship.Fitted(size, storage, interior))
                {
                    reason = interior < RetailFlagship.InteriorFloor ? "interior" : "storage";
                    return false;
                }

                BusinessHelper.UpdateCustomerCapacity(store);
                SaveGameManager.MarkChange();
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailFlagshipBridge.Live.1", "");
                reason = "stamp";
                return false;
            }
        }

        public static decimal CompetitivePrice()
        {
            return CompetitivePrice(RetailFlagship.Type);
        }

        public static decimal CompetitivePrice(string type)
        {
            return StampMemos.Read(type, () => LoadCompetitivePrice(type));
        }

        public static decimal FinishPrice()
        {
            return FinishPrice(RetailFlagship.Type);
        }

        public static decimal FinishPrice(string type)
        {
            return FinishMemos.Read(type, () => LoadFinishPrice(type));
        }

        private static decimal LoadCompetitivePrice(string type)
        {
            try
            {
                var sizeInfo = new BuildingSizeInfo("ba:buildingsize_m", 1);
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    RetailFlagship.BuildingType,
                    sizeInfo,
                    type);
                var design = RetailFlagship.PickDesign(names);
                if (design.Length == 0)
                {
                    return 0m;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    design,
                    RetailFlagship.BuildingType,
                    sizeInfo,
                    type);
                if (set?.Items == null)
                {
                    return 0m;
                }

                return (decimal)set.GetValuation();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailFlagshipBridge.CompetitivePrice.1", "");
                return 0m;
            }
        }

        private static decimal LoadFinishPrice(string type)
        {
            try
            {
                var sizeInfo = new BuildingSizeInfo("ba:buildingsize_m", 1);
                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    RetailFlagship.Design,
                    RetailFlagship.BuildingType,
                    sizeInfo,
                    type);
                if (set?.interiorDesigns == null || set.interiorDesigns.Count == 0)
                {
                    return 0m;
                }

                InteriorElementsHelper.Init();
                var presets = InteriorElementsHelper.PresetsDictionary;
                if (presets == null)
                {
                    return 0m;
                }

                return UpgradeCost(set.interiorDesigns, presets);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailFlagshipBridge.FinishPrice.1", "");
                return 0m;
            }
        }

        public static string SizeOf(BuildingRegistration? store)
        {
            if (store?.BuildingCached == null)
            {
                return "";
            }

            return WarehouseRent.SizeCode(
                store.BuildingCached.BuildingSize,
                store.BuildingCached.BuildingVersion);
        }

        public static int CountStorage(BuildingRegistration? store)
        {
            if (store?.itemInstances == null)
            {
                return 0;
            }

            var names = new List<string>();
            foreach (var item in store.itemInstances.Values)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemName))
                {
                    names.Add(item.itemName);
                }
            }

            return RetailFlagship.StorageCount(names);
        }

        public static int Score(BuildingRegistration? store)
        {
            if (store?.interiorDesigns == null || store.interiorDesigns.Count == 0)
            {
                return 0;
            }

            var key = (store.StreetName ?? "") + " " + store.StreetNumber.ToString();
            var items = store.itemInstances == null ? 0 : store.itemInstances.Count;
            return ScoreMemos.Read(key, items, () => LiveScore(store));
        }

        private static int LiveScore(BuildingRegistration store)
        {
            try
            {
                InteriorElementsHelper.Init();
                return InteriorScoreCalculator.GetInteriorScorePercentage(store.interiorDesigns);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailFlagshipBridge.Score.1", "");
                return 0;
            }
        }

        private static bool Stamp(
            BuildingRegistration store,
            decimal cash,
            decimal reserve,
            out string reason)
        {
            reason = "";
            var buildingType = store.BuildingCached?.BuildingType ?? RetailFlagship.BuildingType;
            if (buildingType.Length == 0)
            {
                buildingType = RetailFlagship.BuildingType;
            }

            var sizeInfo = new BuildingSizeInfo(store);
            var storeType = string.IsNullOrEmpty(store.businessTypeName)
                ? RetailFlagship.Type
                : store.businessTypeName;
            var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                buildingType,
                sizeInfo,
                storeType);
            var design = RetailFlagship.PickDesign(names);
            if (design.Length == 0)
            {
                reason = "no-layout";
                return false;
            }

            var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                design,
                buildingType,
                sizeInfo,
                storeType);
            if (set?.Items == null)
            {
                reason = "no-layout";
                return false;
            }

            var layoutStorage = CountLayoutStorage(set);
            if (layoutStorage < RetailFlagship.StorageFloor(SizeOf(store)))
            {
                reason = "storage";
                return false;
            }

            var layoutPrice = (decimal)set.GetValuation();
            var sold = Sold(store);
            var price = RetailFlagship.Price(layoutPrice, sold);
            var interior = Score(store);
            if (!RetailFlagship.MayClear(ShowcaseStock(store), TotalBags(store), interior))
            {
                reason = "stocked";
                return false;
            }

            if (!RetailFlagship.ShouldStamp(
                owned: true,
                SizeOf(store),
                CountStorage(store),
                interior,
                cash,
                reserve,
                layoutPrice,
                sold,
                ShowcaseStock(store),
                TotalBags(store)))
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
                        { "address", store.Address.ToFormattedString() },
                    });
                if (!GameManager.ChangeMoneySafe(
                    -(float)price,
                    pay,
                    null,
                    store.Address,
                    force: false,
                    showNotification: false))
                {
                    reason = "cash";
                    return false;
                }
            }

            Clear(store);
            BusinessLayoutSetHelper.InsertLayoutSet(store, set, false, false);
            if (CountStorage(store) < RetailFlagship.StorageFloor(SizeOf(store)))
            {
                if (pay != null)
                {
                    GameManager.ChangeMoneySafe((float)price, pay);
                }

                reason = "storage";
                return false;
            }

            return true;
        }

        private static bool Finish(
            BuildingRegistration store,
            decimal cash,
            decimal reserve,
            out string reason)
        {
            reason = "";
            InteriorElementsHelper.Init();
            var presets = InteriorElementsHelper.PresetsDictionary;
            if (presets == null || store.interiorDesigns == null)
            {
                reason = "interior";
                return false;
            }

            var before = Score(store);
            var cost = UpgradeCost(store, presets);
            if (!RetailFlagship.Afford(cost, cash, reserve))
            {
                reason = "cash";
                return false;
            }

            if (cost > 0m)
            {
                var pay = new TransactionInfo(
                    "ba:transaction_interiordesigner",
                    new Dictionary<string, string>
                    {
                        { "address", store.Address.ToFormattedString() },
                    });
                if (!GameManager.ChangeMoneySafe(
                    -(float)cost,
                    pay,
                    null,
                    store.Address,
                    force: false,
                    showNotification: false))
                {
                    reason = "cash";
                    return false;
                }
            }

            ApplyPerfect(store, presets);
            store.GenerateInteriorDesignerLookup();
            if (Score(store) < RetailFlagship.InteriorFloor)
            {
                reason = "interior";
                return false;
            }

            if (before >= RetailFlagship.InteriorFloor)
            {
                return true;
            }

            return true;
        }

        private static decimal UpgradeCost(
            BuildingRegistration store,
            Dictionary<string, InteriorMaterialPreset> presets)
        {
            return UpgradeCost(store.interiorDesigns, presets);
        }

        private static decimal UpgradeCost(
            List<SerializedInteriorDesign>? designs,
            Dictionary<string, InteriorMaterialPreset> presets)
        {
            decimal due = 0m;
            if (designs == null)
            {
                return due;
            }

            foreach (var design in designs)
            {
                if (design?.materials == null)
                {
                    continue;
                }

                for (var i = 0; i < design.materials.Length; i++)
                {
                    var current = design.materials[i];
                    presets.TryGetValue(current.MaterialID ?? "", out var have);
                    var want = BestPreset(presets, have);
                    if (want == null)
                    {
                        continue;
                    }

                    var havePrice = have != null ? (decimal)have.price : 0m;
                    var add = (decimal)want.price - havePrice;
                    if (add > 0m)
                    {
                        due += add;
                    }
                }
            }

            return due;
        }

        private static void ApplyPerfect(
            BuildingRegistration store,
            Dictionary<string, InteriorMaterialPreset> presets)
        {
            foreach (var design in store.interiorDesigns)
            {
                if (design?.materials == null)
                {
                    continue;
                }

                for (var i = 0; i < design.materials.Length; i++)
                {
                    var current = design.materials[i];
                    presets.TryGetValue(current.MaterialID ?? "", out var have);
                    var want = BestPreset(presets, have);
                    if (want == null)
                    {
                        continue;
                    }

                    current.MaterialID = want.uuid;
                    design.materials[i] = current;
                }
            }
        }

        private static InteriorMaterialPreset? BestPreset(
            Dictionary<string, InteriorMaterialPreset> presets,
            InteriorMaterialPreset? have)
        {
            InteriorMaterialPreset? best = null;
            foreach (var pair in presets)
            {
                var preset = pair.Value;
                if (preset == null || !preset.canBePurchased)
                {
                    continue;
                }

                if (have != null && preset.type != have.type)
                {
                    continue;
                }

                if (best == null || preset.price > best.price)
                {
                    best = preset;
                }
            }

            return best;
        }

        private static int CountLayoutStorage(BusinessLayoutSet set)
        {
            var names = new List<string>();
            if (set?.Items == null)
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

            return RetailFlagship.StorageCount(names);
        }

        private static decimal Sold(BuildingRegistration store)
        {
            decimal sold = 0m;
            if (store.itemInstances == null)
            {
                return sold;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item != null)
                {
                    sold += (decimal)item.GetSellingPrice();
                }
            }

            return sold;
        }

        private static int ShowcaseStock(BuildingRegistration store)
        {
            var total = 0;
            if (store.itemInstances == null)
            {
                return total;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item?.ItemCached == null
                    || (item.ItemCached.type & ItemType.ShowcaseShelf) == 0)
                {
                    continue;
                }

                var stock = item.GetStockInstance();
                if (stock != null && stock.amount > 0)
                {
                    total += stock.amount;
                }
            }

            return total;
        }

        private static int TotalBags(BuildingRegistration store)
        {
            var total = 0;
            if (store.itemInstances == null)
            {
                return total;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item == null)
                {
                    continue;
                }

                if (!ItemTypeBridge.IsPointOfSale(item)
                    && (item.itemName == null
                        || item.itemName.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                var stock = item.GetStockInstance();
                if (stock != null && stock.amount > 0)
                {
                    total += stock.amount;
                }
            }

            return total;
        }

        private static void Clear(BuildingRegistration store)
        {
            if (store.itemInstances == null)
            {
                return;
            }

            var items = new List<ItemInstance>(store.itemInstances.Values);
            foreach (var item in items)
            {
                if (item != null)
                {
                    store.RemoveItemInstanceFromBuilding(item);
                }
            }
        }
    }
}
