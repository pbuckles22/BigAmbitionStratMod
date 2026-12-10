using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class WholesalerTests
{
    private const string GiftWholesale = "ba:street_firststreet 37";

    [Fact]
    public void Wholesaler_names_the_contract()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-wholesale-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Wholesaler.Record(dir.FullName, signed, 1);
            var again = Wholesaler.Record(dir.FullName, signed, 1);

            Assert.True(layout.Loaded);
            Assert.Equal("ba:businesstype_giftshop", layout.BusinessType);
            Assert.True(signed.Signed);
            Assert.Equal(GiftWholesale, signed.Wholesale);
            Assert.Equal("ba:street_seventhavenue", signed.Street);
            Assert.Equal(26, signed.Number);
            Assert.Equal("Dialogs.WholesaleStoreManagerDialog.StartContract", signed.Call);
            Assert.Equal(signed.Call, api.Call("wholesaler contract"));
            Assert.Equal(
                "contract.signed version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=26 wholesale=" + GiftWholesale
                    + " call=" + signed.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("contract.signed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Wholesaler_gift_shop_catalog_covers_GiftShopWholesalers_layout_stock()
    {
        // Inspected from StreamingAssets/BusinessLayouts/GiftShop/*/GiftShopWholesalers.json
        // (cheapgift, cheapflower, sodacan, paperbag, umbrella). Do not guess umbrella.
        var needed = Wholesaler.GiftShopWholesalersStock();
        var catalog = Wholesaler.Catalog("ba:businesstype_giftshop");

        Assert.Equal(
            new[]
            {
                "ba:itemname_cheapgift",
                "ba:itemname_cheapflower",
                "ba:itemname_sodacan",
                "ba:itemname_paperbag",
                "ba:itemname_umbrella",
            },
            needed);
        Assert.True(Wholesaler.Covers(needed, catalog));
        Assert.Contains("ba:itemname_umbrella", catalog);
        Assert.Contains("ba:itemname_paperbag", catalog);
        Assert.Contains("ba:itemname_sodacan", catalog);
        Assert.Contains("ba:itemname_cheapflower", catalog);
        Assert.Contains("ba:itemname_cheapgift", catalog);
    }

    [Fact]
    public void Wholesaler_covers_fails_when_catalog_misses_a_needed_item()
    {
        // Harvest: day-8 reds for umbrella/paperbag/flowers/soda while catalog was gifts-only.
        Assert.False(
            Wholesaler.Covers(
                Wholesaler.GiftShopWholesalersStock(),
                new[] { "ba:itemname_cheapgift", "ba:itemname_expensivegift" }));
        Assert.False(Wholesaler.Covers(Wholesaler.GiftShopWholesalersStock(), null));
        Assert.False(Wholesaler.Covers(null, Wholesaler.Catalog("ba:businesstype_giftshop")));
        Assert.Empty(Wholesaler.Catalog(""));
        Assert.Empty(Wholesaler.Catalog(null));
    }

    [Fact]
    public void Wholesaler_gift_shop_layout_umbrella_is_specialty_cargo()
    {
        Assert.Equal("specialty", Advisor.CargoFamily("ba:itemname_umbrella"));
        Assert.Equal("specialty", Advisor.CargoFamily("ba:itemname_cheapgift"));
        Assert.Equal("food", Advisor.CargoFamily("ba:itemname_sodacan"));
    }

    [Fact]
    public void Wholesaler_a_signed_store_stays_put_and_skips_what_cannot_be_contracted()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var again = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: true, api);
        var closed = Wholesaler.Sign(
            rent,
            Starter.Choose(Starter.StageOne(), alreadyOpen: true, api),
            Wholesaler.StageOne(),
            alreadySigned: false,
            api);
        var unrented = Wholesaler.Sign(
            new BuildingRent("ba:street_seventhavenue", 26, false, api.Call("rent")),
            layout,
            Wholesaler.StageOne(),
            alreadySigned: false,
            api);
        var blank = Wholesaler.Sign(
            rent,
            layout,
            new[]
            {
                new WholesalerOffer("ba:businesstype_giftshop", ""),
                new WholesalerOffer("", GiftWholesale),
                new WholesalerOffer("ba:businesstype_lawfirm", GiftWholesale),
                new WholesalerOffer("ba:businesstype_giftshop", GiftWholesale),
            },
            alreadySigned: false,
            api);
        var noCall = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api: null);
        var catalog = Assert.Single(Wholesaler.StageOne(), offer => offer.BusinessType == "ba:businesstype_giftshop");

        Assert.False(again.Signed);
        Assert.Equal("", again.Wholesale);
        Assert.Equal("", again.Call);
        Assert.False(closed.Signed);
        Assert.False(unrented.Signed);
        Assert.True(blank.Signed);
        Assert.Equal(GiftWholesale, blank.Wholesale);
        Assert.Equal(api.Call("wholesaler contract"), blank.Call);
        Assert.False(noCall.Signed);
        Assert.Equal(GiftWholesale, catalog.Wholesale);
    }

    [Theory]
    [InlineData("ba:itemname_storageshelf", true, false, false)]
    [InlineData("ba:itemname_storagerack", true, false, false)]
    [InlineData("ba:itemname_cashregister", false, false, true)]
    [InlineData("ba:itemname_productpanel", false, true, false)]
    [InlineData("ba:itemname_displayfridge", false, true, false)]
    [InlineData("ba:itemname_giftdisplay", false, true, false)]
    [InlineData("ba:itemname_salescounter", false, true, false)]
    [InlineData("ba:itemname_clothingrack", false, true, false)]
    [InlineData("ba:itemname_watercooler", false, false, false)]
    [InlineData("", false, false, false)]
    [InlineData(null, false, false, false)]
    public void Fixture_substring_fallback_table_is_locked(
        string? fixture,
        bool expectedStorage,
        bool expectedSelling,
        bool expectedPos)
    {
        Assert.Equal(expectedStorage, Wholesaler.IsStorageFixture(fixture));
        Assert.Equal(expectedSelling, Wholesaler.IsSellingFixture(fixture));
        Assert.Equal(expectedPos, Wholesaler.IsPointOfSaleFixture(fixture));
    }

    [Fact]
    public void ItemType_flags_override_fixture_name_substring_matching()
    {
        Assert.True(Wholesaler.IsStorageFixture("ba:itemname_custom_bin", isStorageFlag: true));
        Assert.False(Wholesaler.IsStorageFixture("ba:itemname_storageshelf", isStorageFlag: false));

        Assert.True(Wholesaler.IsPointOfSaleFixture("ba:itemname_kiosk", isPointOfSaleFlag: true));
        Assert.False(Wholesaler.IsPointOfSaleFixture("ba:itemname_cashregister", isPointOfSaleFlag: false));

        Assert.False(Wholesaler.IsSellingFixture(
            "ba:itemname_decor_counter",
            isStorageFlag: false,
            isShowcaseFlag: false,
            isPointOfSaleFlag: false));
        Assert.True(Wholesaler.IsSellingFixture(
            "ba:itemname_glass_case",
            isStorageFlag: false,
            isShowcaseFlag: true,
            isPointOfSaleFlag: false));
        Assert.False(Wholesaler.IsSellingFixture(
            "ba:itemname_pos_showcase",
            isStorageFlag: false,
            isShowcaseFlag: true,
            isPointOfSaleFlag: true));
    }

    [Fact]
    public void Chain_fixture_classification_feeds_FixtureCapacity_and_Cover()
    {
        // Chain: Wholesaler.IsStorageFixture/IsSellingFixture -> Wholesaler.FixtureCapacity -> Wholesaler.Cover
        Assert.True(Wholesaler.IsSellingFixture("ba:itemname_giftdisplay"));
        Assert.True(Wholesaler.IsStorageFixture("ba:itemname_storageshelf"));
        Assert.True(Wholesaler.IsPointOfSaleFixture("ba:itemname_cashregister"));

        var shelves = new[]
        {
            new ShelfFixture("ba:itemname_giftdisplay", "ba:itemname_cheapgift", 100),
            new ShelfFixture("ba:itemname_storageshelf", "ba:itemname_cheapgift", 200),
        };
        var sellingOnly = Wholesaler.FixtureCapacity("ba:itemname_cheapgift", shelves, sellingOnly: true);
        var allFixtures = Wholesaler.FixtureCapacity("ba:itemname_cheapgift", shelves, sellingOnly: false);

        Assert.Equal(100, sellingOnly);
        Assert.Equal(300, allFixtures);

        var plan = Wholesaler.Cover(
            "ba:itemname_cheapgift",
            currentDay: 2,
            nextDeliveryDay: 4,
            days: new[] { new CoverSale(1, 50, true) },
            onHand: 10,
            fixtureCap: sellingOnly);

        Assert.Equal(100, plan.FixtureCap);
        Assert.True(plan.Need > 0);
    }

    [Fact]
    public void Wholesaler_ContractDeliveryFee_returns_positive_settings_fee_and_clamps_missing_or_negative_to_zero()
    {
        Assert.Equal(400f, Wholesaler.ContractDeliveryFee(400f));
        Assert.Equal(250.5f, Wholesaler.ContractDeliveryFee(250.5f));
        Assert.Equal(0f, Wholesaler.ContractDeliveryFee(0f));
        Assert.Equal(0f, Wholesaler.ContractDeliveryFee(-50f));
        Assert.Equal(0f, Wholesaler.ContractDeliveryFee(null));
    }

    [Fact]
    public void GameIds_EventNewDeliveryContract_matches_vanilla_event_id()
    {
        Assert.Equal("ba:gameevent_newdeliverycontract", GameIds.EventNewDeliveryContract);
    }

    [Fact]
    public void Chain_rent_starter_and_wholesaler_sign_flow_into_contract_delivery_fee_and_event()
    {
        // Chain: Rent.Choose -> Starter.Choose -> Wholesaler.Sign -> Wholesaler.RescheduleDay -> Wholesaler.ContractDeliveryFee -> GameIds.EventNewDeliveryContract
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 22, 50m) },
            cash: 15000m,
            anyRented: false,
            api);
        var layout = Starter.Choose(
            new[] { new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 40m) },
            alreadyOpen: false,
            api);
        var sign = Wholesaler.Sign(
            rent,
            layout,
            new[] { new WholesalerOffer(BusinessTypes.GiftShop, "ba:street_firstavenue 10") },
            alreadySigned: false,
            api);

        Assert.True(sign.Signed);
        Assert.Equal(2, Wholesaler.RescheduleDay(1));
        Assert.Equal(400f, Wholesaler.ContractDeliveryFee(400f));
        Assert.Equal("ba:gameevent_newdeliverycontract", GameIds.EventNewDeliveryContract);
    }
}
