using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5e.3. One-shot vanilla Industrial pallet stamp after the first warehouse rent.
    // I1 Industrial places 42 pallet shelves. I3 Industrial places 39. No local blueprints.
    // 10.5f.5. Typed H hubs and Stage 3 P/Q import sizes use the same Industrial floors.
    public static class WarehouseFit
    {
        public const string Design = "Industrial";

        public const string Pallet = "ba:itemname_palletshelf";

        public const string DeliverySpot = "ba:itemname_deliveryspot";

        public const string Flatbed = "ba:itemname_flatbedspawner";

        public const string LayoutCall = "InteriorInstallationFirmHelper.GetInteriorDesignLayout";

        public const string StampCall = "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet";

        public const int I1Pallets = 42;

        public const int I3Pallets = 39;

        public const int H1Pallets = 24;

        public const int H2Pallets = 32;

        public const int H3Pallets = 40;

        public const int P1Pallets = 56;

        public const int Q1Pallets = 60;

        public static int PalletFloor(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (code == "I1")
            {
                return I1Pallets;
            }

            if (code == "I3")
            {
                return I3Pallets;
            }

            if (code == "H1")
            {
                return H1Pallets;
            }

            if (code == "H2")
            {
                return H2Pallets;
            }

            if (code == "H3")
            {
                return H3Pallets;
            }

            if (code == "P1")
            {
                return P1Pallets;
            }

            if (code == "Q1")
            {
                return Q1Pallets;
            }

            return 0;
        }

        public static bool Fitted(string? size, int palletCount)
        {
            var floor = PalletFloor(size);
            return floor > 0 && palletCount >= floor;
        }

        public static bool SizeMatch(string? ownedSize, string? layoutSize)
        {
            var owned = (ownedSize ?? "").Trim().ToUpperInvariant();
            var layout = (layoutSize ?? "").Trim().ToUpperInvariant();
            return owned.Length > 0 && owned == layout;
        }

        public static bool ShouldFit(bool warehouseOwned, string? size, int palletCount)
        {
            return warehouseOwned && PalletFloor(size) > 0 && !Fitted(size, palletCount);
        }

        public static string PickDesign(IReadOnlyList<string>? names)
        {
            if (names == null || names.Count == 0)
            {
                return "";
            }

            foreach (var name in names)
            {
                if (string.Equals(name, Design, StringComparison.OrdinalIgnoreCase))
                {
                    return Design;
                }
            }

            return "";
        }

        public static int PalletCount(IEnumerable<string>? placed)
        {
            var count = 0;
            if (placed == null)
            {
                return count;
            }

            foreach (var item in placed)
            {
                if (item == Pallet)
                {
                    count++;
                }
            }

            return count;
        }

        public static bool NeedsPad(IEnumerable<string>? placed)
        {
            var spot = false;
            var flatbed = false;
            if (placed != null)
            {
                foreach (var item in placed)
                {
                    if (item == DeliverySpot)
                    {
                        spot = true;
                    }
                    else if (item == Flatbed)
                    {
                        flatbed = true;
                    }
                }
            }

            return !spot || !flatbed;
        }

        public static decimal Price(decimal layout, decimal sold)
        {
            var due = layout - sold;
            return due < 0m ? 0m : due;
        }

        public static bool Afford(decimal price, decimal cash, decimal reserve)
        {
            if (price <= 0m)
            {
                return true;
            }

            return cash - reserve >= price;
        }

        public static bool ShouldStamp(
            bool warehouseOwned,
            string? size,
            int palletCount,
            decimal cash,
            decimal reserve,
            decimal layoutPrice,
            decimal sold)
        {
            return ShouldFit(warehouseOwned, size, palletCount)
                && Afford(Price(layoutPrice, sold), cash, reserve);
        }

        public static bool UsesRetailShelfExpansion()
        {
            return false;
        }

        public static string Line(
            int day,
            string street,
            int number,
            string size,
            string design,
            int pallets)
        {
            return "warehouse.fitted version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " design=" + (design ?? "")
                + " pallets=" + pallets.ToString(CultureInfo.InvariantCulture)
                + " call=" + StampCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "warehouse.fit.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            string design,
            int pallets)
        {
            return Append(localAppData, Line(day, street, number, size, design, pallets));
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
