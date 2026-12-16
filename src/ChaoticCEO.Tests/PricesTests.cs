using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class PricesTests
{
    [Fact]
    public void Prices_lock_one_sold_price()
    {
        var price = Prices.Lock(
            "ba:itemname_sodacan",
            new[]
            {
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 2.75f, 8),
            });

        Assert.Equal("ba:itemname_sodacan", price.Item);
        Assert.Equal(2.75f, price.Price);
    }

    [Fact]
    public void Prices_the_larger_amount_is_the_sold_price()
    {
        var price = Prices.Lock(
            "ba:itemname_sodacan",
            new[]
            {
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 1.5f, 3),
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 2.75f, 8),
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 9f, 0),
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 1.25f, 4),
            });

        Assert.Equal("ba:itemname_sodacan", price.Item);
        Assert.Equal(2.75f, price.Price);
    }

    [Fact]
    public void Folded_trials_keep_the_same_step_back_as_the_full_history()
    {
        var item = "ba:itemname_energydrink";
        var trials = new List<ItemSoldPerPriceEntry>();
        for (var day = 0; day < 700; day++)
        {
            trials.Add(new ItemSoldPerPriceEntry(item, 2.5f, 4));
            trials.Add(new ItemSoldPerPriceEntry(item, 3.1f, day == 699 ? 20 : 2));
        }

        var folded = Prices.FoldTrials(trials);
        var full = FluidPricing.Decide(
            item,
            currentPrice: 4m,
            unitCost: 1m,
            floor: 2m,
            ceiling: 6m,
            market: 3m,
            priorUnits: 20,
            currentUnits: 8,
            satisfaction: 0.9m,
            cooldownRemaining: 0,
            trials: trials,
            utilization: 0.2m);
        var compact = FluidPricing.Decide(
            item,
            currentPrice: 4m,
            unitCost: 1m,
            floor: 2m,
            ceiling: 6m,
            market: 3m,
            priorUnits: 20,
            currentUnits: 8,
            satisfaction: 0.9m,
            cooldownRemaining: 0,
            trials: folded,
            utilization: 0.2m);

        Assert.Equal(3, folded.Count);
        Assert.Equal(full.Price, compact.Price);
        Assert.Equal(full.Mode, compact.Mode);
    }

    [Fact]
    public void Prices_a_tie_keeps_the_later_price()
    {
        var price = Prices.Lock(
            "ba:itemname_sodacan",
            new[]
            {
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 1.5f, 4),
                new ItemSoldPerPriceEntry("ba:itemname_sodacan", 4.25f, 4),
            });

        Assert.Equal("ba:itemname_sodacan", price.Item);
        Assert.Equal(4.25f, price.Price);
    }

    [Fact]
    public void Prices_ApplyRetailAndStored_inserts_and_updates_both_lists()
    {
        var retail = new List<TestRetailPrice>
        {
            new("ba:itemname_sodacan", 2.0f),
        };
        var stored = new List<TestRetailPrice>();
        var quote = new PricePick("ba:itemname_sodacan", 3.5m, chosen: true);

        var applied = Prices.ApplyRetailAndStored(
            retail,
            stored,
            quote,
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value));

        Assert.True(applied);
        var retailRow = Assert.Single(retail);
        var storedRow = Assert.Single(stored);
        Assert.Equal("ba:itemname_sodacan", retailRow.ItemName);
        Assert.Equal(3.5f, retailRow.Price);
        Assert.Equal("ba:itemname_sodacan", storedRow.ItemName);
        Assert.Equal(3.5f, storedRow.Price);
    }

    [Fact]
    public void Prices_ApplyRetailAndStored_rejects_unchosen_or_nonpositive_quote()
    {
        var retail = new List<TestRetailPrice>();
        var stored = new List<TestRetailPrice>();

        Assert.False(Prices.ApplyRetailAndStored(
            retail,
            stored,
            PricePick.None(),
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value)));
        Assert.False(Prices.ApplyRetailAndStored(
            retail,
            stored,
            new PricePick("ba:itemname_sodacan", 0m, chosen: true),
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value)));
        Assert.Empty(retail);
        Assert.Empty(stored);
    }

    [Fact]
    public void Chain_business_type_standard_quote_applies_to_both_retail_and_stored_prices()
    {
        // Chain: BusinessTypes -> Modes.Fee -> Modes.Standard -> Prices.ApplyRetailAndStored
        var retail = new List<TestRetailPrice>();
        var stored = new List<TestRetailPrice>();
        var fee = Modes.Fee(BusinessTypes.Gym, null);
        var quote = Modes.Standard(BusinessTypes.Gym, fee, 25.68m);

        var applied = Prices.ApplyRetailAndStored(
            retail,
            stored,
            quote,
            row => row.ItemName,
            (row, value) => row.Price = value,
            (name, value) => new TestRetailPrice(name, value));

        Assert.True(applied);
        Assert.Equal(Modes.GymCoverCharge, Assert.Single(retail).ItemName);
        Assert.Equal(24.40f, Assert.Single(retail).Price);
        Assert.Equal(Modes.GymCoverCharge, Assert.Single(stored).ItemName);
        Assert.Equal(24.40f, Assert.Single(stored).Price);
        Assert.NotEqual(8f, Assert.Single(retail).Price);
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
}
