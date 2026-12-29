using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    // 10.5-rb.2 / 14.9.7. Live second register and second cashier after
    // yesterday peak customers reach 85% of register throughput.
    public static class RegisterScaleBridge
    {
        public static string? Live(string localAppData, GameInstance current, int stage)
        {
            if (current?.BuildingRegistrations == null
                || string.IsNullOrEmpty(localAppData)
                || stage < Stage.Scale)
            {
                return null;
            }

            string? last = null;
            foreach (var building in current.BuildingRegistrations)
            {
                var store = building as BuildingRegistration;
                // 10.6a.4j: the flagship crew planner staffs its own placed registers.
                if (store == null
                    || !store.RentedByPlayer
                    || store.temporarilyClosed
                    || FlagshipOpenBridge.IsFlagship(store))
                {
                    continue;
                }

                last = Consider(localAppData, current, store, stage) ?? last;
            }

            return last;
        }

        public static int CashierKeep(GameInstance current, int stage)
        {
            var keep = 1;
            if (current?.BuildingRegistrations == null)
            {
                return keep;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var store = building as BuildingRegistration;
                if (store == null || !store.RentedByPlayer)
                {
                    continue;
                }

                var registers = RegisterCount(store);
                var throughput = Throughput(store);
                var peak = PeakYesterday(store, current.Day);
                var buildingCap = store.customerCapacity;
                var add = RegisterScale.ShouldAdd(stage, peak, throughput, buildingCap);
                var row = RegisterScale.CashierKeep(registers, add, peak);
                if (row > keep)
                {
                    keep = row;
                }
            }

            return keep;
        }

        private static string? Consider(
            string localAppData,
            GameInstance current,
            BuildingRegistration store,
            int stage)
        {
            try
            {
                var registers = RegisterCount(store);
                if (registers <= 0)
                {
                    return null;
                }

                var throughput = Throughput(store);
                var peak = PeakYesterday(store, current.Day);
                var buildingCap = store.customerCapacity > 0
                    ? store.customerCapacity
                    : 0;
                if (!RegisterScale.ShouldAdd(stage, peak, throughput, buildingCap))
                {
                    return null;
                }

                if (!PlaceRegister(store))
                {
                    return null;
                }

                HireCashier(localAppData, store);
                BusinessHelper.UpdateCustomerCapacity(store);
                var nextRegisters = RegisterCount(store);
                return RegisterScale.RecordAdd(
                    localAppData,
                    current.Day,
                    store.StreetName ?? "",
                    store.StreetNumber,
                    peak,
                    throughput,
                    nextRegisters,
                    RegisterScale.CashierKeep(nextRegisters, shouldAdd: false, peakHourly: peak));
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "RegisterScaleBridge.Consider.1", store.StreetName ?? "");
                return null;
            }
        }

        private static int RegisterCount(BuildingRegistration store)
        {
            var count = 0;
            if (store.itemInstances == null)
            {
                return 0;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item != null && RegisterScale.CapEach(item.itemName) > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static int Throughput(BuildingRegistration store)
        {
            var total = 0;
            if (store.itemInstances == null)
            {
                return 0;
            }

            foreach (var item in store.itemInstances.Values)
            {
                if (item != null)
                {
                    total += RegisterScale.CapEach(item.itemName);
                }
            }

            return total;
        }

        private static int PeakYesterday(BuildingRegistration store, int day)
        {
            var peak = 0;
            if (store.orderHistory == null)
            {
                return 0;
            }

            foreach (var entry in store.orderHistory)
            {
                if (entry == null || entry.dayNumber != day - 1 || entry.hourReports == null)
                {
                    continue;
                }

                foreach (var hour in entry.hourReports)
                {
                    if (hour != null && hour.customers > peak)
                    {
                        peak = hour.customers;
                    }
                }
            }

            return peak;
        }

        private static bool PlaceRegister(BuildingRegistration store)
        {
            var price = ItemHelper.GetPrice(RegisterScale.RegisterItem, store);
            var info = new TransactionInfo(
                "ba:transaction_itempurchase",
                new Dictionary<string, string> { { "itemSoldInfo", RegisterScale.RegisterItem } },
                isTaxDeductible: false);
            if (!GameManager.ChangeMoneySafe(-price, info, null, null, force: false, showNotification: true))
            {
                return false;
            }

            var placed = ItemHelper.InitializeNewInstance(RegisterScale.RegisterItem);
            if (placed == null)
            {
                GameManager.ChangeMoneySafe(price, info);
                return false;
            }

            placed.position = Seat(store);
            placed.yRotation = 0f;
            store.AddItemInstanceToBuilding(placed);
            SaveGameManager.MarkChange();
            return true;
        }

        private static SerializableVector3 Seat(BuildingRegistration store)
        {
            if (store.itemInstances != null)
            {
                foreach (var item in store.itemInstances.Values)
                {
                    if (item != null && RegisterScale.CapEach(item.itemName) > 0)
                    {
                        return new SerializableVector3(item.position.x + 1.5f, item.position.y, item.position.z);
                    }
                }
            }

            return new SerializableVector3(0f, 0f, 0f);
        }

        private static void HireCashier(string localAppData, BuildingRegistration store)
        {
            var registers = RegisterIds(store);
            if (registers.Count == 0)
            {
                return;
            }

            var target = registers[registers.Count - 1];
            var hired = AgencyHireBridge.Claim(localAppData, store, Cashier.Skill, target);
            if (hired == null)
            {
                AgencyHireBridge.Ready(localAppData, store, Cashier.Skill, target, out _, 1);
                return;
            }

            if (hired.characterData != null && string.IsNullOrEmpty(hired.characterData.name))
            {
                hired.characterData.name = Cashier.RoleName;
            }

            hired.assignedAddress = store.Address;
            if (store.scheduleDays == null)
            {
                return;
            }

            foreach (var day in store.scheduleDays)
            {
                if (day?.workShifts == null || !day.isOpen)
                {
                    continue;
                }

                day.AddWorkShift(new WorkShift
                {
                    startingHour = 8,
                    endingHour = 16,
                    employeeId = hired.id,
                    itemInstanceId = target,
                    type = WorkShiftType.Default,
                });
            }

            hired.UpdateWeeklyHoursAndDays(store.scheduleDays);
            hired.UpdateAssignedWorkStationItems();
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
                if (item != null
                    && RegisterScale.CapEach(item.itemName) > 0
                    && !string.IsNullOrEmpty(item.id))
                {
                    ids.Add(item.id);
                }
            }

            return ids;
        }
    }
}
