using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class StoreNameTests
{
    [Fact]
    public void A_gift_shop_in_hells_kitchen_uses_the_street_and_neighborhood()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_giftshop",
            "ba:neighborhood_hellskitchen",
            "ba:street_ninthavenue",
            15);

        Assert.Equal("Gift Shop 15 9th Avenue, Hell's Kitchen", name);
        Assert.EndsWith(", Hell's Kitchen", name);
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

        Assert.Equal("Gym 15 7th Avenue, Garment District", seventh);
        Assert.Equal("Gym 15 9th Avenue, Garment District", ninth);
        Assert.NotEqual(seventh, ninth);
    }

    [Fact]
    public void A_blank_neighborhood_keeps_the_address_and_no_neighborhood()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_giftshop",
            "",
            "ba:street_ninthavenue",
            15);

        Assert.Equal("Gift Shop 15 9th Avenue", name);
    }

    [Fact]
    public void A_zero_number_drops_the_address_and_keeps_the_neighborhood()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_florist",
            "Midtown",
            "ba:street_thirdstreet",
            0);

        Assert.Equal("Florist, Midtown", name);
    }

    [Fact]
    public void Broadway_keeps_the_street_word_instead_of_the_number_alone()
    {
        var name = Starter.BusinessName(
            "ba:businesstype_gym",
            "ba:neighborhood_lowermanhattan",
            "ba:street_broadwaystreet",
            19);

        Assert.Equal("Gym 19 Broadway, Lower Manhattan", name);
    }

    [Fact]
    public void An_unknown_business_type_has_no_name()
    {
        Assert.Equal("", Starter.BusinessName("ba:businesstype_empty", "Midtown", "ba:street_thirdstreet", 4));
        Assert.Equal("", Starter.BusinessName("", "Midtown", "ba:street_thirdstreet", 4));
    }

    [Fact]
    public void A_factory_lot_gets_a_readable_factory_name()
    {
        var name = Starter.BusinessName(
            BusinessTypes.Factory,
            "ba:neighborhood_garmentdistrict",
            "ba:street_sixthavenue",
            12);

        Assert.Equal("Factory 12 6th Avenue, Garment District", name);
        Assert.True(Starter.NeedsRename("", name));
    }

    [Fact]
    public void A_clothing_flagship_gets_a_readable_store_name()
    {
        // Harvest: 1.25.23 day 38 retail.rented 5th Avenue 57 wrote no store.named.
        // Supply.PlayerStore skips a blank BusinessName, so cheap clothing never entered the forecast.
        var name = Starter.BusinessName(
            BusinessTypes.ClothingStore,
            "ba:neighborhood_lowermanhattan",
            "ba:street_fifthavenue",
            57);

        Assert.Equal("Clothing Store 57 5th Avenue, Lower Manhattan", name);
        Assert.True(Starter.NeedsRename("", name));
        Assert.True(Supply.PlayerStore(name, rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
        Assert.False(Supply.PlayerStore("", rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
    }

    [Fact]
    public void A_jewelry_flagship_gets_a_readable_store_name()
    {
        // Harvest: 1.27.2 day 89 retail.rented 8th Street 9 wrote no store.named.
        // Supply.PlayerStore skips a blank BusinessName, so expensive jewelry never entered the forecast.
        var name = Starter.BusinessName(
            BusinessTypes.JewelryStore,
            "ba:neighborhood_lowermanhattan",
            "ba:street_eighthstreet",
            9);

        Assert.Equal("Jewelry Store 9 8th Street, Lower Manhattan", name);
        Assert.True(Starter.NeedsRename("", name));
        Assert.True(Supply.PlayerStore(name, rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
        Assert.False(Supply.PlayerStore("", rentedByPlayer: true, ownedByPlayer: false, rivalId: null));
        Assert.NotEqual(
            Starter.BusinessName(
                BusinessTypes.ClothingStore,
                "ba:neighborhood_lowermanhattan",
                "ba:street_eighthstreet",
                9),
            name);
    }

    [Fact]
    public void Warehouse_and_typed_hub_names_are_readable()
    {
        Assert.Equal(
            "Import Hub 11 23rd Street, Industry City",
            Starter.ImportHubName(
                "ba:neighborhood_industrycity",
                "ba:street_twentythirdstreet",
                11));
        Assert.Equal(
            "Gym Hub 8 12th Street, Lower Manhattan",
            TypedHub.HubName(
                BusinessTypes.Gym,
                "ba:neighborhood_lowermanhattan",
                "ba:street_twelfthstreet",
                8));
        Assert.Equal(
            BusinessTypes.ClothingStore,
            TypedHub.TypeFromHubName("Clothingstore Hub 13 9th Street, Lower Manhattan"));
        Assert.Equal(
            "Headquarters 48 1st Street, Garment District",
            Starter.BusinessName(
                BusinessTypes.Headquarters,
                "ba:neighborhood_garmentdistrict",
                "ba:street_firststreet",
                48));
    }

    [Fact]
    public void NeedsRename_rewrites_generic_and_raw_ids_and_leaves_a_custom_name()
    {
        var wanted = "Gym 19 Broadway, Lower Manhattan";
        Assert.True(Starter.NeedsRename("Starter Gym 19 LM", wanted));
        Assert.True(Starter.NeedsRename("Headquarters 1ST48 GD", "Headquarters 48 1st Street, Garment District"));
        Assert.True(Starter.NeedsRename("ba:businesstype_gym", "Gym Hub 8 12th Street, Lower Manhattan"));
        Assert.True(Starter.NeedsRename("", wanted));
        Assert.False(Starter.NeedsRename(wanted, wanted));
        Assert.False(Starter.NeedsRename("Peter's Gym", wanted));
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
        Assert.Equal("Gift Shop 15 9th Avenue, Hell's Kitchen", name);
        Assert.NotEqual(pick.Name, name);
    }

    [Fact]
    public void RecordName_writes_store_named_once_and_skips_blank_name()
    {
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-StoreName-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Equal("", Starter.RecordName(root, 1, "ba:street_seventhavenue", 30, ""));

            var first = Starter.RecordName(root, 1, "ba:street_seventhavenue", 30, "Gym 30 7th Avenue, The Hamptons");
            var second = Starter.RecordName(root, 1, "ba:street_seventhavenue", 30, "Gym 30 7th Avenue, The Hamptons");

            Assert.Contains("store.named version=" + LoadLog.Version, first);
            Assert.Contains("day=1 street=ba:street_seventhavenue number=30 name=Gym_30_7th_Avenue,_The_Hamptons", first);
            Assert.Equal(first, second);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(root)));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_open_rent_catalog_pick_business_name_and_record_named_once()
    {
        // Chain: open rent → catalog pick → business name → store.named
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-StoreNameChain-" + Guid.NewGuid().ToString("N"));
        try
        {
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[]
                {
                    new RentLot("ba:street_seventhavenue", 30, 60m),
                    new RentLot("ba:street_ninthavenue", 15, 120m),
                },
                cash: 15000m,
                anyRented: false,
                api);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var name = Starter.BusinessName(
                pick.BusinessType,
                "ba:neighborhood_thehamptons",
                rented.Street,
                rented.Number);
            var logged = Starter.RecordName(root, 1, rented.Street, rented.Number, name);
            var repeat = Starter.RecordName(root, 1, rented.Street, rented.Number, name);

            Assert.Equal("ba:street_seventhavenue", rented.Street);
            Assert.Equal(30, rented.Number);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("Gym 30 7th Avenue, The Hamptons", name);
            Assert.Contains("store.named version=" + LoadLog.Version, logged);
            Assert.Contains("name=Gym_30_7th_Avenue,_The_Hamptons", logged);
            Assert.Equal(logged, repeat);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(root)));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_readable_name_then_typed_hub_owns_the_gym_hub()
    {
        // Chain: open rent → catalog pick → business name → store.named → typed hub name
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live());
        var store = Starter.BusinessName(
            pick.BusinessType,
            "ba:neighborhood_lowermanhattan",
            "ba:street_broadwaystreet",
            19);
        var hub = TypedHub.HubName(
            pick.BusinessType,
            "ba:neighborhood_lowermanhattan",
            "ba:street_twelfthstreet",
            8);

        Assert.Equal("ba:businesstype_gym", pick.BusinessType);
        Assert.Equal("Gym 19 Broadway, Lower Manhattan", store);
        Assert.Equal("Gym Hub 8 12th Street, Lower Manhattan", hub);
        Assert.True(TypedHub.OwnsHub(hub, BusinessTypes.Gym));
        Assert.True(TypedHub.OwnsHub(BusinessTypes.Gym, BusinessTypes.Gym));
        Assert.False(TypedHub.OwnsHub(hub, BusinessTypes.FastFoodRestaurant));
        Assert.Equal(
            "Import Hub 11 23rd Street, Industry City",
            Starter.ImportHubName(
                "ba:neighborhood_industrycity",
                "ba:street_twentythirdstreet",
                11));
    }
}
