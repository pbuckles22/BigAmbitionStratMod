using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class GymCoverTests
{
    private const string Gym = "ba:businesstype_gym";
    private const string Hair = "ba:businesstype_hairdresser";
    private const decimal GarmentMarket = 25.68m;
    private const decimal HellsKitchenMarket = 28.48m;

    [Fact]
    public void GymStarterPrice_InitializesNearDistrictMarketRate_NotEightDollars()
    {
        var seed = GymCover.Seed(GarmentMarket);
        var laborBill = Modes.Bill(BusinessMode.Workstation, Modes.Labor(18m, 10m, 0m), 2.20m, 0.50m);

        Assert.True(seed.Chosen);
        Assert.Equal(Modes.GymCoverCharge, seed.Item);
        Assert.Equal(24.40m, seed.Price);
        Assert.Equal(decimal.Round(GarmentMarket * GymCover.SeedFactor, 2, MidpointRounding.AwayFromZero), seed.Price);
        Assert.NotEqual(8.00m, seed.Price);
        Assert.NotEqual(laborBill, seed.Price);
        Assert.Equal(8.00m, laborBill);
    }

    [Fact]
    public void GymCover_seed_follows_the_live_district_and_never_the_labor_eight()
    {
        var garment = GymCover.Seed(GarmentMarket);
        var hells = GymCover.Seed(HellsKitchenMarket);
        var missing = GymCover.Seed(0m);
        var negative = GymCover.Seed(-4m);

        Assert.Equal(0.95m, GymCover.SeedFactor);
        Assert.Equal(27.06m, hells.Price);
        Assert.NotEqual(garment.Price, hells.Price);
        Assert.False(missing.Chosen);
        Assert.Equal(0m, missing.Price);
        Assert.NotEqual(8.00m, missing.Price);
        Assert.False(negative.Chosen);
        Assert.NotEqual(8.00m, negative.Price);
    }

    [Fact]
    public void GymCover_standard_quote_uses_live_market_and_keeps_the_entrance_fee()
    {
        var quote = Modes.Standard(Gym, Modes.GymCoverCharge, GarmentMarket);
        var weekend = Modes.Standard(Gym, "ba:itemname_weekendgymfee", GarmentMarket);
        var noMarket = Modes.Standard(Gym);
        var hair = Modes.Standard(Hair, null, GarmentMarket);

        Assert.True(quote.Chosen);
        Assert.Equal(Modes.GymCoverCharge, quote.Item);
        Assert.Equal(24.40m, quote.Price);
        Assert.Equal("ba:itemname_weekendgymfee", weekend.Item);
        Assert.Equal(24.40m, weekend.Price);
        Assert.False(noMarket.Chosen);
        Assert.NotEqual(8.00m, noMarket.Price);
        Assert.True(hair.Chosen);
        Assert.Equal(34.00m, hair.Price);
        Assert.Equal(Modes.HairCuttingFee, hair.Item);
    }

    [Fact]
    public void GymCover_pre_hq_climb_raises_five_percent_while_satisfaction_holds()
    {
        var seed = GymCover.Seed(GarmentMarket);
        var climbed = GymCover.Climb(
            seed.Price,
            Prices.PriceSatisfied,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10);
        var held = GymCover.Climb(
            seed.Price,
            Prices.PriceSatisfied - 0.01m,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10,
            trials: new[] { new ItemSoldPerPriceEntry(Modes.GymCoverCharge, 24.40f, 10) });
        var owned = GymCover.Climb(seed.Price, 1m, pricingManagerOwns: true, floor: seed.Price, ceiling: 40m);
        var percent = GymCover.Climb(
            seed.Price,
            75m,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10);
        var lowPercent = GymCover.Climb(
            seed.Price,
            74m,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10,
            trials: new[] { new ItemSoldPerPriceEntry(Modes.GymCoverCharge, 24.40f, 10) });

        Assert.True(climbed.Chosen);
        Assert.Equal(Modes.GymCoverCharge, climbed.Item);
        Assert.Equal(decimal.Round(seed.Price * (1m + Prices.PriceStep), 2, MidpointRounding.AwayFromZero), climbed.Price);
        Assert.Equal(25.62m, climbed.Price);
        Assert.Equal(FluidPricing.ModeYieldClimb, climbed.Mode);
        Assert.True(held.Chosen);
        Assert.Equal(seed.Price, held.Price);
        Assert.Equal(FluidPricing.ModeProfitStepback, held.Mode);
        Assert.True(owned.Chosen);
        Assert.Equal(seed.Price, owned.Price);
        Assert.Equal(climbed.Price, percent.Price);
        Assert.Equal(seed.Price, lowPercent.Price);
        var weekend = GymCover.Climb(
            seed.Price,
            0.80m,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10,
            entranceFee: "ba:itemname_weekendgymfee");
        Assert.Equal("ba:itemname_weekendgymfee", weekend.Item);
        Assert.Equal(25.62m, weekend.Price);
    }

    [Fact]
    public void GymCover_night_reseeds_a_leftover_labor_eight_from_live_market()
    {
        var night = GymCover.Night(8.00m, GarmentMarket, 0.80m, pricingManagerOwns: false, ceiling: 40m);
        var alreadyMarket = GymCover.Night(
            24.40m,
            GarmentMarket,
            0.80m,
            pricingManagerOwns: false,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10);
        var ownedEight = GymCover.Night(8.00m, GarmentMarket, 0.80m, pricingManagerOwns: true, ceiling: 40m);

        Assert.True(night.Chosen);
        Assert.Equal(24.40m, night.Price);
        Assert.NotEqual(8.00m, night.Price);
        Assert.Equal(FluidPricing.ModeSeedMarket, night.Mode);
        Assert.Equal(25.62m, alreadyMarket.Price);
        Assert.Equal(24.40m, ownedEight.Price);
    }

    [Fact]
    public void Chain_gym_open_reads_live_market_and_quotes_the_cover()
    {
        // Chain: gym open → live market price → bill.quoted
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(
            Starter.Catalog(),
            alreadyOpen: false,
            GameApi.Live(),
            opened.Type);
        var fee = Modes.Fee(loaded.BusinessType, null);
        var quote = Modes.Standard(loaded.BusinessType, fee, GarmentMarket);
        var line = Modes.Record(dir.Path, quote, day: 1);
        var laborBill = Modes.Bill(BusinessMode.Workstation, Modes.Labor(18m, 10m, 0m), 2.20m, 0.50m);

        Assert.True(opened.Chosen);
        Assert.Equal(Gym, opened.Type);
        Assert.Equal(opened.Type, loaded.BusinessType);
        Assert.Equal("GymWholesalers", loaded.Layout);
        Assert.True(loaded.Loaded);
        Assert.Equal(Modes.GymCoverCharge, fee);
        Assert.True(quote.Chosen);
        Assert.Equal(fee, quote.Item);
        Assert.Equal(GymCover.Seed(GarmentMarket).Price, quote.Price);
        Assert.NotEqual(8.00m, quote.Price);
        Assert.NotEqual(laborBill, quote.Price);
        Assert.Equal(
            "bill.quoted version=" + LoadLog.Version + " day=1 item=ba:itemname_gymcovercharge price=24.40",
            line);
        Assert.DoesNotContain("price=8.00", line);
    }

    [Fact]
    public void Chain_gym_seed_applies_to_both_retail_lists_and_records_the_quote()
    {
        // Chain: gym open → live market price → bill.quoted → retail and stored prices
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var quote = Modes.Standard(loaded.BusinessType, Modes.Fee(loaded.BusinessType), GarmentMarket);
        var retail = new List<TestRetailPrice>();
        var stored = new List<TestRetailPrice>();
        var applied = Prices.ApplyRetailAndStored(
            retail,
            stored,
            quote,
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value));
        var line = Modes.Record(dir.Path, quote, day: 2);

        Assert.Equal(Gym, opened.Type);
        Assert.True(loaded.Loaded);
        Assert.True(applied);
        Assert.Equal(Modes.GymCoverCharge, Assert.Single(retail).ItemName);
        Assert.Equal(24.40f, Assert.Single(retail).Price);
        Assert.Equal(Modes.GymCoverCharge, Assert.Single(stored).ItemName);
        Assert.Equal(24.40f, Assert.Single(stored).Price);
        Assert.NotEqual(8f, Assert.Single(retail).Price);
        Assert.Equal(
            "bill.quoted version=" + LoadLog.Version + " day=2 item=ba:itemname_gymcovercharge price=24.40",
            line);
    }

    [Fact]
    public void Chain_gym_open_quotes_market_cover_then_climbs_while_satisfaction_holds()
    {
        // Chain: gym open → live market price → bill.quoted → nightly climb
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var seed = Modes.Standard(loaded.BusinessType, Modes.Fee(loaded.BusinessType), GarmentMarket);
        var seedLine = Modes.Record(dir.Path, seed, day: 1);
        var climbed = GymCover.Climb(
            seed.Price,
            0.80m,
            pricingManagerOwns: false,
            floor: seed.Price,
            ceiling: 40m,
            priorUnits: 10,
            currentUnits: 10);
        var climbLine = Modes.Record(dir.Path, climbed.AsPricePick(), day: 2);
        var blocked = GymCover.Climb(climbed.Price, 0.80m, pricingManagerOwns: true, floor: seed.Price, ceiling: 40m);

        Assert.Equal(Gym, opened.Type);
        Assert.True(seed.Chosen);
        Assert.Equal(24.40m, seed.Price);
        Assert.Contains("price=24.40", seedLine);
        Assert.True(climbed.Chosen);
        Assert.Equal(25.62m, climbed.Price);
        Assert.Equal(
            "bill.quoted version=" + LoadLog.Version + " day=2 item=ba:itemname_gymcovercharge price=25.62",
            climbLine);
        Assert.Equal(climbed.Price, blocked.Price);
        Assert.NotEqual(8.00m, climbed.Price);
    }

    [Fact]
    public void Chain_leftover_labor_eight_reseeds_then_quotes_the_market_cover()
    {
        // Chain: gym open → live market price → leftover $8 → bill.quoted
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var leftover = Modes.Bill(BusinessMode.Workstation, Modes.Labor(18m, 10m, 0m), 2.20m, 0.50m);
        var night = GymCover.Night(leftover, GarmentMarket, 80m, pricingManagerOwns: false, ceiling: 40m);
        var line = Modes.Record(dir.Path, night.AsPricePick(), day: 3);

        Assert.Equal(Gym, opened.Type);
        Assert.True(loaded.Loaded);
        Assert.Equal(8.00m, leftover);
        Assert.Equal(GymCover.Seed(GarmentMarket).Price, night.Price);
        Assert.Equal(
            "bill.quoted version=" + LoadLog.Version + " day=3 item=ba:itemname_gymcovercharge price=24.40",
            line);
    }

    [Fact]
    public void Chain_a_missing_market_does_not_quote_the_labor_eight()
    {
        // Chain: gym open → live market price → bill.quoted
        using var dir = new TempLog();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), opened.Type);
        var quote = Modes.Standard(loaded.BusinessType, Modes.Fee(loaded.BusinessType), 0m);
        var line = Modes.Record(dir.Path, quote, day: 1);

        Assert.Equal(Gym, opened.Type);
        Assert.True(loaded.Loaded);
        Assert.False(quote.Chosen);
        Assert.NotEqual(8.00m, quote.Price);
        Assert.Equal("", line);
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
            Path = Directory.CreateTempSubdirectory("chaotic-gym-cover").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
