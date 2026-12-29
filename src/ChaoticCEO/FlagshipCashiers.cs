using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public sealed class CashierSeat
    {
        public CashierSeat(int rank, string registerId, int startHour, int endHour)
        {
            Rank = rank;
            RegisterId = registerId;
            StartHour = startHour;
            EndHour = endHour;
        }

        public int Rank { get; }

        public string RegisterId { get; }

        public int StartHour { get; }

        public int EndHour { get; }

        public string EmployeeId { get; internal set; } = "";

        // Below a full week only for a temporary sole cashier awaiting replacement.
        public int DayMask { get; internal set; } = SchedulePolicy.AllDaysMask;

        public bool Temporary => DayMask != SchedulePolicy.AllDaysMask;

        public bool Vacant => EmployeeId.Length == 0 || Temporary;

        public string Label => FlagshipOpen.SeatLabel(RegisterId, StartHour, EndHour);
    }

    public sealed class CashierCoverPlan
    {
        internal CashierCoverPlan(
            List<CashierSeat> seats,
            List<string> released,
            int capEach,
            int peak,
            string served,
            bool changed)
        {
            Seats = seats;
            Released = released;
            CapEach = capEach;
            Peak = peak;
            Served = served;
            Changed = changed;

            var first = -1;
            var last = -1;
            var perStart = new Dictionary<int, int>();
            foreach (var seat in seats)
            {
                WantedRegisters = Math.Max(WantedRegisters, seat.Rank + 1);
                if (seat.Vacant)
                {
                    OpenSeats++;
                }

                if (seat.EmployeeId.Length == 0)
                {
                    continue;
                }

                var weekly = new ShiftWindow(seat.StartHour, seat.EndHour, seat.DayMask).OpenDaysCount;
                MaxWeeklyHours = Math.Max(MaxWeeklyHours, FlagshipOpen.WeeklyHours(weekly, 1));
                Cashiers++;
                perStart.TryGetValue(seat.StartHour, out var count);
                perStart[seat.StartHour] = count + 1;
                StaffedRegisters = Math.Max(StaffedRegisters, count + 1);
                if (seat.Rank == 0)
                {
                    CoverShifts++;
                    first = first < 0 ? seat.StartHour : first;
                    last = seat.EndHour;
                }
            }

            Cover = first < 0 ? "none" : FlagshipOpen.Span(first, last);
            StaffedCap = RegisterScale.Throughput(StaffedRegisters, capEach);
        }

        // Set when expansion waits behind supply_runway.
        public RunwayVerdict? Held { get; internal set; }

        // The capacity supply should pre-size for while Held.
        public StoreSetup? Queued { get; internal set; }

        public IReadOnlyList<CashierSeat> Vacancies()
        {
            var rows = new List<CashierSeat>();
            foreach (var seat in Seats)
            {
                if (seat.Vacant)
                {
                    rows.Add(seat);
                }
            }

            return rows;
        }

        public IReadOnlyList<RegisterShift> ShiftsOn(int dayOfWeekZeroMon)
        {
            var rows = new List<RegisterShift>();
            foreach (var seat in Seats)
            {
                if (seat.EmployeeId.Length > 0 && (seat.DayMask & (1 << dayOfWeekZeroMon)) != 0)
                {
                    rows.Add(new RegisterShift(seat.RegisterId, seat.EmployeeId, seat.StartHour, seat.EndHour));
                }
            }

            return rows;
        }

        public IReadOnlyList<CashierSeat> Seats { get; }

        public IReadOnlyList<string> Released { get; }

        public int CapEach { get; }

        public int Peak { get; }

        public string Served { get; }

        public bool Changed { get; }

        public string Cover { get; }

        public int CoverShifts { get; }

        public int Cashiers { get; }

        public int OpenSeats { get; }

        public int WantedRegisters { get; }

        public int StaffedRegisters { get; }

        public int StaffedCap { get; }

        public int MaxWeeklyHours { get; }

        public IReadOnlyList<RegisterShift> Shifts()
        {
            var rows = new List<RegisterShift>();
            foreach (var seat in Seats)
            {
                if (seat.EmployeeId.Length > 0)
                {
                    rows.Add(new RegisterShift(seat.RegisterId, seat.EmployeeId, seat.StartHour, seat.EndHour));
                }
            }

            return rows;
        }
    }

    // 10.6a.4j. Doctrine 02 archetype C: 08:00-22:00 Mon-Sun, two 7h shifts on
    // register #1, extra registers per shift from yesterday's busiest hour in it.
    public static partial class FlagshipOpen
    {
        public const int CloseHour = 22;

        public static ScheduleTemplate CashierTemplate()
        {
            return SchedulePolicy.ForBusiness(RetailFlagship.Type, Stage.Scale);
        }

        // posted is one open day's register shifts; roster is every cashier the store employs.
        public static CashierCoverPlan PlanCashiers(
            IReadOnlyList<RegisterBagStock>? registers,
            int capEach,
            int buildingCap,
            IReadOnlyList<RegisterShift>? posted,
            IReadOnlyList<string>? roster,
            IReadOnlyList<HourVisit>? yesterday,
            IReadOnlyDictionary<string, IReadOnlyList<string>>? demandsByEmployee = null,
            SupplyRunway? runway = null)
        {
            posted = posted ?? Array.Empty<RegisterShift>();
            yesterday = yesterday ?? Array.Empty<HourVisit>();
            var free = new List<string>();
            foreach (var id in roster ?? Array.Empty<string>())
            {
                if (!string.IsNullOrEmpty(id) && !free.Contains(id))
                {
                    free.Add(id);
                }
            }

            var ranked = RankRegisters(registers ?? Array.Empty<RegisterBagStock>(), posted);
            var windows = CashierTemplate().StationShifts;
            var wanted = new int[windows.Count];
            var peak = 0;
            for (var w = 0; w < windows.Count; w++)
            {
                var busy = WindowPeak(yesterday, windows[w]);
                peak = Math.Max(peak, busy);
                wanted[w] = RegisterScale.StaffedRegisters(busy, capEach, ranked.Count, buildingCap);
            }

            var seats = SeatsFor(ranked, windows, wanted);
            RunwayVerdict? held = null;
            StoreSetup? queued = null;
            if (runway != null && seats.Count > 0)
            {
                // Doctrine 04 Rule 7: expansion waits on the same supply runway as marketing.
                var kept = HeldSeats(posted, windows, wanted);
                var keep = SeatsFor(ranked, windows, kept);
                if (keep.Count < seats.Count)
                {
                    var planned = SetupFor(seats, capEach, buildingCap, runway.Live.Promo);
                    var verdict = runway.Check(planned);
                    if (!verdict.Covered)
                    {
                        held = verdict;
                        queued = planned;
                        seats = keep;
                    }
                }
            }

            var released = new List<string>();
            if (demandsByEmployee == null || !Constrained(free, demandsByEmployee))
            {
                Assign(seats, posted, free);
                released = free;
            }
            else
            {
                AssignByDemand(seats, posted, free, demandsByEmployee, released);
            }

            return new CashierCoverPlan(seats, released, capEach, peak, ServedSpan(yesterday), Differs(seats, posted))
            {
                Held = held,
                Queued = queued,
            };
        }

        public const string NoMornings = "ba:jobdemand_nomornings";

        public const string NoAfternoons = "ba:jobdemand_noafternoons";

        public const string NoEvenings = "ba:jobdemand_noevenings";

        public const string NoNights = "ba:jobdemand_nonights";

        public const string FreeWeekends = "ba:jobdemand_freeweekends";

        public const string FiveDaysWeek = "ba:jobdemand_fivedaysweek";

        public const string FourDaysWeek = "ba:jobdemand_fourdaysweek";

        // Doctrine 02 names Max 40 Hours; Build 3682 ships no such demand.
        public const string Max40Hours = "ba:jobdemand_max40hours";

        // Doctrine 02: 49h seven-day seats take no days-off or hours-cap demands.
        public static bool FitsFullWeek(IEnumerable<string>? demands)
        {
            return AllowedDays(demands) == SchedulePolicy.AllDaysMask;
        }

        // Build 3682 shift-time demands. Bounds are exclusive, so 15-22 fits nonights (22-04).
        public static bool FitsWindow(IEnumerable<string>? demands, int startHour, int endHour)
        {
            foreach (var demand in demands ?? Array.Empty<string>())
            {
                switch (demand)
                {
                    case NoMornings when Overlaps(startHour, endHour, 6, 10):
                    case NoAfternoons when Overlaps(startHour, endHour, 14, 16):
                    case NoEvenings when Overlaps(startHour, endHour, 18, 22):
                    case NoNights when Overlaps(startHour, endHour, 22, 24) || Overlaps(startHour, endHour, 0, 4):
                        return false;
                }
            }

            return true;
        }

        public static bool FitsSeat(IEnumerable<string>? demands, CashierSeat seat)
        {
            return FitsFullWeek(demands) && FitsWindow(demands, seat.StartHour, seat.EndHour);
        }

        // Days a cashier's demands allow, Monday first.
        public static int AllowedDays(IEnumerable<string>? demands)
        {
            var days = 7;
            foreach (var demand in demands ?? Array.Empty<string>())
            {
                switch (demand)
                {
                    case FreeWeekends:
                    case FiveDaysWeek:
                    case Max40Hours:
                        days = Math.Min(days, 5);
                        break;
                    case FourDaysWeek:
                    case AgencyHire.PartTimeDemand:
                        days = Math.Min(days, 4);
                        break;
                }
            }

            return (1 << days) - 1;
        }

        // Match candidates to vacant seats. Constrained candidates go first so
        // flexible ones stay available for the remaining windows.
        public static IReadOnlyList<string> MatchCandidates(
            IReadOnlyList<CashierSeat>? vacancies,
            IReadOnlyList<string>? candidates,
            IReadOnlyDictionary<string, IReadOnlyList<string>>? demandsByCandidate)
        {
            var open = new List<CashierSeat>(vacancies ?? Array.Empty<CashierSeat>());
            var picked = new List<string>();
            var order = new List<string>();
            foreach (var pass in new[] { true, false })
            {
                foreach (var id in candidates ?? Array.Empty<string>())
                {
                    var demands = DemandsOf(demandsByCandidate, id);
                    if (FitsFullWeek(demands) && (WindowChoices(demands) < CashierTemplate().StationShifts.Count) == pass)
                    {
                        order.Add(id);
                    }
                }
            }

            foreach (var id in order)
            {
                var demands = DemandsOf(demandsByCandidate, id);
                var index = open.FindIndex(seat => FitsSeat(demands, seat));
                if (index >= 0)
                {
                    open.RemoveAt(index);
                    picked.Add(id);
                }
            }

            return picked;
        }

        // Lower is better for the one-seat bootstrap; -1 means the demands fit no seat.
        public static int BootstrapRank(IEnumerable<string>? demands)
        {
            var choices = FitsFullWeek(demands) ? WindowChoices(demands) : 0;
            return choices == 0 ? -1 : CashierTemplate().StationShifts.Count - choices;
        }

        // Agency candidates arrive at 08:00, which can land after the open latch.
        public static bool RetryCashiers(int openSeats, int hour, int lastHour)
        {
            return openSeats > 0 && hour != lastHour && HourOnShift(hour, StartHour, CloseHour);
        }

        public static string SeatLabel(string? registerId, int startHour, int endHour)
        {
            return (registerId ?? "") + "@" + Span(startHour, endHour);
        }

        public static string CashierLine(
            int day,
            int hour,
            string? street,
            int number,
            string? district,
            CashierCoverPlan plan)
        {
            return "retail.cashiers version=" + LoadLog.Version
                + " day=" + Num(day)
                + " hour=" + Num(hour)
                + " street=" + (street ?? "")
                + " number=" + Num(number)
                + " district=" + (string.IsNullOrEmpty(district) ? "unknown" : district)
                + " hours=" + Span(StartHour, CloseHour)
                + " days=7"
                + " cover=" + plan.Cover
                + " shifts=" + Num(plan.CoverShifts)
                + " registers=" + Num(plan.StaffedRegisters)
                + " wanted=" + Num(plan.WantedRegisters)
                + " cashiers=" + Num(plan.Cashiers)
                + " open=" + Num(plan.OpenSeats)
                + " peak=" + Num(plan.Peak)
                + " cap1=" + Num(plan.CapEach)
                + " busy=" + (RegisterScale.Busy * plan.CapEach).ToString("0.##", CultureInfo.InvariantCulture)
                + " served=" + plan.Served
                + " weekly=" + Num(plan.MaxWeeklyHours)
                + (plan.Held == null
                    ? ""
                    : " reason=" + DemandProjection.SupplyRunwayReason + plan.Held.Evidence
                        + " queuedHours=" + Num(plan.Queued?.RegisterHours ?? 0));
        }

        public static string RecordCashiers(
            string localAppData,
            int day,
            int hour,
            string? street,
            int number,
            string? district,
            CashierCoverPlan plan)
        {
            var line = CashierLine(day, hour, street, number, district, plan);
            if (!string.IsNullOrEmpty(localAppData))
            {
                LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
            }

            return line;
        }

        internal static string Span(int start, int end)
        {
            return Num(start) + "-" + Num(end);
        }

        private static List<CashierSeat> SeatsFor(List<string> ranked, IReadOnlyList<ShiftWindow> windows, int[] wanted)
        {
            var seats = new List<CashierSeat>();
            for (var rank = 0; rank < ranked.Count; rank++)
            {
                for (var w = 0; w < windows.Count; w++)
                {
                    if (rank < wanted[w])
                    {
                        seats.Add(new CashierSeat(rank, ranked[rank], windows[w].StartHour, windows[w].EndHour));
                    }
                }
            }

            return seats;
        }

        // The seats already staffed in each window, never more than wanted and
        // never fewer than one seat on register #1.
        private static int[] HeldSeats(IReadOnlyList<RegisterShift> posted, IReadOnlyList<ShiftWindow> windows, int[] wanted)
        {
            var staffed = new HashSet<string>(StringComparer.Ordinal);
            var kept = new int[windows.Count];
            foreach (var shift in posted)
            {
                if (shift == null || shift.EmployeeId.Length == 0 || !staffed.Add(shift.EmployeeId))
                {
                    continue;
                }

                var best = -1;
                var overlap = 0;
                for (var w = 0; w < windows.Count; w++)
                {
                    var shared = Math.Min(shift.EndHour, windows[w].EndHour) - Math.Max(shift.StartHour, windows[w].StartHour);
                    if (shared > overlap)
                    {
                        overlap = shared;
                        best = w;
                    }
                }

                if (best >= 0)
                {
                    kept[best] = Math.Min(wanted[best], kept[best] + 1);
                }
            }

            if (kept.Length > 0 && Array.TrueForAll(kept, count => count == 0))
            {
                kept[0] = Math.Min(1, wanted[0]);
            }

            return kept;
        }

        private static StoreSetup SetupFor(List<CashierSeat> seats, int capEach, int buildingCap, int promo)
        {
            var registers = new List<RegisterSeat>();
            var shifts = new List<RegisterShift>();
            foreach (var seat in seats)
            {
                if (!registers.Exists(r => r.Id == seat.RegisterId))
                {
                    registers.Add(new RegisterSeat(seat.RegisterId, capEach));
                }

                shifts.Add(new RegisterShift(seat.RegisterId, seat.Label, seat.StartHour, seat.EndHour));
            }

            return DemandProjection.SetupOf(registers, shifts, buildingCap, promo);
        }

        private static bool Overlaps(int start, int end, int from, int to)
        {
            return start < to && from < end;
        }

        private static IReadOnlyList<string> DemandsOf(
            IReadOnlyDictionary<string, IReadOnlyList<string>>? demands,
            string id)
        {
            return demands != null && demands.TryGetValue(id, out var rows) && rows != null ? rows : Array.Empty<string>();
        }

        private static int WindowChoices(IEnumerable<string>? demands)
        {
            var count = 0;
            foreach (var window in CashierTemplate().StationShifts)
            {
                if (FitsWindow(demands, window.StartHour, window.EndHour))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool Constrained(List<string> crew, IReadOnlyDictionary<string, IReadOnlyList<string>> demands)
        {
            return crew.Exists(id => BootstrapRank(DemandsOf(demands, id)) != 0);
        }

        // Doctrine 02: keep fitting incumbents, seat window-constrained cashiers
        // first, and swap a flexible teammate across when that frees a seat.
        private static void AssignByDemand(
            List<CashierSeat> seats,
            IReadOnlyList<RegisterShift> posted,
            List<string> crew,
            IReadOnlyDictionary<string, IReadOnlyList<string>> demands,
            List<string> released)
        {
            var free = crew.FindAll(id => BootstrapRank(DemandsOf(demands, id)) >= 0);
            foreach (var seat in seats)
            {
                foreach (var shift in posted)
                {
                    if (SameSeat(seat, shift) && free.Contains(shift.EmployeeId) && FitsSeat(DemandsOf(demands, shift.EmployeeId), seat))
                    {
                        free.Remove(shift.EmployeeId);
                        seat.EmployeeId = shift.EmployeeId;
                        break;
                    }
                }
            }

            var order = free.FindAll(id => BootstrapRank(DemandsOf(demands, id)) > 0);
            order.AddRange(free.FindAll(id => BootstrapRank(DemandsOf(demands, id)) == 0));
            foreach (var id in order)
            {
                var preferred = -1;
                foreach (var shift in posted)
                {
                    if (shift != null && shift.EmployeeId == id)
                    {
                        preferred = shift.StartHour;
                        break;
                    }
                }

                var seat = seats.Find(s => s.EmployeeId.Length == 0 && s.StartHour == preferred && FitsSeat(DemandsOf(demands, id), s))
                    ?? seats.Find(s => s.EmployeeId.Length == 0 && FitsSeat(DemandsOf(demands, id), s));
                if (seat != null)
                {
                    seat.EmployeeId = id;
                    continue;
                }

                Place(seats, id, demands, new HashSet<string>(StringComparer.Ordinal));
            }

            // Register #1 is covered before any extra register.
            foreach (var seat in seats)
            {
                if (seat.Rank > 0 || seat.EmployeeId.Length > 0)
                {
                    continue;
                }

                for (var i = seats.Count - 1; i >= 0 && seats[i].Rank > 0; i--)
                {
                    var id = seats[i].EmployeeId;
                    if (id.Length > 0 && FitsSeat(DemandsOf(demands, id), seat))
                    {
                        seat.EmployeeId = id;
                        seats[i].EmployeeId = "";
                        break;
                    }
                }

                if (seat.EmployeeId.Length == 0)
                {
                    CoverBySwap(seats, seat, demands);
                }
            }

            if (seats.Count > 0 && seats.TrueForAll(s => s.EmployeeId.Length == 0))
            {
                // Doctrine 02: never leave the core station unmanned while a replacement is found.
                foreach (var id in crew)
                {
                    var own = DemandsOf(demands, id);
                    var seat = FitsFullWeek(own) ? null : seats.Find(s => FitsWindow(own, s.StartHour, s.EndHour));
                    if (seat != null)
                    {
                        seat.EmployeeId = id;
                        seat.DayMask = AllowedDays(own);
                        break;
                    }
                }
            }

            foreach (var id in crew)
            {
                if (!seats.Exists(s => s.EmployeeId == id))
                {
                    released.Add(id);
                }
            }
        }

        // Augmenting path: take a fitting seat whose holder can move elsewhere.
        private static bool Place(
            List<CashierSeat> seats,
            string id,
            IReadOnlyDictionary<string, IReadOnlyList<string>> demands,
            HashSet<string> seen)
        {
            if (!seen.Add(id))
            {
                return false;
            }

            foreach (var seat in seats)
            {
                if (!FitsSeat(DemandsOf(demands, id), seat))
                {
                    continue;
                }

                if (seat.EmployeeId.Length == 0 || Place(seats, seat.EmployeeId, demands, seen))
                {
                    seat.EmployeeId = id;
                    return true;
                }
            }

            return false;
        }

        private static void CoverBySwap(
            List<CashierSeat> seats,
            CashierSeat core,
            IReadOnlyDictionary<string, IReadOnlyList<string>> demands)
        {
            foreach (var other in seats)
            {
                var mover = other.EmployeeId;
                if (other == core || mover.Length == 0 || !FitsSeat(DemandsOf(demands, mover), core))
                {
                    continue;
                }

                for (var i = seats.Count - 1; i >= 0 && seats[i].Rank > 0; i--)
                {
                    var extra = seats[i].EmployeeId;
                    if (seats[i] != other && extra.Length > 0 && FitsSeat(DemandsOf(demands, extra), other))
                    {
                        core.EmployeeId = mover;
                        other.EmployeeId = extra;
                        seats[i].EmployeeId = "";
                        return;
                    }
                }
            }
        }

        private static void Assign(List<CashierSeat> seats, IReadOnlyList<RegisterShift> posted, List<string> free)
        {
            foreach (var seat in seats)
            {
                foreach (var shift in posted)
                {
                    if (SameSeat(seat, shift) && free.Remove(shift.EmployeeId))
                    {
                        seat.EmployeeId = shift.EmployeeId;
                        break;
                    }
                }
            }

            foreach (var seat in seats)
            {
                if (seat.EmployeeId.Length > 0)
                {
                    continue;
                }

                var pick = free.Count > 0 ? free[0] : "";
                foreach (var shift in posted)
                {
                    if (shift != null && shift.StartHour == seat.StartHour && free.Contains(shift.EmployeeId))
                    {
                        pick = shift.EmployeeId;
                        break;
                    }
                }

                if (pick.Length > 0)
                {
                    free.Remove(pick);
                    seat.EmployeeId = pick;
                }
                else if (seat.Rank == 0)
                {
                    // Doctrine 02: register #1 is covered before any extra register.
                    for (var i = seats.Count - 1; i >= 0 && seats[i].Rank > 0; i--)
                    {
                        if (seats[i].EmployeeId.Length > 0)
                        {
                            seat.EmployeeId = seats[i].EmployeeId;
                            seats[i].EmployeeId = "";
                            break;
                        }
                    }
                }
            }
        }

        // Keep staffed registers in place so a daily replan does not reshuffle the crew.
        private static List<string> RankRegisters(
            IReadOnlyList<RegisterBagStock> registers,
            IReadOnlyList<RegisterShift> posted)
        {
            var rows = new List<RegisterBagStock>();
            var held = new Dictionary<string, int>(StringComparer.Ordinal);
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in registers)
            {
                if (row == null || row.Id.Length == 0 || order.ContainsKey(row.Id))
                {
                    continue;
                }

                order[row.Id] = rows.Count;
                held[row.Id] = 0;
                rows.Add(row);
            }

            foreach (var shift in posted)
            {
                if (shift != null && shift.EmployeeId.Length > 0 && held.ContainsKey(shift.ItemId))
                {
                    held[shift.ItemId]++;
                }
            }

            rows.Sort((a, b) =>
            {
                var byHeld = held[b.Id].CompareTo(held[a.Id]);
                if (byHeld != 0)
                {
                    return byHeld;
                }

                var byBags = b.Bags.CompareTo(a.Bags);
                return byBags != 0 ? byBags : order[a.Id].CompareTo(order[b.Id]);
            });

            if (rows.Count > 1)
            {
                var bestId = BestRegister(registers);
                var best = rows.Find(row => row.Id == bestId);
                if (best != null && NeedsBagReseat(rows[0].Bags, best.Bags))
                {
                    rows.Remove(best);
                    rows.Insert(0, best);
                }
            }

            return rows.ConvertAll(row => row.Id);
        }

        private static int WindowPeak(IReadOnlyList<HourVisit> hours, ShiftWindow window)
        {
            var peak = 0;
            foreach (var hour in hours)
            {
                if (HourOnShift(hour.Hour, window.StartHour, window.EndHour) && hour.Customers > peak)
                {
                    peak = hour.Customers;
                }
            }

            return peak;
        }

        private static string ServedSpan(IReadOnlyList<HourVisit> hours)
        {
            var first = 24;
            var last = -1;
            foreach (var hour in hours)
            {
                if (hour.Customers > 0)
                {
                    first = Math.Min(first, hour.Hour);
                    last = Math.Max(last, hour.Hour);
                }
            }

            return last < 0 ? "none" : Span(first, last + 1);
        }

        private static bool Differs(List<CashierSeat> seats, IReadOnlyList<RegisterShift> posted)
        {
            var filled = 0;
            foreach (var seat in seats)
            {
                if (seat.EmployeeId.Length == 0)
                {
                    continue;
                }

                filled++;
                var found = false;
                foreach (var shift in posted)
                {
                    if (SameSeat(seat, shift) && shift.EmployeeId == seat.EmployeeId)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return true;
                }
            }

            return filled != posted.Count;
        }

        private static bool SameSeat(CashierSeat seat, RegisterShift? shift)
        {
            return shift != null
                && shift.ItemId == seat.RegisterId
                && shift.StartHour == seat.StartHour
                && shift.EndHour == seat.EndHour;
        }

        private static string Num(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
