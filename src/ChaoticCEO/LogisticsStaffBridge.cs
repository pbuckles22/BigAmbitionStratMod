using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Buildings;
using Buildings.Office.Headquarters;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class LogisticsStaffBridge
    {
        private static int LastReadyDay;

        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            EnsurePlans(current);
            RepairHours(localAppData, current, hq);
            var warehouseOwned = WarehouseOwned(current);
            var hrReady = HrReady(current, hq);
            var binds = Binds(current);
            var warehouses = Warehouses(current);
            var unseated = HasUnseated(current, hq);
            if (warehouseOwned
                && hrReady
                && LogisticsStaff.HoldSteady(
                    LogisticsStaff.WarehousesReady(warehouses, binds),
                    unseated))
            {
                if (LogisticsStaff.ReadyDue(current.Day, LastReadyDay))
                {
                    LastReadyDay = current.Day;
                    LogisticsStaff.Record(
                        localAppData,
                        LogisticsStaff.Ready(
                            current.Day,
                            hq.StreetName ?? "",
                            hq.StreetNumber,
                            BoundCount(binds)));
                }

                return;
            }

            SeatUnseated(localAppData, current, hq);
            Apply(localAppData, current, hq, assignOnly: false);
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

            EnsurePlans(current);
            var binds = Binds(current);
            var warehouses = Warehouses(current);
            if (LogisticsStaff.HoldSteady(
                LogisticsStaff.WarehousesReady(warehouses, binds),
                unseated: false))
            {
                return;
            }

            Apply(localAppData, current, hq, assignOnly: true);
        }

        private static void Apply(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            bool assignOnly)
        {
            var warehouseOwned = WarehouseOwned(current);
            var hrReady = HrReady(current, hq);
            var binds = Binds(current);
            var warehouses = Warehouses(current);
            var person = Person(current, hq, Taken(binds));
            var hqAddress = (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString();
            var pick = assignOnly
                ? LogisticsStaff.AssignDecide(
                    warehouseOwned,
                    hqFitted: true,
                    hrReady,
                    hqAddress,
                    warehouses,
                    binds,
                    person,
                    current.Day,
                    hq.StreetName,
                    hq.StreetNumber)
                : LogisticsStaff.Decide(
                    warehouseOwned,
                    hqFitted: true,
                    hrReady,
                    hqAddress,
                    warehouses,
                    binds,
                    person,
                    current.Day,
                    hq.StreetName,
                    hq.StreetNumber);

            if (pick.Step == LogisticsStep.None)
            {
                if (warehouseOwned
                    && hrReady
                    && LogisticsStaff.WarehousesReady(warehouses, binds)
                    && LogisticsStaff.ReadyDue(current.Day, LastReadyDay))
                {
                    LastReadyDay = current.Day;
                    LogisticsStaff.Record(
                        localAppData,
                        LogisticsStaff.Ready(
                            current.Day,
                            hq.StreetName ?? "",
                            hq.StreetNumber,
                            BoundCount(binds)));
                }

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
            RepairOne(localAppData, current, hq, hired);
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
            if (!shifted)
            {
                LogisticsStaff.Record(
                    localAppData,
                    LogisticsStaff.SeatMiss(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        hired.id,
                        "shift=0"));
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

            var plan = OpenPlan(current, pick.WarehouseStreet, pick.WarehouseNumber);
            if (plan == null)
            {
                // LogisticsManagersPlanList.AddPlan
                // (.decompiled/.../LogisticsManagersPlanList.cs:236-248).
                plan = new LogisticsManagerPlan
                {
                    headquartersAddress = hq.Address,
                    isFactory = false,
                    targetAddress = new Address(pick.WarehouseStreet, pick.WarehouseNumber),
                    destinations = new List<LogisticsManagerPlanDestination>(),
                };
                current.logisticsManagerPlans.Add(plan);
            }
            else
            {
                plan.headquartersAddress = hq.Address;
                plan.isFactory = false;
                // LogisticsManagerPlanUI.OnChangedWarehouse writes targetAddress
                // (.decompiled/.../LogisticsManagerPlanUI.cs:210-225).
                plan.targetAddress = new Address(pick.WarehouseStreet, pick.WarehouseNumber);
            }

            // LogisticsManagersPlanList.ChangeLogisticsManager writes assignedEmployeeId
            // (.decompiled/.../LogisticsManagersPlanList.cs:194-197).
            plan.assignedEmployeeId = pick.EmployeeId;
            SaveGameManager.MarkChange();
            LogisticsStaff.Record(localAppData, pick.BoundLine);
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

        private static void RepairHours(string localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current.EmployeeInstances == null)
            {
                return;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(LogisticsStaff.Skill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq))
                {
                    continue;
                }

                RepairOne(localAppData, current, hq, employee);
            }
        }

        private static void RepairOne(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            EmployeeInstance employee)
        {
            if (hq.scheduleDays == null || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.UpdateWeeklyHoursAndDays(hq.scheduleDays);
            if (!LogisticsStaff.NeedsHourRepair(employee.assignedWeeklyHours)
                && HoursMatch(hq, employee.id))
            {
                LogisticsStaff.Record(
                    localAppData,
                    LogisticsStaff.Hours(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        employee.id,
                        employee.assignedWeeklyHours));
                return;
            }

            var changed = false;
            foreach (var day in hq.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null || shift.employeeId != employee.id)
                    {
                        continue;
                    }

                    if (shift.startingHour != LogisticsStaff.HqFromHour
                        || shift.endingHour != LogisticsStaff.HqToHour)
                    {
                        shift.startingHour = LogisticsStaff.HqFromHour;
                        shift.endingHour = LogisticsStaff.HqToHour;
                        changed = true;
                    }
                }
            }

            employee.UpdateWeeklyHoursAndDays(hq.scheduleDays);
            if (changed)
            {
                SaveGameManager.MarkChange();
            }

            if (LogisticsStaff.FullTimeMet(employee.assignedWeeklyHours))
            {
                LogisticsStaff.Record(
                    localAppData,
                    LogisticsStaff.Hours(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        employee.id,
                        employee.assignedWeeklyHours));
            }
        }

        private static bool HoursMatch(BuildingRegistration hq, string employeeId)
        {
            if (hq.scheduleDays == null)
            {
                return false;
            }

            var saw = false;
            foreach (var day in hq.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null || shift.employeeId != employeeId)
                    {
                        continue;
                    }

                    saw = true;
                    if (shift.startingHour != LogisticsStaff.HqFromHour
                        || shift.endingHour != LogisticsStaff.HqToHour)
                    {
                        return false;
                    }
                }
            }

            return saw;
        }

        private static void SeatUnseated(string localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current.EmployeeInstances == null)
            {
                return;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(LogisticsStaff.Skill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq)
                    || employee.IsAssignedToAnyWorkShift())
                {
                    continue;
                }

                var open = HrStaffBridge.OpenDesk(hq);
                var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, employee, open);
                RepairOne(localAppData, current, hq, employee);
                LogisticsStaff.Record(
                    localAppData,
                    LogisticsStaff.Seated(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        employee.id,
                        shifted,
                        open));
            }
        }

        private static LogisticsPerson? Person(
            GameInstance current,
            BuildingRegistration hq,
            HashSet<string> taken)
        {
            if (current.EmployeeInstances != null)
            {
                EmployeeInstance? unseated = null;
                foreach (var employee in current.EmployeeInstances)
                {
                    if (employee == null
                        || employee.IsCandidate
                        || string.IsNullOrEmpty(employee.id)
                        || taken.Contains(employee.id)
                        || !employee.HasSkill(LogisticsStaff.Skill)
                        || !HrStaffBridge.Same(employee.assignedAddress, hq))
                    {
                        continue;
                    }

                    if (employee.IsAssignedToAnyWorkShift())
                    {
                        return new LogisticsPerson(
                            employee.id,
                            employee.GetSkillValue(LogisticsStaff.Skill),
                            candidate: false,
                            seated: true);
                    }

                    if (unseated == null)
                    {
                        unseated = employee;
                    }
                }

                if (unseated != null)
                {
                    return new LogisticsPerson(
                        unseated.id,
                        unseated.GetSkillValue(LogisticsStaff.Skill),
                        candidate: false,
                        seated: false);
                }
            }

            var candidate = Candidate(current, hq);
            if (candidate == null)
            {
                return null;
            }

            return new LogisticsPerson(
                candidate.id,
                candidate.GetSkillValue(LogisticsStaff.Skill),
                candidate: true,
                seated: false);
        }

        private static bool HasUnseated(GameInstance current, BuildingRegistration hq)
        {
            if (current.EmployeeInstances == null)
            {
                return false;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(LogisticsStaff.Skill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq))
                {
                    continue;
                }

                if (!employee.IsAssignedToAnyWorkShift())
                {
                    return true;
                }
            }

            return false;
        }

        private static EmployeeInstance? Candidate(GameInstance current, BuildingRegistration hq)
        {
            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null
                    || string.IsNullOrEmpty(candidate.id)
                    || !candidate.HasSkill(LogisticsStaff.Skill)
                    || !HrStaffBridge.Same(candidate.assignedAddress, hq)
                    || !AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(LogisticsStaff.Skill)))
                {
                    continue;
                }

                return candidate;
            }

            return null;
        }

        private static List<LogisticsWarehouse> Warehouses(GameInstance current)
        {
            var rows = new List<LogisticsWarehouse>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                var factory = registration.businessTypeName == "ba:businesstype_factory";
                if (registration.businessTypeName != BusinessTypes.Warehouse && !factory)
                {
                    continue;
                }

                rows.Add(new LogisticsWarehouse(
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    factory));
            }

            return rows;
        }

        private static List<LogisticsBind> Binds(GameInstance current)
        {
            var rows = new List<LogisticsBind>();
            if (current.logisticsManagerPlans == null)
            {
                return rows;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || plan.isFactory || plan.targetAddress == null)
                {
                    continue;
                }

                var street = plan.targetAddress.streetName ?? "";
                var number = plan.targetAddress.streetNumber;
                if (street.Length == 0 || number <= 0)
                {
                    continue;
                }

                rows.Add(new LogisticsBind(street, number, plan.assignedEmployeeId ?? ""));
            }

            return rows;
        }

        private static LogisticsManagerPlan? OpenPlan(GameInstance current, string street, int number)
        {
            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || plan.isFactory || plan.targetAddress == null)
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

        private static void EnsurePlans(GameInstance current)
        {
            if (current.logisticsManagerPlans == null)
            {
                current.logisticsManagerPlans = new List<LogisticsManagerPlan>();
            }
        }

        private static BuildingRegistration? FittedHq(GameInstance current)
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
                    && registration.businessTypeName == BusinessTypes.Headquarters
                    && HqGate.BlueprintFitted(StoreOpsBridge.HasItems(registration)))
                {
                    return registration;
                }
            }

            return null;
        }

        private static int BoundCount(List<LogisticsBind> binds)
        {
            var count = 0;
            foreach (var bind in binds)
            {
                if (bind.EmployeeId.Length > 0 && bind.Street.Length > 0 && bind.Number > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static HashSet<string> Taken(List<LogisticsBind> binds)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var bind in binds)
            {
                if (bind.EmployeeId.Length > 0)
                {
                    ids.Add(bind.EmployeeId);
                }
            }

            return ids;
        }

        private static bool WarehouseOwned(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Warehouse)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HrReady(GameInstance current, BuildingRegistration hq)
        {
            if (current.hrManagerPlans != null)
            {
                foreach (var plan in current.hrManagerPlans)
                {
                    if (plan != null
                        && plan.headquartersAddress == hq.Address
                        && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
