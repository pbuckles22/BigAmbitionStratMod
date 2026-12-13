using System;

namespace ChaoticCEO
{
    // 10.5-cash.1. Seed gym cover at 0.95× live district market. Never stamp the labor $8.00 bill.
    // Pre-HQ nightly +PriceStep while satisfaction holds. Pricing Manager owns peacetime after bind.
    public static class GymCover
    {
        public const decimal SeedFactor = 0.95m;

        public const decimal LaborEight = 8.00m;

        public static PricePick Seed(decimal liveDistrictMarket, string? entranceFee = null)
        {
            var item = Modes.Fee(BusinessTypes.Gym, entranceFee);
            if (item.Length == 0 || liveDistrictMarket <= 0m)
            {
                return PricePick.None();
            }

            var price = decimal.Round(liveDistrictMarket * SeedFactor, 2, MidpointRounding.AwayFromZero);
            if (price <= 0m)
            {
                return PricePick.None();
            }

            return new PricePick(item, price, true);
        }

        public static PricePick Climb(
            decimal currentPrice,
            decimal satisfaction,
            bool pricingManagerOwns,
            string? entranceFee = null)
        {
            var item = Modes.Fee(BusinessTypes.Gym, entranceFee);
            if (item.Length == 0 || currentPrice <= 0m)
            {
                return PricePick.None();
            }

            if (pricingManagerOwns || Fraction(satisfaction) < Prices.PriceSatisfied)
            {
                return new PricePick(item, currentPrice, true);
            }

            var raised = decimal.Round(currentPrice * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero);
            return new PricePick(item, raised, true);
        }

        public static PricePick Night(
            decimal currentPrice,
            decimal liveDistrictMarket,
            decimal satisfaction,
            bool pricingManagerOwns,
            string? entranceFee = null)
        {
            var seed = Seed(liveDistrictMarket, entranceFee);
            if (currentPrice <= 0m || (currentPrice == LaborEight && seed.Chosen && seed.Price != LaborEight))
            {
                return seed;
            }

            return Climb(currentPrice, satisfaction, pricingManagerOwns, entranceFee);
        }

        private static decimal Fraction(decimal satisfaction)
        {
            return satisfaction > 1m ? satisfaction / 100m : satisfaction;
        }
    }
}
