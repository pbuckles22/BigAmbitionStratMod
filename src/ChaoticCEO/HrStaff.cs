using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public enum HrStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class HrWorker
    {
        public HrWorker(string id, bool store, bool bound, bool hq = false, bool warehouse = false)
        {
            Id = id ?? "";
            Store = store;
            Bound = bound;
            Hq = hq;
            Warehouse = warehouse;
        }

        public string Id { get; }

        public bool Store { get; }

        public bool Bound { get; }

        public bool Hq { get; }

        public bool Warehouse { get; }
    }

    public sealed class HrEmployee
    {
        public HrEmployee(string id, bool candidate, bool hr, string? street, int number)
        {
            Id = id ?? "";
            Candidate = candidate;
            Hr = hr;
            Street = street ?? "";
            Number = number;
        }

        public string Id { get; }

        public bool Candidate { get; }

        public bool Hr { get; }

        public string Street { get; }

        public int Number { get; }
    }

    public sealed class HrFixture
    {
        public HrFixture(string id, string name, string skill, bool workstation, bool assignable = false)
        {
            Id = id ?? "";
            Name = name ?? "";
            Skill = skill ?? "";
            Workstation = workstation;
            Assignable = assignable;
        }

        public string Id { get; }

        public string Name { get; }

        public string Skill { get; }

        public bool Workstation { get; }

        public bool Assignable { get; }
    }

    public sealed class HrShiftMark
    {
        public HrShiftMark(string employeeId, string itemId, bool open = true)
        {
            EmployeeId = employeeId ?? "";
            ItemId = itemId ?? "";
            Open = open;
        }

        public string EmployeeId { get; }

        public string ItemId { get; }

        public bool Open { get; }
    }

    public sealed class HrDesk
    {
        public HrDesk(string id, float skill, IReadOnlyList<string>? assigned, int liveMax = 0)
        {
            Id = id ?? "";
            Skill = skill;
            Assigned = assigned ?? Array.Empty<string>();
            LiveMax = liveMax;
        }

        public string Id { get; }

        public float Skill { get; }

        public IReadOnlyList<string> Assigned { get; }

        public int LiveMax { get; }
    }

    public sealed class HrLink
    {
        public HrLink(string managerId, string employeeId, bool drop)
        {
            ManagerId = managerId ?? "";
            EmployeeId = employeeId ?? "";
            Drop = drop;
        }

        public string ManagerId { get; }

        public string EmployeeId { get; }

        public bool Drop { get; }
    }

    public sealed class HrPerson
    {
        public HrPerson(string id, float skill, bool candidate)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }
    }

    public sealed class HrPick
    {
        public HrPick(
            HrStep step,
            string managerId,
            float skill,
            int maxEmployees,
            bool replaceAbsent,
            int trainingPerDay,
            int trainingTarget,
            IReadOnlyList<string> bind,
            string hiredLine,
            string boundLine,
            IReadOnlyList<HrLink>? links = null)
        {
            Step = step;
            ManagerId = managerId ?? "";
            Skill = skill;
            MaxEmployees = maxEmployees;
            ReplaceAbsent = replaceAbsent;
            TrainingPerDay = trainingPerDay;
            TrainingTarget = trainingTarget;
            Bind = bind ?? Array.Empty<string>();
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
            Links = links ?? Array.Empty<HrLink>();
        }

        public HrStep Step { get; }

        public string ManagerId { get; }

        public float Skill { get; }

        public int MaxEmployees { get; }

        public bool ReplaceAbsent { get; }

        public int TrainingPerDay { get; }

        public int TrainingTarget { get; }

        public IReadOnlyList<string> Bind { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public IReadOnlyList<HrLink> Links { get; }

        public static HrPick None()
        {
            return new HrPick(HrStep.None, "", 0f, 0, false, HrStaff.TrainingPerDay, HrStaff.TrainingTarget, Array.Empty<string>(), "", "");
        }
    }

    /// <summary>
    /// First HQ hire (story 10.5b). Capacity matches
    /// HrManagerHelper.CalculateMaxAssignableEmployees (.decompiled/.../HrManagerHelper.cs:40).
    /// Training matches HrManagerPlan.TrainEmployees primary gain
    /// (HrManagerHelper.PrimarySkillTrainingPerDay = 2) up to a target of 100.
    /// Purchasing and logistics staff stay off this plan.
    /// </summary>
    public static class HrStaff
    {
        private static readonly HashSet<string> Noted = new HashSet<string>(StringComparer.Ordinal);

        private static readonly HashSet<string> Furnished = new HashSet<string>(StringComparer.Ordinal);

        private static object? _save;

        public const int TrainingPerDay = 2;

        public const int TrainingTarget = 100;

        // strategy.md §7 and 02_hours_shifts_and_hr.md: after the training pair,
        // the next search is TotalStaff / Sum(HrCaps) >= 0.90. The 95% gate from
        // 10.5b.1 is retired.
        public const int SearchPercent = 90;

        public static bool SearchDue(int staff, int cap)
        {
            return cap > 0 && staff > 0 && staff * 100 >= cap * SearchPercent;
        }

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string AssignCall = "Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee";

        public const string PeerCall = "HrManagerPlan.assignedEmployees";

        public static string Workstation(IReadOnlyList<HrFixture>? fixtures)
        {
            var desks = Desks(fixtures);
            return desks.Count == 0 ? "" : desks[0];
        }

        public static List<string> Stations(IReadOnlyList<HrFixture>? fixtures)
        {
            var ids = new List<string>();
            AddDesks(ids, fixtures, fixture => fixture.Assignable && fixture.Skill == HqPlans.HrSkill);
            AddDesks(ids, fixtures, fixture => fixture.Assignable && !Cleaning(fixture));
            return ids;
        }

        public static bool Listed(string? itemId, IReadOnlyCollection<string>? gridIds)
        {
            return !string.IsNullOrEmpty(itemId) && HoldsItem(gridIds, itemId);
        }

        public static bool UnassignedWorkplace(string? street, int number)
        {
            return string.IsNullOrEmpty(street) || number <= 0;
        }

        public static bool PlaceKept(string? street, int number, string? keptStation)
        {
            return !string.IsNullOrEmpty(keptStation) && UnassignedWorkplace(street, number);
        }

        public static bool PlaceShifted(string? street, int number, bool onSchedule)
        {
            return onSchedule && UnassignedWorkplace(street, number);
        }

        public static List<string> Spare(IReadOnlyList<HrEmployee?>? employees, string? hqStreet, int hqNumber)
        {
            var ids = new List<string>();
            if (employees == null)
            {
                return ids;
            }

            var street = hqStreet ?? "";
            foreach (var employee in employees)
            {
                if (!HiredHr(employee) || ids.Contains(employee!.Id))
                {
                    continue;
                }

                if (employee.Street == street && employee.Number == hqNumber && !UnassignedWorkplace(employee.Street, employee.Number))
                {
                    ids.Add(employee.Id);
                }
            }

            foreach (var employee in employees)
            {
                if (!HiredHr(employee) || ids.Contains(employee!.Id))
                {
                    continue;
                }

                if (UnassignedWorkplace(employee.Street, employee.Number))
                {
                    ids.Add(employee.Id);
                }
            }

            return ids;
        }

        public static List<string> SeatOrder(
            IReadOnlyList<string>? planned,
            IReadOnlyList<string>? spare,
            string? excludeId = null)
        {
            var order = new List<string>();
            AddIds(order, planned, excludeId);
            AddIds(order, spare, excludeId);
            return order;
        }

        public static List<string> HireLogs(
            bool claimed,
            string? hiredLine,
            string? seatedLine,
            string? seatMissLine,
            IReadOnlyList<string>? laterLines)
        {
            var lines = new List<string>();
            if (claimed && !string.IsNullOrEmpty(hiredLine))
            {
                lines.Add(hiredLine);
            }

            if (!string.IsNullOrEmpty(seatedLine))
            {
                lines.Add(seatedLine);
            }

            if (!string.IsNullOrEmpty(seatMissLine))
            {
                lines.Add(seatMissLine);
            }

            if (laterLines != null)
            {
                foreach (var line in laterLines)
                {
                    if (!string.IsNullOrEmpty(line))
                    {
                        lines.Add(line);
                    }
                }
            }

            return lines;
        }

        public static bool GridReady(int listedCount)
        {
            return listedCount > 0;
        }

        public static bool OnSchedule(bool gridReady, bool listed, bool scheduleRow)
        {
            return gridReady ? listed : scheduleRow;
        }

        public static void Reset()
        {
            Noted.Clear();
            Furnished.Clear();
            _save = null;
        }

        public static void ResetIfNewSave(object? save)
        {
            if (save == null || ReferenceEquals(_save, save))
            {
                return;
            }

            Noted.Clear();
            Furnished.Clear();
            _save = save;
        }

        public static bool NoteOnce(string? key)
        {
            return Noted.Add(key ?? "");
        }

        public static bool FurnishOnce(string? key)
        {
            return Furnished.Add(key ?? "");
        }

        public static string KeptStation(
            string? managerId,
            IReadOnlyList<string>? stations,
            IReadOnlyList<HrShiftMark>? shifts)
        {
            return OwnedDesk(managerId, stations, shifts, new[] { managerId ?? "" });
        }

        public static string Reclaim(
            string? assignedId,
            IReadOnlyCollection<string>? taken,
            IReadOnlyList<string>? hqHr)
        {
            if (!string.IsNullOrEmpty(assignedId) || hqHr == null)
            {
                return "";
            }

            foreach (var id in hqHr)
            {
                if (string.IsNullOrEmpty(id) || HoldsItem(taken, id))
                {
                    continue;
                }

                return id;
            }

            return "";
        }

        public static List<string> ExtraStations(
            string? managerId,
            IReadOnlyList<string>? stations,
            IReadOnlyList<HrShiftMark>? shifts)
        {
            var extra = new List<string>();
            var keep = KeptStation(managerId, stations, shifts);
            if (stations == null)
            {
                return extra;
            }

            foreach (var item in stations)
            {
                if (item.Length == 0 || item == keep || !Holds(managerId, item, shifts))
                {
                    continue;
                }

                extra.Add(item);
            }

            return extra;
        }

        public static List<string> Desks(IReadOnlyList<HrFixture>? fixtures)
        {
            var ids = new List<string>();
            AddDesks(ids, fixtures, fixture => fixture.Skill == HqPlans.HrSkill);
            AddDesks(ids, fixtures, fixture => fixture.Workstation && IsDesk(fixture.Name));
            AddDesks(ids, fixtures, fixture => IsDesk(fixture.Name));
            AddDesks(ids, fixtures, fixture => fixture.Workstation);
            return ids;
        }

        public static string OwnedDesk(
            string? managerId,
            IReadOnlyList<string>? desks,
            IReadOnlyList<HrShiftMark>? shifts,
            IReadOnlyList<string>? managerOrder)
        {
            if (string.IsNullOrEmpty(managerId) || desks == null || managerOrder == null)
            {
                return "";
            }

            foreach (var item in desks)
            {
                if (string.IsNullOrEmpty(item))
                {
                    continue;
                }

                foreach (var id in managerOrder)
                {
                    if (!Holds(id, item, shifts))
                    {
                        continue;
                    }

                    if (id == managerId)
                    {
                        return item;
                    }

                    break;
                }
            }

            return "";
        }

        public static bool DeskTaken(string? itemId, IReadOnlyList<HrShiftMark>? shifts)
        {
            if (string.IsNullOrEmpty(itemId) || shifts == null)
            {
                return false;
            }

            foreach (var shift in shifts)
            {
                if (shift != null && shift.Open && shift.ItemId == itemId && shift.EmployeeId.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static int FreeCount(IReadOnlyList<string>? desks, IReadOnlyCollection<string>? taken)
        {
            if (desks == null)
            {
                return 0;
            }

            var free = 0;
            foreach (var item in desks)
            {
                if (item.Length == 0 || HoldsItem(taken, item))
                {
                    continue;
                }

                free++;
            }

            return free;
        }

        public const string GrowDesk = "ba:itemname_officedesk1";

        public const string GrowChair = "ba:itemname_officechair2";

        public const string GrowComputer = "ba:itemname_computer";

        public static bool GrowStation(string? item)
        {
            return item == GrowComputer;
        }

        public static bool NeedDesk(int freeDesks)
        {
            return freeDesks < 2;
        }

        public static string DeskGrown(int day, string street, int number, string item, int free)
        {
            return "hq.desk version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + (item ?? "")
                + " free=" + free.ToString(CultureInfo.InvariantCulture)
                + " call=BuildingRegistration.AddItemInstanceToBuilding";
        }

        public static string OpenDesk(IReadOnlyList<string>? desks, IReadOnlyCollection<string>? taken)
        {
            if (desks == null)
            {
                return "";
            }

            foreach (var item in desks)
            {
                if (item.Length == 0)
                {
                    continue;
                }

                if (HoldsItem(taken, item))
                {
                    continue;
                }

                return item;
            }

            return "";
        }

        private static bool HiredHr(HrEmployee? employee)
        {
            return employee != null && !employee.Candidate && employee.Hr && employee.Id.Length > 0;
        }

        private static void AddIds(List<string> order, IReadOnlyList<string>? ids, string? excludeId)
        {
            if (ids == null)
            {
                return;
            }

            foreach (var id in ids)
            {
                if (string.IsNullOrEmpty(id) || id == excludeId || order.Contains(id))
                {
                    continue;
                }

                order.Add(id);
            }
        }

        private static bool HoldsItem(IReadOnlyCollection<string>? taken, string item)
        {
            if (taken == null)
            {
                return false;
            }

            foreach (var held in taken)
            {
                if (held == item)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Cleaning(HrFixture fixture)
        {
            if (fixture.Skill == HqPlans.HrSkill)
            {
                return false;
            }

            var name = fixture.Name ?? "";
            return name.IndexOf("cleaningstation", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool Holds(string? managerId, string itemId, IReadOnlyList<HrShiftMark>? shifts)
        {
            if (string.IsNullOrEmpty(managerId) || shifts == null)
            {
                return false;
            }

            foreach (var shift in shifts)
            {
                if (shift != null && shift.Open && shift.EmployeeId == managerId && shift.ItemId == itemId)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddDesks(List<string> ids, IReadOnlyList<HrFixture>? fixtures, Func<HrFixture, bool> match)
        {
            if (fixtures == null)
            {
                return;
            }

            foreach (var fixture in fixtures)
            {
                if (fixture == null || fixture.Id.Length == 0 || ids.Contains(fixture.Id) || !match(fixture))
                {
                    continue;
                }

                ids.Add(fixture.Id);
            }
        }

        public static int MaxEmployees(float skill)
        {
            if (skill < 0f)
            {
                skill = 0f;
            }

            if (skill > 100f)
            {
                skill = 100f;
            }

            return 10 + (int)Math.Floor(skill / 5f / 5f) * 10;
        }

        public static int Train(float skill)
        {
            var room = TrainingTarget - skill;
            if (room <= 0f)
            {
                return 0;
            }

            var gain = room < TrainingPerDay ? room : TrainingPerDay;
            return (int)Math.Round(gain, MidpointRounding.AwayFromZero);
        }

        public static HrPick Decide(
            bool stageTwo,
            bool hqFitted,
            string? hqAddress,
            string? managerId,
            float managerSkill,
            HrPerson? person,
            IReadOnlyList<HrWorker>? staff,
            int day,
            string? street,
            int number)
        {
            if (!stageTwo || !hqFitted || string.IsNullOrWhiteSpace(hqAddress))
            {
                return HrPick.None();
            }

            var desks = new List<HrDesk>();
            var seated = managerId ?? "";
            if (seated.Length > 0)
            {
                var assigned = new List<string>();
                if (staff != null)
                {
                    foreach (var worker in staff)
                    {
                        if (worker != null && worker.Bound && Bindable(worker) && worker.Id.Length > 0 && worker.Id != seated)
                        {
                            assigned.Add(worker.Id);
                        }
                    }
                }

                desks.Add(new HrDesk(seated, managerSkill, assigned));
            }

            return Grow(stageTwo, hqFitted, hqAddress, desks, person, staff, day, street, number);
        }

        public static HrPick Grow(
            bool stageTwo,
            bool hqFitted,
            string? hqAddress,
            IReadOnlyList<HrDesk>? desks,
            HrPerson? spare,
            IReadOnlyList<HrWorker>? staff,
            int day,
            string? street,
            int number)
        {
            if (!stageTwo || !hqFitted || string.IsNullOrWhiteSpace(hqAddress))
            {
                return HrPick.None();
            }

            var roster = Roster(desks);
            var unbound = Unbound(staff, roster);
            var cap = Cap(roster);
            // Pair the first two managers so they train each other. Skill sizes
            // each cap; it does not delay the pair. A later manager waits for
            // 90% combined occupancy, or for people who no longer fit.
            var need = roster.Count < 2
                || unbound.Count > Room(roster)
                || SearchDue(TotalStaff(roster, staff), cap);
            var hiring = need && spare != null && spare.Id.Length > 0 && !roster.Exists(desk => desk.Id == spare.Id);
            if (need && !hiring)
            {
                var links = Place(roster, unbound, StoreIds(staff));
                if (roster.Count == 0)
                {
                    return new HrPick(
                        HrStep.Order,
                        "",
                        0f,
                        0,
                        false,
                        TrainingPerDay,
                        TrainingTarget,
                        Array.Empty<string>(),
                        "",
                        "",
                        links);
                }

                return Finish(HrStep.Order, "", 0f, 0, links, day, street ?? "", number, roster);
            }

            if (hiring)
            {
                roster.Add(new DeskWork(spare!.Id, spare.Skill, MaxEmployees(spare.Skill), new List<string>()));
                roster.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            }

            var placed = Place(roster, unbound, StoreIds(staff));
            var step = hiring ? HrStep.Hire : placed.Count == 0 ? HrStep.None : HrStep.Bind;
            var manager = hiring ? spare!.Id : Lead(roster, placed);
            var skill = hiring ? spare!.Skill : SkillOf(roster, manager);
            if (step == HrStep.None)
            {
                return HrPick.None();
            }

            return Finish(step, manager, skill, MaxEmployees(skill), placed, day, street ?? "", number, roster);
        }

        public static string Hired(int day, string street, int number, string employee, float skill, int max)
        {
            return "hr.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " max=" + max.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
        }

        public static string Seated(int day, string street, int number, string employee, int max, bool shift, string item = "")
        {
            var line = "hr.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " assign=" + AssignCall
                + " max=" + max.ToString(CultureInfo.InvariantCulture)
                + " shift=" + (shift ? "1" : "0");
            if (!string.IsNullOrEmpty(item))
            {
                line += " item=" + item;
            }

            return line;
        }

        public static string Reclaimed(int day, string street, int number, string employee)
        {
            return "hr.reclaimed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " call=" + AssignCall;
        }

        public static string Placed(int day, string street, int number, string employee)
        {
            return "hr.placed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "");
        }

        public static string Kept(int day, string street, int number, string employee, string item)
        {
            return "hr.kept version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " item=" + (item ?? "");
        }

        // Last hr.kept or hr.seated item per employee, per day. A later seat on
        // a different desk clears the earlier keep. Two employees still on one
        // item are a shared desk.
        public static List<string> SharedDesk(IEnumerable<string>? lines)
        {
            return SharedDesk(lines, 0);
        }

        public static List<string> LatestSharedDesk(IEnumerable<string>? lines)
        {
            var latest = 0;
            if (lines != null)
            {
                foreach (var line in lines)
                {
                    var day = DayOf(line);
                    if (day > latest)
                    {
                        latest = day;
                    }
                }
            }

            return SharedDesk(lines, latest);
        }

        private static List<string> SharedDesk(IEnumerable<string>? lines, int onlyDay)
        {
            var last = new Dictionary<string, string>();
            if (lines != null)
            {
                foreach (var line in lines)
                {
                    if (line == null || (line.IndexOf("hr.kept ", StringComparison.Ordinal) != 0
                        && line.IndexOf("hr.seated ", StringComparison.Ordinal) != 0))
                    {
                        continue;
                    }

                    var day = DayOf(line);
                    var employee = Field(line, "employee");
                    var item = Field(line, "item");
                    if (day <= 0 || employee.Length == 0 || item.Length == 0)
                    {
                        continue;
                    }

                    if (onlyDay > 0 && day != onlyDay)
                    {
                        continue;
                    }

                    last[day.ToString(CultureInfo.InvariantCulture) + "|" + employee] = item;
                }
            }

            var byItem = new Dictionary<string, List<string>>();
            foreach (var pair in last)
            {
                var day = pair.Key.Substring(0, pair.Key.IndexOf('|'));
                var employee = pair.Key.Substring(pair.Key.IndexOf('|') + 1);
                var key = day + "|" + pair.Value;
                if (!byItem.TryGetValue(key, out var people))
                {
                    people = new List<string>();
                    byItem[key] = people;
                }

                if (!people.Contains(employee))
                {
                    people.Add(employee);
                }
            }

            var shares = new List<string>();
            foreach (var pair in byItem)
            {
                if (pair.Value.Count < 2)
                {
                    continue;
                }

                shares.Add("day=" + pair.Key.Substring(0, pair.Key.IndexOf('|'))
                    + " item=" + pair.Key.Substring(pair.Key.IndexOf('|') + 1)
                    + " employees=" + pair.Value.Count.ToString(CultureInfo.InvariantCulture));
            }

            shares.Sort(StringComparer.Ordinal);
            return shares;
        }

        private static int DayOf(string? line)
        {
            var text = Field(line, "day");
            int day;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out day))
            {
                return 0;
            }

            return day;
        }

        private static string Field(string? line, string key)
        {
            if (line == null || key == null)
            {
                return "";
            }

            var token = key + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            at += token.Length;
            var end = line.IndexOf(' ', at);
            if (end < 0)
            {
                end = line.Length;
            }

            return line.Substring(at, end - at);
        }

        public static string SharedItem(
            IReadOnlyList<string>? order,
            IReadOnlyList<HrShiftMark>? shifts)
        {
            if (order == null || shifts == null)
            {
                return "";
            }

            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var shift in shifts)
            {
                if (shift == null || !shift.Open || shift.ItemId.Length == 0 || shift.EmployeeId.Length == 0)
                {
                    continue;
                }

                if (!HoldsOrder(order, shift.EmployeeId))
                {
                    continue;
                }

                string first;
                if (seen.TryGetValue(shift.ItemId, out first) && first != shift.EmployeeId)
                {
                    return shift.ItemId;
                }

                if (!seen.ContainsKey(shift.ItemId))
                {
                    seen[shift.ItemId] = shift.EmployeeId;
                }
            }

            return "";
        }

        private static bool HoldsOrder(IReadOnlyList<string> order, string employeeId)
        {
            foreach (var id in order)
            {
                if (id == employeeId)
                {
                    return true;
                }
            }

            return false;
        }

        public static string Shared(int day, string street, int number, string item)
        {
            return "hr.shared version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + (item ?? "");
        }

        public static string SeatMiss(int day, string street, int number, string employee, string note)
        {
            return "hr.seatmiss version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " " + (note ?? "");
        }

        public static string Bound(int day, string street, int number, string employee, IReadOnlyList<string> staff)
        {
            var ids = staff ?? Array.Empty<string>();
            return "hr.bound version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " count=" + ids.Count.ToString(CultureInfo.InvariantCulture)
                + " replace=true"
                + " train=" + TrainingPerDay.ToString(CultureInfo.InvariantCulture)
                + " target=" + TrainingTarget.ToString(CultureInfo.InvariantCulture)
                + " staff=" + string.Join(",", ids);
        }

        public static string Peer(int day, string street, int number, string manager, string employee)
        {
            return "hr.peer version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " manager=" + (manager ?? "")
                + " employee=" + (employee ?? "")
                + " call=" + PeerCall;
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

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static bool IsDesk(string? name)
        {
            var item = name ?? "";
            if (item.StartsWith("ba:itemname_deskplant", StringComparison.Ordinal))
            {
                return false;
            }

            return item.StartsWith("ba:itemname_officedesk", StringComparison.Ordinal)
                || item == "ba:itemname_computer"
                || item == "ba:itemname_desktopcomputer";
        }

        private sealed class DeskWork
        {
            public DeskWork(string id, float skill, int max, List<string> have)
            {
                Id = id;
                Skill = skill;
                Max = max;
                Have = have;
            }

            public string Id { get; }

            public float Skill { get; }

            public int Max { get; }

            public List<string> Have { get; }

            public bool Has(string id)
            {
                return Have.Contains(id);
            }

            public string DropStore(HashSet<string> store)
            {
                for (var i = Have.Count - 1; i >= 0; i--)
                {
                    if (store.Contains(Have[i]))
                    {
                        var id = Have[i];
                        Have.RemoveAt(i);
                        return id;
                    }
                }

                return "";
            }
        }

        private static List<DeskWork> Roster(IReadOnlyList<HrDesk>? desks)
        {
            var roster = new List<DeskWork>();
            if (desks == null)
            {
                return roster;
            }

            foreach (var desk in desks)
            {
                if (desk == null || desk.Id.Length == 0 || roster.Exists(row => row.Id == desk.Id))
                {
                    continue;
                }

                var have = new List<string>();
                foreach (var id in desk.Assigned)
                {
                    if (!string.IsNullOrEmpty(id) && id != desk.Id && !have.Contains(id))
                    {
                        have.Add(id);
                    }
                }

                have.Sort(StringComparer.Ordinal);
                var cap = desk.LiveMax > 0 ? desk.LiveMax : MaxEmployees(desk.Skill);
                roster.Add(new DeskWork(desk.Id, desk.Skill, cap, have));
            }

            roster.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return roster;
        }

        private static bool Bindable(HrWorker worker)
        {
            return worker.Store || worker.Hq || worker.Warehouse;
        }

        private static HashSet<string> StoreIds(IReadOnlyList<HrWorker>? staff)
        {
            var store = new HashSet<string>(StringComparer.Ordinal);
            if (staff == null)
            {
                return store;
            }

            foreach (var worker in staff)
            {
                if (worker != null && Bindable(worker) && worker.Id.Length > 0)
                {
                    store.Add(worker.Id);
                }
            }

            return store;
        }

        private static List<string> Unbound(IReadOnlyList<HrWorker>? staff, List<DeskWork> roster)
        {
            var open = new List<string>();
            if (staff == null)
            {
                return open;
            }

            foreach (var worker in staff)
            {
                if (worker == null || !Bindable(worker) || worker.Bound || worker.Id.Length == 0 || open.Contains(worker.Id))
                {
                    continue;
                }

                if (roster.Exists(desk => desk.Id == worker.Id))
                {
                    continue;
                }

                open.Add(worker.Id);
            }

            open.Sort(StringComparer.Ordinal);
            return open;
        }

        private static int Cap(List<DeskWork> roster)
        {
            var cap = 0;
            foreach (var desk in roster)
            {
                cap += desk.Max;
            }

            return cap;
        }

        private static int TotalStaff(List<DeskWork> roster, IReadOnlyList<HrWorker>? staff)
        {
            var managers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var desk in roster)
            {
                managers.Add(desk.Id);
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (staff == null)
            {
                return 0;
            }

            foreach (var worker in staff)
            {
                if (worker == null || !Bindable(worker) || worker.Id.Length == 0 || managers.Contains(worker.Id))
                {
                    continue;
                }

                seen.Add(worker.Id);
            }

            return seen.Count;
        }

        private static int Room(List<DeskWork> roster)
        {
            var count = roster.Count;
            var room = 0;
            for (var i = 0; i < count; i++)
            {
                var peer = count >= 2 ? roster[(i + 1) % count].Id : "";
                var reserve = peer.Length > 0 && !roster[i].Has(peer) ? 1 : 0;
                var open = roster[i].Max - roster[i].Have.Count - reserve;
                if (open > 0)
                {
                    room += open;
                }
            }

            return room;
        }

        private static List<HrLink> Place(List<DeskWork> roster, List<string> unbound, HashSet<string> store)
        {
            var links = new List<HrLink>();
            var count = roster.Count;
            if (count >= 2)
            {
                for (var i = 0; i < count; i++)
                {
                    var peer = roster[(i + 1) % count].Id;
                    if (roster[i].Has(peer))
                    {
                        continue;
                    }

                    if (roster[i].Have.Count >= roster[i].Max)
                    {
                        var drop = roster[i].DropStore(store);
                        if (drop.Length > 0)
                        {
                            links.Add(new HrLink(roster[i].Id, drop, drop: true));
                            if (!unbound.Contains(drop))
                            {
                                unbound.Add(drop);
                            }
                        }
                    }

                    if (roster[i].Have.Count < roster[i].Max)
                    {
                        links.Add(new HrLink(roster[i].Id, peer, drop: false));
                        roster[i].Have.Add(peer);
                    }
                }
            }

            unbound.Sort(StringComparer.Ordinal);
            foreach (var id in unbound)
            {
                DeskWork? seat = null;
                foreach (var desk in roster)
                {
                    if (desk.Have.Count < desk.Max && !desk.Has(id))
                    {
                        seat = desk;
                        break;
                    }
                }

                if (seat == null)
                {
                    break;
                }

                links.Add(new HrLink(seat.Id, id, drop: false));
                seat.Have.Add(id);
            }

            return links;
        }

        private static string Lead(List<DeskWork> roster, List<HrLink> links)
        {
            foreach (var link in links)
            {
                if (!link.Drop && link.ManagerId.Length > 0)
                {
                    return link.ManagerId;
                }
            }

            return roster.Count == 0 ? "" : roster[0].Id;
        }

        private static float SkillOf(List<DeskWork> roster, string manager)
        {
            foreach (var desk in roster)
            {
                if (desk.Id == manager)
                {
                    return desk.Skill;
                }
            }

            return 0f;
        }

        private static HrPick Finish(
            HrStep step,
            string manager,
            float skill,
            int max,
            List<HrLink> links,
            int day,
            string street,
            int number,
            List<DeskWork> roster)
        {
            var bind = new List<string>();
            var managers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var desk in roster)
            {
                managers.Add(desk.Id);
            }

            foreach (var link in links)
            {
                if (!link.Drop && link.ManagerId == manager && !managers.Contains(link.EmployeeId))
                {
                    bind.Add(link.EmployeeId);
                }
            }

            var hiredLine = step == HrStep.Hire
                ? Hired(day, street, number, manager, skill, max)
                : "";
            var boundLine = bind.Count == 0
                ? ""
                : Bound(day, street, number, manager, bind);
            return new HrPick(
                step,
                manager,
                skill,
                max,
                true,
                TrainingPerDay,
                TrainingTarget,
                bind,
                hiredLine,
                boundLine,
                links);
        }

    }
}
