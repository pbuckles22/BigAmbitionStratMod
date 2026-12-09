using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class SceneEnterTests
{
    [Fact]
    public void SceneEnter_holds_until_inside_and_transition_settled()
    {
        Assert.False(StarterBridge.InsideReady(
            isInsideBuilding: false,
            insideRent: true,
            loadFlag: false,
            screenUp: false));
        Assert.False(StarterBridge.InsideReady(
            isInsideBuilding: true,
            insideRent: false,
            loadFlag: false,
            screenUp: false));
        Assert.False(StarterBridge.InsideReady(
            isInsideBuilding: true,
            insideRent: true,
            loadFlag: true,
            screenUp: false));
        Assert.False(StarterBridge.InsideReady(
            isInsideBuilding: true,
            insideRent: true,
            loadFlag: false,
            screenUp: true));
        Assert.True(StarterBridge.InsideReady(
            isInsideBuilding: true,
            insideRent: true,
            loadFlag: false,
            screenUp: false));

        Assert.Equal(
            "hold",
            SceneEnter.Pulse(insideReady: false, typed: true, hasItems: false, attempted: false));
        Assert.Equal(
            "hold",
            SceneEnter.Pulse(
                insideReady: StarterBridge.InsideReady(true, true, loadFlag: true, screenUp: false),
                typed: true,
                hasItems: false,
                attempted: false));
        Assert.Equal(
            "load",
            SceneEnter.Pulse(insideReady: true, typed: true, hasItems: false, attempted: false));
        Assert.False(SceneEnter.MayLoad("hold"));
        Assert.True(SceneEnter.MayLoad("load"));
        Assert.Equal(
            "transition",
            StarterBridge.HoldSlug(
                isInsideBuilding: true,
                insideRent: true,
                loadFlag: false,
                screenUp: true));
        Assert.Equal(
            "not-inside",
            StarterBridge.HoldSlug(
                isInsideBuilding: false,
                insideRent: true,
                loadFlag: false,
                screenUp: false));
        Assert.Equal(
            "",
            StarterBridge.HoldSlug(
                isInsideBuilding: true,
                insideRent: true,
                loadFlag: false,
                screenUp: false));
    }

    [Fact]
    public void SceneEnter_landed_needs_type_and_items_and_never_swaps_registration()
    {
        Assert.True(StarterBridge.Landed(typeLanded: true, hasItems: true));
        Assert.False(StarterBridge.Landed(typeLanded: true, hasItems: false));
        Assert.False(StarterBridge.Landed(typeLanded: false, hasItems: true));
        Assert.False(StarterBridge.AllowRegistrationSwap);
    }

    [Fact]
    public void Chain_enter_InsideReady_scene_load()
    {
        // Chain: enter → InsideReady → scene load
        var enteredBuilding = true;
        var rentMatches = true;
        var citySettled = TimeAdvance.CityReady(loadFlag: false, screenUp: false);
        var insideReady = StarterBridge.InsideReady(
            enteredBuilding,
            rentMatches,
            loadFlag: false,
            screenUp: false);
        Assert.True(citySettled);
        Assert.True(insideReady);

        var pulse = SceneEnter.Pulse(
            insideReady,
            typed: true,
            hasItems: false,
            attempted: false);
        Assert.Equal("load", pulse);
        Assert.True(SceneEnter.MayLoad(pulse));
        Assert.False(StarterBridge.Landed(typeLanded: true, hasItems: false));
        Assert.True(StarterBridge.Landed(typeLanded: true, hasItems: true));
    }

    [Fact]
    public void Chain_enter_mid_fade_holds_scene_load()
    {
        // Chain: enter → InsideReady (false mid-fade) → hold (no scene load)
        var insideReady = StarterBridge.InsideReady(
            isInsideBuilding: true,
            insideRent: true,
            loadFlag: false,
            screenUp: true);
        Assert.False(insideReady);
        var pulse = SceneEnter.Pulse(
            insideReady,
            typed: true,
            hasItems: false,
            attempted: false);
        Assert.Equal("hold", pulse);
        Assert.False(SceneEnter.MayLoad(pulse));
    }

    [Fact]
    public void SceneEnter_done_needs_layout_furniture_not_debris()
    {
        // Harvest: 1.21.14.3 — empty Starter Gift shell, shelf.room from a thin footprint,
        // SceneEnter pulse=done, LoadBusinessLayoutSet never ran (black outside, no POS).
        Assert.False(StoreOps.IsLayoutFurniture(null));
        Assert.False(StoreOps.IsLayoutFurniture(""));
        Assert.False(StoreOps.IsLayoutFurniture("ba:itemname_door"));
        Assert.False(StoreOps.IsLayoutFurniture("ba:itemname_wallpanel"));
        Assert.True(StoreOps.IsLayoutFurniture("ba:itemname_cleaningstation"));
        Assert.True(StoreOps.IsLayoutFurniture("ba:itemname_cashregister"));
        Assert.True(StoreOps.IsLayoutFurniture("ba:itemname_shoppingbasketstack"));
        Assert.True(StoreOps.IsLayoutFurniture("ba:itemname_productpanel"));

        Assert.Equal(
            "load",
            SceneEnter.Pulse(insideReady: true, typed: true, hasItems: false, attempted: false));
        Assert.Equal(
            "done",
            SceneEnter.Pulse(insideReady: true, typed: true, hasItems: true, attempted: false));
    }

    [Fact]
    public void SceneEnter_watch_retries_load_after_clear()
    {
        var watch = new SceneEnterWatch();
        Assert.Equal("load", watch.Next(insideReady: true, typed: true, hasItems: false));
        Assert.Equal("idle", watch.Next(insideReady: true, typed: true, hasItems: false));
        watch.Clear();
        Assert.Equal("load", watch.Next(insideReady: true, typed: true, hasItems: false));
    }

    [Fact]
    public void SceneSettle_does_not_treat_layout_stamped_as_loaded()
    {
        Assert.False(SceneSettle.LayoutLoadedLine(
            "layout.stamped version=" + LoadLog.Version
                + " day=1 street=ba:street_seventhavenue number=15"
                + " type=ba:businesstype_giftshop layout=GiftShopWholesalers open=8-16"
                + " call=BuildingRegistration.Stamp"));
        Assert.True(SceneSettle.LayoutLoadedLine(
            "layout.loaded version=" + LoadLog.Version
                + " day=1 street=ba:street_seventhavenue number=15"
                + " type=ba:businesstype_giftshop layout=GiftShopWholesalers open=8-16"
                + " call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet"));
    }
}
