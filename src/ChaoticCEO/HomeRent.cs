using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class HomeLot
    {
        public HomeLot(
            string street,
            int number,
            decimal dailyRent,
            bool available,
            bool hamptons,
            decimal deposit,
            decimal layoutPrice)
        {
            Street = street ?? "";
            Number = number;
            DailyRent = dailyRent;
            Available = available;
            Hamptons = hamptons;
            Deposit = deposit;
            LayoutPrice = layoutPrice;
        }

        public string Street { get; }

        public int Number { get; }

        public decimal DailyRent { get; }

        public bool Available { get; }

        public bool Hamptons { get; }

        public decimal Deposit { get; }

        public decimal LayoutPrice { get; }
    }

    public sealed class HomeRentPick
    {
        public HomeRentPick(bool rented, string street, int number, string call, bool furnished)
        {
            Rented = rented;
            Street = street ?? "";
            Number = number;
            Call = call ?? "";
            Furnished = furnished;
        }

        public bool Rented { get; }

        public string Street { get; }

        public int Number { get; }

        public string Call { get; }

        public bool Furnished { get; }
    }

    public static class HomeRent
    {
        public const string UncleStreet = "ba:street_thirdstreet";

        public const int UncleNumber = 45;

        public const string Residential = "ba:buildingtype_residential";

        public static bool SkipStoreWork(string? buildingType)
        {
            return buildingType == Residential;
        }

        public static HomeRentPick Decide(
            bool alreadyHoused,
            IReadOnlyList<HomeLot>? lots,
            decimal cash,
            bool waiveDayRent,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("rent");
            if (alreadyHoused || lots == null || call.Length == 0)
            {
                return None();
            }

            HomeLot? uncle = null;
            HomeLot? cheapest = null;
            foreach (var lot in lots)
            {
                if (!Open(lot) || !Afford(lot, cash, waiveDayRent))
                {
                    continue;
                }

                if (lot.Street == UncleStreet && lot.Number == UncleNumber)
                {
                    uncle = lot;
                }

                if (cheapest == null || lot.DailyRent < cheapest.DailyRent)
                {
                    cheapest = lot;
                }
            }

            var winner = uncle ?? cheapest;
            if (winner == null)
            {
                return None();
            }

            return new HomeRentPick(true, winner.Street, winner.Number, call, furnished: false);
        }

        public static string Record(string localAppData, HomeRentPick? pick, int day)
        {
            if (pick == null || !pick.Rented)
            {
                return "";
            }

            var line = "home.rented version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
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

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static bool Open(HomeLot? lot)
        {
            return lot != null
                && lot.Available
                && !lot.Hamptons
                && lot.Street.Length > 0
                && lot.Number > 0
                && lot.DailyRent > 0m;
        }

        private static bool Afford(HomeLot lot, decimal cash, bool waiveDayRent)
        {
            var due = lot.Deposit + lot.LayoutPrice + (waiveDayRent ? 0m : lot.DailyRent);
            return cash >= due;
        }

        private static HomeRentPick None()
        {
            return new HomeRentPick(false, "", 0, "", false);
        }
    }

    public static class HomeDesign
    {
        public const string InstallCall = "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet";

        public static string Pick(IReadOnlyList<string>? names)
        {
            if (names == null || names.Count == 0)
            {
                return "";
            }

            foreach (var name in names)
            {
                if (string.Equals(name, "Modern", StringComparison.OrdinalIgnoreCase))
                {
                    return name ?? "";
                }
            }

            return names[0] ?? "";
        }

        public static decimal Price(decimal fee, decimal layout, decimal sold)
        {
            var due = fee + layout - sold;
            return due < 0m ? 0m : due;
        }

        public static bool Afford(decimal price, decimal cash)
        {
            return cash >= price;
        }

        public static bool Needs(IEnumerable<string>? placed, IEnumerable<string>? layout)
        {
            var wanted = Names(layout);
            if (wanted.Count == 0)
            {
                return false;
            }

            var have = Names(placed);
            foreach (var item in wanted)
            {
                if (!have.Contains(item))
                {
                    return true;
                }
            }

            return false;
        }

        public static string Record(
            string localAppData,
            string street,
            int number,
            string design,
            decimal price,
            int day)
        {
            if (string.IsNullOrEmpty(street) || number <= 0 || string.IsNullOrEmpty(design))
            {
                return "";
            }

            var line = "home.designed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " design=" + design
                + " price=" + price.ToString(CultureInfo.InvariantCulture)
                + " call=" + InstallCall;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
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

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static HashSet<string> Names(IEnumerable<string>? items)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (items == null)
            {
                return names;
            }

            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item))
                {
                    names.Add(item);
                }
            }

            return names;
        }
    }
}
