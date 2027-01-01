using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public sealed class RegisterSeat
    {
        public RegisterSeat(string? id, int customersPerHour)
        {
            Id = id ?? "";
            CustomersPerHour = customersPerHour;
        }

        public string Id { get; }

        public int CustomersPerHour { get; }
    }

    public sealed class RegisterShift
    {
        public RegisterShift(string? itemId, string? employeeId, int startHour, int endHour)
        {
            ItemId = itemId ?? "";
            EmployeeId = employeeId ?? "";
            StartHour = startHour;
            EndHour = endHour;
        }

        public string ItemId { get; }

        public string EmployeeId { get; }

        public int StartHour { get; }

        public int EndHour { get; }
    }

    public sealed class MarketingMissStore
    {
        public MarketingMissStore(
            string businessType,
            int promo,
            int peak,
            int fitted,
            int building,
            string peakSrc,
            int staffedRegisters = 0,
            string street = "",
            int number = 0,
            string closed = "",
            bool selling = true,
            bool staffed = true,
            bool open = true)
        {
            Closed = closed ?? "";
            BusinessType = businessType ?? "";
            Promo = promo;
            Peak = peak;
            Fitted = fitted;
            Building = building;
            PeakSrc = peakSrc ?? "";
            StaffedRegisters = staffedRegisters;
            Street = street ?? "";
            Number = number;
            Selling = selling;
            Staffed = staffed;
            Open = open;
        }

        public string BusinessType { get; }

        public int Promo { get; }

        public int Peak { get; }

        public int Fitted { get; }

        public int Building { get; }

        public string PeakSrc { get; }

        public int StaffedRegisters { get; }

        public string Street { get; }

        public int Number { get; }

        public string Closed { get; }

        public bool Selling { get; }

        public bool Staffed { get; }

        public bool Open { get; }

        public int Usable
        {
            get
            {
                return MarketingMiss.Usable(Fitted, Building, StaffedRegisters);
            }
        }
    }

    public sealed class MarketingMissCount
    {
        public MarketingMissCount(int floor, int cap)
        {
            Floor = floor;
            Cap = cap;
        }

        public int Floor { get; }

        public int Cap { get; }
    }

    // 10.6a.4i. Doctrine 07: fail health.check on mktMissFloor.
    // mktMissCap is the under-capacity screen and does not fail the night check.
    public static class MarketingMiss
    {
        private static readonly Dictionary<string, int> Served =
            new Dictionary<string, int>(StringComparer.Ordinal);

        // 10.6a.4j. Doctrine 01 never launches on a closed store-day, and the day
        // after a scheduled closure has no completed visits to judge.
        public static string ClosedSkip(bool openToday, bool openYesterday)
        {
            if (!openToday)
            {
                return "closed_today";
            }

            return openYesterday ? "" : "closed_yesterday";
        }

        // Doctrine 07: a campaign waiting on its pre-sized import is not a miss
        // until that import's truck has arrived.
        public static string RunwaySkip(string? closed, int queuedPromo, int untilDay, int day)
        {
            if (!string.IsNullOrEmpty(closed))
            {
                return closed!;
            }

            return queuedPromo > 0 && day < untilDay ? DemandProjection.SupplyRunwayReason : "";
        }

        // Doctrine 01: never launch on a closed, unstaffed, or zero-sales store-day.
        // A selling yesterday already proved the door opened and served customers.
        public static string EligibleSkip(string? prior, bool open, bool staffed, bool selling)
        {
            if (!string.IsNullOrEmpty(prior))
            {
                return prior!;
            }

            if (selling)
            {
                return "";
            }

            if (!open)
            {
                return "g1";
            }

            if (!staffed)
            {
                return "g3";
            }

            return "zero_sales";
        }

        // Night miss scores yesterday. Register stores use the served-register
        // snapshot, not whether a cashier is on duty at this hour.
        public static bool NightStaffed(bool hasRegisters, int servedCap, bool liveStaffed)
        {
            return hasRegisters ? servedCap > 0 : liveStaffed;
        }

        // Campaign G3 for a register store is today's posted register cover, not
        // the live hour after a single shift ends.
        public static bool DayStaffed(bool hasRegisters, int todayRegisterCap, bool liveStaffed)
        {
            return hasRegisters ? todayRegisterCap > 0 : liveStaffed;
        }

        public static string SkipReason(MarketingMissStore? store)
        {
            if (store == null)
            {
                return "";
            }

            return EligibleSkip(store.Closed, store.Open, store.Staffed, store.Selling);
        }

        // The weekly schedule is rewritten before the night check reads it, so
        // keep the capacity that actually served that day's visits.
        public static void RememberServed(string? place, int day, int cap)
        {
            var key = ServedKey(place, day);
            if (!Served.ContainsKey(key))
            {
                Served[key] = cap;
            }
        }

        public static int ServedCap(string? place, int day, int live)
        {
            return Served.TryGetValue(ServedKey(place, day), out var cap) ? cap : live;
        }

        public static void Reset()
        {
            Served.Clear();
        }

        private static string ServedKey(string? place, int day)
        {
            return (place ?? "") + "\n" + Text(day);
        }

        public static bool CustomerStore(string? businessType)
        {
            return businessType != BusinessTypes.Headquarters
                && businessType != BusinessTypes.Factory
                && businessType != BusinessTypes.Warehouse
                && !string.IsNullOrEmpty(businessType);
        }

        // Customers per hour the staffed registers can serve in the day's busiest
        // staffed hour. RetailBusinessSimulator.GetMaxCustomerCapacityThisHour counts
        // a register only while an employee is on it. 0 means no register was staffed.
        public static int StaffedRegisterCap(
            IReadOnlyList<RegisterSeat>? registers,
            IReadOnlyList<RegisterShift>? shifts)
        {
            if (registers == null || shifts == null || registers.Count == 0 || shifts.Count == 0)
            {
                return 0;
            }

            var best = 0;
            for (var hour = 0; hour < 24; hour++)
            {
                var total = 0;
                foreach (var register in registers)
                {
                    if (register != null
                        && register.Id.Length > 0
                        && register.CustomersPerHour > 0
                        && StaffedAt(register.Id, shifts, hour))
                    {
                        total += register.CustomersPerHour;
                    }
                }

                if (total > best)
                {
                    best = total;
                }
            }

            return best;
        }

        // Doctrine 07: keep fitted capacity unless staffed registers are tighter.
        public static int Usable(int fitted, int building, int staffedRegisters)
        {
            var usable = fitted > 0 ? fitted : building;
            if (staffedRegisters > 0 && (usable <= 0 || staffedRegisters < usable))
            {
                return staffedRegisters;
            }

            return usable;
        }

        public static bool IsFloorMiss(int promo, int peak, int usable)
        {
            return promo < Marketing.Cliff && peak < MarketingPeak.Floor90(usable);
        }

        public static bool IsCapMiss(int promo, int peak, int fitted, int building)
        {
            var cap = fitted;
            if (building > 0 && (cap <= 0 || building < cap))
            {
                cap = building;
            }

            return promo < Marketing.Cliff && cap > 0 && peak < cap;
        }

        public static MarketingMissCount Count(IReadOnlyList<MarketingMissStore>? stores)
        {
            var floor = 0;
            var cap = 0;
            if (stores == null)
            {
                return new MarketingMissCount(0, 0);
            }

            foreach (var store in stores)
            {
                if (!Counted(store) || SkipReason(store).Length > 0)
                {
                    continue;
                }

                if (IsFloorMiss(store.Promo, store.Peak, store.Usable))
                {
                    floor++;
                }

                if (IsCapMiss(store.Promo, store.Peak, store.Fitted, store.Building))
                {
                    cap++;
                }
            }

            return new MarketingMissCount(floor, cap);
        }

        // Names each store behind mktMissFloor, and each store whose floor
        // staffed registers lowered.
        public static string Record(string localAppData, MarketingMissStore? store, int day)
        {
            if (store == null || !Counted(store))
            {
                return "";
            }

            var usable = store.Usable;
            var miss = IsFloorMiss(store.Promo, store.Peak, usable);
            if (!miss && usable == Usable(store.Fitted, store.Building, 0))
            {
                return "";
            }

            var skip = SkipReason(store);
            var skipped = skip.Length > 0;
            miss = miss && !skipped;

            var line = "marketing.usable version=" + LoadLog.Version
                + " day=" + Text(day)
                + " street=" + store.Street
                + " number=" + Text(store.Number)
                + " promo=" + Text(store.Promo)
                + " peak=" + Text(store.Peak)
                + " floor90=" + Text(MarketingPeak.Floor90(usable))
                + " usable=" + Text(usable)
                + " staffed=" + Text(store.StaffedRegisters)
                + " fitted=" + Text(store.Fitted)
                + " miss=" + (miss ? "true" : "false")
                + (skipped ? " skip=" + skip : "");
            if (!string.IsNullOrEmpty(localAppData))
            {
                LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
            }

            return line;
        }

        private static bool Counted(MarketingMissStore? store)
        {
            // Spawn fallback is not proof of completed visits.
            return store != null
                && CustomerStore(store.BusinessType)
                && store.PeakSrc == MarketingPeak.Actual;
        }

        private static bool StaffedAt(string id, IReadOnlyList<RegisterShift> shifts, int hour)
        {
            foreach (var shift in shifts)
            {
                if (shift != null
                    && shift.EmployeeId.Length > 0
                    && hour >= shift.StartHour
                    && hour < shift.EndHour
                    && string.Equals(shift.ItemId, id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
