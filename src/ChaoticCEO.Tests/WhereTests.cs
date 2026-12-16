using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class WhereTests
{
    [Fact]
    public void Where_names_cluster_min()
    {
        Assert.Equal(2, Where.SiteClusterMin);
    }

    [Fact]
    public void Where_decide_a_cluster_street_beats_a_higher_traffic_ratio()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_lonely", 9, familyOnStreet: 1, traffic: 100m, dailyRent: 10m, cost: 100m),
                new SiteCandidate("ba:street_cluster", 3, familyOnStreet: Where.SiteClusterMin, traffic: 20m, dailyRent: 10m, cost: 100m),
                new SiteCandidate("ba:street_cluster", 4, familyOnStreet: Where.SiteClusterMin, traffic: 15m, dailyRent: 10m, cost: 100m),
            },
            cash: 1000m,
            reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_cluster", pick.Street);
        Assert.Equal(3, pick.Number);
    }

    [Fact]
    public void Where_decide_without_a_cluster_picks_the_larger_traffic_per_rent()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_a", 1, familyOnStreet: 0, traffic: 40m, dailyRent: 10m, cost: 50m),
                new SiteCandidate("ba:street_b", 2, familyOnStreet: 1, traffic: 90m, dailyRent: 30m, cost: 50m),
                new SiteCandidate("ba:street_c", 3, familyOnStreet: 0, traffic: 50m, dailyRent: 10m, cost: 50m),
            },
            cash: 1000m,
            reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_c", pick.Street);
        Assert.Equal(3, pick.Number);
    }

    [Fact]
    public void Where_decide_a_tie_keeps_the_later_building()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_a", 1, familyOnStreet: 0, traffic: 50m, dailyRent: 10m, cost: 50m),
                new SiteCandidate("ba:street_b", 2, familyOnStreet: 0, traffic: 100m, dailyRent: 20m, cost: 50m),
            },
            cash: 1000m,
            reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_b", pick.Street);
        Assert.Equal(2, pick.Number);
    }

    [Fact]
    public void Where_decide_a_building_over_the_cash_reserve_is_not_a_choice()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_rich", 1, familyOnStreet: Where.SiteClusterMin, traffic: 100m, dailyRent: 10m, cost: 950m),
                new SiteCandidate("ba:street_ok", 2, familyOnStreet: 0, traffic: 20m, dailyRent: 10m, cost: 100m),
            },
            cash: 1000m,
            reserve: 100m);
        var none = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_rich", 1, familyOnStreet: 0, traffic: 100m, dailyRent: 10m, cost: 950m),
            },
            cash: 1000m,
            reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_ok", pick.Street);
        Assert.Equal(2, pick.Number);
        Assert.False(none.Chosen);
        Assert.Equal("", none.Street);
        Assert.Equal(0, none.Number);
    }

    [Fact]
    public void Where_decide_skips_blank_zero_rent_and_empty_lists()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("", 1, familyOnStreet: 0, traffic: 100m, dailyRent: 10m, cost: 10m),
                new SiteCandidate("ba:street_a", 0, familyOnStreet: 0, traffic: 100m, dailyRent: 10m, cost: 10m),
                new SiteCandidate("ba:street_b", 2, familyOnStreet: 0, traffic: 100m, dailyRent: 0m, cost: 10m),
                new SiteCandidate("ba:street_c", 3, familyOnStreet: 0, traffic: 40m, dailyRent: 10m, cost: 10m),
            },
            cash: 1000m,
            reserve: 100m);
        var empty = Where.Decide(Array.Empty<SiteCandidate>(), 1000m, 100m);
        var missing = Where.Decide(null, 1000m, 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_c", pick.Street);
        Assert.Equal(3, pick.Number);
        Assert.False(empty.Chosen);
        Assert.False(missing.Chosen);
    }

    [Fact]
    public void Where_decide_a_cost_equal_to_cash_minus_reserve_still_wins()
    {
        var pick = Where.Decide(
            new[]
            {
                new SiteCandidate("ba:street_edge", 5, familyOnStreet: 0, traffic: 10m, dailyRent: 10m, cost: 900m),
            },
            cash: 1000m,
            reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_edge", pick.Street);
        Assert.Equal(5, pick.Number);
    }

    [Fact]
    public void Where_upfront_rent_cost_sums_deposit_layout_and_daily_rent()
    {
        Assert.Equal(1650m, Where.UpfrontRentCost(deposit: 1000m, defaultLayoutPrice: 500m, dailyRent: 150m));
        Assert.Equal(150m, Where.UpfrontRentCost(deposit: -10m, defaultLayoutPrice: -5m, dailyRent: 150m));
        Assert.Equal(0m, Where.UpfrontRentCost(deposit: 0m, defaultLayoutPrice: 0m, dailyRent: 0m));
    }

    [Fact]
    public void Where_chain_upfront_cost_and_live_site_metrics_drive_site_pick()
    {
        // Chain: Rent.IsLotRentable -> Where.UpfrontRentCost -> SiteCandidate -> Where.Decide
        Assert.True(Rent.IsLotRentable(true, false, true, false, true, false));

        var pricey = new SiteCandidate(
            "ba:street_fifthavenue",
            10,
            familyOnStreet: 0,
            traffic: 90m,
            dailyRent: 200m,
            cost: Where.UpfrontRentCost(deposit: 800m, defaultLayoutPrice: 300m, dailyRent: 200m),
            neighborhood: "ba:neighborhood_midtown",
            businessesInNeighborhood: 1);
        var affordable = new SiteCandidate(
            "ba:street_seventhavenue",
            15,
            familyOnStreet: 0,
            traffic: 40m,
            dailyRent: 100m,
            cost: Where.UpfrontRentCost(deposit: 400m, defaultLayoutPrice: 100m, dailyRent: 100m),
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: 0);

        var pick = Where.Decide(new[] { pricey, affordable }, cash: 1000m, reserve: 200m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_seventhavenue", pick.Street);
        Assert.Equal(15, pick.Number);
    }

    [Fact]
    public void Where_chain_neighborhood_count_enforces_district_cap()
    {
        // Chain: Where.UpfrontRentCost -> SiteCandidate -> Where.Decide (districtCap)
        var capped = new SiteCandidate(
            "ba:street_seventhavenue",
            15,
            familyOnStreet: Where.SiteClusterMin,
            traffic: 90m,
            dailyRent: 100m,
            cost: Where.UpfrontRentCost(deposit: 300m, defaultLayoutPrice: 0m, dailyRent: 100m),
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: 3);
        var open = new SiteCandidate(
            "ba:street_eighthavenue",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 100m,
            cost: Where.UpfrontRentCost(deposit: 300m, defaultLayoutPrice: 0m, dailyRent: 100m),
            neighborhood: "ba:neighborhood_hells_kitchen",
            businessesInNeighborhood: 1);

        var pick = Where.Decide(new[] { capped, open }, cash: 2000m, reserve: 200m, districtCap: 3);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_eighthavenue", pick.Street);
        Assert.Equal(22, pick.Number);
    }

    [Fact]
    public void Later_store_rejects_a_lot_with_no_layout_offer()
    {
        Assert.False(Where.OffersLayout(false));
        Assert.True(Where.OffersLayout(true));
    }

    [Fact]
    public void Chain_first_store_offer_screen_skips_a_no_offer_lot_for_the_later_rent()
    {
        // Chain: Rent.IsLotRentable → Where.DecideLaterStore
        // Winner: no starter offer. Tenth Avenue has the better traffic ratio.
        var tenth = new SiteCandidate(
            "ba:street_tenthavenue",
            30,
            familyOnStreet: 0,
            traffic: 80m,
            dailyRent: 10m,
            cost: 1000m);
        var seventh = new SiteCandidate(
            "ba:street_seventhavenue",
            30,
            familyOnStreet: 0,
            traffic: 20m,
            dailyRent: 40m,
            cost: 5000m);

        var pick = Where.DecideLaterStore(
            new[] { tenth, seventh },
            new[] { false, true },
            cash: 20000m,
            reserve: 0m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_seventhavenue", pick.Street);
        Assert.Equal(30, pick.Number);
    }

    [Fact]
    public void Chain_no_offer_lot_does_not_rent_when_it_is_the_only_lot_cash_can_buy()
    {
        // Chain: Rent.IsLotRentable → Where.DecideLaterStore
        // Winner: no starter offer. The cheap lot is the only one inside the cash room.
        var cheap = new SiteCandidate(
            "ba:street_tenthavenue",
            30,
            familyOnStreet: 0,
            traffic: 80m,
            dailyRent: 10m,
            cost: 1000m);
        var dear = new SiteCandidate(
            "ba:street_seventhavenue",
            30,
            familyOnStreet: 0,
            traffic: 20m,
            dailyRent: 40m,
            cost: 9000m);

        var pick = Where.DecideLaterStore(
            new[] { cheap, dear },
            new[] { false, true },
            cash: 2000m,
            reserve: 0m);

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Street);
    }
}
