using System;
using System.Collections.Generic;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    // 10.6a.4j. Applies FlagshipOpen.PlanCashiers to the live weekly schedule.
    public static partial class FlagshipOpenBridge
    {
        private static int _openSeats;
        private static int _retryHour = -1;
        private static int _servedDay = -1;
        private static GameInstance? _servedSave;

        // Headcount runs before the weekly rewrite, so capture yesterday's
        // served register capacity first for every customer store.
        internal static void RememberServed(GameInstance current)
        {
            if (current?.BuildingRegistrations == null || (ReferenceEquals(_servedSave, current) && _servedDay == current.Day))
            {
                return;
            }

            _servedSave = current;
            _servedDay = current.Day;
            foreach (var store in current.BuildingRegistrations)
            {
                if (store == null
                    || !store.RentedByPlayer
                    || !MarketingMiss.CustomerStore(store.businessTypeName)
                    || !MarketingBridge.HasRegisters(store))
                {
                    continue;
                }

                MarketingBridge.RememberServed(store, current.Day - 1);
                if (IsFlagship(store))
                {
                    LiveDump.ObserveDemand(store);
                }
            }
        }

        // Refresh the pre-order queue before supply plans, without writing shifts.
        internal static void QueueCashiers(GameInstance current)
        {
            foreach (var store in current.BuildingRegistrations ?? new List<BuildingRegistration>())
            {
                if (store?.scheduleDays == null || !IsFlagship(store) || store.temporarilyClosed)
                {
                    continue;
                }

                var ids = RegisterIds(store);
                if (ids.Count == 0)
                {
                    continue;
                }

                var registers = new HashSet<string>(ids, StringComparer.Ordinal);
                var crew = Crew(store, registers);
                var plan = FlagshipOpen.PlanCashiers(
                    RegisterStock(store, ids),
                    CapEach(store, ids[0]),
                    store.customerCapacity,
                    WeekShifts(store, registers),
                    crew,
                    YesterdayVisits(store, current.Day),
                    Demands(crew),
                    LiveDump.RunwayFor(store));
                LiveDump.QueueCapacity(store, plan.Queued);
            }
        }

        private static List<RegisterBagStock> RegisterStock(BuildingRegistration store, List<string> ids)
        {
            var stock = new List<RegisterBagStock>();
            foreach (var id in ids)
            {
                stock.Add(new RegisterBagStock(id, RegisterBags(store, id)));
            }

            return stock;
        }

        private static Dictionary<string, IReadOnlyList<string>> Demands(List<string> crew)
        {
            var demands = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (var id in crew)
            {
                var employee = EmployeeHelper.GetEmployeeById(id, showError: false);
                if (employee?.demands != null)
                {
                    demands[id] = employee.demands;
                }
            }

            return demands;
        }

        // Today's shifts, or Monday's when a temporary cashier is off today.
        private static List<RegisterShift> WeekShifts(BuildingRegistration store, HashSet<string> registers)
        {
            var posted = PostedShifts(BuildingHelper.GetTodaySchedule(store), registers);
            if (posted.Count > 0)
            {
                return posted;
            }

            foreach (var day in store.scheduleDays)
            {
                posted = PostedShifts(day, registers);
                if (posted.Count > 0)
                {
                    break;
                }
            }

            return posted;
        }

        internal static bool IsFlagship(BuildingRegistration? store)
        {
            return store != null
                && store.RentedByPlayer
                && store.businessTypeName == RetailFlagship.Type
                && RetailFlagship.IsFlagshipLot(
                    RetailFlagshipBridge.SizeOf(store),
                    store.customerCapacity > 0 ? store.customerCapacity : RetailFlagship.Capacity);
        }

        // Seat label for HeadcountBridge, so every seated flagship cashier is kept.
        internal static string CashierSeatLabel(EmployeeInstance employee)
        {
            if (employee?.assignedAddress == null || string.IsNullOrEmpty(employee.assignedAddress.streetName))
            {
                return "";
            }

            var store = BuildingHelper.GetBuildingRegistration(employee.assignedAddress);
            if (store?.scheduleDays == null || !IsFlagship(store))
            {
                return "";
            }

            var registers = new HashSet<string>(RegisterIds(store), StringComparer.Ordinal);
            foreach (var day in store.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift != null && shift.employeeId == employee.id && registers.Contains(shift.itemInstanceId ?? ""))
                    {
                        return FlagshipOpen.SeatLabel(shift.itemInstanceId, shift.startingHour, shift.endingHour);
                    }
                }
            }

            return "";
        }

        public static void RetryCashiers(string localAppData, GameInstance current)
        {
            if (current?.BuildingRegistrations == null
                || !FlagshipOpen.RetryCashiers(_openSeats, current.Hour, _retryHour))
            {
                return;
            }

            _retryHour = current.Hour;
            _openSeats = 0;
            foreach (var store in current.BuildingRegistrations)
            {
                if (store == null || !IsFlagship(store) || store.temporarilyClosed)
                {
                    continue;
                }

                try
                {
                    StaffCashiers(localAppData, current.Day, current.Hour, store);
                }
                catch (Exception ex)
                {
                    CrashTrace.Seen(ex, "FlagshipOpenBridge.RetryCashiers.1", store.StreetName ?? "");
                }
            }
        }

        private static void StaffCashiers(string localAppData, int day, int hour, BuildingRegistration store)
        {
            if (store.scheduleDays == null || store.scheduleDays.Count == 0)
            {
                return;
            }

            var ids = RegisterIds(store);
            if (ids.Count == 0)
            {
                return;
            }

            MarketingBridge.RememberServed(store, day - 1);
            LiveDump.ObserveDemand(store);
            var registerSet = new HashSet<string>(ids, StringComparer.Ordinal);
            var stock = RegisterStock(store, ids);
            var crew = Crew(store, registerSet);
            var demands = Demands(crew);
            var runway = LiveDump.RunwayFor(store);
            var capEach = CapEach(store, ids[0]);
            var yesterday = YesterdayVisits(store, day);
            var posted = WeekShifts(store, registerSet);
            var plan = FlagshipOpen.PlanCashiers(stock, capEach, store.customerCapacity, posted, crew, yesterday, demands, runway);

            var hired = false;
            if (plan.OpenSeats > 0 && Autopilot.Enabled)
            {
                foreach (var employee in AgencyHireBridge.HireBatch(localAppData, store, Cashier.Skill, "flagship", plan.Vacancies()))
                {
                    if (employee.characterData != null && string.IsNullOrEmpty(employee.characterData.name))
                    {
                        employee.characterData.name = Cashier.RoleName;
                    }

                    crew.Add(employee.id);
                    demands[employee.id] = employee.demands ?? new List<string>();
                    hired = true;
                }

                if (hired)
                {
                    plan = FlagshipOpen.PlanCashiers(stock, capEach, store.customerCapacity, posted, crew, yesterday, demands, runway);
                }
            }

            var reopened = EnsureWeek(store);
            var rewrite = reopened || plan.Changed || WeekDiffers(store, plan, registerSet);
            if (rewrite)
            {
                WriteWeek(store, plan, registerSet, crew);
                LiveDump.ObserveDemand(store);
            }

            LiveDump.QueueCapacity(store, plan.Queued);

            _openSeats = Math.Max(_openSeats, plan.OpenSeats);
            _retryHour = hour;
            if (rewrite || hired || hour == FlagshipOpen.StartHour)
            {
                FlagshipOpen.RecordCashiers(
                    localAppData,
                    day,
                    hour,
                    store.StreetName ?? "",
                    store.StreetNumber,
                    store.Neighborhood,
                    plan);
            }
        }

        // Sick or mid-replacement cashiers keep their seat; only departed ones leave.
        private static List<string> Crew(BuildingRegistration store, HashSet<string> registers)
        {
            var crew = new List<string>();
            var otherDuty = new HashSet<string>(StringComparer.Ordinal);
            foreach (var day in store.scheduleDays ?? new List<ScheduleDay>())
            {
                foreach (var shift in day?.workShifts ?? new List<WorkShift>())
                {
                    if (shift != null && !registers.Contains(shift.itemInstanceId ?? ""))
                    {
                        otherDuty.Add(shift.employeeId ?? "");
                    }
                }
            }

            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null)
            {
                return crew;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee?.assignedAddress == null
                    || string.IsNullOrEmpty(employee.id)
                    || employee.poached
                    || employee.assignedAddress.streetName != store.StreetName
                    || employee.assignedAddress.streetNumber != store.StreetNumber
                    || !employee.HasSkill(Cashier.Skill)
                    || otherDuty.Contains(employee.id))
                {
                    continue;
                }

                crew.Add(employee.id);
            }

            return crew;
        }

        private static bool HasAvailableCrew(BuildingRegistration store)
        {
            foreach (var id in Crew(store, new HashSet<string>(RegisterIds(store), StringComparer.Ordinal)))
            {
                var employee = EmployeeHelper.GetEmployeeById(id, showError: false);
                if (employee != null && employee.IsEmployeeAvailable())
                {
                    return true;
                }
            }

            return false;
        }

        private static int CapEach(BuildingRegistration store, string registerId)
        {
            foreach (var item in store.itemInstances.Values)
            {
                if (item != null && item.id == registerId)
                {
                    var live = item.ItemCached == null ? 0 : item.ItemCached.addedCustomersPerHour;
                    return live > 0 ? live : RegisterScale.CapEach(item.itemName);
                }
            }

            return RegisterScale.SmallCap;
        }

        private static List<HourVisit> YesterdayVisits(BuildingRegistration store, int day)
        {
            var hours = new List<HourVisit>();
            if (store.orderHistory == null)
            {
                return hours;
            }

            foreach (var entry in store.orderHistory)
            {
                if (entry?.hourReports == null || entry.dayNumber != day - 1)
                {
                    continue;
                }

                foreach (var visit in entry.hourReports)
                {
                    if (visit != null)
                    {
                        hours.Add(new HourVisit(visit.hour, visit.customers));
                    }
                }
            }

            return hours;
        }

        private static List<RegisterShift> PostedShifts(ScheduleDay? day, HashSet<string> registers)
        {
            var rows = new List<RegisterShift>();
            if (day?.workShifts == null)
            {
                return rows;
            }

            foreach (var shift in day.workShifts)
            {
                if (shift != null && registers.Contains(shift.itemInstanceId ?? ""))
                {
                    rows.Add(new RegisterShift(shift.itemInstanceId, shift.employeeId, shift.startingHour, shift.endingHour));
                }
            }

            return rows;
        }

        private static bool EnsureWeek(BuildingRegistration store)
        {
            var changed = false;
            foreach (var day in store.scheduleDays)
            {
                if (day == null)
                {
                    continue;
                }

                if (day.workShifts == null)
                {
                    day.workShifts = new List<WorkShift>();
                    changed = true;
                }

                var slots = day.openingHourSlots;
                if (day.isOpen
                    && slots != null
                    && slots.Count == 1
                    && slots[0] != null
                    && slots[0].startingHour == FlagshipOpen.StartHour
                    && slots[0].endingHour == FlagshipOpen.CloseHour)
                {
                    continue;
                }

                day.isOpen = true;
                day.openingHourSlots = new List<OpeningHourSlot>
                {
                    new OpeningHourSlot(FlagshipOpen.StartHour, FlagshipOpen.CloseHour),
                };
                changed = true;
            }

            return changed;
        }

        private static bool WeekDiffers(BuildingRegistration store, CashierCoverPlan plan, HashSet<string> registers)
        {
            foreach (var day in store.scheduleDays)
            {
                if (day == null)
                {
                    continue;
                }

                var want = new HashSet<string>(StringComparer.Ordinal);
                foreach (var shift in plan.ShiftsOn(WeekdayIndex(day)))
                {
                    want.Add(ShiftKey(shift));
                }

                var have = PostedShifts(day, registers);
                if (have.Count != want.Count)
                {
                    return true;
                }

                foreach (var shift in have)
                {
                    if (!want.Contains(ShiftKey(shift)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Game day 1 is a Monday.
        private static int WeekdayIndex(ScheduleDay day)
        {
            for (var i = 0; i < 7; i++)
            {
                if (TimeHelper.GetDayOfWeek(i + 1) == day.day)
                {
                    return i;
                }
            }

            return 0;
        }

        private static string ShiftKey(RegisterShift shift)
        {
            return FlagshipOpen.SeatLabel(shift.ItemId, shift.StartHour, shift.EndHour) + "|" + shift.EmployeeId;
        }

        private static void WriteWeek(
            BuildingRegistration store,
            CashierCoverPlan plan,
            HashSet<string> registers,
            List<string> crew)
        {
            foreach (var day in store.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var old in day.workShifts.FindAll(s => s != null && registers.Contains(s.itemInstanceId ?? "")))
                {
                    day.RemoveWorkShift(old);
                }

                foreach (var shift in plan.ShiftsOn(WeekdayIndex(day)))
                {
                    day.AddWorkShift(new WorkShift
                    {
                        startingHour = shift.StartHour,
                        endingHour = shift.EndHour,
                        employeeId = shift.EmployeeId,
                        itemInstanceId = shift.ItemId,
                        type = WorkShiftType.Default,
                    });
                }
            }

            foreach (var id in crew)
            {
                var employee = EmployeeHelper.GetEmployeeById(id, showError: false);
                if (employee == null)
                {
                    continue;
                }

                employee.UpdateWeeklyHoursAndDays(store.scheduleDays);
                employee.UpdateAssignedWorkStationItems();
            }

            SaveGameManager.MarkChange();
        }
    }
}
