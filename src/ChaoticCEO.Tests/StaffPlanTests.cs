using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class HrPlanWriteTests
{
    [Fact]
    public void HrPlanWrite_writes_hr_training_target_and_sick_cover()
    {
        var api = GameApi.Live();
        var pick = HrPlanWrite.WriteHr(
            hrSeated: true,
            planId: "plan-hr-1",
            trainingTarget: 50,
            replaceAbsent: false,
            api);

        Assert.True(pick.Write);
        Assert.Equal("hr", pick.Kind);
        Assert.Equal("plan-hr-1", pick.PlanId);
        Assert.Equal(HrStaff.TrainingTarget, pick.TrainingTarget);
        Assert.Equal(100, pick.TrainingTarget);
        Assert.True(pick.ReplaceAbsent);
        Assert.Equal("write", pick.Reason);
        Assert.Equal(HrPlanWrite.HrWriteCall, pick.Call);
        Assert.Equal(pick.Call, api.Call("staff plan write"));
        Assert.NotEqual(api.Call("price"), pick.Call);
        Assert.NotEqual("Buildings.Office.Headquarters.PricingManagerPlan.SetPrice", pick.Call);
        Assert.False(PricingStaff.UseNativePricingManager);
    }

    [Fact]
    public void HrPlanWrite_writes_headhunter_recruit_target_and_auto_replace()
    {
        var api = GameApi.Live();
        var pick = HrPlanWrite.WriteHunt(
            hunterBound: true,
            planId: "plan-hh-1",
            autoReplace: false,
            dealbreakers: 2,
            skillTarget: 10,
            api);

        Assert.True(pick.Write);
        Assert.Equal("headhunter", pick.Kind);
        Assert.Equal("plan-hh-1", pick.PlanId);
        Assert.True(pick.AutoReplace);
        Assert.Equal(0, pick.Dealbreakers);
        Assert.Equal((int)HeadhunterStaff.MinSkill, pick.SkillTarget);
        Assert.Equal(HrPlanWrite.HuntWriteCall, pick.Call);
        Assert.Equal(pick.Call, api.Call("headhunter plan write"));
        Assert.NotEqual(api.Call("staff plan write"), pick.Call);
    }

    [Fact]
    public void HrPlanWrite_skips_a_blank_plan_and_an_unseated_manager()
    {
        var api = GameApi.Live();
        var unseated = HrPlanWrite.WriteHr(false, "plan-hr-1", 50, false, api);
        var blank = HrPlanWrite.WriteHr(true, "", 50, false, api);
        var noCall = HrPlanWrite.WriteHr(true, "plan-hr-1", 50, false, api: null);
        var unbound = HrPlanWrite.WriteHunt(false, "plan-hh-1", false, 2, 10, api);

        Assert.False(unseated.Write);
        Assert.Equal("unseated", unseated.Reason);
        Assert.False(blank.Write);
        Assert.Equal("blank", blank.Reason);
        Assert.False(noCall.Write);
        Assert.False(unbound.Write);
        Assert.Equal("unbound", unbound.Reason);
    }

    [Fact]
    public void HrPlanWrite_records_one_planned_line()
    {
        var api = GameApi.Live();
        var pick = HrPlanWrite.WriteHr(true, "plan-hr-1", 50, false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-staff-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = HrPlanWrite.Record(dir.FullName, pick, 18);
            var again = HrPlanWrite.Record(dir.FullName, pick, 18);

            Assert.Equal(
                "staff.planned version=" + LoadLog.Version
                    + " day=18 kind=hr plan=plan-hr-1 target=100 replace=true"
                    + " call=" + pick.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("staff.planned ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_hr_seated_then_staff_plan_write()
    {
        // Chain: hr seated → staff plan write
        var health = new System.Collections.Generic.List<StoreHealth>
        {
            new StoreHealth(true, true, true, true, true, "ba:street_third_54", 3),
            new StoreHealth(true, true, true, true, true, "ba:street_seventhavenue 26", 3),
        };
        var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
        var lot = HqGate.PickOfficeLot(
            new System.Collections.Generic.List<SiteCandidate>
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
            person: new HrPerson("hr-1", 10f, candidate: true),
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
        var write = HrPlanWrite.WriteHr(
            hrSeated: seated.StartsWith("hr.seated ") && Field(seated, "shift") == "1",
            planId: "plan-" + employee,
            trainingTarget: 50,
            replaceAbsent: false,
            api);
        var hunt = HrPlanWrite.WriteHunt(
            hunterBound: true,
            planId: "plan-hh-1",
            autoReplace: false,
            dealbreakers: 1,
            skillTarget: 10,
            api);

        Assert.True(stage2);
        Assert.Equal(HrStep.Hire, hire.Step);
        Assert.Equal("hr-1", employee);
        Assert.StartsWith("hr.seated ", seated);
        Assert.True(write.Write);
        Assert.Equal(100, write.TrainingTarget);
        Assert.True(write.ReplaceAbsent);
        Assert.Equal(api.Call("staff plan write"), write.Call);
        Assert.True(hunt.Write);
        Assert.True(hunt.AutoReplace);
        Assert.Equal(0, hunt.Dealbreakers);
        Assert.Equal(api.Call("headhunter plan write"), hunt.Call);
        Assert.NotEqual(api.Call("price"), write.Call);
        Assert.False(PricingStaff.UseNativePricingManager);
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
