using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.6a.4e. Score today's register, restaff a remote flagship after load,
    // and write one retail.open line per store per day.
    public sealed class DayStaffShift
    {
        public DayStaffShift(int day, StaffShift? shift)
        {
            Day = day;
            Shift = shift;
        }

        public int Day { get; }

        public StaffShift? Shift { get; }
    }

    public sealed class RegisterBagStock
    {
        public RegisterBagStock(string? id, int bags)
        {
            Id = id ?? "";
            Bags = bags < 0 ? 0 : bags;
        }

        public string Id { get; }

        public int Bags { get; }
    }

    public static class FlagshipOpen
    {
        public static IReadOnlyList<StaffShift> TodayShifts(
            IReadOnlyList<DayStaffShift>? week,
            int today)
        {
            var rows = new List<StaffShift>();
            if (week == null)
            {
                return rows;
            }

            foreach (var row in week)
            {
                if (row?.Shift == null || row.Day != today)
                {
                    continue;
                }

                rows.Add(row.Shift);
            }

            return rows;
        }

        public static bool TodayRegister(IReadOnlyList<StaffShift>? today)
        {
            return StoreStaff.FromShifts(today, warnedNoEmployee: false).RegisterStaffed;
        }

        public static bool NeedsRemoteRestaff(bool flagship, bool openToday, bool todayRegister)
        {
            return NeedsRemoteRestaff(flagship, openToday, todayRegister, todayRegister);
        }

        public static bool NeedsRemoteRestaff(
            bool flagship,
            bool openToday,
            bool todayCashierAvailable,
            bool flagshipScheduleValid)
        {
            return flagship && openToday && (!todayCashierAvailable || !flagshipScheduleValid);
        }

        public static bool CashierAvailable(
            bool employeeExists,
            bool employeeAvailable,
            bool stationReturnedEmployee)
        {
            return employeeExists && employeeAvailable && stationReturnedEmployee;
        }

        public static bool FlagshipScheduleValid(
            int staffedRegisters,
            int startHour,
            int endHour,
            int staleOrphanRegisterShifts,
            int liveAvailableCashiers)
        {
            return staffedRegisters == 1
                && startHour == StartHour
                && endHour == EndHour
                && staleOrphanRegisterShifts == 0
                && liveAvailableCashiers == 1;
        }

        public static bool TodayRegisterStaffed(
            IReadOnlyList<StaffShift>? today,
            IReadOnlyList<string>? registerIds)
        {
            if (today == null || registerIds == null || registerIds.Count == 0)
            {
                return false;
            }

            foreach (var shift in today)
            {
                if (shift == null || shift.EmployeeId.Length == 0 || shift.ItemInstanceId.Length == 0)
                {
                    continue;
                }

                foreach (var registerId in registerIds)
                {
                    if (registerId == shift.ItemInstanceId)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool AvailableOnOpenHours(
            int currentHour,
            int startHour,
            int endHour,
            IReadOnlyList<int>? hoursAvailable)
        {
            _ = currentHour;
            if (hoursAvailable == null)
            {
                return false;
            }

            foreach (var hour in hoursAvailable)
            {
                if (hour >= startHour && hour < endHour)
                {
                    return true;
                }
            }

            return false;
        }

        public const int StartHour = 8;

        public const int EndHour = 15;

        public static bool HourOnShift(int currentHour, int startHour, int endHour)
        {
            return currentHour >= startHour && currentHour < endHour;
        }

        public static bool UsableCashier(bool poached, bool available)
        {
            return !poached && available;
        }

        public static bool ReadyCandidate(
            bool hasCashierSkill,
            bool assignedElsewhere,
            bool acceptsSchedule)
        {
            return hasCashierSkill && !assignedElsewhere && acceptsSchedule;
        }

        public static bool ReuseKeptCashier(int storeCashiers, int empireCashiers)
        {
            return storeCashiers <= 0 && empireCashiers > 0;
        }

        public static string LoadDaySeat(int storeCashiers, int empireCashiers)
        {
            return LoadDaySeat(storeCashiers, empireCashiers, 0);
        }

        public static string LoadDaySeat(int storeCashiers, int empireCashiers, int readyCandidates)
        {
            if (storeCashiers > 0)
            {
                return "kept";
            }

            if (ReuseKeptCashier(storeCashiers, empireCashiers))
            {
                return "reuse";
            }

            return readyCandidates > 0 ? "candidate" : "agency";
        }

        public static int SeatRegisters(int registerCount)
        {
            return registerCount > 0 ? 1 : 0;
        }

        public static string BestRegister(IReadOnlyList<RegisterBagStock>? registers)
        {
            if (registers == null || registers.Count == 0 || registers[0] == null)
            {
                return "";
            }

            var best = registers[0];
            for (var i = 1; i < registers.Count; i++)
            {
                var row = registers[i];
                if (row != null && row.Bags > best.Bags)
                {
                    best = row;
                }
            }

            return best.Id;
        }

        public static bool NeedsBagReseat(int staffedRegisterBags, int bestRegisterBags)
        {
            return staffedRegisterBags <= 0 && bestRegisterBags > 0;
        }

        public static int WeeklyHours(int openDays, int registers)
        {
            if (openDays <= 0 || SeatRegisters(registers) <= 0)
            {
                return 0;
            }

            return openDays * (EndHour - StartHour) * SeatRegisters(registers);
        }

        public static bool RemoteFillWritesToday(bool todayStaffed, bool weekStaffed)
        {
            _ = weekStaffed;
            return !todayStaffed;
        }

        public static string OpenLine(
            int day,
            string? street,
            int number,
            bool requirements,
            int showcase,
            bool cashier,
            string? hours,
            decimal price,
            int regBags = 0,
            int totalBags = 0)
        {
            return "retail.open version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " requirements=" + (requirements ? "true" : "false")
                + " showcase=" + showcase.ToString(CultureInfo.InvariantCulture)
                + " cashier=" + (cashier ? "true" : "false")
                + " hours=" + (hours ?? "")
                + " price=" + price.ToString(CultureInfo.InvariantCulture)
                + " regBags=" + (regBags < 0 ? 0 : regBags).ToString(CultureInfo.InvariantCulture)
                + " totalBags=" + (totalBags < 0 ? 0 : totalBags).ToString(CultureInfo.InvariantCulture);
        }

        public static string Record(
            string localAppData,
            int day,
            string street,
            int number,
            bool requirements,
            int showcase,
            bool cashier,
            string? hours,
            decimal price,
            int regBags = 0,
            int totalBags = 0)
        {
            var line = OpenLine(
                day,
                street,
                number,
                requirements,
                showcase,
                cashier,
                hours,
                price,
                regBags,
                totalBags);
            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var prior in LoadLog.ReadAllLines(path))
                {
                    if (prior.StartsWith("retail.open ", StringComparison.Ordinal)
                        && prior.IndexOf(" day=" + day.ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal) >= 0
                        && prior.IndexOf(" street=" + street + " ", StringComparison.Ordinal) >= 0
                        && prior.IndexOf(" number=" + number.ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal) >= 0)
                    {
                        return prior;
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }
    }
}
