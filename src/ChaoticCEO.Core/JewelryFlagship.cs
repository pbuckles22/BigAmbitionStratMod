using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    // 10.6a.5. One M1 jewelry flagship after Jewelrystore Hub exists, so the
    // factory→hub chain has a retail shelf for expensive jewelry.
    public static class JewelryFlagship
    {
        public const int Capacity = 75;

        public const string Size = FactoryConnect.FlagshipSize;

        public const string Type = FactoryConnect.FlagshipType;

        public const string Design = FactoryConnect.FlagshipDesign;

        public const string BuildingType = "ba:buildingtype_retail";

        public const int ContestedPeaceCap = 2;

        public const int InFlight = 1;

        public const int Growth = 3;

        public const int SelfFundDays = 2;

        public const string RentTarget = "jewelry-m1";

        public const string StampTarget = "jewelry-m1-stamp";

        public static bool ShouldRent(bool jewelryHubOwned, int flagshipCount)
        {
            return FactoryConnect.ShouldRentJewelryFlagship(jewelryHubOwned, flagshipCount > 0);
        }

        public static bool NeedsQueueQuote(bool jewelryHubOwned, int flagshipCount, bool unfitted)
        {
            return (unfitted && flagshipCount > 0) || ShouldRent(jewelryHubOwned, flagshipCount);
        }

        public static bool IsFlagshipLot(string? size, int capacity)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return code == Size && capacity >= Capacity;
        }

        public static bool SkipStarterFitOut(string? type, string? size, int capacity)
        {
            return string.Equals(type, Type, StringComparison.OrdinalIgnoreCase)
                && IsFlagshipLot(size, capacity);
        }

        public static decimal Need(decimal lotCost, decimal stampDue, decimal finishDue)
        {
            var lot = lotCost > 0m ? lotCost : 0m;
            var stamp = stampDue > 0m ? stampDue : 0m;
            var finish = finishDue > 0m ? finishDue : 0m;
            return lot + stamp + finish;
        }

        public static decimal DurableAvailable(decimal available, decimal continuitySpend)
        {
            var left = available - (continuitySpend > 0m ? continuitySpend : 0m);
            return left > 0m ? left : 0m;
        }

        public static bool LooksSelfFundable(decimal shortfall, decimal dailyProfit)
        {
            if (shortfall < 0m)
            {
                shortfall = 0m;
            }

            return dailyProfit > 0m && shortfall <= dailyProfit * SelfFundDays;
        }

        public static bool IsQueuedTarget(string? target)
        {
            return target == RentTarget || target == StampTarget;
        }

        public static decimal CheapestLegalLotCost(
            IReadOnlyList<RetailLot>? lots,
            IReadOnlyList<OwnedLot>? owned)
        {
            decimal cheapest = 0m;
            var found = false;
            if (lots == null)
            {
                return 0m;
            }

            foreach (var lot in lots)
            {
                if (lot == null || lot.Street.Length == 0 || lot.Number <= 0)
                {
                    continue;
                }

                if (!IsFlagshipLot(lot.Size, lot.Capacity))
                {
                    continue;
                }

                if (!DistrictAllowed(lot.Neighborhood, lot.TradingInDistrict))
                {
                    continue;
                }

                if (HasTypeInDistrict(owned, lot.Neighborhood))
                {
                    continue;
                }

                if (!found || lot.Cost < cheapest)
                {
                    cheapest = lot.Cost > 0m ? lot.Cost : 0m;
                    found = true;
                }
            }

            return found ? cheapest : 0m;
        }

        public static bool TryQueue(
            bool jewelryHubOwned,
            int flagshipCount,
            bool unfitted,
            decimal lotCost,
            decimal stampDue,
            decimal finishDue,
            out int tier,
            out string target,
            out decimal cost)
        {
            tier = 0;
            target = "";
            cost = 0m;
            if (stampDue <= 0m)
            {
                return false;
            }

            if (unfitted && flagshipCount > 0)
            {
                tier = InFlight;
                target = StampTarget;
                cost = Need(0m, stampDue, finishDue);
                return cost > 0m;
            }

            if (!ShouldRent(jewelryHubOwned, flagshipCount))
            {
                return false;
            }

            tier = Growth;
            target = RentTarget;
            cost = Need(lotCost, stampDue, finishDue);
            return cost > 0m;
        }

        public static string MissLine(int day, string reason, decimal need, decimal stamp, decimal avail)
        {
            return "retail.missed version=" + FactoryConnect.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "")
                + " need=" + need.ToString(CultureInfo.InvariantCulture)
                + " stamp=" + stamp.ToString(CultureInfo.InvariantCulture)
                + " avail=" + avail.ToString(CultureInfo.InvariantCulture);
        }

        public static RetailPick Pick(
            IReadOnlyList<RetailLot>? lots,
            IReadOnlyList<OwnedLot>? owned,
            decimal cash,
            decimal reserve,
            decimal stampDue,
            decimal finishDue)
        {
            if (lots == null || lots.Count == 0)
            {
                return RetailPick.None("no-lot");
            }

            if (stampDue <= 0m)
            {
                return RetailPick.None("no-layout");
            }

            var fitDue = stampDue + (finishDue > 0m ? finishDue : 0m);
            var headroom = cash - reserve;
            RetailLot? best = null;
            var sawLot = false;
            var sawPeace = false;
            var sawDuplicate = false;
            var sawCashHold = false;
            foreach (var lot in lots)
            {
                if (lot == null || lot.Street.Length == 0 || lot.Number <= 0)
                {
                    continue;
                }

                if (!IsFlagshipLot(lot.Size, lot.Capacity))
                {
                    continue;
                }

                sawLot = true;
                if (!DistrictAllowed(lot.Neighborhood, lot.TradingInDistrict))
                {
                    sawPeace = true;
                    continue;
                }

                if (HasTypeInDistrict(owned, lot.Neighborhood))
                {
                    sawDuplicate = true;
                    continue;
                }

                if (lot.Cost + fitDue > headroom)
                {
                    sawCashHold = true;
                    continue;
                }

                if (best == null || Better(lot, best))
                {
                    best = lot;
                }
            }

            if (best != null)
            {
                return new RetailPick(best.Street, best.Number, best.Size, best.Neighborhood, true);
            }

            if (!sawLot)
            {
                return RetailPick.None("no-lot");
            }

            if (sawCashHold)
            {
                return RetailPick.None("cash");
            }

            if (sawDuplicate)
            {
                return RetailPick.None("duplicate");
            }

            return RetailPick.None(sawPeace ? "peace" : "no-lot");
        }

        private static bool DistrictAllowed(string? neighborhood, int tradingBusinesses)
        {
            if (IsSafeDistrict(neighborhood))
            {
                return true;
            }

            return tradingBusinesses < ContestedPeaceCap;
        }

        private static bool IsSafeDistrict(string? neighborhood)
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

        private static bool HasTypeInDistrict(IReadOnlyList<OwnedLot>? owned, string neighborhood)
        {
            if (owned == null)
            {
                return false;
            }

            foreach (var lot in owned)
            {
                if (lot != null
                    && string.Equals(lot.Neighborhood, neighborhood, StringComparison.OrdinalIgnoreCase)
                    && lot.BusinessType == Type)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Better(RetailLot candidate, RetailLot incumbent)
        {
            var candidateSafe = IsSafeDistrict(candidate.Neighborhood);
            var incumbentSafe = IsSafeDistrict(incumbent.Neighborhood);
            if (candidateSafe != incumbentSafe)
            {
                return candidateSafe;
            }

            if (candidate.Traffic != incumbent.Traffic)
            {
                return candidate.Traffic > incumbent.Traffic;
            }

            if (candidate.Cost != incumbent.Cost)
            {
                return candidate.Cost < incumbent.Cost;
            }

            return string.Compare(candidate.Street, incumbent.Street, StringComparison.OrdinalIgnoreCase) < 0;
        }
    }
}
