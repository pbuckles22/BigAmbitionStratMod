using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class RentTests
{
    [Fact]
    public void Rent_names_the_cheaper_lot_and_the_call()
    {
        var api = GameApi.Live();
        var chosen = Rent.Choose(
            new[]
            {
                new RentLot("ba:street_high", 2, 80m),
                new RentLot("ba:street_low", 9, 40m),
            },
            cash: 100m,
            anyRented: false,
            api);

        Assert.True(chosen.Rented);
        Assert.Equal("ba:street_low", chosen.Street);
        Assert.Equal(9, chosen.Number);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", chosen.Call);
        Assert.Equal(chosen.Call, api.Call("rent"));
    }

    [Fact]
    public void Rent_a_tie_keeps_the_later_lot_and_skips_what_cannot_be_rented()
    {
        var api = GameApi.Live();
        var tie = Rent.Choose(
            new[]
            {
                new RentLot("ba:street_early", 1, 40m),
                new RentLot("ba:street_late", 8, 40m),
            },
            cash: 100m,
            anyRented: false,
            api);
        var overCash = Rent.Choose(
            new[] { new RentLot("ba:street_high", 2, 80m) },
            cash: 30m,
            anyRented: false,
            api);
        var blank = Rent.Choose(
            new[]
            {
                new RentLot("", 3, 1m),
                new RentLot("ba:street_zero", 0, 1m),
                new RentLot("ba:street_kept", 4, 20m),
            },
            cash: 100m,
            anyRented: false,
            api);
        var taken = Rent.Choose(
            new[] { new RentLot("ba:street_low", 9, 40m) },
            cash: 100m,
            anyRented: true,
            api);
        var unavailable = Rent.Choose(
            new[]
            {
                new RentLot("ba:street_cheap", 1, 5m, available: false),
                new RentLot("ba:street_open", 2, 50m),
            },
            cash: 100m,
            anyRented: false,
            api);

        Assert.Equal("ba:street_late", tie.Street);
        Assert.Equal(8, tie.Number);
        Assert.Equal(api.Call("rent"), tie.Call);
        Assert.False(overCash.Rented);
        Assert.Equal("", overCash.Call);
        Assert.Equal("ba:street_kept", blank.Street);
        Assert.False(taken.Rented);
        Assert.Equal("ba:street_open", unavailable.Street);
        Assert.Equal(2, unavailable.Number);
    }

    [Fact]
    public void IsLotRentable_rejects_unowned_dlc_and_active_special_rival()
    {
        Assert.True(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false));

        Assert.False(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: false,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false));

        Assert.False(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: true));

        Assert.False(Rent.IsLotRentable(
            availableForRent: false,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false));

        Assert.False(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: true,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false));
    }

    [Fact]
    public void IsLotRentable_allows_player_owned_or_rivals_disabled_when_dlc_is_owned()
    {
        Assert.True(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: true,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: true));

        Assert.True(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: false,
            ownerIsActiveSpecialRival: true));
    }

    [Fact]
    public void Chain_open_lot_filter_skips_dlc_and_active_rival_before_rent_choose()
    {
        // Chain: Rent.IsLotRentable -> RentLot -> Rent.Choose
        var candidates = new[]
        {
            (street: "ba:street_dlc", number: 1, rent: 10m, dlc: false, activeRival: false),
            (street: "ba:street_rival", number: 2, rent: 20m, dlc: true, activeRival: true),
            (street: "ba:street_open", number: 3, rent: 50m, dlc: true, activeRival: false),
        };

        var lots = new List<RentLot>();
        foreach (var c in candidates)
        {
            if (Rent.IsLotRentable(
                availableForRent: true,
                rentedByPlayer: false,
                dlcOwned: c.dlc,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: true,
                ownerIsActiveSpecialRival: c.activeRival))
            {
                lots.Add(new RentLot(c.street, c.number, c.rent));
            }
        }

        var chosen = Rent.Choose(lots, cash: 100m, anyRented: false, GameApi.Live());

        Assert.True(chosen.Rented);
        Assert.Equal("ba:street_open", chosen.Street);
        Assert.Equal(3, chosen.Number);
    }

    [Fact]
    public void Rent_rejects_zero_and_negative_daily_rent()
    {
        var api = GameApi.Live();
        var chosen = Rent.Choose(
            new[]
            {
                new RentLot("ba:street_zero", 1, 0m),
                new RentLot("ba:street_neg", 2, -10m),
                new RentLot("ba:street_valid", 3, 45m),
            },
            cash: 100m,
            anyRented: false,
            api);

        Assert.True(chosen.Rented);
        Assert.Equal("ba:street_valid", chosen.Street);
        Assert.Equal(3, chosen.Number);

        var onlyZero = Rent.Choose(
            new[] { new RentLot("ba:street_zero", 1, 0m) },
            cash: 100m,
            anyRented: false,
            api);

        Assert.False(onlyZero.Rented);
        Assert.Equal("", onlyZero.Call);
    }

    [Fact]
    public void Chain_open_lot_filter_and_rent_choose_skip_zero_rent_lot()
    {
        // Chain: Rent.IsLotRentable -> RentLot -> Rent.Choose
        var candidates = new[]
        {
            (street: "ba:street_vacated", number: 1, rent: 0m, dlc: true, activeRival: false),
            (street: "ba:street_priced", number: 2, rent: 50m, dlc: true, activeRival: false),
        };

        var lots = new List<RentLot>();
        foreach (var c in candidates)
        {
            if (Rent.IsLotRentable(
                availableForRent: true,
                rentedByPlayer: false,
                dlcOwned: c.dlc,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: true,
                ownerIsActiveSpecialRival: c.activeRival))
            {
                lots.Add(new RentLot(c.street, c.number, c.rent));
            }
        }

        var chosen = Rent.Choose(lots, cash: 100m, anyRented: false, GameApi.Live());

        Assert.True(chosen.Rented);
        Assert.Equal("ba:street_priced", chosen.Street);
        Assert.Equal(2, chosen.Number);
    }

    [Fact]
    public void CanAfford_checks_deposit_layout_and_daily_market_rent()
    {
        Assert.True(Rent.CanAfford(cash: 1500m, deposit: 1000m, defaultLayoutPrice: 300m, dailyMarketRent: 200m));
        Assert.True(Rent.CanAfford(cash: 2000m, deposit: 1000m, defaultLayoutPrice: 300m, dailyMarketRent: 200m));
        Assert.False(Rent.CanAfford(cash: 1499m, deposit: 1000m, defaultLayoutPrice: 300m, dailyMarketRent: 200m));
        Assert.False(Rent.CanAfford(cash: 0m, deposit: 0m, defaultLayoutPrice: 0m, dailyMarketRent: 0m));
    }

    [Fact]
    public void Chain_open_lot_choose_and_upfront_affordability_gate_use_building_helper()
    {
        // Chain: Rent.IsLotRentable -> RentLot -> Rent.Choose -> Rent.CanAfford
        var lots = new List<RentLot>();
        if (Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false))
        {
            lots.Add(new RentLot("ba:street_open", 7, 150m));
        }

        var chosen = Rent.Choose(lots, cash: 5000m, anyRented: false, GameApi.Live());

        Assert.True(chosen.Rented);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", chosen.Call);
        Assert.True(Rent.CanAfford(cash: 5000m, deposit: 3000m, defaultLayoutPrice: 1500m, dailyMarketRent: 150m));
        Assert.False(Rent.CanAfford(cash: 4000m, deposit: 3000m, defaultLayoutPrice: 1500m, dailyMarketRent: 150m));
    }

    [Fact]
    public void IsLotRentable_rejects_lot_with_no_starter_offer()
    {
        // Harvest: 1.24.2.18 rented 37 3rd Street (Empty Office, $23/day) which had zero starter layouts.
        Assert.False(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false,
            hasStarterOffer: false));
        Assert.True(Rent.IsLotRentable(
            availableForRent: true,
            rentedByPlayer: false,
            dlcOwned: true,
            buildingOwnedByPlayer: false,
            rivalsFeatureEnabled: true,
            ownerIsActiveSpecialRival: false,
            hasStarterOffer: true));
    }

    [Fact]
    public void BuildingTypeMatches_rejects_office_for_retail_starter()
    {
        Assert.True(Starter.BuildingTypeMatches("ba:buildingtype_retail", "ba:buildingtype_retail"));
        Assert.True(Starter.BuildingTypeMatches("BA:BUILDINGTYPE_RETAIL", "ba:buildingtype_retail"));
        Assert.False(Starter.BuildingTypeMatches("ba:buildingtype_office", "ba:buildingtype_retail"));
        Assert.False(Starter.BuildingTypeMatches("", "ba:buildingtype_retail"));
        Assert.False(Starter.BuildingTypeMatches("ba:buildingtype_retail", ""));
    }

    [Fact]
    public void Chain_open_lots_skips_cheap_office_and_rents_retail_starter()
    {
        // Chain: Starter.BuildingTypeMatches → Rent.IsLotRentable → Rent.Choose → Starter.Choose
        var candidates = new[]
        {
            (street: "ba:street_thirdstreet", number: 37, rent: 23m, buildingType: "ba:buildingtype_office"),
            (street: "ba:street_seventhavenue", number: 15, rent: 87m, buildingType: "ba:buildingtype_retail"),
        };

        var lots = new List<RentLot>();
        foreach (var c in candidates)
        {
            var hasStarterOffer = Starter.BuildingTypeMatches(c.buildingType, "ba:buildingtype_retail");
            if (Rent.IsLotRentable(
                availableForRent: true,
                rentedByPlayer: false,
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: true,
                ownerIsActiveSpecialRival: false,
                hasStarterOffer: hasStarterOffer))
            {
                lots.Add(new RentLot(c.street, c.number, c.rent));
            }
        }

        var chosen = Rent.Choose(lots, cash: 15000m, anyRented: false, GameApi.Live());
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live());

        Assert.True(chosen.Rented);
        Assert.Equal("ba:street_seventhavenue", chosen.Street);
        Assert.Equal(15, chosen.Number);
        Assert.True(pick.Loaded);
    }
}
