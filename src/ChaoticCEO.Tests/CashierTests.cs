using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class CashierTests
{
    [Fact]
    public void Cashier_names_the_hire_on_a_signed_gift_shop()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cashier-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Cashier.Record(dir.FullName, hired, 1);
            var again = Cashier.Record(dir.FullName, hired, 1);

            Assert.True(signed.Signed);
            Assert.True(hired.Hired);
            Assert.Equal("Cashier", hired.Role);
            Assert.Equal(Cashier.Skill, hired.Skill);
            Assert.Equal("SelfServiceEmployee", hired.Type);
            Assert.Equal("ba:street_seventhavenue", hired.Street);
            Assert.Equal(26, hired.Number);
            Assert.Equal("Helpers.EmployeeHelper.HireCandidate", hired.Call);
            Assert.Equal("Controllers.CashRegisterController.AssignEmployee", hired.StationCall);
            Assert.Equal(hired.Call, api.Call("hire"));
            Assert.Equal(hired.StationCall, api.Call("cashier"));
            Assert.Equal(
                "hire.cashier version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=26 role=Cashier skill=" + Cashier.Skill
                    + " type=SelfServiceEmployee call=" + hired.Call
                    + " stationCall=" + hired.StationCall,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("hire.cashier ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_guard_or_cleaner_shift_is_not_an_existing_cashier()
    {
        Assert.False(Cashier.ExistingShiftIsCashier(cleaningShift: false, hasCashierSkill: false));
        Assert.False(Cashier.ExistingShiftIsCashier(cleaningShift: true, hasCashierSkill: true));
        Assert.False(Cashier.ExistingShiftIsCashier(cleaningShift: true, hasCashierSkill: false));
        Assert.True(Cashier.ExistingShiftIsCashier(cleaningShift: false, hasCashierSkill: true));
    }

    [Fact]
    public void Chain_flagship_guard_seated_then_cashier_fill_still_needs_customer_service()
    {
        // Chain: retail.fitted → guard seated on locker → cashier fill still needs ba:skill_customerservice
        Assert.Equal("", RemoteOps.ShiftKind("ba:itemname_securityguardlocker", cleaningShift: false));
        Assert.False(Cashier.ExistingShiftIsCashier(cleaningShift: false, hasCashierSkill: false));
        Assert.True(Cashier.ExistingShiftIsCashier(cleaningShift: false, hasCashierSkill: true));
        Assert.Equal(StaffShift.Register, RemoteOps.ShiftKind("ba:itemname_cashregister", cleaningShift: false));
    }

    [Fact]
    public void Cashier_retries_a_missing_or_unstarted_register()
    {
        Assert.True(Cashier.Retry("nostation"));
        Assert.True(Cashier.Retry("notstarted"));
        Assert.True(Cashier.Retry("nocharacter"));
        Assert.False(Cashier.Retry("exception"));
        Assert.False(Cashier.Retry("noemployee"));
        Assert.False(Cashier.Retry("empty"));
        Assert.False(Cashier.Retry(""));
        Assert.False(Cashier.Retry(null));
    }

    [Fact]
    public void Cashier_retryable_miss_keeps_watch_due_under_skip()
    {
        // Harvest 18.2b.4e: hire.missed reason=notstarted then Mark killed Due → cashiers=0 forever under SkipTime.
        // Retryable reasons must leave Due true so background hire continues while FastForward runs.
        var watch = new CashierWatch();
        var save = new object();
        Assert.True(watch.Due(save));
        for (var i = 0; i < 60; i++)
        {
            Assert.True(Cashier.Retry("notstarted"));
            watch.Note();
            // Production path: return null without Mark on Retry.
            Assert.True(watch.Due(save));
        }

        watch.Mark(save);
        Assert.False(watch.Due(save));
    }

    [Fact]
    public void Cashier_a_gift_shop_register_is_self_service()
    {
        Assert.Equal("SelfServiceEmployee", Cashier.RegisterType("SelfService"));
        Assert.Equal("SelfServiceEmployee", Cashier.RegisterType("CinemaTheater"));
        Assert.Equal("FullServiceEmployee", Cashier.RegisterType("FullService"));
        Assert.Equal("BarmanEmployee", Cashier.RegisterType("Nightclub"));
        Assert.Equal(Cashier.GiftType, Cashier.RegisterType(null));
        Assert.Equal(Cashier.GiftType, Cashier.RegisterType(""));
    }

    [Fact]
    public void Cashier_keeps_the_register_empty_when_the_store_cannot_hire()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var again = Cashier.Hire(rent, layout, signed, alreadyHired: true, api);
        var unsigned = Cashier.Hire(
            rent,
            layout,
            Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: true, api),
            alreadyHired: false,
            api);
        var closed = Cashier.Hire(
            rent,
            Starter.Choose(Starter.StageOne(), alreadyOpen: true, api),
            signed,
            alreadyHired: false,
            api);
        var unrented = Cashier.Hire(
            new BuildingRent("ba:street_seventhavenue", 26, false, api.Call("rent")),
            layout,
            signed,
            alreadyHired: false,
            api);
        var noCall = Cashier.Hire(rent, layout, signed, alreadyHired: false, api: null);

        Assert.False(again.Hired);
        Assert.Equal("", again.Call);
        Assert.False(unsigned.Hired);
        Assert.False(closed.Hired);
        Assert.False(unrented.Hired);
        Assert.False(noCall.Hired);
        Assert.Equal(Cashier.Skill, "ba:skill_customerservice");
    }

    [Fact]
    public void Cashier_a_retired_register_is_not_called_a_quit()
    {
        Assert.Equal("retired", CashierCover.Reason(resigned: true, retired: true, poached: true));
        Assert.Equal("retired", CashierCover.Reason(resigned: false, retired: true, poached: false));
        Assert.Equal("quit", CashierCover.Reason(resigned: true, retired: false, poached: false));
        Assert.Equal("poached", CashierCover.Reason(resigned: false, retired: false, poached: true));
        Assert.Equal("absent", CashierCover.Reason(resigned: false, retired: false, poached: false));
        var absent = Cashier.Cover(
            "ba:street_seventhavenue 22",
            registerStaffed: false,
            resigned: false,
            retired: false,
            poached: false,
            GameApi.Live());
        Assert.True(absent.Hire);
        Assert.Equal("absent", absent.Reason);
        Assert.Equal(22, absent.Pick.Number);
    }

    [Fact]
    public void Cashier_load_day_roll_store_health_cover_audit_hires_an_empty_register()
    {
        // Chain: load → day roll → store health → cashier cover → audit hire
        var facts = new StoreFacts(
            "ba:street_seventhavenue 22",
            temporarilyClosed: false,
            neededItems: new[] { "ba:itemname_cheapgift" },
            cargoOnHand: new Dictionary<string, int> { ["ba:itemname_cheapgift"] = 10 },
            registerStaffed: false,
            cleanerStaffed: true,
            staffSatisfaction: 100f,
            scheduledOpen: true,
            dailyCustomers: 0,
            dailyRevenue: 0m,
            recentOpenDayProfits: new[] { 10m, 10m, 10m });
        var health = StoreHealth.Assess(facts);
        var api = GameApi.Live();
        var gap = Cashier.Cover(
            health.Place,
            facts.RegisterStaffed,
            resigned: false,
            retired: true,
            poached: false,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cashier-gap-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = Cashier.Replaced(dir.FullName, gap.Pick, 1496, gap.Reason);
            var staffed = facts.RegisterStaffed
                ? new[] { health.Place }
                : Array.Empty<string>();
            var report = Audit.Check(
                dir.FullName,
                1496,
                api,
                new AuditWorld(
                    null, null, null, null, null, null, null, true, null, null,
                    new[] { health.Place },
                    staffed),
                new AuditGuard(true, false, 0m, 0m, 0, LoadLog.PinnedBuild),
                _ => HealFate.Done);
            var kept = Cashier.Cover(health.Place, registerStaffed: true, resigned: false, retired: true, poached: false, api);

            Assert.False(facts.RegisterStaffed);
            Assert.False(health.Staffed);
            Assert.True(gap.Hire);
            Assert.Equal("retired", gap.Reason);
            Assert.True(gap.Pick.Hired);
            Assert.Equal("ba:street_seventhavenue", gap.Pick.Street);
            Assert.Equal(22, gap.Pick.Number);
            Assert.Equal(api.Call("hire"), gap.Pick.Call);
            Assert.Equal(api.Call("cashier"), gap.Pick.StationCall);
            Assert.Contains("reason=retired", line);
            var written = string.Join("\n", report.Lines);
            Assert.Contains(
                "audit.healed version=" + LoadLog.Version + " day=1496 action=hire store=" + health.Place,
                written);
            Assert.False(kept.Hire);
            Assert.Equal("", kept.Reason);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Cashier_record_keeps_the_hire_line_after_the_log_is_cleared()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cashier-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Cashier.Record(dir.FullName, hired, 1);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = Cashier.Record(dir.FullName, hired, 1);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Cashier_record_does_not_reread_the_log_on_the_next_day()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.9 continue wall.
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 26, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cashier-reread-" + Guid.NewGuid().ToString("N")));
        try
        {
            Cashier.Record(dir.FullName, hired, 78);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.AppendRaw(
                path,
                "hire.cashier version=" + LoadLog.Version
                    + " day=79 street=ba:street_seventhavenue number=26 role=Cashier skill=planted"
                    + " type=SelfServiceEmployee call=planted stationCall=planted"
                    + Environment.NewLine);
            var next = Cashier.Record(dir.FullName, hired, 79);
            Assert.Contains(" day=79", next);
            Assert.Contains(" skill=" + Cashier.Skill, next);
            Assert.DoesNotContain(" skill=planted", next);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Cashier_outside_store_does_not_need_a_register_find()
    {
        Assert.False(Cashier.NeedRegisterFind(playerInside: false));
        Assert.True(Cashier.NeedRegisterFind(playerInside: true));
        Assert.Equal(SceneCache.NeedSceneFind(false), Cashier.NeedRegisterFind(false));
    }

    [Fact]
    public void Chain_csv_hub_parse_then_cashier_record_keeps_the_first_hire_line()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_fifthavenue", 57, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cashier-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            RouteDump.Write(
                dir.FullName,
                new[] { new DeliveryStop("Import Hub 11 23rd Street, Industry City", "ba:street_fifthavenue 57", "ba:itemname_paperbag", null, "") },
                new[] { new WarehouseHold("Import Hub 11 23rd Street, Industry City", "ba:street_twentythirdstreet", 11, "ba:itemname_paperbag", 1947) });
            var parsed = Supply.Stock(RouteDump.WarehousesPath(dir.FullName));
            var bags = Assert.Single(parsed, hold => hold.Item == "ba:itemname_paperbag");
            Assert.Equal(1947, bags.Amount);
            Assert.False(Cashier.NeedRegisterFind(playerInside: false));

            var written = Cashier.Record(dir.FullName, hired, 71);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = Cashier.Record(dir.FullName, hired, 71);
            Assert.Equal(written, again);
            Assert.Contains("hire.cashier ", written);
            Assert.Contains(" number=57", written);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
