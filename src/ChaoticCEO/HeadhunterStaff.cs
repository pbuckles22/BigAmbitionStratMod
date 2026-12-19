using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public enum HuntStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class HuntPerson
    {
        public HuntPerson(string id, float skill, bool candidate)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }
    }

    public sealed class HuntDesk
    {
        public HuntDesk(string id, float skill, IReadOnlyList<string>? assignedHrPlans)
        {
            Id = id ?? "";
            Skill = skill;
            AssignedHrPlans = assignedHrPlans ?? Array.Empty<string>();
        }

        public string Id { get; }

        public float Skill { get; }

        public IReadOnlyList<string> AssignedHrPlans { get; }
    }

    public sealed class HuntPick
    {
        public HuntPick(
            HuntStep step,
            string hunterId,
            float skill,
            int maxHrPlans,
            bool replaceResign,
            bool replaceRetire,
            IReadOnlyList<string> dealBreakers,
            IReadOnlyList<string> bindHrPlans,
            string hiredLine,
            string boundLine)
        {
            Step = step;
            HunterId = hunterId ?? "";
            Skill = skill;
            MaxHrPlans = maxHrPlans;
            ReplaceResign = replaceResign;
            ReplaceRetire = replaceRetire;
            DealBreakers = dealBreakers ?? Array.Empty<string>();
            BindHrPlans = bindHrPlans ?? Array.Empty<string>();
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
        }

        public HuntStep Step { get; }

        public string HunterId { get; }

        public float Skill { get; }

        public int MaxHrPlans { get; }

        public bool ReplaceResign { get; }

        public bool ReplaceRetire { get; }

        public IReadOnlyList<string> DealBreakers { get; }

        public IReadOnlyList<string> BindHrPlans { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public static HuntPick Hold()
        {
            return new HuntPick(
                HuntStep.None,
                "",
                0f,
                0,
                false,
                false,
                Array.Empty<string>(),
                Array.Empty<string>(),
                "",
                "");
        }
    }

    /// <summary>
    /// HeadhunterHelper.CalculateMaxHrPlans (.decompiled/.../HeadhunterHelper.cs:76).
    /// One hunter per two HR managers. Auto-replace on. Dealbreakers stay off so
    /// 49h slots can hire people who would otherwise demand free weekends.
    /// Agency campaigns cannot roll skill above 50, so hire that candidate and
    /// wait for HR training to 75 before binding HR plans.
    /// </summary>
    public static class HeadhunterStaff
    {
        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string AssignCall = "HeadhunterPlan.assignedEmployeeId";

        public const float MinSkill = 75f;

        public static int MaxHrPlans(float skill)
        {
            if (skill >= 100f)
            {
                return 2;
            }

            if (skill >= 75f)
            {
                return 1;
            }

            return 0;
        }

        public static int Needed(int hrManagers)
        {
            if (hrManagers < 2)
            {
                return 0;
            }

            return (hrManagers + 1) / 2;
        }

        public static bool Accepts(float skill)
        {
            return skill >= MinSkill;
        }

        public static HuntPick Grow(
            bool hqFitted,
            int hrManagers,
            IReadOnlyList<HuntDesk>? hunters,
            HuntPerson? spare,
            IReadOnlyList<string>? hrPlanIds,
            int day,
            string? street,
            int number)
        {
            if (!hqFitted || hrManagers < 2)
            {
                return HuntPick.Hold();
            }

            var roster = Roster(hunters);
            var plans = PlanIds(hrPlanIds);
            var covered = Cover(roster);
            var training = Training(roster);
            var needBody = roster.Count < Needed(hrManagers);
            var needCover = covered < hrManagers;
            var needHunter = needBody || (needCover && !training);
            var hiring = needHunter
                && spare != null
                && spare.Id.Length > 0
                && !roster.Exists(desk => desk.Id == spare.Id);

            if (hiring)
            {
                var hired = spare!;
                var bind = BindPlans(roster, hired.Id, hired.Skill, plans);
                return Finish(
                    HuntStep.Hire,
                    hired.Id,
                    hired.Skill,
                    bind,
                    day,
                    street ?? "",
                    number);
            }

            var open = FirstOpen(roster, plans);
            if (open != null)
            {
                var bind = BindPlans(roster, open.Id, open.Skill, plans);
                if (bind.Count > AssignedCount(open))
                {
                    return Finish(
                        HuntStep.Bind,
                        open.Id,
                        open.Skill,
                        bind,
                        day,
                        street ?? "",
                        number);
                }
            }

            if (needHunter)
            {
                return new HuntPick(
                    HuntStep.Order,
                    "",
                    0f,
                    0,
                    true,
                    true,
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    "",
                    "");
            }

            return new HuntPick(
                HuntStep.None,
                roster.Count == 0 ? "" : roster[0].Id,
                roster.Count == 0 ? 0f : roster[0].Skill,
                roster.Count == 0 ? 0 : MaxHrPlans(roster[0].Skill),
                true,
                true,
                Array.Empty<string>(),
                Array.Empty<string>(),
                "",
                "");
        }

        public static string Hired(int day, string street, int number, string employee, float skill, int max)
        {
            return "headhunter.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " max=" + max.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
        }

        public static string Seated(int day, string street, int number, string employee, bool shift, string item = "")
        {
            var line = "headhunter.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " assign=" + AssignCall
                + " shift=" + (shift ? "1" : "0");
            if (!string.IsNullOrEmpty(item))
            {
                line += " item=" + item;
            }

            return line;
        }

        public static string Bound(int day, string street, int number, string employee, IReadOnlyList<string> plans)
        {
            var joined = "";
            if (plans != null)
            {
                for (var i = 0; i < plans.Count; i++)
                {
                    if (string.IsNullOrEmpty(plans[i]))
                    {
                        continue;
                    }

                    if (joined.Length > 0)
                    {
                        joined += ",";
                    }

                    joined += plans[i];
                }
            }

            return "headhunter.bound version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " plans=" + joined
                + " replace=true dealbreakers=0";
        }

        private static HuntPick Finish(
            HuntStep step,
            string hunterId,
            float skill,
            IReadOnlyList<string> bind,
            int day,
            string street,
            int number)
        {
            var max = MaxHrPlans(skill);
            return new HuntPick(
                step,
                hunterId,
                skill,
                max,
                true,
                true,
                Array.Empty<string>(),
                bind,
                step == HuntStep.Hire ? Hired(day, street, number, hunterId, skill, max) : "",
                Bound(day, street, number, hunterId, bind));
        }

        private static List<HuntDesk> Roster(IReadOnlyList<HuntDesk>? hunters)
        {
            var roster = new List<HuntDesk>();
            if (hunters == null)
            {
                return roster;
            }

            foreach (var hunter in hunters)
            {
                if (hunter == null || hunter.Id.Length == 0 || roster.Exists(row => row.Id == hunter.Id))
                {
                    continue;
                }

                roster.Add(hunter);
            }

            roster.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return roster;
        }

        private static List<string> PlanIds(IReadOnlyList<string>? hrPlanIds)
        {
            var plans = new List<string>();
            if (hrPlanIds == null)
            {
                return plans;
            }

            foreach (var id in hrPlanIds)
            {
                if (!string.IsNullOrEmpty(id) && !plans.Contains(id))
                {
                    plans.Add(id);
                }
            }

            return plans;
        }

        private static int Cover(List<HuntDesk> roster)
        {
            var cover = 0;
            foreach (var hunter in roster)
            {
                cover += MaxHrPlans(hunter.Skill);
            }

            return cover;
        }

        private static bool Training(List<HuntDesk> roster)
        {
            foreach (var hunter in roster)
            {
                if (!Accepts(hunter.Skill))
                {
                    return true;
                }
            }

            return false;
        }

        private static HuntDesk? FirstOpen(List<HuntDesk> roster, List<string> plans)
        {
            var taken = Taken(roster);
            foreach (var hunter in roster)
            {
                var room = MaxHrPlans(hunter.Skill) - AssignedCount(hunter);
                if (room <= 0)
                {
                    continue;
                }

                foreach (var plan in plans)
                {
                    if (!taken.Contains(plan))
                    {
                        return hunter;
                    }
                }
            }

            return null;
        }

        private static List<string> BindPlans(List<HuntDesk> roster, string hunterId, float skill, List<string> plans)
        {
            var taken = Taken(roster);
            var current = new List<string>();
            foreach (var hunter in roster)
            {
                if (hunter.Id != hunterId)
                {
                    continue;
                }

                foreach (var plan in hunter.AssignedHrPlans)
                {
                    if (!string.IsNullOrEmpty(plan) && !current.Contains(plan))
                    {
                        current.Add(plan);
                    }
                }
            }

            var room = MaxHrPlans(skill);
            foreach (var plan in plans)
            {
                if (current.Count >= room)
                {
                    break;
                }

                if (current.Contains(plan) || taken.Contains(plan))
                {
                    continue;
                }

                current.Add(plan);
            }

            return current;
        }

        private static HashSet<string> Taken(List<HuntDesk> roster)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var hunter in roster)
            {
                foreach (var plan in hunter.AssignedHrPlans)
                {
                    if (!string.IsNullOrEmpty(plan))
                    {
                        taken.Add(plan);
                    }
                }
            }

            return taken;
        }

        private static int AssignedCount(HuntDesk hunter)
        {
            var count = 0;
            foreach (var plan in hunter.AssignedHrPlans)
            {
                if (!string.IsNullOrEmpty(plan))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
