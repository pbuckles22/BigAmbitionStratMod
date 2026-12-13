using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using Buildings.Office.Headquarters;
using BusinessLayoutSets;
using Entities;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class PricingStaffBridge
    {
        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            if (!PricingStaff.UseNativePricingManager)
            {
                return;
            }

            PricingStaff.ResetIfNewSave(current);
            if (current.pricingManagerPlans == null)
            {
                current.pricingManagerPlans = new List<PricingManagerPlan>();
            }

            var hrReady = HrReady(current, hq);
            var plans = Marks(current);
            var taken = Taken(current);
            var person = Person(current, hq, taken);
            var pick = PricingStaff.Decide(
                stageTwo: true,
                hqFitted: true,
                hrReady,
                (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString(),
                Districts(current),
                plans,
                person,
                current.Day,
                hq.StreetName,
                hq.StreetNumber);

            SeatBound(localAppData, current, hq);

            if (pick.Step == PricingStep.None)
            {
                return;
            }

            if (pick.Step == PricingStep.Order)
            {
                AgencyHireBridge.Ready(localAppData, hq, PricingStaff.Skill, "hq-pricing", out _);
                return;
            }

            if (pick.Step == PricingStep.Bind)
            {
                var plan = PlanOf(current, pick.ManagerId) ?? OpenPlan(current, hq);
                Bind(localAppData, current, hq, plan, pick);
                return;
            }

            var claimed = person == null || person.Candidate;
            var hired = Hire(localAppData, current, hq, person);
            if (hired == null || string.IsNullOrEmpty(hired.id))
            {
                return;
            }

            hired.assignedAddress = hq.Address;
            var open = OpenDesk(hq);
            var shifted = open.Length > 0 && Seat(hq, hired, open);
            var created = PlanFor(current, hq, hired.id);
            if (string.IsNullOrEmpty(created.assignedEmployeeId))
            {
                created.AssignEmployee(hired.id);
            }

            Bind(localAppData, current, hq, created, pick);
            SaveGameManager.MarkChange();
            if (claimed)
            {
                PricingStaff.Record(localAppData, pick.HiredLine);
            }

            PricingStaff.Record(
                localAppData,
                PricingStaff.Seated(current.Day, hq.StreetName ?? "", hq.StreetNumber, hired.id, shifted, open));
            if (!shifted && PricingStaff.NoteOnce("seat:" + current.Day.ToString() + ":" + hired.id))
            {
                PricingStaff.Record(
                    localAppData,
                    PricingStaff.SeatMiss(current.Day, hq.StreetName ?? "", hq.StreetNumber, hired.id, "shift=0"));
            }
        }

        private static void Bind(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            PricingManagerPlan plan,
            PricingPick pick)
        {
            if (plan == null || pick.Neighborhood.Length == 0)
            {
                return;
            }

            // SetSupervisedNeighborhood restores original prices and clears manuals.
            // Call it only when the plan has no district yet.
            if (string.IsNullOrEmpty(plan.supervisedNeighborhood))
            {
                plan.SetSupervisedNeighborhood(pick.Neighborhood);
            }

            SaveGameManager.MarkChange();
            PricingStaff.Record(localAppData, pick.BoundLine);
        }

        private static EmployeeInstance? Hire(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            PricingPerson? person)
        {
            if (person != null && !person.Candidate)
            {
                return Find(current, person.Id);
            }

            return AgencyHireBridge.Claim(localAppData, hq, PricingStaff.Skill, "hq-pricing");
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

            if (current.EmployeeInstances == null)
            {
                return false;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || employee.IsCandidate || !employee.HasSkill(HqPlans.HrSkill))
                {
                    continue;
                }

                if (Same(employee.assignedAddress, hq))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> Districts(GameInstance current)
        {
            var districts = new List<string>();
            if (current.BuildingRegistrations == null)
            {
                return districts;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration == null)
                {
                    continue;
                }

                bool manageable;
                try
                {
                    manageable = PricingManagerHelper.IsManageableBusiness(registration);
                }
                catch (Exception)
                {
                    manageable = false;
                }

                if (!manageable)
                {
                    continue;
                }

                var neighborhood = "";
                try
                {
                    neighborhood = registration.Neighborhood ?? "";
                }
                catch (Exception)
                {
                    neighborhood = "";
                }

                if (neighborhood.Length == 0 || districts.Contains(neighborhood))
                {
                    continue;
                }

                districts.Add(neighborhood);
            }

            districts.Sort(StringComparer.Ordinal);
            return districts;
        }

        private static List<PricingPlanMark> Marks(GameInstance current)
        {
            var marks = new List<PricingPlanMark>();
            if (current.pricingManagerPlans == null)
            {
                return marks;
            }

            foreach (var plan in current.pricingManagerPlans)
            {
                if (plan == null)
                {
                    continue;
                }

                marks.Add(new PricingPlanMark(plan.supervisedNeighborhood ?? "", plan.assignedEmployeeId ?? ""));
            }

            return marks;
        }

        private static HashSet<string> Taken(GameInstance current)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            if (current.pricingManagerPlans == null)
            {
                return taken;
            }

            foreach (var plan in current.pricingManagerPlans)
            {
                if (plan != null && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    taken.Add(plan.assignedEmployeeId);
                }
            }

            return taken;
        }

        private static PricingPerson? Person(GameInstance current, BuildingRegistration hq, HashSet<string> taken)
        {
            foreach (var id in PricingStaff.Spare(ReadRoster(current), hq.StreetName, hq.StreetNumber))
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

                return new PricingPerson(employee.id, employee.GetSkillValue(PricingStaff.Skill), candidate: false);
            }

            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.id) || !candidate.HasSkill(PricingStaff.Skill))
                {
                    continue;
                }

                if (!Same(candidate.assignedAddress, hq) || taken.Contains(candidate.id))
                {
                    continue;
                }

                if (!AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(PricingStaff.Skill)))
                {
                    continue;
                }

                return new PricingPerson(candidate.id, candidate.GetSkillValue(PricingStaff.Skill), candidate: true);
            }

            return null;
        }

        private static List<PricingEmployee> ReadRoster(GameInstance current)
        {
            var rows = new List<PricingEmployee>();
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

                rows.Add(new PricingEmployee(
                    employee.id,
                    employee.IsCandidate,
                    employee.HasSkill(PricingStaff.Skill),
                    street,
                    number));
            }

            return rows;
        }

        private static PricingManagerPlan OpenPlan(GameInstance current, BuildingRegistration hq)
        {
            if (current.pricingManagerPlans == null)
            {
                current.pricingManagerPlans = new List<PricingManagerPlan>();
            }

            foreach (var plan in current.pricingManagerPlans)
            {
                if (plan != null
                    && plan.headquartersAddress == hq.Address
                    && string.IsNullOrEmpty(plan.assignedEmployeeId)
                    && string.IsNullOrEmpty(plan.supervisedNeighborhood))
                {
                    return plan;
                }
            }

            // Mirrors PricingManagersPlanList.AddPlan: new plan, HQ address, then AddPlan.
            var created = new PricingManagerPlan
            {
                headquartersAddress = hq.Address,
            };
            PricingManagerHelper.AddPlan(created);
            return created;
        }

        private static PricingManagerPlan PlanFor(GameInstance current, BuildingRegistration hq, string managerId)
        {
            var existing = PlanOf(current, managerId);
            if (existing != null)
            {
                return existing;
            }

            return OpenPlan(current, hq);
        }

        private static PricingManagerPlan? PlanOf(GameInstance current, string managerId)
        {
            if (current.pricingManagerPlans == null || string.IsNullOrEmpty(managerId))
            {
                return null;
            }

            foreach (var plan in current.pricingManagerPlans)
            {
                if (plan != null && (plan.assignedEmployeeId ?? "") == managerId)
                {
                    return plan;
                }
            }

            return null;
        }

        private static void SeatBound(string localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current.pricingManagerPlans == null)
            {
                return;
            }

            foreach (var plan in current.pricingManagerPlans)
            {
                if (plan == null || string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    continue;
                }

                var employee = Find(current, plan.assignedEmployeeId);
                if (employee == null)
                {
                    continue;
                }

                var kept = KeptDesk(hq, employee.id);
                if (kept.Length > 0)
                {
                    continue;
                }

                var open = OpenDesk(hq);
                var shifted = open.Length > 0 && Seat(hq, employee, open);
                if (shifted)
                {
                    PricingStaff.Record(
                        localAppData,
                        PricingStaff.Seated(current.Day, hq.StreetName ?? "", hq.StreetNumber, employee.id, true, open));
                }
            }
        }

        private static string OpenDesk(BuildingRegistration hq)
        {
            EnsureWorkstation(hq);
            var stations = PricingStaff.Stations(Fixtures(hq));
            var taken = TakenDesks(hq);
            return HrStaff.OpenDesk(stations, taken);
        }

        private static string KeptDesk(BuildingRegistration hq, string managerId)
        {
            var stations = PricingStaff.Stations(Fixtures(hq));
            return HrStaff.KeptStation(managerId, stations, ShiftMarks(hq));
        }

        private static HashSet<string> TakenDesks(BuildingRegistration hq)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var shift in ShiftMarks(hq))
            {
                if (shift != null && shift.Open && shift.ItemId.Length > 0 && shift.EmployeeId.Length > 0)
                {
                    taken.Add(shift.ItemId);
                }
            }

            return taken;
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

                    marks.Add(new HrShiftMark(shift.employeeId ?? "", shift.itemInstanceId ?? "", day.isOpen));
                }
            }

            return marks;
        }

        private static bool Seat(BuildingRegistration hq, EmployeeInstance employee, string itemId)
        {
            // PricingManagersPlanList only lists a manager who IsAssignedToAnyWorkShift.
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

        private static void EnsureWorkstation(BuildingRegistration hq)
        {
            if (PricingStaff.Workstation(Fixtures(hq)).Length > 0 || hq.BuildingCached == null)
            {
                return;
            }

            try
            {
                var size = new BuildingSizeInfo(hq);
                var buildingType = hq.BuildingCached.BuildingType ?? "";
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
                    return;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(design, buildingType, size, business);
                if (set == null)
                {
                    return;
                }

                BusinessLayoutSetHelper.InsertLayoutSet(hq, set, false, false);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "PricingStaffBridge.Seat", "");
            }
        }

        private static string Design(string[]? names)
        {
            if (names == null || names.Length == 0)
            {
                return "";
            }

            foreach (var name in names)
            {
                if (!string.IsNullOrEmpty(name) && name.IndexOf("Modern", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return name;
                }
            }

            return names[0] ?? "";
        }

        private static List<HrFixture> Fixtures(BuildingRegistration hq)
        {
            var fixtures = new List<HrFixture>();
            if (hq.itemInstances == null)
            {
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
                            if (known == PricingStaff.Skill)
                            {
                                skill = known;
                                break;
                            }
                        }
                    }
                }

                var listed = HrStaff.Listed(item.id, gridIds);
                var assignable = HrStaff.OnSchedule(gridReady, listed, workstation);
                fixtures.Add(new HrFixture(item.id, name, skill, workstation, assignable));
            }

            return fixtures;
        }

        private static EmployeeInstance? Find(GameInstance? current, string id)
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

        private static bool Same(Address? address, BuildingRegistration hq)
        {
            if (address == null || hq == null)
            {
                return false;
            }

            return (address.streetName ?? "") == (hq.StreetName ?? "")
                && address.streetNumber == hq.StreetNumber;
        }
    }
}
