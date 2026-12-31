using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-cash.1b/.1d and 10.5-rb.3. Peacetime fluid night pass.
    // Pure decision: floor, non-player competitors, capacity squeeze, selective defense,
    // supply spike jump, units-held climb, live ceiling refuse, profit step-back, cooldown.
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

    public sealed class CompetitorPrice
    {
        public CompetitorPrice(string neighborhood, string item, decimal price, bool playerOwned)
        {
            Neighborhood = neighborhood ?? "";
            Item = item ?? "";
            Price = price;
            PlayerOwned = playerOwned;
        }

        public string Neighborhood { get; }

        public string Item { get; }

        public decimal Price { get; }

        public bool PlayerOwned { get; }
    }

    public sealed class FluidSku
    {
        public FluidSku(
            string item,
            decimal currentPrice,
            decimal unitCost,
            decimal floor,
            decimal ceiling,
            decimal market,
            int priorUnits,
            int currentUnits,
            decimal satisfaction,
            int cooldownRemaining,
            decimal competitor,
            decimal utilization,
            bool primarySku,
            IReadOnlyList<ItemSoldPerPriceEntry>? trials = null,
            bool shortage = false,
            bool backorder = false)
        {
            Item = item ?? "";
            CurrentPrice = currentPrice;
            UnitCost = unitCost;
            Floor = floor;
            Ceiling = ceiling;
            Market = market;
            PriorUnits = priorUnits;
            CurrentUnits = currentUnits;
            Satisfaction = satisfaction;
            CooldownRemaining = cooldownRemaining;
            Competitor = competitor;
            Utilization = utilization;
            PrimarySku = primarySku;
            Trials = trials;
            Shortage = shortage;
            Backorder = backorder;
        }

        public string Item { get; }

        public decimal CurrentPrice { get; }

        public decimal UnitCost { get; }

        public decimal Floor { get; }

        public decimal Ceiling { get; }

        public decimal Market { get; }

        public int PriorUnits { get; }

        public int CurrentUnits { get; }

        public decimal Satisfaction { get; }

        public int CooldownRemaining { get; }

        public decimal Competitor { get; }

        public decimal Utilization { get; }

        public bool PrimarySku { get; }

        public IReadOnlyList<ItemSoldPerPriceEntry>? Trials { get; }

        public bool Shortage { get; }

        public bool Backorder { get; }
    }

    public static class FluidPricing
    {
        public const int CeilingCooldownDays = 5;

        public const decimal SqueezeUtilization = 0.85m;

        public const decimal DefenseMaxUtilization = 0.80m;

        public const decimal DefenseCut = 0.02m;

        public const decimal SeedFactor = 0.95m;

        public const decimal ShortageFactor = 1.25m;

        public const decimal BackorderFactor = 1.50m;

        public const string ModeYieldClimb = "yield_climb";

        public const string ModeProfitStepback = "profit_stepback";

        public const string ModeHoldOptimal = "hold_optimal";

        public const string ModeHoldCeiling = "hold_ceiling";

        public const string ModeHoldCooldown = "hold_cooldown";

        public const string ModeSeedMarket = "seed_market";

        public const string ModeCapacitySqueeze = "capacity_squeeze";

        public const string ModeSelectiveDefense = "selective_defense";

        public const string ModeFloorRecovery = "floor_recovery";

        public const string ModeSupplySpikeJump = "supply_spike_jump";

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
            IReadOnlyList<ItemSoldPerPriceEntry>? trials,
            decimal competitor = 0m,
            decimal utilization = 0m,
            bool primarySku = false,
            bool shortage = false,
            bool backorder = false)
        {
            var pick = DecideCore(
                item,
                currentPrice,
                unitCost,
                floor,
                ceiling,
                market,
                priorUnits,
                currentUnits,
                satisfaction,
                cooldownRemaining,
                trials,
                competitor,
                utilization,
                primarySku,
                shortage,
                backorder);
            if (ceiling > 0m && pick.Chosen && pick.Price > ceiling)
            {
                return new FluidPricePick(
                    pick.Item,
                    pick.OldPrice,
                    ceiling,
                    true,
                    true,
                    pick.Mode.Length == 0 ? ModeFloorRecovery : pick.Mode,
                    pick.CooldownRemaining);
            }

            return pick;
        }

        private static FluidPricePick DecideCore(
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
            IReadOnlyList<ItemSoldPerPriceEntry>? trials,
            decimal competitor,
            decimal utilization,
            bool primarySku,
            bool shortage,
            bool backorder)
        {
            var name = item ?? "";
            if (name.Length == 0 || currentPrice <= 0m)
            {
                return FluidPricePick.None();
            }

            if (floor > 0m && currentPrice < floor)
            {
                var write = floor;
                if (ceiling > 0m && write > ceiling)
                {
                    write = ceiling;
                }

                return new FluidPricePick(name, currentPrice, write, true, write != currentPrice, ModeFloorRecovery, 0);
            }

            var sat = Fraction(satisfaction);
            var cooldown = Math.Max(0, cooldownRemaining);
            var dipped = currentUnits < priorUnits || sat < Prices.PriceSatisfied;

            if (utilization >= SqueezeUtilization && sat >= Prices.PriceSatisfied && cooldown == 0)
            {
                return Raise(name, currentPrice, ceiling, ModeCapacitySqueeze);
            }

            if (primarySku
                && utilization < DefenseMaxUtilization
                && competitor > 0m
                && competitor < currentPrice
                && dipped)
            {
                var cut = decimal.Round(competitor * (1m - DefenseCut), 2, MidpointRounding.AwayFromZero);
                if (floor > 0m && cut < floor)
                {
                    return new FluidPricePick(
                        name,
                        currentPrice,
                        floor,
                        true,
                        floor != currentPrice,
                        ModeSelectiveDefense,
                        CeilingCooldownDays);
                }

                return new FluidPricePick(
                    name,
                    currentPrice,
                    cut,
                    true,
                    cut != currentPrice,
                    ModeSelectiveDefense,
                    0);
            }

            if ((shortage || backorder) && sat >= Prices.PriceSatisfied && market > 0m)
            {
                var target = SpikeTarget(market, shortage, backorder);
                if (ceiling > 0m && target > ceiling)
                {
                    target = ceiling;
                }

                if (target > currentPrice)
                {
                    return new FluidPricePick(
                        name,
                        currentPrice,
                        target,
                        true,
                        true,
                        ModeSupplySpikeJump,
                        0);
                }

                return Hold(name, currentPrice, ModeSupplySpikeJump, 0);
            }

            if (dipped)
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

            return Raise(name, currentPrice, ceiling, ModeYieldClimb);
        }

        public static IReadOnlyList<FluidPricePick> Night(IReadOnlyList<FluidSku>? skus)
        {
            var picks = new List<FluidPricePick>();
            if (skus == null)
            {
                return picks;
            }

            foreach (var sku in skus)
            {
                if (sku == null)
                {
                    continue;
                }

                picks.Add(
                    Decide(
                        sku.Item,
                        sku.CurrentPrice,
                        sku.UnitCost,
                        sku.Floor,
                        sku.Ceiling,
                        sku.Market,
                        sku.PriorUnits,
                        sku.CurrentUnits,
                        sku.Satisfaction,
                        sku.CooldownRemaining,
                        sku.Trials,
                        sku.Competitor,
                        sku.Utilization,
                        sku.PrimarySku,
                        sku.Shortage,
                        sku.Backorder));
            }

            return picks;
        }

        public static decimal SpikeTarget(decimal market, bool shortage, bool backorder)
        {
            if (market <= 0m || (!shortage && !backorder))
            {
                return 0m;
            }

            var factor = shortage ? ShortageFactor : BackorderFactor;
            return decimal.Round(market * factor * SeedFactor, 2, MidpointRounding.AwayFromZero);
        }

        public static decimal CompetitorLowest(
            string? neighborhood,
            string? item,
            IReadOnlyList<CompetitorPrice>? listings)
        {
            var district = neighborhood ?? "";
            var name = item ?? "";
            if (district.Length == 0 || name.Length == 0 || listings == null)
            {
                return 0m;
            }

            var lowest = 0m;
            foreach (var row in listings)
            {
                if (row == null
                    || row.PlayerOwned
                    || row.Neighborhood != district
                    || row.Item != name
                    || row.Price <= 0m)
                {
                    continue;
                }

                if (lowest == 0m || row.Price < lowest)
                {
                    lowest = row.Price;
                }
            }

            return lowest;
        }

        public static decimal CapacityUtilization(
            int peakHourlyCustomers,
            int buildingCapacity,
            int registerThroughputCap)
        {
            var building = Math.Max(0, buildingCapacity);
            var registers = registerThroughputCap <= 0 ? building : registerThroughputCap;
            var cap = Math.Max(1, Math.Min(building <= 0 ? registers : building, registers <= 0 ? building : registers));
            var peak = Math.Max(0, peakHourlyCustomers);
            return (decimal)peak / cap;
        }

        public static decimal OwnedFloor(
            string? family,
            int stage,
            decimal unitCost,
            decimal dailyRent,
            decimal dailyWages,
            int dailyStoreUnits)
        {
            return MinViablePrice(
                unitCost,
                MinMargin(family, stage),
                dailyRent,
                dailyWages,
                dailyStoreUnits);
        }

        public static decimal MinViablePrice(
            decimal unitCost,
            decimal minMargin,
            decimal dailyRent = 0m,
            decimal dailyWages = 0m,
            int dailyStoreUnits = 0)
        {
            var margin = minMargin;
            if (margin < 0m)
            {
                margin = 0m;
            }

            if (margin > 0.95m)
            {
                margin = 0.95m;
            }

            var fromMargin = 0m;
            if (unitCost > 0m && margin < 1m)
            {
                fromMargin = unitCost / (1m - margin);
            }

            var units = dailyStoreUnits < 30 ? 30 : dailyStoreUnits;
            var fromOverhead = unitCost + (dailyRent + dailyWages) / units * 1.10m;
            return decimal.Round(Math.Max(fromMargin, fromOverhead), 2, MidpointRounding.AwayFromZero);
        }

        public static decimal MinMargin(string? family, int stage)
        {
            var late = stage >= 2;
            switch (family ?? "")
            {
                case "food":
                    return late ? 0.50m : 0.35m;
                case "specialty":
                    return late ? 0.55m : 0.40m;
                case "durables":
                    return late ? 0.45m : 0.30m;
                case "service":
                    return late ? 0.50m : 0.40m;
                default:
                    return late ? 0.50m : 0.35m;
            }
        }

        public static bool PricesOwnedFamily(string? family)
        {
            return family == "food"
                || family == "specialty"
                || family == "durables"
                || family == "service";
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

            var line = "price.set version=" + CeoNote.Version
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
            var path = CeoNote.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            CeoNote.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static FluidPricePick Raise(string item, decimal currentPrice, decimal ceiling, string mode)
        {
            var raised = decimal.Round(currentPrice * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero);
            if (ceiling > 0m && raised > ceiling)
            {
                return Hold(item, currentPrice, ModeHoldCeiling, 0);
            }

            return new FluidPricePick(item, currentPrice, raised, true, true, mode, 0);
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

            return new PricePick(item, (decimal)winner.Price, true);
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
