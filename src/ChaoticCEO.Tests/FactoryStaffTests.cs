using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class FactoryStaffTests
{
    [Fact]
    public void FactoryStaff_opens_seven_days_from_midnight_to_midnight()
    {
        Assert.Equal(0, FactoryStaff.OpenHour);
        Assert.Equal(24, FactoryStaff.CloseHour);
        Assert.Equal(7, FactoryStaff.OpenDays);
        Assert.True(FactoryStaff.NeedsHours(factoryFitted: true, hoursOpen: false));
        Assert.False(FactoryStaff.NeedsHours(factoryFitted: false, hoursOpen: false));
        Assert.False(FactoryStaff.NeedsHours(factoryFitted: true, hoursOpen: true));
        Assert.True(FactoryStaff.HoursOpen(openDays: 7, openHour: 0, closeHour: 24, temporarilyClosed: false));
        Assert.False(FactoryStaff.HoursOpen(openDays: 0, openHour: 8, closeHour: 16, temporarilyClosed: false));
        Assert.False(FactoryStaff.HoursOpen(openDays: 7, openHour: 0, closeHour: 24, temporarilyClosed: true));
        Assert.NotEqual(8, FactoryStaff.OpenHour);
        Assert.NotEqual(16, FactoryStaff.CloseHour);
    }

    [Fact]
    public void FactoryStaff_covers_one_jewelry_station_with_four_six_hour_shifts()
    {
        var windows = FactoryStaff.StationWindows();
        Assert.Equal(4, windows.Length);
        Assert.Equal(4, FactoryStaff.WorkersPerStation);
        Assert.Equal(6, FactoryStaff.ShiftHours);
        Assert.Equal(42, FactoryStaff.WeeklyHours);
        Assert.Equal(0, windows[0].StartHour);
        Assert.Equal(6, windows[0].EndHour);
        Assert.Equal(6, windows[1].StartHour);
        Assert.Equal(12, windows[1].EndHour);
        Assert.Equal(12, windows[2].StartHour);
        Assert.Equal(18, windows[2].EndHour);
        Assert.Equal(18, windows[3].StartHour);
        Assert.Equal(24, windows[3].EndHour);
        Assert.Equal(6, windows[0].DailyHours);
        Assert.Equal(42, windows[0].DailyHours * 7);
        Assert.True(FactoryStaff.Covered(workers: 4, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.Covered(workers: 3, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.Equal("ba:skill_factoryworker", FactoryStaff.Skill);
        Assert.Equal("Helpers.EmployeeHelper.HireCandidate", FactoryStaff.HireCall);
        Assert.Equal("ScheduleDay.AddWorkShift", FactoryStaff.ShiftCall);
    }

    [Fact]
    public void FactoryStaff_rejects_eight_hour_and_twenty_four_hour_cover()
    {
        Assert.False(FactoryStaff.Covered(workers: 3, shiftHours: 8, weeklyHours: 56, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.Covered(workers: 1, shiftHours: 24, weeklyHours: 168, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.Covered(workers: 4, shiftHours: 8, weeklyHours: 56, openHour: 0, closeHour: 24));
        Assert.True(FactoryStaff.LegalShift(startHour: 0, endHour: 6));
        Assert.True(FactoryStaff.LegalShift(startHour: 18, endHour: 24));
        Assert.False(FactoryStaff.LegalShift(startHour: 0, endHour: 24));
        Assert.False(FactoryStaff.LegalShift(startHour: 0, endHour: 8));
        Assert.True(FactoryStaff.WeeklyHours <= 50);
        Assert.True(FactoryStaff.WeeklyHours >= 30);
        Assert.True(FactoryStaff.WeeklyHours > 40);
    }

    [Fact]
    public void FactoryStaff_holds_until_the_jewelry_stamp_and_pier_7_are_ready()
    {
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: false, rawBound: false));
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: false));
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: false, rawBound: true));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 4));
        Assert.True(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 3));
        Assert.True(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 0));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: false, seated: 0));
    }

    [Fact]
    public void FactoryStaff_skill_curve_jewelry_is_15_22_30()
    {
        Assert.Equal(15, FactoryStaff.ScaledOutput(0f));
        Assert.Equal(22, FactoryStaff.ScaledOutput(50f));
        Assert.Equal(30, FactoryStaff.ScaledOutput(100f));
        Assert.Equal(15, FactoryStaff.ScaledOutput(0f, recipeAmount: 30));
        Assert.Equal(30, FactoryStaff.JewelryRecipeOutput);
        Assert.Equal("ba:itemname_expensivejewelry", FactoryStaff.JewelryItem);
        Assert.NotEqual(FactoryStaff.ScaledOutput(0f), FactoryStaff.ScaledOutput(100f));
        Assert.True(FactoryStaff.ScaledOutput(100f) > FactoryStaff.ScaledOutput(50f));
        Assert.True(FactoryStaff.ScaledOutput(50f) > FactoryStaff.ScaledOutput(0f));
    }

    [Fact]
    public void FactoryStaff_binds_workers_to_hr_training_target_100()
    {
        Assert.Equal(100, FactoryStaff.TrainingTarget);
        Assert.Equal(HrStaff.TrainingTarget, FactoryStaff.TrainingTarget);
        Assert.True(FactoryStaff.HrBound(bound: 4, trainingTarget: 100));
        Assert.False(FactoryStaff.HrBound(bound: 3, trainingTarget: 100));
        Assert.False(FactoryStaff.HrBound(bound: 4, trainingTarget: 50));
        Assert.Equal("Buildings.Office.Headquarters.HrManagerPlan.TrainEmployees", FactoryStaff.TrainCall);
        Assert.Equal("HrManagerPlan.assignedEmployees", FactoryStaff.BindCall);
    }

    [Fact]
    public void FactoryStaff_units_produced_need_cover_raws_and_an_open_factory()
    {
        Assert.False(FactoryStaff.CanProduce(staffed: false, hoursOpen: true, rawsOnHand: 30));
        Assert.False(FactoryStaff.CanProduce(staffed: true, hoursOpen: false, rawsOnHand: 30));
        Assert.False(FactoryStaff.CanProduce(staffed: true, hoursOpen: true, rawsOnHand: 0));
        Assert.True(FactoryStaff.CanProduce(staffed: true, hoursOpen: true, rawsOnHand: 30));
        Assert.False(FactoryStaff.Produced(units: 0));
        Assert.True(FactoryStaff.Produced(units: 15));
        Assert.Equal(
            "Helpers.BuildingHelper.CountResourcesInPallets",
            FactoryStaff.ProduceCall);
    }

    [Fact]
    public void FactoryStaff_line_names_the_247_cover_and_hr_bind()
    {
        var line = FactoryStaff.Line(
            day: 78,
            street: "ba:street_fourthstreet",
            number: 46,
            workers: 4,
            shifts: 4,
            hours: "0-24",
            weekly: 42,
            bound: 4,
            target: 100);
        Assert.Contains("factory.staffed version=" + LoadLog.Version, line);
        Assert.Contains("day=78", line);
        Assert.Contains("street=ba:street_fourthstreet", line);
        Assert.Contains("number=46", line);
        Assert.Contains("workers=4", line);
        Assert.Contains("shifts=4", line);
        Assert.Contains("hours=0-24", line);
        Assert.Contains("weekly=42", line);
        Assert.Contains("bound=4", line);
        Assert.Contains("target=100", line);
        Assert.Contains("skill=ba:skill_factoryworker", line);
        Assert.Contains("call=ScheduleDay.AddWorkShift", line);

        var produced = FactoryStaff.ProducedLine(
            day: 81,
            street: "ba:street_fourthstreet",
            number: 46,
            units: 22,
            skill: 50);
        Assert.Contains("factory.produced version=" + LoadLog.Version, produced);
        Assert.Contains("units=22", produced);
        Assert.Contains("skill=50", produced);
        Assert.Contains("item=ba:itemname_expensivejewelry", produced);
        Assert.Contains("call=Helpers.BuildingHelper.CountResourcesInPallets", produced);
    }

    [Fact]
    public void FactoryStaff_already_staffed_factory_does_not_hire_again()
    {
        Assert.True(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 4));
        Assert.False(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 0,
            trainingTarget: 100));
        Assert.False(FactoryStaff.Staffed(
            hoursOpen: false,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
    }

    [Fact]
    public void FactoryStaff_hires_anderson_factory_workers_at_the_cheap_floor()
    {
        Assert.Equal("ba:skill_factoryworker", FactoryStaff.Skill);
        Assert.False(AgencyHire.UsesWorkforce(FactoryStaff.Skill));
        Assert.False(AgencyHire.HqRole(FactoryStaff.Skill));
        Assert.Equal(20f, AgencyHire.SkillFloor(FactoryStaff.Skill));
        Assert.NotEqual(50f, AgencyHire.SkillFloor(FactoryStaff.Skill));
        Assert.True(AgencyHire.FullTimeOnly(FactoryStaff.Skill));
        Assert.Equal("anderson", AgencyHire.Anderson);
    }

    [Fact]
    public void FactoryStaff_game_api_records_the_live_247_staffing()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.6a.4", note);
        Assert.Contains("ba:skill_factoryworker", note);
        Assert.Contains("ScheduleDay.AddWorkShift", note);
        Assert.Contains("OpeningHourSlot(0, 24)", note);
        Assert.Contains("4 FT", note);
        Assert.Contains("42h", note);
        Assert.Contains("trainingTarget", note);
        Assert.Contains("factory.staffed", note);
        Assert.Contains("factory.produced", note);
        Assert.Contains("GetScaledOutputAmount", note);
        Assert.Contains("jewelry 15", note);
        Assert.Contains("jewelry 30", note);
        var live = GameApi.Live();
        Assert.Equal(
            "Helpers.EmployeeHelper.HireCandidate+ScheduleDay.AddWorkShift+Buildings.Office.Headquarters.HrManagerPlan.TrainEmployees",
            live.Call("factory staffing"));
        Assert.NotEqual(
            "Items.SpecialItems.FactoryAssemblyMachineController.AssignEmployee",
            live.Call("factory staffing"));
    }

    [Fact]
    public void Chain_machines_then_247_shifts_then_hr_train_then_units_produced()
    {
        // Chain: machines → 24/7 shifts → HR train 100% → units produced
        // Winner after the jewelry stamp and Pier 7 bind: four 6h factory-worker shifts covering 0-24. An 8h cutter stays rejected.
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.True(PurchasingStaff.FactoryRawReady(
            new[] { new PurchasingBind("ba:street_pier", 7, "pa-5") }));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
        Assert.True(FactoryStaff.NeedsHours(factoryFitted: true, hoursOpen: false));
        Assert.True(FactoryStaff.HoursOpen(openDays: 7, openHour: 0, closeHour: 24, temporarilyClosed: false));

        var windows = FactoryStaff.StationWindows();
        Assert.Equal(4, windows.Length);
        Assert.True(FactoryStaff.Covered(workers: 4, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.Covered(workers: 3, shiftHours: 8, weeklyHours: 56, openHour: 0, closeHour: 24));
        Assert.True(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 0));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: true, seated: 4));

        Assert.True(FactoryStaff.HrBound(bound: 4, trainingTarget: FactoryStaff.TrainingTarget));
        Assert.Equal(100, FactoryStaff.TrainingTarget);
        Assert.True(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
        Assert.Contains("factory.staffed", FactoryStaff.Line(78, "ba:street_fourthstreet", 46, 4, 4, "0-24", 42, 4, 100));

        Assert.Equal(15, FactoryStaff.ScaledOutput(0f));
        Assert.Equal(22, FactoryStaff.ScaledOutput(50f));
        Assert.Equal(30, FactoryStaff.ScaledOutput(100f));
        Assert.True(FactoryStaff.CanProduce(staffed: true, hoursOpen: true, rawsOnHand: 30));
        Assert.True(FactoryStaff.Produced(units: 15));
        Assert.Contains("factory.produced", FactoryStaff.ProducedLine(81, "ba:street_fourthstreet", 46, 15, 0));
    }

    [Fact]
    public void Chain_unfitted_factory_never_reaches_247_shifts()
    {
        // Chain: machines → 24/7 shifts → HR train 100% → units produced
        // Winner before the jewelry stamp: hold. Shifts do not write on an empty factory.
        Assert.False(FactoryFit.Fitted("I1", palletCount: 0, jewelryCount: 0, expensiveCount: 0));
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: false, rawBound: false));
        Assert.False(FactoryStaff.NeedsHours(factoryFitted: false, hoursOpen: false));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: false, rawBound: false, seated: 0));
        Assert.False(FactoryStaff.CanProduce(staffed: false, hoursOpen: false, rawsOnHand: 0));
        Assert.False(FactoryStaff.Produced(units: 0));
    }

    [Fact]
    public void Chain_pier_7_unbound_holds_the_factory_hire()
    {
        // Chain: machines → 24/7 shifts → HR train 100% → units produced
        // Winner when the stamp is live and Pier 7 is still open: hold the hire. Raw bind wins.
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: false));
        Assert.False(FactoryStaff.ShouldHire(factoryFitted: true, rawBound: false, seated: 0));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
    }

    [Fact]
    public void Chain_eight_hour_cutter_loses_to_four_six_hour_factory_shifts()
    {
        // Chain: machines → 24/7 shifts → HR train 100% → units produced
        // Winner when both covers fill 0-24: 4 FT × 6h = 42h. The 8h cutter is 56h Critical.
        Assert.True(FactoryStaff.Covered(workers: 4, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.Covered(workers: 3, shiftHours: 8, weeklyHours: 56, openHour: 0, closeHour: 24));
        Assert.False(FactoryStaff.LegalShift(startHour: 0, endHour: 8));
        Assert.True(FactoryStaff.LegalShift(startHour: 0, endHour: 6));
        Assert.Equal(42, FactoryStaff.WeeklyHours);
        Assert.NotEqual(56, FactoryStaff.WeeklyHours);
        Assert.True(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
        Assert.False(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 3,
            shiftHours: 8,
            weeklyHours: 56,
            bound: 3,
            trainingTarget: 100));
    }

    [Fact]
    public void Chain_reset_schedule_8_to_16_loses_to_factory_0_to_24()
    {
        // Chain: machines → 24/7 shifts → HR train 100% → units produced
        // Winner after RentBuilding ResetScheduleDays: factory 0-24. Closed 8-16 never simulates.
        Assert.False(FactoryStaff.HoursOpen(openDays: 0, openHour: 8, closeHour: 16, temporarilyClosed: false));
        Assert.True(FactoryStaff.NeedsHours(factoryFitted: true, hoursOpen: false));
        Assert.True(FactoryStaff.HoursOpen(openDays: 7, openHour: 0, closeHour: 24, temporarilyClosed: false));
        Assert.False(FactoryStaff.CanProduce(staffed: true, hoursOpen: false, rawsOnHand: 30));
        Assert.True(FactoryStaff.CanProduce(staffed: true, hoursOpen: true, rawsOnHand: 30));
        Assert.Equal(0, FactoryStaff.OpenHour);
        Assert.Equal(24, FactoryStaff.CloseHour);
        Assert.NotEqual(8, FactoryStaff.OpenHour);
    }

    [Fact]
    public void Chain_jewelry_stamp_then_pier_7_then_247_staff_then_units()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → HR train 100% → units produced
        // Winner after Pier 7 binds: factory staffing. Hub connect stays 10.6a.5.
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.True(PurchasingStaff.FactoryRawReady(
            new[] { new PurchasingBind("ba:street_pier", 7, "pa-5") }));
        Assert.False(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: false));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
        Assert.True(FactoryStaff.NeedsHours(factoryFitted: true, hoursOpen: false));
        Assert.True(FactoryStaff.Covered(workers: 4, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.True(FactoryStaff.HrBound(bound: 4, trainingTarget: 100));
        Assert.True(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
        Assert.Equal(30, FactoryStaff.ScaledOutput(100f));
        Assert.True(FactoryStaff.Produced(units: 30));
        Assert.Contains("factory.produced", FactoryStaff.ProducedLine(82, "ba:street_fourthstreet", 46, 30, 100));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }
}
