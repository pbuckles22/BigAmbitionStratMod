using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class StarterOffer
    {
        public StarterOffer(string businessType, string layout, decimal dailyProfit)
        {
            BusinessType = businessType ?? "";
            Layout = layout ?? "";
            DailyProfit = dailyProfit;
        }

        public string BusinessType { get; }

        public string Layout { get; }

        public decimal DailyProfit { get; }
    }

    public sealed class StarterPick
    {
        public StarterPick(
            string businessType,
            string layout,
            string name,
            bool loaded,
            string call,
            int openFrom,
            int openTo)
        {
            BusinessType = businessType ?? "";
            Layout = layout ?? "";
            Name = name ?? "";
            Loaded = loaded;
            Call = call ?? "";
            OpenFrom = openFrom;
            OpenTo = openTo;
        }

        public string BusinessType { get; }

        public string Layout { get; }

        public string Name { get; }

        public bool Loaded { get; }

        public string Call { get; }

        public int OpenFrom { get; }

        public int OpenTo { get; }
    }

    public static class Starter
    {
        public static IReadOnlyList<StarterOffer> StageOne()
        {
            return new[]
            {
                new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 40m),
                new StarterOffer(BusinessTypes.Florist, "FloristWholesalers", 25m),
                new StarterOffer(BusinessTypes.FastFoodRestaurant, "FastFoodKabob", 30m),
            };
        }

        /// <summary>Store #1. Gym wins. Goods stay available for a later explicit open.</summary>
        public static IReadOnlyList<StarterOffer> Catalog()
        {
            return new[]
            {
                new StarterOffer(BusinessTypes.Gym, "GymWholesalers", 80m),
                new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 40m),
                new StarterOffer(BusinessTypes.Florist, "FloristWholesalers", 25m),
                new StarterOffer(BusinessTypes.FastFoodRestaurant, "FastFoodKabob", 30m),
            };
        }

        public static StarterPick Choose(
            IReadOnlyList<StarterOffer>? offers,
            bool alreadyOpen,
            ApiNote? api,
            string? businessType = null)
        {
            var call = api == null ? "" : api.Call("clone");
            var known = businessType ?? "";
            if (known == BusinessTypes.Empty)
            {
                known = "";
            }

            if (known.Length > 0)
            {
                var modeLayout = Modes.FitOut(known);
                if (alreadyOpen || call.Length == 0 || modeLayout.Length == 0)
                {
                    return new StarterPick(known, "", "", false, call, 0, 0);
                }

                Hours(known, out var knownFrom, out var knownTo);
                return new StarterPick(
                    known,
                    modeLayout,
                    StoreName(known),
                    true,
                    call,
                    knownFrom,
                    knownTo);
            }

            if (alreadyOpen || offers == null || call.Length == 0)
            {
                return None();
            }

            var winner = Winner(offers);
            if (winner == null)
            {
                return None();
            }

            var layout = Modes.FitOut(winner.BusinessType);
            if (layout.Length == 0)
            {
                layout = winner.Layout;
            }

            Hours(winner.BusinessType, out var openFrom, out var openTo);
            return new StarterPick(
                winner.BusinessType,
                layout,
                StoreName(winner.BusinessType),
                true,
                call,
                openFrom,
                openTo);
        }

        public static string Stamp(string localAppData, StarterPick? pick, BuildingRent? rent, int day)
        {
            if (pick == null || !pick.Loaded || rent == null || !rent.Rented)
            {
                return "";
            }

            var call = GameApi.Live().Call("stamp");
            if (call.Length == 0)
            {
                return "";
            }

            var line = "layout.stamped version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + pick.BusinessType
                + " layout=" + pick.Layout
                + " open=" + pick.OpenFrom.ToString(CultureInfo.InvariantCulture)
                + "-" + pick.OpenTo.ToString(CultureInfo.InvariantCulture)
                + " call=" + call;
            var stamped = AppendOnce(localAppData, line);
            if (stamped.Length > 0)
            {
                SchedulePolicy.Record(
                    localAppData,
                    pick,
                    rent,
                    day,
                    SchedulePolicy.ForBusiness(pick.BusinessType, 1));
            }

            return stamped;
        }

        public static string Record(
            string localAppData,
            StarterPick? pick,
            BuildingRent? rent,
            int day,
            bool hasItems = true,
            string? call = null,
            string? neighborhood = null)
        {
            if (!hasItems || pick == null || !pick.Loaded || rent == null || !rent.Rented)
            {
                return "";
            }

            var named = string.IsNullOrEmpty(call) ? pick.Call : call;
            var line = "layout.loaded version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + pick.BusinessType
                + " layout=" + pick.Layout
                + " open=" + pick.OpenFrom.ToString(CultureInfo.InvariantCulture)
                + "-" + pick.OpenTo.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(neighborhood))
            {
                line += " neighborhood=" + neighborhood.Trim();
            }

            line += " call=" + named;
            return AppendOnce(localAppData, line);
        }

        public static string Miss(string localAppData, StarterPick pick, BuildingRent rent, int day)
        {
            var line = "layout.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + pick.BusinessType
                + " layout=" + pick.Layout
                + " call=" + pick.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + System.Environment.NewLine);
            return line;
        }

        public static string Skip(string localAppData, int day)
        {
            var line = "layout.skipped version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=open";
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in File.ReadAllLines(path))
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

            File.AppendAllText(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }

        /// <summary>
        /// One `store.named` line per distinct name. Log only; the save write is StarterBridge.Stamp.
        /// </summary>
        public static string RecordName(string localAppData, int day, string? street, int number, string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            var line = "store.named version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " name=" + name.Replace(" ", "_");
            return AppendOnce(localAppData, line);
        }

        /// <summary>
        /// Store name the game must not repeat: base name, then the address (when known), then the neighborhood initials.
        /// </summary>
        public static string BusinessName(string? businessType, string? neighborhood, string? street, int number)
        {
            var baseName = StoreName(businessType ?? "");
            if (baseName.Length == 0)
            {
                return "";
            }

            var place = PlaceToken(street, number);
            var initials = Initials(neighborhood);
            if (place.Length == 0 && initials.Length == 0)
            {
                return baseName;
            }

            if (place.Length == 0)
            {
                return baseName + " " + initials;
            }

            if (initials.Length == 0)
            {
                return baseName + " " + place;
            }

            return baseName + " " + place + " " + initials;
        }

        public static string Initials(string? neighborhood)
        {
            var display = DisplayNeighborhood(neighborhood);
            if (display.Length == 0)
            {
                return "";
            }

            var letters = "";
            foreach (var word in display.Split(' '))
            {
                if (word.Length == 0)
                {
                    continue;
                }

                letters += char.ToUpperInvariant(word[0]);
            }

            return letters;
        }

        public static bool BuildingTypeMatches(string? buildingType, string? suitableBuildingType)
        {
            var actual = (buildingType ?? "").Trim();
            var required = (suitableBuildingType ?? "").Trim();
            if (actual.Length == 0 || required.Length == 0)
            {
                return false;
            }

            return string.Equals(actual, required, StringComparison.OrdinalIgnoreCase);
        }

        private static string DisplayNeighborhood(string? neighborhood)
        {
            var text = (neighborhood ?? "").Trim();
            if (text.StartsWith("ba:", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(3);
            }

            const string prefix = "neighborhood_";
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(prefix.Length);
            }

            text = text.Replace('_', ' ').Trim();
            var key = text.Replace(" ", "").Replace("'", "");
            if (key.Equals("garmentdistrict", StringComparison.OrdinalIgnoreCase))
            {
                return "Garment District";
            }

            if (key.Equals("hellskitchen", StringComparison.OrdinalIgnoreCase))
            {
                return "Hell's Kitchen";
            }

            if (key.Equals("murrayhill", StringComparison.OrdinalIgnoreCase))
            {
                return "Murray Hill";
            }

            if (key.Equals("midtown", StringComparison.OrdinalIgnoreCase))
            {
                return "Midtown";
            }

            if (key.Equals("lowermanhattan", StringComparison.OrdinalIgnoreCase))
            {
                return "Lower Manhattan";
            }

            if (key.Equals("industrycity", StringComparison.OrdinalIgnoreCase))
            {
                return "Industry City";
            }

            if (key.Equals("thehamptons", StringComparison.OrdinalIgnoreCase))
            {
                return "The Hamptons";
            }

            return text;
        }

        private static string PlaceToken(string? street, int number)
        {
            if (number <= 0)
            {
                return "";
            }

            var id = (street ?? "").Trim().ToLowerInvariant();
            const string streetPrefix = "ba:street_";
            if (id.StartsWith(streetPrefix, StringComparison.Ordinal))
            {
                id = id.Substring(streetPrefix.Length);
            }

            var kind = "";
            if (id.EndsWith("avenue", StringComparison.Ordinal))
            {
                kind = "AV";
                id = id.Substring(0, id.Length - "avenue".Length);
            }
            else if (id.EndsWith("street", StringComparison.Ordinal))
            {
                kind = "ST";
                id = id.Substring(0, id.Length - "street".Length);
            }
            else if (id.EndsWith("boulevard", StringComparison.Ordinal))
            {
                kind = "BL";
                id = id.Substring(0, id.Length - "boulevard".Length);
            }

            var digit = Ordinal(id);
            if (digit.Length == 0 || kind.Length == 0)
            {
                return number.ToString(CultureInfo.InvariantCulture);
            }

            return digit + kind + number.ToString(CultureInfo.InvariantCulture);
        }

        private static string Ordinal(string street)
        {
            if (street.StartsWith("twelfth", StringComparison.Ordinal)) return "12";
            if (street.StartsWith("eleventh", StringComparison.Ordinal)) return "11";
            if (street.StartsWith("tenth", StringComparison.Ordinal)) return "10";
            if (street.StartsWith("ninth", StringComparison.Ordinal)) return "9";
            if (street.StartsWith("eighth", StringComparison.Ordinal)) return "8";
            if (street.StartsWith("seventh", StringComparison.Ordinal)) return "7";
            if (street.StartsWith("sixth", StringComparison.Ordinal)) return "6";
            if (street.StartsWith("fifth", StringComparison.Ordinal)) return "5";
            if (street.StartsWith("fourth", StringComparison.Ordinal)) return "4";
            if (street.StartsWith("third", StringComparison.Ordinal)) return "3";
            if (street.StartsWith("second", StringComparison.Ordinal)) return "2";
            if (street.StartsWith("first", StringComparison.Ordinal)) return "1";
            return "";
        }

        private static bool StageOneType(string businessType)
        {
            return BusinessTypes.IsStarter(businessType);
        }

        private static void Hours(string businessType, out int openFrom, out int openTo)
        {
            var template = SchedulePolicy.ForBusiness(businessType, 1);
            openFrom = template.OpenHour;
            openTo = template.CloseHour;
        }

        private static string StoreName(string businessType)
        {
            if (businessType == BusinessTypes.GiftShop)
            {
                return "Starter Gift";
            }

            if (businessType == BusinessTypes.Florist)
            {
                return "Starter Florist";
            }

            if (businessType == BusinessTypes.FastFoodRestaurant)
            {
                return "Starter Kabob";
            }

            if (businessType == BusinessTypes.Hairdresser)
            {
                return "Starter Hair";
            }

            if (businessType == BusinessTypes.LawFirm)
            {
                return "Starter Law";
            }

            if (businessType == BusinessTypes.WebDevelopmentAgency)
            {
                return "Starter Web";
            }

            if (businessType == BusinessTypes.GraphicsDesignAgency)
            {
                return "Starter Graphics";
            }

            if (businessType == BusinessTypes.Gym)
            {
                return "Starter Gym";
            }

            if (businessType == BusinessTypes.Headquarters)
            {
                return "Headquarters";
            }

            return "";
        }

        public static bool Hold(StarterPick? pick)
        {
            return pick == null || (!pick.Loaded && pick.BusinessType.Length == 0);
        }

        /// <summary>
        /// Why <see cref="Choose"/> returned an empty pick. A known business type is not this path.
        /// </summary>
        public static string EmptyBranch(
            IReadOnlyList<StarterOffer>? offers,
            bool alreadyOpen,
            ApiNote? api,
            string? businessType = null)
        {
            var known = businessType ?? "";
            if (known == BusinessTypes.Empty)
            {
                known = "";
            }

            if (known.Length > 0)
            {
                return "";
            }

            if (alreadyOpen)
            {
                return "already-open";
            }

            var call = api == null ? "" : api.Call("clone");
            if (offers == null || call.Length == 0)
            {
                return "clone-empty";
            }

            return Winner(offers) == null ? "no-offer" : "";
        }

        public static string NoPickLine(
            int day,
            string street,
            int number,
            string? buildingType,
            string? businessType,
            int offers,
            string? branch)
        {
            return NamedBlock.Line(day, "fitout", "no-pick", street, number)
                + " building=" + OneToken(buildingType)
                + " type=" + OneToken(businessType)
                + " offers=" + offers.ToString(CultureInfo.InvariantCulture)
                + " branch=" + OneToken(branch);
        }

        private static StarterOffer? Winner(IReadOnlyList<StarterOffer> offers)
        {
            StarterOffer? winner = null;
            foreach (var offer in offers)
            {
                if (offer == null
                    || !StageOneType(offer.BusinessType)
                    || offer.Layout.Length == 0
                    || offer.DailyProfit < 0m)
                {
                    continue;
                }

                if (winner == null || offer.DailyProfit >= winner.DailyProfit)
                {
                    winner = offer;
                }
            }

            return winner;
        }

        private static string OneToken(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            return value.Replace(' ', '_');
        }

        public static bool Settle(StarterWatch? watch, object? save, StarterPick? pick)
        {
            if (watch == null || Hold(pick))
            {
                return false;
            }

            watch.Mark(save);
            return true;
        }

        private static StarterPick None()
        {
            return new StarterPick("", "", "", false, "", 0, 0);
        }
    }

    public sealed class StarterWatch
    {
        private object? _seen;

        public bool Due(object? save)
        {
            return save != null && !ReferenceEquals(_seen, save);
        }

        public void Mark(object? save)
        {
            _seen = save;
        }
    }
}
