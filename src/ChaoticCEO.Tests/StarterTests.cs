using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class StarterTests
{
    [Fact]
    public void Starter_names_the_business_type_and_the_load_call()
    {
        var api = GameApi.Live();
        var chosen = Starter.Choose(
            new[]
            {
                new StarterOffer("ba:businesstype_florist", "FloristWholesalers", 25m),
                new StarterOffer("ba:businesstype_giftshop", "GiftShopWholesalers", 40m),
                new StarterOffer("ba:businesstype_fastfoodrestaurant", "FastFoodKabob", 30m),
            },
            alreadyOpen: false,
            api);

        Assert.True(chosen.Loaded);
        Assert.Equal("ba:businesstype_giftshop", chosen.BusinessType);
        Assert.Equal("GiftShopWholesalers", chosen.Layout);
        Assert.Equal("Gift Shop", chosen.Name);
        Assert.Equal(8, chosen.OpenFrom);
        Assert.Equal(16, chosen.OpenTo);
        Assert.Equal("BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet", chosen.Call);
        Assert.Equal(chosen.Call, api.Call("clone"));
        var catalog = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        Assert.Equal("ba:businesstype_giftshop", catalog.BusinessType);
        Assert.Equal("GiftShopWholesalers", catalog.Layout);
        Assert.Equal(chosen.Call, catalog.Call);
    }

    [Fact]
    public void Starter_a_tie_keeps_the_later_type_and_skips_a_store_that_is_already_open()
    {
        var api = GameApi.Live();
        var tie = Starter.Choose(
            new[]
            {
                new StarterOffer("ba:businesstype_giftshop", "GiftShopWholesalers", 40m),
                new StarterOffer("ba:businesstype_fastfoodrestaurant", "FastFoodKabob", 40m),
            },
            alreadyOpen: false,
            api);
        var open = Starter.Choose(
            new[] { new StarterOffer("ba:businesstype_giftshop", "GiftShopWholesalers", 40m) },
            alreadyOpen: true,
            api);
        var blank = Starter.Choose(
            new[]
            {
                new StarterOffer("", "GiftShopWholesalers", 90m),
                new StarterOffer("ba:businesstype_giftshop", "", 90m),
                new StarterOffer("ba:businesstype_lawfirm", "LawOffice", 100m),
                new StarterOffer("ba:businesstype_florist", "FloristWholesalers", -1m),
                new StarterOffer("ba:businesstype_florist", "FloristWholesalers", 25m),
            },
            alreadyOpen: false,
            api);
        var noCall = Starter.Choose(
            new[] { new StarterOffer("ba:businesstype_giftshop", "GiftShopWholesalers", 40m) },
            alreadyOpen: false,
            api: null);

        Assert.Equal("ba:businesstype_fastfoodrestaurant", tie.BusinessType);
        Assert.Equal("FastFoodKabob", tie.Layout);
        Assert.Equal("Fast Food", tie.Name);
        Assert.Equal(8, tie.OpenFrom);
        Assert.Equal(16, tie.OpenTo);
        Assert.Equal(api.Call("clone"), tie.Call);
        Assert.False(open.Loaded);
        Assert.Equal("", open.BusinessType);
        Assert.Equal("", open.Layout);
        Assert.Equal("", open.Call);
        Assert.Equal(0, open.OpenFrom);
        Assert.Equal(0, open.OpenTo);
        Assert.Equal("ba:businesstype_florist", blank.BusinessType);
        Assert.Equal("FloristWholesalers", blank.Layout);
        Assert.False(noCall.Loaded);
        Assert.Equal("", noCall.Call);
    }

    [Fact]
    public void A_blank_layout_waits_and_the_gift_shop_still_loads()
    {
        var api = GameApi.Live();
        var save = new object();
        var watch = new StarterWatch();
        var waiting = Starter.Choose(new StarterOffer[0], alreadyOpen: false, api);
        var nightclub = Starter.Choose(
            Starter.StageOne(),
            alreadyOpen: false,
            api,
            "ba:businesstype_nightclub");
        var gift = Starter.Choose(
            Starter.StageOne(),
            alreadyOpen: false,
            api,
            "ba:businesstype_giftshop");

        var refused = new StarterWatch();

        Assert.True(watch.Due(save));
        Assert.True(Starter.Hold(waiting));
        Assert.False(waiting.Loaded);
        Assert.Equal("", waiting.BusinessType);
        Assert.False(Starter.Settle(watch, save, waiting));
        Assert.True(watch.Due(save));
        Assert.False(Starter.Hold(nightclub));
        Assert.False(nightclub.Loaded);
        Assert.Equal("ba:businesstype_nightclub", nightclub.BusinessType);
        Assert.Equal("", nightclub.Layout);
        Assert.True(Starter.Settle(refused, save, nightclub));
        Assert.False(refused.Due(save));
        Assert.False(Starter.Hold(gift));
        Assert.True(gift.Loaded);
        Assert.Equal("GiftShopWholesalers", gift.Layout);
        Assert.True(Starter.Settle(watch, save, gift));
        Assert.False(watch.Due(save));
    }

    [Fact]
    public void Stage_one_opens_a_gym_unstaffed_twenty_four_seven_and_signs_no_contract()
    {
        var api = GameApi.Live();
        var chosen = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(
            new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent")),
            chosen,
            Wholesaler.StageOne(),
            alreadySigned: false,
            api);

        Assert.True(chosen.Loaded);
        Assert.Equal("ba:businesstype_gym", chosen.BusinessType);
        Assert.Equal("GymWholesalers", chosen.Layout);
        Assert.Equal("Gym", chosen.Name);
        Assert.Equal(0, chosen.OpenFrom);
        Assert.Equal(24, chosen.OpenTo);
        Assert.False(Modes.SignsContract(chosen.BusinessType));
        Assert.False(signed.Signed);
        Assert.Equal("", Wholesaler.ContractType(chosen.BusinessType, "ba:businesstype_giftshop"));
        Assert.True(Open.StageOneType(chosen.BusinessType));
        var opened = Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m);
        Assert.Equal(chosen.BusinessType, opened.Type);
        var gift = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api, "ba:businesstype_giftshop");
        Assert.Equal("ba:businesstype_giftshop", gift.BusinessType);
        Assert.Equal("GiftShopWholesalers", gift.Layout);
        Assert.Equal(8, gift.OpenFrom);
        Assert.Equal(16, gift.OpenTo);
    }

    [Fact]
    public void An_empty_lot_loads_the_gift_shop_starter()
    {
        var chosen = Starter.Choose(
            Starter.StageOne(),
            alreadyOpen: false,
            GameApi.Live(),
            "ba:businesstype_empty");

        Assert.True(chosen.Loaded);
        Assert.Equal("ba:businesstype_giftshop", chosen.BusinessType);
        Assert.Equal("GiftShopWholesalers", chosen.Layout);
        Assert.False(Starter.Hold(chosen));
    }

    [Fact]
    public void Starter_outside_stamp_logs_layout_stamped_not_layout_loaded()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-starter-stamp-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            var stamped = Starter.Stamp(dir.FullName, pick, rent, 1);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.StartsWith("layout.stamped version=" + LoadLog.Version, stamped);
            Assert.Contains("street=ba:street_seventhavenue", stamped);
            Assert.Contains("number=15", stamped);
            Assert.Contains("type=ba:businesstype_giftshop", stamped);
            Assert.Contains("layout=GiftShopWholesalers", stamped);
            Assert.Contains("open=8-16", stamped);
            Assert.Contains("call=BuildingRegistration.Stamp", stamped);
            Assert.DoesNotContain("layout.loaded", text);
            Assert.DoesNotContain("LoadBusinessLayoutSet", stamped);
            Assert.Equal("", Starter.Record(dir.FullName, pick, rent, 1, hasItems: false));
            Assert.DoesNotContain("layout.loaded", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Starter_layout_loaded_only_after_has_items()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-starter-loaded-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            Assert.Equal("", Starter.Record(dir.FullName, pick, rent, 1, hasItems: false));
            Assert.False(File.Exists(LoadLog.CeoLogPath(dir.FullName)));

            var loaded = Starter.Record(dir.FullName, pick, rent, 1, hasItems: true);
            Assert.StartsWith("layout.loaded version=" + LoadLog.Version, loaded);
            Assert.Contains("call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet", loaded);
            Assert.Contains(loaded, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));

            var districted = Starter.Record(
                dir.FullName,
                pick,
                rent,
                2,
                hasItems: true,
                neighborhood: "ba:neighborhood_garmentdistrict");
            Assert.Contains("neighborhood=ba:neighborhood_garmentdistrict", districted);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_remote_stamp_stamped_ledger_scene_load()
    {
        // Chain: remote stamp → stamped ledger → scene load
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-stamp-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rent, 1);

            Assert.Contains("building.rented ", rentLine);
            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Contains("call=BuildingRegistration.Stamp", stamped);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out var street, out var number, out var skipped));
            Assert.Equal(rent.Street, street);
            Assert.Equal(rent.Number, number);
            Assert.False(skipped);

            var pulse = SceneEnter.Pulse(
                insideReady: true,
                typed: true,
                hasItems: false,
                attempted: false);
            Assert.Equal("load", pulse);
            Assert.True(SceneEnter.MayLoad(pulse));

            var loaded = Starter.Record(dir.FullName, pick, rent, 1, hasItems: true);
            Assert.StartsWith("layout.loaded ", loaded);
            Assert.Contains("call=" + pick.Call, loaded);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out street, out number, out skipped));
            Assert.Equal(rent.Street, street);
            Assert.Equal(rent.Number, number);
            Assert.False(skipped);
            Assert.DoesNotContain("layout.loaded", stamped);
            Assert.Contains(stamped, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
            Assert.Contains(loaded, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_stage_one_gym_stamp_ops_then_skip_without_a_contract()
    {
        // Chain: rent → stage-one gym → stamp → ops → no contract → skip
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-gym-opener-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rent, 1);
            var fixtures = StoreFixtures.FromNames(new[]
            {
                "ba:itemname_cleaningstation",
                "ba:itemname_uniformlocker",
                "ba:itemname_fitnessplanningboard",
                "ba:itemname_publicshower",
                "ba:itemname_gymlockers",
            });
            var assigned = StoreOps.Assign(pick, StoreOps.Opening(), fixtures, api);
            var opsLine = StoreOps.Record(dir.FullName, assigned, rent, 1);
            var signed = Wholesaler.Sign(rent, pick, Wholesaler.StageOne(), alreadySigned: false, api);
            var needsContract = TimeAdvance.NeedsContract(pick.BusinessType);
            var opened = TimeAdvance.StarterOpeningDone(
                layout: stamped.StartsWith("layout.stamped ", StringComparison.Ordinal),
                ops: opsLine.StartsWith("ops.assigned ", StringComparison.Ordinal),
                contract: signed.Signed,
                needsContract: needsContract);

            Assert.Contains("building.rented ", rentLine);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("GymWholesalers", pick.Layout);
            Assert.Contains("open=0-24", stamped);
            Assert.Contains("type=ba:businesstype_gym", stamped);
            Assert.Equal("Cleaner", assigned.Cleaner);
            Assert.Equal("", assigned.Guard);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.False(signed.Signed);
            Assert.False(needsContract);
            Assert.Equal("", TimeAdvance.OpeningHoldReason(true, true, signed.Signed, needsContract));
            Assert.True(opened);
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
            Assert.True(Modes.Standard(pick.BusinessType, liveDistrictMarket: 25.68m).Chosen);
            Assert.Equal("ba:itemname_gymcovercharge", Modes.Standard(pick.BusinessType, liveDistrictMarket: 25.68m).Item);
            Assert.Equal(24.40m, Modes.Standard(pick.BusinessType, liveDistrictMarket: 25.68m).Price);
            Assert.False(Modes.Standard(pick.BusinessType).Chosen);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Initials_strips_ba_and_neighborhood_prefix_case_insensitively()
    {
        Assert.Equal("GD", Starter.Initials("ba:neighborhood_garmentdistrict"));
        Assert.Equal("GD", Starter.Initials("BA:neighborhood_garmentdistrict"));
        Assert.Equal("HK", Starter.Initials("Ba:NEIGHBORHOOD_hellskitchen"));
        Assert.Equal("LM", Starter.Initials("BA:NEIGHBORHOOD_lowermanhattan"));
    }

    [Fact]
    public void Chain_mixed_case_ba_prefix_in_starter_name_and_course_gate_slug()
    {
        // Chain: starter business name (neighborhood initials) → bare rent → course gate slug
        var name = Starter.BusinessName(
            "ba:businesstype_giftshop",
            "BA:NEIGHBORHOOD_garmentdistrict",
            "ba:street_seventhavenue",
            15);
        Assert.Equal("Gift Shop 15 7th Avenue, Garment District", name);
        var hq = Starter.BusinessName(
            BusinessTypes.Headquarters,
            "BA:NEIGHBORHOOD_garmentdistrict",
            "ba:street_secondstreet",
            31);
        Assert.Equal("Headquarters 31 2nd Street, Garment District", hq);

        var priors = new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") };
        var pick = FitOut.Decide(
            priors,
            "ba:street_thirdstreet 51",
            FitOutProgress.Bare(),
            "BA:DIPLOMANAME_marketdemands");
        Assert.False(pick.Chosen);
        Assert.Equal("market-demands", pick.Gate);
    }
}
