using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class FactoryRawOrder
    {
        public FactoryRawOrder(
            int target,
            int gemsBuy,
            int bandsBuy,
            int gemsAmount,
            int bandsAmount,
            decimal invoice,
            string cap,
            decimal available = 0m,
            decimal need = 0m,
            decimal reserve = 0m,
            string rawCapBy = FactoryRawCap.NoCap)
        {
            Available = available;
            Need = need;
            Reserve = reserve;
            RawCapBy = rawCapBy ?? FactoryRawCap.NoCap;
            Target = target;
            GemsBuy = gemsBuy;
            BandsBuy = bandsBuy;
            GemsAmount = gemsAmount;
            BandsAmount = bandsAmount;
            Invoice = invoice;
            Cap = cap ?? "";
        }

        public int Target { get; }

        public int GemsBuy { get; }

        public int BandsBuy { get; }

        public int GemsAmount { get; }

        public int BandsAmount { get; }

        public decimal Invoice { get; }

        public string Cap { get; }

        public decimal Available { get; }

        public decimal Need { get; }

        public decimal Reserve { get; }

        public string RawCapBy { get; }
    }

    // 10.6a.3. After the Factory lot rents, load ElectronicsFactory (Jewelry lives
    // in that book), keep one jewelry line plus pallet shelves, rewrite that
    // station to Expensive Jewelry, then bind Maritime Freight Pier 7 for uncut
    // gems expensive and metal band. 24/7 staffing is 10.6a.4. 10.6a.4b sizes
    // the weekly raw order from recipe burn × scheduled open hours minus
    // factory on-hand, then caps that buy to affordable Monday cash.
    // Factory→hub stays 10.6a.5.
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

        public const int RecipeBurnPerHour = 30;

        public const decimal MinOrderValue = 0m;

        public const string RawCountCall = "Helpers.BuildingHelper.CountResourcesInPallets";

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

        public static int ScheduledOpenHoursPerWeek(int openDays, int openHour, int closeHour)
        {
            if (openDays <= 0 || closeHour <= openHour)
            {
                return 0;
            }

            return openDays * (closeHour - openHour);
        }

        public static int WeeklyRawTarget(int stations, int burnPerHour, int openHoursPerWeek)
        {
            if (stations <= 0 || burnPerHour <= 0 || openHoursPerWeek <= 0)
            {
                return 0;
            }

            return stations * burnPerHour * openHoursPerWeek;
        }

        public static int RawBuy(int target, int onHand)
        {
            var have = onHand < 0 ? 0 : onHand;
            var need = target - have;
            return need > 0 ? need : 0;
        }

        public static FactoryRawOrder SizeRawOrder(
            int stations,
            int burnPerHour,
            int openHoursPerWeek,
            int gemsOnHand,
            int bandsOnHand,
            decimal gemsUnit,
            decimal bandsUnit,
            decimal cash,
            decimal dailyCost,
            decimal otherPending,
            decimal minOrderValue)
        {
            var target = WeeklyRawTarget(stations, burnPerHour, openHoursPerWeek);
            var gemsNeed = RawBuy(target, gemsOnHand);
            var bandsNeed = RawBuy(target, bandsOnHand);
            var gemsBuy = gemsNeed;
            var bandsBuy = bandsNeed;
            var invoice = InvoiceOf(gemsBuy, bandsBuy, gemsUnit, bandsUnit);
            var need = invoice;
            var available = Money.Available(cash, dailyCost, otherPending);
            var affordable = available;
            if (affordable < 0m)
            {
                affordable = 0m;
            }

            var cap = "";
            var rawCapBy = FactoryRawCap.NoCap;
            if (invoice > affordable)
            {
                cap = "cash";
                rawCapBy = FactoryRawCap.CashReserve;
                CapBuys(
                    gemsNeed,
                    bandsNeed,
                    gemsUnit,
                    bandsUnit,
                    affordable,
                    out gemsBuy,
                    out bandsBuy);
                invoice = InvoiceOf(gemsBuy, bandsBuy, gemsUnit, bandsUnit);
            }

            var floor = minOrderValue > 0m ? minOrderValue : MinOrderValue;
            if ((gemsBuy > 0 || bandsBuy > 0) && invoice < floor)
            {
                gemsBuy = 0;
                bandsBuy = 0;
                invoice = 0m;
                cap = "cash";
                rawCapBy = FactoryRawCap.MinOrder;
            }

            if (gemsNeed + bandsNeed > 0 && gemsBuy == 0 && bandsBuy == 0)
            {
                cap = "cash";
            }

            var gemsHave = gemsOnHand < 0 ? 0 : gemsOnHand;
            var bandsHave = bandsOnHand < 0 ? 0 : bandsOnHand;
            return new FactoryRawOrder(
                target,
                gemsBuy,
                bandsBuy,
                gemsHave + gemsBuy,
                bandsHave + bandsBuy,
                invoice,
                cap,
                available,
                need,
                Money.Reserve(dailyCost),
                rawCapBy);
        }

        public static string RawOrderLine(
            int day,
            string street,
            int number,
            int target,
            int gemsOnHand,
            int bandsOnHand,
            int gemsAmount,
            int bandsAmount,
            decimal invoice,
            decimal cash,
            string cap)
        {
            return "factory.raw.ordered version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " target=" + target.ToString(CultureInfo.InvariantCulture)
                + " gemsOnHand=" + gemsOnHand.ToString(CultureInfo.InvariantCulture)
                + " bandsOnHand=" + bandsOnHand.ToString(CultureInfo.InvariantCulture)
                + " gemsAmount=" + gemsAmount.ToString(CultureInfo.InvariantCulture)
                + " bandsAmount=" + bandsAmount.ToString(CultureInfo.InvariantCulture)
                + " invoice=" + invoice.ToString(CultureInfo.InvariantCulture)
                + " cash=" + cash.ToString(CultureInfo.InvariantCulture)
                + " cap=" + (cap ?? "")
                + " call=" + RawCountCall;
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

        public static bool NeedsLayoutLoad(
            bool factoryOwned,
            string? size,
            int palletCount,
            int jewelryCount,
            int expensiveCount,
            decimal cash,
            decimal reserve,
            decimal stampDue,
            decimal sold)
        {
            if (!ShouldFit(factoryOwned, size, palletCount, jewelryCount, expensiveCount))
            {
                return false;
            }

            if (stampDue <= 0m)
            {
                return true;
            }

            return Afford(Price(stampDue, sold), cash, reserve);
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

        private static decimal InvoiceOf(int gemsBuy, int bandsBuy, decimal gemsUnit, decimal bandsUnit)
        {
            var gems = gemsBuy > 0 && gemsUnit > 0m ? gemsBuy * gemsUnit : 0m;
            var bands = bandsBuy > 0 && bandsUnit > 0m ? bandsBuy * bandsUnit : 0m;
            return gems + bands;
        }

        private static void CapBuys(
            int gemsNeed,
            int bandsNeed,
            decimal gemsUnit,
            decimal bandsUnit,
            decimal affordable,
            out int gemsBuy,
            out int bandsBuy)
        {
            gemsBuy = 0;
            bandsBuy = 0;
            if (affordable <= 0m)
            {
                return;
            }

            if (gemsNeed > 0 && bandsNeed > 0)
            {
                var pair = (gemsUnit > 0m ? gemsUnit : 0m) + (bandsUnit > 0m ? bandsUnit : 0m);
                if (pair <= 0m)
                {
                    return;
                }

                var maxPairs = (int)decimal.Floor(affordable / pair);
                var buy = gemsNeed < bandsNeed ? gemsNeed : bandsNeed;
                if (maxPairs < buy)
                {
                    buy = maxPairs;
                }

                if (buy < 0)
                {
                    buy = 0;
                }

                gemsBuy = buy;
                bandsBuy = buy;
                return;
            }

            if (gemsNeed > 0 && gemsUnit > 0m)
            {
                var max = (int)decimal.Floor(affordable / gemsUnit);
                gemsBuy = max < gemsNeed ? max : gemsNeed;
                if (gemsBuy < 0)
                {
                    gemsBuy = 0;
                }
            }

            if (bandsNeed > 0 && bandsUnit > 0m)
            {
                var max = (int)decimal.Floor(affordable / bandsUnit);
                bandsBuy = max < bandsNeed ? max : bandsNeed;
                if (bandsBuy < 0)
                {
                    bandsBuy = 0;
                }
            }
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
            LoadLog.NoteOnce(path, line);
            return line;
        }
    }
}
