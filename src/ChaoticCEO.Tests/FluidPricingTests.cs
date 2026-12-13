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
        Assert.Contains(line, File.ReadAllLines(LoadLog.CeoLogPath(dir.Path)));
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
        Assert.DoesNotContain("new=26.90", string.Join('\n', File.ReadAllLines(LoadLog.CeoLogPath(dir.Path))));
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
        Assert.DoesNotContain("new=26.90", string.Join('\n', File.ReadAllLines(LoadLog.CeoLogPath(dir.Path))));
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
