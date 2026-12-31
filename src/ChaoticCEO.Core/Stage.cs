using System.Collections.Generic;

namespace ChaoticCEO
{
    public static class Stage
    {
        public const int Starter = 1;

        public const int Scale = 2;

        public const int Warehouse = 3;

        public const int Endgame = 4;

        public const decimal Stage2Cash = 150000m;

        public const int Stage2Stores = 3;

        public const int Stage3Supplied = 5;

        public const decimal Stage4Cash = 2000000m;

        public static int Decide(
            int day,
            decimal cash,
            int goodsStores,
            int suppliedStores,
            int warehouses,
            int emptySlots,
            int plans)
        {
            return Decide(
                day,
                cash,
                goodsStores,
                suppliedStores,
                warehouses,
                emptySlots,
                plans,
                null);
        }

        public static int Decide(
            int day,
            decimal cash,
            int goodsStores,
            int suppliedStores,
            int warehouses,
            int emptySlots,
            int plans,
            StageThresholds? thresholds)
        {
            _ = day;
            _ = warehouses;
            var stage4Cash = thresholds == null ? Stage4Cash : thresholds.Stage4Cash;
            var stage3Supplied = thresholds == null ? Stage3Supplied : thresholds.Stage3Supplied;
            var stage2Cash = thresholds == null ? Stage2Cash : thresholds.Stage2Cash;
            var stage2Stores = thresholds == null ? Stage2Stores : thresholds.Stage2Stores;
            if (goodsStores < 1)
            {
                return Starter;
            }

            if (cash >= stage4Cash && suppliedStores == goodsStores && emptySlots == 0)
            {
                return Endgame;
            }

            if (plans > 0 && suppliedStores >= stage3Supplied)
            {
                return Warehouse;
            }

            if (cash >= stage2Cash && goodsStores >= stage2Stores)
            {
                return Scale;
            }

            return Starter;
        }

        public static int Read(
            int day,
            decimal cash,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DeliveryStop>? stops,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<GarageSlot>? slots)
        {
            var goods = new HashSet<string>();
            if (needs != null)
            {
                foreach (var need in needs)
                {
                    if (need != null && need.Store.Length > 0)
                    {
                        goods.Add(need.Store);
                    }
                }
            }

            var linked = new HashSet<string>();
            var homes = new HashSet<string>();
            if (stops != null)
            {
                foreach (var stop in stops)
                {
                    if (stop == null || stop.Destination.Length == 0)
                    {
                        continue;
                    }

                    if (stop.Warehouse.Length > 0)
                    {
                        homes.Add(stop.Warehouse);
                    }

                    linked.Add(stop.Destination);
                }
            }

            var supplied = 0;
            foreach (var store in goods)
            {
                if (linked.Contains(store))
                {
                    supplied++;
                }
            }

            var warehouses = new HashSet<string>();
            if (holds != null)
            {
                foreach (var hold in holds)
                {
                    if (hold != null && hold.Warehouse.Length > 0)
                    {
                        warehouses.Add(hold.Warehouse);
                    }
                }
            }

            return Decide(day, cash, goods.Count, supplied, warehouses.Count, EmptySlots(slots), homes.Count);
        }

        private static int EmptySlots(IReadOnlyList<GarageSlot>? slots)
        {
            var count = 0;
            if (slots == null)
            {
                return count;
            }

            foreach (var slot in slots)
            {
                if (slot != null && !slot.Filled && slot.Warehouse.Length > 0 && slot.Index > 0)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
