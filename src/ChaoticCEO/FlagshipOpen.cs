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

    public static partial class FlagshipOpen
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

        public static bool RestaffBeforeOpenLatch()
        {
            return true;
        }

        public static IReadOnlyList<string> CoverOrder()
        {
            return new[] { "restaff", "open" };
        }

        public static bool OpenCashier(
            bool cashierBeforeRestaff,
            bool restaffed,
            bool cashierAfterRestaff)
        {
            return restaffed ? cashierAfterRestaff : cashierBeforeRestaff;
        }

        public static bool CashierAvailable(
            bool employeeExists,
            bool employeeAvailable,
            bool stationReturnedEmployee)
        {
            return employeeExists && employeeAvailable && stationReturnedEmployee;
        }

        // Single-seat bootstrap check. The two-shift crew is planned by PlanCashiers.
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

        public static bool MayLatch(int hour, int openHour)
        {
            return hour == openHour;
        }

        public static IReadOnlyList<string> ClockPhases(int hour)
        {
            if (hour == 2)
            {
                return new[] { "truck" };
            }

            if (hour == StartHour)
            {
                return new[] { "import", "open" };
            }

            if (hour == 22)
            {
                return new[] { "close" };
            }

            return Array.Empty<string>();
        }

        public static IReadOnlyList<int> ClockCatchHours(int lastHour, int currentHour)
        {
            if (currentHour < 0)
            {
                return Array.Empty<int>();
            }

            if (lastHour < 0)
            {
                return ClockPhases(currentHour).Count > 0
                    ? new[] { currentHour }
                    : Array.Empty<int>();
            }

            if (currentHour <= lastHour)
            {
                return Array.Empty<int>();
            }

            var hours = new List<int>();
            for (var hour = lastHour + 1; hour <= currentHour; hour++)
            {
                if (ClockPhases(hour).Count > 0)
                {
                    hours.Add(hour);
                }
            }

            return hours;
        }

        public static int LatchHour(int currentHour, int caughtHour)
        {
            return caughtHour >= 0 ? caughtHour : currentHour;
        }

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
            int totalBags = 0,
            int hour = 8)
        {
            return "retail.open version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " hour=" + hour.ToString(CultureInfo.InvariantCulture)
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

        private static readonly Dictionary<string, string> Opened =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly HashSet<string> OpenSeeded =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void Reset()
        {
            Opened.Clear();
            OpenSeeded.Clear();
            MarketingMiss.Reset();
        }

        public static bool SkipBizCover(int hour, bool alreadyLatched)
        {
            return alreadyLatched || hour != StartHour;
        }

        public static bool AlreadyLatched(string localAppData, int day)
        {
            if (string.IsNullOrEmpty(localAppData) || day <= 0)
            {
                return false;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            SeedOpened(path);
            var prefix = path + "\n" + day.ToString(CultureInfo.InvariantCulture) + "\n";
            foreach (var key in Opened.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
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
            int totalBags = 0,
            int hour = 8,
            int openHour = 8)
        {
            if (!MayLatch(hour, openHour))
            {
                return "";
            }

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
                totalBags,
                hour);
            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var key = path + "\n"
                + day.ToString(CultureInfo.InvariantCulture) + "\n"
                + (street ?? "") + "\n"
                + number.ToString(CultureInfo.InvariantCulture);
            if (Opened.TryGetValue(key, out var cached))
            {
                return cached;
            }

            SeedOpened(path);
            if (Opened.TryGetValue(key, out cached))
            {
                return cached;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            Opened[key] = line;
            return line;
        }

        private static void SeedOpened(string path)
        {
            if (!OpenSeeded.Add(path) || !File.Exists(path))
            {
                return;
            }

            foreach (var prior in LoadLog.ReadAllLines(path))
            {
                if (!prior.StartsWith("retail.open ", StringComparison.Ordinal))
                {
                    continue;
                }

                var day = Field(prior, "day");
                var street = Field(prior, "street");
                var number = Field(prior, "number");
                if (day.Length == 0 || street.Length == 0 || number.Length == 0)
                {
                    continue;
                }

                Opened[path + "\n" + day + "\n" + street + "\n" + number] = prior;
            }
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var start = line.IndexOf(token, StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }

            start += token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }
    }
}
