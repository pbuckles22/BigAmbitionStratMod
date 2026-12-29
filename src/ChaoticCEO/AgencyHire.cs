using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class AgencyPick
    {
        public AgencyPick(
            bool order,
            int price,
            int days,
            int candidates,
            int dueDay,
            int dueHour,
            string agency,
            string skill,
            string seat,
            string street,
            int number,
            string call,
            string transaction,
            string reason,
            string line)
        {
            Order = order;
            Price = price;
            Days = days;
            Candidates = candidates;
            DueDay = dueDay;
            DueHour = dueHour;
            Agency = agency ?? "";
            Skill = skill ?? "";
            Seat = seat ?? "";
            Street = street ?? "";
            Number = number;
            Call = call ?? "";
            Transaction = transaction ?? "";
            Reason = reason ?? "";
            Line = line ?? "";
        }

        public bool Order { get; }

        public int Price { get; }

        public int Days { get; }

        public int Candidates { get; }

        public int DueDay { get; }

        public int DueHour { get; }

        public string Agency { get; }

        public string Skill { get; }

        public string Seat { get; }

        public string Street { get; }

        public int Number { get; }

        public string Call { get; }

        public string Transaction { get; }

        public string Reason { get; }

        public string Line { get; }
    }

    public static class AgencyHire
    {
        public static bool LookingToHire { get; private set; }

        public const int MaxClaimsPerPulse = 1;

        private static int _pulseClaims;

        public static void ResetSearch()
        {
            LookingToHire = false;
            _pulseClaims = 0;
        }

        public static bool ClaimDue()
        {
            return _pulseClaims < MaxClaimsPerPulse;
        }

        public static void NotePulseClaim()
        {
            _pulseClaims++;
        }

        public static void NoteClaim(string? skill)
        {
            if (string.IsNullOrEmpty(skill) || HqRole(skill))
            {
                return;
            }

            LookingToHire = true;
        }

        public const int BasePrice = 50;

        public const int MaxDays = 10;

        public const int OpenHour = 8;

        public const int CloseHour = 17;

        public const int ArriveHour = 8;

        public const string PayCall = "GameManager.ChangeMoneySafe";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string Transaction = "ba:transaction_recruitmentcampaign";

        public const string Anderson = "anderson";

        public const string Workforce = "workforce";

        public const string Pool = "pool";

        public const string FullTimeDemand = "ba:jobdemand_fulltime";

        public const string PartTimeDemand = "ba:jobdemand_parttime";

        public const string AndersonStreet = "ba:street_fifthavenue";

        public const int AndersonNumber = 16;

        public const string WorkforceStreet = "ba:street_fourthavenue";

        public const int WorkforceNumber = 41;

        public static int Price(int days, int candidates)
        {
            if (days < 1 || days > MaxDays || candidates < 1)
            {
                return 0;
            }

            return BasePrice * (MaxDays - days + 1) * candidates;
        }

        public static float SkillFloor(string? skill)
        {
            // RecruitmentCampaign.CheckForCandidates rolls Random.Range(percentage, 50).
            // Headhunters need 75 to supervise, so start at the roll cap and train the rest.
            if (skill == "ba:skill_headhunter")
            {
                return 50f;
            }

            // Dash needs 50. Campaign rolls stop at 50, so floor the driver
            // campaign there and let HR train toward 100.
            if (skill == "ba:skill_deliverydriver")
            {
                return 50f;
            }

            // retail.guarded waits for skill 100. Floor 50 so HR trains in
            // 25 days instead of up to 40 against the day-80 ceiling.
            if (skill == "ba:skill_securityguard")
            {
                return 50f;
            }

            return 20f;
        }

        public static bool HqRole(string? skill)
        {
            switch (skill)
            {
                case "ba:skill_headhunter":
                case "ba:skill_hrmanager":
                case "ba:skill_logisticsmanager":
                case "ba:skill_purchasingagent":
                case "ba:skill_pricingmanager":
                    return true;
                default:
                    return false;
            }
        }

        public static bool UsesWorkforce(string? skill)
        {
            return HqRole(skill) || (skill ?? "") == OfficeLeap.LawyerSkill;
        }

        public static bool FullTimeOnly(string? skill)
        {
            return !string.IsNullOrEmpty(skill);
        }

        public static bool AcceptsSchedule(IEnumerable<string>? demands, bool fullTimeOnly)
        {
            if (!fullTimeOnly)
            {
                return true;
            }

            var part = false;
            var full = false;
            if (demands != null)
            {
                foreach (var demand in demands)
                {
                    if (demand == PartTimeDemand)
                    {
                        part = true;
                    }

                    if (demand == FullTimeDemand)
                    {
                        full = true;
                    }
                }
            }

            if (part && !full)
            {
                return false;
            }

            return true;
        }

        public static bool Open(int day, int hour)
        {
            if (day < 1)
            {
                return false;
            }

            var weekday = (day - 1) % 7;
            return weekday <= 4 && hour >= OpenHour && hour < CloseHour;
        }

        /// <summary>
        /// Weekday clocks outside 08:00–17:00 still name an hour inside that window.
        /// The result is not stored, so a missed sample does not block the next call.
        /// </summary>
        public static int SampleHour(int day, int hour)
        {
            if (day < 1)
            {
                return hour;
            }

            var weekday = (day - 1) % 7;
            if (weekday > 4 || (hour >= OpenHour && hour < CloseHour))
            {
                return hour;
            }

            return OpenHour;
        }

        public static bool Due(int dueDay, int dueHour, int day, int hour)
        {
            if (day > dueDay)
            {
                return true;
            }

            return day == dueDay && hour >= dueHour;
        }

        public static AgencyPick Decide(
            bool autopilot,
            bool basicHr,
            bool hqRole,
            bool hqCourse,
            bool hqOffice,
            decimal cash,
            int day,
            int hour,
            bool campaignOpen,
            string? skill,
            string? seat,
            string? street,
            int number,
            int candidates = 1)
        {
            var role = skill ?? "";
            var where = street ?? "";
            var chair = seat ?? "";
            var heads = candidates < 1 ? 1 : candidates;
            if (role.Length == 0)
            {
                return Blank();
            }

            if (!autopilot)
            {
                return Hold(role, chair, where, number, day, "attend");
            }

            if (!basicHr)
            {
                return Hold(role, chair, where, number, day, "course");
            }

            if (hqRole && !hqCourse)
            {
                return Hold(role, chair, where, number, day, "hq");
            }

            if (hqRole && !hqOffice)
            {
                return Hold(role, chair, where, number, day, "office");
            }

            if (!Open(day, hour))
            {
                return Hold(role, chair, where, number, day, "hours");
            }

            if (campaignOpen)
            {
                return Hold(role, chair, where, number, day, "campaign");
            }

            var agency = hqRole || UsesWorkforce(role) ? Workforce : Anderson;
            var rush = Price(1, heads);
            if (cash >= rush)
            {
                return Order(role, chair, where, number, day, agency, rush, 1, heads);
            }

            var slow = Price(MaxDays, heads);
            if (cash >= slow)
            {
                return Order(role, chair, where, number, day, agency, slow, MaxDays, heads);
            }

            return Hold(role, chair, where, number, day, "cash");
        }

        public static string Hired(AgencyPick? pick, int day, string? seat = null, string? employee = null)
        {
            if (pick == null || !pick.Order)
            {
                return "";
            }

            var line = "agency.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " skill=" + pick.Skill
                + " seat=" + (seat ?? pick.Seat)
                + " agency=" + pick.Agency
                + " price=" + pick.Price.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
            if (!string.IsNullOrEmpty(employee))
            {
                line += " employee=" + employee;
            }

            return line;
        }

        // Doctrine 07 law 1: a hire from the candidate pool with no open campaign is still logged.
        public static string PoolHired(int day, string? street, int number, string? skill, string? seat, string? employee)
        {
            var pick = new AgencyPick(
                true, 0, 0, 1, day, 0, Pool, skill ?? "", "batch", street ?? "", number, HireCall, "", "", "");
            return Hired(pick, day, string.IsNullOrEmpty(seat) ? "batch" : seat, employee);
        }

        public static bool Pending(
            IEnumerable<string>? lines,
            string street,
            int number,
            string skill,
            string seat,
            out int dueDay,
            out int dueHour,
            out int price,
            out string agency)
        {
            dueDay = 0;
            dueHour = 0;
            price = 0;
            agency = "";
            foreach (var order in OpenOrders(lines))
            {
                if (order.Street == street
                    && order.Number == number
                    && order.Skill == skill
                    && (seat.Length == 0 || order.Seat == seat || order.Seat == "batch"))
                {
                    dueDay = order.DueDay;
                    dueHour = order.DueHour;
                    price = order.Price;
                    agency = order.Agency;
                    return true;
                }
            }

            return false;
        }

        public static bool AgencyBusy(IEnumerable<string>? lines, string agency)
        {
            foreach (var order in OpenOrders(lines))
            {
                if (order.Agency == agency)
                {
                    return true;
                }
            }

            return false;
        }

        public static List<AgencyPick> OpenOrders(IEnumerable<string>? lines)
        {
            var ordered = new List<AgencyPick>();
            var remaining = new List<int>();
            if (lines == null)
            {
                return ordered;
            }

            foreach (var raw in lines)
            {
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }

                if (raw.StartsWith("agency.hired ", StringComparison.Ordinal))
                {
                    if (raw.IndexOf(" agency=" + Pool + " ", StringComparison.Ordinal) >= 0)
                    {
                        continue;
                    }

                    var key = SkillKey(Fields(raw));
                    for (var i = 0; i < ordered.Count; i++)
                    {
                        if (remaining[i] <= 0 || SkillKey(ordered[i]) != key)
                        {
                            continue;
                        }

                        remaining[i]--;
                        break;
                    }

                    continue;
                }

                if (!raw.StartsWith("agency.ordered ", StringComparison.Ordinal))
                {
                    continue;
                }

                var pick = FromFields(Fields(raw));
                ordered.Add(pick);
                remaining.Add(pick.Candidates);
            }

            var open = new List<AgencyPick>();
            for (var i = 0; i < ordered.Count; i++)
            {
                if (remaining[i] <= 0)
                {
                    continue;
                }

                open.Add(remaining[i] == ordered[i].Candidates
                    ? ordered[i]
                    : WithCandidates(ordered[i], remaining[i]));
            }

            return open;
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
            if (LoadLog.NoteOnce(path, line))
            {
                CrashTrace.Note(line.StartsWith("agency.hired ", StringComparison.Ordinal) ? "agency.hired" : "agency.held", "");
            }

            return line;
        }

        private static AgencyPick Order(
            string skill,
            string seat,
            string street,
            int number,
            int day,
            string agency,
            int price,
            int days,
            int candidates)
        {
            var due = day + days;
            var chair = string.IsNullOrEmpty(seat) ? "batch" : seat;
            var line = "agency.ordered version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " skill=" + skill
                + " seat=" + chair
                + " agency=" + agency
                + " price=" + price.ToString(CultureInfo.InvariantCulture)
                + " days=" + days.ToString(CultureInfo.InvariantCulture)
                + " candidates=" + candidates.ToString(CultureInfo.InvariantCulture)
                + " due=" + due.ToString(CultureInfo.InvariantCulture)
                + " hour=" + ArriveHour.ToString(CultureInfo.InvariantCulture)
                + " call=" + PayCall
                + " transaction=" + Transaction;
            return new AgencyPick(
                true,
                price,
                days,
                candidates,
                due,
                ArriveHour,
                agency,
                skill,
                chair,
                street,
                number,
                PayCall,
                Transaction,
                "ordered",
                line);
        }

        private static AgencyPick Hold(
            string skill,
            string seat,
            string street,
            int number,
            int day,
            string reason)
        {
            var head = reason == "attend" ? "agency.attend" : "agency.missed";
            var line = head + " version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " skill=" + skill
                + " seat=" + seat;
            if (reason != "attend")
            {
                line += " reason=" + reason;
            }

            return new AgencyPick(false, 0, 0, 0, 0, 0, "", skill, seat, street, number, "", "", reason, line);
        }

        private static AgencyPick Blank()
        {
            return new AgencyPick(false, 0, 0, 0, 0, 0, "", "", "", "", 0, "", "", "", "");
        }

        private static AgencyPick FromFields(Dictionary<string, string> fields)
        {
            var candidates = Int(fields, "candidates");
            if (candidates < 1)
            {
                candidates = 1;
            }

            return new AgencyPick(
                true,
                Int(fields, "price"),
                Int(fields, "days"),
                candidates,
                Int(fields, "due"),
                Int(fields, "hour"),
                Text(fields, "agency"),
                Text(fields, "skill"),
                Text(fields, "seat"),
                Text(fields, "street"),
                Int(fields, "number"),
                Text(fields, "call"),
                Text(fields, "transaction"),
                "ordered",
                "");
        }

        private static Dictionary<string, string> Fields(string line)
        {
            var map = new Dictionary<string, string>();
            var parts = line.Split(' ');
            for (var i = 1; i < parts.Length; i++)
            {
                var eq = parts[i].IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                map[parts[i].Substring(0, eq)] = parts[i].Substring(eq + 1);
            }

            return map;
        }

        private static AgencyPick WithCandidates(AgencyPick pick, int candidates)
        {
            return new AgencyPick(
                pick.Order,
                pick.Price,
                pick.Days,
                candidates,
                pick.DueDay,
                pick.DueHour,
                pick.Agency,
                pick.Skill,
                pick.Seat,
                pick.Street,
                pick.Number,
                pick.Call,
                pick.Transaction,
                pick.Reason,
                pick.Line);
        }

        private static string SkillKey(AgencyPick pick)
        {
            return pick.Street + "|"
                + pick.Number.ToString(CultureInfo.InvariantCulture) + "|"
                + pick.Skill;
        }

        private static string SkillKey(Dictionary<string, string> fields)
        {
            return Text(fields, "street") + "|"
                + Text(fields, "number") + "|"
                + Text(fields, "skill");
        }

        private static string Text(Dictionary<string, string> fields, string name)
        {
            return fields.TryGetValue(name, out var value) && value != null ? value : "";
        }

        private static int Int(Dictionary<string, string> fields, string name)
        {
            return int.TryParse(Text(fields, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0;
        }
    }
}
