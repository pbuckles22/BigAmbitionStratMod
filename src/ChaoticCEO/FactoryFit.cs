using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.6a.3. After the Factory lot rents, load ElectronicsFactory (Jewelry lives
    // in that book), keep one jewelry line plus pallet shelves, rewrite that
    // station to Expensive Jewelry, then bind Maritime Freight Pier 7 for uncut
    // gems expensive and metal band. 24/7 staffing stays 10.6a.4. Factory→hub
    // stays 10.6a.5.
    public static class FactoryFit
    {
        public const string Design = "ElectronicsFactory";

        public const string BusinessType = BusinessTypes.Factory;

        public const string Pallet = "ba:itemname_palletshelf";

        public const string AssemblyMachine = "ba:itemname_consumergoodsassemblymachine";

        public const string LaserCutter = "ba:itemname_lasercuttingmachine";

        public const string Polisher = "ba:itemname_polishingmachine";

        public const string Kiln = "ba:itemname_kilnmachine";

        public const string DeliverySpot = "ba:itemname_deliveryspot";

        public const string FlatbedSpawner = "ba:itemname_flatbedspawner";

        public const string HandTruckSpawner = "ba:itemname_handtruckspawner";

        public const string JewelryWorkstation = "ba:factoryworkstationtype_jewelryworkstation";

        public const decimal JewelryLineCost = 510_000m;

        public const decimal PalletPrice = 2_500m;

        public const string ExpensiveRecipe = "RioodCXVJ0uweKLPcaRqCg==";

        public const string CheapRecipe = "HwB9e2WlA0C40se8zQehSw==";

        public const string UncutGems = "ba:itemname_uncutgemsexpensive";

        public const string MetalBand = "ba:itemname_metalband";

        public const string PierStreet = "ba:street_pier";

        public const int RawPier = 7;

        public const int RawCoverDays = 6;

        public const int RawAmount = 2160;

        public const string LayoutCall = "InteriorInstallationFirmHelper.GetInteriorDesignLayout";

        public const string StampCall = "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet";

        public const string RecipeCall = "FactoryWorkstationInstance.selectedRecipeId";

        public static int PalletFloor(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (code == "I1")
            {
                return 24;
            }

            if (code == "I2")
            {
                return 13;
            }

            if (code == "I3")
            {
                return 23;
            }

            if (code == "P1")
            {
                return 24;
            }

            if (code == "P2")
            {
                return 16;
            }

            if (code == "P3")
            {
                return 17;
            }

            if (code == "Q1" || code == "Q3")
            {
                return 26;
            }

            if (code == "Q2")
            {
                return 13;
            }

            return 0;
        }

        public static int JewelryFloor(string? size)
        {
            return PalletFloor(size) > 0 ? 1 : 0;
        }

        public static decimal StampDue(string? size)
        {
            var jewelry = JewelryFloor(size);
            var pallets = PalletFloor(size);
            if (jewelry <= 0 || pallets <= 0)
            {
                return 0m;
            }

            return JewelryLineCost * jewelry + PalletPrice * pallets;
        }

        public static bool KeepLayoutItem(string? itemName, string? workstationType, bool jewelryChild)
        {
            if (itemName == Pallet
                || itemName == DeliverySpot
                || itemName == FlatbedSpawner
                || itemName == HandTruckSpawner)
            {
                return true;
            }

            if (jewelryChild && (itemName == LaserCutter || itemName == Polisher))
            {
                return true;
            }

            return itemName == AssemblyMachine
                && string.Equals(workstationType, JewelryWorkstation, StringComparison.Ordinal);
        }

        public static int KeepJewelryCount(int jewelrySeen, string? size)
        {
            var left = JewelryFloor(size) - jewelrySeen;
            return left > 0 ? left : 0;
        }

        public static bool Fitted(string? size, int palletCount, int jewelryCount, int expensiveCount)
        {
            var pallets = PalletFloor(size);
            var jewelry = JewelryFloor(size);
            return pallets > 0
                && jewelry > 0
                && palletCount >= pallets
                && jewelryCount >= jewelry
                && expensiveCount >= jewelry;
        }

        public static bool ShouldFit(
            bool factoryOwned,
            string? size,
            int palletCount,
            int jewelryCount,
            int expensiveCount)
        {
            return factoryOwned
                && PalletFloor(size) > 0
                && !Fitted(size, palletCount, jewelryCount, expensiveCount);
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
            return CountName(placed, Pallet);
        }

        public static int JewelryCount(IEnumerable<string>? placed)
        {
            return CountName(placed, JewelryWorkstation);
        }

        public static bool NeedsRecipe(string? workstationType, string? recipeId)
        {
            return string.Equals(workstationType, JewelryWorkstation, StringComparison.Ordinal)
                && !string.Equals(recipeId, ExpensiveRecipe, StringComparison.Ordinal);
        }

        public static string RecipeFor(string? workstationType, string? recipeId)
        {
            if (NeedsRecipe(workstationType, recipeId))
            {
                return ExpensiveRecipe;
            }

            return recipeId ?? "";
        }

        public static bool IsRawSku(string? itemName)
        {
            return itemName == UncutGems || itemName == MetalBand;
        }

        public static bool ShouldBindRaw(bool factoryFitted, bool pier7Bound)
        {
            return factoryFitted && !pier7Bound;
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
            bool factoryOwned,
            string? size,
            int palletCount,
            int jewelryCount,
            int expensiveCount,
            decimal cash,
            decimal reserve,
            decimal layoutPrice,
            decimal sold)
        {
            return ShouldFit(factoryOwned, size, palletCount, jewelryCount, expensiveCount)
                && Afford(Price(layoutPrice, sold), cash, reserve);
        }

        public static string Line(
            int day,
            string street,
            int number,
            string size,
            int pallets,
            int jewelry)
        {
            return "factory.fitted version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " design=" + Design
                + " pallets=" + pallets.ToString(CultureInfo.InvariantCulture)
                + " jewelry=" + jewelry.ToString(CultureInfo.InvariantCulture)
                + " recipe=" + ExpensiveRecipe
                + " call=" + StampCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "factory.fit.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            int pallets,
            int jewelry)
        {
            return Append(localAppData, Line(day, street, number, size, pallets, jewelry));
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return Append(localAppData, MissLine(day, reason));
        }

        private static int CountName(IEnumerable<string>? placed, string name)
        {
            var count = 0;
            if (placed == null)
            {
                return count;
            }

            foreach (var item in placed)
            {
                if (item == name)
                {
                    count++;
                }
            }

            return count;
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
