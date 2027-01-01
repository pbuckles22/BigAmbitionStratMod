using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    // 10.6a.5. After jewelry units exist, hire one Factory Logistics Manager,
    // bind an isFactory plan, send finished jewelry to Jewelrystore Hub, and
    // feed the jewelry flagship shelf. Factories cannot deliver to stores.
    public static class FactoryConnect
    {
        public const string Version = "1.28.5.3";

        public const string JewelryItem = "ba:itemname_expensivejewelry";

        public const string CheapJewelry = "ba:itemname_cheapjewelry";

        public const string PaperBag = "ba:itemname_paperbag";

        public const bool WritesDestinations = true;

        public const string FlagshipType = "ba:businesstype_jewelrystore";

        public const string FlagshipSize = "M1";

        // M1 jewelry flagship opening daily. 1.28.5.3 uncensored cheap jewelry
        // burn was 69 then 71; OpeningDailyGuess 25 covers only about three days.
        public const int JewelryOpeningDaily = 75;

        public const string FlagshipDesign = "Competitive";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string PlanCreateCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.AddPlan";

        public const string PlanAssignCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager";

        public const string DeliveryCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination";

        public const decimal SmartDays = 7m;

        public const decimal SmartBuffer = 1.15m;

        public static IReadOnlyList<string> JewelryCatalog()
        {
            return new[] { CheapJewelry, JewelryItem, PaperBag };
        }

        public static bool PipelineReady(bool factoryProduced)
        {
            return factoryProduced;
        }

        public static bool ShouldRentJewelryHub(bool factoryProduced, bool jewelryHubOwned)
        {
            return factoryProduced && !jewelryHubOwned;
        }

        public static bool ShouldRentJewelryFlagship(bool jewelryHubOwned, bool jewelryFlagshipOwned)
        {
            return jewelryHubOwned && !jewelryFlagshipOwned;
        }

        public static bool CanDeliverToStore()
        {
            return false;
        }

        public static bool IsFactoryDestination(bool jewelryHub, bool retailStore)
        {
            return jewelryHub && !retailStore;
        }

        public static bool Live(int hubUnits, int shelfUnits)
        {
            return hubUnits > 0 && shelfUnits > 0;
        }

        // Expensive jewelry is factory output. Import Hub never holds it, so a
        // short Import Hub feed must not pause the factory→hub route.
        public static bool ImportHubFeeds(string? item)
        {
            return item != JewelryItem;
        }

        public static bool ShouldFillTruck(bool factoryFitted, bool slotFilled)
        {
            return factoryFitted && !slotFilled;
        }

        public static bool ShouldSeedPrice(string? item, decimal currentPrice)
        {
            if (currentPrice > 0m || string.IsNullOrEmpty(item))
            {
                return false;
            }

            foreach (var offer in JewelryCatalog())
            {
                if (offer == item)
                {
                    return true;
                }
            }

            return false;
        }

        public static int SmartTarget(int daily)
        {
            if (daily <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling((double)(SmartDays * SmartBuffer * daily));
        }

        public static LogisticsPick Decide(
            bool factoryProduced,
            bool hqFitted,
            bool hrReady,
            string? hqAddress,
            IReadOnlyList<LogisticsWarehouse>? warehouses,
            IReadOnlyList<LogisticsBind>? binds,
            LogisticsPerson? person,
            int day,
            string? street,
            int number)
        {
            if (!factoryProduced || !hqFitted || !hrReady || string.IsNullOrWhiteSpace(hqAddress))
            {
                return LogisticsPick.None();
            }

            var next = NextFactory(warehouses, binds);
            if (next == null)
            {
                return LogisticsPick.None();
            }

            var taken = Taken(binds);
            var usable = person != null
                && person.Id.Length > 0
                && !taken.Contains(person.Id);

            if (usable && person!.Seated && !person.Candidate)
            {
                return Finish(
                    LogisticsStep.Bind,
                    person.Id,
                    person.Skill,
                    next,
                    day,
                    street ?? "",
                    number,
                    hqAddress ?? "");
            }

            if (usable)
            {
                return Finish(
                    LogisticsStep.Hire,
                    person!.Id,
                    person.Skill,
                    next,
                    day,
                    street ?? "",
                    number,
                    hqAddress ?? "");
            }

            return new LogisticsPick(
                LogisticsStep.Order,
                "",
                next.Street,
                next.Number,
                "",
                "",
                WritesDestinations);
        }

        public static StoreLink HubDestination(
            string? factoryStreet,
            int factoryNumber,
            string? jewelryHub,
            string? hubStreet,
            int hubNumber,
            int daily)
        {
            _ = hubStreet;
            _ = hubNumber;
            var factory = (factoryStreet ?? "") + " " + factoryNumber.ToString(CultureInfo.InvariantCulture);
            return new StoreLink(
                jewelryHub ?? "",
                factory,
                JewelryItem,
                DeliveryCall,
                "",
                SmartTarget(daily > 0 ? daily : 1));
        }

        public static IReadOnlyList<StoreLink> RetailLinks(
            ApiNote? api,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<GoodsNeed>? needs,
            IReadOnlyList<DailyUnits>? sales,
            IReadOnlyList<string>? jewelryStores = null)
        {
            var add = api == null ? "" : api.Call("delivery");
            if (add.Length == 0)
            {
                add = DeliveryCall;
            }

            var allowed = new HashSet<string>(StringComparer.Ordinal);
            if (jewelryStores != null)
            {
                foreach (var store in jewelryStores)
                {
                    if (!string.IsNullOrEmpty(store))
                    {
                        allowed.Add(store);
                    }
                }
            }

            var links = new List<StoreLink>();
            if (needs == null)
            {
                return links;
            }

            foreach (var need in needs)
            {
                if (need == null || need.Item != JewelryItem)
                {
                    continue;
                }

                if (allowed.Count > 0 && !allowed.Contains(need.Store))
                {
                    continue;
                }

                var hub = JewelryHubHold(holds);
                if (hub == null)
                {
                    continue;
                }

                var daily = LatestDaily(sales, need.Store, JewelryItem);
                links.Add(new StoreLink(
                    need.Store,
                    hub.Warehouse,
                    JewelryItem,
                    add,
                    "",
                    SmartTarget(daily > 0 ? daily : 1)));
            }

            return links;
        }

        public static string BoundLine(
            int day,
            string street,
            int number,
            string employee,
            string hqAddress)
        {
            return "factory.bound version=" + Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " hq=" + (hqAddress ?? "")
                + " isFactory=true"
                + " create=" + PlanCreateCall
                + " assign=" + PlanAssignCall;
        }

        public static string HubLine(
            int day,
            string street,
            int number,
            string hub,
            int target)
        {
            return "factory.hub version=" + Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " hub=" + (hub ?? "")
                + " item=" + JewelryItem
                + " target=" + target.ToString(CultureInfo.InvariantCulture)
                + " call=" + DeliveryCall;
        }

        public static string LiveLine(
            int day,
            string street,
            int number,
            int hubUnits,
            int shelfUnits)
        {
            return "factory.live version=" + Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " hub=" + hubUnits.ToString(CultureInfo.InvariantCulture)
                + " shelf=" + shelfUnits.ToString(CultureInfo.InvariantCulture)
                + " item=" + JewelryItem;
        }

        private static LogisticsPick Finish(
            LogisticsStep step,
            string employeeId,
            float skill,
            LogisticsWarehouse factory,
            int day,
            string street,
            int number,
            string hqAddress)
        {
            var hired = step == LogisticsStep.Hire
                ? HiredLine(day, street, number, employeeId, skill, factory.Street, factory.Number)
                : "";
            var bound = step == LogisticsStep.Bind
                ? BoundLine(day, factory.Street, factory.Number, employeeId, hqAddress)
                : "";
            return new LogisticsPick(
                step,
                employeeId,
                factory.Street,
                factory.Number,
                hired,
                bound,
                WritesDestinations);
        }

        private static string HiredLine(
            int day,
            string street,
            int number,
            string employee,
            float skill,
            string warehouseStreet,
            int warehouseNumber)
        {
            return "lm.hired version=" + Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouseStreet ?? "") + " " + warehouseNumber.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
        }

        private static LogisticsWarehouse? NextFactory(
            IReadOnlyList<LogisticsWarehouse>? warehouses,
            IReadOnlyList<LogisticsBind>? binds)
        {
            var bound = BoundKeys(binds);
            LogisticsWarehouse? hit = null;
            if (warehouses == null)
            {
                return null;
            }

            foreach (var warehouse in warehouses)
            {
                if (warehouse == null
                    || !warehouse.Factory
                    || warehouse.Street.Length == 0
                    || warehouse.Number <= 0
                    || bound.Contains(Key(warehouse.Street, warehouse.Number)))
                {
                    continue;
                }

                if (hit == null
                    || warehouse.Number < hit.Number
                    || (warehouse.Number == hit.Number
                        && string.CompareOrdinal(warehouse.Street, hit.Street) < 0))
                {
                    hit = warehouse;
                }
            }

            return hit;
        }

        private static HashSet<string> Taken(IReadOnlyList<LogisticsBind>? binds)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (binds == null)
            {
                return ids;
            }

            foreach (var bind in binds)
            {
                if (bind != null && bind.EmployeeId.Length > 0)
                {
                    ids.Add(bind.EmployeeId);
                }
            }

            return ids;
        }

        private static HashSet<string> BoundKeys(IReadOnlyList<LogisticsBind>? binds)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            if (binds == null)
            {
                return keys;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street.Length > 0
                    && bind.Number > 0
                    && bind.EmployeeId.Length > 0)
                {
                    keys.Add(Key(bind.Street, bind.Number));
                }
            }

            return keys;
        }

        private static WarehouseHold? JewelryHubHold(IReadOnlyList<WarehouseHold>? holds)
        {
            WarehouseHold? named = null;
            WarehouseHold? any = null;
            if (holds == null)
            {
                return null;
            }

            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != JewelryItem || hold.Amount <= 0)
                {
                    continue;
                }

                if (any == null)
                {
                    any = hold;
                }

                if (hold.Warehouse.StartsWith("Jewelrystore Hub", StringComparison.Ordinal))
                {
                    named = hold;
                    break;
                }
            }

            return named ?? any;
        }

        private static int LatestDaily(IReadOnlyList<DailyUnits>? sales, string store, string item)
        {
            var burn = 0;
            var latest = int.MinValue;
            if (sales == null)
            {
                return 0;
            }

            foreach (var day in sales)
            {
                if (day == null || day.Store != store || day.Item != item || !day.Open || day.Units <= 0)
                {
                    continue;
                }

                if (day.Day >= latest)
                {
                    latest = day.Day;
                    burn = day.Units;
                }
            }

            return burn;
        }

        private static string Key(string street, int number)
        {
            return street + " " + number.ToString(CultureInfo.InvariantCulture);
        }
    }
}
