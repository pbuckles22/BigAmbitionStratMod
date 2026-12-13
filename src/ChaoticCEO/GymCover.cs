using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    // 10.5-cash.1 / .1b. Seed gym cover at 0.95× live district market. Never stamp the labor $8.00 bill.
    // Pre-HQ night: FluidPricing Regime 1 (units-held climb, ceiling refuse, profit step-back, cooldown).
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

        public static FluidPricePick Climb(
            decimal currentPrice,
            decimal satisfaction,
            bool pricingManagerOwns,
            decimal floor = 0m,
            decimal ceiling = 0m,
            int priorUnits = 0,
            int currentUnits = 0,
            int cooldownRemaining = 0,
            IReadOnlyList<ItemSoldPerPriceEntry>? trials = null,
            string? entranceFee = null,
            decimal competitor = 0m,
            decimal utilization = 0m)
        {
            var item = Modes.Fee(BusinessTypes.Gym, entranceFee);
            if (item.Length == 0 || currentPrice <= 0m)
            {
                return FluidPricePick.None();
            }

            if (pricingManagerOwns)
            {
                return new FluidPricePick(
                    item,
                    currentPrice,
                    currentPrice,
                    true,
                    false,
                    FluidPricing.ModeHoldOptimal,
                    Math.Max(0, cooldownRemaining));
            }

            return FluidPricing.Decide(
                item,
                currentPrice,
                unitCost: 0m,
                floor: floor > 0m ? floor : currentPrice,
                ceiling: ceiling,
                market: 0m,
                priorUnits: priorUnits,
                currentUnits: currentUnits,
                satisfaction: satisfaction,
                cooldownRemaining: cooldownRemaining,
                trials: trials,
                competitor: competitor,
                utilization: utilization,
                primarySku: true);
        }

        public static FluidPricePick Night(
            decimal currentPrice,
            decimal liveDistrictMarket,
            decimal satisfaction,
            bool pricingManagerOwns,
            decimal ceiling = 0m,
            int priorUnits = 0,
            int currentUnits = 0,
            int cooldownRemaining = 0,
            IReadOnlyList<ItemSoldPerPriceEntry>? trials = null,
            string? entranceFee = null,
            decimal competitor = 0m,
            decimal utilization = 0m)
        {
            var seed = Seed(liveDistrictMarket, entranceFee);
            if (currentPrice <= 0m || (currentPrice == LaborEight && seed.Chosen && seed.Price != LaborEight))
            {
                if (!seed.Chosen)
                {
                    return FluidPricePick.None();
                }

                return new FluidPricePick(
                    seed.Item,
                    currentPrice <= 0m ? 0m : currentPrice,
                    seed.Price,
                    true,
                    seed.Price != currentPrice,
                    FluidPricing.ModeSeedMarket,
                    0);
            }

            return Climb(
                currentPrice,
                satisfaction,
                pricingManagerOwns,
                floor: seed.Chosen ? seed.Price : currentPrice,
                ceiling: ceiling,
                priorUnits: priorUnits,
                currentUnits: currentUnits,
                cooldownRemaining: cooldownRemaining,
                trials: trials,
                entranceFee: entranceFee,
                competitor: competitor,
                utilization: utilization);
        }
    }
}
