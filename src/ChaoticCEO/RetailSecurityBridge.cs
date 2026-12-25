using System;
using System.Collections.Generic;
using BigAmbitions.DayNightCycle;
using BigAmbitions.Items;
using Buildings;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    // 10.5-rb.2. Live locker, hire, and every-open-shift cover for
    // clothing, jewelry, and electronics. Gift shops stay on StoreOps.
    public static class RetailSecurityBridge
    {
        public static string? Live(string localAppData, GameInstance current, int stage)
        {
            if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            string? last = null;
            foreach (var building in current.BuildingRegistrations)
            {
                var store = building as BuildingRegistration;
                if (store == null || !store.RentedByPlayer || !RetailSecurity.NeedsGuard(store.businessTypeName))
                {
                    continue;
                }

                var fitted = Fitted(store);
                if (!RetailSecurity.Ready(fitted) && RetailFlagship.SkipStarterFitOut(
                    store.businessTypeName,
                    RetailFlagshipBridge.SizeOf(store),
                    store.customerCapacity > 0 ? store.customerCapacity : RetailFlagship.Capacity))
                {
                    continue;
                }

                last = Cover(
                    localAppData,
                    current.Day,
                    store,
                    RetailSecurity.HoursStage(stage, fitted)) ?? last;
            }

            return last;
        }

        private static bool Fitted(BuildingRegistration store)
        {
            if (!RetailFlagship.SkipStarterFitOut(
                store.businessTypeName,
                RetailFlagshipBridge.SizeOf(store),
                store.customerCapacity > 0 ? store.customerCapacity : RetailFlagship.Capacity))
            {
                return store.itemInstances != null && store.itemInstances.Count > 0;
            }

            var size = RetailFlagshipBridge.SizeOf(store);
            var storage = RetailFlagshipBridge.CountStorage(store);
            var interior = RetailFlagshipBridge.Score(store);
            return RetailFlagship.Fitted(size, storage, interior);
        }

        private static string? Cover(string localAppData, int day, BuildingRegistration store, int stage)
        {
            try
            {
                EnsureSchedule(store, stage);
                var need = RetailSecurity.GuardsNeeded(store.businessTypeName, stage);
                if (need <= 0)
                {
                    return null;
                }

                var lockers = LockerIds(store);
                while (RetailSecurity.NeedsLocker(store.businessTypeName, lockers.Count, stage))
                {
                    if (!PlaceLocker(store))
                    {
                        return Miss(localAppData, day, "locker");
                    }

                    lockers = LockerIds(store);
                }

                var hours = SchedulePolicy.ForBusiness(store.businessTypeName, stage);
                var windows = hours.StationShifts;
                var hired = 0;
                var minSkill = 100;
                for (var i = 0; i < windows.Count && i < lockers.Count; i++)
                {
                    var window = windows[i];
                    var locker = lockers[i];
                    if (!HireShift(localAppData, store, locker, window, out var skill, out var reason))
                    {
                        if (reason == "agency")
                        {
                            return null;
                        }

                        return Miss(localAppData, day, reason);
                    }

                    hired++;
                    if (skill < minSkill)
                    {
                        minSkill = skill;
                    }
                }

                if (hired <= 0)
                {
                    return null;
                }

                var covered = RetailSecurity.Covered(
                    store.businessTypeName,
                    stage,
                    hired,
                    hired >= need ? minSkill : 0);
                if (RetailSecurity.ShouldOpenDoors(store.businessTypeName, fitted: true, covered))
                {
                    store.TemporarilyClose(false);
                    SaveGameManager.MarkChange();
                }

                return RetailSecurity.Record(
                    localAppData,
                    day,
                    store.StreetName ?? "",
                    store.StreetNumber,
                    store.businessTypeName ?? "",
                    hired,
                    windows.Count,
                    hired >= need ? minSkill : 0,
                    lockers.Count,
                    stage);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailSecurityBridge.Cover.1", store.StreetName ?? "");
                return Miss(localAppData, day, "exception");
            }
        }

        private static void EnsureSchedule(BuildingRegistration store, int stage)
        {
            var anyDayOpen = false;
            if (store.scheduleDays != null)
            {
                foreach (var day in store.scheduleDays)
                {
                    if (day != null && day.isOpen)
                    {
                        anyDayOpen = true;
                        break;
                    }
                }
            }

            if (!RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen)
                && store.scheduleDays != null
                && store.scheduleDays.Count > 0)
            {
                return;
            }

            var hours = SchedulePolicy.ForBusiness(store.businessTypeName, stage < 2 ? 2 : stage);
            store.scheduleDays = Week(hours);
        }

        private static List<ScheduleDay> Week(ScheduleTemplate template)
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
                    isOpen = template.IsDayOpen(i),
                    openingHourSlots = new List<OpeningHourSlot>
                    {
                        new OpeningHourSlot(template.OpenHour, template.CloseHour),
                    },
                    workShifts = new List<WorkShift>(),
                });
            }

            return days;
        }

        private static List<string> LockerIds(BuildingRegistration store)
        {
            var ids = new List<string>();
            if (store.itemInstances == null)
            {
                return ids;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item != null
                    && item.itemName == RetailSecurity.Locker
                    && !string.IsNullOrEmpty(item.id))
                {
                    ids.Add(item.id);
                }
            }

            return ids;
        }

        private static bool PlaceLocker(BuildingRegistration store)
        {
            var price = ItemHelper.GetPrice(RetailSecurity.Locker, store);
            var info = new TransactionInfo(
                "ba:transaction_itempurchase",
                new Dictionary<string, string> { { "itemSoldInfo", RetailSecurity.Locker } },
                isTaxDeductible: false);
            if (!GameManager.ChangeMoneySafe(-price, info, null, null, force: false, showNotification: true))
            {
                return false;
            }

            var placed = ItemHelper.InitializeNewInstance(RetailSecurity.Locker);
            if (placed == null)
            {
                GameManager.ChangeMoneySafe(price, info);
                return false;
            }

            placed.position = Seat(store);
            placed.yRotation = 0f;
            store.AddItemInstanceToBuilding(placed);
            SaveGameManager.MarkChange();
            return true;
        }

        private static SerializableVector3 Seat(BuildingRegistration store)
        {
            if (store.itemInstances != null)
            {
                foreach (var item in store.itemInstances.Values)
                {
                    if (item != null && item.itemName == RetailSecurity.Locker)
                    {
                        return new SerializableVector3(item.position.x + 1.5f, item.position.y, item.position.z);
                    }
                }

                foreach (var item in store.itemInstances.Values)
                {
                    if (item != null)
                    {
                        return new SerializableVector3(item.position.x + 1.5f, item.position.y, item.position.z);
                    }
                }
            }

            return new SerializableVector3(0f, 0f, 0f);
        }

        private static bool HireShift(
            string localAppData,
            BuildingRegistration store,
            string lockerId,
            ShiftWindow window,
            out int skill,
            out string reason)
        {
            skill = 0;
            reason = "";
            var existing = Scheduled(store, lockerId, window);
            if (existing != null)
            {
                skill = SkillOf(existing);
                return true;
            }

            var seat = lockerId + "@" + window.StartHour + "-" + window.EndHour;
            var hired = AgencyHireBridge.Claim(localAppData, store, RetailSecurity.Skill, seat);
            if (hired == null)
            {
                AgencyHireBridge.Ready(localAppData, store, RetailSecurity.Skill, seat, out reason, 1);
                if (reason.Length == 0)
                {
                    reason = "agency";
                }

                return false;
            }

            if (hired.characterData != null && string.IsNullOrEmpty(hired.characterData.name))
            {
                hired.characterData.name = RetailSecurity.Role;
            }

            Schedule(store, lockerId, hired, window);
            skill = SkillOf(hired);
            return !string.IsNullOrEmpty(hired.id);
        }

        private static EmployeeInstance? Scheduled(
            BuildingRegistration store,
            string lockerId,
            ShiftWindow window)
        {
            if (store.scheduleDays == null)
            {
                return null;
            }

            foreach (var day in store.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null
                        || shift.itemInstanceId != lockerId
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
            BuildingRegistration store,
            string lockerId,
            EmployeeInstance employee,
            ShiftWindow window)
        {
            if (store.scheduleDays == null || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = store.Address;
            foreach (var day in store.scheduleDays)
            {
                if (day?.workShifts == null || !day.isOpen)
                {
                    continue;
                }

                day.AddWorkShift(new WorkShift
                {
                    startingHour = window.StartHour,
                    endingHour = window.EndHour,
                    employeeId = employee.id,
                    itemInstanceId = lockerId,
                    type = WorkShiftType.Default,
                });
            }

            employee.UpdateWeeklyHoursAndDays(store.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
            SaveGameManager.MarkChange();
        }

        private static int SkillOf(EmployeeInstance employee)
        {
            try
            {
                return (int)employee.GetSkillValue(RetailSecurity.Skill);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RetailSecurityBridge.SkillOf.1", employee.id ?? "");
                return 0;
            }
        }

        private static string Miss(string localAppData, int day, string reason)
        {
            var line = RetailSecurity.MissLine(day, reason);
            if (string.IsNullOrEmpty(localAppData) || line.Length == 0)
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path) ?? localAppData);
            System.IO.File.AppendAllText(path, line + System.Environment.NewLine);
            return line;
        }
    }
}
