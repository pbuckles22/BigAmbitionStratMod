using System;
using System.Collections.Generic;
using Buildings.Office.Headquarters;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class HeadhunterStaffBridge
    {
        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var hrPlans = HrPlans(current, hq);
            var hunters = Hunters(current, hq);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var hunter in hunters)
            {
                taken.Add(hunter.Id);
            }

            var person = Person(current, hq, taken);
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: hrPlans.Count,
                hunters,
                person,
                PlanIds(hrPlans),
                current.Day,
                hq.StreetName,
                hq.StreetNumber);

            if (pick.Step == HuntStep.None)
            {
                ApplySettings(current, hq);
                SeatAll(localAppData, current, hq, hunters);
                return;
            }

            if (pick.Step == HuntStep.Hire)
            {
                var hired = Hire(localAppData, current, hq, person);
                if (hired == null || string.IsNullOrEmpty(hired.id))
                {
                    return;
                }

                var open = HrStaffBridge.OpenDesk(hq);
                var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, hired, open);
                var skill = hired.GetSkillValue(HqPlans.HeadhunterSkill);
                SaveGameManager.MarkChange();
                HrStaff.Record(localAppData, pick.HiredLine);
                HrStaff.Record(
                    localAppData,
                    HeadhunterStaff.Seated(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        hired.id,
                        shifted,
                        open));
                if (HeadhunterStaff.Accepts(skill) && pick.BindHrPlans.Count > 0)
                {
                    var plan = OpenPlan(current, hq);
                    plan.assignedEmployeeId = hired.id;
                    ApplyPick(plan, pick);
                    SaveGameManager.MarkChange();
                    HrStaff.Record(localAppData, pick.BoundLine);
                }

                return;
            }

            if (pick.Step == HuntStep.Order)
            {
                ApplySettings(current, hq);
                AgencyHireBridge.Ready(localAppData, hq, HqPlans.HeadhunterSkill, "hq-hh", out _);
                SeatAll(localAppData, current, hq, hunters);
                return;
            }

            var bound = PlanFor(current, hq, pick.HunterId) ?? OpenPlan(current, hq);
            bound.assignedEmployeeId = pick.HunterId;
            ApplyPick(bound, pick);
            SaveGameManager.MarkChange();
            HrStaff.Record(localAppData, pick.BoundLine);
            SeatAll(localAppData, current, hq, hunters);
        }

        private static EmployeeInstance? Hire(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            HuntPerson? person)
        {
            if (person != null && !person.Candidate)
            {
                return HrStaffBridge.Find(current, person.Id);
            }

            return AgencyHireBridge.Claim(localAppData, hq, HqPlans.HeadhunterSkill, "hq-hh");
        }

        private static HuntPerson? Person(GameInstance current, BuildingRegistration hq, HashSet<string> taken)
        {
            if (current.EmployeeInstances != null)
            {
                foreach (var employee in current.EmployeeInstances)
                {
                    if (employee == null
                        || string.IsNullOrEmpty(employee.id)
                        || taken.Contains(employee.id)
                        || !employee.HasSkill(HqPlans.HeadhunterSkill)
                        || !HrStaffBridge.Same(employee.assignedAddress, hq))
                    {
                        continue;
                    }

                    var skill = employee.GetSkillValue(HqPlans.HeadhunterSkill);
                    return new HuntPerson(employee.id, skill, candidate: false);
                }
            }

            var candidate = Candidate(current, hq);
            if (candidate == null)
            {
                return null;
            }

            return new HuntPerson(
                candidate.id,
                candidate.GetSkillValue(HqPlans.HeadhunterSkill),
                candidate: true);
        }

        private static EmployeeInstance? Candidate(GameInstance current, BuildingRegistration hq)
        {
            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null
                    || string.IsNullOrEmpty(candidate.id)
                    || !candidate.HasSkill(HqPlans.HeadhunterSkill)
                    || !HrStaffBridge.Same(candidate.assignedAddress, hq)
                    || !AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(HqPlans.HeadhunterSkill)))
                {
                    continue;
                }

                return candidate;
            }

            return null;
        }

        private static List<HuntDesk> Hunters(GameInstance current, BuildingRegistration hq)
        {
            var hunters = new List<HuntDesk>();
            if (current.EmployeeInstances == null)
            {
                return hunters;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(HqPlans.HeadhunterSkill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq))
                {
                    continue;
                }

                var plan = PlanFor(current, hq, employee.id);
                hunters.Add(new HuntDesk(
                    employee.id,
                    employee.GetSkillValue(HqPlans.HeadhunterSkill),
                    plan == null ? Array.Empty<string>() : Assigned(plan)));
            }

            return hunters;
        }

        private static List<HrManagerPlan> HrPlans(GameInstance current, BuildingRegistration hq)
        {
            var plans = new List<HrManagerPlan>();
            if (current.hrManagerPlans == null)
            {
                return plans;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null
                    && plan.headquartersAddress == hq.Address
                    && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    plans.Add(plan);
                }
            }

            return plans;
        }

        private static List<string> PlanIds(List<HrManagerPlan> plans)
        {
            var ids = new List<string>();
            foreach (var plan in plans)
            {
                if (plan != null && !string.IsNullOrEmpty(plan.id))
                {
                    ids.Add(plan.id);
                }
            }

            return ids;
        }

        private static List<string> Assigned(HeadhunterPlan plan)
        {
            var ids = new List<string>();
            if (plan.assignedHrPlans == null)
            {
                return ids;
            }

            foreach (var id in plan.assignedHrPlans)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        private static HeadhunterPlan OpenPlan(GameInstance current, BuildingRegistration hq)
        {
            if (current.headhunterPlans == null)
            {
                current.headhunterPlans = new List<HeadhunterPlan>();
            }

            foreach (var plan in current.headhunterPlans)
            {
                if (plan != null
                    && plan.headquartersAddress == hq.Address
                    && string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    ApplySettings(plan);
                    return plan;
                }
            }

            var created = new HeadhunterPlan
            {
                headquartersAddress = hq.Address,
            };
            ApplySettings(created);
            current.headhunterPlans.Add(created);
            return created;
        }

        private static HeadhunterPlan? PlanFor(GameInstance current, BuildingRegistration hq, string hunterId)
        {
            if (current.headhunterPlans == null)
            {
                return null;
            }

            foreach (var plan in current.headhunterPlans)
            {
                if (plan != null && plan.headquartersAddress == hq.Address && plan.assignedEmployeeId == hunterId)
                {
                    return plan;
                }
            }

            return null;
        }

        private static void ApplyPick(HeadhunterPlan plan, HuntPick pick)
        {
            ApplySettings(plan);
            if (plan.assignedHrPlans == null || plan.assignedHrPlans.Length < 2)
            {
                plan.assignedHrPlans = new string[2];
            }

            for (var i = 0; i < plan.assignedHrPlans.Length; i++)
            {
                plan.assignedHrPlans[i] = i < pick.BindHrPlans.Count ? pick.BindHrPlans[i] : null;
            }
        }

        private static void ApplySettings(GameInstance current, BuildingRegistration hq)
        {
            if (current.headhunterPlans == null)
            {
                return;
            }

            foreach (var plan in current.headhunterPlans)
            {
                if (plan != null && plan.headquartersAddress == hq.Address)
                {
                    ApplySettings(plan);
                }
            }
        }

        private static void ApplySettings(HeadhunterPlan plan)
        {
            plan.automaticallyReplaceOnResign = true;
            plan.automaticallyReplaceOnRetire = true;
            if (plan.dealBreakerTypes == null)
            {
                plan.dealBreakerTypes = new List<string>();
            }
            else
            {
                plan.dealBreakerTypes.Clear();
            }
        }

        private static void SeatAll(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            List<HuntDesk> hunters)
        {
            foreach (var hunter in hunters)
            {
                var employee = HrStaffBridge.Find(current, hunter.Id);
                if (employee == null)
                {
                    continue;
                }

                if (employee.IsAssignedToAnyWorkShift())
                {
                    continue;
                }

                var open = HrStaffBridge.OpenDesk(hq);
                var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, employee, open);
                HrStaff.Record(
                    localAppData,
                    HeadhunterStaff.Seated(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        hunter.Id,
                        shifted,
                        open));
            }
        }
    }
}
