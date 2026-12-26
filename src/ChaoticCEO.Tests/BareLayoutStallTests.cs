using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class BareLayoutStallTests
{
    [Fact]
    public void Empty_pick_names_the_branch()
    {
        var live = GameApi.Live();
        var catalog = Starter.Catalog();
        Assert.Equal("", Starter.EmptyBranch(catalog, alreadyOpen: false, live));

        Assert.Equal(
            "clone-empty",
            Starter.EmptyBranch(catalog, alreadyOpen: false, api: null));
        Assert.Equal(
            "already-open",
            Starter.EmptyBranch(catalog, alreadyOpen: true, live));

        var rejected = new[]
        {
            new StarterOffer("ba:businesstype_lawfirm", "LawOffice", 100m),
        };
        var pick = Starter.Choose(rejected, alreadyOpen: false, live);
        Assert.True(Starter.Hold(pick));
        Assert.Equal("no-offer", Starter.EmptyBranch(rejected, alreadyOpen: false, live));
        Assert.Equal(
            "",
            Starter.EmptyBranch(catalog, alreadyOpen: false, api: null, BusinessTypes.Gym));
    }

    [Fact]
    public void No_pick_line_records_the_building_the_type_and_the_offer_count()
    {
        var line = Starter.NoPickLine(
            116,
            "ba:street_ninthavenue",
            13,
            "ba:buildingtype_retail",
            "",
            0,
            "no-offer");

        Assert.Contains("where=fitout", line);
        Assert.Contains("slug=no-pick", line);
        Assert.Contains("street=ba:street_ninthavenue", line);
        Assert.Contains("number=13", line);
        Assert.Contains("building=ba:buildingtype_retail", line);
        Assert.Contains("type=", line);
        Assert.Contains("offers=0", line);
        Assert.Contains("branch=no-offer", line);
    }

    [Fact]
    public void Bare_lease_gate_is_layout_and_does_not_pause()
    {
        var health = StoreHealth.Assess(BareFacts(""));
        Assert.True(health.Untyped);
        Assert.True(health.Open);
        Assert.False(health.Stocked);
        Assert.False(health.Staffed);
        Assert.False(health.Selling);
        Assert.Equal("layout", Stall.FailedGate(health));
        Assert.Contains("gate=layout", StoreHealth.Line(health));
        Assert.False(StoreHeal.Decide(health).Chosen);

        var stall = Stall.Decide(health, Stall.StuckDays, Array.Empty<string>());
        Assert.False(stall.Chosen);
        Assert.False(stall.Pause);

        var emptyToken = StoreHealth.Assess(BareFacts(BusinessTypes.Empty));
        Assert.True(emptyToken.Untyped);
        Assert.Equal("layout", Stall.FailedGate(emptyToken));
    }

    [Fact]
    public void Restaff_label_says_the_hire_was_not_attempted()
    {
        var line = Stall.RemedyLine(119, "ba:street_ninthavenue 13", "g3", "restaff");
        Assert.Contains("action=restaff", line);
        Assert.Contains("attempted=false", line);
    }

    [Fact]
    public void Chain_rent_bare_no_pick_layout_gate_no_stuck_pause()
    {
        // Chain: rent bare → no-pick → gate is layout → no stuck pause
        var lot = new BareLeaseFact(true, "", "ba:street_ninthavenue", 13);
        Assert.True(BareLease.IsBare(lot));

        var api = GameApi.Live();
        var offers = Array.Empty<StarterOffer>();
        var pick = Starter.Choose(offers, alreadyOpen: false, api, lot.BusinessType);
        Assert.True(Starter.Hold(pick));
        var branch = Starter.EmptyBranch(offers, alreadyOpen: false, api, lot.BusinessType);
        Assert.Equal("no-offer", branch);

        var logged = Starter.NoPickLine(116, lot.Street, lot.Number, "ba:buildingtype_retail", lot.BusinessType, offers.Length, branch);
        Assert.Contains("slug=no-pick", logged);
        Assert.Contains("branch=no-offer", logged);
        Assert.Contains("offers=0", logged);

        var health = StoreHealth.Assess(BareFacts(lot.BusinessType, lot.Street + " " + lot.Number));
        Assert.Equal("layout", Stall.FailedGate(health));
        Assert.False(StoreHeal.Decide(health).Chosen);

        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-bare-layout-" + Guid.NewGuid().ToString("N")));
        try
        {
            Stall.Clear();
            for (var day = 117; day <= 122; day++)
            {
                var tracked = Stall.Track(dir.FullName, health, day);
                Assert.False(tracked.Pause);
                Assert.False(tracked.Chosen);
            }

            var path = LoadLog.CeoLogPath(dir.FullName);
            var text = File.Exists(path) ? LoadLog.ReadAllText(path) : "";
            Assert.DoesNotContain("autopilot.paused", text);
            Assert.DoesNotContain("gate=g3", text);
            Assert.DoesNotContain("action=restaff", text);
        }
        finally
        {
            Stall.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_clone_empty_no_pick_stays_on_layout()
    {
        // Missing chain: rent bare → clone call empty → no-pick → layout gate → no stuck pause
        var lot = new BareLeaseFact(true, BusinessTypes.Empty, "ba:street_ninthavenue", 13);
        Assert.True(BareLease.IsBare(lot));

        var offers = Starter.Catalog();
        var pick = Starter.Choose(offers, alreadyOpen: false, api: null, "");
        Assert.True(Starter.Hold(pick));
        var branch = Starter.EmptyBranch(offers, alreadyOpen: false, api: null, "");
        Assert.Equal("clone-empty", branch);

        var logged = Starter.NoPickLine(116, lot.Street, lot.Number, "", "", offers.Count, branch);
        Assert.Contains("branch=clone-empty", logged);
        Assert.Contains("offers=" + offers.Count.ToString(), logged);

        var health = StoreHealth.Assess(BareFacts(lot.BusinessType, lot.Street + " " + lot.Number));
        Assert.Equal("layout", Stall.FailedGate(health));
        var tracked = Stall.Decide(health, Stall.StuckDays + StoreHealthGate.ProfitProofDays, new[] { "restaff" });
        Assert.False(tracked.Pause);
        Assert.DoesNotContain("gate=g3", Stall.PauseLine(health.Place, "layout"));
    }

    private static StoreFacts BareFacts(string businessType, string place = "ba:street_ninthavenue 13")
    {
        return new StoreFacts(
            place,
            temporarilyClosed: false,
            neededItems: Array.Empty<string>(),
            cargoOnHand: new Dictionary<string, int>(),
            registerStaffed: false,
            cleanerStaffed: false,
            staffSatisfaction: 0f,
            scheduledOpen: false,
            dailyCustomers: 0,
            dailyRevenue: 0m,
            recentOpenDayProfits: Array.Empty<decimal>(),
            businessType: businessType,
            bare: true);
    }
}
