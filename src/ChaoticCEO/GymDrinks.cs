using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-cash.2. Gym fridge SKUs ride a lightweight wholesaler once cash clears reserve + $2,500.
    // Doctrine: strategy/01_cash_first_and_finance.md. Game id: ba:itemname_energydrink
    // (ItemNameLegacyMap 621). Self-service fridge — Modes.SignsContract stays false.
    public static class GymDrinks
    {
        public const decimal CashBuffer = 2500m;

        public const string EnergyDrink = "ba:itemname_energydrink";

        public const string Soda = "ba:itemname_sodacan";

        public static IReadOnlyList<string> Stock()
        {
            return new[] { EnergyDrink, Soda };
        }

        public static IReadOnlyList<WholesalerOffer> Offers()
        {
            return new[]
            {
                new WholesalerOffer(BusinessTypes.Gym, "ba:street_firststreet 37"),
            };
        }

        public static bool Decide(bool gymFitted, decimal cash, decimal reserve, bool alreadySigned)
        {
            if (!gymFitted || alreadySigned)
            {
                return false;
            }

            return cash > reserve + CashBuffer;
        }

        public static bool ShouldRestore(bool onContract, int fridge, int hubOnHand, int daily)
        {
            if (onContract)
            {
                return false;
            }

            if (fridge <= 0)
            {
                return true;
            }

            return !StoreConnect.DropReady(hubOnHand, daily, fridge);
        }

        public static string Record(string localAppData, WholesalerPick? pick, int day)
        {
            if (pick == null || !pick.Signed)
            {
                return "";
            }

            var line = "drinks.contracted version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " wholesale=" + pick.Wholesale
                + " items=" + EnergyDrink + "," + Soda
                + " call=" + pick.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        CeoLedger.Ingest(line);
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
