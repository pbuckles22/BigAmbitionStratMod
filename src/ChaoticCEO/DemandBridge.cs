using System;
using System.Collections.Generic;
using Entities;

namespace ChaoticCEO
{
    // 10.6a.4j. Live inputs for DemandProjection and the supply_runway gate.
    public static partial class LiveDump
    {
        private const string DemandKey = "ChaoticCEO.demand";

        private const int TruckHour = 2;

        private static GameInstance? _demandSave;
        private static DemandMemory _demand = new DemandMemory();
        private static int _demandStamp = -1;
        private static int _preTruckDay = -1;
        private static int _openBridgeDay = -1;
        private static int _runwayStamp = -1;
        private static readonly Dictionary<string, SupplyRunway?> Runways =
            new Dictionary<string, SupplyRunway?>(StringComparer.Ordinal);

        private static DemandMemory Memory(GameInstance current)
        {
            if (!ReferenceEquals(_demandSave, current))
            {
                _demandSave = current;
                string? saved = null;
                current.modData?.TryGetValue(DemandKey, out saved);
                _demand = DemandMemory.Parse(saved);
                _demandStamp = -1;
                _preTruckDay = -1;
                _openBridgeDay = -1;
                _runwayStamp = -1;
                Runways.Clear();
            }

            return _demand;
        }

        private static void SaveMemory(GameInstance current)
        {
            if (!_demand.Dirty)
            {
                return;
            }

            if (current.modData == null)
            {
                current.modData = new Dictionary<string, string>();
            }

            current.modData[DemandKey] = _demand.Serialize();
            _demand.Dirty = false;
        }

        private static bool DemandStore(BuildingRegistration? store)
        {
            return store != null
                && store.RentedByPlayer
                && TypedHub.NeedsGoodsHub(store.businessTypeName)
                && Supply.PlayerStore(store.BusinessName, store.RentedByPlayer, store.BuildingOwnedByPlayer, store.businessOwnerRivalId);
        }

        private static decimal PromotionBase(GameInstance current)
        {
            return current.gameVariables != null && current.gameVariables.baseCustomerPromotionMultiplier > 0f
                ? (decimal)current.gameVariables.baseCustomerPromotionMultiplier
                : Marketing.PromotionBase;
        }

        // Once per game hour: note each store's setup, close finished days, and
        // refresh spoke targets before the 02:00 truck.
        private static void WatchDemand(string localAppData, GameInstance current)
        {
            try
            {
                var memory = Memory(current);
                var stamp = (current.Day * 24) + current.Hour;
                if (stamp == _demandStamp || current.BuildingRegistrations == null || !TimeAdvanceBridge.SceneSettled())
                {
                    return;
                }

                _demandStamp = stamp;
                foreach (var store in current.BuildingRegistrations)
                {
                    if (DemandStore(store))
                    {
                        ObserveDemand(memory, current, store);
                    }
                }

                SaveMemory(current);
                if (current.Hour < TruckHour && _preTruckDay != current.Day)
                {
                    _preTruckDay = current.Day;
                    SettleBeforeTruck(localAppData, current);
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.WatchDemand.1", "");
            }
        }

        // Called before any schedule or campaign rewrite.
        internal static void ObserveDemand(BuildingRegistration store)
        {
            var current = SaveGameManager.Current;
            if (current == null || !DemandStore(store))
            {
                return;
            }

            try
            {
                ObserveDemand(Memory(current), current, store);
                SaveMemory(current);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.ObserveDemand.1", "");
            }
        }

        private static void ObserveDemand(DemandMemory memory, GameInstance current, BuildingRegistration store)
        {
            var place = Place(store);
            var day = current.Day;
            if (day > 1 && !memory.Knows(place))
            {
                var before = MarketingBridge.SetupOn(store, day - 1);
                if (before.RegisterHours == 0 && store.businessTypeName != BusinessTypes.Gym)
                {
                    // Wait for the first staffed setup to stand in for earlier days.
                    var now = MarketingBridge.SetupOn(store, day);
                    if (now.RegisterHours == 0 && MarketingBridge.HasRegisters(store))
                    {
                        return;
                    }
                }
                else
                {
                    memory.Observe(place, day - 1, before);
                }
            }

            var yesterday = memory.Find(place, day - 1);
            if (yesterday != null && !yesterday.Closed && current.Hour < TruckHour)
            {
                CloseDemand(memory, store, place, day - 1);
            }

            var today = MarketingBridge.SetupOn(store, day);
            memory.Observe(place, day, today);
            if (today.Hours > 0 && today.EndHour < 24 && current.Hour >= today.EndHour)
            {
                CloseDemand(memory, store, place, day);
            }
        }

        private static void CloseDemand(DemandMemory memory, BuildingRegistration store, string place, int day)
        {
            var row = memory.Find(place, day);
            if (row == null || row.Closed)
            {
                return;
            }

            var sold = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in store.orderHistory ?? new List<OrderHistoryEntry>())
            {
                if (entry?.itemSales == null || entry.dayNumber > day || entry.dayNumber < day - DemandMemory.KeepDays)
                {
                    continue;
                }

                foreach (var sale in entry.itemSales)
                {
                    if (sale != null && sale.amountSold > 0 && !string.IsNullOrEmpty(sale.itemName))
                    {
                        sold.Add(sale.itemName);
                    }
                }
            }

            if (store.businessTypeName == BusinessTypes.ClothingStore && sold.Count > 0)
            {
                foreach (var item in Wholesaler.Catalog(store.businessTypeName))
                {
                    sold.Add(item);
                }
            }

            memory.Close(place, day, DemandProjection.DryItems(store.businessTypeName, sold, FixtureCargo(store)));
        }

        private static void ReadHistory(
            BuildingRegistration store,
            int today,
            List<SaleTick> ticks,
            Dictionary<int, IReadOnlyList<HourVisit>> visits)
        {
            foreach (var entry in store.orderHistory ?? new List<OrderHistoryEntry>())
            {
                if (entry?.itemSales == null || entry.dayNumber < today - DemandMemory.KeepDays)
                {
                    continue;
                }

                foreach (var sale in entry.itemSales)
                {
                    if (sale != null && sale.amountSold > 0 && !string.IsNullOrEmpty(sale.itemName))
                    {
                        ticks.Add(new SaleTick(sale.itemName, entry.dayNumber, sale.amountSold));
                    }
                }

                var hours = new List<HourVisit>();
                if (entry.hourReports != null)
                {
                    foreach (var visit in entry.hourReports)
                    {
                        if (visit != null)
                        {
                            hours.Add(new HourVisit(visit.hour, visit.customers));
                        }
                    }
                }

                visits[entry.dayNumber] = hours;
            }
        }

        // The burn every supply consumer plans from.
        private static void ReadProjected(GameInstance current, List<GoodsNeed> needs, List<DailyUnits> sales)
        {
            ReadStores(current, needs, sales);
            if (current.BuildingRegistrations == null || sales.Count == 0)
            {
                return;
            }

            try
            {
                var memory = Memory(current);
                var basis = PromotionBase(current);
                foreach (var store in current.BuildingRegistrations)
                {
                    if (!DemandStore(store))
                    {
                        continue;
                    }

                    var place = Place(store);
                    if (!sales.Exists(row => row.Store == place))
                    {
                        continue;
                    }

                    ObserveDemand(memory, current, store);
                    var ticks = new List<SaleTick>();
                    var visits = new Dictionary<int, IReadOnlyList<HourVisit>>();
                    ReadHistory(store, current.Day, ticks, visits);
                    DemandProjection.ProjectStore(
                        sales, memory, place, ticks, visits, MarketingBridge.SetupOn(store, current.Day), basis);
                }

                SaveMemory(current);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.ReadProjected.1", "");
            }
        }

        internal static SupplyRunway? RunwayFor(BuildingRegistration store)
        {
            var current = SaveGameManager.Current;
            if (current == null
                || !DemandStore(store)
                || store.businessTypeName == BusinessTypes.Gym)
            {
                return null;
            }

            try
            {
                var memory = Memory(current);
                var stamp = (current.Day * 24) + current.Hour;
                if (stamp != _runwayStamp)
                {
                    _runwayStamp = stamp;
                    Runways.Clear();
                }

                var place = Place(store);
                if (!Runways.TryGetValue(place, out var runway))
                {
                    runway = BuildRunway(memory, current, store, place);
                    Runways[place] = runway;
                }

                return runway;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.RunwayFor.1", "");
                return null;
            }
        }

        private static SupplyRunway? BuildRunway(DemandMemory memory, GameInstance current, BuildingRegistration store, string place)
        {
            var importHub = FindOwnedWarehouse(current);
            if (importHub == null)
            {
                return null;
            }

            // Only SKUs a hub route supplies can be pre-ordered.
            var routed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var stop in Plans(current))
            {
                if (stop != null
                    && stop.Day == null
                    && stop.Destination == place
                    && DemandProjection.ImporterOnly(store.businessTypeName, stop.Item))
                {
                    routed.Add(stop.Item);
                }
            }

            if (routed.Count == 0)
            {
                return null;
            }

            ObserveDemand(memory, current, store);
            SaveMemory(current);
            var live = MarketingBridge.SetupOn(store, current.Day);
            var ticks = new List<SaleTick>();
            var visits = new Dictionary<int, IReadOnlyList<HourVisit>>();
            ReadHistory(store, current.Day, ticks, visits);
            var cargo = FixtureCargo(store);
            var holds = Holds(current);
            var importKey = WarehouseKey(importHub);
            var typed = FindTypedHub(current, store.businessTypeName);
            var stock = new List<RunwayStock>();
            foreach (var item in routed)
            {
                cargo.TryGetValue(item, out var onShelf);
                var hub = HoldAmount(holds, importKey, importHub, item);
                if (typed != null && !ReferenceEquals(typed, importHub))
                {
                    hub += HoldAmount(holds, WarehouseKey(typed), typed, item);
                }

                stock.Add(new RunwayStock(item, onShelf, hub, DemandProjection.History(memory, place, item, ticks, visits, live)));
            }

            return new SupplyRunway(
                stock,
                DemandProjection.RunwayDays(current.Day, current.Hour),
                live,
                PromotionBase(current),
                current.Hour >= TruckHour);
        }

        internal static void QueueCapacity(BuildingRegistration store, StoreSetup? queued)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var place = Place(store);
            Memory(current).QueueCapacity(place, queued);
            SaveMemory(current);
            Runways.Remove(place);
        }

        internal static string RunwaySkip(BuildingRegistration store, string closed, int day)
        {
            var current = SaveGameManager.Current;
            if (current == null || !DemandStore(store))
            {
                return closed;
            }

            var memory = Memory(current);
            var place = Place(store);
            return MarketingMiss.RunwaySkip(closed, memory.QueuedPromo(place), memory.PromoUntil(place), day);
        }

        private static void AttachRunway(MarketingStoreFacts facts, string street, int number)
        {
            var current = SaveGameManager.Current;
            if (current == null || facts.AlreadyActive || !facts.Open || !facts.Staffed)
            {
                return;
            }

            var store = FindRented(current, street, number);
            if (store != null)
            {
                facts.Runway = RunwayFor(store);
            }
        }

        private static void TrackRunwayHolds(GameInstance current, List<MarketingStoreFacts> owned, List<MarketingStoreFacts> pending)
        {
            var memory = Memory(current);
            foreach (var facts in owned)
            {
                if (facts == null)
                {
                    continue;
                }

                if (facts.AlreadyActive)
                {
                    memory.ClearPromo(facts.Place);
                }
                else if (pending.Contains(facts) && (facts.Runway != null || memory.QueuedPromo(facts.Place) > 0))
                {
                    memory.TrackPromo(facts.Place, Marketing.QuoteFor(facts), current.Day, current.Hour);
                }
            }

            SaveMemory(current);
        }

        private static void RefreshSpokes(
            string localAppData,
            GameInstance current,
            IReadOnlyList<GoodsNeed> needs,
            IReadOnlyList<DailyUnits> sales,
            IReadOnlyList<StoreLink>? moving)
        {
            ConnectBridge.Refresh(localAppData, current, needs, sales, moving);
        }

        private static void QueueBeforeSupply(GameInstance current)
        {
            try
            {
                FlagshipOpenBridge.QueueCashiers(current);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.QueueBeforeSupply.1", "");
            }
        }

        private static void SettleBeforeTruck(string localAppData, GameInstance current)
        {
            if (FindOwnedWarehouse(current) == null)
            {
                return;
            }

            // The day roll can land after 02:00. Spoke moves stay on the roll.
            FlagshipOpenBridge.QueueCashiers(current);
            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadProjected(current, needs, sales);
            RefreshSpokes(localAppData, current, needs, sales, null);
        }

        private static void BridgeAfterTruck(string localAppData, GameInstance current)
        {
            if (_openBridgeDay == current.Day)
            {
                return;
            }

            Memory(current);
            _openBridgeDay = current.Day;
            try
            {
                if (OwnedFlagships(current).Count == 0)
                {
                    return;
                }

                var sales = new List<DailyUnits>();
                ReadProjected(current, new List<GoodsNeed>(), sales);
                RestoreFlagshipBags(localAppData, current, Holds(current), sales, "open");
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.BridgeAfterTruck.1", "");
            }
        }
    }
}
