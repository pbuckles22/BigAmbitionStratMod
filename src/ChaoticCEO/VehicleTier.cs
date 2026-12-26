using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5e.5. Build 3682 VehicleType.requiredDeliveryDriverSkillValue:
    // Mersaidi Dash 50, Vord Courier D500 75, Freight Truck T1 95.
    // Warehouse.CanDriverOperateVehicle uses >=. Recruitment rolls up to 50.
    public static class VehicleTier
    {
        public const string Dash = "ba:vehicletype_mersaididash";

        public const string Courier = "ba:vehicletype_deliverytruck";

        public const string Freight = "ba:vehicletype_freighttruckt1";

        public const string DriverSkill = "ba:skill_deliverydriver";

        public const int DashSkill = 50;

        public const int CourierSkill = 75;

        public const int FreightSkill = 95;

        public const int TrainTarget = 100;

        public const decimal DashPrice = 48_500m;

        public const decimal CourierPrice = 72_500m;

        public const decimal FreightPrice = 98_000m;

        public const string SeatCall = "Entities.VehicleSlot.employeeDriverId";

        public const string RepairPayCall = "GameManager.ChangeMoneySafe";

        public const string RepairCall = "VehicleController.Repair";

        public const string SellCall = "Helpers.VehicleHelper.Delete";

        public static string Pick(float skill)
        {
            if (skill >= FreightSkill)
            {
                return Freight;
            }

            if (skill >= CourierSkill)
            {
                return Courier;
            }

            if (skill >= DashSkill)
            {
                return Dash;
            }

            return "";
        }

        public static float OrderSkill(float freeDriverSkill, float seatedDriverSkill)
        {
            if (freeDriverSkill > 0f)
            {
                return freeDriverSkill;
            }

            return seatedDriverSkill > 0f ? seatedDriverSkill : 0f;
        }

        public static int Required(string? vehicleType)
        {
            if (vehicleType == Freight)
            {
                return FreightSkill;
            }

            if (vehicleType == Courier)
            {
                return CourierSkill;
            }

            if (vehicleType == Dash)
            {
                return DashSkill;
            }

            return 0;
        }

        public static bool CanOperate(float skill, string? vehicleType)
        {
            var need = Required(vehicleType);
            return need > 0 && skill >= need;
        }

        public static decimal Price(string? vehicleType)
        {
            if (vehicleType == Freight)
            {
                return FreightPrice;
            }

            if (vehicleType == Courier)
            {
                return CourierPrice;
            }

            if (vehicleType == Dash)
            {
                return DashPrice;
            }

            return 0m;
        }

        public static int Rank(string? vehicleType)
        {
            if (vehicleType == Freight)
            {
                return 3;
            }

            if (vehicleType == Courier)
            {
                return 2;
            }

            if (vehicleType == Dash)
            {
                return 1;
            }

            return 0;
        }

        public static bool ShouldHire(bool warehouseFitted, int hiredDrivers, int slots)
        {
            return warehouseFitted && slots > 0 && hiredDrivers < slots;
        }

        public static bool ShouldOrder(
            bool warehouseFitted,
            bool slotFilled,
            bool pending,
            decimal cash,
            decimal reserve,
            float driverSkill)
        {
            var vehicle = Pick(driverSkill);
            if (vehicle.Length == 0)
            {
                return false;
            }

            return WarehouseFill.ShouldOrder(
                warehouseFitted,
                slotFilled,
                pending,
                cash,
                reserve,
                Price(vehicle),
                WarehouseFill.DeliveryFee);
        }

        public static bool ShouldSeat(
            bool vehicleReady,
            bool slotHasDriver,
            float driverSkill,
            string? vehicleType)
        {
            return vehicleReady && !slotHasDriver && CanOperate(driverSkill, vehicleType);
        }

        public static bool ShouldUpgrade(string? currentVehicle, float driverSkill)
        {
            var next = Pick(driverSkill);
            return Rank(currentVehicle) > 0 && Rank(next) > Rank(currentVehicle);
        }

        public static decimal RepairCost(float damage, decimal vehiclePrice)
        {
            if (damage <= 0f || vehiclePrice <= 0m)
            {
                return 0m;
            }

            var clamped = damage > 1f ? 1f : damage;
            return (decimal)clamped * (vehiclePrice * 0.5m);
        }

        public static bool ShouldRepair(float damage)
        {
            return damage > 0f;
        }

        public static bool MorningDue(int day, int lastCheckDay)
        {
            return day > 0 && day != lastCheckDay;
        }

        public static string SeatLine(
            int day,
            string warehouse,
            int slot,
            string driver,
            float skill,
            string vehicle)
        {
            return "driver.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                + " driver=" + (driver ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " vehicle=" + (vehicle ?? "")
                + " call=" + SeatCall;
        }

        public static string UpgradeLine(
            int day,
            string warehouse,
            int slot,
            string from,
            string to,
            float skill)
        {
            return "vehicle.upgraded version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                + " from=" + (from ?? "")
                + " to=" + (to ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " sell=" + SellCall
                + " order=" + WarehouseFill.OrderCall;
        }

        public static string CheckLine(int day, string warehouse, int slot, float damage)
        {
            return "vehicle.checked version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                + " damage=" + damage.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public static string RepairLine(
            int day,
            string warehouse,
            int slot,
            float damage,
            decimal cost)
        {
            return "vehicle.repaired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                + " damage=" + damage.ToString("0.##", CultureInfo.InvariantCulture)
                + " cost=" + cost.ToString("0.##", CultureInfo.InvariantCulture)
                + " pay=" + RepairPayCall
                + " call=" + RepairCall;
        }

        public static string RecordSeat(
            string? localAppData,
            int day,
            string warehouse,
            int slot,
            string driver,
            float skill,
            string vehicle)
        {
            var line = SeatLine(day, warehouse, slot, driver, skill, vehicle);
            return RecordOnce(localAppData, line, "driver.seated ", warehouse, slot);
        }

        public static string RecordUpgrade(
            string? localAppData,
            int day,
            string warehouse,
            int slot,
            string from,
            string to,
            float skill)
        {
            return Append(localAppData, UpgradeLine(day, warehouse, slot, from, to, skill));
        }

        public static string RecordCheck(
            string? localAppData,
            int day,
            string warehouse,
            int slot,
            float damage)
        {
            var line = CheckLine(day, warehouse, slot, damage);
            return RecordOnce(localAppData, line, "vehicle.checked ", warehouse, slot, day);
        }

        public static string RecordRepair(
            string? localAppData,
            int day,
            string warehouse,
            int slot,
            float damage,
            decimal cost)
        {
            return Append(localAppData, RepairLine(day, warehouse, slot, damage, cost));
        }

        private static string RecordOnce(
            string? localAppData,
            string line,
            string prefix,
            string warehouse,
            int slot,
            int day = 0)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                var warehouseToken = " warehouse=" + (warehouse ?? "") + " slot=";
                var slotToken = " slot=" + slot.ToString(CultureInfo.InvariantCulture) + " ";
                var dayToken = day > 0 ? " day=" + day.ToString(CultureInfo.InvariantCulture) + " " : "";
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing.StartsWith(prefix, StringComparison.Ordinal)
                        && existing.Contains(warehouseToken)
                        && existing.Contains(slotToken)
                        && (dayToken.Length == 0 || existing.Contains(dayToken)))
                    {
                        return existing;
                    }
                }
            }

            return Append(localAppData, line);
        }

        private static string Append(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }
    }
}
