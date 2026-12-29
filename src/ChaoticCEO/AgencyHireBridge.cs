using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BigAmbitions.DayNightCycle;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class AgencyHireBridge
    {
        private static bool _loaded;

        public static bool LookingToHire
        {
            get { return AgencyHire.LookingToHire; }
        }

        public static void ResetSearch()
        {
            AgencyHire.ResetSearch();
        }

        public static void Reset()
        {
            _loaded = false;
            Open.Clear();
            Left.Clear();
            Seen.Clear();
            AgencyHire.ResetSearch();
        }

        internal static readonly Dictionary<string, AgencyPick> Open = new Dictionary<string, AgencyPick>();

        internal static readonly Dictionary<string, int> Left = new Dictionary<string, int>();

        internal static readonly HashSet<string> Seen = new HashSet<string>();

        internal static bool Loaded
        {
            get { return _loaded; }
            set { _loaded = value; }
        }

        public static bool Ready(
            string? localAppData,
            BuildingRegistration registration,
            string? skill,
            string? seat,
            out string reason,
            int candidates = 1)
        {
            reason = "agency";
            localAppData = Root(localAppData);
            var role = skill ?? "";
            if (registration == null || role.Length == 0)
            {
                reason = "noemployee";
                return false;
            }

            Ensure(localAppData);
            AgencyHire.NoteClaim(role);

            if (FindCandidate(registration, role) != null)
            {
                reason = "";
                return true;
            }

            var key = SkillKey(registration.StreetName ?? "", registration.StreetNumber, role);
            if (Open.ContainsKey(key) || Left.ContainsKey(key) || GameBusy(role))
            {
                DiscardWrongCandidates(registration, role);
                if (FindCandidate(registration, role) != null)
                {
                    reason = "";
                    return true;
                }

                return false;
            }

            if (candidates < 1)
            {
                return false;
            }

            var day = Day();
            var hour = AgencyHire.SampleHour(day, Hour());
            var cash = Cash();
            var autopilot = Autopilot.Enabled;
            var basic = HasDiploma("BasicHr");
            if (autopilot && !basic && day > 0)
            {
                try
                {
                    CourseRunBridge.Apply(
                        localAppData ?? "",
                        "basic-hr",
                        day,
                        hour,
                        cash,
                        registration.StreetName,
                        registration.StreetNumber,
                        true);
                }
                catch (Exception ex)
                {
                    CrashTrace.Seen(ex, "AgencyHireBridge.Course", role);
                }

                basic = HasDiploma("BasicHr");
                cash = Cash();
            }

            var hq = AgencyHire.UsesWorkforce(role);

            var pick = AgencyHire.Decide(
                autopilot,
                basic,
                hq,
                !hq || HasDiploma("Headquarters"),
                !hq || HasOffice(),
                cash,
                day,
                hour,
                campaignOpen: false,
                role,
                "batch",
                registration.StreetName,
                registration.StreetNumber,
                candidates < 1 ? 1 : candidates);
            if (!pick.Order)
            {
                if (pick.Reason != "campaign" && pick.Line.Length > 0)
                {
                    Write(localAppData, pick.Line);
                }

                reason = pick.Reason == "attend" ? "attend" : "agency";
                return false;
            }

            if (!Pay(registration, pick))
            {
                Write(
                    localAppData,
                    AgencyHire.Decide(
                        true,
                        true,
                        false,
                        false,
                        false,
                        0m,
                        day,
                        hour,
                        false,
                        role,
                        "batch",
                        registration.StreetName,
                        registration.StreetNumber,
                        pick.Candidates).Line);
                return false;
            }

            Open[key] = pick;
            Left[key] = pick.Candidates;
            Write(localAppData, pick.Line);
            return false;
        }

        public static EmployeeInstance? Claim(
            string? localAppData,
            BuildingRegistration registration,
            string? skill,
            string? seat)
        {
            localAppData = Root(localAppData);
            Ensure(localAppData);
            var role = skill ?? "";
            if (registration == null || role.Length == 0)
            {
                return null;
            }

            var candidate = FindCandidate(registration, role);
            if (candidate == null)
            {
                return null;
            }

            if (!AgencyHire.ClaimDue())
            {
                return null;
            }

            return Hire(localAppData, registration, role, seat, candidate);
        }

        // 10.6a.4j. Fill several flagship seats in one pass with candidates whose
        // demands fit those seats, then order the rest as one batch.
        public static List<EmployeeInstance> HireBatch(
            string? localAppData,
            BuildingRegistration registration,
            string skill,
            string seat,
            IReadOnlyList<CashierSeat> vacancies)
        {
            var hired = new List<EmployeeInstance>();
            localAppData = Root(localAppData);
            Ensure(localAppData);
            var current = SaveGameManager.Current;
            var count = vacancies?.Count ?? 0;
            if (current == null || registration == null || count <= 0)
            {
                return hired;
            }

            var pool = new Dictionary<string, EmployeeInstance>(StringComparer.Ordinal);
            var ids = new List<string>();
            var demands = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            if (current.CandidateEmployeeInstances != null)
            {
                foreach (var candidate in current.CandidateEmployeeInstances)
                {
                    if (candidate == null || string.IsNullOrEmpty(candidate.id) || !HasSkill(candidate, skill))
                    {
                        continue;
                    }

                    var elsewhere = candidate.assignedAddress != null
                        && !string.IsNullOrEmpty(candidate.assignedAddress.streetName)
                        && !SameAddress(candidate.assignedAddress, registration);
                    if (!FlagshipOpen.ReadyCandidate(
                        true,
                        elsewhere,
                        AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(skill))))
                    {
                        continue;
                    }

                    if (!pool.ContainsKey(candidate.id))
                    {
                        pool[candidate.id] = candidate;
                        ids.Add(candidate.id);
                        demands[candidate.id] = candidate.demands ?? new List<string>();
                    }
                }
            }

            var picked = new HashSet<string>(FlagshipOpen.MatchCandidates(vacancies, ids, demands), StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var candidate = pool[id];
                if (!picked.Contains(id))
                {
                    // An unfit candidate bound here would block the next agency order.
                    if (SameAddress(candidate.assignedAddress, registration))
                    {
                        try
                        {
                            EmployeeHelper.DiscardCandidate(candidate);
                        }
                        catch (Exception ex)
                        {
                            CrashTrace.Seen(ex, "AgencyHireBridge.HireBatch.1", skill);
                        }
                    }

                    continue;
                }

                var employee = Hire(localAppData, registration, skill, seat, candidate);
                if (employee != null)
                {
                    hired.Add(employee);
                }
            }

            var missing = count - hired.Count;
            if (missing > 0 && !GameBusy(skill))
            {
                // No live campaign remains, so leftover bookkeeping must not block a new order.
                ClearSkill(localAppData, registration, skill);
                Ready(localAppData, registration, skill, seat, out _, missing);
            }

            return hired;
        }

        private static EmployeeInstance? Hire(
            string? localAppData,
            BuildingRegistration registration,
            string role,
            string? seat,
            EmployeeInstance candidate)
        {
            try
            {
                candidate.assignedAddress = registration.Address;
                EmployeeHelper.HireCandidate(candidate);
                AgencyHire.NotePulseClaim();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Claim", role);
                return null;
            }

            AgencyHire.NoteClaim(role);

            var key = SkillKey(registration.StreetName ?? "", registration.StreetNumber, role);
            if (Open.TryGetValue(key, out var pick))
            {
                Write(localAppData, AgencyHire.Hired(pick, Day(), seat, candidate.id));
                if (Left.TryGetValue(key, out var left))
                {
                    left--;
                    if (left <= 0)
                    {
                        Open.Remove(key);
                        Left.Remove(key);
                    }
                    else
                    {
                        Left[key] = left;
                    }
                }
                else
                {
                    Open.Remove(key);
                }
            }
            else
            {
                Write(localAppData, AgencyHire.PoolHired(
                    Day(), registration.StreetName, registration.StreetNumber, role, seat, candidate.id));
            }

            return candidate;
        }

        public static void Hired(
            string? localAppData,
            BuildingRegistration registration,
            string? skill,
            string? seat)
        {
            _ = Claim(localAppData, registration, skill, seat);
        }

        public static void ClearSkill(
            string? localAppData,
            BuildingRegistration registration,
            string? skill)
        {
            if (registration == null || string.IsNullOrEmpty(skill))
            {
                return;
            }

            localAppData = Root(localAppData);
            Ensure(localAppData);
            var key = SkillKey(registration.StreetName ?? "", registration.StreetNumber, skill);
            Open.Remove(key);
            Left.Remove(key);
            DiscardWrongCandidates(registration, skill);
        }

        private static EmployeeInstance? FindCandidate(BuildingRegistration registration, string skill)
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current?.CandidateEmployeeInstances == null)
                {
                    return null;
                }

                var fullTimeOnly = AgencyHire.FullTimeOnly(skill);
                foreach (var candidate in current.CandidateEmployeeInstances)
                {
                    if (candidate == null || !SameAddress(candidate.assignedAddress, registration))
                    {
                        continue;
                    }

                    if (!HasSkill(candidate, skill))
                    {
                        continue;
                    }

                    if (!AgencyHire.AcceptsSchedule(candidate.demands, fullTimeOnly))
                    {
                        continue;
                    }

                    return candidate;
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Find", skill);
            }

            return null;
        }

        private static void DiscardWrongCandidates(BuildingRegistration registration, string skill)
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current?.CandidateEmployeeInstances == null)
                {
                    return;
                }

                var fullTimeOnly = AgencyHire.FullTimeOnly(skill);
                for (var i = current.CandidateEmployeeInstances.Count - 1; i >= 0; i--)
                {
                    var candidate = current.CandidateEmployeeInstances[i];
                    if (candidate == null || !SameAddress(candidate.assignedAddress, registration))
                    {
                        continue;
                    }

                    if (!HasSkill(candidate, skill))
                    {
                        continue;
                    }

                    if (AgencyHire.AcceptsSchedule(candidate.demands, fullTimeOnly))
                    {
                        continue;
                    }

                    EmployeeHelper.DiscardCandidate(candidate);
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Discard", skill);
            }
        }

        private static bool HasSkill(EmployeeInstance candidate, string skill)
        {
            if (candidate.characterData?.skills == null)
            {
                return false;
            }

            foreach (var row in candidate.characterData.skills)
            {
                if (row != null && row.name == skill)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameAddress(Address? address, BuildingRegistration registration)
        {
            if (address == null)
            {
                return false;
            }

            return address.streetName == registration.StreetName
                && address.streetNumber == registration.StreetNumber;
        }

        private static bool GameBusy(string skill)
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current?.RecruitmentCampaigns == null)
                {
                    return false;
                }

                var hq = AgencyHire.UsesWorkforce(skill);
                var street = hq ? AgencyHire.WorkforceStreet : AgencyHire.AndersonStreet;
                var number = hq ? AgencyHire.WorkforceNumber : AgencyHire.AndersonNumber;
                foreach (var campaign in current.RecruitmentCampaigns)
                {
                    if (campaign?.agencyAddress == null)
                    {
                        continue;
                    }

                    if (campaign.agencyAddress.streetName == street
                        && campaign.agencyAddress.streetNumber == number
                        && campaign.skillRequirement?.skillName == skill)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.GameBusy", skill);
            }

            return false;
        }

        private static string Root(string? localAppData)
        {
            if (!string.IsNullOrEmpty(localAppData))
            {
                return localAppData;
            }

            try
            {
                return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static void Ensure(string? localAppData)
        {
            if (_loaded || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            _loaded = true;
            var path = LoadLog.CeoLogPath(localAppData);
            if (!File.Exists(path))
            {
                return;
            }

            var lines = LoadLog.ReadAllLines(path);
            foreach (var line in lines)
            {
                Seen.Add(line);
            }

            foreach (var order in AgencyHire.OpenOrders(lines))
            {
                var key = SkillKey(order.Street, order.Number, order.Skill);
                Open[key] = order;
                Left[key] = order.Candidates;
            }
        }

        private static void Write(string? localAppData, string line)
        {
            if (line.Length == 0 || !Seen.Add(line))
            {
                return;
            }

            AgencyHire.Record(localAppData, line);
        }

        private static bool Pay(BuildingRegistration registration, AgencyPick pick)
        {
            try
            {
                var info = new TransactionInfo(
                    AgencyHire.Transaction,
                    new Dictionary<string, string>
                    {
                        { "businessName", registration.BusinessName ?? "" },
                    },
                    isTaxDeductible: false);
                if (!GameManager.ChangeMoneySafe(
                        -(float)pick.Price,
                        info,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: true))
                {
                    return false;
                }

                var current = SaveGameManager.Current;
                if (current == null)
                {
                    return false;
                }

                if (current.RecruitmentCampaigns == null)
                {
                    current.RecruitmentCampaigns = new List<RecruitmentCampaign>();
                }

                var hq = pick.Agency == AgencyHire.Workforce;
                var campaign = new RecruitmentCampaign
                {
                    agencyAddress = new Address(
                        hq ? AgencyHire.WorkforceStreet : AgencyHire.AndersonStreet,
                        hq ? AgencyHire.WorkforceNumber : AgencyHire.AndersonNumber),
                    businessAddress = registration.Address,
                    skillRequirement = new RecruitmentCampaign.SkillRequirement
                    {
                        skillName = pick.Skill,
                        percentage = AgencyHire.SkillFloor(pick.Skill),
                    },
                    fullTime = AgencyHire.FullTimeOnly(pick.Skill),
                    partTime = false,
                    amountOfCandidates = pick.Candidates,
                    price = pick.Price,
                    candidateFindTimes = FindTimes(pick),
                };
                current.RecruitmentCampaigns.Add(campaign);
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Pay", pick.Skill);
                return false;
            }
        }

        private static List<Timestamp> FindTimes(AgencyPick pick)
        {
            var times = new List<Timestamp>();
            var day = Day();
            for (var i = 0; i < pick.Candidates; i++)
            {
                var due = Math.Min(day + pick.Days, day + 1);
                if (pick.Days > 1)
                {
                    due = day + 1 + (i % pick.Days);
                }

                times.Add(new Timestamp(due, AgencyHire.ArriveHour, 0f));
            }

            return times;
        }

        private static bool HasDiploma(string name)
        {
            try
            {
                var diploma = (DiplomaName)Enum.Parse(typeof(DiplomaName), name);
                return EducationHelper.HasCompletedDiploma(diploma);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Diploma", name);
                return false;
            }
        }

        private static bool HasOffice()
        {
            try
            {
                var current = SaveGameManager.Current;
                if (current?.BuildingRegistrations == null)
                {
                    return false;
                }

                foreach (var building in current.BuildingRegistrations)
                {
                    if (building != null
                        && building.RentedByPlayer
                        && building.businessTypeName == GameIds.BusinessHeadquarters)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Office", "");
            }

            return false;
        }

        private static decimal Cash()
        {
            try
            {
                return (decimal)PlayerHelper.GetPersonalWealth().cash;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "AgencyHireBridge.Cash", "");
                return 0m;
            }
        }

        private static int Day()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? 0 : current.Day;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static int Hour()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? 0 : current.Hour;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static string SkillKey(string street, int number, string skill)
        {
            return street + "|"
                + number.ToString(CultureInfo.InvariantCulture) + "|"
                + skill;
        }
    }
}
