using System;
using System.Collections.Generic;
using AI.Customers.CustomerEntries;
using Buildings;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class MarketingBridge
    {
        public static bool HasCampaign(string street, int number)
        {
            var registration = FindStore(street, number);
            if (registration?.marketingCampaigns == null)
            {
                return false;
            }

            foreach (var campaign in registration.marketingCampaigns)
            {
                if (campaign != null && campaign.enabled)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool Start(MarketingStartPick? pick)
        {
            if (pick == null || !pick.Started || pick.Street.Length == 0 || pick.Number <= 0)
            {
                return false;
            }

            var names = (pick.Type ?? "").Split('+');
            if (names.Length == 0)
            {
                return false;
            }

            var types = new List<MarketingTypeName>(names.Length);
            foreach (var name in names)
            {
                if (!TryType(name, out var type))
                {
                    return false;
                }

                types.Add(type);
            }

            var registration = FindStore(pick.Street, pick.Number);
            var agency = FindAgency() ?? registration?.Address;
            if (registration == null || agency == null)
            {
                return false;
            }

            try
            {
                LiveDump.ObserveDemand(registration);
                if (registration.marketingCampaigns == null)
                {
                    registration.marketingCampaigns = new List<MarketingCampaign>();
                }

                foreach (var type in types)
                {
                    MarketingCampaign? existing = null;
                    foreach (var campaign in registration.marketingCampaigns)
                    {
                        if (campaign != null
                            && campaign.agencyAddress == agency
                            && campaign.marketingTypeName == type)
                        {
                            existing = campaign;
                            break;
                        }
                    }

                    if (existing != null)
                    {
                        existing.enabled = true;
                    }
                    else
                    {
                        registration.marketingCampaigns.Add(new MarketingCampaign
                        {
                            agencyAddress = agency,
                            marketingTypeName = type,
                            enabled = true,
                        });
                    }
                }

                GameEvent.Invoke(GameIds.EventNewMarketing);
                BusinessHelper.UpdatePromotion(registration);
                LiveDump.ObserveDemand(registration);
                SaveGameManager.MarkChange();
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketingBridge.Start.1", "");
                return false;
            }
        }

        public static MarketingQuote QuoteLive(
            bool open,
            bool staffed,
            bool alreadyActive,
            string street,
            int number,
            int customers,
            decimal revenue)
        {
            var site = Read(street, number);
            if (!site.Found)
            {
                return new MarketingQuote("cliff", 0m, 0m);
            }

            return Marketing.QuoteSite(
                open,
                staffed,
                alreadyActive,
                site.SquareMeters,
                site.Traffic,
                site.ReachMultiplier,
                site.Strength,
                site.Peak,
                site.UsableCap,
                customers,
                revenue,
                site.PromotionBase);
        }

        public static MarketingStoreFacts FactsLive(
            string street,
            int number,
            bool open,
            bool staffed,
            bool alreadyActive,
            int customers,
            decimal revenue)
        {
            var site = Read(street, number);
            return new MarketingStoreFacts(
                street,
                number,
                open,
                staffed,
                alreadyActive,
                site.SquareMeters,
                site.Traffic,
                site.ReachMultiplier,
                site.Strength,
                site.Peak,
                site.UsableCap,
                customers,
                revenue,
                site.PromotionBase,
                site.PeakSrc,
                site.SpawnPeak,
                site.Promo);
        }

        public static MarketingStartPick ChooseLive(
            bool hasLoan,
            bool alreadyActive,
            string street,
            int number,
            bool open,
            bool staffed,
            int customers,
            decimal revenue)
        {
            var site = Read(street, number);
            if (!site.Found)
            {
                return Marketing.Choose(
                    hasLoan,
                    alreadyActive,
                    street,
                    number,
                    GameApi.Live(),
                    open,
                    staffed,
                    squareMeters: 0,
                    traffic: 0,
                    reachMultiplier: 1m,
                    strength: 0.5m,
                    peak: 0,
                    usableCap: 0,
                    customers,
                    revenue,
                    Marketing.PromotionBase);
            }

            return Marketing.Choose(
                hasLoan,
                alreadyActive,
                street,
                number,
                GameApi.Live(),
                open,
                staffed,
                site.SquareMeters,
                site.Traffic,
                site.ReachMultiplier,
                site.Strength,
                site.Peak,
                site.UsableCap,
                customers,
                revenue,
                site.PromotionBase,
                site.PeakSrc,
                site.SpawnPeak,
                site.Promo);
        }

        public static MarketingMissCount CountMisses(string localAppData)
        {
            var stores = new List<MarketingMissStore>();
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return MarketingMiss.Count(stores);
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration == null
                    || !registration.RentedByPlayer
                    || !MarketingMiss.CustomerStore(registration.businessTypeName))
                {
                    continue;
                }

                var peak = PeakRead(registration);
                var fitted = registration.customerCapacity;
                var buildingCap = BuildingCap(registration);
                if (fitted <= 0)
                {
                    fitted = buildingCap;
                }

                LiveDump.MarketingNightFacts(
                    registration,
                    current.Day - 1,
                    out var open,
                    out var staffed,
                    out var selling);
                var store = new MarketingMissStore(
                    registration.businessTypeName ?? "",
                    Promotion(registration),
                    peak.Peak,
                    fitted,
                    buildingCap,
                    peak.PeakSrc,
                    peak.HasCompletedHistory
                        ? MarketingMiss.ServedCap(
                            Place(registration),
                            current.Day - 1,
                            StaffedRegisterCap(registration, current.Day - 1))
                        : 0,
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    LiveDump.RunwaySkip(registration, ClosedSkip(registration, current.Day), current.Day),
                    selling,
                    staffed,
                    open);
                stores.Add(store);
                MarketingMiss.Record(localAppData, store, current.Day);
            }

            return MarketingMiss.Count(stores);
        }

        public static bool Stop(MarketingStopPick? pick)
        {
            if (pick == null || !pick.Stopped || pick.Street.Length == 0 || pick.Number <= 0)
            {
                return false;
            }

            var registration = FindStore(pick.Street, pick.Number);
            if (registration?.marketingCampaigns == null)
            {
                return false;
            }

            try
            {
                LiveDump.ObserveDemand(registration);
                registration.marketingCampaigns.Clear();
                BusinessHelper.UpdatePromotion(registration);
                LiveDump.ObserveDemand(registration);
                SaveGameManager.MarkChange();
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketingBridge.Stop.1", "");
                return false;
            }
        }

        private static MarketingSite Read(string street, int number)
        {
            try
            {
                var registration = FindStore(street, number);
                var building = registration?.Address == null ? null : BuildingHelper.GetBuilding(registration.Address);
                if (registration == null || building == null)
                {
                    return MarketingSite.Missing();
                }

                var size = BuildingSizeHelper.GetData(building);
                var kind = BuildingTypeHelper.GetData(building);
                var squareMeters = size == null ? 0 : size.squareMeters;
                var reach = kind == null ? 1m : (decimal)kind.marketingReachMultiplier;
                var strength = 0.5m;
                var neighborhood = registration.BuildingCached == null
                    ? ""
                    : registration.BuildingCached.Neighbourhood;
                if (!string.IsNullOrEmpty(neighborhood))
                {
                    var area = NeighborhoodHelper.GetData(neighborhood);
                    if (area != null)
                    {
                        strength = (decimal)area.marketingStrength;
                    }
                }

                var cap = registration.customerCapacity;
                if (cap <= 0 && size != null)
                {
                    cap = size.GetCustomerCapacity(building.BuildingType, building.BuildingVersion);
                }

                if (cap < 0)
                {
                    cap = 0;
                }

                var current = SaveGameManager.Current;
                var basis = Marketing.PromotionBase;
                if (current?.gameVariables != null && current.gameVariables.baseCustomerPromotionMultiplier > 0f)
                {
                    basis = (decimal)current.gameVariables.baseCustomerPromotionMultiplier;
                }

                var peak = PeakRead(registration);
                return new MarketingSite(
                    true,
                    squareMeters,
                    building.trafficIndex,
                    reach,
                    strength,
                    peak.Peak,
                    cap,
                    basis,
                    peak.PeakSrc,
                    peak.SpawnPeak,
                    Promotion(registration));
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketingBridge.Read.1", "");
                return MarketingSite.Missing();
            }
        }

        // Yesterday completed visits: BuildingRegistration.orderHistory[].hourReports
        // written by BusinessHelper.CreateDailyOrderHistory at day roll.
        // Spawn fallback uses CustomerEntriesCalculatorFactory.GetCustomersByHour
        // only when that completed day is missing.
        private static MarketingPeakRead PeakRead(BuildingRegistration registration)
        {
            var spawn = SpawnPeak(registration);
            var current = SaveGameManager.Current;
            var day = current == null ? 0 : current.Day;
            var hasCompleted = false;
            var hours = new List<HourVisit>();
            if (registration.orderHistory != null && day > 0)
            {
                foreach (var entry in registration.orderHistory)
                {
                    if (entry == null || entry.dayNumber != day - 1)
                    {
                        continue;
                    }

                    hasCompleted = true;
                    if (entry.hourReports != null)
                    {
                        foreach (var hour in entry.hourReports)
                        {
                            if (hour != null)
                            {
                                hours.Add(new HourVisit(hour.hour, hour.customers));
                            }
                        }
                    }

                    break;
                }
            }

            return MarketingPeak.Read(hasCompleted, hours, spawn);
        }

        private static int SpawnPeak(BuildingRegistration registration)
        {
            var calc = CustomerEntriesCalculatorFactory.GetCustomerEntriesCalculator(registration);
            var initial = calc.GetInitialCustomers();
            var day = TimeHelper.GetDayOfWeek();
            var peak = 0;
            for (var hour = 0; hour < 24; hour++)
            {
                var count = calc.GetCustomersByHour(hour, day, initial);
                if (count > peak)
                {
                    peak = count;
                }
            }

            return peak;
        }

        internal static void RememberServed(BuildingRegistration registration, int day)
        {
            MarketingMiss.RememberServed(Place(registration), day, StaffedRegisterCap(registration, day));
        }

        internal static bool HasRegisters(BuildingRegistration registration)
        {
            return Registers(registration).Count > 0;
        }

        internal static StoreSetup SetupOn(BuildingRegistration registration, int day)
        {
            var promo = Promotion(registration);
            var shifts = new List<RegisterShift>();
            var open = 24;
            var close = 0;
            var weekday = TimeHelper.GetDayOfWeek(day);
            foreach (var schedule in registration.scheduleDays ?? new List<ScheduleDay>())
            {
                if (schedule == null || schedule.day != weekday || !schedule.isOpen)
                {
                    continue;
                }

                foreach (var slot in schedule.openingHourSlots ?? new List<OpeningHourSlot>())
                {
                    if (slot != null)
                    {
                        open = Math.Min(open, slot.startingHour);
                        close = Math.Max(close, slot.endingHour);
                    }
                }

                foreach (var shift in schedule.workShifts ?? new List<WorkShift>())
                {
                    if (shift != null)
                    {
                        shifts.Add(new RegisterShift(shift.itemInstanceId, shift.employeeId, shift.startingHour, shift.endingHour));
                    }
                }
            }

            return DemandProjection.SetupOf(
                Registers(registration),
                shifts,
                registration.customerCapacity,
                promo,
                close > open ? open : 0,
                close > open ? close : 0);
        }

        private static List<RegisterSeat> Registers(BuildingRegistration registration)
        {
            var registers = new List<RegisterSeat>();
            if (registration.itemInstances == null)
            {
                return registers;
            }

            foreach (var item in registration.itemInstances.Values)
            {
                if (item?.ItemCached != null
                    && item.ItemCached.addedCustomersPerHour > 0
                    && ItemTypeBridge.IsPointOfSale(item))
                {
                    registers.Add(new RegisterSeat(item.id, item.ItemCached.addedCustomersPerHour));
                }
            }

            return registers;
        }

        private static string Place(BuildingRegistration registration)
        {
            return (registration.StreetName ?? "") + " " + registration.StreetNumber;
        }

        private static string ClosedSkip(BuildingRegistration registration, int day)
        {
            if (registration.scheduleDays == null || day <= 1)
            {
                return "";
            }

            var today = TimeHelper.GetDayOfWeek(day);
            var yesterday = TimeHelper.GetDayOfWeek(day - 1);
            var anyOpen = false;
            var openToday = false;
            var openYesterday = false;
            foreach (var schedule in registration.scheduleDays)
            {
                if (schedule == null || !schedule.isOpen)
                {
                    continue;
                }

                anyOpen = true;
                openToday |= schedule.day == today;
                openYesterday |= schedule.day == yesterday;
            }

            // A store with no open weekday is not on a scheduled day off.
            return anyOpen ? MarketingMiss.ClosedSkip(openToday, openYesterday) : "";
        }

        // GetItemsSortedByCapacity(requireEmployee) only reads the current hour of
        // today, so read the shifts posted for the day the visits came from.
        // Availability today is ignored: those shifts already served yesterday.
        internal static int StaffedRegisterCap(BuildingRegistration registration, int day)
        {
            try
            {
                if (registration.itemInstances == null || registration.scheduleDays == null || day <= 0)
                {
                    return 0;
                }

                var registers = new List<RegisterSeat>();
                foreach (var item in registration.itemInstances.Values)
                {
                    if (item?.ItemCached != null
                        && item.ItemCached.addedCustomersPerHour > 0
                        && ItemTypeBridge.IsPointOfSale(item))
                    {
                        registers.Add(new RegisterSeat(item.id, item.ItemCached.addedCustomersPerHour));
                    }
                }

                if (registers.Count == 0)
                {
                    return 0;
                }

                var weekday = TimeHelper.GetDayOfWeek(day);
                var shifts = new List<RegisterShift>();
                foreach (var schedule in registration.scheduleDays)
                {
                    if (schedule?.workShifts == null || schedule.day != weekday)
                    {
                        continue;
                    }

                    foreach (var shift in schedule.workShifts)
                    {
                        if (shift != null)
                        {
                            shifts.Add(new RegisterShift(
                                shift.itemInstanceId,
                                shift.employeeId,
                                shift.startingHour,
                                shift.endingHour));
                        }
                    }
                }

                return MarketingMiss.StaffedRegisterCap(registers, shifts);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketingBridge.StaffedRegisterCap.1", "");
                return 0;
            }
        }

        private static int Promotion(BuildingRegistration registration)
        {
            return registration.promotion == null ? 0 : registration.promotion.total;
        }

        private static int BuildingCap(BuildingRegistration registration)
        {
            var building = registration.Address == null ? null : BuildingHelper.GetBuilding(registration.Address);
            if (building == null)
            {
                return 0;
            }

            var size = BuildingSizeHelper.GetData(building);
            if (size == null)
            {
                return 0;
            }

            return size.GetCustomerCapacity(building.BuildingType, building.BuildingVersion);
        }

        private sealed class MarketingSite
        {
            public MarketingSite(
                bool found,
                int squareMeters,
                int traffic,
                decimal reachMultiplier,
                decimal strength,
                int peak,
                int usableCap,
                decimal promotionBase,
                string peakSrc = "",
                int spawnPeak = 0,
                int promo = 0)
            {
                Found = found;
                SquareMeters = squareMeters;
                Traffic = traffic;
                ReachMultiplier = reachMultiplier;
                Strength = strength;
                Peak = peak;
                UsableCap = usableCap;
                PromotionBase = promotionBase;
                PeakSrc = peakSrc ?? "";
                SpawnPeak = spawnPeak;
                Promo = promo;
            }

            public bool Found { get; }

            public int SquareMeters { get; }

            public int Traffic { get; }

            public decimal ReachMultiplier { get; }

            public decimal Strength { get; }

            public int Peak { get; }

            public int UsableCap { get; }

            public decimal PromotionBase { get; }

            public string PeakSrc { get; }

            public int SpawnPeak { get; }

            public int Promo { get; }

            public static MarketingSite Missing()
            {
                return new MarketingSite(false, 0, 0, 1m, 0.5m, 0, 0, Marketing.PromotionBase);
            }
        }

        private static BuildingRegistration? FindStore(string street, int number)
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration?.Address == null
                    || !registration.RentedByPlayer
                    || registration.Address.streetName != street
                    || registration.Address.streetNumber != number)
                {
                    continue;
                }

                return registration;
            }

            return null;
        }

        private static Address? FindAgency()
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration?.Address == null || registration.BuildingCached?.SpecialService == null)
                {
                    continue;
                }

                if (registration.BuildingCached.SpecialService.settings is MarketingAgencySettings)
                {
                    return registration.Address;
                }
            }

            return null;
        }

        private static bool TryType(string name, out MarketingTypeName type)
        {
            type = MarketingTypeName.None;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            try
            {
                type = (MarketingTypeName)Enum.Parse(typeof(MarketingTypeName), name, ignoreCase: false);
                return type != MarketingTypeName.None;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketingBridge.TryType.1", "");
                return false;
            }
        }
    }
}
