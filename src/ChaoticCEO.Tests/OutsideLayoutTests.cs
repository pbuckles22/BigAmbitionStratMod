using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class OutsideLayoutTests
{
    [Fact]
    public void Remote_layout_inserts_when_the_store_has_no_furniture_outside()
    {
        Assert.Equal("insert", RemoteLayout.Decide(hasItems: false, typed: true));
        Assert.Equal("done", RemoteLayout.Decide(hasItems: true, typed: true));
        Assert.Equal("hold", RemoteLayout.Decide(hasItems: false, typed: false));
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            RemoteLayout.InsertCall);
        Assert.NotEqual(RemoteLayout.InsertCall, GameApi.Live().Call("clone"));
    }

    [Fact]
    public void Outside_spawn_leaves_once_when_the_city_is_ready()
    {
        Assert.True(OutsideSpawn.ShouldExit(inside: true, loadFlag: false, screenUp: false, already: false));
        Assert.False(OutsideSpawn.ShouldExit(inside: false, loadFlag: false, screenUp: false, already: false));
        Assert.False(OutsideSpawn.ShouldExit(inside: true, loadFlag: true, screenUp: false, already: false));
        Assert.False(OutsideSpawn.ShouldExit(inside: true, loadFlag: false, screenUp: true, already: false));
        Assert.False(OutsideSpawn.ShouldExit(inside: true, loadFlag: false, screenUp: false, already: true));
    }

    [Fact]
    public void Chain_rent_gym_catalog_inserts_the_layout_outside()
    {
        // Chain: rent → gym catalog → insert outside
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-outside-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rented = Rent.Record(dir.FullName, rent, 1);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var action = RemoteLayout.Decide(hasItems: false, typed: pick.Loaded);
            var loaded = Starter.Record(dir.FullName, pick, rent, 1, hasItems: true, call: RemoteLayout.InsertCall);
            var leave = OutsideSpawn.ShouldExit(inside: true, loadFlag: false, screenUp: false, already: false);

            Assert.Contains("building.rented ", rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("insert", action);
            Assert.True(leave);
            Assert.Contains("layout.loaded ", loaded);
            Assert.Contains("call=" + RemoteLayout.InsertCall, loaded);
            Assert.Contains("open=6-22", loaded);
            Assert.DoesNotContain("LoadBusinessLayoutSet", loaded);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Remote_layout_holds_a_blank_type_and_stops_once_furniture_exists()
    {
        Assert.Equal("hold", RemoteLayout.Decide(hasItems: false, typed: false));
        Assert.Equal("done", RemoteLayout.Decide(hasItems: true, typed: false));
    }

    [Fact]
    public void Chain_rent_gift_catalog_inserts_outside_too()
    {
        // Chain: rent → gift catalog → insert outside
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 26, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var action = RemoteLayout.Decide(hasItems: false, typed: pick.Loaded);

        Assert.True(rent.Rented);
        Assert.Equal("ba:businesstype_giftshop", pick.BusinessType);
        Assert.Equal("insert", action);
        Assert.False(OutsideSpawn.ShouldExit(inside: false, loadFlag: false, screenUp: false, already: false));
    }
}
