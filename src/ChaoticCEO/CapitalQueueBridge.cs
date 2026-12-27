using System.Collections.Generic;
using Buildings;

namespace ChaoticCEO
{
    public static class CapitalQueueBridge
    {
        public static CapitalItem? Top(GameInstance current)
        {
            return CapitalQueue.Top(Pending(current));
        }

        public static List<CapitalItem> Pending(GameInstance current)
        {
            var rows = new List<CapitalItem>();
            if (current?.BuildingRegistrations == null)
            {
                return rows;
            }

            var unfitted = false;
            var flagships = 0;
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != RetailFlagship.Type)
                {
                    continue;
                }

                var size = RetailFlagshipBridge.SizeOf(registration);
                var capacity = registration.customerCapacity > 0
                    ? registration.customerCapacity
                    : RetailFlagship.Capacity;
                if (!RetailFlagship.IsFlagshipLot(size, capacity))
                {
                    continue;
                }

                flagships++;
                var storage = RetailFlagshipBridge.CountStorage(registration);
                if (storage < RetailFlagship.StorageFloor(size))
                {
                    unfitted = true;
                    continue;
                }

                var interior = RetailFlagshipBridge.Score(registration);
                if (RetailFlagship.ShouldFit(owned: true, size, storage, interior))
                {
                    unfitted = true;
                }
            }

            var gymHubReady = GymHubReady(current);
            var diploma = CourseBridge.HasDiploma("headquarters");
            if (CapitalQueue.NeedStampDue(unfitted, flagships, gymHubReady, diploma))
            {
                var stampDue = RetailFlagshipBridge.CompetitivePrice()
                    + RetailFlagshipBridge.FinishPrice();
                if (unfitted && stampDue > 0m)
                {
                    rows.Add(new CapitalItem(CapitalQueue.InFlight, "m1-stamp", stampDue));
                }
                else if (flagships == 0
                    && RetailFlagship.ShouldRent(gymHubReady, diploma, flagships)
                    && stampDue > 0m)
                {
                    rows.Add(new CapitalItem(CapitalQueue.Growth, "m1-flagship", stampDue));
                }
            }

            AddFactoryStamp(current, rows);
            return rows;
        }

        private static void AddFactoryStamp(GameInstance current, List<CapitalItem> rows)
        {
            if (current.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != FactoryFit.BusinessType)
                {
                    continue;
                }

                var size = FactoryFitBridge.SizeOf(registration);
                FactoryFitBridge.CountForFit(
                    registration,
                    out var pallets,
                    out var jewelry,
                    out var expensive);
                var fitted = FactoryFit.Fitted(size, pallets, jewelry, expensive);
                var due = FactoryFitBridge.StampPrice(registration);
                if (!CapitalQueue.QueueFactoryStamp(factoryOwned: true, fitted, due))
                {
                    continue;
                }

                var item = CapitalQueue.FactoryStamp(due);
                if (item != null)
                {
                    rows.Add(item);
                }

                return;
            }
        }

        public static decimal DailyProfit(GameInstance current)
        {
            if (current?.financialSummaries == null)
            {
                return 0m;
            }

            foreach (var summary in current.financialSummaries)
            {
                if (summary != null && summary.dayNumber == current.Day - 1)
                {
                    return Money.ProjectedProfit((decimal)summary.totalProfit);
                }
            }

            return 0m;
        }

        public static bool Allow(
            GameInstance current,
            decimal cash,
            decimal reserve,
            decimal cost,
            int spenderTier)
        {
            return CapitalQueue.CanSpend(cash, reserve, cost, Top(current), spenderTier);
        }

        public static void NoteHold(
            string localAppData,
            GameInstance current,
            decimal cash,
            decimal reserve)
        {
            if (string.IsNullOrEmpty(localAppData) || current == null)
            {
                return;
            }

            CapitalQueue.RecordHold(
                localAppData,
                current.Day,
                Top(current),
                CapitalQueue.Available(cash, reserve),
                DailyProfit(current));
        }

        private static bool GymHubReady(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                var size = WarehouseFitBridge.SizeOf(registration);
                var bays = WarehouseRent.FallbackBays(size);
                if (!TypedHub.IsTypedSize(size, bays)
                    || !TypedHub.OwnsHub(registration.BusinessName, BusinessTypes.Gym))
                {
                    continue;
                }

                var pallets = WarehouseFitBridge.CountPallets(registration);
                if (WarehouseFit.Fitted(size, pallets))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
