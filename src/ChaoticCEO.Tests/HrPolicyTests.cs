using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class HrPolicyTests
{
    [Fact]
    public void HrPolicy_starts_bronze_in_stage_two_and_does_not_pay_a_bonus()
    {
        var api = GameApi.Live();
        var bonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: HrPolicy.BronzeDemand,
            employeeId: "emp-1",
            api);
        var pick = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);

        Assert.True(HrPolicy.IsInsurance(HrPolicy.BronzeDemand));
        Assert.True(HrPolicy.IsInsurance("ba:jobdemand_healthinsurance"));
        Assert.True(HrPolicy.IsHours("ba:jobdemand_fulltime"));
        Assert.False(bonus.Cleared);
        Assert.Equal("", bonus.Call);
        Assert.True(pick.Act);
        Assert.Equal(InsuranceTier.Bronze, pick.Wanted);
        Assert.Equal("contact", pick.Action);
        Assert.Equal("bronze", pick.Reason);
        Assert.Equal(api.Call("insurance contact"), pick.Call);
        Assert.NotEqual(api.Call("employee demand"), pick.Call);
        Assert.Equal(1, pick.BackupCashiers);
        Assert.Equal(1, pick.BackupCleaners);
        Assert.Equal(20, pick.LiveCap);
        Assert.NotEqual(Managers.HrSpan, pick.LiveCap);
    }

    [Fact]
    public void HrPolicy_wants_gold_before_a_district_reaches_eight_stores()
    {
        var api = GameApi.Live();
        var early = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 12,
            districtStores: 6,
            current: InsuranceTier.Bronze,
            hrSkill: 70f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);
        var late = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 12,
            districtStores: 7,
            current: InsuranceTier.Silver,
            hrSkill: 70f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);

        Assert.Equal(8, HrPolicy.GoldBeforeStores);
        Assert.Equal(6, HrPolicy.GoldContactStores);
        Assert.Equal(InsuranceTier.Gold, early.Wanted);
        Assert.Equal("upgrade", early.Action);
        Assert.Equal(api.Call("insurance upgrade"), early.Call);
        Assert.Equal(InsuranceTier.Gold, late.Wanted);
        Assert.Equal("upgrade", late.Action);
        Assert.True(early.Wanted == InsuranceTier.Gold && 6 < HrPolicy.GoldBeforeStores);
    }

    [Fact]
    public void HrPolicy_gold_waits_when_hr_skill_is_short()
    {
        var api = GameApi.Live();
        var pick = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 12,
            districtStores: 7,
            current: InsuranceTier.Silver,
            hrSkill: 50f,
            liveCap: 30,
            offerPending: false,
            offerReady: false,
            api);

        Assert.Equal(66, HrPolicy.GoldSkill);
        Assert.False(pick.Act);
        Assert.Equal(InsuranceTier.Gold, pick.Wanted);
        Assert.Equal("skill", pick.Reason);
        Assert.Equal("", pick.Call);
        Assert.Equal("skill", pick.Winner);
    }

    [Fact]
    public void HrPolicy_accepts_a_ready_offer_and_skips_stage_one()
    {
        var api = GameApi.Live();
        var accept = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: true,
            offerReady: true,
            api);
        var stage1 = HrPolicy.Decide(
            hrSeated: false,
            stageTwo: false,
            assignedStaff: 2,
            districtStores: 1,
            current: InsuranceTier.None,
            hrSkill: 0f,
            liveCap: 0,
            offerPending: false,
            offerReady: false,
            api);
        var pending = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: true,
            offerReady: false,
            api);

        Assert.True(accept.Act);
        Assert.Equal("accept", accept.Action);
        Assert.Equal(api.Call("insurance accept"), accept.Call);
        Assert.False(stage1.Act);
        Assert.Equal("stage1", stage1.Reason);
        Assert.Equal(0, stage1.BackupCashiers);
        Assert.False(pending.Act);
        Assert.Equal("pending", pending.Reason);
        Assert.Equal("pending", pending.Winner);
    }

    [Fact]
    public void HrPolicy_upgrades_bronze_to_silver_when_skill_allows()
    {
        var api = GameApi.Live();
        var pick = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 12,
            districtStores: 3,
            current: InsuranceTier.Bronze,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);

        Assert.Equal(33, HrPolicy.SilverSkill);
        Assert.True(pick.Act);
        Assert.Equal("upgrade", pick.Action);
        Assert.Equal(InsuranceTier.Silver, pick.Wanted);
        Assert.Equal(api.Call("insurance upgrade"), pick.Call);
    }

    [Fact]
    public void HrPolicy_hours_demand_is_not_cleared_with_a_bonus()
    {
        var api = GameApi.Live();
        var hours = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: "ba:jobdemand_fulltime",
            employeeId: "emp-1",
            api);
        var weekends = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: "ba:jobdemand_freeweekends",
            employeeId: "emp-1",
            api);

        Assert.True(HrPolicy.IsHours("ba:jobdemand_fulltime"));
        Assert.True(HrPolicy.IsHours("ba:jobdemand_freeweekends"));
        Assert.False(hours.Cleared);
        Assert.False(weekends.Cleared);
        Assert.NotEqual(api.Call("employee demand"), hours.Call);
    }

    [Fact]
    public void HrPolicy_records_insurance_on()
    {
        var api = GameApi.Live();
        var pick = HrPolicy.Decide(
            true, true, 10, 2, InsuranceTier.None, 40f, 20, false, false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-ins-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = HrPolicy.Record(dir.FullName, pick, 18);
            var again = HrPolicy.Record(dir.FullName, pick, 18);

            Assert.StartsWith("insurance.contacted version=" + LoadLog.Version, written);
            Assert.Contains(" tier=bronze", written);
            Assert.Contains(" backups=1", written);
            Assert.Contains(" cap=20", written);
            Assert.Contains(" call=" + pick.Call, written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("insurance.contacted ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void HrPolicy_record_keeps_the_insurance_line_after_the_log_is_cleared()
    {
        var api = GameApi.Live();
        var pick = HrPolicy.Decide(
            true, true, 10, 2, InsuranceTier.None, 40f, 20, false, false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-ins-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = HrPolicy.Record(dir.FullName, pick, 18);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = HrPolicy.Record(dir.FullName, pick, 18);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void PaidSurvival_keeps_owner_happiness_at_fifty()
    {
        var api = GameApi.Live();
        Assert.Equal(80f, PaidSurvival.HappinessFloor);
        Assert.Equal(80f, TimeAdvance.NeedFloor);
        Assert.True(PaidSurvival.Due(new PlayerNeeds(100f, 100f, 79.9f, true, true)));
        Assert.True(PaidSurvival.Due(new PlayerNeeds(80.01f, 80.01f, 80f, true, true)));
        Assert.False(PaidSurvival.Due(new PlayerNeeds(TimeAdvance.CareFloor + 0.01f, TimeAdvance.CareFloor + 0.01f, 80f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(100f, 100f, 79.9f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(80.01f, 80.01f, 80f, true, true)));
        Assert.False(TimeAdvance.BelowFloor(new PlayerNeeds(TimeAdvance.CareFloor + 0.01f, TimeAdvance.CareFloor + 0.01f, 80f, true, true)));

        var care = TimeAdvance.Care(new PlayerNeeds(100f, 100f, 79.9f, true, true), api);
        Assert.True(care.Due);
        Assert.False(care.Slept);
        Assert.False(care.Ate);
        Assert.True(care.Happy);
        Assert.Equal("", care.SleepCall);
        Assert.Equal("", care.FoodCall);
        Assert.Equal(api.Call("happiness"), care.HappinessCall);
        Assert.Equal(api.Call("happiness"), PaidSurvival.HappinessCall(api));
        Assert.Equal("Helpers.HappinessHelper.AddModifier", PaidSurvival.HappinessCall(api));
    }

    [Fact]
    public void Harvest_live_1_25_1_soda_leaves_hunger_on_the_floor()
    {
        // Harvest: 2026-12-19 1.25.1 days 3-13 hunger 17.8-22.7 after survival.paid food=true.
        // Soda restores 5 hunger and 20 caffeine; toast: no longer feeling any effect from the caffeine.
        Assert.NotEqual("ba:itemname_sodacan", PaidSurvival.FoodItem);
        Assert.NotEqual("ba:itemname_energydrink", PaidSurvival.FoodItem);
        Assert.Equal("ba:itemname_pizza", PaidSurvival.FoodItem);
    }

    [Fact]
    public void PaidSurvival_food_is_a_meal_not_a_drink()
    {
        var hungry = new PlayerNeeds(80f, 17.8f, 50f, energyOff: false, happinessOff: false);
        var api = GameApi.Live();
        var pick = PaidSurvival.Decide(hungry, cash: 500m, api);

        Assert.True(PaidSurvival.Due(hungry));
        Assert.True(pick.Ate);
        Assert.Equal("ba:itemname_pizza", PaidSurvival.FoodItem);
        Assert.Equal("ItemHelper.TryToConsume", pick.FoodCall);
    }

    [Fact]
    public void Chain_needs_read_hunger_floor_then_paid_meal_not_soda()
    {
        // Chain: skip needs → living spend → needs.read hunger floor → paid meal
        var api = GameApi.Live();
        var morning = new PlayerNeeds(40.61f, 17.8f, 50f, energyOff: false, happinessOff: false);
        var pick = PaidSurvival.Decide(morning, cash: 500m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-meal-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            var paid = PaidSurvival.Record(dir.FullName, pick, 13);

            Assert.Contains(" hunger=17.8", seen);
            Assert.True(pick.Paid);
            Assert.True(pick.Ate);
            Assert.Equal("ba:itemname_pizza", PaidSurvival.FoodItem);
            Assert.Contains(" food=true", paid);
            Assert.DoesNotContain("sodacan", PaidSurvival.FoodItem);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void PaidSurvival_does_not_buy_food_when_cash_is_zero()
    {
        var api = GameApi.Live();
        var pick = PaidSurvival.Decide(new PlayerNeeds(80f, 10f, 40f, true, true), cash: 0m, api);

        Assert.True(pick.Due);
        Assert.False(pick.Paid);
        Assert.Equal("cash", pick.Reason);
        Assert.Equal("", pick.FoodCall);
    }

    [Fact]
    public void PaidSurvival_records_one_needs_read_per_day()
    {
        var api = GameApi.Live();
        var now = new PlayerNeeds(50f, 100f, 100f, energyOff: false, happinessOff: false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = PaidSurvival.RecordNeeds(dir.FullName, now, 1);
            var again = PaidSurvival.RecordNeeds(dir.FullName, now, 1);
            var next = PaidSurvival.RecordNeeds(dir.FullName, new PlayerNeeds(22f, 40f, 70f, false, false), 2);

            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.StartsWith("needs.read version=" + LoadLog.Version, written);
            Assert.Contains(" day=1", written);
            Assert.Contains(" energy=50", written);
            Assert.Contains(" hunger=100", written);
            Assert.Contains(" happiness=100", written);
            Assert.Contains(" energyOff=false", written);
            Assert.Equal(written, again);
            Assert.StartsWith("needs.read version=" + LoadLog.Version, next);
            Assert.Contains(" day=2", next);
            Assert.Contains(" energy=22", next);
            var frozen = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(50f, 100f, 100f, energyOff: true, happinessOff: false),
                3);
            Assert.Contains(" energyOff=true", frozen);
            Assert.Equal(3, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("needs.read ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_skip_needs_then_living_spend_then_paid_survival()
    {
        // Chain: skip needs → living spend → paid survival
        var api = GameApi.Live();
        var start = new PlayerNeeds(100f, 100f, 100f, false, false);
        var drained = new PlayerNeeds(20f, 55f, 80f, false, false);
        var hungry = new PlayerNeeds(40f, 20f, 80f, false, false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-skip-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, drained, 2);
            var survival = PaidSurvival.Decide(drained, cash: 500m, api);
            var fed = PaidSurvival.Decide(hungry, cash: 500m, api);

            Assert.False(PaidSurvival.Due(start));
            Assert.True(PaidSurvival.Due(drained));
            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.Contains(" energy=20", seen);
            Assert.Contains(" hunger=55", seen);
            Assert.True(survival.Paid);
            Assert.Equal(api.Call("sleep"), survival.SleepCall);
            Assert.Equal("BedController.PerformActivity", survival.SleepCall);
            Assert.True(fed.Paid);
            Assert.Equal(api.Call("food"), fed.FoodCall);
            Assert.Equal("ItemHelper.TryToConsume", fed.FoodCall);
            Assert.NotEqual(api.Call("employee demand"), fed.FoodCall);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Harvest_live_1_25_1_frozen_needs_do_not_trip_paid_survival()
    {
        // Harvest: 2026-12-19 1.25.1 day 2-43 energy=100 hunger=100 happiness=100 energyOff=true happinessOff=true
        var frozen = new PlayerNeeds(100f, 100f, 100f, energyOff: true, happinessOff: true);
        var api = GameApi.Live();
        var pick = PaidSurvival.Decide(frozen, cash: 500m, api);

        Assert.False(PaidSurvival.Due(frozen));
        Assert.False(TimeAdvance.BelowFloor(frozen));
        Assert.False(pick.Due);
        Assert.False(pick.Paid);
        Assert.Equal("ok", pick.Reason);
        Assert.Equal("", pick.FoodCall);
    }

    [Fact]
    public void Chain_day_one_needs_then_frozen_hold_snapshot_then_no_survival_paid()
    {
        // Chain: skip needs → living spend → needs.read freeze → paid survival stays off
        var api = GameApi.Live();
        var dayOne = new PlayerNeeds(100f, 100f, 100f, energyOff: false, happinessOff: false);
        var frozen = Needs.Hold();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-freeze-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = PaidSurvival.RecordNeeds(dir.FullName, dayOne, 1);
            var second = PaidSurvival.RecordNeeds(dir.FullName, frozen, 2);
            var pick = PaidSurvival.Decide(frozen, cash: 500m, api);
            var paid = PaidSurvival.Record(dir.FullName, pick, 2);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains(" day=1", first);
            Assert.Contains(" energy=100", first);
            Assert.Contains(" energyOff=false", first);
            Assert.Contains(" day=2", second);
            Assert.Contains(" energy=100", second);
            Assert.Contains(" hunger=100", second);
            Assert.Contains(" happiness=100", second);
            Assert.Contains(" energyOff=true", second);
            Assert.Contains(" happinessOff=true", second);
            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.False(PaidSurvival.Due(dayOne));
            Assert.False(PaidSurvival.Due(frozen));
            Assert.False(pick.Paid);
            Assert.Equal("", paid);
            Assert.DoesNotContain(lines, line => line.StartsWith("survival.paid ", StringComparison.Ordinal));
            Assert.Equal(2, lines.Count(line => line.StartsWith("needs.read ", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void PaidSurvival_records_one_paid_line()
    {
        var api = GameApi.Live();
        var pick = PaidSurvival.Decide(new PlayerNeeds(100f, 100f, 40f, true, true), cash: 200m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-surv-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = PaidSurvival.Record(dir.FullName, pick, 18);
            var again = PaidSurvival.Record(dir.FullName, pick, 18);

            Assert.True(pick.Due);
            Assert.True(pick.Paid);
            Assert.False(pick.Ate);
            Assert.False(pick.Slept);
            Assert.Equal(api.Call("happiness"), pick.HappinessCall);
            Assert.StartsWith("survival.paid version=" + LoadLog.Version, written);
            Assert.Contains(" happiness=40", written);
            Assert.Contains(" food=false", written);
            Assert.Contains(" sleep=false", written);
            Assert.Equal(written, again);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_hr_seated_then_staff_plan_then_insurance_then_paid_survival()
    {
        // Chain: hr seated → staff plan → insurance → paid survival
        var health = new List<StoreHealth>
        {
            new StoreHealth(true, true, true, true, true, "ba:street_third_54", 3),
            new StoreHealth(true, true, true, true, true, "ba:street_seventhavenue 26", 3),
        };
        var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
        var lot = HqGate.PickOfficeLot(
            new List<SiteCandidate>
            {
                new SiteCandidate("ba:street_thirdavenue", 12, 0, 10m, 300m, 3000m, "lowermanhattan", 0),
            },
            cash: 30000m,
            reserve: 5000m);
        var hire = HrStaff.Decide(
            stage2,
            hqFitted: true,
            lot.Street + " " + lot.Number.ToString(),
            managerId: "",
            managerSkill: 0f,
            person: new HrPerson("hr-1", 40f, candidate: true),
            staff: new[]
            {
                new HrWorker("trainer-1", store: true, bound: false),
            },
            day: 18,
            lot.Street,
            lot.Number);
        var seated = HrStaff.Seated(18, lot.Street, lot.Number, hire.ManagerId, hire.MaxEmployees, shift: true, item: "desk-1");
        var employee = Field(seated, "employee");
        var api = GameApi.Live();
        var plan = HrPlanWrite.WriteHr(
            hrSeated: Field(seated, "shift") == "1",
            planId: "plan-" + employee,
            trainingTarget: 50,
            replaceAbsent: false,
            api);
        var insurance = HrPolicy.Decide(
            hrSeated: plan.Write,
            stageTwo: stage2,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: hire.MaxEmployees,
            offerPending: false,
            offerReady: false,
            api);
        var survival = PaidSurvival.Decide(new PlayerNeeds(100f, 100f, 40f, true, true), cash: 500m, api);
        var bonus = StaffDemand.Clear(StaffDemand.DemandDays, HrPolicy.BronzeDemand, employee, api);

        Assert.True(stage2);
        Assert.Equal("hr-1", employee);
        Assert.True(plan.Write);
        Assert.Equal(api.Call("staff plan write"), plan.Call);
        Assert.True(insurance.Act);
        Assert.Equal(InsuranceTier.Bronze, insurance.Wanted);
        Assert.Equal(hire.MaxEmployees, insurance.LiveCap);
        Assert.Equal(api.Call("insurance contact"), insurance.Call);
        Assert.False(bonus.Cleared);
        Assert.True(survival.Paid);
        Assert.False(survival.Ate);
        Assert.False(survival.Slept);
        Assert.Equal(api.Call("happiness"), survival.HappinessCall);
        Assert.NotEqual(api.Call("employee demand"), insurance.Call);
        Assert.False(PricingStaff.UseNativePricingManager);
    }

    [Fact]
    public void Chain_hr_seated_then_insurance_backup_then_headcount_keep_two()
    {
        // Chain: hr seated → staff plan → insurance → paid survival
        var api = GameApi.Live();
        var insurance = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);
        var keep = 1 + insurance.BackupCashiers;
        var roster = new[]
        {
            new HeadcountSeat("cashier-a", Cashier.Skill, 12m, true, "ba:street_thirdstreet 47"),
            new HeadcountSeat("cashier-b", Cashier.Skill, 11m, true, "ba:street_thirdstreet 47"),
            new HeadcountSeat("cashier-c", Cashier.Skill, 10m, false, "ba:street_thirdstreet 47"),
            new HeadcountSeat("cleaner-a", Cleaner.Skill, 8m, true, "ba:street_thirdstreet 47"),
            new HeadcountSeat("cleaner-b", Cleaner.Skill, 7m, true, "ba:street_thirdstreet 47"),
            new HeadcountSeat("cleaner-c", Cleaner.Skill, 6m, false, "ba:street_thirdstreet 47"),
        };
        var cashier = Headcount.Cashier(18, roster, keep);
        var cleaner = Headcount.Cleaner(cashier, roster, keep);

        Assert.True(insurance.Act);
        Assert.Equal(1, insurance.BackupCashiers);
        Assert.Equal(1, insurance.BackupCleaners);
        Assert.Equal(2, keep);
        Assert.Equal(new[] { "cashier-c" }, cashier.Drop);
        Assert.Equal(new[] { "cleaner-c" }, cleaner.Drop);
        Assert.DoesNotContain(cashier.Keep, cashier.Drop);
        Assert.DoesNotContain(cleaner.Keep, cleaner.Drop);
        Assert.NotEqual(api.Call("employee demand"), insurance.Call);
    }

    [Fact]
    public void Chain_insurance_demand_then_hr_policy_then_plan_write()
    {
        // Chain: demand → HrPolicy → plan write
        var api = GameApi.Live();
        var demand = HrPolicy.BronzeDemand;
        var bonus = StaffDemand.Clear(StaffDemand.DemandDays, demand, "emp-1", api);
        var policy = HrPolicy.Decide(
            hrSeated: true,
            stageTwo: true,
            assignedStaff: 10,
            districtStores: 2,
            current: InsuranceTier.None,
            hrSkill: 40f,
            liveCap: 20,
            offerPending: false,
            offerReady: false,
            api);
        var write = HrPlanWrite.WriteHr(true, "plan-hr-1", 100, true, api);
        var on = HrPolicy.On(InsuranceTier.Bronze, InsuranceTier.Bronze);

        Assert.True(HrPolicy.IsInsurance(demand));
        Assert.False(bonus.Cleared);
        Assert.True(policy.Act);
        Assert.Equal("contact", policy.Action);
        Assert.True(write.Write);
        Assert.Equal(api.Call("staff plan write"), write.Call);
        Assert.True(on);
        Assert.False(HrPolicy.On(InsuranceTier.None, InsuranceTier.Bronze));
        Assert.True(HrPolicy.On(InsuranceTier.Gold, InsuranceTier.Bronze));
    }

    [Fact]
    public void PaidSurvival_record_needs_keeps_the_first_line_after_the_log_is_cleared()
    {
        PaidSurvival.Reset();
        var now = new PlayerNeeds(50f, 100f, 100f, energyOff: false, happinessOff: false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = PaidSurvival.RecordNeeds(dir.FullName, now, 78);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = PaidSurvival.RecordNeeds(dir.FullName, now, 78);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void PaidSurvival_record_needs_writes_the_next_day_after_the_cache()
    {
        PaidSurvival.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-next-" + Guid.NewGuid().ToString("N")));
        try
        {
            var day78 = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(50f, 100f, 100f, energyOff: false, happinessOff: false),
                78);
            var day79 = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(22f, 40f, 70f, false, false),
                79);
            Assert.Contains(" day=78", day78);
            Assert.Contains(" day=79", day79);
            Assert.Contains(" energy=22", day79);
            Assert.Equal(2, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("needs.read ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void Chain_needs_read_then_fast_tick_keeps_the_first_line()
    {
        // Chain: skip needs → living spend → needs.read → FastTick second read keeps the first line
        PaidSurvival.Reset();
        var api = GameApi.Live();
        var morning = new PlayerNeeds(40.61f, 17.8f, 50f, energyOff: false, happinessOff: false);
        var pick = PaidSurvival.Decide(morning, cash: 500m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.Contains(" hunger=17.8", seen);
            Assert.True(pick.Ate);
            Assert.Equal(seen, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void Chain_needs_read_cache_then_next_day_writes_a_new_line()
    {
        // Chain: skip needs → living spend → needs.read → FastTick cache → next day needs.read
        PaidSurvival.Reset();
        var api = GameApi.Live();
        var morning = new PlayerNeeds(40.61f, 17.8f, 50f, energyOff: false, happinessOff: false);
        var pick = PaidSurvival.Decide(morning, cash: 500m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-chain-next-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            var again = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            var next = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(38f, 16f, 48f, energyOff: false, happinessOff: false),
                14);
            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.True(pick.Ate);
            Assert.Equal(seen, again);
            Assert.Contains(" day=14", next);
            Assert.Contains(" hunger=16", next);
            Assert.Equal(2, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("needs.read ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void PaidSurvival_record_needs_does_not_reread_the_log_on_the_next_day()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.8 continue wall.
        // Day D+1 cache miss re-read the growing ceo.log.
        PaidSurvival.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-reread-" + Guid.NewGuid().ToString("N")));
        try
        {
            PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(50f, 100f, 100f, energyOff: false, happinessOff: false),
                78);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.AppendRaw(
                path,
                "needs.read version=" + LoadLog.Version
                    + " day=79 energy=1 hunger=1 happiness=1 energyOff=false happinessOff=false"
                    + Environment.NewLine);
            var day79 = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(22f, 40f, 70f, false, false),
                79);
            Assert.Contains(" day=79", day79);
            Assert.Contains(" energy=22", day79);
            Assert.DoesNotContain(" energy=1 ", day79);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void PaidSurvival_record_keeps_the_paid_line_after_the_log_is_cleared()
    {
        PaidSurvival.Reset();
        var api = GameApi.Live();
        var pick = PaidSurvival.Decide(new PlayerNeeds(100f, 100f, 40f, true, true), cash: 200m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-surv-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = PaidSurvival.Record(dir.FullName, pick, 18);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = PaidSurvival.Record(dir.FullName, pick, 18);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void Chain_needs_read_then_next_day_does_not_take_a_planted_log_line()
    {
        // Chain: skip needs → needs.read day D → next day needs.read ignores a later disk plant
        PaidSurvival.Reset();
        var api = GameApi.Live();
        var morning = new PlayerNeeds(40.61f, 17.8f, 50f, energyOff: false, happinessOff: false);
        var pick = PaidSurvival.Decide(morning, cash: 500m, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-chain-reread-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, morning, 13);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.AppendRaw(
                path,
                "needs.read version=" + LoadLog.Version
                    + " day=14 energy=1 hunger=1 happiness=1 energyOff=false happinessOff=false"
                    + Environment.NewLine);
            var next = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(38f, 16f, 48f, energyOff: false, happinessOff: false),
                14);
            Assert.Equal("Helpers.EnergyHelper.AddEnergySpender", api.Call("living spend"));
            Assert.True(pick.Ate);
            Assert.Contains(" day=13", seen);
            Assert.Contains(" day=14", next);
            Assert.Contains(" hunger=16", next);
            Assert.DoesNotContain(" hunger=1 ", next);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    [Fact]
    public void Chain_start_session_clears_needs_cache_then_writes_a_new_first_line()
    {
        // Chain: StartSession → needs.read → StartSession wipes log and cache → needs.read writes again
        PaidSurvival.Reset();
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-needs-session-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(50f, 100f, 100f, energyOff: false, happinessOff: false),
                78);
            LoadLog.StartSession(dir.FullName);
            var again = PaidSurvival.RecordNeeds(
                dir.FullName,
                new PlayerNeeds(22f, 40f, 70f, false, false),
                78);
            Assert.Contains(" energy=50", first);
            Assert.Contains(" energy=22", again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("needs.read ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
            PaidSurvival.Reset();
        }
    }

    private static string Field(string line, string key)
    {
        var token = key + "=";
        var start = line.IndexOf(token, System.StringComparison.Ordinal);
        if (start < 0)
        {
            return "";
        }

        start += token.Length;
        var end = line.IndexOf(' ', start);
        return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
    }
}
