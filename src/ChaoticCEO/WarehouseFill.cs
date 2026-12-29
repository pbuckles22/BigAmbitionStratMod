using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5e.4. Live truck order and slot assign after the warehouse pallet stamp.
    // 10.5e.5 picks Dash / Courier / Freight Truck T1 from driver skill.
    public static class WarehouseFill
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Filled =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Seeded =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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
            var key = path + "\n" + (warehouse ?? "") + "\n" + slot.ToString(CultureInfo.InvariantCulture);
            lock (Gate)
            {
                if (Filled.TryGetValue(key, out var cached))
                {
                    return cached;
                }

                SeedFilled(path);
                if (Filled.TryGetValue(key, out cached))
                {
                    return cached;
                }
            }

            var written = Append(localAppData, line);
            lock (Gate)
            {
                Filled[key] = written;
            }

            return written;
        }

        public static void Reset()
        {
            lock (Gate)
            {
                Filled.Clear();
                Seeded.Clear();
            }
        }

        private static void SeedFilled(string path)
        {
            if (!Seeded.Add(path) || !File.Exists(path))
            {
                return;
            }

            foreach (var existing in LoadLog.ReadAllLines(path))
            {
                if (!existing.StartsWith("slot.filled ", StringComparison.Ordinal))
                {
                    continue;
                }

                var warehouse = Field(existing, "warehouse");
                var slot = Field(existing, "slot");
                if (warehouse.Length == 0 || slot.Length == 0)
                {
                    continue;
                }

                var filledKey = path + "\n" + warehouse + "\n" + slot;
                if (!Filled.ContainsKey(filledKey))
                {
                    Filled[filledKey] = existing;
                }
            }
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var start = line.IndexOf(token, StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }

            start += token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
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
            LoadLog.NoteOnce(path, line);
            return line;
        }
    }
}
