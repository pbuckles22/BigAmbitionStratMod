using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-cash.1b. Peacetime fluid night pass (Regime 10 + gym Regime 1).
    // Pure decision: units-held climb, live ceiling refuse, profit step-back, cooldown.
    public sealed class FluidPricePick
    {
        public FluidPricePick(
            string item,
            decimal oldPrice,
            decimal price,
            bool chosen,
            bool wrote,
            string mode,
            int cooldownRemaining)
        {
            Item = item ?? "";
            OldPrice = oldPrice;
            Price = price;
            Chosen = chosen;
            Wrote = wrote;
            Mode = mode ?? "";
            CooldownRemaining = cooldownRemaining;
        }

        public string Item { get; }

        public decimal OldPrice { get; }

        public decimal Price { get; }

        public bool Chosen { get; }

        public bool Wrote { get; }

        public string Mode { get; }

        public int CooldownRemaining { get; }

        public PricePick AsPricePick()
        {
            return Chosen ? new PricePick(Item, Price, true) : PricePick.None();
        }

        public static FluidPricePick None()
        {
            return new FluidPricePick("", 0m, 0m, false, false, "", 0);
        }
    }

    public static class FluidPricing
    {
        public const int CeilingCooldownDays = 5;

        public const string ModeYieldClimb = "yield_climb";

        public const string ModeProfitStepback = "profit_stepback";

        public const string ModeHoldOptimal = "hold_optimal";

        public const string ModeHoldCeiling = "hold_ceiling";

        public const string ModeHoldCooldown = "hold_cooldown";

        public const string ModeSeedMarket = "seed_market";

        public static FluidPricePick Decide(
            string? item,
            decimal currentPrice,
            decimal unitCost,
            decimal floor,
            decimal ceiling,
            decimal market,
            int priorUnits,
            int currentUnits,
            decimal satisfaction,
            int cooldownRemaining,
            IReadOnlyList<ItemSoldPerPriceEntry>? trials)
        {
            var name = item ?? "";
            if (name.Length == 0 || currentPrice <= 0m)
            {
                return FluidPricePick.None();
            }

            var sat = Fraction(satisfaction);
            var cooldown = Math.Max(0, cooldownRemaining);

            if (currentUnits < priorUnits || sat < Prices.PriceSatisfied)
            {
                var stepped = StepBack(name, currentPrice, unitCost, floor, trials);
                if (stepped != null)
                {
                    return new FluidPricePick(
                        name,
                        currentPrice,
                        stepped.Price,
                        true,
                        stepped.Price != currentPrice,
                        ModeProfitStepback,
                        CeilingCooldownDays);
                }

                return Hold(name, currentPrice, ModeHoldOptimal, TickCooldown(cooldown));
            }

            if (cooldown > 0)
            {
                return Hold(name, currentPrice, ModeHoldCooldown, TickCooldown(cooldown));
            }

            var raised = decimal.Round(currentPrice * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero);
            if (ceiling > 0m && raised > ceiling)
            {
                return Hold(name, currentPrice, ModeHoldCeiling, 0);
            }

            return new FluidPricePick(name, currentPrice, raised, true, true, ModeYieldClimb, 0);
        }

        public static string Record(
            string localAppData,
            FluidPricePick? pick,
            int day,
            string? district,
            decimal floor,
            decimal market,
            decimal ceiling,
            decimal competitor,
            decimal utilization,
            decimal satisfaction,
            bool priceOverride = false)
        {
            if (pick == null || !pick.Chosen || !pick.Wrote || pick.Item.Length == 0 || pick.Price <= 0m)
            {
                return "";
            }

            var line = "price.set version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " district=" + (district ?? "")
                + " item=" + pick.Item
                + " old=" + Money(pick.OldPrice)
                + " new=" + Money(pick.Price)
                + " floor=" + Money(floor)
                + " market=" + Money(market)
                + " ceiling=" + Money(ceiling)
                + " comp=" + Money(competitor)
                + " util=" + Ratio(utilization)
                + " sat=" + Ratio(Fraction(satisfaction))
                + " mode=" + pick.Mode
                + " override=" + (priceOverride ? "true" : "false")
                + " cooldown=" + pick.CooldownRemaining.ToString(CultureInfo.InvariantCulture);
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + Environment.NewLine);
            return line;
        }

        private static FluidPricePick Hold(string item, decimal price, string mode, int cooldown)
        {
            return new FluidPricePick(item, price, price, true, false, mode, cooldown);
        }

        private static int TickCooldown(int cooldown)
        {
            return cooldown > 0 ? cooldown - 1 : 0;
        }

        private static PricePick? StepBack(
            string item,
            decimal currentPrice,
            decimal unitCost,
            decimal floor,
            IReadOnlyList<ItemSoldPerPriceEntry>? trials)
        {
            if (trials == null)
            {
                return null;
            }

            ItemSoldPerPriceEntry? winner = null;
            var winnerGain = 0m;
            foreach (var entry in trials)
            {
                if (entry == null
                    || entry.Item != item
                    || entry.Amount <= 0
                    || entry.Price <= 0f)
                {
                    continue;
                }

                var price = (decimal)entry.Price;
                if (floor > 0m && price < floor)
                {
                    continue;
                }

                var gain = (price - unitCost) * entry.Amount;
                if (winner == null || gain >= winnerGain)
                {
                    winner = entry;
                    winnerGain = gain;
                }
            }

            if (winner == null)
            {
                return null;
            }

            var stepped = (decimal)winner.Price;
            if (stepped == currentPrice)
            {
                return new PricePick(item, stepped, true);
            }

            return new PricePick(item, stepped, true);
        }

        private static decimal Fraction(decimal satisfaction)
        {
            return satisfaction > 1m ? satisfaction / 100m : satisfaction;
        }

        private static string Money(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string Ratio(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
