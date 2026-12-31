using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    // 10.5f.5. Stage 3 keeps the 2-bay import hub and rents one 1-bay H hub per goods type.
    // TruckBusy on those hubs is route stops (Freight T1 4 → 8), not cargo fill.
    public static class TypedHub
    {
        public const decimal Busy = 0.85m;

        public const int FreightBaseStops = 4;

        public const string RentCall = "Helpers.BuildingHelper.RentBuilding";

        public const string DeliveryCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination";

        public const string IndustryCity = "ba:neighborhood_industrycity";

        public static int MaxStops(int baseStops, float logisticsSkill)
        {
            if (baseStops <= 0)
            {
                return 0;
            }

            var skill = logisticsSkill;
            if (skill < 0f)
            {
                skill = 0f;
            }

            if (skill > 100f)
            {
                skill = 100f;
            }

            return baseStops + (int)Math.Floor(baseStops * skill / 100f);
        }

        public static decimal BusyFraction(int stopsUsed, int maxStops)
        {
            if (maxStops <= 0 || stopsUsed <= 0)
            {
                return 0m;
            }

            return (decimal)stopsUsed / maxStops;
        }

        public static bool IsBusy(int stopsUsed, int maxStops)
        {
            return BusyFraction(stopsUsed, maxStops) > Busy;
        }

        public static bool IsTypedSize(string? size, int bays)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return bays == 1
                && (code == "H1" || code == "H2" || code == "H3");
        }

        public static bool IsImportSize(string? size, int bays)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return bays >= 2
                && (code == "I1" || code == "I3" || code == "P1" || code == "Q1");
        }

        public static bool KeepExistingImport(string? size, int bays)
        {
            return IsImportSize(size, bays);
        }

        public static bool ShouldRentImport(bool importHubOwned)
        {
            return !importHubOwned;
        }

        public static bool RestockHome(string? size, int bays)
        {
            return IsImportSize(size, bays);
        }

        public static string HubRole(string? businessType)
        {
            if (businessType == BusinessTypes.Gym)
            {
                return "Gym Hub";
            }

            if (businessType == BusinessTypes.FastFoodRestaurant)
            {
                return "Fast Food Hub";
            }

            if (businessType == BusinessTypes.LawFirm)
            {
                return "Law Firm Hub";
            }

            var type = businessType ?? "";
            const string prefix = "ba:businesstype_";
            if (type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                type = type.Substring(prefix.Length);
            }

            if (type.Length == 0)
            {
                return "";
            }

            return char.ToUpperInvariant(type[0]) + type.Substring(1) + " Hub";
        }

        public static string HubName(string? businessType)
        {
            return HubRole(businessType);
        }

        public static string HubName(string? businessType, string? neighborhood, string? street, int number)
        {
            return Starter.PlaceName(HubRole(businessType), neighborhood, street, number);
        }

        public static string TypeFromHubName(string? hubName)
        {
            var name = hubName ?? "";
            if (name == BusinessTypes.Gym || name.StartsWith("Gym Hub", StringComparison.Ordinal))
            {
                return BusinessTypes.Gym;
            }

            if (name == BusinessTypes.FastFoodRestaurant || name.StartsWith("Fast Food Hub", StringComparison.Ordinal))
            {
                return BusinessTypes.FastFoodRestaurant;
            }

            if (name.StartsWith("Clothingstore Hub", StringComparison.Ordinal)
                || name.StartsWith("Clothing Store Hub", StringComparison.Ordinal))
            {
                return BusinessTypes.ClothingStore;
            }

            if (name.StartsWith("Jewelrystore Hub", StringComparison.Ordinal)
                || name.StartsWith("Jewelry Store Hub", StringComparison.Ordinal))
            {
                return BusinessTypes.JewelryStore;
            }

            if (name.StartsWith("ba:businesstype_", StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }

            return "";
        }

        public static bool OwnsHub(string? hubName, string? businessType)
        {
            var name = hubName ?? "";
            var type = businessType ?? "";
            if (type.Length == 0)
            {
                return false;
            }

            if (name.Length == 0 || name == type)
            {
                return true;
            }

            var role = HubRole(type);
            return role.Length > 0 && name.StartsWith(role, StringComparison.Ordinal);
        }

        public static bool NeedsGoodsHub(string? businessType)
        {
            if (string.IsNullOrEmpty(businessType))
            {
                return false;
            }

            if (businessType == BusinessTypes.Gym)
            {
                return true;
            }

            var family = StoreFamily.For(businessType);
            return family == "food" || family == "durables" || family == "specialty";
        }

        public static bool Stage3Ready(bool warehouseSupplied)
        {
            return warehouseSupplied;
        }

        public static bool ShouldSpawnTyped(
            bool warehouseSupplied,
            string? businessType,
            bool typeHasHub,
            int stopsUsed,
            int maxStops)
        {
            if (!Stage3Ready(warehouseSupplied) || !NeedsGoodsHub(businessType))
            {
                return false;
            }

            if (!typeHasHub)
            {
                return true;
            }

            return IsBusy(stopsUsed, maxStops);
        }

        public static bool RebalanceReady(int onHand, int daily, int fridge = -1)
        {
            return StoreConnect.DropReady(onHand, daily, fridge);
        }

        public static int CoverOnHand(string? home, string? typedHub, int typedOnHand, int importOnHand)
        {
            var typed = typedHub ?? "";
            if (typed.Length > 0 && (home ?? "") == typed)
            {
                return typedOnHand;
            }

            return importOnHand;
        }

        public static string HomeWarehouse(
            string? businessType,
            string? typedHub,
            string? importHub,
            int typedOnHand,
            int daily,
            int importOnHand = -1,
            int fridge = -1)
        {
            var typed = typedHub ?? "";
            var hub = importHub ?? "";
            if (!NeedsGoodsHub(businessType) || typed.Length == 0)
            {
                return hub;
            }

            if (RebalanceReady(typedOnHand, daily, fridge))
            {
                return typed;
            }

            // Gym drinks may stay on a thin gym hub when Import Hub is empty.
            if (businessType == BusinessTypes.Gym
                && importOnHand == 0
                && typedOnHand > 0
                && (fridge < 0 || fridge >= Wholesaler.CoverOpenDays * (daily > 0 ? daily : 1)))
            {
                return typed;
            }

            // Canon 04 Rule 2: emergency failover when Import Hub is below one day
            // and the typed hub holds at least one day. A 9-bag remnant stays blocked.
            if (EmergencyFailover(importOnHand, typedOnHand, daily))
            {
                return typed;
            }

            return hub;
        }

        public static bool EmergencyFailover(int importOnHand, int typedOnHand, int daily)
        {
            if (importOnHand < 0)
            {
                return false;
            }

            var burn = daily > 0 ? daily : 1;
            var import = importOnHand;
            if (import >= burn)
            {
                return false;
            }

            var need = burn > import ? burn : import;
            return typedOnHand >= need;
        }

        public static bool NeedWholesalerBridge(
            int importOnHand,
            int typedOnHand,
            int daily,
            int shelfBags,
            int daysUntilSupply = 1)
        {
            var burn = daily > 0 ? daily : 1;
            // Canon 04 law 5: attach while the shelf will hit 0 before the next
            // post-import 02:00 truck.
            if (shelfBags >= burn * Math.Max(1, daysUntilSupply))
            {
                return false;
            }

            var import = importOnHand < 0 ? 0 : importOnHand;
            var typed = typedOnHand < 0 ? 0 : typedOnHand;
            return import < burn && typed < burn;
        }

        public static bool DropWholesalerBridge(int onHand, int daily)
        {
            return FeedReady(onHand, daily);
        }

        public static StoreLink? SpokeLink(
            string? store,
            string? businessType,
            string? typedHub,
            string? importHub,
            int typedOnHand,
            int daily,
            string? item,
            string? currentWarehouse,
            int importOnHand = -1,
            int fridge = -1)
        {
            var home = HomeWarehouse(businessType, typedHub, importHub, typedOnHand, daily, importOnHand, fridge);
            var current = currentWarehouse ?? "";
            if (home.Length == 0 || home == current)
            {
                return null;
            }

            return new StoreLink(
                store ?? "",
                home,
                item ?? "",
                DeliveryCall,
                "",
                StoreConnect.SmartTarget(daily > 0 ? daily : 1));
        }

        public static bool FeedReady(int onHand, int daily)
        {
            var burn = daily > 0 ? daily : 1;
            return onHand >= Supply.RefillDays * burn;
        }

        public static bool KeepFeed(int importOnHand, int daily)
        {
            return FeedReady(importOnHand, daily);
        }

        public static StoreLink? FeedDrop(
            string? typedHub,
            string? importHub,
            string? item,
            int importOnHand,
            int daily)
        {
            if (KeepFeed(importOnHand, daily))
            {
                return null;
            }

            var typed = typedHub ?? "";
            var hub = importHub ?? "";
            var sku = item ?? "";
            if (typed.Length == 0 || hub.Length == 0 || sku.Length == 0)
            {
                return null;
            }

            return new StoreLink(typed, hub, sku, DeliveryCall, DeliveryCall, 0);
        }

        public static bool ShouldFeed(string? businessType, string? item)
        {
            var sku = item ?? "";
            if (sku.Length == 0)
            {
                return false;
            }

            foreach (var offer in Wholesaler.Catalog(businessType))
            {
                if (offer == sku)
                {
                    return true;
                }
            }

            return false;
        }

        public static int FeedDaily(string? businessType, string? item, int typeBurn)
        {
            if (typeBurn > 0)
            {
                return typeBurn;
            }

            if (!ShouldFeed(businessType, item))
            {
                return 0;
            }

            return StoreConnect.OpeningDaily(item, 0);
        }

        public static bool PaperBagSource(string? warehouse)
        {
            var type = TypeFromHubName(warehouse);
            if (type.Length == 0)
            {
                return true;
            }

            return ShouldFeed(type, Wholesaler.PaperBag);
        }

        public static StoreLink FeedLink(string? typedHub, string? importHub, string? item, int daily)
        {
            return new StoreLink(
                typedHub ?? "",
                importHub ?? "",
                item ?? "",
                DeliveryCall,
                "",
                StoreConnect.SmartTarget(daily > 0 ? daily : 1));
        }

        public static IReadOnlyList<WarehouseHold> ImportHolds(
            IReadOnlyList<WarehouseHold>? holds,
            string? importHub)
        {
            var rows = new List<WarehouseHold>();
            var hub = importHub ?? "";
            if (holds == null || hub.Length == 0)
            {
                return rows;
            }

            foreach (var hold in holds)
            {
                if (hold == null)
                {
                    continue;
                }

                var place = hold.Street + " " + hold.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (hold.Warehouse == hub || place == hub)
                {
                    rows.Add(hold);
                }
            }

            return rows;
        }

        public static IReadOnlyList<DeliveryStop> RestockStops(
            IReadOnlyList<DeliveryStop>? stops,
            string? importHub,
            IReadOnlyList<string>? typedHubs)
        {
            var rows = new List<DeliveryStop>();
            var hub = importHub ?? "";
            var typed = new HashSet<string>();
            if (typedHubs != null)
            {
                foreach (var name in typedHubs)
                {
                    if (!string.IsNullOrEmpty(name))
                    {
                        typed.Add(name);
                    }
                }
            }

            if (stops == null)
            {
                return rows;
            }

            foreach (var stop in stops)
            {
                if (stop == null)
                {
                    continue;
                }

                if (typed.Contains(stop.Warehouse) && hub.Length > 0)
                {
                    rows.Add(new DeliveryStop(hub, stop.Destination, stop.Item, stop.Day, stop.Truck));
                    continue;
                }

                rows.Add(stop);
            }

            return rows;
        }

        public static WarehouseRentPick PickTyped(
            IReadOnlyList<WarehouseLot>? lots,
            decimal cash,
            decimal reserve,
            decimal stampDue = 0m,
            decimal truckDue = 0m)
        {
            return Pick(lots, cash, reserve, typed: true, stampDue, truckDue);
        }

        public static WarehouseRentPick PickImport(
            IReadOnlyList<WarehouseLot>? lots,
            decimal cash,
            decimal reserve)
        {
            return Pick(lots, cash, reserve, typed: false, 0m, 0m);
        }

        public static string Line(int day, string street, int number, string size, int bays)
        {
            return WarehouseRent.Line(day, street, number, size, bays);
        }

        public static string Record(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            int bays)
        {
            return WarehouseRent.Record(localAppData, day, street, number, size, bays);
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return WarehouseRent.Miss(localAppData, day, reason);
        }

        private static WarehouseRentPick Pick(
            IReadOnlyList<WarehouseLot>? lots,
            decimal cash,
            decimal reserve,
            bool typed,
            decimal stampDue,
            decimal truckDue)
        {
            if (lots == null || lots.Count == 0)
            {
                return WarehouseRentPick.None("no-lot");
            }

            var fitDue = 0m;
            if (typed && (stampDue > 0m || truckDue > 0m))
            {
                if (stampDue <= 0m)
                {
                    return WarehouseRentPick.None("no-layout");
                }

                fitDue = stampDue + (truckDue > 0m ? truckDue : 0m);
            }
            var headroom = cash - reserve;
            WarehouseLot? best = null;
            var sawLot = false;
            var sawCashHold = false;
            foreach (var lot in lots)
            {
                if (lot == null || lot.Street.Length == 0 || lot.Number <= 0)
                {
                    continue;
                }

                sawLot = true;
                if (typed)
                {
                    if (!IsTypedSize(lot.Size, lot.Bays))
                    {
                        continue;
                    }
                }
                else if (!IsStage3ImportLot(lot))
                {
                    continue;
                }

                if (lot.Cost + fitDue > headroom)
                {
                    sawCashHold = true;
                    continue;
                }

                if (best == null || Better(lot, best, typed))
                {
                    best = lot;
                }
            }

            if (best != null)
            {
                return new WarehouseRentPick(best.Street, best.Number, best.Size, best.Bays, true);
            }

            if (!sawLot)
            {
                return WarehouseRentPick.None("no-lot");
            }

            return WarehouseRentPick.None(sawCashHold ? "cash" : "no-lot");
        }

        private static bool IsStage3ImportLot(WarehouseLot lot)
        {
            var code = (lot.Size ?? "").Trim().ToUpperInvariant();
            if (lot.Bays < 2 || (code != "P1" && code != "Q1"))
            {
                return false;
            }

            var key = (lot.Neighborhood ?? "").Trim().ToLowerInvariant();
            return key == IndustryCity || key == "industry city";
        }

        private static bool Better(WarehouseLot candidate, WarehouseLot best, bool typed)
        {
            var candidateRank = typed ? TypedRank(candidate.Size) : ImportRank(candidate.Size);
            var bestRank = typed ? TypedRank(best.Size) : ImportRank(best.Size);
            if (candidateRank != bestRank)
            {
                return candidateRank < bestRank;
            }

            if (candidate.DailyRent != best.DailyRent)
            {
                return candidate.DailyRent < best.DailyRent;
            }

            var street = string.Compare(candidate.Street, best.Street, StringComparison.Ordinal);
            if (street != 0)
            {
                return street < 0;
            }

            return candidate.Number < best.Number;
        }

        private static int TypedRank(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (code == "H1")
            {
                return 0;
            }

            if (code == "H2")
            {
                return 1;
            }

            return 2;
        }

        private static int ImportRank(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return code == "P1" ? 0 : 1;
        }
    }
}
