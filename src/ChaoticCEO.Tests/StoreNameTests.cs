using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class StoreNameTests
{
    [Fact]
    public void A_gift_shop_in_hells_kitchen_ends_with_the_neighborhood_initials()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_giftshop",
            "ba:neighborhood_hellskitchen",
            "ba:street_ninthavenue",
            15);

        Assert.Equal("Starter Gift 9AV15 HK", name);
        Assert.EndsWith(" HK", name);
    }

    [Fact]
    public void Two_stores_in_one_neighborhood_on_different_streets_keep_different_names()
    {
        var seventh = Starter.BusinessName(
            "ba:businesstype_gym",
            "ba:neighborhood_garmentdistrict",
            "ba:street_seventhavenue",
            15);
        var ninth = Starter.BusinessName(
            "ba:businesstype_gym",
            "ba:neighborhood_garmentdistrict",
            "ba:street_ninthavenue",
            15);

        Assert.Equal("Starter Gym 7AV15 GD", seventh);
        Assert.Equal("Starter Gym 9AV15 GD", ninth);
        Assert.NotEqual(seventh, ninth);
    }

    [Fact]
    public void A_blank_neighborhood_keeps_the_address_and_no_initials()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_giftshop",
            "",
            "ba:street_ninthavenue",
            15);

        Assert.Equal("Starter Gift 9AV15", name);
    }

    [Fact]
    public void A_zero_number_drops_the_address_and_keeps_the_initials()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_florist",
            "Midtown",
            "ba:street_thirdstreet",
            0);

        Assert.Equal("Starter Florist M", name);
    }

    [Fact]
    public void An_unknown_business_type_has_no_name()
    {
        Assert.Equal("", Starter.BusinessName("ba:businesstype_empty", "Midtown", "ba:street_thirdstreet", 4));
        Assert.Equal("", Starter.BusinessName("", "Midtown", "ba:street_thirdstreet", 4));
    }

    [Theory]
    [InlineData("ba:neighborhood_hellskitchen", "HK")]
    [InlineData("ba:neighborhood_garmentdistrict", "GD")]
    [InlineData("ba:neighborhood_murrayhill", "MH")]
    [InlineData("ba:neighborhood_midtown", "M")]
    [InlineData("Lower Manhattan", "LM")]
    [InlineData("Industry City", "IC")]
    [InlineData("ba:neighborhood_thehamptons", "TH")]
    [InlineData("", "")]
    public void Initials_read_the_neighborhood_words(string neighborhood, string expected)
    {
        Assert.Equal(expected, Starter.Initials(neighborhood));
    }

    [Fact]
    public void Chain_open_rent_stage_one_pick_then_a_distinct_name()
    {
        // Chain: open rent → stage 1 pick → business name
        var api = GameApi.Live();
        var rented = Rent.Choose(
            new[]
            {
                new RentLot("ba:street_ninthavenue", 15, 40m),
                new RentLot("ba:street_seventhavenue", 15, 80m),
            },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);

        var name = Starter.BusinessName(
            pick.BusinessType,
            "ba:neighborhood_hellskitchen",
            rented.Street,
            rented.Number);

        Assert.Equal("ba:street_ninthavenue", rented.Street);
        Assert.Equal(15, rented.Number);
        Assert.Equal("ba:businesstype_giftshop", pick.BusinessType);
        Assert.Equal("Starter Gift 9AV15 HK", name);
        Assert.NotEqual(pick.Name, name);
    }
}
