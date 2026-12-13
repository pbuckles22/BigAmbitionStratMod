using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GymDrinksTests
{
    private const string Gym = "ba:businesstype_gym";
    private const string Energy = "ba:itemname_energydrink";
    private const string Soda = "ba:itemname_sodacan";
    private const string Wholesale = "ba:street_firststreet 37";
    private const decimal Reserve = 700m;

    [Fact]
    public void Drinks_contract_signs_when_cash_clears_reserve_plus_2500()
    {
        Assert.Equal(2500m, GymDrinks.CashBuffer);
        Assert.Equal(new[] { Energy, Soda }, GymDrinks.Stock());
        Assert.False(GymDrinks.Decide(gymFitted: true, cash: Reserve + 2500m, reserve: Reserve, alreadySigned: false));
        Assert.True(GymDrinks.Decide(gymFitted: true, cash: Reserve + 2500.01m, reserve: Reserve, alreadySigned: false));
        Assert.False(GymDrinks.Decide(gymFitted: true, cash: Reserve + 2499.99m, reserve: Reserve, alreadySigned: false));
        Assert.False(GymDrinks.Decide(gymFitted: false, cash: 20_000m, reserve: Reserve, alreadySigned: false));
        Assert.False(GymDrinks.Decide(gymFitted: true, cash: 20_000m, reserve: Reserve, alreadySigned: true));
        Assert.Equal("food", Advisor.CargoFamily(Energy));
        Assert.Equal("food", Advisor.CargoFamily(Soda));
        Assert.True(Wholesaler.Covers(GymDrinks.Stock(), Wholesaler.Catalog(Gym)));
        Assert.DoesNotContain("ba:itemname_cheapgift", Wholesaler.Catalog(Gym));
    }

    [Fact]
    public void Drinks_contract_stays_off_until_cash_clears_even_on_a_fitted_gym()
    {
        var pick = GymDrinks.Decide(gymFitted: true, cash: Reserve, reserve: Reserve, alreadySigned: false);

        Assert.False(pick);
        Assert.False(Modes.SignsContract(Gym));
        Assert.False(FitOut.CashierNeeded(Gym));
    }

    [Fact]
    public void Chain_gym_fit_out_drinks_contract_then_drink_sales()
    {
        // Chain: gym fit-out → drinks contract → drink sales
        using var dir = new TempLog();
        var api = GameApi.Live();
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        var loaded = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api, opened.Type);
        var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
        var cash = Money.Reserve(100m) + GymDrinks.CashBuffer + 1m;
        var allow = GymDrinks.Decide(loaded.Loaded, cash, Money.Reserve(100m), alreadySigned: false);
        var signed = Wholesaler.Sign(rent, loaded, GymDrinks.Offers(), alreadySigned: false, api);
        var written = Wholesaler.Record(dir.Path, signed, 3);
        var drinks = GymDrinks.Record(dir.Path, signed, 3);
        var energySales = Wholesaler.Cover(
            Energy,
            currentDay: 5,
            nextDeliveryDay: 7,
            days: new[] { new CoverSale(3, 12, true), new CoverSale(4, 18, true) },
            onHand: 4);
        var sodaSales = Wholesaler.Cover(
            Soda,
            currentDay: 5,
            nextDeliveryDay: 7,
            days: new[] { new CoverSale(3, 8, true), new CoverSale(4, 10, true) },
            onHand: 2);
        var energyLine = Wholesaler.CoverLine(energySales, 5, signed.Street, signed.Number);
        var sodaLine = Wholesaler.CoverLine(sodaSales, 5, signed.Street, signed.Number);

        Assert.Equal(Gym, opened.Type);
        Assert.Equal("GymWholesalers", loaded.Layout);
        Assert.True(loaded.Loaded);
        Assert.True(allow);
        Assert.True(signed.Signed);
        Assert.Equal(Wholesale, signed.Wholesale);
        Assert.Equal("Dialogs.WholesaleStoreManagerDialog.StartContract", signed.Call);
        Assert.Contains("contract.signed ", written);
        Assert.Equal(
            "drinks.contracted version=" + LoadLog.Version
                + " day=3 street=ba:street_seventhavenue number=15"
                + " wholesale=" + Wholesale
                + " items=" + Energy + "," + Soda
                + " call=" + signed.Call,
            drinks);
        Assert.True(energySales.Need > 0);
        Assert.True(sodaSales.Need > 0);
        Assert.Contains("item=" + Energy, energyLine);
        Assert.Contains("sold=12|18", energyLine);
        Assert.Contains("item=" + Soda, sodaLine);
        Assert.Contains("sold=8|10", sodaLine);
        Assert.False(Modes.SignsContract(loaded.BusinessType));
        Assert.False(FitOut.CashierNeeded(loaded.BusinessType));
    }

    [Fact]
    public void Chain_gym_drinks_needs_feed_cover_without_a_cashier()
    {
        // Chain: gym fit-out → drinks contract → drink sales
        var needs = new List<GoodsNeed>();
        Supply.Collect(needs, Gym, "ba:street_seventhavenue 15");
        var energyNeed = Assert.Single(needs, need => need.Item == Energy);
        var sodaNeed = Assert.Single(needs, need => need.Item == Soda);
        var list = Supply.List(
            new[]
            {
                new DeliveryStop("", energyNeed.Store, Energy, 5, ""),
                new DeliveryStop("", sodaNeed.Store, Soda, 5, ""),
            },
            Array.Empty<WarehouseHold>(),
            needs,
            new[]
            {
                new DailyUnits(energyNeed.Store, Energy, 3, 12),
                new DailyUnits(sodaNeed.Store, Soda, 3, 8),
            });
        var progress = FitOut.Progress(Gym, true, true, true, true, cashierHired: false);
        var pick = FitOut.Decide(
            new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") },
            "ba:street_thirdstreet 54",
            progress,
            requiredCourse: "");

        Assert.Contains("ba:street_seventhavenue 15", list.Wholesaler);
        Assert.True(progress.CashierHired);
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Step);
        Assert.False(FitOut.CashierNeeded(Gym));
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-gym-drinks").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
