using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public enum LogisticsStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class LogisticsPerson
    {
        public LogisticsPerson(string id, float skill, bool candidate, bool seated)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
            Seated = seated;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }

        public bool Seated { get; }
    }

    public sealed class LogisticsWarehouse
    {
        public LogisticsWarehouse(string street, int number, bool factory)
        {
            Street = street ?? "";
            Number = number;
            Factory = factory;
        }

        public string Street { get; }

        public int Number { get; }

        public bool Factory { get; }
    }

    public sealed class LogisticsBind
    {
        public LogisticsBind(string street, int number, string employeeId)
        {
            Street = street ?? "";
            Number = number;
            EmployeeId = employeeId ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public string EmployeeId { get; }
    }

    public sealed class LogisticsPick
    {
        public LogisticsPick(
            LogisticsStep step,
            string employeeId,
            string warehouseStreet,
            int warehouseNumber,
            string hiredLine,
            string boundLine,
            bool writesDestinations)
        {
            Step = step;
            EmployeeId = employeeId ?? "";
            WarehouseStreet = warehouseStreet ?? "";
            WarehouseNumber = warehouseNumber;
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
            WritesDestinations = writesDestinations;
        }

        public LogisticsStep Step { get; }

        public string EmployeeId { get; }

        public string WarehouseStreet { get; }

        public int WarehouseNumber { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public bool WritesDestinations { get; }

        public static LogisticsPick None()
        {
            return new LogisticsPick(LogisticsStep.None, "", "", 0, "", "", false);
        }
    }

    /// <summary>
    /// Story 10.5f.2. One Logistics Manager per warehouse.
    /// Plan create mirrors LogisticsManagersPlanList.AddPlan
    /// (.decompiled/.../LogisticsManagersPlanList.cs:236-248).
    /// Assign writes assignedEmployeeId the way ChangeLogisticsManager does
    /// (.decompiled/.../LogisticsManagersPlanList.cs:194-197).
    /// Warehouse bind writes targetAddress the way OnChangedWarehouse does
    /// (.decompiled/.../LogisticsManagerPlanUI.cs:210-225).
    /// One plan per warehouse (LogisticsManagerPlanUI.cs:175-198).
    /// AddDestination stays 10.5f.4. Factory plans stay 10.6.
    /// </summary>
    public static class LogisticsStaff
    {
        public const int HqFromHour = 8;

        public const int HqToHour = 16;

        public const int HqOpenDays = 5;

        public const string Skill = "ba:skill_logisticsmanager";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string PlanCreateCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.AddPlan";

        public const string PlanAssignCall =
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager";

        public const string WarehouseBindCall =
            "Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress";

        public const bool WritesDestinations = false;

        public static bool WarehousesReady(
            IReadOnlyList<LogisticsWarehouse>? warehouses,
            IReadOnlyList<LogisticsBind>? binds)
        {
            return NextWarehouse(warehouses, binds) == null;
        }

        public static string Ready(int day, string street, int number, int bound)
        {
            return "lm.ready version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " bound=" + bound.ToString(CultureInfo.InvariantCulture);
        }

        public static bool WarehouseBound(IReadOnlyList<LogisticsBind>? binds)
        {
            if (binds == null)
            {
                return false;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street.Length > 0
                    && bind.Number > 0
                    && bind.EmployeeId.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static LogisticsPick Decide(
            bool warehouseOwned,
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
            if (!warehouseOwned || !hqFitted || !hrReady || string.IsNullOrWhiteSpace(hqAddress))
            {
                return LogisticsPick.None();
            }

            var next = NextWarehouse(warehouses, binds);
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
                false);
        }

        public static LogisticsPick AssignDecide(
            bool warehouseOwned,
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
            var pick = Decide(
                warehouseOwned,
                hqFitted,
                hrReady,
                hqAddress,
                warehouses,
                binds,
                person,
                day,
                street,
                number);
            if (pick.Step == LogisticsStep.Bind || pick.Step == LogisticsStep.None)
            {
                return pick;
            }

            return LogisticsPick.None();
        }

        public static bool ReadyDue(int day, int lastReadyDay)
        {
            return day > 0 && day != lastReadyDay;
        }

        public static bool HoldSteady(bool warehousesReady, bool unseated)
        {
            return warehousesReady && !unseated;
        }

        public static string Hired(
            int day,
            string street,
            int number,
            string employee,
            float skill,
            string warehouseStreet,
            int warehouseNumber)
        {
            return "lm.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouseStreet ?? "") + " " + warehouseNumber.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
        }

        public static string Seated(
            int day,
            string street,
            int number,
            string employee,
            bool shift,
            string item = "")
        {
            var line = "lm.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " shift=" + (shift ? "1" : "0");
            if (!string.IsNullOrEmpty(item))
            {
                line += " item=" + item;
            }

            return line;
        }

        public static string Bound(
            int day,
            string street,
            int number,
            string employee,
            string warehouseStreet,
            int warehouseNumber,
            string hqAddress)
        {
            return "warehouse.bound version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (warehouseStreet ?? "")
                + " number=" + warehouseNumber.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " hq=" + (hqAddress ?? "")
                + " create=" + PlanCreateCall
                + " assign=" + PlanAssignCall
                + " bind=" + WarehouseBindCall;
        }

        public static int WeeklyHours(int openDays, int fromHour, int toHour)
        {
            if (openDays <= 0 || toHour <= fromHour)
            {
                return 0;
            }

            return openDays * (toHour - fromHour);
        }

        public static bool FullTimeMet(int weeklyHours)
        {
            return weeklyHours >= SchedulePolicy.FtMinHours
                && weeklyHours <= SchedulePolicy.FtNoOvertimeMax;
        }

        public static bool NeedsHourRepair(int weeklyHours)
        {
            return !FullTimeMet(weeklyHours);
        }

        public static string Hours(int day, string street, int number, string employee, int weeklyHours)
        {
            return "lm.hours version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " hours=" + weeklyHours.ToString(CultureInfo.InvariantCulture)
                + " from=" + HqFromHour.ToString(CultureInfo.InvariantCulture)
                + " to=" + HqToHour.ToString(CultureInfo.InvariantCulture);
        }

        public static string SeatMiss(int day, string street, int number, string employee, string reason)
        {
            return "lm.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " reason=" + (reason ?? "");
        }

        public static string Record(string? localAppData, string? line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return line ?? "";
            }

            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
            return line;
        }

        private static LogisticsPick Finish(
            LogisticsStep step,
            string employeeId,
            float skill,
            LogisticsWarehouse warehouse,
            int day,
            string street,
            int number,
            string hqAddress)
        {
            var hired = step == LogisticsStep.Hire
                ? Hired(day, street, number, employeeId, skill, warehouse.Street, warehouse.Number)
                : "";
            var bound = step == LogisticsStep.Bind
                ? Bound(day, street, number, employeeId, warehouse.Street, warehouse.Number, hqAddress)
                : "";
            return new LogisticsPick(
                step,
                employeeId,
                warehouse.Street,
                warehouse.Number,
                hired,
                bound,
                false);
        }

        private static LogisticsWarehouse? NextWarehouse(
            IReadOnlyList<LogisticsWarehouse>? warehouses,
            IReadOnlyList<LogisticsBind>? binds)
        {
            var open = OpenBind(binds);
            if (open != null)
            {
                var match = Find(warehouses, open.Street, open.Number);
                if (match != null && !match.Factory)
                {
                    return match;
                }

                return new LogisticsWarehouse(open.Street, open.Number, factory: false);
            }

            var bound = BoundKeys(binds);
            LogisticsWarehouse? hit = null;
            if (warehouses == null)
            {
                return null;
            }

            foreach (var warehouse in warehouses)
            {
                if (warehouse == null
                    || warehouse.Factory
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

        private static LogisticsBind? OpenBind(IReadOnlyList<LogisticsBind>? binds)
        {
            if (binds == null)
            {
                return null;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street.Length > 0
                    && bind.Number > 0
                    && bind.EmployeeId.Length == 0)
                {
                    return bind;
                }
            }

            return null;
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
                if (bind != null && bind.Street.Length > 0 && bind.Number > 0)
                {
                    keys.Add(Key(bind.Street, bind.Number));
                }
            }

            return keys;
        }

        private static LogisticsWarehouse? Find(
            IReadOnlyList<LogisticsWarehouse>? warehouses,
            string street,
            int number)
        {
            if (warehouses == null)
            {
                return null;
            }

            foreach (var warehouse in warehouses)
            {
                if (warehouse != null && warehouse.Street == street && warehouse.Number == number)
                {
                    return warehouse;
                }
            }

            return null;
        }

        private static string Key(string street, int number)
        {
            return street + " " + number.ToString(CultureInfo.InvariantCulture);
        }
    }
}
