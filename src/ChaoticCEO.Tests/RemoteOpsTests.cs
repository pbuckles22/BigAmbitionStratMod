using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class RemoteOpsTests
{
    [Fact]
    public void Open_address_the_player_does_not_enter_still_gets_a_cleaner()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rent, 1);
            var fixtures = StoreFixtures.GiftShopWholesalers();
            var assigned = StoreOps.Assign(pick, StoreOps.Opening(), fixtures, api);
            var plan = RemoteOps.Decide(
                inScene: false,
                assigned,
                "station-1",
                "",
                uniformLocker: true,
                uniformSaveReady: true,
                presetIds: null,
                scheduleDays: 7,
                existingCleanerId: null,
                existingGuardId: null);
            var shifts = RemoteOps.Shifts(plan, "station-1");
            var staff = StoreStaff.FromShifts(shifts, warnedNoEmployee: false);
            var written = RemoteOps.Open(
                dir.FullName,
                rent,
                entered: false,
                layoutApplied: true,
                pick,
                fixtures,
                StoreOps.Opening(),
                1,
                "station-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Equal("Cleaner", assigned.Cleaner);
            Assert.Equal("", assigned.Guard);
            Assert.False(assigned.Uniforms);
            Assert.True(plan.Applied);
            Assert.Equal("", plan.Reason);
            Assert.Equal("station-1", plan.CleanerItemId);
            Assert.Equal("", plan.GuardItemId);
            Assert.True(plan.HireCleaner);
            Assert.False(plan.HireGuard);
            Assert.Equal(8, RemoteOps.StartHour);
            Assert.Equal(16, RemoteOps.EndHour);
            Assert.Equal(StaffShift.Cleaner, Assert.Single(shifts).Kind);
            Assert.True(staff.CleanerStaffed);
            Assert.False(staff.RegisterStaffed);
            Assert.Contains("ops.assigned ", written);
            Assert.Contains("street=ba:street_seventhavenue", written);
            Assert.Contains("number=15", written);
            Assert.Contains("cleaner=Cleaner", written);
            Assert.Contains("guard=", written);
            Assert.Contains("uniforms=false", written);
            Assert.Contains("cleanerCall=" + assigned.CleanerCall, written);
            Assert.Contains("ops.cleaner ", text);
            Assert.Contains("shift=true", text);
            Assert.Contains("person=false", text);
            Assert.Contains("type=CleanerEmployee", text);
            Assert.Contains("placed=false", text);
            Assert.Contains("employee=station-1", text);
            Assert.Contains("station=station-1", text);
            Assert.DoesNotContain("ops.missed", text);
            Assert.DoesNotContain("not-inside", text);
            Assert.DoesNotContain("nostation", text);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_guard_outside_the_scene_is_scheduled_and_is_not_a_cashier()
    {
        var api = GameApi.Live();
        var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var facts = new StoreOpsFacts(1, 100m, 2m, uniformsDemanded: true, canMeetUniforms: true);
        var assigned = StoreOps.Assign(pick, facts, StoreFixtures.Present(), api);
        var plan = RemoteOps.Decide(
            false,
            assigned,
            "station-1",
            "locker-1",
            uniformLocker: true,
            uniformSaveReady: true,
            new[] { "preset-1" },
            7,
            null,
            null);

        Assert.Equal("Guard", assigned.Guard);
        Assert.True(assigned.Uniforms);
        Assert.True(plan.Applied);
        Assert.Equal("locker-1", plan.GuardItemId);
        Assert.True(plan.HireGuard);
        Assert.Equal("preset-1", plan.PresetId);
        Assert.Equal("", RemoteOps.ShiftKind("ba:itemname_securityguardlocker", cleaningShift: false));
        Assert.Equal(StaffShift.Cleaner, RemoteOps.ShiftKind("ba:itemname_cleaningstation", cleaningShift: false));
        Assert.Equal(StaffShift.Cleaner, RemoteOps.ShiftKind("ba:itemname_cashregister", cleaningShift: true));
        Assert.Equal(StaffShift.Register, RemoteOps.ShiftKind("ba:itemname_cashregister", cleaningShift: false));
        Assert.DoesNotContain(RemoteOps.Shifts(plan, "station-1"), shift => shift.Kind == StaffShift.Register);
        _ = rent;
    }

    [Fact]
    public void Uniforms_outside_the_scene_dress_the_cleaner_skill()
    {
        var api = GameApi.Live();
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var facts = new StoreOpsFacts(1, 100m, 2m, true, true);
        var assigned = StoreOps.Assign(pick, facts, StoreFixtures.GiftShopWholesalers(), api);
        var plan = RemoteOps.Decide(
            false,
            assigned,
            "station-1",
            "",
            true,
            true,
            new[] { "preset-1" },
            7,
            null,
            null);
        var skills = RemoteOps.UniformSkillList(plan);
        var bySkill = new Dictionary<string, string>();
        var seeded = StoreOps.SeedUniforms(bySkill, skills, plan.PresetId);

        Assert.Equal("", assigned.Guard);
        Assert.True(plan.Applied);
        Assert.True(plan.Uniforms);
        Assert.Equal("preset-1", plan.PresetId);
        Assert.Contains(StoreOps.CleanerSkill, skills);
        Assert.Contains(StoreOps.CleanerSkill, seeded);
        Assert.True(StoreOps.Dressed(bySkill, StoreOps.CleanerSkill));
        Assert.Equal("preset-1", bySkill[StoreOps.CleanerSkill]);
    }

    [Fact]
    public void No_cleaning_station_in_the_save_does_not_get_a_cleaner()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-miss-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rent, 1);
            var fixtures = StoreFixtures.GiftShopWholesalers();
            var assigned = StoreOps.Assign(pick, StoreOps.Opening(), fixtures, api);
            var plan = RemoteOps.Decide(
                false,
                assigned,
                "",
                "",
                true,
                true,
                null,
                7,
                null,
                null);
            var written = RemoteOps.Open(
                dir.FullName,
                rent,
                false,
                layoutApplied: true,
                pick,
                fixtures,
                StoreOps.Opening(),
                1,
                "");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.StartsWith("layout.stamped ", stamped);
            Assert.False(plan.Applied);
            Assert.Equal("nostation", plan.Reason);
            Assert.Equal("", plan.CleanerItemId);
            Assert.False(plan.HireCleaner);
            Assert.Empty(RemoteOps.Shifts(plan, "station-1"));
            Assert.False(StoreStaff.FromShifts(RemoteOps.Shifts(plan, "station-1"), false).CleanerStaffed);
            Assert.Contains("ops.missed ", written);
            Assert.Contains("reason=nostation", written);
            Assert.DoesNotContain("ops.assigned", text);
            Assert.DoesNotContain("ops.cleaner", text);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Walking_in_does_not_take_the_remote_schedule()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-inside-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var plan = RemoteOps.Decide(
                true,
                StoreOps.Assign(pick, StoreOps.Opening(), StoreFixtures.GiftShopWholesalers(), api),
                "station-1",
                "",
                true,
                true,
                null,
                7,
                null,
                null);
            var written = RemoteOps.Open(
                dir.FullName,
                rent,
                entered: true,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                1,
                "station-1");

            Assert.False(plan.Applied);
            Assert.Equal("inscene", plan.Reason);
            Assert.Equal("", written);
            Assert.False(File.Exists(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void No_schedule_days_does_not_hire_a_cleaner()
    {
        var api = GameApi.Live();
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var assigned = StoreOps.Assign(pick, StoreOps.Opening(), StoreFixtures.GiftShopWholesalers(), api);
        var plan = RemoteOps.Decide(
            false,
            assigned,
            "station-1",
            "",
            true,
            true,
            null,
            scheduleDays: 0,
            null,
            null);

        Assert.False(plan.Applied);
        Assert.Equal("nodays", plan.Reason);
        Assert.False(plan.HireCleaner);
        Assert.Empty(RemoteOps.Shifts(plan, "station-1"));
    }

    [Fact]
    public void An_existing_cleaner_shift_is_kept_without_a_new_hire()
    {
        var api = GameApi.Live();
        var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var assigned = StoreOps.Assign(pick, StoreOps.Opening(), StoreFixtures.GiftShopWholesalers(), api);
        var plan = RemoteOps.Decide(
            false,
            assigned,
            "station-1",
            "",
            true,
            true,
            null,
            7,
            existingCleanerId: "emp-kept",
            existingGuardId: null);

        Assert.True(plan.Applied);
        Assert.False(plan.HireCleaner);
        Assert.Equal("station-1", plan.CleanerItemId);
        Assert.Equal(StaffShift.Cleaner, Assert.Single(RemoteOps.Shifts(plan, "emp-kept")).Kind);
    }

    [Fact]
    public void Remote_ops_stays_quiet_when_layout_was_not_applied()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-hold-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_seventhavenue", 15, true, api.Call("rent"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var written = RemoteOps.Open(
                dir.FullName,
                rent,
                entered: false,
                layoutApplied: false,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                1,
                "station-1");

            Assert.Equal("", written);
            Assert.False(File.Exists(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_rent_remote_stamp_ops_remote()
    {
        // Chain: open rent → remote stamp → ops remote
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rented, 1);
            var fixtures = StoreFixtures.GiftShopWholesalers();
            var assigned = StoreOps.Assign(pick, StoreOps.Opening(), fixtures, api);
            var plan = RemoteOps.Decide(
                false,
                assigned,
                "station-1",
                "",
                fixtures.UniformLocker,
                true,
                null,
                7,
                null,
                null);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                fixtures,
                StoreOps.Opening(),
                1,
                "station-1",
                "",
                fixtures.UniformLocker);
            var staff = StoreStaff.FromShifts(RemoteOps.Shifts(plan, "station-1"), false);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("building.rented ", rentLine);
            Assert.Equal("ba:street_seventhavenue", rented.Street);
            Assert.Equal(15, rented.Number);
            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Contains("type=ba:businesstype_giftshop", stamped);
            Assert.Equal("Cleaner", assigned.Cleaner);
            Assert.Equal("CleaningStationController.AssignEmployee", assigned.CleanerCall);
            Assert.True(plan.Applied);
            Assert.True(staff.CleanerStaffed);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.Contains("street=" + rented.Street, opsLine);
            Assert.Contains("number=" + rented.Number.ToString(), opsLine);
            Assert.Contains("cleaner=Cleaner", opsLine);
            Assert.Contains("cleanerCall=" + assigned.CleanerCall, opsLine);
            Assert.Contains("uniforms=false", opsLine);
            Assert.DoesNotContain("guard=Guard", opsLine);
            Assert.True(text.IndexOf(stamped, StringComparison.Ordinal) < text.IndexOf(opsLine, StringComparison.Ordinal));
            Assert.Contains("ops.cleaner ", text);
            Assert.Contains("shift=true", text);
            Assert.DoesNotContain("not-inside", text);
            Assert.DoesNotContain("ops.missed", text);
            Assert.DoesNotContain("nostation", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_rent_remote_stamp_ops_remote_leaves_the_schedule_when_the_player_is_inside()
    {
        // Chain: open rent → remote stamp → ops remote
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-chain-inside-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rented, 1);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: true,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                1,
                "station-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=" + rented.Street, rentLine);
            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Equal("", opsLine);
            Assert.Contains(stamped, text);
            Assert.DoesNotContain("ops.assigned", text);
            Assert.DoesNotContain("ops.cleaner", text);
            Assert.DoesNotContain("ops.missed", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_rent_remote_stamp_ops_remote_when_the_prior_store_is_unstaffed()
    {
        // Chain: open rent → remote stamp → fit-out ops while the prior store is unstaffed → ops remote
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-unstaffed-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_ninthavenue", 15, 33m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 20);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rented, 20);
            var staff = StoreStaff.Sense(registerAssigned: true, cleanerAssigned: false, satisfaction: 80f);
            var prior = StoreHealth.Assess(
                new StoreFacts(
                    "ba:street_seventhavenue 15",
                    temporarilyClosed: false,
                    Wholesaler.GiftShopWholesalersStock().ToArray(),
                    new Dictionary<string, int>
                    {
                        ["ba:itemname_cheapgift"] = 50,
                        ["ba:itemname_cheapflower"] = 50,
                        ["ba:itemname_sodacan"] = 50,
                        ["ba:itemname_paperbag"] = 50,
                        ["ba:itemname_umbrella"] = 50,
                    },
                    staff.RegisterStaffed,
                    staff.CleanerStaffed,
                    staff.Satisfaction,
                    scheduledOpen: true,
                    dailyCustomers: 12,
                    dailyRevenue: 400m,
                    recentOpenDayProfits: new[] { 80m, 90m, 100m }));
            var ninth = rented.Street + " " + rented.Number.ToString();
            var progress = new FitOutProgress(true, false, false, false, false);
            var fit = FitOut.Decide(new[] { prior }, ninth, progress);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                20,
                "station-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=ba:street_ninthavenue", rentLine);
            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Contains("type=ba:businesstype_giftshop", stamped);
            Assert.False(prior.Staffed);
            Assert.False(prior.Ready);
            Assert.True(fit.Chosen);
            Assert.Equal("ops", fit.Step);
            Assert.Equal(ninth, fit.Place);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.Contains("number=15", opsLine);
            Assert.Contains("cleaner=Cleaner", opsLine);
            Assert.Contains("ops.cleaner ", text);
            Assert.Contains("shift=true", text);
            Assert.DoesNotContain("ops.missed", text);
            Assert.True(text.IndexOf(stamped, StringComparison.Ordinal) < text.IndexOf(opsLine, StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_rent_remote_stamp_ops_remote_stays_quiet_when_the_layout_does_not_apply()
    {
        // Chain: open rent → remote stamp → ops remote
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-chain-hold-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: true, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rented, 1);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: false,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                1,
                "station-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=" + rented.Street, rentLine);
            Assert.False(pick.Loaded);
            Assert.Equal("", stamped);
            Assert.Equal("", opsLine);
            Assert.DoesNotContain("layout.stamped", text);
            Assert.DoesNotContain("ops.assigned", text);
            Assert.DoesNotContain("ops.missed", text);
            Assert.DoesNotContain("ops.cleaner", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_open_rent_remote_stamp_ops_remote_names_nostation_when_the_cleaner_fixture_is_missing()
    {
        // Chain: open rent → remote stamp → ops remote
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-ops-chain-nostation-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 1);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var stamped = Starter.Stamp(dir.FullName, pick, rented, 1);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                1,
                "");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("building.rented ", rentLine);
            Assert.StartsWith("layout.stamped ", stamped);
            Assert.Contains("ops.missed ", opsLine);
            Assert.Contains("reason=nostation", opsLine);
            Assert.True(text.IndexOf(stamped, StringComparison.Ordinal) < text.IndexOf(opsLine, StringComparison.Ordinal));
            Assert.DoesNotContain("ops.assigned", text);
            Assert.DoesNotContain("ops.cleaner", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_day2_cleaning_hire_outside_the_store_logs_ops_cleaner()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-hired-cleaner-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var rent = new BuildingRent("ba:street_twentyfirststreet", 11, true, "");
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "Cleaning",
                "E8ynD3uSm0WqWT0UCjuBw==",
                "Cleaner",
                "station-1");
            var blank = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "Cleaning",
                "",
                "Cleaner",
                "station-1");
            var trainer = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_gymtrainer",
                "trainer-1",
                "Trainer",
                "board-1");

            Assert.StartsWith("ops.cleaner ", noted);
            Assert.Contains("day=2", noted);
            Assert.Contains("street=ba:street_twentyfirststreet", noted);
            Assert.Contains("number=11", noted);
            Assert.Contains("employee=E8ynD3uSm0WqWT0UCjuBw==", noted);
            Assert.Contains("name=Cleaner", noted);
            Assert.Contains("station=station-1", noted);
            Assert.Contains("shift=true", noted);
            Assert.Contains("person=false", noted);
            Assert.Contains("type=CleanerEmployee", noted);
            Assert.Contains("placed=false", noted);
            Assert.Equal("", blank);
            Assert.Equal("", trainer);
            var again = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "Cleaning",
                "E8ynD3uSm0WqWT0UCjuBw==",
                "Cleaner",
                "station-1");
            var nowhere = StoreOps.NoteHiredCleaner(
                dir.FullName,
                null,
                2,
                "ba:skill_cleaning",
                "E8ynD3uSm0WqWT0UCjuBw==",
                "Cleaner",
                "station-1");
            Assert.Equal(noted, again);
            Assert.Equal("", nowhere);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("ops.cleaner ")));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_agency_hired_cleaning_logs_ops_cleaner()
    {
        // Chain: agency.hired cleaning → ops.cleaner → regress
        // Winner: the cleaning hire. A trainer hire in the same log does not write ops.cleaner.
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-hired-cleaner-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var ordered = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: false,
                hqCourse: false,
                hqOffice: false,
                cash: 500m,
                day: 1,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_cleaning",
                seat: "station-1@10-16",
                street: "ba:street_twentyfirststreet",
                number: 11);
            var hired = AgencyHire.Hired(ordered, day: 2, seat: "E8ynD3uSm0WqWT0UCjuBw==@10-16");
            var recorded = AgencyHire.Record(dir.FullName, hired);
            var rent = new BuildingRent(ordered.Street, ordered.Number, true, "");
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                ordered.Skill,
                "E8ynD3uSm0WqWT0UCjuBw==",
                "Cleaner",
                "station-1");
            var trainerOrder = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: false,
                hqCourse: false,
                hqOffice: false,
                cash: 500m,
                day: 1,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_gymtrainer",
                seat: "board@6-14",
                street: "ba:street_twentyfirststreet",
                number: 11);
            var trainerHired = AgencyHire.Hired(trainerOrder, day: 2, seat: "trainer-1@6-14");
            var trainerRecorded = AgencyHire.Record(dir.FullName, trainerHired);
            var trainerNoted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                trainerOrder.Skill,
                "trainer-1",
                "Trainer",
                "board-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("agency.hired ", recorded);
            Assert.Contains("skill=ba:skill_cleaning", recorded);
            Assert.Contains("street=ba:street_twentyfirststreet", recorded);
            Assert.Contains("number=11", recorded);
            Assert.StartsWith("ops.cleaner ", noted);
            Assert.Contains("shift=true", noted);
            Assert.Contains("employee=E8ynD3uSm0WqWT0UCjuBw==", noted);
            Assert.Contains("street=" + ordered.Street, noted);
            Assert.Contains("number=" + ordered.Number.ToString(), noted);
            Assert.Contains("skill=ba:skill_gymtrainer", trainerRecorded);
            Assert.Equal("", trainerNoted);
            Assert.True(text.IndexOf(recorded, StringComparison.Ordinal) < text.IndexOf(noted, StringComparison.Ordinal));
            Assert.Equal(1, text.Split("ops.cleaner ").Length - 1);
            Assert.DoesNotContain("clean=", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void An_outside_cleaning_hire_logs_ops_verified_kept_true()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-ops-verified-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_thirdstreet", 60, true, "");
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "Cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Kelly Keisler",
                "Ncba2rvTk0udr5O14PHGdQ==");
            var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var assigned = StoreOps.Assign(layout, StoreOps.Opening(), StoreFixtures.GiftShopWholesalers(), api);
            var scene = StoreOps.Verify(
                dir.FullName,
                assigned,
                rent,
                2,
                shift: true,
                person: false,
                type: "CleanerEmployee",
                uniform: "p1");
            var verified = "ops.verified version=" + LoadLog.Version
                + " day=2 street=ba:street_thirdstreet number=60 cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true";

            Assert.Contains("person=false", noted);
            Assert.Contains("placed=false", noted);
            Assert.Contains("shift=true", noted);
            Assert.False(StoreOps.Kept(assigned, shift: true, person: false, type: "CleanerEmployee", uniform: "p1"));
            Assert.Contains("kept=false", scene);
            Assert.Contains(verified, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_skill_cleaning_hire_verifies_once_and_a_trainer_does_not()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-ops-verified-once-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var rent = new BuildingRent("ba:street_thirdstreet", 60, true, "");
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "",
                "station-1");
            var again = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Cleaner",
                "station-1");
            var trainer = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_gymtrainer",
                "trainer-1",
                "Trainer",
                "board-1");
            var blank = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_cleaning",
                "",
                "Cleaner",
                "station-1");
            var nowhere = StoreOps.NoteHiredCleaner(
                dir.FullName,
                null,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Cleaner",
                "station-1");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("name=Cleaner", noted);
            Assert.Equal(noted, again);
            Assert.Equal("", trainer);
            Assert.Equal("", blank);
            Assert.Equal("", nowhere);
            Assert.Equal(1, text.Split("ops.verified ").Length - 1);
            Assert.Contains("kept=true", text);
            Assert.DoesNotContain("kept=false", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_second_store_outside_hire_logs_its_own_kept_line()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-ops-verified-two-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var starter = new BuildingRent("ba:street_thirdstreet", 60, true, "");
            var second = new BuildingRent("ba:street_seventhavenue", 22, true, "");
            var first = StoreOps.NoteHiredCleaner(
                dir.FullName,
                starter,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Kelly Keisler",
                "station-1");
            var other = StoreOps.NoteHiredCleaner(
                dir.FullName,
                second,
                2,
                "Cleaning",
                "second-cleaner",
                "Robin Stone",
                "station-2");
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));
            var starterVerified = "ops.verified version=" + LoadLog.Version
                + " day=2 street=ba:street_thirdstreet number=60 cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true";
            var secondVerified = "ops.verified version=" + LoadLog.Version
                + " day=2 street=ba:street_seventhavenue number=22 cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true";

            Assert.Contains("street=ba:street_thirdstreet", first);
            Assert.Contains("name=Robin_Stone", other);
            Assert.Contains("placed=false", other);
            Assert.Contains(starterVerified, text);
            Assert.Contains(secondVerified, text);
            Assert.Equal(2, text.Split("ops.verified ").Length - 1);
            Assert.Equal(2, text.Split("kept=true").Length - 1);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_outside_cleaner_logs_ops_verified_kept()
    {
        // Chain: ops.cleaner outside → ops.verified kept=true → regress
        // Winner: kept=true. A scene read with no person writes kept=false and does not win.
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-ops-verified-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var ordered = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: false,
                hqCourse: false,
                hqOffice: false,
                cash: 500m,
                day: 1,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_cleaning",
                seat: "Ncba2rvTk0udr5O14PHGdQ==@10-16",
                street: "ba:street_thirdstreet",
                number: 60);
            var hired = AgencyHire.Hired(ordered, day: 2, seat: "iCDvhj6jeEScIf75KeBNtA==@10-16");
            var recorded = AgencyHire.Record(dir.FullName, hired);
            var rent = new BuildingRent(ordered.Street, ordered.Number, true, "");
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                ordered.Skill,
                "iCDvhj6jeEScIf75KeBNtA==",
                "Kelly Keisler",
                "Ncba2rvTk0udr5O14PHGdQ==");
            var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var assigned = StoreOps.Assign(layout, StoreOps.Opening(), StoreFixtures.GiftShopWholesalers(), api);
            var scene = StoreOps.Verify(
                dir.FullName,
                assigned,
                rent,
                1,
                shift: true,
                person: false,
                type: "CleanerEmployee",
                uniform: "");
            var trainerOrder = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: false,
                hqCourse: false,
                hqOffice: false,
                cash: 500m,
                day: 1,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_gymtrainer",
                seat: "board@6-14",
                street: "ba:street_thirdstreet",
                number: 60);
            var trainerHired = AgencyHire.Hired(trainerOrder, day: 2, seat: "trainer-1@6-14");
            var trainerRecorded = AgencyHire.Record(dir.FullName, trainerHired);
            var trainerNoted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                trainerOrder.Skill,
                "trainer-1",
                "Trainer",
                "board-1");
            var verified = "ops.verified version=" + LoadLog.Version
                + " day=2 street=ba:street_thirdstreet number=60 cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true";
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("skill=ba:skill_cleaning", recorded);
            Assert.Contains("person=false", noted);
            Assert.Contains("placed=false", noted);
            Assert.Contains(verified, text);
            Assert.Contains("kept=false", scene);
            Assert.Contains("skill=ba:skill_gymtrainer", trainerRecorded);
            Assert.Equal("", trainerNoted);
            Assert.True(text.IndexOf(noted, StringComparison.Ordinal) < text.IndexOf(verified, StringComparison.Ordinal));
            Assert.True(text.IndexOf(verified, StringComparison.Ordinal) < text.IndexOf(scene, StringComparison.Ordinal));
            Assert.Equal(1, text.Split("kept=true").Length - 1);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_gym_open_assigned_cleaner_verifies_kept()
    {
        // Chain: gym open → ops.assigned → ops.cleaner outside → ops.verified kept=true
        // Winner: kept=true on day 2. A later same-day hire does not write a second line.
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-ops-verified-gym-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_thirdstreet", 60, true, api.Call("rent"));
            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api, BusinessTypes.Gym);
            var assigned = StoreOps.Assign(
                chosen,
                StoreOps.Opening(),
                new StoreFixtures(true, false, false),
                api);
            var written = StoreOps.Record(dir.FullName, assigned, rent, 1);
            var noted = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Kelly Keisler",
                "Ncba2rvTk0udr5O14PHGdQ==");
            var again = StoreOps.NoteHiredCleaner(
                dir.FullName,
                rent,
                2,
                "ba:skill_cleaning",
                "iCDvhj6jeEScIf75KeBNtA==",
                "Kelly Keisler",
                "Ncba2rvTk0udr5O14PHGdQ==");
            var verified = "ops.verified version=" + LoadLog.Version
                + " day=2 street=ba:street_thirdstreet number=60 cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true";
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Equal(BusinessTypes.Gym, chosen.BusinessType);
            Assert.Contains("ops.assigned ", written);
            Assert.Contains("cleaner=Cleaner", written);
            Assert.Contains("uniforms=false", written);
            Assert.Contains("person=false", noted);
            Assert.Contains("placed=false", noted);
            Assert.Equal(noted, again);
            Assert.Contains(verified, text);
            Assert.True(text.IndexOf(written, StringComparison.Ordinal) < text.IndexOf(noted, StringComparison.Ordinal));
            Assert.True(text.IndexOf(noted, StringComparison.Ordinal) < text.IndexOf(verified, StringComparison.Ordinal));
            Assert.Equal(1, text.Split("ops.verified ").Length - 1);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
