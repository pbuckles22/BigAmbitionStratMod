using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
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
    public void SceneSettle_yields_same_tick_after_rent_so_layout_waits_a_frame()
    {
        // Harvest 18.2d: same-tick rent→layout races BuildingRegistration; yield one tick.
        Assert.True(SceneSettle.BuildingRentedLine(
            "building.rented version=" + LoadLog.Version
                + " day=1 street=ba:street_seventhavenue number=22"
                + " call=Buildings.BuildingCommands.Command_RentBuilding"));
        Assert.False(SceneSettle.BuildingRentedLine(
            "building.skipped version=" + LoadLog.Version + " day=1 reason=rented"));
        Assert.False(SceneSettle.BuildingRentedLine(
            "building.missed version=" + LoadLog.Version + " day=1 street=ba:street_a number=1"));
        Assert.False(SceneSettle.BuildingRentedLine(
            "layout.stamped version=" + LoadLog.Version + " day=1 street=ba:street_a number=1"));
        Assert.False(SceneSettle.BuildingRentedLine(null));
        Assert.False(SceneSettle.BuildingRentedLine(""));
        Assert.True(SceneSettle.YieldAfterRent(true));
        Assert.False(SceneSettle.YieldAfterRent(false));
        Assert.True(SceneSettle.YieldAfterRent(SceneSettle.BuildingRentedLine(
            "building.rented version=" + LoadLog.Version
                + " day=1 street=ba:street_seventhavenue number=22 call=x")));
        Assert.False(SceneSettle.YieldAfterRent(SceneSettle.BuildingRentedLine(
            "building.skipped version=" + LoadLog.Version + " day=1 reason=rented")));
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

    [Fact]
    public void Chain_rent_settle_tick_layout_then_skip_allowed()
    {
        // Chain: rent → settle tick → layout → SkipAllowed
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-rent-settle-" + Guid.NewGuid().ToString("N")));
        try
        {
            var rent = new BuildingRent(
                "ba:street_seventhavenue",
                22,
                true,
                GameApi.Live().Call("rent"));
            var rented = Rent.Record(dir.FullName, rent, 1);
            Assert.True(SceneSettle.BuildingRentedLine(rented));
            Assert.True(SceneSettle.YieldAfterRent(SceneSettle.BuildingRentedLine(rented)));
            Assert.True(CeoLedger.TryRent(out var street, out var number));
            Assert.Equal("ba:street_seventhavenue", street);
            Assert.Equal(22, number);
            Assert.False(CeoLedger.TryOpeningLayout(out _, out _, out _));
            Assert.False(TimeAdvance.SkipAllowed(
                day: 1,
                dayReady: true,
                openingDone: TimeAdvance.StarterOpeningDone(false, false, false),
                settled: false));
            Assert.Equal(
                "layout",
                TimeAdvance.Day1SkipHoldReason(layout: false, ops: false, contract: false, settleFrames: 0));

            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live());
            var loaded = Starter.Record(dir.FullName, pick, rent, 1);
            Assert.True(SceneSettle.LayoutLoadedLine(loaded));
            Assert.True(CeoLedger.TryOpeningLayout(out street, out number, out var layoutSkip));
            Assert.Equal("ba:street_seventhavenue", street);
            Assert.Equal(22, number);
            Assert.False(layoutSkip);

            CeoLedger.Ingest(
                "ops.assigned version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=22"
                    + " cleaner=Cleaner guard= uniforms=false cleanerCall=x guardCall= uniformsCall=");
            CeoLedger.Ingest(
                "contract.signed version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=22"
                    + " wholesale=ba:street_firststreet 37 call=z");
            var layout = CeoLedger.TryOpeningLayout(out _, out _, out layoutSkip) && !layoutSkip;
            var ops = CeoLedger.TryOps(out _, out _, out var opsSkip) && !opsSkip;
            var contract = CeoLedger.TryContract(out _, out _, out var contractSkip) && !contractSkip;
            Assert.False(CeoLedger.TryCashier(out _, out _, out _));
            var opened = TimeAdvance.StarterOpeningDone(layout, ops, contract);
            Assert.True(opened);
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_settle_gym_skip_allowed_without_contract()
    {
        // Chain: rent → settle tick → layout.loaded → ops → SkipAllowed (Gym, no contract)
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-rent-gym-" + Guid.NewGuid().ToString("N")));
        try
        {
            var rent = new BuildingRent("ba:street_firststreet", 10, true, GameApi.Live().Call("rent"));
            var rented = Rent.Record(dir.FullName, rent, 1);
            Assert.True(SceneSettle.YieldAfterRent(SceneSettle.BuildingRentedLine(rented)));
            Assert.False(CeoLedger.TryOpeningLayout(out _, out _, out _));

            var gym = "ba:businesstype_gym";
            Assert.False(TimeAdvance.NeedsContract(gym));
            CeoLedger.Ingest(
                "layout.loaded version=" + LoadLog.Version
                    + " day=1 street=ba:street_firststreet number=10 type=" + gym
                    + " layout=Gym open=8-16 call=LoadBusinessLayoutSet");
            CeoLedger.Ingest(
                "ops.assigned version=" + LoadLog.Version
                    + " day=1 street=ba:street_firststreet number=10"
                    + " cleaner=Cleaner guard= uniforms=false cleanerCall=x guardCall= uniformsCall=");
            var layout = CeoLedger.TryOpeningLayout(out _, out _, out var layoutSkip) && !layoutSkip;
            var ops = CeoLedger.TryOps(out _, out _, out var opsSkip) && !opsSkip;
            var signed = CeoLedger.TryContract(out _, out _, out var contractSkip) && !contractSkip;
            Assert.False(signed);
            var opened = TimeAdvance.StarterOpeningDone(layout, ops, signed, needsContract: false);
            Assert.True(opened);
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
