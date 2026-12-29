using System;
using System.Collections.Generic;
using System.Globalization;
using BigAmbitions.Items;
using Entities;
using Extensions;
using Helpers;

namespace ChaoticCEO
{
    // 10.6a.4e. After load, log the flagship spawn facts and restaff today's
    // register even when the player is outside.
    public static partial class FlagshipOpenBridge
    {
        public static string? Live(string localAppData, GameInstance current)
        {
            return Live(localAppData, current, current == null ? -1 : current.Hour);
        }

        public static string? Live(string localAppData, GameInstance current, int hour)
        {
            if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            string? last = null;
            foreach (var building in current.BuildingRegistrations)
            {
                var store = building as BuildingRegistration;
                if (store == null || !IsFlagship(store))
                {
                    continue;
                }

                last = Cover(localAppData, current.Day, hour, store) ?? last;
            }

            return last;
        }

        private static string? Cover(string localAppData, int day, int hour, BuildingRegistration store)
        {
            try
            {
                var today = BuildingHelper.GetTodaySchedule(store);
                var openToday = today != null && today.isOpen && !store.temporarilyClosed;
                var cashierBefore = TodayCashier(store);
                // The single-seat bootstrap wipes every register, so it runs only
                // when the store has no available cashier of its own.
                var crewed = HasAvailableCrew(store);
                var scheduleValid = crewed || FlagshipScheduleValid(store, cashierBefore);
                var restaffed = false;
                if (!crewed
                    && FlagshipOpen.RestaffBeforeOpenLatch()
                    && FlagshipOpen.NeedsRemoteRestaff(true, openToday, cashierBefore, scheduleValid))
                {
                    var pick = new CashierPick(
                        true,
                        Cashier.RoleName,
                        Cashier.Skill,
                        Cashier.GiftType,
                        store.StreetName ?? "",
                        store.StreetNumber,
                        GameApi.Live().Call("hire"),
                        GameApi.Live().Call("cashier"));
                    MarketingBridge.RememberServed(store, day - 1);
                    LiveDump.ObserveDemand(store);
                    if (!CashierBridge.LiveRemote(store, pick, out var miss, out var plan, out var employeeId))
                    {
                        Cashier.Missed(localAppData, pick, day, miss);
                    }
                    else
                    {
                        restaffed = true;
                        RemoteCashier.Note(
                            localAppData,
                            new BuildingRent(store.StreetName ?? "", store.StreetNumber, true, ""),
                            day,
                            plan,
                            employeeId);
                    }
                }

                if (openToday)
                {
                    _openSeats = 0;
                    StaffCashiers(localAppData, day, hour, store);
                    today = BuildingHelper.GetTodaySchedule(store);
                }

                var cashierAfter = openToday ? TodayCashier(store) : cashierBefore;
                var cashier = FlagshipOpen.OpenCashier(cashierBefore, restaffed || openToday, cashierAfter);
                var bags = BagCounts(store);
                return FlagshipOpen.Record(
                    localAppData,
                    day,
                    store.StreetName ?? "",
                    store.StreetNumber,
                    store.AreAllRequirementsMet(),
                    ShowcaseStock(store),
                    cashier,
                    Hours(today),
                    LivePrice(store),
                    bags.RegBags,
                    bags.TotalBags,
                    hour,
                    OpenHour(today));
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "FlagshipOpenBridge.Cover.1", "");
                return null;
            }
        }

        private static bool TodayCashier(BuildingRegistration store)
        {
            var registers = RegisterIds(store);
            if (registers.Count == 0)
            {
                return false;
            }

            var today = BuildingHelper.GetTodaySchedule(store);
            if (today?.workShifts == null)
            {
                return false;
            }

            var hours = OpenProbeHours(today);
            foreach (var registerId in registers)
            {
                var hoursAvailable = new List<int>();
                foreach (var hour in hours)
                {
                    // Helpers.EmployeeHelper.GetEmployeeAtStationAndHour matches
                    // today's station shift and EmployeeInstance.IsEmployeeAvailable.
                    var employee = EmployeeHelper.GetEmployeeAtStationAndHour(store, registerId, hour);
                    if (employee == null || string.IsNullOrEmpty(employee.id))
                    {
                        continue;
                    }

                    var live = EmployeeHelper.GetEmployeeById(employee.id, showError: false);
                    if (!FlagshipOpen.CashierAvailable(
                        live != null,
                        live != null && live.IsEmployeeAvailable(),
                        true))
                    {
                        continue;
                    }

                    hoursAvailable.Add(hour);
                }

                if (FlagshipOpen.AvailableOnOpenHours(
                    SaveGameManager.Current != null ? SaveGameManager.Current.Hour : 0,
                    FlagshipOpen.StartHour,
                    FlagshipOpen.CloseHour,
                    hoursAvailable))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool FlagshipScheduleValid(BuildingRegistration store, bool cashierAvailable)
        {
            var registers = new HashSet<string>(RegisterIds(store), StringComparer.Ordinal);
            var today = BuildingHelper.GetTodaySchedule(store);
            if (today?.workShifts == null || registers.Count == 0)
            {
                return false;
            }

            var staffed = new HashSet<string>(StringComparer.Ordinal);
            var liveCashiers = new HashSet<string>(StringComparer.Ordinal);
            var startHour = -1;
            var endHour = -1;
            var stale = 0;
            foreach (var shift in today.workShifts)
            {
                if (shift == null
                    || string.IsNullOrEmpty(shift.itemInstanceId)
                    || !registers.Contains(shift.itemInstanceId))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(shift.employeeId))
                {
                    stale++;
                    continue;
                }

                var live = EmployeeHelper.GetEmployeeById(shift.employeeId, showError: false);
                if (live == null || !live.IsEmployeeAvailable())
                {
                    stale++;
                    continue;
                }

                staffed.Add(shift.itemInstanceId);
                liveCashiers.Add(shift.employeeId);
                if (startHour < 0)
                {
                    startHour = shift.startingHour;
                    endHour = shift.endingHour;
                }
                else if (shift.startingHour != startHour || shift.endingHour != endHour)
                {
                    stale++;
                }
            }

            if (!cashierAvailable)
            {
                return false;
            }

            return FlagshipOpen.FlagshipScheduleValid(
                staffed.Count,
                startHour,
                endHour,
                stale,
                liveCashiers.Count);
        }

        private static List<int> OpenProbeHours(ScheduleDay today)
        {
            var hours = new List<int>();
            if (today.openingHourSlots != null)
            {
                foreach (var slot in today.openingHourSlots)
                {
                    if (slot == null)
                    {
                        continue;
                    }

                    var start = slot.startingHour < FlagshipOpen.StartHour
                        ? FlagshipOpen.StartHour
                        : slot.startingHour;
                    var end = slot.endingHour > FlagshipOpen.CloseHour
                        ? FlagshipOpen.CloseHour
                        : slot.endingHour;
                    for (var hour = start; hour < end; hour++)
                    {
                        if (!hours.Contains(hour))
                        {
                            hours.Add(hour);
                        }
                    }
                }
            }

            if (hours.Count == 0)
            {
                for (var hour = FlagshipOpen.StartHour; hour < FlagshipOpen.CloseHour; hour++)
                {
                    hours.Add(hour);
                }
            }

            return hours;
        }

        private static List<string> RegisterIds(BuildingRegistration store)
        {
            var ids = new List<string>();
            if (store.itemInstances == null)
            {
                return ids;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item == null || string.IsNullOrEmpty(item.id))
                {
                    continue;
                }

                if (ItemTypeBridge.IsPointOfSale(item)
                    || (item.itemName != null
                        && item.itemName.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    ids.Add(item.id);
                }
            }

            return ids;
        }

        private static BagRead BagCounts(BuildingRegistration store)
        {
            var registers = RegisterIds(store);
            var stock = new List<RegisterBagStock>();
            var total = 0;
            foreach (var id in registers)
            {
                var bags = RegisterBags(store, id);
                stock.Add(new RegisterBagStock(id, bags));
                total += bags;
            }

            var bestId = FlagshipOpen.BestRegister(stock);
            var best = 0;
            foreach (var row in stock)
            {
                if (row.Id == bestId)
                {
                    best = row.Bags;
                    break;
                }
            }

            return new BagRead(StaffedRegisterBags(store, registers), total, best);
        }

        private static int StaffedRegisterBags(BuildingRegistration store, IReadOnlyList<string> registers)
        {
            var today = BuildingHelper.GetTodaySchedule(store);
            if (today?.workShifts == null)
            {
                return 0;
            }

            foreach (var shift in today.workShifts)
            {
                if (shift == null || string.IsNullOrEmpty(shift.itemInstanceId))
                {
                    continue;
                }

                foreach (var registerId in registers)
                {
                    if (registerId == shift.itemInstanceId)
                    {
                        return RegisterBags(store, registerId);
                    }
                }
            }

            return 0;
        }

        private static int RegisterBags(BuildingRegistration store, string registerId)
        {
            if (store.itemInstances == null || string.IsNullOrEmpty(registerId))
            {
                return 0;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item == null || item.id != registerId)
                {
                    continue;
                }

                var stock = item.GetStockInstance();
                return stock == null || stock.amount < 0 ? 0 : stock.amount;
            }

            return 0;
        }

        private sealed class BagRead
        {
            public BagRead(int regBags, int totalBags, int bestBags)
            {
                RegBags = regBags;
                TotalBags = totalBags;
                BestBags = bestBags;
            }

            public int RegBags { get; }

            public int TotalBags { get; }

            public int BestBags { get; }
        }

        private static int ShowcaseStock(BuildingRegistration store)
        {
            var total = 0;
            if (store.itemInstances == null)
            {
                return total;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item?.ItemCached == null
                    || (item.ItemCached.type & ItemType.ShowcaseShelf) == 0)
                {
                    continue;
                }

                var stock = item.GetStockInstance();
                if (stock != null && stock.amount > 0)
                {
                    total += stock.amount;
                }
            }

            return total;
        }

        private static int OpenHour(ScheduleDay? today)
        {
            if (today?.openingHourSlots == null)
            {
                return FlagshipOpen.StartHour;
            }

            foreach (var slot in today.openingHourSlots)
            {
                if (slot != null)
                {
                    return slot.startingHour;
                }
            }

            return FlagshipOpen.StartHour;
        }

        private static string Hours(ScheduleDay? today)
        {
            if (today?.openingHourSlots == null || today.openingHourSlots.Count == 0)
            {
                return "";
            }

            var parts = new List<string>();
            foreach (var slot in today.openingHourSlots)
            {
                if (slot == null)
                {
                    continue;
                }

                parts.Add(
                    slot.startingHour.ToString(CultureInfo.InvariantCulture)
                    + "-"
                    + slot.endingHour.ToString(CultureInfo.InvariantCulture));
            }

            return string.Join(",", parts);
        }

        private static decimal LivePrice(BuildingRegistration store)
        {
            if (store.retailPrices == null)
            {
                return 0m;
            }

            foreach (var row in store.retailPrices)
            {
                if (row != null && row.price > 0f)
                {
                    return Convert.ToDecimal(row.price, CultureInfo.InvariantCulture);
                }
            }

            return 0m;
        }
    }
}
