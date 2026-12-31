using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Buildings.Office.Headquarters;
using Entities;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    // 10.6a.5. Live Factory LM plan (isFactory=true), hub destination, and
    // factory.live evidence after the jewelry hub and retail shelf both hold stock.
    public static class FactoryConnectBridge
    {
        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            if (!FactoryConnect.PipelineReady(FactoryProduced(current)))
            {
                return;
            }

            EnsurePlans(current);
            var binds = AllBinds(current);
            var factories = Factories(current);
            var person = Person(current, hq, Taken(binds));
            var hqAddress = (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString();
            var pick = FactoryConnect.Decide(
                factoryProduced: true,
                hqFitted: true,
                HrReady(current, hq),
                hqAddress,
                factories,
                FactoryBinds(current),
                person,
                current.Day,
                hq.StreetName,
                hq.StreetNumber);

            if (pick.Step == LogisticsStep.None)
            {
                WriteHubRoute(localAppData, current);
                RecordLive(localAppData, current);
                return;
            }

            if (pick.Step == LogisticsStep.Order)
            {
                AgencyHireBridge.Ready(localAppData, hq, LogisticsStaff.Skill, "hq-lm", out _);
                return;
            }

            if (pick.Step == LogisticsStep.Bind)
            {
                Bind(localAppData, current, hq, pick);
                WriteHubRoute(localAppData, current);
                RecordLive(localAppData, current);
                return;
            }

            var hired = Hire(localAppData, current, hq, person);
            if (hired == null || string.IsNullOrEmpty(hired.id))
            {
                return;
            }

            hired.assignedAddress = hq.Address;
            var open = HrStaffBridge.OpenDesk(hq);
            var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, hired, open);
            SaveGameManager.MarkChange();
            LogisticsStaff.Record(localAppData, pick.HiredLine);
            LogisticsStaff.Record(
                localAppData,
                LogisticsStaff.Seated(
                    current.Day,
                    hq.StreetName ?? "",
                    hq.StreetNumber,
                    hired.id,
                    shifted,
                    open));
        }

        public static void AssignLive(string? localAppData, GameInstance current)
        {
            if (current == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var hq = FittedHq(current);
            if (hq == null)
            {
                return;
            }

            Advance(localAppData, current, hq);
        }

        public static bool FactoryProduced(GameInstance current)
        {
            var factory = FindFactory(current);
            return factory != null && JewelryOnHand(factory) > 0;
        }

        public static int JewelryOnHand(BuildingRegistration? building)
        {
            if (building == null)
            {
                return 0;
            }

            try
            {
                return BuildingHelper.CountResourcesInPallets(building.Address, FactoryConnect.JewelryItem);
            }
            catch (Exception)
            {
                try
                {
                    return BuildingHelper.CountTotalResourcesInStock(building, FactoryConnect.JewelryItem);
                }
                catch (Exception)
                {
                    return 0;
                }
            }
        }

        public static int ShelfJewelry(BuildingRegistration? store)
        {
            if (store == null)
            {
                return 0;
            }

            try
            {
                return BuildingHelper.CountTotalResourcesInStock(store, FactoryConnect.JewelryItem);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void Bind(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            LogisticsPick pick)
        {
            if (string.IsNullOrEmpty(pick.EmployeeId)
                || string.IsNullOrEmpty(pick.WarehouseStreet)
                || pick.WarehouseNumber <= 0)
            {
                return;
            }

            var plan = OpenFactoryPlan(current, pick.WarehouseStreet, pick.WarehouseNumber);
            if (plan == null)
            {
                // LogisticsManagersPlanList.AddPlan sets isFactory from the factory tab
                // (.decompiled/.../LogisticsManagersPlanList.cs:236-248).
                plan = new LogisticsManagerPlan
                {
                    headquartersAddress = hq.Address,
                    isFactory = true,
                    targetAddress = new Address(pick.WarehouseStreet, pick.WarehouseNumber),
                    destinations = new List<LogisticsManagerPlanDestination>(),
                };
                current.logisticsManagerPlans.Add(plan);
            }
            else
            {
                plan.headquartersAddress = hq.Address;
                plan.isFactory = true;
                plan.targetAddress = new Address(pick.WarehouseStreet, pick.WarehouseNumber);
            }

            plan.assignedEmployeeId = pick.EmployeeId;
            SaveGameManager.MarkChange();
            Record(localAppData, pick.BoundLine);
        }

        private static void WriteHubRoute(string localAppData, GameInstance current)
        {
            var factory = FindFactory(current);
            var hub = FindJewelryHub(current);
            if (factory == null || hub == null)
            {
                return;
            }

            var plan = FactoryPlan(current, factory.StreetName ?? "", factory.StreetNumber);
            if (plan == null || string.IsNullOrEmpty(plan.assignedEmployeeId))
            {
                return;
            }

            if (plan.destinations == null)
            {
                plan.destinations = new List<LogisticsManagerPlanDestination>();
            }

            LogisticsManagerPlanDestination? dest = null;
            foreach (var row in plan.destinations)
            {
                if (row?.deliveryTargetAddress != null
                    && row.deliveryTargetAddress.streetName == hub.StreetName
                    && row.deliveryTargetAddress.streetNumber == hub.StreetNumber)
                {
                    dest = row;
                    break;
                }
            }

            var daily = 30;
            var link = FactoryConnect.HubDestination(
                factory.StreetName,
                factory.StreetNumber,
                hub.BusinessName,
                hub.StreetName,
                hub.StreetNumber,
                daily);
            if (dest == null)
            {
                dest = new LogisticsManagerPlanDestination
                {
                    isUiCollapsed = false,
                    deliveryTargetAddress = new Address(hub.StreetName, hub.StreetNumber),
                    stockTargets = new List<ItemAmountTarget>(),
                };
                plan.destinations.Add(dest);
            }

            if (dest.stockTargets == null)
            {
                dest.stockTargets = new List<ItemAmountTarget>();
            }

            var wrote = false;
            foreach (var row in dest.stockTargets)
            {
                if (row != null && row.itemName == FactoryConnect.JewelryItem)
                {
                    row.targetAmount = link.Target;
                    wrote = true;
                    break;
                }
            }

            if (!wrote)
            {
                dest.stockTargets.Add(new ItemAmountTarget(FactoryConnect.JewelryItem, link.Target));
            }

            SaveGameManager.MarkChange();
            Record(
                localAppData,
                FactoryConnect.HubLine(
                    current.Day,
                    factory.StreetName ?? "",
                    factory.StreetNumber,
                    hub.BusinessName ?? "",
                    link.Target));
        }

        private static void RecordLive(string localAppData, GameInstance current)
        {
            var factory = FindFactory(current);
            var hub = FindJewelryHub(current);
            var store = FindJewelryFlagship(current);
            if (factory == null || hub == null || store == null)
            {
                return;
            }

            var hubUnits = JewelryOnHand(hub);
            var shelfUnits = ShelfJewelry(store);
            if (!FactoryConnect.Live(hubUnits, shelfUnits))
            {
                return;
            }

            Record(
                localAppData,
                FactoryConnect.LiveLine(
                    current.Day,
                    factory.StreetName ?? "",
                    factory.StreetNumber,
                    hubUnits,
                    shelfUnits));
        }

        private static void Record(string? localAppData, string? line)
        {
            if (string.IsNullOrEmpty(line) || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
        }

        private static EmployeeInstance? Hire(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            LogisticsPerson? person)
        {
            if (person != null && !person.Candidate)
            {
                return HrStaffBridge.Find(current, person.Id);
            }

            return AgencyHireBridge.Claim(localAppData, hq, LogisticsStaff.Skill, "hq-lm");
        }

        private static LogisticsPerson? Person(
            GameInstance current,
            BuildingRegistration hq,
            HashSet<string> taken)
        {
            if (current.EmployeeInstances != null)
            {
                foreach (var employee in current.EmployeeInstances)
                {
                    if (employee == null
                        || employee.IsCandidate
                        || string.IsNullOrEmpty(employee.id)
                        || taken.Contains(employee.id)
                        || !employee.HasSkill(LogisticsStaff.Skill)
                        || !HrStaffBridge.Same(employee.assignedAddress, hq)
                        || !employee.IsAssignedToAnyWorkShift())
                    {
                        continue;
                    }

                    return new LogisticsPerson(
                        employee.id,
                        employee.GetSkillValue(LogisticsStaff.Skill),
                        candidate: false,
                        seated: true);
                }
            }

            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null
                    || string.IsNullOrEmpty(candidate.id)
                    || taken.Contains(candidate.id)
                    || !candidate.HasSkill(LogisticsStaff.Skill)
                    || !HrStaffBridge.Same(candidate.assignedAddress, hq)
                    || !AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(LogisticsStaff.Skill)))
                {
                    continue;
                }

                return new LogisticsPerson(
                    candidate.id,
                    candidate.GetSkillValue(LogisticsStaff.Skill),
                    candidate: true,
                    seated: false);
            }

            return null;
        }

        private static List<LogisticsWarehouse> Factories(GameInstance current)
        {
            var rows = new List<LogisticsWarehouse>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != BusinessTypes.Factory)
                {
                    continue;
                }

                rows.Add(new LogisticsWarehouse(
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    factory: true));
            }

            return rows;
        }

        private static List<LogisticsBind> FactoryBinds(GameInstance current)
        {
            var rows = new List<LogisticsBind>();
            if (current.logisticsManagerPlans == null)
            {
                return rows;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || !plan.isFactory || plan.targetAddress == null)
                {
                    continue;
                }

                rows.Add(new LogisticsBind(
                    plan.targetAddress.streetName ?? "",
                    plan.targetAddress.streetNumber,
                    plan.assignedEmployeeId ?? ""));
            }

            return rows;
        }

        private static List<LogisticsBind> AllBinds(GameInstance current)
        {
            var rows = new List<LogisticsBind>();
            if (current.logisticsManagerPlans == null)
            {
                return rows;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan?.targetAddress == null)
                {
                    continue;
                }

                rows.Add(new LogisticsBind(
                    plan.targetAddress.streetName ?? "",
                    plan.targetAddress.streetNumber,
                    plan.assignedEmployeeId ?? ""));
            }

            return rows;
        }

        private static HashSet<string> Taken(IReadOnlyList<LogisticsBind> binds)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var bind in binds)
            {
                if (bind != null && bind.EmployeeId.Length > 0)
                {
                    ids.Add(bind.EmployeeId);
                }
            }

            return ids;
        }

        private static LogisticsManagerPlan? OpenFactoryPlan(GameInstance current, string street, int number)
        {
            if (current.logisticsManagerPlans == null)
            {
                return null;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || !plan.isFactory || plan.targetAddress == null)
                {
                    continue;
                }

                if (plan.targetAddress.streetName == street
                    && plan.targetAddress.streetNumber == number
                    && string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    return plan;
                }
            }

            return null;
        }

        private static LogisticsManagerPlan? FactoryPlan(GameInstance current, string street, int number)
        {
            if (current.logisticsManagerPlans == null)
            {
                return null;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || !plan.isFactory || plan.targetAddress == null)
                {
                    continue;
                }

                if (plan.targetAddress.streetName == street
                    && plan.targetAddress.streetNumber == number)
                {
                    return plan;
                }
            }

            return null;
        }

        private static BuildingRegistration? FindFactory(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Factory)
                {
                    return registration;
                }
            }

            return null;
        }

        public static BuildingRegistration? FindJewelryHub(GameInstance current)
        {
            if (current?.BuildingRegistrations == null)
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

                if (TypedHub.OwnsHub(registration.BusinessName, BusinessTypes.JewelryStore))
                {
                    return registration;
                }
            }

            return null;
        }

        public static BuildingRegistration? FindJewelryFlagship(GameInstance current)
        {
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.JewelryStore)
                {
                    return registration;
                }
            }

            return null;
        }

        private static void EnsurePlans(GameInstance current)
        {
            if (current.logisticsManagerPlans == null)
            {
                current.logisticsManagerPlans = new List<LogisticsManagerPlan>();
            }
        }

        private static bool HrReady(GameInstance current, BuildingRegistration hq)
        {
            if (current.hrManagerPlans == null)
            {
                return false;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null
                    && plan.headquartersAddress == hq.Address
                    && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    return true;
                }
            }

            return false;
        }

        private static BuildingRegistration? FittedHq(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Headquarters
                    && HqGate.BlueprintFitted(StoreOpsBridge.HasItems(registration)))
                {
                    return registration;
                }
            }

            return null;
        }
    }
}
