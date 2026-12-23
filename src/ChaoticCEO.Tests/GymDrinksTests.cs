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
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 0,
            hubOnHand: 400,
            daily: 80));
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 40,
            hubOnHand: 8,
            daily: 4));
        Assert.False(GymDrinks.ShouldRestore(
            onContract: true,
            fridge: 0,
            hubOnHand: 0,
            daily: 80));
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 128,
            hubOnHand: 644,
            daily: 80));
        Assert.False(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 160,
            hubOnHand: 644,
            daily: 80));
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

    [Fact]
    public void Chain_typed_hub_open_then_thin_fridge_keeps_wholesaler_then_missing_sku_restored()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → thin fridge keeps wholesaler → missing drink SKU restored → fridge stays stocked
        // Winner: 10th Avenue energy 74 with daily 134 keeps the wholesaler. Winner after soda-only contract and dry energy: restore energydrink.
        WinRun.ClearPending();
        Assert.True(TypedHub.Stage3Ready(warehouseSupplied: true));
        Assert.False(StoreConnect.DropReady(onHand: 938, daily: 134, fridge: 74));
        Assert.False(StoreConnect.DropReady(onHand: 938, daily: 134, fridge: 134));
        Assert.True(StoreConnect.DropReady(onHand: 938, daily: 134, fridge: 268));
        var gym = "ba:street_tenthavenue 2";
        var stops = new[] { Contract("ba:street_firststreet 37", gym, Energy) };
        var holds = new[] { new WarehouseHold("Import Hub", "ba:street_fifthstreet", 12, Energy, 938) };
        var needs = new[] { new GoodsNeed(gym, Energy) };
        var sales = new[] { new DailyUnits(gym, Energy, 30, 134) };
        var thin = StoreConnect.Connect(
            GameApi.Live(),
            stops,
            holds,
            needs,
            sales,
            fridges: new[] { new StoreFridge(gym, Energy, 74) });
        Assert.Equal("", Assert.Single(thin).Drop);
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 0,
            hubOnHand: 0,
            daily: 80));
        Assert.True(GymDrinks.Decide(
            gymFitted: true,
            cash: Money.Reserve(100m) + GymDrinks.CashBuffer + 1m,
            reserve: Money.Reserve(100m),
            alreadySigned: false));
        WinRun.ClearPending();
    }

    [Fact]
    public void GymDrinks_restore_uses_gym_hub_energy_after_the_spoke_moves()
    {
        const string gymHub = "Gym Hub 8 12th Street, Lower Manhattan";
        var hubOnHand = TypedHub.CoverOnHand(
            gymHub,
            gymHub,
            typedOnHand: 0,
            importOnHand: 1200);
        Assert.Equal(0, hubOnHand);
        Assert.True(GymDrinks.ShouldRestore(
            onContract: false,
            fridge: 429,
            hubOnHand: hubOnHand,
            daily: 103));
        Assert.True(StoreConnect.DropReady(onHand: 1200, daily: 103, fridge: 429));
    }

    private static DeliveryStop Contract(string warehouse, string store, string item)
    {
        return new DeliveryStop(warehouse, store, item, 1016, "");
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
