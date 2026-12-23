using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using Buildings.Office.Headquarters;
using BusinessLayoutSets;
using Entities;
using Helpers;
using UnityEngine;

namespace ChaoticCEO
{
    public static class HrStaffBridge
    {
        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            HrStaff.ResetIfNewSave(current);
            var plans = PlansAt(current, hq);
            var desks = new List<HrDesk>();
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var plan in plans)
            {
                var seated = plan.assignedEmployeeId ?? "";
                if (seated.Length == 0 || !taken.Add(seated))
                {
                    continue;
                }

                desks.Add(new HrDesk(seated, SkillOf(current, seated), plan.assignedEmployees, plan.MaxEmployees));
            }

            Rebind(localAppData, current, hq, plans, desks, taken);

            var person = Person(current, hq, taken);
            var pick = HrStaff.Grow(
                stageTwo: true,
                hqFitted: true,
                hqAddress: (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString(),
                desks,
                person,
                Workers(current, plans),
                current.Day,
                hq.StreetName,
                hq.StreetNumber);
            if (pick.Step == HrStep.None)
            {
                SeatAll(localAppData, current, hq, desks);
                return;
            }

            if (pick.Step == HrStep.Hire)
            {
                var claimed = person == null || person.Candidate;
                var hired = Hire(localAppData, current, hq, person);
                if (hired == null || string.IsNullOrEmpty(hired.id))
                {
                    return;
                }

                SeatAll(localAppData, current, hq, desks, claimed ? hired.id : null);
                var open = OpenDesk(hq);
                var shifted = open.Length > 0 && Seat(hq, hired, open);
                var plan = OpenPlan(current, hq, pick.TrainingTarget);
                plan.AssignEmployee(hired.id);
                if (!plans.Contains(plan))
                {
                    plans.Add(plan);
                }

                taken.Add(hired.id);
                var later = new List<string>();
                Apply(localAppData, current, hq, plans, pick.Links, taken, later);
                SaveGameManager.MarkChange();
                var miss = shifted
                    ? ""
                    : HrStaff.SeatMiss(current.Day, hq.StreetName ?? "", hq.StreetNumber, hired.id, MissNote(hq));
                foreach (var line in HrStaff.HireLogs(
                    claimed,
                    pick.HiredLine,
                    HrStaff.Seated(current.Day, hq.StreetName ?? "", hq.StreetNumber, hired.id, pick.MaxEmployees, shifted, open),
                    miss,
                    later))
                {
                    HrStaff.Record(localAppData, line);
                }

                return;
            }

            if (pick.Step == HrStep.Order)
            {
                Apply(localAppData, current, hq, plans, pick.Links, taken);
                AgencyHireBridge.Ready(localAppData, hq, HqPlans.HrSkill, "hq-hr", out _);
                SeatAll(localAppData, current, hq, desks);
                return;
            }

            Apply(localAppData, current, hq, plans, pick.Links, taken);
            SaveGameManager.MarkChange();
            SeatAll(localAppData, current, hq, desks);
        }

        private static EmployeeInstance? Hire(string localAppData, GameInstance current, BuildingRegistration hq, HrPerson? person)
        {
            if (person != null && !person.Candidate)
            {
                return Find(current, person.Id);
            }

            return AgencyHireBridge.Claim(localAppData, hq, HqPlans.HrSkill, "hq-hr");
        }

        private static void Apply(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            List<HrManagerPlan> plans,
            IReadOnlyList<HrLink> links,
            HashSet<string> managers,
            List<string>? deferred = null)
        {
            if (links == null || links.Count == 0)
            {
                return;
            }

            foreach (var link in links)
            {
                if (link == null || !link.Drop)
                {
                    continue;
                }

                var plan = PlanOf(plans, link.ManagerId);
                if (plan == null || string.IsNullOrEmpty(link.EmployeeId))
                {
                    continue;
                }

                plan.assignedEmployees.Remove(link.EmployeeId);
                var employee = Find(current, link.EmployeeId);
                if (employee != null && employee.assignedHrManagerPlanId == plan.id)
                {
                    employee.assignedHrManagerPlanId = null;
                }
            }

            var added = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var link in links)
            {
                if (link == null || link.Drop || string.IsNullOrEmpty(link.EmployeeId))
                {
                    continue;
                }

                var plan = PlanOf(plans, link.ManagerId);
                if (plan == null || plan.assignedEmployees.Contains(link.EmployeeId))
                {
                    continue;
                }

                if (plan.NumberOfAssignedEmployees >= plan.MaxEmployees)
                {
                    continue;
                }

                var employee = Find(current, link.EmployeeId);
                if (employee == null)
                {
                    continue;
                }

                plan.assignedEmployees.Add(link.EmployeeId);
                employee.assignedHrManagerPlanId = plan.id;
                plan.replaceAbsentEmployees = true;
                plan.trainingTarget = HrStaff.TrainingTarget;
                if (managers.Contains(link.EmployeeId))
                {
                    Keep(
                        deferred,
                        localAppData,
                        HrStaff.Peer(current.Day, hq.StreetName ?? "", hq.StreetNumber, link.ManagerId, link.EmployeeId));
                    continue;
                }

                if (!added.TryGetValue(link.ManagerId, out var staff))
                {
                    staff = new List<string>();
                    added[link.ManagerId] = staff;
                }

                staff.Add(link.EmployeeId);
            }

            foreach (var pair in added)
            {
                Keep(
                    deferred,
                    localAppData,
                    HrStaff.Bound(current.Day, hq.StreetName ?? "", hq.StreetNumber, pair.Key, pair.Value));
            }

            if (added.Count > 0 || links.Count > 0)
            {
                SaveGameManager.MarkChange();
            }
        }

        private static void Keep(List<string>? deferred, string localAppData, string line)
        {
            if (deferred != null)
            {
                deferred.Add(line);
                return;
            }

            HrStaff.Record(localAppData, line);
        }

        private static void SeatAll(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            List<HrDesk> desks,
            string? excludeId = null)
        {
            EnsureDesks(hq);
            var stations = HrStaff.Stations(Fixtures(hq));
            var shifts = ShiftMarks(hq);
            var planned = new List<string>();
            foreach (var desk in desks)
            {
                if (desk != null && desk.Id.Length > 0)
                {
                    planned.Add(desk.Id);
                }
            }

            var order = HrStaff.SeatOrder(planned, HqHr(current, hq), excludeId);
            PlaceShifted(localAppData, current, hq, shifts);
            var shared = HrStaff.SharedItem(order, shifts);
            if (shared.Length > 0
                && HrStaff.NoteOnce("shared:" + current.Day.ToString() + ":" + shared))
            {
                HrStaff.Record(
                    localAppData,
                    HrStaff.Shared(current.Day, hq.StreetName ?? "", hq.StreetNumber, shared));
            }

            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var managerId in order)
            {
                var kept = HrStaff.KeptStation(managerId, stations, shifts);
                if (kept.Length > 0)
                {
                    taken.Add(kept);
                }
            }

            foreach (var item in stations)
            {
                if (taken.Contains(item))
                {
                    continue;
                }

                foreach (var shift in shifts)
                {
                    if (shift == null || !shift.Open || shift.ItemId != item || shift.EmployeeId.Length == 0)
                    {
                        continue;
                    }

                    if (!order.Contains(shift.EmployeeId))
                    {
                        taken.Add(item);
                        break;
                    }
                }
            }

            foreach (var managerId in order)
            {
                var kept = HrStaff.OwnedDesk(managerId, stations, shifts, order);
                var item = kept;
                if (item.Length == 0)
                {
                    item = HrStaff.OpenDesk(stations, taken);
                    if (item.Length > 0)
                    {
                        taken.Add(item);
                    }
                }

                if (ClearOtherShifts(hq, managerId, item) > 0)
                {
                    var employee = Find(current, managerId);
                    if (employee != null && hq.scheduleDays != null)
                    {
                        employee.UpdateWeeklyHoursAndDays(hq.scheduleDays);
                        employee.UpdateAssignedWorkStationItems();
                        SaveGameManager.MarkChange();
                    }
                }

                if (kept.Length == 0)
                {
                    SeatOne(localAppData, current, hq, managerId, item);
                }
                else if (PlaceKept(current, hq, managerId, kept))
                {
                    if (HrStaff.NoteOnce("place:" + current.Day.ToString() + ":" + managerId))
                    {
                        HrStaff.Record(
                            localAppData,
                            HrStaff.Placed(current.Day, hq.StreetName ?? "", hq.StreetNumber, managerId));
                    }
                }
                else if (HrStaff.NoteOnce(current.Day.ToString() + ":" + managerId))
                {
                    HrStaff.Record(
                        localAppData,
                        HrStaff.Kept(current.Day, hq.StreetName ?? "", hq.StreetNumber, managerId, kept));
                }
            }
        }

        private static void EnsureDesks(BuildingRegistration hq)
        {
            if (HrStaff.Stations(Fixtures(hq)).Count == 0)
            {
                EnsureWorkstation(hq);
            }
        }

        internal static string OpenDesk(BuildingRegistration hq)
        {
            EnsureDesks(hq);
            var stations = HrStaff.Stations(Fixtures(hq));
            var shifts = ShiftMarks(hq);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in stations)
            {
                if (HrStaff.DeskTaken(item, shifts))
                {
                    taken.Add(item);
                }
            }

            return HrStaff.OpenDesk(stations, taken);
        }

        private static void PlaceShifted(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            List<HrShiftMark> shifts)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var shift in shifts)
            {
                if (shift == null || !shift.Open || shift.EmployeeId.Length == 0 || !seen.Add(shift.EmployeeId))
                {
                    continue;
                }

                var employee = Find(current, shift.EmployeeId);
                if (employee == null)
                {
                    continue;
                }

                var address = employee.assignedAddress;
                var street = address == null ? "" : address.streetName;
                var number = address == null ? 0 : address.streetNumber;
                if (!HrStaff.PlaceShifted(street, number, true))
                {
                    continue;
                }

                employee.assignedAddress = hq.Address;
                SaveGameManager.MarkChange();
                if (HrStaff.NoteOnce("place:" + current.Day.ToString() + ":" + shift.EmployeeId))
                {
                    HrStaff.Record(
                        localAppData,
                        HrStaff.Placed(current.Day, hq.StreetName ?? "", hq.StreetNumber, shift.EmployeeId));
                }
            }
        }

        private static bool PlaceKept(GameInstance current, BuildingRegistration hq, string managerId, string kept)
        {
            var employee = Find(current, managerId);
            if (employee == null)
            {
                return false;
            }

            var address = employee.assignedAddress;
            var street = address == null ? "" : address.streetName;
            var number = address == null ? 0 : address.streetNumber;
            if (!HrStaff.PlaceKept(street, number, kept))
            {
                return false;
            }

            employee.assignedAddress = hq.Address;
            SaveGameManager.MarkChange();
            return true;
        }

        private static void SeatOne(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            string managerId,
            string itemId)
        {
            if (managerId.Length == 0)
            {
                return;
            }

            var employee = Find(current, managerId);
            if (employee == null || string.IsNullOrEmpty(employee.id))
            {
                HrStaff.Record(
                    localAppData,
                    HrStaff.SeatMiss(current.Day, hq.StreetName ?? "", hq.StreetNumber, managerId, "missing=employee"));
                return;
            }

            var shifted = itemId.Length > 0 && Seat(hq, employee, itemId);
            if (!shifted)
            {
                HrStaff.Record(
                    localAppData,
                    HrStaff.SeatMiss(current.Day, hq.StreetName ?? "", hq.StreetNumber, employee.id, MissNote(hq)));
                return;
            }

            SaveGameManager.MarkChange();
            HrStaff.Record(
                localAppData,
                HrStaff.Seated(
                    current.Day,
                    hq.StreetName ?? "",
                    hq.StreetNumber,
                    employee.id,
                    HrStaff.MaxEmployees(SkillOf(current, managerId)),
                    true,
                    itemId));
        }

        private static List<HrShiftMark> ShiftMarks(BuildingRegistration hq)
        {
            var marks = new List<HrShiftMark>();
            if (hq.scheduleDays == null)
            {
                return marks;
            }

            foreach (var day in hq.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null)
                    {
                        continue;
                    }

                    var drawn = day.isOpen && shift.endingHour > shift.startingHour;
                    marks.Add(new HrShiftMark(shift.employeeId, shift.itemInstanceId, drawn));
                }
            }

            return marks;
        }

        private static int ClearOtherShifts(BuildingRegistration hq, string employeeId, string keepItem)
        {
            var removed = 0;
            if (hq.scheduleDays == null || employeeId.Length == 0)
            {
                return 0;
            }

            foreach (var day in hq.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                for (var i = day.workShifts.Count - 1; i >= 0; i--)
                {
                    var shift = day.workShifts[i];
                    if (shift == null || shift.employeeId != employeeId)
                    {
                        continue;
                    }

                    if (keepItem.Length > 0 && shift.itemInstanceId == keepItem)
                    {
                        continue;
                    }

                    day.workShifts.RemoveAt(i);
                    removed++;
                }
            }

            return removed;
        }

        internal static bool Seat(BuildingRegistration hq, EmployeeInstance employee, string itemId)
        {
            // Day 11 logged hr.seated shift=0: the plan had a manager and no workstation shift.
            // HrManagersPlanList only lists a manager who IsAssignedToAnyWorkShift, and clears
            // AssignEmployee when that dropdown has no match. A shift on a missing item still
            // fails that check, so only a current workstation counts, and each manager keeps one.
            EnsureWorkstation(hq);
            EnsureSchedule(hq);
            if (itemId.Length == 0 || hq.scheduleDays == null || string.IsNullOrEmpty(employee.id))
            {
                return false;
            }

            employee.assignedAddress = hq.Address;
            var added = false;
            foreach (var day in hq.scheduleDays)
            {
                if (day == null || !day.isOpen)
                {
                    continue;
                }

                if (day.workShifts == null)
                {
                    day.workShifts = new List<WorkShift>();
                }

                var from = 8;
                var to = 16;
                if (day.openingHourSlots != null && day.openingHourSlots.Count > 0)
                {
                    from = day.openingHourSlots[0].startingHour;
                    to = day.openingHourSlots[0].endingHour;
                }

                var listed = false;
                foreach (var shift in day.workShifts)
                {
                    if (shift != null && shift.employeeId == employee.id && shift.itemInstanceId == itemId)
                    {
                        listed = true;
                        break;
                    }
                }

                if (listed)
                {
                    continue;
                }

                day.AddWorkShift(new WorkShift
                {
                    startingHour = from,
                    endingHour = to,
                    employeeId = employee.id,
                    itemInstanceId = itemId,
                    type = WorkShiftType.Default,
                });
                added = true;
            }

            employee.UpdateWeeklyHoursAndDays(hq.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
            return added;
        }

        private static void EnsureSchedule(BuildingRegistration hq)
        {
            var open = false;
            if (hq.scheduleDays != null)
            {
                foreach (var day in hq.scheduleDays)
                {
                    if (day != null && day.isOpen)
                    {
                        open = true;
                        break;
                    }
                }
            }

            if (!open)
            {
                hq.ResetScheduleDays();
            }
        }

        /// <summary>
        /// Places the office interior when the headquarters blueprint is not in yet.
        /// Finished means layout furniture, the same check as the store path after InsertLayoutSet.
        /// Does not consume <see cref="HrStaff.FurnishOnce"/>, so a miss can retry next day.
        /// </summary>
        public static bool PlaceInterior(BuildingRegistration hq)
        {
            if (hq == null || hq.BuildingCached == null)
            {
                return false;
            }

            if (StoreOpsBridge.HasItems(hq))
            {
                return true;
            }

            return TryInterior(hq);
        }

        private static void EnsureWorkstation(BuildingRegistration hq)
        {
            if (Desk(hq).Length > 0 || hq.BuildingCached == null)
            {
                return;
            }

            var key = (hq.StreetName ?? "") + "#" + hq.StreetNumber.ToString();
            if (!HrStaff.FurnishOnce(key))
            {
                return;
            }

            TryInterior(hq);
        }

        private static bool TryInterior(BuildingRegistration hq)
        {
            try
            {
                var size = new BuildingSizeInfo(hq);
                var buildingType = hq.BuildingCached.BuildingType ?? "";
                if (buildingType.Length == 0)
                {
                    return false;
                }

                var business = string.IsNullOrEmpty(hq.businessTypeName)
                    ? BusinessTypes.Headquarters
                    : hq.businessTypeName;
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    buildingType,
                    size,
                    business);
                var design = Design(names);
                if (design.Length == 0)
                {
                    return false;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(design, buildingType, size, business);
                if (set == null)
                {
                    return false;
                }

                BusinessLayoutSetHelper.InsertLayoutSet(hq, set, false, false);
                return StoreOpsBridge.HasItems(hq);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "HrStaffBridge.Seat.1", "");
                return false;
            }
        }

        private static string Design(string[]? names)
        {
            if (names == null || names.Length == 0)
            {
                return "";
            }

            foreach (var wanted in new[] { "Modern", "Classic", "Competitive" })
            {
                foreach (var name in names)
                {
                    if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        return name;
                    }
                }
            }

            return names[0] ?? "";
        }

        private static string MissNote(BuildingRegistration hq)
        {
            var size = "";
            try
            {
                if (hq.BuildingCached != null)
                {
                    var info = new BuildingSizeInfo(hq);
                    size = info.GetSizeShort() + info.buildingVersion.ToString();
                }
            }
            catch (Exception)
            {
                size = "";
            }

            var count = 0;
            var sample = new List<string>();
            if (hq.itemInstances != null)
            {
                foreach (var item in hq.itemInstances.Values)
                {
                    if (item == null || string.IsNullOrEmpty(item.itemName))
                    {
                        continue;
                    }

                    count++;
                    if (sample.Count < 6)
                    {
                        sample.Add(item.itemName);
                    }
                }
            }

            return "size=" + size
                + " items=" + count.ToString()
                + " sample=" + string.Join(",", sample);
        }

        private static string Desk(BuildingRegistration hq)
        {
            return HrStaff.Workstation(Fixtures(hq));
        }

        private static HashSet<string> HqSkills(BuildingRegistration hq)
        {
            var skills = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var business = Helpers.BusinessTypeHelper.GetData(hq.businessTypeName);
                if (business?.employeePrimarySkills != null)
                {
                    foreach (var skill in business.employeePrimarySkills)
                    {
                        if (!string.IsNullOrEmpty(skill))
                        {
                            skills.Add(skill);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Addressables can miss in a tool run. The HR skill still marks a station.
            }

            try
            {
                var building = BuildingTypeHelper.GetData(hq.GetBuildingType());
                if (building?.requiredBuildingSkills != null)
                {
                    foreach (var skill in building.requiredBuildingSkills)
                    {
                        if (!string.IsNullOrEmpty(skill))
                        {
                            skills.Add(skill);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Same as the business-type lookup.
            }

            return skills;
        }

        private static string FixtureHq = "";
        private static int FixtureItems = -1;
        private static List<HrFixture>? FixtureCache;

        internal static List<HrFixture> Fixtures(BuildingRegistration hq)
        {
            var hqKey = (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString();
            var itemCount = hq.itemInstances == null ? 0 : hq.itemInstances.Count;
            if (FixtureCache != null && FixtureHq == hqKey && FixtureItems == itemCount)
            {
                return FixtureCache;
            }

            var fixtures = new List<HrFixture>();
            if (hq.itemInstances == null)
            {
                FixtureHq = hqKey;
                FixtureItems = 0;
                FixtureCache = fixtures;
                return fixtures;
            }

            var gridIds = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var gridItems = new List<ItemInstance>();
                hq.GetAssignableItems(gridItems);
                foreach (var gridItem in gridItems)
                {
                    if (gridItem != null && !string.IsNullOrEmpty(gridItem.id))
                    {
                        gridIds.Add(gridItem.id);
                    }
                }
            }
            catch (Exception)
            {
                gridIds.Clear();
            }

            var gridReady = HrStaff.GridReady(gridIds.Count);

            foreach (var item in hq.itemInstances.Values)
            {
                if (item == null || string.IsNullOrEmpty(item.id))
                {
                    continue;
                }

                var name = item.itemName ?? "";
                BigAmbitions.Items.Item? cached = null;
                try
                {
                    cached = item.ItemCached;
                }
                catch (Exception)
                {
                    cached = null;
                }

                if (cached == null && name.Length > 0)
                {
                    cached = ItemsGetter.GetByName(name);
                }

                var skill = "";
                var workstation = false;
                if (cached != null)
                {
                    workstation = (cached.type & (ItemType.EmployeeWorkstation | ItemType.Desk | ItemType.Computer)) != 0;
                    if (cached.suitableSkills != null)
                    {
                        foreach (var known in cached.suitableSkills)
                        {
                            if (known == HqPlans.HrSkill)
                            {
                                skill = known;
                                break;
                            }
                        }
                    }
                }

                var listed = HrStaff.Listed(item.id, gridIds);
                var schedule = gridReady ? false : ScheduleRow(item, hq);
                var assignable = HrStaff.OnSchedule(gridReady, listed, schedule);

                fixtures.Add(new HrFixture(item.id, name, skill, workstation, assignable));
            }

            FixtureHq = hqKey;
            FixtureItems = itemCount;
            FixtureCache = fixtures;
            return fixtures;
        }

        private static bool ScheduleRow(ItemInstance item, BuildingRegistration hq)
        {
            try
            {
                var cached = item.ItemCached;
                if (cached == null || !cached.assignable || cached.suitableSkills == null)
                {
                    return false;
                }

                var wanted = HqSkills(hq);
                foreach (var known in cached.suitableSkills)
                {
                    if (wanted.Contains(known))
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }

            return false;
        }

        private static void Rebind(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            List<HrManagerPlan> plans,
            List<HrDesk> desks,
            HashSet<string> taken)
        {
            var spare = HqHr(current, hq);
            foreach (var plan in plans)
            {
                if (plan == null)
                {
                    continue;
                }

                var id = HrStaff.Reclaim(plan.assignedEmployeeId, taken, spare);
                if (id.Length == 0)
                {
                    continue;
                }

                plan.AssignEmployee(id);
                taken.Add(id);
                var employee = Find(current, id);
                if (employee != null)
                {
                    employee.assignedAddress = hq.Address;
                }

                desks.Add(new HrDesk(id, SkillOf(current, id), plan.assignedEmployees));
                SaveGameManager.MarkChange();
                HrStaff.Record(
                    localAppData,
                    HrStaff.Reclaimed(current.Day, hq.StreetName ?? "", hq.StreetNumber, id));
            }
        }

        private static List<string> HqHr(GameInstance current, BuildingRegistration hq)
        {
            return HrStaff.Spare(ReadRoster(current), hq.StreetName, hq.StreetNumber);
        }

        private static List<HrEmployee> ReadRoster(GameInstance current)
        {
            var rows = new List<HrEmployee>();
            if (current.EmployeeInstances == null)
            {
                return rows;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || string.IsNullOrEmpty(employee.id))
                {
                    continue;
                }

                var street = "";
                var number = 0;
                var address = employee.assignedAddress;
                if (address != null)
                {
                    street = address.streetName ?? "";
                    number = address.streetNumber;
                }

                rows.Add(new HrEmployee(
                    employee.id,
                    employee.IsCandidate,
                    employee.HasSkill(HqPlans.HrSkill),
                    street,
                    number));
            }

            return rows;
        }

        // EmployeeHelper.GetEmployeeById reads a static EmployeeInstancesDictionary that
        // stays stale across a second new game in one boot. HeadcountBridge.Find scans
        // the live list for the same reason (doc/audit/core-first-audit.md).
        internal static EmployeeInstance? Find(GameInstance? current, string id)
        {
            if (current?.EmployeeInstances == null || string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null && employee.id == id)
                {
                    return employee;
                }
            }

            return null;
        }

        private static List<HrManagerPlan> PlansAt(GameInstance current, BuildingRegistration hq)
        {
            var plans = new List<HrManagerPlan>();
            if (current.hrManagerPlans == null)
            {
                return plans;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null && plan.headquartersAddress == hq.Address)
                {
                    plans.Add(plan);
                }
            }

            return plans;
        }

        private static HrManagerPlan OpenPlan(GameInstance current, BuildingRegistration hq, int trainingTarget)
        {
            if (current.hrManagerPlans == null)
            {
                current.hrManagerPlans = new List<HrManagerPlan>();
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null
                    && plan.headquartersAddress == hq.Address
                    && string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    plan.replaceAbsentEmployees = true;
                    plan.trainingTarget = trainingTarget;
                    return plan;
                }
            }

            var created = new HrManagerPlan
            {
                headquartersAddress = hq.Address,
                replaceAbsentEmployees = true,
                trainingTarget = trainingTarget,
            };
            current.hrManagerPlans.Add(created);
            return created;
        }

        private static HrManagerPlan? PlanOf(List<HrManagerPlan> plans, string managerId)
        {
            foreach (var plan in plans)
            {
                if ((plan.assignedEmployeeId ?? "") == managerId)
                {
                    return plan;
                }
            }

            return null;
        }

        private static float SkillOf(GameInstance current, string managerId)
        {
            if (managerId.Length == 0)
            {
                return 0f;
            }

            var manager = Find(current, managerId);
            return manager == null ? 0f : manager.GetSkillValue(HqPlans.HrSkill);
        }

        private static HrPerson? Person(GameInstance current, BuildingRegistration hq, HashSet<string> taken)
        {
            foreach (var id in HrStaff.Spare(ReadRoster(current), hq.StreetName, hq.StreetNumber))
            {
                if (taken.Contains(id))
                {
                    continue;
                }

                var employee = Find(current, id);
                if (employee == null)
                {
                    continue;
                }

                return new HrPerson(employee.id, employee.GetSkillValue(HqPlans.HrSkill), candidate: false);
            }

            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.id) || !candidate.HasSkill(HqPlans.HrSkill))
                {
                    continue;
                }

                if (!Same(candidate.assignedAddress, hq) || taken.Contains(candidate.id))
                {
                    continue;
                }

                if (!AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(HqPlans.HrSkill)))
                {
                    continue;
                }

                return new HrPerson(candidate.id, candidate.GetSkillValue(HqPlans.HrSkill), candidate: true);
            }

            return null;
        }

        private static List<HrWorker> Workers(GameInstance current, List<HrManagerPlan> plans)
        {
            var workers = new List<HrWorker>();
            if (current.EmployeeInstances == null)
            {
                return workers;
            }

            var planIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var plan in plans)
            {
                if (!string.IsNullOrEmpty(plan.id))
                {
                    planIds.Add(plan.id);
                }
            }

            var rented = RentedByAddress(current);
            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || employee.IsCandidate || string.IsNullOrEmpty(employee.id))
                {
                    continue;
                }

                var onPlan = !string.IsNullOrEmpty(employee.assignedHrManagerPlanId)
                    && planIds.Contains(employee.assignedHrManagerPlanId);
                workers.Add(new HrWorker(
                    employee.id,
                    IsStore(rented, employee.assignedAddress),
                    onPlan,
                    IsHq(rented, employee.assignedAddress),
                    IsWarehouse(rented, employee.assignedAddress)));
            }

            return workers;
        }

        private static Dictionary<string, BuildingRegistration> RentedByAddress(GameInstance current)
        {
            var rented = new Dictionary<string, BuildingRegistration>(StringComparer.Ordinal);
            if (current.BuildingRegistrations == null)
            {
                return rented;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                rented[AddressKey(registration.StreetName, registration.StreetNumber)] = registration;
            }

            return rented;
        }

        private static string AddressKey(string? street, int number)
        {
            return (street ?? "") + " " + number.ToString();
        }

        private static bool IsStore(Dictionary<string, BuildingRegistration> rented, Address? address)
        {
            if (address == null || !rented.TryGetValue(AddressKey(address.streetName, address.streetNumber), out var registration))
            {
                return false;
            }

            var type = registration.businessTypeName ?? "";
            return type.Length > 0
                && type != BusinessTypes.Headquarters
                && type != BusinessTypes.Warehouse
                && type != BusinessTypes.Empty;
        }

        private static bool IsWarehouse(Dictionary<string, BuildingRegistration> rented, Address? address)
        {
            return address != null
                && rented.TryGetValue(AddressKey(address.streetName, address.streetNumber), out var registration)
                && registration.businessTypeName == BusinessTypes.Warehouse;
        }

        private static bool IsHq(Dictionary<string, BuildingRegistration> rented, Address? address)
        {
            return address != null
                && rented.TryGetValue(AddressKey(address.streetName, address.streetNumber), out var registration)
                && registration.businessTypeName == BusinessTypes.Headquarters;
        }

        internal static bool Same(Address? address, BuildingRegistration hq)
        {
            if (address == null)
            {
                return false;
            }

            return address.streetName == hq.StreetName && address.streetNumber == hq.StreetNumber;
        }

        public static void GrowDesks(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var stations = HrStaff.Stations(Fixtures(hq));
            var taken = TakenStations(hq, stations);
            var free = HrStaff.FreeCount(stations, taken);
            if (!HrStaff.NeedDesk(free))
            {
                return;
            }

            if (!PlaceWorkstation(hq))
            {
                return;
            }

            SaveGameManager.MarkChange();
            var after = HrStaff.FreeCount(HrStaff.Stations(Fixtures(hq)), TakenStations(hq, HrStaff.Stations(Fixtures(hq))));
            HrStaff.Record(
                localAppData,
                HrStaff.DeskGrown(current.Day, hq.StreetName ?? "", hq.StreetNumber, HrStaff.GrowComputer, after));
        }

        private static HashSet<string> TakenStations(BuildingRegistration hq, List<string> stations)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            var shifts = new List<HrShiftMark>();
            if (hq.scheduleDays != null)
            {
                foreach (var day in hq.scheduleDays)
                {
                    if (day?.workShifts == null)
                    {
                        continue;
                    }

                    foreach (var shift in day.workShifts)
                    {
                        if (shift == null)
                        {
                            continue;
                        }

                        shifts.Add(new HrShiftMark(shift.employeeId ?? "", shift.itemInstanceId ?? "", day.isOpen));
                    }
                }
            }

            foreach (var item in stations)
            {
                if (HrStaff.DeskTaken(item, shifts))
                {
                    taken.Add(item);
                }
            }

            return taken;
        }

        private static bool PlaceWorkstation(BuildingRegistration hq)
        {
            try
            {
                var orphan = OrphanDesk(hq);
                if (orphan != null)
                {
                    return FinishWorkstation(hq, orphan);
                }

                var desk = PayAndPlace(hq, HrStaff.GrowDesk, NextDeskSpot(hq), 0f);
                if (desk == null)
                {
                    return false;
                }

                return FinishWorkstation(hq, desk);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "HrStaffBridge.PlaceWorkstation", HrStaff.GrowComputer);
                return false;
            }
        }

        private static bool FinishWorkstation(BuildingRegistration hq, ItemInstance desk)
        {
            if (!HasStacked(desk, HrStaff.GrowChair)
                && PayAndAttach(hq, desk, HrStaff.GrowChair) == null)
            {
                return false;
            }

            if (!HasStacked(desk, HrStaff.GrowComputer)
                && PayAndAttach(hq, desk, HrStaff.GrowComputer) == null)
            {
                return false;
            }

            return HasStacked(desk, HrStaff.GrowComputer);
        }

        private static ItemInstance? OrphanDesk(BuildingRegistration hq)
        {
            if (hq.itemInstances == null)
            {
                return null;
            }

            foreach (var item in hq.itemInstances.Values)
            {
                if (item == null
                    || string.IsNullOrEmpty(item.itemName)
                    || item.itemName.IndexOf("officedesk", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (!HasStacked(item, HrStaff.GrowComputer) && !HasChildComputer(hq, item))
                {
                    return item;
                }
            }

            return null;
        }

        private static bool HasChildComputer(BuildingRegistration hq, ItemInstance desk)
        {
            if (hq.itemInstances == null || string.IsNullOrEmpty(desk.id))
            {
                return false;
            }

            foreach (var item in hq.itemInstances.Values)
            {
                if (item != null
                    && item.parentId == desk.id
                    && HrStaff.GrowStation(item.itemName))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasStacked(ItemInstance desk, string itemName)
        {
            if (desk.stackedItems == null)
            {
                return false;
            }

            foreach (var child in desk.stackedItems)
            {
                if (child != null && child.childItemName == itemName)
                {
                    return true;
                }
            }

            return false;
        }

        private static ItemInstance? PayAndPlace(
            BuildingRegistration hq,
            string item,
            SerializableVector3 position,
            float yRotation)
        {
            var price = ItemHelper.GetPrice(item, hq);
            var info = new TransactionInfo(
                "ba:transaction_itempurchase",
                new Dictionary<string, string> { { "itemSoldInfo", item } },
                isTaxDeductible: false);
            if (!GameManager.ChangeMoneySafe(-price, info, null, null, force: false, showNotification: true))
            {
                return null;
            }

            var placed = ItemHelper.InitializeNewInstance(item);
            if (placed == null)
            {
                GameManager.ChangeMoneySafe(price, info);
                return null;
            }

            placed.position = position;
            placed.yRotation = yRotation;
            hq.AddItemInstanceToBuilding(placed);
            return placed;
        }

        private static ItemInstance? PayAndAttach(BuildingRegistration hq, ItemInstance desk, string item)
        {
            // Same attach pattern as DeskDemandBridge.PayAndAttach
            // (parentId + stackedItems). HQ shifts sit on the computer.
            var placed = PayAndPlace(hq, item, desk.position, desk.yRotation);
            if (placed == null)
            {
                return null;
            }

            placed.parentId = desk.id;
            if (desk.stackedItems == null)
            {
                desk.stackedItems = new List<AttachableChild>();
            }

            desk.stackedItems.Add(new AttachableChild
            {
                attachmentIndex = desk.stackedItems.Count,
                childId = placed.id,
                childItemName = placed.itemName,
            });
            return placed;
        }

        private static SerializableVector3 NextDeskSpot(BuildingRegistration hq)
        {
            var x = 1f;
            var y = 0f;
            var z = 1f;
            if (hq.itemInstances == null)
            {
                return new SerializableVector3(x, y, z);
            }

            foreach (var item in hq.itemInstances.Values)
            {
                if (item == null || string.IsNullOrEmpty(item.itemName))
                {
                    continue;
                }

                if (item.itemName.IndexOf("officedesk", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                return new SerializableVector3(item.position.x + 1.5f, item.position.y, item.position.z);
            }

            return new SerializableVector3(x, y, z);
        }
    }
}
