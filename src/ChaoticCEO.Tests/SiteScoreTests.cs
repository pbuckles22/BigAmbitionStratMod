using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class SiteScoreTests
{
    [Fact]
    public void SiteScore_names_stage_one_gym_cap_and_hard_max()
    {
        Assert.Equal(3, Where.Stage1GymCap);
        Assert.Equal(4, Where.Stage1GymHardMax);
        Assert.Equal(30, Where.LaterCapacityFloor);
        Assert.Equal(35m, Where.LaterTrafficFloor);
        Assert.Equal(2, Where.ContestedPeaceCap);
    }

    [Fact]
    public void SiteScore_fifteen_cap_same_street_stack_names_stack_when_thirty_cap_new_district_scores()
    {
        // Store #2. The 15-cap sits on the starter street and would win ClusterMin.
        // The 30-cap is a new district at traffic 35. Winner of the reject: stack.
        var owned = StarterOwned();
        var stack = StackLot();
        var thirty = ThirtyCapNewDistrict();

        Assert.Equal("stack", Where.LaterReject(stack, owned, BusinessTypes.Gym));
        Assert.Equal("", Where.LaterReject(thirty, owned, BusinessTypes.Gym));

        var pick = Where.ScoreLaterStore(
            new[] { stack, thirty },
            owned,
            cash: 40_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal(22, pick.Number);
        Assert.Equal("stack", pick.Rejected);
    }

    [Fact]
    public void SiteScore_third_trading_store_in_contested_district_names_peace()
    {
        var owned = StarterOwned();
        var third = new SiteCandidate(
            "ba:street_seventhavenue",
            18,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 20m,
            cost: 4_000m,
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: Where.ContestedPeaceCap,
            capacity: 30);

        Assert.Equal("peace", Where.LaterReject(third, owned, BusinessTypes.Gym));

        var pick = Where.ScoreLaterStore(
            new[] { third, ThirtyCapNewDistrict() },
            owned,
            cash: 40_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal("peace", pick.Rejected);
    }

    [Fact]
    public void SiteScore_same_type_duplicate_in_owned_district_names_duplicate()
    {
        var owned = StarterOwned();
        var duplicate = new SiteCandidate(
            "ba:street_eighthavenue",
            9,
            familyOnStreet: 0,
            traffic: 60m,
            dailyRent: 15m,
            cost: 3_000m,
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: 1,
            capacity: 30);

        Assert.Equal("duplicate", Where.LaterReject(duplicate, owned, BusinessTypes.Gym));

        var pick = Where.ScoreLaterStore(
            new[] { duplicate, ThirtyCapNewDistrict() },
            owned,
            cash: 40_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal("duplicate", pick.Rejected);
    }

    [Fact]
    public void SiteScore_peace_wins_when_a_lot_is_both_capped_and_a_same_street_stack()
    {
        // Two reject rules match. Hard-gate order names peace before stack.
        var owned = StarterOwned();
        var both = new SiteCandidate(
            "ba:street_thirdstreet",
            12,
            familyOnStreet: 1,
            traffic: 40m,
            dailyRent: 10m,
            cost: 2_000m,
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: Where.ContestedPeaceCap,
            capacity: 15);

        Assert.Equal("peace", Where.LaterReject(both, owned, BusinessTypes.Gym));
    }

    [Fact]
    public void SiteScore_prefers_traffic_at_least_thirty_five_when_both_lots_are_thirty_cap()
    {
        var owned = StarterOwned();
        var quiet = new SiteCandidate(
            "ba:street_fifthavenue",
            4,
            familyOnStreet: 0,
            traffic: 20m,
            dailyRent: 10m,
            cost: 3_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30);
        var busy = ThirtyCapNewDistrict();

        var pick = Where.ScoreLaterStore(
            new[] { quiet, busy },
            owned,
            cash: 40_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_broadway", pick.Street);
        Assert.Equal(22, pick.Number);
    }

    [Fact]
    public void SiteScore_three_owned_gyms_hold_the_next_rent_as_gymcap()
    {
        var owned = ThreeGyms();
        var next = ThirtyCapNewDistrict();

        var pick = Where.ScoreLaterStore(
            new[] { next },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.False(pick.Chosen);
        Assert.Equal("gymcap", pick.Reason);
        Assert.Equal("gymcap", Where.LaterReject(next, owned, BusinessTypes.Gym));
    }

    [Fact]
    public void SiteScore_hard_max_never_opens_a_fifth_gym()
    {
        var owned = FourGyms();
        var next = ThirtyCapNewDistrict();

        var pick = Where.ScoreLaterStore(
            new[] { next },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);

        Assert.False(pick.Chosen);
        Assert.Equal("gymcap", pick.Reason);
        Assert.True(owned.Length >= Where.Stage1GymHardMax);
    }

    [Fact]
    public void Chain_roi_unlock_site_score_cap_check_rent()
    {
        // Chain: ROI unlock → site score → cap check → rent
        // Winner when a 15-cap same-street stack and a 30-cap new district both score: stack reject, 30-cap rent.
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var proven = ReadyGym(new[] { 120m, 80m }, "ba:street_thirdstreet 54");
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);
        Assert.Equal("roi", unlocked.Reason);

        var owned = StarterOwned();
        var sites = new[] { StackLot(), ThirtyCapNewDistrict() };
        var scored = Where.ScoreLaterStore(
            sites,
            owned,
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.True(scored.Chosen);
        Assert.Equal("ba:street_broadway", scored.Street);
        Assert.Equal(22, scored.Number);
        Assert.Equal("stack", scored.Rejected);

        var underCap = Where.ScoreLaterStore(
            sites,
            owned,
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.True(underCap.Chosen);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, BusinessTypes.Gym),
            pendingOpen: BusinessTypes.Gym,
            sites: sites,
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { proven },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            },
            ownedLots: owned);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_broadway 22", rent.Detail);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_roi_unlock_site_score_gym_cap_holds_the_rent()
    {
        // Chain: ROI unlock → site score → cap check → rent
        // Winner when three gyms are already owned: gymcap. The rent stays unchosen.
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var gyms = new[]
        {
            ReadyGym(new[] { 120m, 80m }, "ba:street_thirdstreet 54"),
            ReadyGym(new[] { 110m, 90m }, "ba:street_broadway 22"),
            ReadyGym(new[] { 100m, 95m }, "ba:street_fifthavenue 8"),
        };
        foreach (var gym in gyms)
        {
            var unlocked = UnitRoi.Decide(
                gym.Open,
                gym.Stocked,
                gym.Staffed,
                gym.Selling,
                SchedulePolicy.FtHireMax,
                seed.Price,
                26.16m,
                gym.RecentOpenDayProfits,
                hard: false);
            Assert.True(unlocked.Unlock);
        }

        var owned = ThreeGyms();
        var sites = new[] { ThirtyCapNewDistrict() };
        var held = Where.ScoreLaterStore(
            sites,
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.False(held.Chosen);
        Assert.Equal("gymcap", held.Reason);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, BusinessTypes.Gym),
            pendingOpen: BusinessTypes.Gym,
            sites: sites,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            roiStores: new[]
            {
                new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
                new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
                new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            },
            ownedLots: owned);
        Assert.NotEqual("where", rent.Kind);
        WinRun.ClearPending();
    }

    [Fact]
    public void SiteScore_record_writes_site_scored_with_the_named_reject()
    {
        var pick = Where.ScoreLaterStore(
            new[] { StackLot(), ThirtyCapNewDistrict() },
            StarterOwned(),
            cash: 40_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-site-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Where.RecordLater(dir.FullName, pick, 6);
            Assert.Equal(
                "site.scored version=" + LoadLog.Version
                    + " day=6 street=ba:street_broadway number=22 reason=score rejected=stack",
                written);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_roi_unlock_peace_cap_holds_the_third_contested_rent()
    {
        // Chain: ROI unlock → site score → cap check → rent
        // Winner when the only later lot is a third trading store in Garment: peace.
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var proven = ReadyGym(new[] { 120m, 80m }, "ba:street_thirdstreet 54");
        var unlocked = UnitRoi.Decide(
            proven.Open,
            proven.Stocked,
            proven.Staffed,
            proven.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            proven.RecentOpenDayProfits,
            hard: false);
        Assert.True(unlocked.Unlock);

        var owned = new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_seventhavenue", 10, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 30),
        };
        var third = new SiteCandidate(
            "ba:street_eighthavenue",
            18,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 20m,
            cost: 4_000m,
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: Where.ContestedPeaceCap,
            capacity: 30);
        var held = Where.ScoreLaterStore(
            new[] { third },
            owned,
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.False(held.Chosen);
        Assert.Equal("peace", held.Rejected);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, BusinessTypes.Gym),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { third },
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[]
            {
                proven,
                ReadyGym(new[] { 110m, 90m }, "ba:street_seventhavenue 10"),
            },
            roiStores: new[]
            {
                new UnitRoiStore(proven, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
                new UnitRoiStore(
                    ReadyGym(new[] { 110m, 90m }, "ba:street_seventhavenue 10"),
                    SchedulePolicy.FtHireMax,
                    seed.Price,
                    26.16m),
            },
            ownedLots: owned);
        Assert.NotEqual("where", rent.Kind);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_roi_held_skips_site_score_and_does_not_rent()
    {
        // Chain: ROI unlock → site score → cap check → rent
        // Winner while one profitable day is short: days. Site score does not run a rent.
        WinRun.ClearPending();
        var seed = GymCover.Seed(26.16m);
        var shortStore = ReadyGym(new[] { 120m, -1m, 80m }, "ba:street_thirdstreet 54");
        var heldRoi = UnitRoi.Decide(
            shortStore.Open,
            shortStore.Stocked,
            shortStore.Staffed,
            shortStore.Selling,
            SchedulePolicy.FtHireMax,
            seed.Price,
            26.16m,
            shortStore.RecentOpenDayProfits,
            hard: false);
        Assert.Equal("days", heldRoi.Reason);
        Assert.False(heldRoi.Unlock);

        var rent = WinRun.Next(
            stage: 1,
            opens: Open.StageOneCandidates(Starter.Catalog(), null, BusinessTypes.Gym),
            pendingOpen: BusinessTypes.Gym,
            sites: new[] { StackLot(), ThirtyCapNewDistrict() },
            cash: 40_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: new[] { shortStore },
            roiStores: new[]
            {
                new UnitRoiStore(shortStore, SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            },
            ownedLots: StarterOwned());
        Assert.NotEqual("where", rent.Kind);
        WinRun.ClearPending();
    }

    private static OwnedLot[] StarterOwned()
    {
        return new[]
        {
            new OwnedLot(
                "ba:street_thirdstreet",
                54,
                "ba:neighborhood_garmentdistrict",
                BusinessTypes.Gym,
                trading: true,
                capacity: 15),
        };
    }

    private static OwnedLot[] ThreeGyms()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
        };
    }

    private static OwnedLot[] FourGyms()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_mainstreet", 3, "ba:neighborhood_industrycity", BusinessTypes.Gym, true, 30),
        };
    }

    private static SiteCandidate StackLot()
    {
        return new SiteCandidate(
            "ba:street_thirdstreet",
            12,
            familyOnStreet: Where.SiteClusterMin,
            traffic: 80m,
            dailyRent: 10m,
            cost: 2_000m,
            neighborhood: "ba:neighborhood_garmentdistrict",
            businessesInNeighborhood: 1,
            capacity: 15);
    }

    private static SiteCandidate ThirtyCapNewDistrict()
    {
        return new SiteCandidate(
            "ba:street_broadway",
            22,
            familyOnStreet: 0,
            traffic: 35m,
            dailyRent: 40m,
            cost: 6_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30);
    }

    private static StoreHealth ReadyGym(decimal[] profits, string place)
    {
        return StoreHealth.Assess(
            new StoreFacts(
                place: place,
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 1600m,
                recentOpenDayProfits: profits,
                businessType: BusinessTypes.Gym,
                completeWorkstations: Modes.GymDesks));
    }
}
