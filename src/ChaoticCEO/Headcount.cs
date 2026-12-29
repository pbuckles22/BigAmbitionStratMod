using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class HeadcountSeat
    {
        public HeadcountSeat(string id, string skill, decimal hourly, bool scheduled)
            : this(id, skill, hourly, scheduled, "")
        {
        }

        public HeadcountSeat(string id, string skill, decimal hourly, bool scheduled, string building)
            : this(id, skill, hourly, scheduled, building, "")
        {
        }

        public HeadcountSeat(
            string id,
            string skill,
            decimal hourly,
            bool scheduled,
            string building,
            string shift,
            bool otherDuty = false)
        {
            OtherDuty = otherDuty;
            Id = id ?? "";
            Skill = skill ?? "";
            Hourly = hourly;
            Scheduled = scheduled;
            Building = building ?? "";
            Shift = shift ?? "";
        }

        public string Id { get; }

        public string Skill { get; }

        public decimal Hourly { get; }

        public bool Scheduled { get; }

        public string Building { get; }

        public string Shift { get; }

        // Scheduled on a station outside this role, such as a cashier or guard
        // who also has the cleaning skill.
        public bool OtherDuty { get; }
    }

    public sealed class HeadcountRole
    {
        public HeadcountRole(
            int day,
            int count,
            bool hire,
            string keep,
            IReadOnlyList<string> drop,
            IReadOnlyList<string>? kept = null)
        {
            Kept = kept ?? new string[0];
            Day = day;
            Count = count;
            Hire = hire;
            Keep = keep ?? "";
            Drop = drop ?? new string[0];
        }

        public int Day { get; }

        public int Count { get; }

        public bool Hire { get; }

        public string Keep { get; }

        // Every employee this role keeps, across buildings and shifts.
        public IReadOnlyList<string> Kept { get; }

        public IReadOnlyList<string> Drop { get; }
    }

    public sealed class HeadcountPlan
    {
        public HeadcountPlan(HeadcountRole cashier, HeadcountRole cleaner)
        {
            Cashier = cashier;
            Cleaner = cleaner;
        }

        public HeadcountRole Cashier { get; }

        public HeadcountRole Cleaner { get; }
    }

    public static class Headcount
    {
        public static int Open(int day, int coveredDay)
        {
            return Morning.CoverDay(null, autopilotOn: false, day, coveredDay);
        }

        public static HeadcountPlan Decide(IReadOnlyList<HeadcountSeat>? roster)
        {
            var cashier = Cashier(1, roster);
            return new HeadcountPlan(cashier, Cleaner(cashier, roster));
        }

        public static HeadcountRole Cashier(int day, IReadOnlyList<HeadcountSeat>? roster)
        {
            return Cashier(day, roster, 1);
        }

        public static HeadcountRole Cashier(int day, IReadOnlyList<HeadcountSeat>? roster, int keepCount)
        {
            return Tally(day, roster, ChaoticCEO.Cashier.Skill, keepCount);
        }

        public static HeadcountRole Cleaner(HeadcountRole? cashier, IReadOnlyList<HeadcountSeat>? roster)
        {
            return Cleaner(cashier, roster, 1);
        }

        public static HeadcountRole Cleaner(HeadcountRole? cashier, IReadOnlyList<HeadcountSeat>? roster, int keepCount)
        {
            var day = cashier == null ? 0 : cashier.Day;
            return Tally(day, roster, ChaoticCEO.Cleaner.Skill, keepCount);
        }

        public static IReadOnlyList<string> Extra(HeadcountRole? cashier, HeadcountRole? cleaner)
        {
            var keep = new HashSet<string>(System.StringComparer.Ordinal);
            if (cashier != null && cashier.Keep.Length > 0)
            {
                keep.Add(cashier.Keep);
            }

            if (cleaner != null && cleaner.Keep.Length > 0)
            {
                keep.Add(cleaner.Keep);
            }

            foreach (var role in new[] { cashier, cleaner })
            {
                if (role == null)
                {
                    continue;
                }

                foreach (var id in role.Kept)
                {
                    keep.Add(id);
                }
            }

            var drop = new List<string>();
            AddExtra(drop, keep, cashier);
            AddExtra(drop, keep, cleaner);
            return drop;
        }

        public static string Record(string localAppData, HeadcountRole? cashier, HeadcountRole? cleaner)
        {
            if (cashier == null || cleaner == null || cashier.Day <= 0)
            {
                return "";
            }

            var line = "headcount.held version=" + LoadLog.Version
                + " day=" + cashier.Day.ToString(CultureInfo.InvariantCulture)
                + " cashiers=" + cashier.Count.ToString(CultureInfo.InvariantCulture)
                + " cleaners=" + cleaner.Count.ToString(CultureInfo.InvariantCulture)
                + " dropped=" + Extra(cashier, cleaner).Count.ToString(CultureInfo.InvariantCulture);
            return AppendOnce(localAppData ?? "", line);
        }

        private static HeadcountRole Tally(int day, IReadOnlyList<HeadcountSeat>? roster, string skill)
        {
            return Tally(day, roster, skill, 1);
        }

        private static HeadcountRole Tally(int day, IReadOnlyList<HeadcountSeat>? roster, string skill, int keepCount)
        {
            if (keepCount < 1)
            {
                keepCount = 1;
            }

            var seats = new List<HeadcountSeat>();
            var keptAll = new List<string>();
            var staffedElsewhere = new HashSet<string>(System.StringComparer.Ordinal);
            if (roster != null)
            {
                foreach (var seat in roster)
                {
                    if (seat != null && seat.Skill == skill)
                    {
                        if (seat.OtherDuty)
                        {
                            keptAll.Add(seat.Id);
                            staffedElsewhere.Add(seat.Building);
                            continue;
                        }

                        seats.Add(seat);
                    }
                }
            }

            var keep = "";
            HeadcountSeat? best = null;
            var drop = new List<string>();
            foreach (var group in Groups(seats))
            {
                if (staffedElsewhere.Contains(group[0].Building) && !group.Exists(seat => seat.Scheduled))
                {
                    // Idle spares beside staff on other duty stay surplus.
                    foreach (var seat in group)
                    {
                        if (day > 0 && seat.Id.Length > 0)
                        {
                            drop.Add(seat.Id);
                        }
                    }

                    continue;
                }

                if (SplitShifts(group))
                {
                    KeepShifts(day, group, drop, keptAll, ref keep, ref best);
                    continue;
                }

                HeadcountSeat? local = null;
                foreach (var seat in group)
                {
                    if (local == null || Prefer(seat, local))
                    {
                        local = seat;
                    }
                }

                if (local != null && (best == null || Prefer(local, best)))
                {
                    best = local;
                    keep = local.Id;
                }

                if (day <= 0 || group.Count < 2 || local == null)
                {
                    if (day > 0 && local != null && local.Id.Length > 0)
                    {
                        keptAll.Add(local.Id);
                    }

                    continue;
                }

                var kept = new HashSet<string>(System.StringComparer.Ordinal);
                if (local != null && local.Id.Length > 0)
                {
                    kept.Add(local.Id);
                }

                if (keepCount > 1)
                {
                    foreach (var seat in group)
                    {
                        if (kept.Count >= keepCount)
                        {
                            break;
                        }

                        if (seat != null && seat.Id.Length > 0)
                        {
                            kept.Add(seat.Id);
                        }
                    }
                }

                keptAll.AddRange(kept);
                foreach (var seat in group)
                {
                    if (seat.Id.Length > 0 && !kept.Contains(seat.Id))
                    {
                        drop.Add(seat.Id);
                    }
                }
            }

            return new HeadcountRole(day, seats.Count, day > 0 && seats.Count == 0, day > 0 ? keep : "", drop, keptAll);
        }

        private static bool SplitShifts(List<HeadcountSeat> group)
        {
            foreach (var seat in group)
            {
                if (seat != null && seat.Shift.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void KeepShifts(
            int day,
            List<HeadcountSeat> group,
            List<string> drop,
            List<string> keptAll,
            ref string keep,
            ref HeadcountSeat? best)
        {
            var kept = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var seat in group)
            {
                if (seat == null)
                {
                    continue;
                }

                var ownShift = seat.Scheduled && seat.Shift.Length > 0 && kept.Add(seat.Shift);
                if (ownShift)
                {
                    if (day > 0 && seat.Id.Length > 0)
                    {
                        keptAll.Add(seat.Id);
                    }

                    if (best == null || Prefer(seat, best))
                    {
                        best = seat;
                        keep = seat.Id;
                    }

                    continue;
                }

                if (day > 0 && seat.Id.Length > 0)
                {
                    drop.Add(seat.Id);
                }
            }
        }

        private static List<List<HeadcountSeat>> Groups(List<HeadcountSeat> seats)
        {
            var order = new List<string>();
            var groups = new Dictionary<string, List<HeadcountSeat>>(System.StringComparer.Ordinal);
            foreach (var seat in seats)
            {
                var key = seat.Building ?? "";
                if (!groups.TryGetValue(key, out var group))
                {
                    group = new List<HeadcountSeat>();
                    groups[key] = group;
                    order.Add(key);
                }

                group.Add(seat);
            }

            var rows = new List<List<HeadcountSeat>>();
            foreach (var key in order)
            {
                rows.Add(groups[key]);
            }

            return rows;
        }

        private static bool Prefer(HeadcountSeat next, HeadcountSeat current)
        {
            if (next.Scheduled != current.Scheduled)
            {
                return next.Scheduled;
            }

            var nextPaid = next.Hourly > 0m;
            var currentPaid = current.Hourly > 0m;
            if (nextPaid != currentPaid)
            {
                return nextPaid;
            }

            return true;
        }

        private static void AddExtra(List<string> drop, HashSet<string> keep, HeadcountRole? role)
        {
            if (role == null)
            {
                return;
            }

            foreach (var id in role.Drop)
            {
                if (id.Length == 0 || keep.Contains(id) || drop.Contains(id))
                {
                    continue;
                }

                drop.Add(id);
            }
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData);
            LoadLog.NoteOnce(path, line);
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
