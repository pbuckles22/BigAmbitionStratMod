using System.Collections.Generic;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public sealed class HeadcountWatch
    {
        public int Day { get; private set; }

        public bool Due(int day)
        {
            return day > 0 && day != Day;
        }

        public void Mark(int day)
        {
            Day = day;
        }
    }

    public static class HeadcountBridge
    {
        public static string? Hold(HeadcountWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !LiveDump.InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current.Day))
            {
                return null;
            }

            FlagshipOpenBridge.RememberServed(current);
            var roster = Read(current, splitDuty: true);
            var day = Headcount.Open(current.Day, watch.Day);
            var keep = KeepCount(current);
            var cashier = Headcount.Cashier(day, roster, keep);
            var cleaner = Headcount.Cleaner(cashier, roster, keep);
            if (day > 0)
            {
                var planned = Headcount.Extra(cashier, cleaner).Count;
                var removed = Release(current, cashier, cleaner);
                if (removed < planned)
                {
                    Miss(localAppData, day, planned - removed);
                }
            }

            watch.Mark(current.Day);
            return Headcount.Record(localAppData, cashier, cleaner);
        }

        public static bool Blocks(string skill)
        {
            var role = Role(skill);
            return role != null && !role.Hire;
        }

        public static EmployeeInstance? Find(string skill)
        {
            var role = Role(skill);
            var current = SaveGameManager.Current;
            if (role == null || role.Keep.Length == 0 || current?.EmployeeInstances == null)
            {
                return null;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null && employee.id == role.Keep)
                {
                    return employee;
                }
            }

            return null;
        }

        private static HeadcountRole? Role(string skill)
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current == null)
                {
                    return null;
                }

                var roster = Read(current);
                var keep = KeepCount(current);
                var cashier = Headcount.Cashier(1, roster, keep);
                if (skill == Cleaner.Skill)
                {
                    return Headcount.Cleaner(cashier, roster, keep);
                }

                if (skill == Cashier.Skill)
                {
                    return cashier;
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HeadcountBridge.Role.1", "");
                return null;
            }

            return null;
        }

        private static int Release(GameInstance current, HeadcountRole cashier, HeadcountRole cleaner)
        {
            var removed = 0;
            if (current.EmployeeInstances == null)
            {
                return removed;
            }

            foreach (var id in Headcount.Extra(cashier, cleaner))
            {
                EmployeeInstance? match = null;
                foreach (var employee in current.EmployeeInstances)
                {
                    if (employee != null && employee.id == id)
                    {
                        match = employee;
                        break;
                    }
                }

                if (match == null)
                {
                    continue;
                }

                try
                {
                    match.RemoveEmployee();
                    removed++;
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "HeadcountBridge.Release.1", "");
                    try
                    {
                        current.EmployeeInstances.Remove(match);
                        removed++;
                    }
                    catch (System.Exception inner)
                    {
                        CrashTrace.Seen(inner, "HeadcountBridge.Release.2", "");
                    }
                }
            }

            return removed;
        }

        private static void Miss(string localAppData, int day, int left)
        {
            var line = "headcount.missed version=" + LoadLog.Version
                + " day=" + day.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " left=" + left.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var path = LoadLog.CeoLogPath(localAppData);
            LoadLog.NoteOnce(path, line);
        }

        // splitDuty keeps cashiers, guards, and desk staff out of the nightly
        // cleaner tally. Blocks and Find still see the whole roster.
        private static List<HeadcountSeat> Read(GameInstance current, bool splitDuty = false)
        {
            var seats = new List<HeadcountSeat>();
            if (current.EmployeeInstances == null)
            {
                return seats;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || string.IsNullOrEmpty(employee.id))
                {
                    continue;
                }

                var scheduled = false;
                try
                {
                    scheduled = employee.IsAssignedToAnyWorkShift();
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "HeadcountBridge.Read.1", "");
                    scheduled = false;
                }

                var hourly = (decimal)employee.hourlyWage;
                try
                {
                    var building = Building(employee);
                    if (employee.HasSkill(Cashier.Skill))
                    {
                        seats.Add(new HeadcountSeat(
                            employee.id,
                            Cashier.Skill,
                            hourly,
                            scheduled,
                            building,
                            scheduled ? FlagshipOpenBridge.CashierSeatLabel(employee) : ""));
                    }

                    if (employee.HasSkill(Cleaner.Skill))
                    {
                        seats.Add(new HeadcountSeat(
                            employee.id,
                            Cleaner.Skill,
                            hourly,
                            scheduled,
                            building,
                            ShiftOf(employee),
                            splitDuty && scheduled && OtherDuty(employee)));
                    }
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "HeadcountBridge.Read.2", "");
                }
            }

            return seats;
        }

        private static bool OtherDuty(EmployeeInstance employee)
        {
            var address = employee.assignedAddress;
            if (address == null || string.IsNullOrEmpty(address.streetName))
            {
                return false;
            }

            var store = BuildingHelper.GetBuildingRegistration(address);
            if (store?.scheduleDays == null)
            {
                return false;
            }

            var other = false;
            foreach (var day in store.scheduleDays)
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

                    var itemName = "";
                    if (store.itemInstances != null
                        && !string.IsNullOrEmpty(shift.itemInstanceId)
                        && store.itemInstances.TryGetValue(shift.itemInstanceId, out var item)
                        && item != null)
                    {
                        itemName = item.itemName ?? "";
                    }

                    if (RemoteOps.ShiftKind(itemName, shift.type == WorkShiftType.Cleaning) == StaffShift.Cleaner)
                    {
                        return false;
                    }

                    other = true;
                }
            }

            return other;
        }

        private static string Building(EmployeeInstance employee)
        {
            try
            {
                var address = employee.assignedAddress;
                if (address == null)
                {
                    return "";
                }

                var street = address.streetName ?? "";
                if (street.Length == 0 || address.streetNumber <= 0)
                {
                    return "";
                }

                return street + " " + address.streetNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HeadcountBridge.Building.1", "");
                return "";
            }
        }

        private static string ShiftOf(EmployeeInstance employee)
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(employee.id))
                {
                    return "";
                }

                var label = "";
                foreach (var building in current.BuildingRegistrations)
                {
                    var registration = building as BuildingRegistration;
                    if (registration?.scheduleDays == null)
                    {
                        continue;
                    }

                    foreach (var day in registration.scheduleDays)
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

                            var next = GymShifts.Label(new GymWindow(shift.startingHour, shift.endingHour));
                            if (label.Length == 0)
                            {
                                label = next;
                            }
                            else if (label != next)
                            {
                                return "";
                            }
                        }
                    }
                }

                return label;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HeadcountBridge.ShiftOf.1", "");
                return "";
            }
        }

        private static int KeepCount(GameInstance current)
        {
            if (InsuranceBridge.Seated(current) || RegisterScaleBridge.CashierKeep(current, Stage.Scale) > 1)
            {
                return 2;
            }

            return 1;
        }
    }
}
