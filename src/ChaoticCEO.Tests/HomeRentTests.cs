using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class HomeRentTests
{
    private static readonly HomeLot Uncle = new HomeLot(
        "ba:street_thirdstreet",
        45,
        dailyRent: 40m,
        available: true,
        hamptons: false,
        deposit: 1200m,
        layoutPrice: 200m);

    private static readonly HomeLot Cheaper = new HomeLot(
        "ba:street_firststreet",
        8,
        dailyRent: 25m,
        available: true,
        hamptons: false,
        deposit: 750m,
        layoutPrice: 150m);

    private static readonly HomeLot Hamptons = new HomeLot(
        "ba:street_hampton",
        1,
        dailyRent: 200m,
        available: true,
        hamptons: true,
        deposit: 6000m,
        layoutPrice: 800m);

    [Fact]
    public void HomeRent_takes_uncle_apartment_before_a_cheaper_home()
    {
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Cheaper, Uncle, Hamptons },
            cash: 5000m,
            waiveDayRent: false,
            api);

        Assert.True(pick.Rented);
        Assert.Equal("ba:street_thirdstreet", pick.Street);
        Assert.Equal(45, pick.Number);
        Assert.Equal(api.Call("rent"), pick.Call);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", pick.Call);
        Assert.False(pick.Furnished);
    }

    [Fact]
    public void HomeRent_skips_when_the_owner_already_has_a_home()
    {
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: true,
            new[] { Uncle },
            cash: 5000m,
            waiveDayRent: true,
            api);

        Assert.False(pick.Rented);
        Assert.Equal("", pick.Street);
    }

    [Fact]
    public void HomeRent_falls_back_to_the_cheapest_home_when_uncle_is_taken()
    {
        var taken = new HomeLot(
            Uncle.Street,
            Uncle.Number,
            Uncle.DailyRent,
            available: false,
            hamptons: false,
            Uncle.Deposit,
            Uncle.LayoutPrice);
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Hamptons, taken, Cheaper },
            cash: 5000m,
            waiveDayRent: false,
            api);

        Assert.True(pick.Rented);
        Assert.Equal("ba:street_firststreet", pick.Street);
        Assert.Equal(8, pick.Number);
        Assert.False(StoreLot.IsRentable(true, false, "ba:buildingtype_residential", "ba:buildingtype_retail"));
    }

    [Fact]
    public void HomeDesign_prefers_the_modern_layout()
    {
        Assert.Equal("Modern", HomeDesign.Pick(new[] { "Rustic", "Modern" }));
        Assert.Equal("modern", HomeDesign.Pick(new[] { "Rustic", "modern" }));
        Assert.Equal("Rustic", HomeDesign.Pick(new[] { "Rustic" }));
        Assert.Equal("", HomeDesign.Pick(System.Array.Empty<string>()));
    }

    [Fact]
    public void HomeDesign_price_is_the_fee_plus_layout_furniture_minus_sold_credit()
    {
        Assert.Equal(41154m, HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 0m));
        Assert.Equal(39154m, HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 2000m));
        Assert.Equal(0m, HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 50000m));
        Assert.True(HomeDesign.Afford(41154m, cash: 41154m));
        Assert.False(HomeDesign.Afford(41154m, cash: 10000m));
    }

    [Fact]
    public void HomeDesign_needs_the_layout_when_the_home_only_has_the_empty_shell_or_bought_items()
    {
        var layout = new[]
        {
            "ba:itemname_bed1",
            "ba:itemname_standardfridge",
            "ba:itemname_laptop",
        };
        var emptyShell = new[]
        {
            "ba:itemname_ceilinglamptube",
            "ba:itemname_deliveryspot",
        };
        var bought = new[]
        {
            "ba:itemname_kingsizebed",
            "ba:itemname_standardfridge",
            "ba:itemname_expensivetv",
            "ba:itemname_gamingcomputer",
        };

        Assert.True(HomeDesign.Needs(emptyShell, layout));
        Assert.True(HomeDesign.Needs(bought, layout));
        Assert.False(HomeDesign.Needs(layout, layout));
        Assert.False(HomeDesign.Needs(layout, System.Array.Empty<string>()));
    }

    [Fact]
    public void HomeRent_cannot_afford_skips_the_lot()
    {
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Uncle },
            cash: 10m,
            waiveDayRent: false,
            api);

        Assert.False(pick.Rented);
    }

    [Fact]
    public void Chain_load_save_then_no_home_then_rent_apartment_then_happiness_at_least_fifty()
    {
        // Chain: load save → happiness 0 → no home → rent apartment → happiness ≥ 50
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.99f, 100f, 0f, false, false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-home-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, loaded, 123);
            var pick = HomeRent.Decide(
                alreadyHoused: false,
                new[] { Uncle, Cheaper },
                cash: 3600000m,
                waiveDayRent: false,
                api);
            var written = HomeRent.Record(dir.FullName, pick, 123);
            var housed = new[]
            {
                "ba:happinessmodifier_walked_in_the_park",
                "ba:happinessmodifier_positive_revenue",
                "ba:happinessmodifier_completed_personal_goal",
                HappinessCare.FirstApartment,
            };
            var happiness = HappinessCare.Score(housed);
            var layout = new[]
            {
                "ba:itemname_bed1",
                "ba:itemname_standardfridge",
                "ba:itemname_laptop",
            };
            var design = HomeDesign.Pick(new[] { "Rustic", "Modern" });
            var price = HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 0m);

            Assert.Contains(" happiness=0 ", seen);
            Assert.True(pick.Rented);
            Assert.Equal(45, pick.Number);
            Assert.Contains("home.rented version=" + LoadLog.Version, written);
            Assert.Contains(" street=ba:street_thirdstreet ", written);
            Assert.Contains(" number=45 ", written);
            Assert.Contains(" call=Helpers.BuildingHelper.RentBuilding", written);
            Assert.DoesNotContain("building.rented ", written);
            Assert.True(happiness >= 50f);
            Assert.Equal("Modern", design);
            Assert.True(HomeDesign.Needs(System.Array.Empty<string>(), layout));
            Assert.True(HomeDesign.Afford(price, cash: 3600000m));
            Assert.False(HomeDesign.Needs(layout, layout));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_apartment_then_pay_interior_design()
    {
        // Chain: load save → no home → rent apartment → pay interior design → layout bed and fridge
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Uncle },
            cash: 5000m,
            waiveDayRent: true,
            api);
        var layout = new[]
        {
            "ba:itemname_bed1",
            "ba:itemname_standardfridge",
            "ba:itemname_laptop",
        };
        var emptyShell = new[] { "ba:itemname_ceilinglamptube" };
        var design = HomeDesign.Pick(new[] { "Modern", "Rustic" });
        var price = HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 0m);
        var designed = HomeDesign.Record(
            Path.Combine(Path.GetTempPath(), "ceo-design-" + Guid.NewGuid().ToString("N")),
            pick.Street,
            pick.Number,
            design,
            price,
            123);

        Assert.True(pick.Rented);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", pick.Call);
        Assert.Equal(api.Call("rent"), pick.Call);
        Assert.Equal("Modern", design);
        Assert.True(HomeDesign.Needs(emptyShell, layout));
        Assert.Equal(41154m, price);
        Assert.True(HomeDesign.Afford(price, cash: 3600000m));
        Assert.False(HomeDesign.Afford(price, cash: 5000m));
        Assert.Contains("home.designed version=" + LoadLog.Version, designed);
        Assert.Contains(" street=ba:street_thirdstreet ", designed);
        Assert.Contains(" number=45 ", designed);
        Assert.Contains(" design=Modern ", designed);
        Assert.Contains(" call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet", designed);
        Assert.False(HomeDesign.Needs(layout, layout));
        Assert.False(HomeRent.Decide(alreadyHoused: true, new[] { Uncle }, 5000m, true, api).Rented);
    }

    [Fact]
    public void Chain_already_housed_diy_furniture_then_pay_interior_design()
    {
        // Chain: load save → no home → rent apartment → bought furniture → pay interior design → layout bed and fridge
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Uncle },
            cash: 3600000m,
            waiveDayRent: false,
            api);
        var bought = new[]
        {
            "ba:itemname_kingsizebed",
            "ba:itemname_standardfridge",
            "ba:itemname_expensivetv",
            "ba:itemname_gamingcomputer",
        };
        var layout = new[]
        {
            "ba:itemname_bed1",
            "ba:itemname_standardfridge",
            "ba:itemname_laptop",
        };
        var housed = HomeRent.Decide(alreadyHoused: true, new[] { Uncle }, 3600000m, false, api);
        var price = HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 2000m);

        Assert.True(pick.Rented);
        Assert.False(housed.Rented);
        Assert.True(HomeDesign.Needs(bought, layout));
        Assert.Equal(39154m, price);
        Assert.True(HomeDesign.Afford(price, cash: 3600000m));
        Assert.False(HomeDesign.Needs(layout, layout));
    }

    [Fact]
    public void Chain_rent_apartment_before_design_cash_is_ready()
    {
        // Chain: load save → no home → rent apartment → design waits for cash → pay interior design
        var api = GameApi.Live();
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[] { Uncle },
            cash: 5000m,
            waiveDayRent: true,
            api);
        var price = HomeDesign.Price(fee: 31644m, layout: 9510m, sold: 0m);

        Assert.True(pick.Rented);
        Assert.Equal(45, pick.Number);
        Assert.False(HomeDesign.Afford(price, cash: 5000m));
        Assert.True(HomeDesign.Afford(price, cash: 3600000m));
        Assert.Equal("Modern", HomeDesign.Pick(new[] { "Modern", "Rustic" }));
    }

    [Fact]
    public void HomeRent_residential_is_not_a_store_fitout_lot()
    {
        Assert.True(HomeRent.SkipStoreWork("ba:buildingtype_residential"));
        Assert.False(HomeRent.SkipStoreWork("ba:buildingtype_retail"));
        Assert.False(HomeRent.SkipStoreWork(""));
    }
}
