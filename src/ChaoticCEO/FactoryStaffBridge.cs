using System;
using System.Collections.Generic;
using BigAmbitions.DayNightCycle;
using Buildings.Office.Headquarters;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    // 10.6a.4. Live 0-24 factory hours, four 6h jewelry-station shifts,
    // HQ HR bind at target 100, and pallet jewelry count.
    public static class FactoryStaffBridge
    {
        public static string? Live(string localAppData, GameInstance current, BuildingRegistration factory)
        {
            if (current == null || factory == null || string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            try
            {
                var fitted = FactoryFitBridge.Fitted(factory);
                var rawBound = FactoryFitBridge.Pier7Bound(current);
                if (!FactoryStaff.ShouldStaff(fitted, rawBound))
                {
                    return null;
                }

                EnsureHours(factory);
                var hoursOpen = HoursOpen(factory);
                var stationId = JewelryStationId(factory);
                if (string.IsNullOrEmpty(stationId))
                {
                    return FactoryStaff.Miss(localAppData, current.Day, "station");
                }

                var windows = FactoryStaff.StationWindows();
                var seated = 0;
                var minSkill = 100;
                for (var i = 0; i < windows.Length; i++)
                {
                    if (!HireShift(localAppData, factory, stationId, windows[i], out var skill, out var reason))
                    {
                        if (reason == "agency")
                        {
                            return null;
                        }

                        return FactoryStaff.Miss(localAppData, current.Day, reason);
                    }

                    seated++;
                    if (skill < minSkill)
                    {
                        minSkill = skill;
                    }
                }

                BindHr(current, factory);
                var bound = BoundCount(current, factory);
                var target = PlanTarget(current);
                if (!FactoryStaff.Staffed(
                    hoursOpen,
                    seated,
                    FactoryStaff.ShiftHours,
                    FactoryStaff.WeeklyHours,
                    bound,
                    target))
                {
                    return null;
                }

                var staffed = FactoryStaff.Record(
                    localAppData,
                    current.Day,
                    factory.StreetName ?? "",
                    factory.StreetNumber,
                    seated,
                    windows.Length,
                    "0-24",
                    FactoryStaff.WeeklyHours,
                    bound,
                    target);

                var units = JewelryOnHand(factory);
                if (FactoryStaff.Produced(units))
                {
                    return FactoryStaff.RecordProduced(
                        localAppData,
                        current.Day,
                        factory.StreetName ?? "",
                        factory.StreetNumber,
                        units,
                        minSkill);
                }

                return staffed;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FactoryStaffBridge.Live.1", factory.StreetName ?? "");
                return FactoryStaff.Miss(localAppData, current.Day, "exception");
            }
        }

        public static bool HoursOpen(BuildingRegistration factory)
        {
            if (factory?.scheduleDays == null)
            {
                return false;
            }

            var openDays = 0;
            var openHour = -1;
            var closeHour = -1;
            foreach (var day in factory.scheduleDays)
            {
                if (day == null || !day.isOpen || day.openingHourSlots == null || day.openingHourSlots.Count == 0)
                {
                    continue;
                }

                var slot = day.openingHourSlots[0];
                if (slot == null)
                {
                    continue;
                }

                openDays++;
                if (openHour < 0)
                {
                    openHour = slot.startingHour;
                    closeHour = slot.endingHour;
                }
                else if (slot.startingHour != openHour || slot.endingHour != closeHour)
                {
                    return false;
                }
            }

            return FactoryStaff.HoursOpen(openDays, openHour, closeHour, factory.temporarilyClosed);
        }

        private static void EnsureHours(BuildingRegistration factory)
        {
            if (HoursOpen(factory) && factory.scheduleDays != null && factory.scheduleDays.Count > 0)
            {
                factory.TemporarilyClose(false);
                return;
            }

            var kept = CollectShifts(factory);
            factory.scheduleDays = Week();
            RestoreShifts(factory, kept);
            factory.TemporarilyClose(false);
            SaveGameManager.MarkChange();
        }

        private static List<ScheduleDay> Week()
        {
            var ordered = new[]
            {
                DayOfWeekOrdered.Monday,
                DayOfWeekOrdered.Tuesday,
                DayOfWeekOrdered.Wednesday,
                DayOfWeekOrdered.Thursday,
                DayOfWeekOrdered.Friday,
                DayOfWeekOrdered.Saturday,
                DayOfWeekOrdered.Sunday,
            };
            var days = new List<ScheduleDay>();
            for (var i = 0; i < ordered.Length; i++)
            {
                days.Add(new ScheduleDay
                {
                    day = ordered[i],
                    isOpen = true,
                    openingHourSlots = new List<OpeningHourSlot>
                    {
                        new OpeningHourSlot(FactoryStaff.OpenHour, FactoryStaff.CloseHour),
                    },
                    workShifts = new List<WorkShift>(),
                });
            }

            return days;
        }

        private static Dictionary<DayOfWeekOrdered, List<WorkShift>> CollectShifts(BuildingRegistration factory)
        {
            var kept = new Dictionary<DayOfWeekOrdered, List<WorkShift>>();
            if (factory.scheduleDays == null)
            {
                return kept;
            }

            foreach (var day in factory.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                var copy = new List<WorkShift>();
                foreach (var shift in day.workShifts)
                {
                    if (shift != null)
                    {
                        copy.Add(shift);
                    }
                }

                kept[day.day] = copy;
            }

            return kept;
        }

        private static void RestoreShifts(
            BuildingRegistration factory,
            Dictionary<DayOfWeekOrdered, List<WorkShift>> kept)
        {
            if (factory.scheduleDays == null || kept.Count == 0)
            {
                return;
            }

            foreach (var day in factory.scheduleDays)
            {
                if (day == null || !kept.TryGetValue(day.day, out var shifts) || shifts == null)
                {
                    continue;
                }

                if (day.workShifts == null)
                {
                    day.workShifts = new List<WorkShift>();
                }

                foreach (var shift in shifts)
                {
                    day.AddWorkShift(new WorkShift
                    {
                        startingHour = shift.startingHour,
                        endingHour = shift.endingHour,
                        employeeId = shift.employeeId,
                        itemInstanceId = shift.itemInstanceId,
                        type = shift.type,
                    });
                }
            }
        }

        private static string JewelryStationId(BuildingRegistration factory)
        {
            if (factory.itemInstances == null)
            {
                return "";
            }

            foreach (var item in factory.itemInstances.Values)
            {
                var station = item as FactoryWorkstationInstance;
                if (station != null
                    && station.workstationType == FactoryFit.JewelryWorkstation
                    && !string.IsNullOrEmpty(station.id))
                {
                    return station.id;
                }
            }

            return "";
        }

        private static bool HireShift(
            string localAppData,
            BuildingRegistration factory,
            string stationId,
            ShiftWindow window,
            out int skill,
            out string reason)
        {
            skill = 0;
            reason = "";
            var existing = Scheduled(factory, stationId, window);
            if (existing != null)
            {
                skill = SkillOf(existing);
                return true;
            }

            var seat = stationId + "@" + window.StartHour + "-" + window.EndHour;
            var hired = AgencyHireBridge.Claim(localAppData, factory, FactoryStaff.Skill, seat);
            if (hired == null)
            {
                AgencyHireBridge.Ready(localAppData, factory, FactoryStaff.Skill, seat, out reason, 1);
                if (reason.Length == 0)
                {
                    reason = "agency";
                }

                return false;
            }

            Schedule(factory, stationId, hired, window);
            skill = SkillOf(hired);
            return !string.IsNullOrEmpty(hired.id);
        }

        private static EmployeeInstance? Scheduled(
            BuildingRegistration factory,
            string stationId,
            ShiftWindow window)
        {
            if (factory.scheduleDays == null)
            {
                return null;
            }

            foreach (var day in factory.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null
                        || shift.itemInstanceId != stationId
                        || shift.startingHour != window.StartHour
                        || shift.endingHour != window.EndHour
                        || string.IsNullOrEmpty(shift.employeeId))
                    {
                        continue;
                    }

                    return EmployeeHelper.GetEmployeeById(shift.employeeId, showError: false);
                }
            }

            return null;
        }

        private static void Schedule(
            BuildingRegistration factory,
            string stationId,
            EmployeeInstance employee,
            ShiftWindow window)
        {
            if (factory.scheduleDays == null || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = factory.Address;
            foreach (var day in factory.scheduleDays)
            {
                if (day?.workShifts == null || !day.isOpen)
                {
                    continue;
                }

                if (HasShift(day, stationId, employee.id, window))
                {
                    continue;
                }

                day.AddWorkShift(new WorkShift
                {
                    startingHour = window.StartHour,
                    endingHour = window.EndHour,
                    employeeId = employee.id,
                    itemInstanceId = stationId,
                    type = WorkShiftType.Default,
                });
            }

            employee.UpdateWeeklyHoursAndDays(factory.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
            SaveGameManager.MarkChange();
        }

        private static bool HasShift(ScheduleDay day, string stationId, string employeeId, ShiftWindow window)
        {
            if (day.workShifts == null)
            {
                return false;
            }

            foreach (var shift in day.workShifts)
            {
                if (shift != null
                    && shift.itemInstanceId == stationId
                    && shift.employeeId == employeeId
                    && shift.startingHour == window.StartHour
                    && shift.endingHour == window.EndHour)
                {
                    return true;
                }
            }

            return false;
        }

        private static void BindHr(GameInstance current, BuildingRegistration factory)
        {
            if (current.EmployeeInstances == null || current.hrManagerPlans == null)
            {
                return;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || employee.assignedAddress == null
                    || employee.assignedAddress.streetName != factory.StreetName
                    || employee.assignedAddress.streetNumber != factory.StreetNumber)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(employee.assignedHrManagerPlanId)
                    && PlanById(current, employee.assignedHrManagerPlanId) != null)
                {
                    var existing = PlanById(current, employee.assignedHrManagerPlanId);
                    if (existing != null)
                    {
                        existing.trainingTarget = FactoryStaff.TrainingTarget;
                    }

                    continue;
                }

                var plan = OpenPlan(current);
                if (plan == null)
                {
                    continue;
                }

                if (plan.assignedEmployees == null)
                {
                    plan.assignedEmployees = new List<string>();
                }

                if (!plan.assignedEmployees.Contains(employee.id)
                    && plan.NumberOfAssignedEmployees < plan.MaxEmployees)
                {
                    // HrManagerPlanUI.SetEmployeeAssigned writes both sides.
                    plan.assignedEmployees.Add(employee.id);
                    employee.assignedHrManagerPlanId = plan.id;
                }

                plan.trainingTarget = FactoryStaff.TrainingTarget;
                plan.replaceAbsentEmployees = true;
            }

            SaveGameManager.MarkChange();
        }

        private static int BoundCount(GameInstance current, BuildingRegistration factory)
        {
            var bound = 0;
            if (current.EmployeeInstances == null)
            {
                return bound;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || employee.assignedAddress == null
                    || employee.assignedAddress.streetName != factory.StreetName
                    || employee.assignedAddress.streetNumber != factory.StreetNumber
                    || string.IsNullOrEmpty(employee.assignedHrManagerPlanId))
                {
                    continue;
                }

                var plan = PlanById(current, employee.assignedHrManagerPlanId);
                if (plan != null && plan.trainingTarget >= FactoryStaff.TrainingTarget)
                {
                    bound++;
                }
            }

            return bound;
        }

        private static int PlanTarget(GameInstance current)
        {
            var target = 0;
            if (current.hrManagerPlans == null)
            {
                return target;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null && plan.trainingTarget > target)
                {
                    target = plan.trainingTarget;
                }
            }

            return target;
        }

        private static HrManagerPlan? OpenPlan(GameInstance current)
        {
            if (current.hrManagerPlans == null)
            {
                return null;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan == null || string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    continue;
                }

                if (plan.assignedEmployees == null)
                {
                    plan.assignedEmployees = new List<string>();
                }

                if (plan.NumberOfAssignedEmployees < plan.MaxEmployees)
                {
                    return plan;
                }
            }

            return null;
        }

        private static HrManagerPlan? PlanById(GameInstance current, string planId)
        {
            if (current.hrManagerPlans == null || string.IsNullOrEmpty(planId))
            {
                return null;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null && plan.id == planId)
                {
                    return plan;
                }
            }

            return null;
        }

        private static int JewelryOnHand(BuildingRegistration factory)
        {
            try
            {
                return BuildingHelper.CountResourcesInPallets(factory.Address, FactoryStaff.JewelryItem);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static int SkillOf(EmployeeInstance employee)
        {
            try
            {
                return (int)employee.GetSkillValue(FactoryStaff.Skill);
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
