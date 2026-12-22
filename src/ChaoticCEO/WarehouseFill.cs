using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5e.4. Live truck order and slot assign after the warehouse pallet stamp.
    // Freight Truck T1 is the standard hub vehicle. Driver-skill tiering stays 10.5e.5.
    public static class WarehouseFill
    {
        public const string VehicleType = "ba:vehicletype_freighttruckt1";

        public const string StoreStreet = "ba:street_seventhavenue";

        public const int StoreNumber = 1;

        public const decimal CatalogPrice = 98_000m;

        public const decimal DeliveryFee = 5_000m;

        public const string OrderCall = "Buildings.ContractVehicleForSale.Order";

        public const string AssignCall = "Entities.VehicleSlot.AssignVehicle";

        public static string Key(string? businessName, string? street, int number)
        {
            if (!string.IsNullOrEmpty(businessName))
            {
                return businessName;
            }

            if (string.IsNullOrEmpty(street) || number <= 0)
            {
                return "";
            }

            return street + " " + number.ToString(CultureInfo.InvariantCulture);
        }

        public static IReadOnlyList<GarageSlot> Slots(
            string? businessName,
            string? street,
            int number,
            IReadOnlyList<bool>? filled,
            IReadOnlyList<string>? drivers)
        {
            var slots = new List<GarageSlot>();
            var key = Key(businessName, street, number);
            if (key.Length == 0 || filled == null)
            {
                return slots;
            }

            for (var i = 0; i < filled.Count; i++)
            {
                var driver = "";
                if (drivers != null && i < drivers.Count && drivers[i] != null)
                {
                    driver = drivers[i];
                }

                slots.Add(new GarageSlot(key, i + 1, filled[i], driver));
            }

            return slots;
        }

        public static decimal Cost(decimal truckPrice, decimal deliveryFee)
        {
            var truck = truckPrice < 0m ? 0m : truckPrice;
            var delivery = deliveryFee < 0m ? 0m : deliveryFee;
            return truck + delivery;
        }

        public static bool Afford(decimal cost, decimal cash, decimal reserve)
        {
            if (cost <= 0m)
            {
                return true;
            }

            return cash - reserve >= cost;
        }

        public static bool ShouldOrder(
            bool warehouseFitted,
            bool slotFilled,
            bool pending,
            decimal cash,
            decimal reserve,
            decimal truckPrice,
            decimal deliveryFee)
        {
            return warehouseFitted
                && !slotFilled
                && !pending
                && Afford(Cost(truckPrice, deliveryFee), cash, reserve);
        }

        public static bool ShouldAssign(bool slotFilled, bool vehicleReady)
        {
            return !slotFilled && vehicleReady;
        }

        public static bool Ready(bool warehouseFitted, int filledSlots)
        {
            return warehouseFitted && filledSlots > 0;
        }

        public static string Line(int day, string warehouse, int slot, string driver)
        {
            return "slot.filled version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " warehouse=" + (warehouse ?? "")
                + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                + " order=" + OrderCall
                + " assign=" + AssignCall
                + " driver=" + (driver ?? "");
        }

        public static string MissLine(int day, string reason)
        {
            return "slot.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(string? localAppData, int day, string warehouse, int slot, string driver)
        {
            var line = Line(day, warehouse, slot, driver);
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                var warehouseToken = " warehouse=" + (warehouse ?? "") + " slot=";
                var slotToken = " slot=" + slot.ToString(CultureInfo.InvariantCulture) + " ";
                foreach (var existing in File.ReadAllLines(path))
                {
                    if (existing.StartsWith("slot.filled ", StringComparison.Ordinal)
                        && existing.Contains(warehouseToken)
                        && existing.Contains(slotToken))
                    {
                        return existing;
                    }
                }
            }

            return Append(localAppData, line);
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return Append(localAppData, MissLine(day, reason));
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
                foreach (var existing in File.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            File.AppendAllText(path, line + Environment.NewLine);
            return line;
        }
    }
}
