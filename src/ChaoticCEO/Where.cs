using System.Collections.Generic;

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
            int businessesInNeighborhood = 0)
        {
            Street = street ?? "";
            Number = number;
            FamilyOnStreet = familyOnStreet;
            Traffic = traffic;
            DailyRent = dailyRent;
            Cost = cost;
            Neighborhood = neighborhood ?? "";
            BusinessesInNeighborhood = businessesInNeighborhood;
        }

        public string Street { get; }

        public int Number { get; }

        public int FamilyOnStreet { get; }

        public decimal Traffic { get; }

        public decimal DailyRent { get; }

        public decimal Cost { get; }

        public string Neighborhood { get; }

        public int BusinessesInNeighborhood { get; }
    }

    public sealed class SitePick
    {
        public SitePick(string street, int number, bool chosen)
        {
            Street = street ?? "";
            Number = number;
            Chosen = chosen;
        }

        public string Street { get; }

        public int Number { get; }

        public bool Chosen { get; }

        public static SitePick None()
        {
            return new SitePick("", 0, false);
        }
    }

    public static class Where
    {
        public const int SiteClusterMin = 2;

        public const int WholesalerDistrictMax = 3;

        public const int PreGoldDistrictMax = 7;

        public const int ContestedPeaceCap = 2;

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
    }
}
