using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class SiteCandidate
    {
        public SiteCandidate(
            string street,
            int number,
            int familyOnStreet,
            decimal traffic,
            decimal dailyRent,
            decimal cost,
            string neighborhood = "",
            int businessesInNeighborhood = 0,
            int capacity = 0,
            decimal fullCapexNeed = 0m)
        {
            Street = street ?? "";
            Number = number;
            FamilyOnStreet = familyOnStreet;
            Traffic = traffic;
            DailyRent = dailyRent;
            Cost = cost;
            Neighborhood = neighborhood ?? "";
            BusinessesInNeighborhood = businessesInNeighborhood;
            Capacity = capacity > 0 ? capacity : 0;
            FullCapexNeed = fullCapexNeed > 0m ? fullCapexNeed : cost;
        }

        public string Street { get; }

        public int Number { get; }

        public int FamilyOnStreet { get; }

        public decimal Traffic { get; }

        public decimal DailyRent { get; }

        public decimal Cost { get; }

        public string Neighborhood { get; }

        public int BusinessesInNeighborhood { get; }

        public int Capacity { get; }

        public decimal FullCapexNeed { get; }
    }

    public sealed class OwnedLot
    {
        public OwnedLot(
            string street,
            int number,
            string neighborhood,
            string businessType,
            bool trading,
            int capacity = 0)
        {
            Street = street ?? "";
            Number = number;
            Neighborhood = neighborhood ?? "";
            BusinessType = businessType ?? "";
            Trading = trading;
            Capacity = capacity > 0 ? capacity : 0;
        }

        public string Street { get; }

        public int Number { get; }

        public string Neighborhood { get; }

        public string BusinessType { get; }

        public bool Trading { get; }

        public int Capacity { get; }
    }

    public sealed class SitePick
    {
        public SitePick(string street, int number, bool chosen, string reason = "", string rejected = "")
        {
            Street = street ?? "";
            Number = number;
            Chosen = chosen;
            Reason = reason ?? "";
            Rejected = rejected ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public bool Chosen { get; }

        public string Reason { get; }

        public string Rejected { get; }

        public static SitePick None(string reason = "", string rejected = "")
        {
            return new SitePick("", 0, false, reason, rejected);
        }
    }

    public static class Where
    {
        public const int SiteClusterMin = 2;

        public const int WholesalerDistrictMax = 3;

        public const int PreGoldDistrictMax = 7;

        public const int ContestedPeaceCap = 2;

        public const int Stage1GymCap = 3;

        public const int Stage1GymHardMax = 4;

        public const int LaterCapacityFloor = 30;

        public const int StackCapacity = 15;

        public const decimal LaterTrafficFloor = 35m;

        public const string ReasonScore = "score";

        public const string ReasonStack = "stack";

        public const string ReasonPeace = "peace";

        public const string ReasonDuplicate = "duplicate";

        public const string ReasonGymCap = "gymcap";

        public static decimal NormalizedRent(decimal dailyRent)
        {
            return dailyRent > 0m ? dailyRent : 1m;
        }

        public static bool IsSafeDistrict(string? neighborhood)
        {
            if (string.IsNullOrWhiteSpace(neighborhood))
            {
                return false;
            }

            var key = neighborhood.Trim().ToLowerInvariant();
            return key == "ba:neighborhood_lowermanhattan"
                || key == "lower manhattan"
                || key == "ba:neighborhood_industrycity"
                || key == "industry city"
                || key == "ba:neighborhood_thehamptons"
                || key == "the hamptons";
        }

        public static bool DistrictAllowed(string? neighborhood, int tradingBusinesses)
        {
            if (IsSafeDistrict(neighborhood))
            {
                return true;
            }

            return tradingBusinesses < ContestedPeaceCap;
        }

        public static SitePick DecideStageOne(
            IReadOnlyList<SiteCandidate>? sites,
            decimal cash,
            decimal reserve)
        {
            if (sites == null || sites.Count == 0)
            {
                return SitePick.None();
            }

            var open = new List<SiteCandidate>();
            foreach (var site in sites)
            {
                if (site == null || !DistrictAllowed(site.Neighborhood, site.BusinessesInNeighborhood))
                {
                    continue;
                }

                open.Add(site);
            }

            return Decide(open, cash, reserve);
        }

        // Mirrors BizManPresentation.RentBuilding (deposit + default layout + day-1 market rent).
        public static decimal UpfrontRentCost(decimal deposit, decimal defaultLayoutPrice, decimal dailyRent)
        {
            var dep = deposit > 0m ? deposit : 0m;
            var layout = defaultLayoutPrice > 0m ? defaultLayoutPrice : 0m;
            var rent = dailyRent > 0m ? dailyRent : 0m;
            return dep + layout + rent;
        }

        public static int Cap(bool importerRunning, bool goldOn)
        {
            if (!importerRunning)
            {
                return WholesalerDistrictMax;
            }

            if (!goldOn)
            {
                return PreGoldDistrictMax;
            }

            return int.MaxValue;
        }

        public static SitePick Decide(
            IReadOnlyList<SiteCandidate>? sites,
            decimal cash,
            decimal reserve,
            int districtCap)
        {
            if (sites == null || sites.Count == 0)
            {
                return SitePick.None();
            }

            var open = new List<SiteCandidate>();
            foreach (var site in sites)
            {
                if (site == null || site.BusinessesInNeighborhood >= districtCap)
                {
                    continue;
                }

                open.Add(site);
            }

            return Decide(open, cash, reserve);
        }

        public static SitePick Decide(
            IReadOnlyList<SiteCandidate>? sites,
            decimal cash,
            decimal reserve)
        {
            if (sites == null || sites.Count == 0)
            {
                return SitePick.None();
            }

            var room = cash - reserve;
            SiteCandidate? winner = null;
            var winnerCluster = false;
            var winnerRatio = 0m;
            foreach (var site in sites)
            {
                if (site == null
                    || site.Street.Length == 0
                    || site.Number <= 0
                    || site.DailyRent <= 0m
                    || site.Cost > room)
                {
                    continue;
                }

                var cluster = site.FamilyOnStreet >= SiteClusterMin;
                var ratio = site.Traffic / site.DailyRent;
                if (winner == null)
                {
                    winner = site;
                    winnerCluster = cluster;
                    winnerRatio = ratio;
                    continue;
                }

                if (cluster && !winnerCluster)
                {
                    winner = site;
                    winnerCluster = true;
                    winnerRatio = ratio;
                    continue;
                }

                if (!cluster && winnerCluster)
                {
                    continue;
                }

                if (ratio >= winnerRatio)
                {
                    winner = site;
                    winnerRatio = ratio;
                }
            }

            return winner == null
                ? SitePick.None()
                : new SitePick(winner.Street, winner.Number, true);
        }

        public static bool OffersLayout(bool hasStarterOffer)
        {
            return Rent.IsLotRentable(
                availableForRent: true,
                rentedByPlayer: false,
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                hasStarterOffer: hasStarterOffer);
        }

        public static IReadOnlyList<SiteCandidate> OpenForLaterStore(
            IReadOnlyList<SiteCandidate>? sites,
            IReadOnlyList<bool>? hasStarterOffer)
        {
            var open = new List<SiteCandidate>();
            if (sites == null)
            {
                return open;
            }

            for (var index = 0; index < sites.Count; index++)
            {
                var site = sites[index];
                var hasOffer = hasStarterOffer != null
                    && index < hasStarterOffer.Count
                    && hasStarterOffer[index];
                if (site == null || !OffersLayout(hasOffer))
                {
                    continue;
                }

                open.Add(site);
            }

            return open;
        }

        public static SitePick DecideLaterStore(
            IReadOnlyList<SiteCandidate>? sites,
            IReadOnlyList<bool>? hasStarterOffer,
            decimal cash,
            decimal reserve)
        {
            return DecideStageOne(OpenForLaterStore(sites, hasStarterOffer), cash, reserve);
        }

        // 10.5-cash.9. From Store #2: joint site score, then the gym cap.
        // Doctrine: strategy/03_expansion_squatting_rivals.md.
        public static string LaterReject(
            SiteCandidate? site,
            IReadOnlyList<OwnedLot>? owned,
            string? pendingType)
        {
            if (site == null)
            {
                return "";
            }

            var type = pendingType ?? "";
            if (IsGym(type) && GymCount(owned) >= Stage1GymCap)
            {
                return ReasonGymCap;
            }

            if (!DistrictAllowed(site.Neighborhood, site.BusinessesInNeighborhood))
            {
                return ReasonPeace;
            }

            if (site.Capacity == StackCapacity && OnOwnedStreet(site, owned))
            {
                return ReasonStack;
            }

            if (SameTypeInDistrict(site, owned, type))
            {
                return ReasonDuplicate;
            }

            return "";
        }

        public static SitePick ScoreLaterStore(
            IReadOnlyList<SiteCandidate>? sites,
            IReadOnlyList<OwnedLot>? owned,
            decimal cash,
            decimal reserve,
            string? pendingType = null,
            decimal loanRoom = 0m)
        {
            var type = pendingType ?? "";
            if (IsGym(type) && GymCount(owned) >= Stage1GymCap)
            {
                return SitePick.None(ReasonGymCap);
            }

            if (sites == null || sites.Count == 0)
            {
                return SitePick.None();
            }

            var room = cash - reserve + (loanRoom > 0m ? loanRoom : 0m);
            SiteCandidate? winner = null;
            var winnerScore = 0;
            var winnerRatio = 0m;
            var rejected = "";
            foreach (var site in sites)
            {
                if (site == null
                    || site.Street.Length == 0
                    || site.Number <= 0
                    || site.DailyRent <= 0m
                    || site.FullCapexNeed > room)
                {
                    continue;
                }

                var reject = LaterReject(site, owned, type);
                if (reject.Length > 0)
                {
                    rejected = StrongerReject(rejected, reject);
                    continue;
                }

                var score = LaterScore(site, owned, type);
                var ratio = site.Traffic / site.DailyRent;
                if (winner == null
                    || score > winnerScore
                    || (score == winnerScore && ratio >= winnerRatio))
                {
                    winner = site;
                    winnerScore = score;
                    winnerRatio = ratio;
                }
            }

            return winner == null
                ? SitePick.None("", rejected)
                : new SitePick(winner.Street, winner.Number, true, ReasonScore, rejected);
        }

        public static int GymCount(IReadOnlyList<OwnedLot>? owned)
        {
            if (owned == null)
            {
                return 0;
            }

            var count = 0;
            foreach (var lot in owned)
            {
                if (lot != null && IsGym(lot.BusinessType))
                {
                    count++;
                }
            }

            return count;
        }

        public static IReadOnlyList<OwnedLot> LotsFromHealth(IReadOnlyList<StoreHealth>? owned)
        {
            var rows = new List<OwnedLot>();
            if (owned == null)
            {
                return rows;
            }

            foreach (var store in owned)
            {
                if (store == null || !SplitPlace(store.Place, out var street, out var number))
                {
                    continue;
                }

                rows.Add(new OwnedLot(
                    street,
                    number,
                    "",
                    BusinessTypes.Gym,
                    store.Selling,
                    0));
            }

            return rows;
        }

        private static int LaterScore(SiteCandidate site, IReadOnlyList<OwnedLot>? owned, string pendingType)
        {
            var score = 0;
            if (OfficeLeap.IsLawFirm(pendingType))
            {
                if (site.Capacity >= OfficeLeap.CapacityFloor)
                {
                    score += 4;
                }
                else if (site.Capacity >= LaterCapacityFloor)
                {
                    score += 2;
                }
            }
            else if (site.Capacity >= LaterCapacityFloor)
            {
                score += 4;
            }

            if (site.Traffic >= LaterTrafficFloor)
            {
                score += 2;
            }

            var spreadType = pendingType.Length > 0 ? pendingType : BusinessTypes.Gym;
            if (!SameTypeInDistrict(site, owned, spreadType)
                && site.Neighborhood.Length > 0)
            {
                score += 1;
            }

            return score;
        }

        private static string StrongerReject(string current, string next)
        {
            return RejectRank(next) > RejectRank(current) ? next : current;
        }

        private static int RejectRank(string reason)
        {
            if (reason == ReasonGymCap)
            {
                return 4;
            }

            if (reason == ReasonPeace)
            {
                return 3;
            }

            if (reason == ReasonDuplicate)
            {
                return 2;
            }

            if (reason == ReasonStack)
            {
                return 1;
            }

            return 0;
        }

        private static bool SameTypeInDistrict(
            SiteCandidate site,
            IReadOnlyList<OwnedLot>? owned,
            string pendingType)
        {
            if (owned == null || site.Neighborhood.Length == 0 || pendingType.Length == 0)
            {
                return false;
            }

            foreach (var lot in owned)
            {
                if (lot != null
                    && SameHood(lot.Neighborhood, site.Neighborhood)
                    && string.Equals(lot.BusinessType, pendingType, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool OnOwnedStreet(SiteCandidate site, IReadOnlyList<OwnedLot>? owned)
        {
            if (site.FamilyOnStreet >= 1)
            {
                return true;
            }

            if (owned == null)
            {
                return false;
            }

            foreach (var lot in owned)
            {
                if (lot != null
                    && string.Equals(lot.Street, site.Street, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameHood(string left, string right)
        {
            return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsGym(string? type)
        {
            return string.Equals(type, BusinessTypes.Gym, StringComparison.OrdinalIgnoreCase);
        }

        public static string RecordLater(
            string localAppData,
            SitePick? pick,
            int day)
        {
            if (pick == null || string.IsNullOrWhiteSpace(localAppData))
            {
                return "";
            }

            string line;
            if (pick.Chosen)
            {
                line = "site.scored version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " street=" + pick.Street
                    + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                    + " reason=" + (pick.Reason.Length > 0 ? pick.Reason : ReasonScore);
                if (pick.Rejected.Length > 0)
                {
                    line += " rejected=" + pick.Rejected;
                }
            }
            else if (pick.Reason.Length > 0 || pick.Rejected.Length > 0)
            {
                var hold = pick.Reason.Length > 0 ? pick.Reason : pick.Rejected;
                line = "site.held version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " reason=" + hold;
            }
            else
            {
                return "";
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

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static bool SplitPlace(string? place, out string street, out int number)
        {
            street = "";
            number = 0;
            if (string.IsNullOrWhiteSpace(place))
            {
                return false;
            }

            var trimmed = place.Trim();
            var split = trimmed.LastIndexOf(' ');
            if (split <= 0 || split == trimmed.Length - 1)
            {
                return false;
            }

            street = trimmed.Substring(0, split);
            return int.TryParse(trimmed.Substring(split + 1), out number) && number > 0;
        }
    }
}
