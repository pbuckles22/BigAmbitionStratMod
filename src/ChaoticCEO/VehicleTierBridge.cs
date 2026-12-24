using System;
using System.Collections.Generic;
using Entities;
using Helpers;
using Vehicles.VehicleTypes;

namespace ChaoticCEO
{
    public static class VehicleTierBridge
    {
        private static int _repairDay;

        public static void Reset()
        {
            _repairDay = 0;
        }

        public static void Hire(string localAppData, Warehouse warehouse, bool warehouseFitted)
        {
            if (warehouse == null || warehouse.vehicleSlots == null)
            {
                return;
            }

            var slots = warehouse.vehicleSlots.Count;
            var hired = CountHired(warehouse);
            if (!VehicleTier.ShouldHire(warehouseFitted, hired, slots))
            {
                return;
            }

            var need = slots - hired;
            AgencyHireBridge.Ready(
                localAppData,
                warehouse,
                VehicleTier.DriverSkill,
                "wh-driver",
                out _,
                need);
            AgencyHireBridge.Claim(localAppData, warehouse, VehicleTier.DriverSkill, "wh-driver");
        }

        public static int CountHired(Warehouse? warehouse)
        {
            var count = 0;
            var current = SaveGameManager.Current;
            if (warehouse?.Address == null || current?.EmployeeInstances == null)
            {
                return count;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(VehicleTier.DriverSkill)
                    || !SameAddress(employee.assignedAddress, warehouse))
                {
                    continue;
                }

                count++;
            }

            return count;
        }

        public static float NextDriverSkill(Warehouse? warehouse)
        {
            var driver = NextDriver(warehouse, "");
            var free = driver == null ? 0f : driver.GetSkillValue(VehicleTier.DriverSkill);
            return VehicleTier.OrderSkill(free, SeatedSkill(warehouse));
        }

        private static float SeatedSkill(Warehouse? warehouse)
        {
            var best = 0f;
            if (warehouse?.vehicleSlots == null)
            {
                return best;
            }

            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot == null || string.IsNullOrEmpty(slot.employeeDriverId))
                {
                    continue;
                }

                var driver = EmployeeHelper.GetEmployeeById(slot.employeeDriverId, showError: false);
                if (driver == null)
                {
                    continue;
                }

                var skill = driver.GetSkillValue(VehicleTier.DriverSkill);
                if (skill > best)
                {
                    best = skill;
                }
            }

            return best;
        }

        public static string NextVehicleType(Warehouse? warehouse)
        {
            return VehicleTier.Pick(NextDriverSkill(warehouse));
        }

        public static void Seat(string localAppData, GameInstance current, Warehouse warehouse)
        {
            if (current == null || warehouse?.vehicleSlots == null)
            {
                return;
            }

            var key = WarehouseFill.Key(
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
            var index = 1;
            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot == null)
                {
                    index++;
                    continue;
                }

                var vehicle = FindVehicle(current, slot.vehicleInstanceId);
                var type = vehicle?.vehicleTypeName ?? "";
                var seated = slot.employeeDriverId ?? "";
                if (!string.IsNullOrEmpty(seated))
                {
                    var driver = EmployeeHelper.GetEmployeeById(seated, showError: false);
                    var skill = driver == null ? 0f : driver.GetSkillValue(VehicleTier.DriverSkill);
                    VehicleTier.RecordSeat(
                        localAppData,
                        current.Day,
                        key,
                        index,
                        seated,
                        skill,
                        type);
                    index++;
                    continue;
                }

                var pick = NextDriver(warehouse, type);
                var pickSkill = pick == null ? 0f : pick.GetSkillValue(VehicleTier.DriverSkill);
                if (pick == null
                    || !VehicleTier.ShouldSeat(
                        vehicleReady: vehicle != null,
                        slotHasDriver: false,
                        pickSkill,
                        type))
                {
                    index++;
                    continue;
                }

                slot.employeeDriverId = pick.id;
                pick.UpdateWeeklyHoursAndDays();
                SaveGameManager.MarkChange();
                VehicleTier.RecordSeat(
                    localAppData,
                    current.Day,
                    key,
                    index,
                    pick.id,
                    pickSkill,
                    type);
                index++;
            }
        }

        public static void Upgrade(
            string localAppData,
            GameInstance current,
            Warehouse warehouse,
            decimal cash,
            decimal reserve)
        {
            if (current?.VehicleInstances == null || warehouse?.vehicleSlots == null)
            {
                return;
            }

            var key = WarehouseFill.Key(
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
            var index = 1;
            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot == null || string.IsNullOrEmpty(slot.vehicleInstanceId))
                {
                    index++;
                    continue;
                }

                var vehicle = FindVehicle(current, slot.vehicleInstanceId);
                var driverId = slot.employeeDriverId ?? "";
                var driver = string.IsNullOrEmpty(driverId)
                    ? null
                    : EmployeeHelper.GetEmployeeById(driverId, showError: false);
                var skill = driver == null ? 0f : driver.GetSkillValue(VehicleTier.DriverSkill);
                var currentType = vehicle?.vehicleTypeName ?? "";
                if (vehicle == null || !VehicleTier.ShouldUpgrade(currentType, skill))
                {
                    index++;
                    continue;
                }

                var next = VehicleTier.Pick(skill);
                var price = PriceOf(next);
                var upgradeDue = WarehouseFill.Cost(price, WarehouseFillBridge.DeliveryFee());
                if (!CapitalQueueBridge.Allow(
                    current,
                    cash,
                    reserve,
                    upgradeDue,
                    CapitalQueue.Upgrade))
                {
                    CapitalQueueBridge.NoteHold(localAppData, current, cash, reserve);
                    index++;
                    continue;
                }

                if (!WarehouseFill.Afford(
                    upgradeDue,
                    cash,
                    reserve))
                {
                    index++;
                    continue;
                }

                var soldFor = vehicle.GetSellingPrice();
                if (!Sell(vehicle))
                {
                    index++;
                    continue;
                }

                VehicleTier.RecordUpgrade(localAppData, current.Day, key, index, currentType, next, skill);
                cash += (decimal)soldFor;
                index++;
            }
        }

        public static void RepairMorning(string localAppData, GameInstance current, Warehouse warehouse)
        {
            if (current?.VehicleInstances == null || warehouse?.vehicleSlots == null)
            {
                return;
            }

            if (!VehicleTier.MorningDue(current.Day, _repairDay))
            {
                return;
            }

            _repairDay = current.Day;
            var key = WarehouseFill.Key(
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
            var index = 1;
            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot == null || string.IsNullOrEmpty(slot.vehicleInstanceId))
                {
                    index++;
                    continue;
                }

                var vehicle = FindVehicle(current, slot.vehicleInstanceId);
                if (vehicle == null)
                {
                    index++;
                    continue;
                }

                var damage = vehicle.damage;
                VehicleTier.RecordCheck(localAppData, current.Day, key, index, damage);
                if (!VehicleTier.ShouldRepair(damage))
                {
                    index++;
                    continue;
                }

                var cost = vehicle.CalculateRepairCost();
                if (cost > 0f)
                {
                    var pay = new TransactionInfo(
                        "ba:transaction_itempurchase",
                        new Dictionary<string, string>
                        {
                            { "itemName", vehicle.vehicleTypeName ?? "" },
                        });
                    if (!GameManager.ChangeMoneySafe(
                        -cost,
                        pay,
                        null,
                        warehouse.Address,
                        force: false,
                        showNotification: false))
                    {
                        index++;
                        continue;
                    }
                }

                vehicle.damage = 0f;
                if (vehicle.deformations != null)
                {
                    vehicle.deformations.Clear();
                }

                SaveGameManager.MarkChange();
                VehicleTier.RecordRepair(
                    localAppData,
                    current.Day,
                    key,
                    index,
                    damage,
                    (decimal)cost);
                index++;
            }
        }

        public static decimal PriceOf(string? vehicleType)
        {
            var type = VehicleTypeHelper.GetVehicleType(vehicleType ?? "");
            if (type != null && type.price > 0f)
            {
                return (decimal)type.price;
            }

            return VehicleTier.Price(vehicleType);
        }

        private static bool Sell(VehicleInstance vehicle)
        {
            try
            {
                var price = vehicle.GetSellingPrice();
                vehicle.UnAssignFromWarehouse(showNotification: false);
                if (price > 0f)
                {
                    var data = new Dictionary<string, string>
                    {
                        { "itemSoldInfo", vehicle.vehicleTypeName ?? "" },
                    };
                    GameManager.ChangeMoneySafe(
                        price,
                        new TransactionInfo("ba:transaction_itemsold", data),
                        null,
                        null,
                        force: false,
                        showNotification: false);
                }

                vehicle.Delete();
                SaveGameManager.MarkChange();
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "VehicleTierBridge.Sell", vehicle.vehicleTypeName ?? "");
                return false;
            }
        }

        private static EmployeeInstance? NextDriver(Warehouse? warehouse, string vehicleType)
        {
            var current = SaveGameManager.Current;
            if (warehouse?.Address == null || current?.EmployeeInstances == null)
            {
                return null;
            }

            var taken = Seated(warehouse);
            EmployeeInstance? best = null;
            var bestSkill = -1f;
            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || taken.Contains(employee.id)
                    || !employee.HasSkill(VehicleTier.DriverSkill)
                    || !SameAddress(employee.assignedAddress, warehouse))
                {
                    continue;
                }

                var skill = employee.GetSkillValue(VehicleTier.DriverSkill);
                if (vehicleType.Length > 0 && !VehicleTier.CanOperate(skill, vehicleType))
                {
                    continue;
                }

                if (vehicleType.Length == 0 && VehicleTier.Pick(skill).Length == 0)
                {
                    continue;
                }

                if (best == null || skill > bestSkill)
                {
                    best = employee;
                    bestSkill = skill;
                }
            }

            return best;
        }

        private static HashSet<string> Seated(Warehouse warehouse)
        {
            var taken = new HashSet<string>();
            if (warehouse.vehicleSlots == null)
            {
                return taken;
            }

            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot != null && !string.IsNullOrEmpty(slot.employeeDriverId))
                {
                    taken.Add(slot.employeeDriverId);
                }
            }

            return taken;
        }

        private static VehicleInstance? FindVehicle(GameInstance current, string? id)
        {
            if (current.VehicleInstances == null || string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (var vehicle in current.VehicleInstances)
            {
                if (vehicle != null && vehicle.id == id)
                {
                    return vehicle;
                }
            }

            return null;
        }

        private static bool SameAddress(Address? address, Warehouse warehouse)
        {
            return address != null
                && warehouse.Address != null
                && address.streetName == warehouse.Address.streetName
                && address.streetNumber == warehouse.Address.streetNumber;
        }
    }
}
