using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class FluidPricingTests
{
    private const string Cover = "ba:itemname_gymcovercharge";
    private const decimal Seed = 24.40m;
    private const decimal Climbed = 25.62m;
    private const decimal Overshoot = 26.90m;
    private const decimal Ceiling = 26.00m;
    private const decimal Market = 25.68m;

    [Fact]
    public void FluidPricing_names_ceiling_cooldown_days()
    {
        Assert.Equal(5, FluidPricing.CeilingCooldownDays);
    }

    [Fact]
    public void FluidPricing_yield_climb_raises_five_percent_while_units_hold_and_sat_holds()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: Prices.PriceSatisfied,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(pick.Chosen);
        Assert.True(pick.Wrote);
        Assert.Equal(Cover, pick.Item);
        Assert.Equal(Seed, pick.OldPrice);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, pick.Mode);
        Assert.Equal(0, pick.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_refuse_climb_above_live_acceptable_ceiling()
    {
        // Harvest: 24.40 → 25.62 allowed → next 26.90 refused when above ceiling.
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(pick.Chosen);
        Assert.False(pick.Wrote);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(FluidPricing.ModeHoldCeiling, pick.Mode);
        Assert.Equal(0, pick.CooldownRemaining);
        Assert.True(decimal.Round(Climbed * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero) > Ceiling);
        Assert.Equal(Overshoot, decimal.Round(Climbed * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void FluidPricing_units_must_hold_for_a_climb()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 100,
            satisfaction: 0.90m,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 24.40f, 191),
                new ItemSoldPerPriceEntry(Cover, 25.62f, 100),
            });

        Assert.True(pick.Chosen);
        Assert.True(pick.Wrote);
        Assert.Equal(Seed, pick.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, pick.Mode);
        Assert.Equal(FluidPricing.CeilingCooldownDays, pick.CooldownRemaining);
        Assert.True((Seed - 0m) * 191m > (Climbed - 0m) * 100m);
    }

    [Fact]
    public void FluidPricing_profit_stepback_picks_best_sold_trial_after_customer_collapse()
    {
        // Harvest: 191 → 11 customers → step back to 25.62 (best (price−cost)×units).
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Overshoot,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 11,
            satisfaction: 0.40m,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 24.40f, 180),
                new ItemSoldPerPriceEntry(Cover, 25.62f, 191),
                new ItemSoldPerPriceEntry(Cover, 26.90f, 11),
            });

        Assert.True(pick.Chosen);
        Assert.True(pick.Wrote);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(Overshoot, pick.OldPrice);
        Assert.Equal(FluidPricing.ModeProfitStepback, pick.Mode);
        Assert.Equal(5, pick.CooldownRemaining);
        Assert.True((Climbed - 0m) * 191m > (Seed - 0m) * 180m);
        Assert.True((Climbed - 0m) * 191m > (Overshoot - 0m) * 11m);
    }

    [Fact]
    public void FluidPricing_satisfaction_dip_steps_back_even_when_units_hold()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 100,
            currentUnits: 100,
            satisfaction: Prices.PriceSatisfied - 0.01m,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 24.40f, 100),
                new ItemSoldPerPriceEntry(Cover, 25.62f, 90),
            });

        Assert.True(pick.Chosen);
        Assert.Equal(Seed, pick.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, pick.Mode);
        Assert.Equal(5, pick.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_cooldown_blocks_climb_and_ticks_down()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: 40m,
            market: Market,
            priorUnits: 100,
            currentUnits: 100,
            satisfaction: 0.90m,
            cooldownRemaining: 3,
            trials: null);

        Assert.True(pick.Chosen);
        Assert.False(pick.Wrote);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(FluidPricing.ModeHoldCooldown, pick.Mode);
        Assert.Equal(2, pick.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_percent_satisfaction_converts_like_gym_cover()
    {
        var climb = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 50,
            currentUnits: 50,
            satisfaction: 75m,
            cooldownRemaining: 0,
            trials: null);
        var hold = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 50,
            currentUnits: 50,
            satisfaction: 74m,
            cooldownRemaining: 0,
            trials: new[] { new ItemSoldPerPriceEntry(Cover, 24.40f, 50) });

        Assert.Equal(Climbed, climb.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, climb.Mode);
        Assert.Equal(Seed, hold.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, hold.Mode);
    }

    [Fact]
    public void FluidPricing_hold_when_already_at_best_and_cannot_climb()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: new[] { new ItemSoldPerPriceEntry(Cover, 25.62f, 191) });

        Assert.True(pick.Chosen);
        Assert.False(pick.Wrote);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(FluidPricing.ModeHoldCeiling, pick.Mode);
    }

    [Fact]
    public void FluidPricing_climb_is_allowed_when_next_price_equals_the_ceiling()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Climbed,
            market: Market,
            priorUnits: 50,
            currentUnits: 50,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(pick.Wrote);
        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, pick.Mode);
    }

    [Fact]
    public void FluidPricing_blank_item_returns_none()
    {
        var pick = FluidPricing.Decide(
            "",
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 10,
            currentUnits: 10,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);

        Assert.False(pick.Chosen);
        Assert.False(pick.Wrote);
        Assert.Equal(0m, pick.Price);
    }

    [Fact]
    public void FluidPricing_record_writes_price_set_evidence_line()
    {
        using var dir = new TempLog();
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);
        var line = FluidPricing.Record(
            dir.Path,
            pick,
            day: 4,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.Equal(Climbed, pick.Price);
        Assert.Equal(
            "price.set version=" + LoadLog.Version
            + " day=4 district=ba:neighborhood_garmentdistrict item=" + Cover
            + " old=24.40 new=25.62 floor=24.40 market=25.68 ceiling=26.00"
            + " comp=0.00 util=0.50 sat=0.80 mode=yield_climb override=false cooldown=0",
            line);
        Assert.Contains(line, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void FluidPricing_record_skips_when_price_did_not_write()
    {
        using var dir = new TempLog();
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);
        var line = FluidPricing.Record(
            dir.Path,
            pick,
            day: 5,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.False(pick.Wrote);
        Assert.Equal("", line);
        Assert.False(File.Exists(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void Chain_day_rolled_fluid_pricing_writes_ceiling_capped_gym_cover()
    {
        // Chain: day.rolled → FluidPricing → gym cover write
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 4, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var day = watch.Tick(dir.Path, 5, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var seed = GymCover.Seed(Market);
        var climbed = FluidPricing.Decide(
            seed.Item,
            currentPrice: seed.Price,
            unitCost: 0m,
            floor: seed.Price,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);
        var climbLine = FluidPricing.Record(
            dir.Path,
            climbed,
            day: 5,
            district: "ba:neighborhood_garmentdistrict",
            floor: seed.Price,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.55m,
            satisfaction: 0.80m);
        var refused = FluidPricing.Decide(
            climbed.Item,
            currentPrice: climbed.Price,
            unitCost: 0m,
            floor: seed.Price,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);
        var refuseLine = FluidPricing.Record(
            dir.Path,
            refused,
            day: 6,
            district: "ba:neighborhood_garmentdistrict",
            floor: seed.Price,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.55m,
            satisfaction: 0.80m);

        Assert.StartsWith("day.rolled version=" + LoadLog.Version + " day=5", day);
        Assert.Equal(24.40m, seed.Price);
        Assert.Equal(25.62m, climbed.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, climbed.Mode);
        Assert.Contains("mode=yield_climb", climbLine);
        Assert.Equal(25.62m, refused.Price);
        Assert.False(refused.Wrote);
        Assert.Equal(FluidPricing.ModeHoldCeiling, refused.Mode);
        Assert.Equal("", refuseLine);
        Assert.DoesNotContain("new=26.90", string.Join('\n', LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path))));
    }

    [Fact]
    public void Chain_gym_open_seed_quote_ceiling_capped_night_and_price_set()
    {
        // Chain: gym open → live market seed → bill.quoted → ceiling-capped night → price.set
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var seed = Modes.Standard(loaded.BusinessType, Modes.Fee(loaded.BusinessType), Market);
        var seedLine = Modes.Record(dir.Path, seed, day: 1);
        var night = GymCover.Night(
            seed.Price,
            Market,
            satisfaction: 0.80m,
            pricingManagerOwns: false,
            ceiling: Ceiling,
            priorUnits: 191,
            currentUnits: 191,
            cooldownRemaining: 0,
            trials: null);
        var setLine = FluidPricing.Record(
            dir.Path,
            night,
            day: 4,
            district: "ba:neighborhood_garmentdistrict",
            floor: seed.Price,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);
        var collapse = GymCover.Night(
            Overshoot,
            Market,
            satisfaction: 0.40m,
            pricingManagerOwns: false,
            ceiling: Ceiling,
            priorUnits: 191,
            currentUnits: 11,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 24.40f, 180),
                new ItemSoldPerPriceEntry(Cover, 25.62f, 191),
                new ItemSoldPerPriceEntry(Cover, 26.90f, 11),
            });
        var stepLine = FluidPricing.Record(
            dir.Path,
            collapse,
            day: 5,
            district: "ba:neighborhood_garmentdistrict",
            floor: seed.Price,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.10m,
            satisfaction: 0.40m);

        Assert.Equal("ba:businesstype_gym", opened.Type);
        Assert.True(loaded.Loaded);
        Assert.Equal(24.40m, seed.Price);
        Assert.Contains("price=24.40", seedLine);
        Assert.Equal(25.62m, night.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, night.Mode);
        Assert.Contains("new=25.62", setLine);
        Assert.Equal(25.62m, collapse.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, collapse.Mode);
        Assert.Equal(5, collapse.CooldownRemaining);
        Assert.Contains("mode=profit_stepback", stepLine);
        Assert.Contains("new=25.62", stepLine);
        Assert.DoesNotContain("new=26.90", string.Join('\n', LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path))));
    }

    [Fact]
    public void FluidPricing_stepback_never_returns_below_floor()
    {
        var pick = FluidPricing.Decide(
            Cover,
            currentPrice: Climbed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 50,
            currentUnits: 10,
            satisfaction: 0.50m,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 20.00f, 200),
                new ItemSoldPerPriceEntry(Cover, 24.40f, 50),
            });

        Assert.Equal(Seed, pick.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, pick.Mode);
        Assert.True(pick.Price >= Seed);
    }

    [Fact]
    public void Chain_gym_night_applies_fluid_pick_to_retail_and_logs_price_set()
    {
        // Chain: gym open → live market seed → bill.quoted → ceiling-capped night → price.set
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var seed = Modes.Standard(loaded.BusinessType, Modes.Fee(loaded.BusinessType), Market);
        Modes.Record(dir.Path, seed, day: 1);
        var night = GymCover.Night(
            seed.Price,
            Market,
            satisfaction: 0.80m,
            pricingManagerOwns: false,
            ceiling: Ceiling,
            priorUnits: 191,
            currentUnits: 191,
            cooldownRemaining: 0,
            trials: null);
        var retail = new List<TestRetailPrice>();
        var stored = new List<TestRetailPrice>();
        var applied = Prices.ApplyRetailAndStored(
            retail,
            stored,
            night.AsPricePick(),
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value));
        var setLine = FluidPricing.Record(
            dir.Path,
            night,
            day: 4,
            district: "ba:neighborhood_garmentdistrict",
            floor: seed.Price,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.Equal("ba:businesstype_gym", opened.Type);
        Assert.True(loaded.Loaded);
        Assert.True(applied);
        Assert.Equal(25.62f, Assert.Single(retail).Price);
        Assert.Equal(25.62f, Assert.Single(stored).Price);
        Assert.Contains("mode=yield_climb", setLine);
        Assert.Contains("new=25.62", setLine);
    }

    [Fact]
    public void Chain_day_rolled_stepback_after_collapse_locks_cooldown_before_next_climb()
    {
        // Chain: day.rolled → FluidPricing → gym cover write
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 5, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var rolled = watch.Tick(dir.Path, 6, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var step = FluidPricing.Decide(
            Cover,
            currentPrice: Overshoot,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 11,
            satisfaction: 0.40m,
            cooldownRemaining: 0,
            trials: new[]
            {
                new ItemSoldPerPriceEntry(Cover, 25.62f, 191),
                new ItemSoldPerPriceEntry(Cover, 26.90f, 11),
            });
        var stepLine = FluidPricing.Record(
            dir.Path,
            step,
            day: 6,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.10m,
            satisfaction: 0.40m);
        var blocked = FluidPricing.Decide(
            Cover,
            currentPrice: step.Price,
            unitCost: 0m,
            floor: Seed,
            ceiling: 40m,
            market: Market,
            priorUnits: 11,
            currentUnits: 40,
            satisfaction: 0.90m,
            cooldownRemaining: step.CooldownRemaining,
            trials: null);

        Assert.StartsWith("day.rolled", rolled);
        Assert.Equal(Climbed, step.Price);
        Assert.Equal(5, step.CooldownRemaining);
        Assert.Contains("cooldown=5", stepLine);
        Assert.False(blocked.Wrote);
        Assert.Equal(FluidPricing.ModeHoldCooldown, blocked.Mode);
        Assert.Equal(4, blocked.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_min_viable_uses_margin_and_overhead_floors()
    {
        var marginOnly = FluidPricing.MinViablePrice(unitCost: 1.00m, minMargin: 0.35m);
        var overhead = FluidPricing.MinViablePrice(
            unitCost: 1.00m,
            minMargin: 0.35m,
            dailyRent: 30m,
            dailyWages: 70m,
            dailyStoreUnits: 10);
        var service = FluidPricing.MinViablePrice(unitCost: 0m, minMargin: 0.40m, dailyRent: 30m, dailyWages: 0m);

        Assert.Equal(0.35m, FluidPricing.MinMargin("food", stage: 1));
        Assert.Equal(0.50m, FluidPricing.MinMargin("food", stage: 2));
        Assert.Equal(0.40m, FluidPricing.MinMargin("service", stage: 1));
        Assert.Equal(1.54m, marginOnly);
        Assert.Equal(4.67m, overhead);
        Assert.Equal(1.10m, service);
    }

    [Fact]
    public void FluidPricing_competitor_lowest_skips_player_owned_listings()
    {
        var listings = new[]
        {
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Soda, 1.80m, playerOwned: true),
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Soda, 2.10m, playerOwned: false),
            new CompetitorPrice("ba:neighborhood_industrycity", Soda, 1.50m, playerOwned: false),
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Cover, 20.00m, playerOwned: false),
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Soda, 2.00m, playerOwned: false),
        };

        var lowest = FluidPricing.CompetitorLowest("ba:neighborhood_garmentdistrict", Soda, listings);
        var missing = FluidPricing.CompetitorLowest("ba:neighborhood_garmentdistrict", Soda, Array.Empty<CompetitorPrice>());

        Assert.Equal(2.00m, lowest);
        Assert.Equal(0m, missing);
        Assert.True(lowest > 1.80m);
    }

    [Fact]
    public void FluidPricing_capacity_squeeze_climbs_at_eighty_five_percent_util()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 1.90m,
            utilization: 0.85m,
            primarySku: true);

        Assert.True(pick.Wrote);
        Assert.Equal(2.10m, pick.Price);
        Assert.Equal(FluidPricing.ModeCapacitySqueeze, pick.Mode);
        Assert.Equal(0, pick.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_capacity_squeeze_wins_over_cheaper_rival_and_unit_dip()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 50,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: new[] { new ItemSoldPerPriceEntry(Soda, 1.90f, 50) },
            competitor: 1.70m,
            utilization: 0.90m,
            primarySku: true);

        Assert.Equal(FluidPricing.ModeCapacitySqueeze, pick.Mode);
        Assert.Equal(2.10m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeSelectiveDefense, pick.Mode);
        Assert.NotEqual(FluidPricing.ModeProfitStepback, pick.Mode);
    }

    [Fact]
    public void FluidPricing_selective_defense_cuts_two_percent_above_min_viable()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.20m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 50,
            currentUnits: 40,
            satisfaction: 0.70m,
            cooldownRemaining: 0,
            trials: new[] { new ItemSoldPerPriceEntry(Soda, 2.00f, 50) },
            competitor: 2.00m,
            utilization: 0.50m,
            primarySku: true);

        Assert.True(pick.Wrote);
        Assert.Equal(1.96m, pick.Price);
        Assert.Equal(FluidPricing.ModeSelectiveDefense, pick.Mode);
        Assert.True(pick.Price >= 1.54m);
        Assert.NotEqual(FluidPricing.ModeProfitStepback, pick.Mode);
    }

    [Fact]
    public void FluidPricing_selective_defense_holds_floor_and_starts_cooldown_when_cut_would_undercut()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 1.60m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 50,
            currentUnits: 20,
            satisfaction: 0.70m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 1.50m,
            utilization: 0.40m,
            primarySku: true);

        Assert.True(pick.Wrote);
        Assert.Equal(1.54m, pick.Price);
        Assert.Equal(FluidPricing.ModeSelectiveDefense, pick.Mode);
        Assert.Equal(FluidPricing.CeilingCooldownDays, pick.CooldownRemaining);
    }

    [Fact]
    public void FluidPricing_floor_recovery_snaps_up_before_climb()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 1.20m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(pick.Wrote);
        Assert.Equal(1.54m, pick.Price);
        Assert.Equal(FluidPricing.ModeFloorRecovery, pick.Mode);
    }

    [Fact]
    public void FluidPricing_owned_drink_floor_uses_store_units_not_sku_units()
    {
        var skuFloor = FluidPricing.OwnedFloor(
            "food",
            stage: 2,
            unitCost: 0m,
            dailyRent: 179m,
            dailyWages: 0m,
            dailyStoreUnits: 0);
        var storeFloor = FluidPricing.OwnedFloor(
            "food",
            stage: 2,
            unitCost: 0m,
            dailyRent: 179m,
            dailyWages: 0m,
            dailyStoreUnits: 487);

        Assert.Equal(6.56m, skuFloor);
        Assert.True(storeFloor < 1.00m);
        Assert.NotEqual(skuFloor, storeFloor);
    }

    [Fact]
    public void FluidPricing_floor_recovery_caps_at_the_live_ceiling()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 3.82m,
            unitCost: 0m,
            floor: 6.56m,
            ceiling: 4.23m,
            market: 4.03m,
            priorUnits: 0,
            currentUnits: 0,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(pick.Price <= 4.23m);
        Assert.NotEqual(6.56m, pick.Price);
    }

    [Fact]
    public void Chain_store_units_then_ceiling_keeps_murray_hill_soda_off_the_rent_floor()
    {
        // Chain: day.rolled → store units → MinViablePrice → ceiling cap → price.set
        var floor = FluidPricing.OwnedFloor(
            "food",
            stage: 2,
            unitCost: 0m,
            dailyRent: 179m,
            dailyWages: 0m,
            dailyStoreUnits: 487);
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 6.56m,
            unitCost: 0m,
            floor: floor,
            ceiling: 4.23m,
            market: 4.03m,
            priorUnits: 0,
            currentUnits: 0,
            satisfaction: 0.66m,
            cooldownRemaining: 0,
            trials: null);

        Assert.True(floor < 1.00m);
        Assert.True(pick.Price <= 4.23m);
        Assert.NotEqual(6.56m, pick.Price);
    }

    [Fact]
    public void FluidPricing_night_prices_every_owned_sku_after_gym_cover_holds()
    {
        var skus = new[]
        {
            new FluidSku(
                Cover,
                currentPrice: Seed,
                unitCost: 0m,
                floor: Seed,
                ceiling: Ceiling,
                market: Market,
                priorUnits: 191,
                currentUnits: 191,
                satisfaction: 0.80m,
                cooldownRemaining: 0,
                competitor: 0m,
                utilization: 0.50m,
                primarySku: true),
            new FluidSku(
                Soda,
                currentPrice: 2.00m,
                unitCost: 0.80m,
                floor: 1.54m,
                ceiling: 3.00m,
                market: 2.10m,
                priorUnits: 40,
                currentUnits: 40,
                satisfaction: 0.80m,
                cooldownRemaining: 0,
                competitor: 1.90m,
                utilization: 0.85m,
                primarySku: true),
        };

        var picks = FluidPricing.Night(skus);

        Assert.Equal(2, picks.Count);
        Assert.Equal(FluidPricing.ModeYieldClimb, picks[0].Mode);
        Assert.Equal(Climbed, picks[0].Price);
        Assert.Equal(FluidPricing.ModeCapacitySqueeze, picks[1].Mode);
        Assert.Equal(2.10m, picks[1].Price);
    }

    [Fact]
    public void Chain_day_rolled_fluid_decide_price_set_for_all_owned_skus()
    {
        // Chain: day.rolled → FluidPricing.Decide → price.set
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 4, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var rolled = watch.Tick(dir.Path, 5, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var listings = new[]
        {
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Soda, 1.50m, playerOwned: true),
            new CompetitorPrice("ba:neighborhood_garmentdistrict", Soda, 1.90m, playerOwned: false),
        };
        var competitor = FluidPricing.CompetitorLowest("ba:neighborhood_garmentdistrict", Soda, listings);
        var util = FluidPricing.CapacityUtilization(peakHourlyCustomers: 17, buildingCapacity: 20, registerThroughputCap: 20);
        var floor = FluidPricing.MinViablePrice(0.80m, FluidPricing.MinMargin("food", 1));
        var soda = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: floor,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: competitor,
            utilization: util,
            primarySku: true);
        var sodaLine = FluidPricing.Record(
            dir.Path,
            soda,
            day: 5,
            district: "ba:neighborhood_garmentdistrict",
            floor: floor,
            market: 2.10m,
            ceiling: 3.00m,
            competitor: competitor,
            utilization: util,
            satisfaction: 0.80m);
        var cover = FluidPricing.Decide(
            Cover,
            currentPrice: Seed,
            unitCost: 0m,
            floor: Seed,
            ceiling: Ceiling,
            market: Market,
            priorUnits: 191,
            currentUnits: 191,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null);
        var coverLine = FluidPricing.Record(
            dir.Path,
            cover,
            day: 5,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.StartsWith("day.rolled version=" + LoadLog.Version + " day=5", rolled);
        Assert.Equal(1.90m, competitor);
        Assert.Equal(0.85m, util);
        Assert.Equal(1.23m, floor);
        Assert.Equal(FluidPricing.ModeCapacitySqueeze, soda.Mode);
        Assert.Contains("mode=capacity_squeeze", sodaLine);
        Assert.Contains("comp=1.90", sodaLine);
        Assert.Equal(FluidPricing.ModeYieldClimb, cover.Mode);
        Assert.Contains("mode=yield_climb", coverLine);
        Assert.Contains("new=25.62", coverLine);
    }

    [Fact]
    public void Chain_night_pass_defense_then_gym_cover_still_climbs()
    {
        // Chain: day.rolled → FluidPricing.Decide → price.set
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 5, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var rolled = watch.Tick(dir.Path, 6, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var picks = FluidPricing.Night(
            new[]
            {
                new FluidSku(
                    Soda,
                    currentPrice: 2.20m,
                    unitCost: 0.80m,
                    floor: 1.54m,
                    ceiling: 3.00m,
                    market: 2.10m,
                    priorUnits: 50,
                    currentUnits: 30,
                    satisfaction: 0.70m,
                    cooldownRemaining: 0,
                    competitor: 2.00m,
                    utilization: 0.50m,
                    primarySku: true),
                new FluidSku(
                    Cover,
                    currentPrice: Seed,
                    unitCost: 0m,
                    floor: Seed,
                    ceiling: Ceiling,
                    market: Market,
                    priorUnits: 191,
                    currentUnits: 191,
                    satisfaction: 0.80m,
                    cooldownRemaining: 0,
                    competitor: 0m,
                    utilization: 0.50m,
                    primarySku: true),
            });
        var sodaLine = FluidPricing.Record(
            dir.Path,
            picks[0],
            day: 6,
            district: "ba:neighborhood_garmentdistrict",
            floor: 1.54m,
            market: 2.10m,
            ceiling: 3.00m,
            competitor: 2.00m,
            utilization: 0.50m,
            satisfaction: 0.70m);
        var coverLine = FluidPricing.Record(
            dir.Path,
            picks[1],
            day: 6,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.StartsWith("day.rolled", rolled);
        Assert.Equal(FluidPricing.ModeSelectiveDefense, picks[0].Mode);
        Assert.Equal(1.96m, picks[0].Price);
        Assert.Contains("mode=selective_defense", sodaLine);
        Assert.Equal(FluidPricing.ModeYieldClimb, picks[1].Mode);
        Assert.Equal(Climbed, picks[1].Price);
        Assert.Contains("mode=yield_climb", coverLine);
    }

    [Fact]
    public void FluidPricing_names_supply_spike_jump_mode()
    {
        Assert.Equal("supply_spike_jump", FluidPricing.ModeSupplySpikeJump);
        Assert.Equal(1.25m, FluidPricing.ShortageFactor);
        Assert.Equal(1.50m, FluidPricing.BackorderFactor);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_shortage_jumps_toward_market_times_125_times_095()
    {
        var target = FluidPricing.SpikeTarget(2.10m, shortage: true, backorder: false);
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 0m,
            utilization: 0.50m,
            primarySku: true,
            shortage: true,
            backorder: false);

        Assert.Equal(2.49m, target);
        Assert.True(pick.Wrote);
        Assert.Equal(2.49m, pick.Price);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.NotEqual(FluidPricing.ModeYieldClimb, pick.Mode);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_backorder_uses_market_times_150_times_095()
    {
        var target = FluidPricing.SpikeTarget(2.10m, shortage: false, backorder: true);
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 4.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: false,
            backorder: true);

        Assert.Equal(2.99m, target);
        Assert.True(pick.Wrote);
        Assert.Equal(2.99m, pick.Price);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void FluidPricing_supply_spike_holds_when_satisfaction_is_below_075()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.74m,
            cooldownRemaining: 0,
            trials: new[] { new ItemSoldPerPriceEntry(Soda, 2.00f, 40) },
            shortage: true);

        Assert.NotEqual(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.NotEqual(2.49m, pick.Price);
    }

    [Fact]
    public void FluidPricing_capacity_squeeze_wins_over_supply_spike_jump()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 1.90m,
            utilization: 0.85m,
            primarySku: true,
            shortage: true);

        Assert.Equal(FluidPricing.ModeCapacitySqueeze, pick.Mode);
        Assert.Equal(2.10m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void FluidPricing_floor_recovery_wins_over_supply_spike_jump()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 1.20m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: true);

        Assert.Equal(FluidPricing.ModeFloorRecovery, pick.Mode);
        Assert.Equal(1.54m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_wins_over_yield_climb()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: true);

        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.Equal(2.49m, pick.Price);
        Assert.NotEqual(2.10m, pick.Price);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_caps_at_live_acceptable_ceiling()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 2.20m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            backorder: true);

        Assert.True(pick.Wrote);
        Assert.Equal(2.20m, pick.Price);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.True(FluidPricing.SpikeTarget(2.10m, shortage: false, backorder: true) > 2.20m);
    }

    [Fact]
    public void FluidPricing_shortage_wins_when_shortage_and_backorder_are_both_active()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 4.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: true,
            backorder: true);

        Assert.Equal(2.49m, FluidPricing.SpikeTarget(2.10m, shortage: true, backorder: true));
        Assert.Equal(2.49m, pick.Price);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.NotEqual(2.99m, pick.Price);
    }

    [Fact]
    public void FluidPricing_no_market_event_still_yield_climbs()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: false,
            backorder: false);

        Assert.Equal(FluidPricing.ModeYieldClimb, pick.Mode);
        Assert.Equal(2.10m, pick.Price);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_fires_at_satisfaction_075()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: Prices.PriceSatisfied,
            cooldownRemaining: 0,
            trials: null,
            shortage: true);

        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.Equal(2.49m, pick.Price);
    }

    [Fact]
    public void FluidPricing_supply_spike_jump_still_fires_during_cooldown()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 3,
            trials: null,
            shortage: true);

        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.Equal(2.49m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeHoldCooldown, pick.Mode);
    }

    [Fact]
    public void FluidPricing_selective_defense_wins_over_supply_spike_jump()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.20m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 50,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 2.00m,
            utilization: 0.50m,
            primarySku: true,
            shortage: true);

        Assert.Equal(FluidPricing.ModeSelectiveDefense, pick.Mode);
        Assert.Equal(1.96m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void FluidPricing_spike_target_is_zero_when_market_is_missing()
    {
        Assert.Equal(0m, FluidPricing.SpikeTarget(0m, shortage: true, backorder: false));
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 0m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: true);

        Assert.Equal(FluidPricing.ModeYieldClimb, pick.Mode);
        Assert.Equal(2.10m, pick.Price);
        Assert.NotEqual(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void FluidPricing_supply_spike_holds_when_already_at_the_jump_target()
    {
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.49m,
            unitCost: 0.80m,
            floor: 1.54m,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            shortage: true);

        Assert.True(pick.Chosen);
        Assert.False(pick.Wrote);
        Assert.Equal(2.49m, pick.Price);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
    }

    [Fact]
    public void Chain_night_pass_shortage_sku_jumps_while_gym_cover_still_climbs()
    {
        // Chain: day.rolled → FluidPricing.Night → importer shortage → supply_spike_jump → price.set
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 40, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var rolled = watch.Tick(dir.Path, 41, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var picks = FluidPricing.Night(
            new[]
            {
                new FluidSku(
                    Soda,
                    currentPrice: 2.00m,
                    unitCost: 0.80m,
                    floor: 1.54m,
                    ceiling: 3.00m,
                    market: 2.10m,
                    priorUnits: 40,
                    currentUnits: 40,
                    satisfaction: 0.80m,
                    cooldownRemaining: 0,
                    competitor: 0m,
                    utilization: 0.50m,
                    primarySku: true,
                    shortage: true,
                    backorder: false),
                new FluidSku(
                    Cover,
                    currentPrice: Seed,
                    unitCost: 0m,
                    floor: Seed,
                    ceiling: Ceiling,
                    market: Market,
                    priorUnits: 191,
                    currentUnits: 191,
                    satisfaction: 0.80m,
                    cooldownRemaining: 0,
                    competitor: 0m,
                    utilization: 0.50m,
                    primarySku: true),
            });
        var sodaLine = FluidPricing.Record(
            dir.Path,
            picks[0],
            day: 41,
            district: "ba:neighborhood_lowermanhattan",
            floor: 1.54m,
            market: 2.10m,
            ceiling: 3.00m,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);
        var coverLine = FluidPricing.Record(
            dir.Path,
            picks[1],
            day: 41,
            district: "ba:neighborhood_garmentdistrict",
            floor: Seed,
            market: Market,
            ceiling: Ceiling,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.StartsWith("day.rolled", rolled);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, picks[0].Mode);
        Assert.Equal(2.49m, picks[0].Price);
        Assert.Contains("mode=supply_spike_jump", sodaLine);
        Assert.Equal(FluidPricing.ModeYieldClimb, picks[1].Mode);
        Assert.Equal(Climbed, picks[1].Price);
        Assert.Contains("mode=yield_climb", coverLine);
    }

    [Fact]
    public void Chain_day_rolled_importer_shortage_then_supply_spike_jump_then_price_set()
    {
        // Chain: day.rolled → importer shortage → FluidPricing.Decide → price.set
        using var dir = new TempLog();
        var watch = new DayWatch();
        watch.Tick(dir.Path, 40, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var rolled = watch.Tick(dir.Path, 41, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
        var floor = FluidPricing.MinViablePrice(0.80m, FluidPricing.MinMargin("food", 2));
        var target = FluidPricing.SpikeTarget(2.10m, shortage: true, backorder: false);
        var pick = FluidPricing.Decide(
            Soda,
            currentPrice: 2.00m,
            unitCost: 0.80m,
            floor: floor,
            ceiling: 3.00m,
            market: 2.10m,
            priorUnits: 40,
            currentUnits: 40,
            satisfaction: 0.80m,
            cooldownRemaining: 0,
            trials: null,
            competitor: 0m,
            utilization: 0.50m,
            primarySku: true,
            shortage: true,
            backorder: false);
        var line = FluidPricing.Record(
            dir.Path,
            pick,
            day: 41,
            district: "ba:neighborhood_lowermanhattan",
            floor: floor,
            market: 2.10m,
            ceiling: 3.00m,
            competitor: 0m,
            utilization: 0.50m,
            satisfaction: 0.80m);

        Assert.StartsWith("day.rolled version=" + LoadLog.Version + " day=41", rolled);
        Assert.Equal(2.49m, target);
        Assert.Equal(FluidPricing.ModeSupplySpikeJump, pick.Mode);
        Assert.Equal(target, pick.Price);
        Assert.Contains("mode=supply_spike_jump", line);
        Assert.Contains("new=2.49", line);
        Assert.Contains("market=2.10", line);
        Assert.True(File.Exists(LoadLog.CeoLogPath(dir.Path)));
    }

    private const string Soda = "ba:itemname_sodacan";

    private sealed class TestRetailPrice
    {
        public TestRetailPrice(string itemName, float price)
        {
            ItemName = itemName;
            Price = price;
        }

        public string ItemName { get; }

        public float Price { get; set; }
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-fluid-pricing").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
