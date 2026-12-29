using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class RetailSecurityTests
{
    [Fact]
    public void RetailSecurity_clothing_jewelry_and_electronics_need_a_guard_when_theft_is_zero()
    {
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.ClothingStore));
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.JewelryStore));
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.ElectronicsStore));
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.GiftShop));
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.Gym));
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.LawFirm));
        Assert.False(RetailSecurity.NeedsGuard(""));
        Assert.Equal("ba:itemname_securityguardlocker", RetailSecurity.Locker);
        Assert.Equal("ba:skill_securityguard", RetailSecurity.Skill);
        Assert.Equal("SecurityGuard", RetailSecurity.HireSkill);
        Assert.Equal("Guard", RetailSecurity.Role);
        Assert.Equal(100, RetailSecurity.TrainingTarget);
        Assert.Equal(HrStaff.TrainingTarget, RetailSecurity.TrainingTarget);
        Assert.Equal(2, RetailSecurity.LockerFloor);
        Assert.Equal(
            "Controllers.SecurityGuardLockerController.AssignEmployee",
            RetailSecurity.GuardCall);
        Assert.Equal(RetailSecurity.GuardCall, GameApi.Live().Call("guard"));
        Assert.False(SkuScope.IsBusinessAllowed(BusinessTypes.ElectronicsStore, factoryPipeline: false));
        Assert.True(SkuScope.IsBusinessAllowed(BusinessTypes.ClothingStore, factoryPipeline: false));
        Assert.True(SkuScope.IsBusinessAllowed(BusinessTypes.JewelryStore, factoryPipeline: false));
    }

    [Fact]
    public void RetailSecurity_covers_every_open_shift_and_holds_an_untrained_guard()
    {
        var stageOne = SchedulePolicy.ForBusiness(BusinessTypes.ClothingStore, stage: 1);
        var stageTwo = SchedulePolicy.ForBusiness(BusinessTypes.ClothingStore, stage: 2);
        Assert.Single(stageOne.StationShifts);
        Assert.Equal(2, stageTwo.StationShifts.Count);
        Assert.Equal(8, stageTwo.OpenHour);
        Assert.Equal(22, stageTwo.CloseHour);
        Assert.Equal(1, RetailSecurity.OpenShifts(BusinessTypes.ClothingStore, stage: 1));
        Assert.Equal(2, RetailSecurity.OpenShifts(BusinessTypes.ClothingStore, stage: 2));
        Assert.Equal(2, RetailSecurity.OpenShifts(BusinessTypes.JewelryStore, stage: 2));
        Assert.Equal(2, RetailSecurity.OpenShifts(BusinessTypes.ElectronicsStore, stage: 2));
        Assert.Equal(0, RetailSecurity.OpenShifts(BusinessTypes.GiftShop, stage: 2));
        Assert.Equal(1, RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, stage: 1));
        Assert.Equal(2, RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, stage: 2));
        Assert.Equal(0, RetailSecurity.GuardsNeeded(BusinessTypes.GiftShop, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 0, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 1, stage: 2));
        Assert.False(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 2, stage: 2));
        Assert.False(RetailSecurity.NeedsLocker(BusinessTypes.GiftShop, lockerCount: 0, stage: 2));
        Assert.False(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            stage: 2,
            guardsOnOpenShifts: 1,
            minSkill: 100));
        Assert.False(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 40));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 100));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.GiftShop,
            stage: 2,
            guardsOnOpenShifts: 0,
            minSkill: 0));
        Assert.True(RetailSecurity.HoldClosedUntilCovered(
            BusinessTypes.ClothingStore,
            fitted: true,
            covered: false));
        Assert.False(RetailSecurity.HoldClosedUntilCovered(
            BusinessTypes.ClothingStore,
            fitted: true,
            covered: true));
        Assert.False(RetailSecurity.HoldClosedUntilCovered(
            BusinessTypes.GiftShop,
            fitted: true,
            covered: false));
        Assert.True(RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen: false));
        Assert.False(RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen: true));
        Assert.False(RetailSecurity.NeedsOpenDays(fitted: false, anyDayOpen: false));
        Assert.True(RetailSecurity.ShouldOpenDoors(
            BusinessTypes.ClothingStore,
            fitted: true,
            covered: true));
        Assert.False(RetailSecurity.ShouldOpenDoors(
            BusinessTypes.ClothingStore,
            fitted: true,
            covered: false));
        Assert.False(RetailSecurity.ShouldOpenDoors(
            BusinessTypes.GiftShop,
            fitted: true,
            covered: true));
    }

    [Fact]
    public void RetailSecurity_rent_default_closed_days_must_open_before_the_first_guard_shift()
    {
        // Harvest: 1.25.21 cp_03 day 40. Flagship rent left every day closed.
        // RetailSecurity hired seat 9cIq...@8-15, wrote no shift, then rehired
        // that same locker through day 63. retail.guarded never wrote.
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.True(RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen: false));
        var hours = SchedulePolicy.ForBusiness(BusinessTypes.ClothingStore, stage: 2);
        Assert.Equal(8, hours.OpenHour);
        Assert.Equal(22, hours.CloseHour);
        Assert.Equal(2, hours.StationShifts.Count);
        Assert.Equal(8, hours.StationShifts[0].StartHour);
        Assert.Equal(15, hours.StationShifts[0].EndHour);
        Assert.Equal(15, hours.StationShifts[1].StartHour);
        Assert.Equal(22, hours.StationShifts[1].EndHour);
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.ClothingStore));
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.GiftShop));
    }

    [Fact]
    public void RetailSecurity_a_gift_shop_still_uses_the_theft_gate()
    {
        var api = GameApi.Live();
        var layout = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
        var quiet = StoreOps.Assign(
            layout,
            new StoreOpsFacts(dirtSpots: 1, sales: 100m, theft: 0m, uniformsDemanded: false, canMeetUniforms: false),
            StoreFixtures.Present(),
            api);
        var stolen = StoreOps.Assign(
            layout,
            StoreOps.Opening(),
            StoreFixtures.Present(),
            api);

        Assert.Equal("Cleaner", quiet.Cleaner);
        Assert.Equal("", quiet.Guard);
        Assert.Equal("Guard", stolen.Guard);
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.GiftShop));
        Assert.Equal(0.01m, StoreOps.TheftMax);
    }

    [Fact]
    public void RetailSecurity_jewelry_and_electronics_match_clothing_on_stage_two()
    {
        Assert.Equal(
            RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, stage: 2),
            RetailSecurity.GuardsNeeded(BusinessTypes.JewelryStore, stage: 2));
        Assert.Equal(
            RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, stage: 2),
            RetailSecurity.GuardsNeeded(BusinessTypes.ElectronicsStore, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(BusinessTypes.JewelryStore, lockerCount: 0, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(BusinessTypes.ElectronicsStore, lockerCount: 1, stage: 2));
        Assert.False(RetailSecurity.Covered(
            BusinessTypes.JewelryStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 99));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.ElectronicsStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 100));
        Assert.Equal(1, RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, stage: 1));
        Assert.False(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 1, stage: 1));
    }

    [Fact]
    public void RetailSecurity_competitive_m1_already_places_two_lockers()
    {
        // Build 3682 Competitive M1 clothing/jewelry/electronics stamp two lockers.
        Assert.Equal(2, RetailSecurity.LockerFloor);
        Assert.False(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 2, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(BusinessTypes.ClothingStore, lockerCount: 1, stage: 2));
        Assert.Equal(50f, AgencyHire.SkillFloor(RetailSecurity.Skill));
        Assert.Equal(50f, AgencyHire.SkillFloor("ba:skill_securityguard"));
        Assert.Equal(2, HrStaff.TrainingPerDay);
    }

    [Fact]
    public void RetailSecurity_records_retail_guarded_once_when_cover_is_trained()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var second = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var held = RetailSecurity.Record(
                dir.FullName,
                39,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 1,
                shifts: 1,
                skill: 45,
                lockers: 2,
                stage: 2);

            Assert.Contains("retail.guarded ", first);
            Assert.Contains("guards=2", first);
            Assert.Contains("shifts=2", first);
            Assert.Contains("skill=100", first);
            Assert.Contains("lockers=2", first);
            Assert.Equal(first, second);
            Assert.Equal("", held);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_record_keeps_the_guarded_line_after_the_log_is_cleared()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_record_does_not_reread_the_log_on_the_next_day()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.9 continue wall.
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-reread-" + Guid.NewGuid().ToString("N")));
        try
        {
            RetailSecurity.Record(
                dir.FullName,
                78,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.AppendRaw(
                path,
                "retail.guarded version=" + LoadLog.Version
                    + " day=79 street=ba:street_fifthavenue number=57 type=" + BusinessTypes.ClothingStore
                    + " guards=1 shifts=1 skill=100 lockers=2 call=planted"
                    + Environment.NewLine);
            var next = RetailSecurity.Record(
                dir.FullName,
                79,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            Assert.Contains(" day=79", next);
            Assert.Contains(" guards=2", next);
            Assert.DoesNotContain(" guards=1 ", next);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_records_retail_guarded_each_day_when_cover_stays_trained()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-day-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var nextDay = RetailSecurity.Record(
                dir.FullName,
                43,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("day=42", first);
            Assert.Contains("day=43", nextDay);
            Assert.NotEqual(first, nextDay);
            Assert.Equal(2, lines.Length);
            Assert.Contains("day=42", lines[0]);
            Assert.Contains("day=43", lines[1]);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_same_day_trained_cover_does_not_duplicate_retail_guarded()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-same-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = RetailSecurity.Record(
                dir.FullName,
                69,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var again = RetailSecurity.Record(
                dir.FullName,
                69,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);

            Assert.Equal(first, again);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_jewelry_store_records_retail_guarded_on_the_next_day()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-jewel-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = RetailSecurity.Record(
                dir.FullName,
                80,
                "ba:street_fifthavenue",
                12,
                BusinessTypes.JewelryStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var nextDay = RetailSecurity.Record(
                dir.FullName,
                81,
                "ba:street_fifthavenue",
                12,
                BusinessTypes.JewelryStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);

            Assert.Contains("day=80", first);
            Assert.Contains("type=ba:businesstype_jewelrystore", first);
            Assert.Contains("day=81", nextDay);
            Assert.Equal(2, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Length);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_trained_cover_then_daily_retail_guarded_lines()
    {
        // Chain: trained cover → retail.guarded day 42 → retail.guarded day 43
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-guard-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            Assert.True(RetailSecurity.ShouldRecord(
                BusinessTypes.ClothingStore,
                stage: 2,
                guardsOnOpenShifts: 2,
                minSkill: RetailSecurity.TrainingTarget));
            var day42 = RetailSecurity.Record(
                dir.FullName,
                42,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var day43 = RetailSecurity.Record(
                dir.FullName,
                43,
                "ba:street_fifthavenue",
                57,
                BusinessTypes.ClothingStore,
                guards: 2,
                shifts: 2,
                skill: 100,
                lockers: 2,
                stage: 2);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("retail.guarded ", day42);
            Assert.Contains("day=42", day42);
            Assert.Contains("street=ba:street_fifthavenue", day42);
            Assert.Contains("number=57", day42);
            Assert.Contains("retail.guarded ", day43);
            Assert.Contains("day=43", day43);
            Assert.Equal(2, lines.Length);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void RetailSecurity_keeps_two_shifts_after_stamp_cash_drops_stage()
    {
        // Harvest: 1.25.20 cp_03 day 39. After the Competitive stamp, cash fell
        // under Stage2Cash, ReadStage returned 1, and retail.guarded wrote
        // guards=1 shifts=1 skill=45. Clothing still needs two HR-trained guards.
        Assert.Equal(1, Stage.Decide(37, 114_097.1m, 3, 3, 2, 1, 2));
        Assert.Equal(2, RetailSecurity.HoursStage(stage: 1, fitted: true));
        Assert.Equal(1, RetailSecurity.HoursStage(stage: 1, fitted: false));
        Assert.Equal(2, RetailSecurity.HoursStage(stage: 2, fitted: true));
        Assert.Equal(3, RetailSecurity.HoursStage(stage: 3, fitted: true));
        Assert.Equal(2, RetailSecurity.OpenShifts(
            BusinessTypes.ClothingStore,
            RetailSecurity.HoursStage(stage: 1, fitted: true)));
        Assert.Equal(2, RetailSecurity.GuardsNeeded(
            BusinessTypes.ClothingStore,
            RetailSecurity.HoursStage(stage: 1, fitted: true)));
        Assert.False(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            RetailSecurity.HoursStage(stage: 1, fitted: true),
            guardsOnOpenShifts: 1,
            minSkill: 45));
        Assert.False(RetailSecurity.ShouldRecord(
            BusinessTypes.ClothingStore,
            RetailSecurity.HoursStage(stage: 1, fitted: true),
            guardsOnOpenShifts: 1,
            minSkill: 45));
        Assert.True(RetailSecurity.ShouldRecord(
            BusinessTypes.ClothingStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 100));
    }

    [Fact]
    public void Chain_stamp_cash_drop_then_two_shift_trained_guards()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → stamp cash drop → hours stay Stage 2 → locker → guard every open shift → HR train 100
        // Winner after stamp cash falls under Stage2Cash: clothing still staffs two HR-trained guards.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.Equal(1, Stage.Decide(39, 114_097.1m, 3, 3, 2, 0, 2));
        var hoursStage = RetailSecurity.HoursStage(stage: 1, fitted: true);
        Assert.Equal(2, hoursStage);
        Assert.Equal(2, SchedulePolicy.ForBusiness(BusinessTypes.ClothingStore, hoursStage).StationShifts.Count);
        Assert.Equal(2, RetailSecurity.GuardsNeeded(BusinessTypes.ClothingStore, hoursStage));
        Assert.False(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            hoursStage,
            guardsOnOpenShifts: 1,
            minSkill: 67));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            hoursStage,
            guardsOnOpenShifts: 2,
            minSkill: RetailSecurity.TrainingTarget));
        Assert.True(RetailSecurity.ShouldRecord(
            BusinessTypes.ClothingStore,
            hoursStage,
            guardsOnOpenShifts: 2,
            minSkill: 100));
        Assert.True(RetailSecurity.HoldClosedUntilCovered(
            BusinessTypes.ClothingStore,
            fitted: true,
            covered: false));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_interior_100_then_guard_every_open_shift_then_hr_train()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → hire guard at skill floor 50 → HR train 100
        // Winner after interior 100: clothing needs a guard even at theft 0. Gift-shop theft gate stays. Stage 2 clothing is 08–22, two shifts, two HR-trained guards.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Ready(hubTyped: true));
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.True(RetailFlagship.HoldClosed(
            BusinessTypes.ClothingStore,
            "M1",
            75,
            temporarilyClosed: true));
        Assert.True(RetailSecurity.NeedsGuard(RetailFlagship.Type));
        Assert.False(RetailSecurity.NeedsGuard(BusinessTypes.GiftShop));

        var hours = SchedulePolicy.ForBusiness(RetailFlagship.Type, stage: 2);
        Assert.Equal(2, hours.StationShifts.Count);
        Assert.Equal(hours.StationShifts.Count, RetailSecurity.OpenShifts(RetailFlagship.Type, stage: 2));
        Assert.Equal(2, RetailSecurity.GuardsNeeded(RetailFlagship.Type, stage: 2));
        Assert.Equal(50f, AgencyHire.SkillFloor(RetailSecurity.Skill));
        Assert.False(RetailSecurity.NeedsLocker(RetailFlagship.Type, lockerCount: 2, stage: 2));
        Assert.True(RetailSecurity.NeedsLocker(RetailFlagship.Type, lockerCount: 0, stage: 2));
        Assert.False(RetailSecurity.Covered(
            RetailFlagship.Type,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 98));
        Assert.True(RetailSecurity.Covered(
            RetailFlagship.Type,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: RetailSecurity.TrainingTarget));
        Assert.Equal(100, HrStaff.TrainingTarget);
        Assert.True(RetailSecurity.HoldClosedUntilCovered(
            RetailFlagship.Type,
            fitted: true,
            covered: false));
        Assert.False(RetailSecurity.HoldClosedUntilCovered(
            RetailFlagship.Type,
            fitted: true,
            covered: true));
        Assert.True(RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen: false));
        Assert.True(RetailSecurity.ShouldOpenDoors(
            RetailFlagship.Type,
            fitted: true,
            covered: true));
        Assert.Equal(
            "Controllers.SecurityGuardLockerController.AssignEmployee",
            GameApi.Live().Call("guard"));
        var line = RetailSecurity.Record(
            "",
            42,
            "ba:street_fifthavenue",
            57,
            RetailFlagship.Type,
            guards: 2,
            shifts: 2,
            skill: 100,
            lockers: 2,
            stage: 2);
        Assert.Contains("retail.guarded ", line);
        Assert.Contains("skill=100", line);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_unfitted_flagship_does_not_staff_guards()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → HR train 100
        // Winner while interior is still 83: hold the guard cover. Fitted 100 is the next gate.
        WinRun.ClearPending();
        Assert.False(RetailFlagship.Fitted("M1", 12, 83));
        Assert.True(RetailFlagship.NeedsFinish(83));
        Assert.False(RetailSecurity.Ready(fitted: false));
        Assert.True(RetailSecurity.Ready(fitted: true));
        Assert.True(RetailSecurity.HoldClosedUntilCovered(
            BusinessTypes.ClothingStore,
            fitted: false,
            covered: false));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_jewelry_interior_100_then_guard_every_open_shift()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → HR train 100
        // Winner on a jewelry M1 after interior 100: same two-shift HR-trained guard cover as clothing. Electronics uses that cover too when a store exists.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.JewelryStore));
        var hours = SchedulePolicy.ForBusiness(BusinessTypes.JewelryStore, stage: 2);
        Assert.Equal(2, hours.StationShifts.Count);
        Assert.Equal(2, RetailSecurity.GuardsNeeded(BusinessTypes.JewelryStore, stage: 2));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.JewelryStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: RetailSecurity.TrainingTarget));
        Assert.True(RetailSecurity.NeedsGuard(BusinessTypes.ElectronicsStore));
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.ElectronicsStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 100));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_rent_closed_days_then_stage_two_hours_then_two_guard_shifts_then_open()
    {
        // Chain: interior 100 → rent-default closed days → Stage 2 08–22 open days → locker → guard every open shift → HR train 100 → doors open
        // Winner after interior 100: closed rent days must open before the 8–15 seat can stick, then two trained shifts open the flagship.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.True(RetailSecurity.Ready(fitted: true));
        Assert.True(RetailSecurity.NeedsOpenDays(fitted: true, anyDayOpen: false));
        var hours = SchedulePolicy.ForBusiness(RetailFlagship.Type, stage: 2);
        Assert.True(hours.IsDayOpen(0));
        Assert.Equal(2, hours.StationShifts.Count);
        Assert.Equal(2, RetailSecurity.GuardsNeeded(RetailFlagship.Type, stage: 2));
        Assert.False(RetailSecurity.Covered(
            RetailFlagship.Type,
            stage: 2,
            guardsOnOpenShifts: 1,
            minSkill: 100));
        Assert.True(RetailSecurity.HoldClosedUntilCovered(
            RetailFlagship.Type,
            fitted: true,
            covered: false));
        Assert.True(RetailSecurity.Covered(
            RetailFlagship.Type,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: RetailSecurity.TrainingTarget));
        Assert.True(RetailSecurity.ShouldOpenDoors(
            RetailFlagship.Type,
            fitted: true,
            covered: true));
        Assert.False(RetailSecurity.HoldClosedUntilCovered(
            RetailFlagship.Type,
            fitted: true,
            covered: true));
        WinRun.ClearPending();
    }
}
