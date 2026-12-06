using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class SceneSettleTests
{
    [Fact]
    public void SceneSettle_yields_same_tick_after_scene_load_so_ops_and_restaff_wait_a_frame()
    {
        Assert.True(SceneSettle.YieldAfterLoad(true));
        Assert.False(SceneSettle.YieldAfterLoad(false));
        Assert.True(SceneSettle.LayoutLoadedLine(
            "layout.loaded version=" + LoadLog.Version
                + " day=1 street=ba:street_a number=15 type=ba:businesstype_giftshop"
                + " layout=GiftShopWholesalers open=true"
                + " call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet"));
        Assert.False(SceneSettle.LayoutLoadedLine("layout.missed version=" + LoadLog.Version + " day=1"));
        Assert.False(SceneSettle.LayoutLoadedLine(
            "block.named version=" + LoadLog.Version + " day=1 where=layout slug=waiting"));
        Assert.False(SceneSettle.LayoutLoadedLine(null));
        Assert.False(SceneSettle.LayoutLoadedLine(""));
    }

    [Fact]
    public void TryCleaner_retries_ops_station_not_initialized_frame0()
    {
        // Harvest: 1.21.2.4 TryCleaner used Cashier.Retry, which does not include
        // ops-station-not-initialized-frame0 → cleaner.missed + ghost staff.
        Assert.False(Cashier.Retry("ops-station-not-initialized-frame0"));
        Assert.True(Cleaner.Retry("ops-station-not-initialized-frame0"));
        Assert.True(Cleaner.Retry("notstarted"));
        Assert.True(Cleaner.Retry("nostation"));
        Assert.False(Cleaner.Retry("exception"));
        Assert.False(Cleaner.Retry(null));
    }

    [Fact]
    public void Cashier_station_ready_needs_item_context_and_started()
    {
        Assert.True(Cashier.StationReady(hasItemInstance: true, hasBuildingContext: true, started: true));
        Assert.False(Cashier.StationReady(hasItemInstance: false, hasBuildingContext: true, started: true));
        Assert.False(Cashier.StationReady(hasItemInstance: true, hasBuildingContext: false, started: true));
        Assert.False(Cashier.StationReady(hasItemInstance: true, hasBuildingContext: true, started: false));
    }

    [Fact]
    public void Restaff_waits_for_items_and_prior_staff_step()
    {
        Assert.True(SceneSettle.RestaffReady(hasItems: true, priorStaffStep: true));
        Assert.False(SceneSettle.RestaffReady(hasItems: false, priorStaffStep: true));
        Assert.False(SceneSettle.RestaffReady(hasItems: true, priorStaffStep: false));
        Assert.False(SceneSettle.RestaffReady(hasItems: false, priorStaffStep: false));
    }

    [Fact]
    public void Chain_layout_loaded_settle_defers_ops_and_restaff()
    {
        // Chain: layout.loaded → SceneSettle yield → ops/restaff deferred
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-settle-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var rent = new BuildingRent("ba:street_a", 15, true, GameApi.Live().Call("clone"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live());
            var loaded = Starter.Record(dir.FullName, pick, rent, 1);

            Assert.True(SceneSettle.LayoutLoadedLine(loaded));
            Assert.True(SceneSettle.YieldAfterLoad(SceneSettle.LayoutLoadedLine(loaded)));
            Assert.False(SceneSettle.RestaffReady(hasItems: false, priorStaffStep: true));
            Assert.True(Cleaner.Retry("ops-station-not-initialized-frame0"));
            Assert.False(Cashier.StationReady(false, true, true));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
