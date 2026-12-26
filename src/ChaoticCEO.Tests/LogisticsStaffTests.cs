using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class LogisticsStaffTests
{
    private const string HqStreet = "ba:street_thirdavenue";
    private const int HqNumber = 12;
    private const string HqAddress = "ba:street_thirdavenue 12";
    private const string WarehouseStreet = "ba:street_twentythirdstreet";
    private const int WarehouseNumber = 11;
    private const string SecondStreet = "ba:street_sixthavenue";
    private const int SecondNumber = 12;

    [Fact]
    public void LogisticsStaff_uses_workforce_skill_and_one_manager_per_warehouse()
    {
        Assert.Equal("ba:skill_logisticsmanager", LogisticsStaff.Skill);
        Assert.True(AgencyHire.HqRole(LogisticsStaff.Skill));
        Assert.True(AgencyHire.UsesWorkforce(LogisticsStaff.Skill));
        Assert.Equal(20f, AgencyHire.SkillFloor(LogisticsStaff.Skill));
        Assert.Equal("Helpers.EmployeeHelper.HireCandidate", LogisticsStaff.HireCall);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.AddPlan",
            LogisticsStaff.PlanCreateCall);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager",
            LogisticsStaff.PlanAssignCall);
        Assert.Equal(
            "Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress",
            LogisticsStaff.WarehouseBindCall);
        Assert.False(LogisticsStaff.WritesDestinations);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            GameApi.Live().Call("delivery"));
        Assert.NotEqual(LogisticsStaff.PlanAssignCall, GameApi.Live().Call("plan assign"));
        Assert.NotEqual(LogisticsStaff.PlanCreateCall, GameApi.Live().Call("delivery"));
    }

    [Fact]
    public void Decide_holds_until_the_warehouse_hq_and_hr_are_ready()
    {
        var person = Candidate();
        Assert.Equal(LogisticsStep.None, Decide(warehouseOwned: false, person: person).Step);
        Assert.Equal(LogisticsStep.None, Decide(hqFitted: false, person: person).Step);
        Assert.Equal(LogisticsStep.None, Decide(hrReady: false, person: person).Step);
        Assert.Equal(LogisticsStep.Hire, Decide(person: person).Step);
    }

    [Fact]
    public void Decide_orders_then_hires_then_binds_one_warehouse()
    {
        var order = Decide(person: null);
        Assert.Equal(LogisticsStep.Order, order.Step);
        Assert.Equal(WarehouseStreet, order.WarehouseStreet);
        Assert.Equal(WarehouseNumber, order.WarehouseNumber);
        Assert.Equal("", order.EmployeeId);

        var hire = Decide(person: Candidate("lm-1", 22f));
        Assert.Equal(LogisticsStep.Hire, hire.Step);
        Assert.Equal("lm-1", hire.EmployeeId);
        Assert.Contains("lm.hired", hire.HiredLine);
        Assert.Contains("employee=lm-1", hire.HiredLine);
        Assert.Contains("skill=22", hire.HiredLine);
        Assert.Contains(LogisticsStaff.HireCall, hire.HiredLine);

        var bind = Decide(person: Seated("lm-1", 22f));
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.Equal("lm-1", bind.EmployeeId);
        Assert.Equal(WarehouseStreet, bind.WarehouseStreet);
        Assert.Equal(WarehouseNumber, bind.WarehouseNumber);
        Assert.Contains("warehouse.bound", bind.BoundLine);
        Assert.Contains("employee=lm-1", bind.BoundLine);
        Assert.Contains("street=" + WarehouseStreet, bind.BoundLine);
        Assert.Contains("number=" + WarehouseNumber, bind.BoundLine);
        Assert.Contains("hq=" + HqAddress, bind.BoundLine);
        Assert.Contains(LogisticsStaff.PlanAssignCall, bind.BoundLine);
        Assert.Contains(LogisticsStaff.WarehouseBindCall, bind.BoundLine);
        Assert.DoesNotContain("AddDestination", bind.BoundLine);
        Assert.False(bind.WritesDestinations);
    }

    [Fact]
    public void Decide_picks_the_lowest_unbound_warehouse_when_two_are_owned()
    {
        // Winner: 23rd Street 11 over 6th Avenue 12.
        var pick = Decide(
            person: Seated("lm-1"),
            warehouses: new[]
            {
                Warehouse(SecondStreet, SecondNumber),
                Warehouse(WarehouseStreet, WarehouseNumber),
            });
        Assert.Equal(LogisticsStep.Bind, pick.Step);
        Assert.Equal(WarehouseStreet, pick.WarehouseStreet);
        Assert.Equal(WarehouseNumber, pick.WarehouseNumber);
        Assert.NotEqual(SecondStreet, pick.WarehouseStreet);
    }

    [Fact]
    public void Decide_skips_a_factory_until_the_factory_story()
    {
        var pick = Decide(
            person: Seated("lm-1"),
            warehouses: new[]
            {
                new LogisticsWarehouse("ba:street_seventhstreet", 4, factory: true),
                Warehouse(WarehouseStreet, WarehouseNumber),
            });
        Assert.Equal(WarehouseNumber, pick.WarehouseNumber);
        Assert.NotEqual(4, pick.WarehouseNumber);
    }

    [Fact]
    public void Decide_refuses_a_logistics_manager_already_bound_to_another_warehouse()
    {
        var pick = Decide(
            person: Seated("lm-1"),
            warehouses: TwoWarehouses(),
            binds: new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1") });
        Assert.Equal(LogisticsStep.Order, pick.Step);
        Assert.Equal(SecondStreet, pick.WarehouseStreet);
        Assert.Equal(SecondNumber, pick.WarehouseNumber);
        Assert.Equal("", pick.EmployeeId);
    }

    [Fact]
    public void Decide_fills_an_unassigned_plan_before_opening_a_new_warehouse()
    {
        var pick = Decide(
            person: Seated("lm-2"),
            warehouses: TwoWarehouses(),
            binds: new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "") });
        Assert.Equal(LogisticsStep.Bind, pick.Step);
        Assert.Equal("lm-2", pick.EmployeeId);
        Assert.Equal(WarehouseStreet, pick.WarehouseStreet);
        Assert.Equal(WarehouseNumber, pick.WarehouseNumber);
    }

    [Fact]
    public void Decide_seats_a_hired_manager_before_assigning_the_plan()
    {
        var pick = Decide(person: new LogisticsPerson("lm-1", 22f, candidate: false, seated: false));
        Assert.Equal(LogisticsStep.Hire, pick.Step);
        Assert.Equal("lm-1", pick.EmployeeId);
        Assert.Equal("", pick.BoundLine);
    }

    [Fact]
    public void Decide_holds_when_only_a_factory_is_listed()
    {
        var pick = Decide(
            person: Seated("lm-1"),
            warehouses: new[] { new LogisticsWarehouse("ba:street_seventhstreet", 4, factory: true) });
        Assert.Equal(LogisticsStep.None, pick.Step);
        Assert.Equal("", pick.EmployeeId);
        Assert.True(LogisticsStaff.WarehousesReady(
            new[] { new LogisticsWarehouse("ba:street_seventhstreet", 4, factory: true) },
            System.Array.Empty<LogisticsBind>()));
    }

    [Fact]
    public void Bound_is_true_only_when_a_plan_has_a_manager_and_a_warehouse()
    {
        Assert.False(LogisticsStaff.WarehouseBound(null));
        Assert.False(LogisticsStaff.WarehouseBound(new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "") }));
        Assert.False(LogisticsStaff.WarehouseBound(new[] { new LogisticsBind("", 0, "lm-1") }));
        Assert.True(LogisticsStaff.WarehouseBound(new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1") }));
    }

    [Fact]
    public void AssignDecide_holds_hire_and_order_until_the_manager_is_seated()
    {
        Assert.Equal(LogisticsStep.Hire, Decide(person: Candidate()).Step);
        Assert.Equal(LogisticsStep.None, AssignDecide(person: Candidate()).Step);
        Assert.Equal(LogisticsStep.Order, Decide(person: null).Step);
        Assert.Equal(LogisticsStep.None, AssignDecide(person: null).Step);
        Assert.Equal(LogisticsStep.Bind, AssignDecide(person: Seated()).Step);
        Assert.Equal(WarehouseStreet, AssignDecide(person: Seated()).WarehouseStreet);
        Assert.Equal(LogisticsStep.None, AssignDecide(
            person: Seated(),
            binds: new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1") }).Step);
    }

    [Fact]
    public void ReadyDue_writes_lm_ready_once_per_day()
    {
        Assert.True(LogisticsStaff.ReadyDue(21, lastReadyDay: 0));
        Assert.False(LogisticsStaff.ReadyDue(21, lastReadyDay: 21));
        Assert.True(LogisticsStaff.ReadyDue(22, lastReadyDay: 21));
    }

    [Fact]
    public void HoldSteady_skips_the_hr_tick_after_the_warehouse_is_bound()
    {
        Assert.True(LogisticsStaff.HoldSteady(warehousesReady: true, unseated: false));
        Assert.False(LogisticsStaff.HoldSteady(warehousesReady: true, unseated: true));
        Assert.False(LogisticsStaff.HoldSteady(warehousesReady: false, unseated: false));
    }

    [Fact]
    public void LogisticsStaff_hq_full_time_window_is_weekday_eight_to_sixteen()
    {
        Assert.True(AgencyHire.FullTimeOnly(LogisticsStaff.Skill));
        Assert.Equal(8, LogisticsStaff.HqFromHour);
        Assert.Equal(16, LogisticsStaff.HqToHour);
        Assert.Equal(5, LogisticsStaff.HqOpenDays);
        Assert.Equal(40, LogisticsStaff.WeeklyHours(LogisticsStaff.HqOpenDays, LogisticsStaff.HqFromHour, LogisticsStaff.HqToHour));
        Assert.Equal(45, LogisticsStaff.WeeklyHours(5, 8, 17));
        Assert.True(LogisticsStaff.FullTimeMet(40));
        Assert.False(LogisticsStaff.FullTimeMet(24));
        Assert.False(LogisticsStaff.FullTimeMet(45));
        Assert.True(LogisticsStaff.NeedsHourRepair(24));
        Assert.True(LogisticsStaff.NeedsHourRepair(45));
        Assert.False(LogisticsStaff.NeedsHourRepair(40));
        var bonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: AgencyHire.FullTimeDemand,
            employeeId: "lm-1",
            GameApi.Live());
        Assert.False(bonus.Cleared);
    }

    [Fact]
    public void AgencyHire_logistics_manager_rejects_part_time_only_candidates()
    {
        Assert.True(AgencyHire.FullTimeOnly(LogisticsStaff.Skill));
        Assert.False(AgencyHire.AcceptsSchedule(new[] { AgencyHire.PartTimeDemand }, fullTimeOnly: true));
        Assert.True(AgencyHire.AcceptsSchedule(new[] { AgencyHire.FullTimeDemand }, fullTimeOnly: true));
        Assert.True(AgencyHire.AcceptsSchedule(Array.Empty<string>(), fullTimeOnly: true));
    }

    [Fact]
    public void DeskDemand_meets_calculator_on_the_logistics_manager_parent_desk()
    {
        var seated = LogisticsStaff.Seated(25, HqStreet, HqNumber, "lm-1", shift: true, "computer-1");
        var desk = DeskDemand.WorkDesk("computer-1", "office-desk-1");
        var buy = DeskDemand.Decide(
            "ba:jobdemand_hascalculator",
            "lm-1",
            desk,
            onDesk: new[] { "ba:itemname_computer" },
            cash: 5000m,
            price: 10m,
            street: HqStreet,
            number: HqNumber,
            GameApi.Live());
        Assert.Contains("lm.seated ", seated);
        Assert.Equal("office-desk-1", desk);
        Assert.True(buy.Place);
        Assert.Equal("ba:itemname_calculator", buy.Item);
        Assert.Equal("office-desk-1", buy.DeskId);
        Assert.True(DeskDemand.Met("ba:jobdemand_hascalculator", new[] { "ba:itemname_calculator" }));
        Assert.False(DeskDemand.Met("ba:jobdemand_hascalculator", new[] { "ba:itemname_computer" }));
    }

    [Fact]
    public void LogisticsStaff_hours_line_names_weekly_hours_after_repair()
    {
        var line = LogisticsStaff.Hours(25, HqStreet, HqNumber, "lm-1", 40);
        Assert.Contains("lm.hours ", line);
        Assert.Contains("employee=lm-1", line);
        Assert.Contains("hours=40", line);
        Assert.Contains("from=8", line);
        Assert.Contains("to=16", line);
    }

    [Fact]
    public void Chain_hq_eight_to_seventeen_repairs_lm_hours_to_forty()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → hire LM → seat LM → HQ 8-17 writes 45h → repair to 8-16 → full-time demand met
        // Winner: 45h fails FullTimeMet, so the Logistics Manager shift trims to 40h.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        var hire = Decide(person: Candidate("lm-1", 41f));
        Assert.Equal(LogisticsStep.Hire, hire.Step);
        var seated = LogisticsStaff.Seated(25, HqStreet, HqNumber, "lm-1", shift: true, "computer-1");
        var overtime = LogisticsStaff.WeeklyHours(5, 8, 17);
        Assert.Equal(45, overtime);
        Assert.False(LogisticsStaff.FullTimeMet(overtime));
        Assert.True(LogisticsStaff.NeedsHourRepair(overtime));
        var repaired = LogisticsStaff.WeeklyHours(LogisticsStaff.HqOpenDays, LogisticsStaff.HqFromHour, LogisticsStaff.HqToHour);
        Assert.Equal(40, repaired);
        Assert.True(LogisticsStaff.FullTimeMet(repaired));
        Assert.Contains("shift=1", seated);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_lm_seated_then_full_time_hours_then_parent_desk_meets_calculator()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → full-time hours → parent desk → calculator → demand met
        // Winner: a seated Logistics Manager keeps 40 weekday hours and the calculator sits on the parent desk.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind("ba:street_pier", 1, "pa-1"),
        }));
        var hire = Decide(person: Candidate("lm-1", 41f));
        Assert.Equal(LogisticsStep.Hire, hire.Step);
        var seated = LogisticsStaff.Seated(25, HqStreet, HqNumber, "lm-1", shift: true, "computer-1");
        var bind = Decide(person: Seated("lm-1", 41f));
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        var hours = LogisticsStaff.WeeklyHours(LogisticsStaff.HqOpenDays, LogisticsStaff.HqFromHour, LogisticsStaff.HqToHour);
        Assert.Equal(40, hours);
        Assert.True(LogisticsStaff.FullTimeMet(hours));
        Assert.False(StaffDemand.Clear(StaffDemand.DemandDays, AgencyHire.FullTimeDemand, "lm-1", GameApi.Live()).Cleared);
        var desk = DeskDemand.WorkDesk("computer-1", "office-desk-1");
        var buy = DeskDemand.Decide(
            "ba:jobdemand_hascalculator",
            "lm-1",
            desk,
            onDesk: Array.Empty<string>(),
            cash: 5000m,
            price: 10m,
            street: HqStreet,
            number: HqNumber,
            GameApi.Live());
        Assert.Contains("shift=1", seated);
        Assert.True(buy.Place);
        Assert.Equal("office-desk-1", buy.DeskId);
        Assert.True(DeskDemand.Met("ba:jobdemand_hascalculator", new[] { buy.Item }));
        WinRun.ClearPending();
    }

    [Fact]
    public void LoadLog_NoteOnce_writes_a_line_once_and_rescans_after_forget()
    {
        using var dir = new TempLm();
        var path = LoadLog.CeoLogPath(dir.Path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        LoadLog.WriteAllText(path, "mod.loaded version=" + LoadLog.Version + " build=3682" + Environment.NewLine);
        var ready = LogisticsStaff.Ready(21, HqStreet, HqNumber, 1);
        Assert.True(LoadLog.NoteOnce(path, ready));
        Assert.False(LoadLog.NoteOnce(path, ready));
        Assert.Single(LoadLog.ReadAllLines(path), line => line == ready);
        LoadLog.ForgetNotes(path);
        Assert.False(LoadLog.NoteOnce(path, ready));
        Assert.Single(LoadLog.ReadAllLines(path), line => line == ready);
    }

    [Fact]
    public void LogisticsStaff_records_hire_seat_and_bind_once()
    {
        using var dir = new TempLm();
        var hired = LogisticsStaff.Hired(20, HqStreet, HqNumber, "lm-1", 22f, WarehouseStreet, WarehouseNumber);
        var seated = LogisticsStaff.Seated(20, HqStreet, HqNumber, "lm-1", shift: true, "desk-1");
        var bound = LogisticsStaff.Bound(20, HqStreet, HqNumber, "lm-1", WarehouseStreet, WarehouseNumber, HqAddress);
        Assert.Equal(hired, LogisticsStaff.Record(dir.Path, hired));
        Assert.Equal(hired, LogisticsStaff.Record(dir.Path, hired));
        LogisticsStaff.Record(dir.Path, seated);
        LogisticsStaff.Record(dir.Path, bound);
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Single(log, line => line.StartsWith("lm.hired "));
        Assert.Single(log, line => line.StartsWith("lm.seated "));
        Assert.Single(log, line => line.StartsWith("warehouse.bound "));
        Assert.Contains("shift=1", seated);
        Assert.Contains("item=desk-1", seated);
        Assert.Contains(LogisticsStaff.PlanCreateCall, bound);
    }

    [Fact]
    public void LogisticsStaff_game_api_records_hire_seat_plan_create_and_assign()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5f.2", note);
        Assert.Contains("ba:skill_logisticsmanager", note);
        Assert.Contains("LogisticsManagersPlanList.AddPlan", note);
        Assert.Contains("ChangeLogisticsManager", note);
        Assert.Contains("targetAddress", note);
        Assert.Contains("AddDestination", note);
        var live = GameApi.Live();
        Assert.Equal("Helpers.EmployeeHelper.HireCandidate", live.Call("hire"));
        Assert.Equal(LogisticsStaff.PlanCreateCall, live.Call("logistics plan create"));
        Assert.Equal(LogisticsStaff.PlanAssignCall, live.Call("logistics plan assign"));
        Assert.Equal(LogisticsStaff.WarehouseBindCall, live.Call("logistics warehouse bind"));
        Assert.NotEqual(
            "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination",
            live.Call("logistics plan assign"));
        Assert.NotEqual("Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee", live.Call("logistics plan assign"));
    }

    [Fact]
    public void Chain_warehouse_then_purchasing_agent_then_seats_one_logistics_manager_and_assigns_the_plan()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live
        // Winner: the owned I1 warehouse binds the seated manager. AddDestination stays 10.5f.4.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(WarehouseRent.Ready(cityReady: true, topBarReady: true));

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 70m),
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);

        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        var placed = IndustrialI1Placed();
        Assert.Equal(42, WarehouseFit.PalletCount(placed));
        Assert.True(WarehouseFit.Fitted(pick.Size, WarehouseFit.PalletCount(placed)));

        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: pick.Bays));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.True(VehicleTier.MorningDue(day: 21, lastCheckDay: 20));

        var family = PurchasingStaff.Family(new[]
        {
            BusinessTypes.Gym,
            BusinessTypes.LawFirm,
            BusinessTypes.FastFoodRestaurant,
        });
        Assert.Equal("food", family);
        var paBind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            new PurchasingPerson("pa-1", 24f, candidate: false, seated: true),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, paBind.Step);
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind(paBind.ImportStreet, paBind.ImportNumber, paBind.EmployeeId),
        }));

        Assert.True(AgencyHire.HqRole(LogisticsStaff.Skill));
        Assert.True(AgencyHire.UsesWorkforce(LogisticsStaff.Skill));
        var hire = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            System.Array.Empty<LogisticsBind>(),
            Candidate("lm-1", 24f),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Hire, hire.Step);
        Assert.Equal("lm-1", hire.EmployeeId);

        var bind = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            System.Array.Empty<LogisticsBind>(),
            Seated("lm-1", 24f),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.Equal(WarehouseStreet, bind.WarehouseStreet);
        Assert.Equal(WarehouseNumber, bind.WarehouseNumber);
        Assert.Equal("lm-1", bind.EmployeeId);
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(bind.WarehouseStreet, bind.WarehouseNumber, bind.EmployeeId),
        }));
        Assert.False(LogisticsStaff.WritesDestinations);
        Assert.DoesNotContain("AddDestination", bind.BoundLine);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_assign_plans_live_waits_until_the_manager_is_seated()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live
        // Winner: AssignPlans binds only a seated manager. Hire stays on the HR tick.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind("ba:street_pier", 1, "pa-1"),
        }));
        Assert.Equal(LogisticsStep.Hire, Decide(person: Candidate("lm-1", 30f)).Step);
        Assert.Equal(LogisticsStep.None, AssignDecide(person: Candidate("lm-1", 30f)).Step);
        var seated = AssignDecide(person: Seated("lm-1", 30f));
        Assert.Equal(LogisticsStep.Bind, seated.Step);
        Assert.Equal("lm-1", seated.EmployeeId);
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(seated.WarehouseStreet, seated.WarehouseNumber, seated.EmployeeId),
        }));
        Assert.True(LogisticsStaff.WarehousesReady(
            OneWarehouse(),
            new[] { new LogisticsBind(seated.WarehouseStreet, seated.WarehouseNumber, seated.EmployeeId) }));
        Assert.True(LogisticsStaff.HoldSteady(warehousesReady: true, unseated: false));
        Assert.False(LogisticsStaff.WritesDestinations);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_bound_manager_holds_steady_until_a_seat_drops()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady
        // Winner: a bound seated manager holds the HR tick. An unseated manager drops the hold so the seat can recover.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind("ba:street_pier", 1, "pa-1"),
        }));
        var seated = AssignDecide(person: Seated("lm-1", 30f));
        Assert.Equal(LogisticsStep.Bind, seated.Step);
        var binds = new[] { new LogisticsBind(seated.WarehouseStreet, seated.WarehouseNumber, seated.EmployeeId) };
        Assert.True(LogisticsStaff.WarehousesReady(OneWarehouse(), binds));
        Assert.True(LogisticsStaff.HoldSteady(warehousesReady: true, unseated: false));
        Assert.False(LogisticsStaff.HoldSteady(warehousesReady: true, unseated: true));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_empty_family_after_the_office_checkpoint_still_assigns_the_first_warehouse()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer → hire LM → seat LM → AssignPlans live
        // Winner: cp_03 has gyms and a Law Firm, so family is empty and the first warehouse still binds.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.True(WarehouseRent.RetailPathStarted(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));

        var family = PurchasingStaff.Family(new[] { BusinessTypes.Gym, BusinessTypes.LawFirm });
        Assert.Equal("", family);
        var paBind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            new PurchasingPerson("pa-cp03", 20f, candidate: false, seated: true),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, paBind.Step);

        var bind = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            System.Array.Empty<LogisticsBind>(),
            Seated("lm-cp03", 20f),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.Equal(WarehouseNumber, bind.WarehouseNumber);
        Assert.Equal("lm-cp03", bind.EmployeeId);
        Assert.True(LogisticsStaff.WarehouseBound(new[]
        {
            new LogisticsBind(bind.WarehouseStreet, bind.WarehouseNumber, bind.EmployeeId),
        }));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_second_warehouse_needs_a_grown_computer_before_the_next_manager_seats()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → grow assignable HQ computer → seat LM → AssignPlans live
        // Winner: warehouse 2 stays unbound while the only new HQ item is a bare officedesk1. The grown computer opens the seat.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));

        var binds = new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1") };
        var next = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            TwoWarehouses(),
            binds,
            Candidate("lm-2", 23f),
            30,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Hire, next.Step);
        Assert.Equal(SecondNumber, next.WarehouseNumber);
        Assert.False(LogisticsStaff.WarehousesReady(TwoWarehouses(), binds));

        var bare = new[]
        {
            new HrFixture("lm-1", "ba:itemname_computer", "", workstation: true, assignable: true),
            new HrFixture("bare", "ba:itemname_officedesk1", "", workstation: true, assignable: false),
        };
        Assert.Equal("", HrStaff.OpenDesk(HrStaff.Stations(bare), new[] { "lm-1" }));

        var grown = new[]
        {
            bare[0],
            bare[1],
            new HrFixture("grown", HrStaff.GrowComputer, "", workstation: true, assignable: true),
        };
        Assert.Equal("grown", HrStaff.OpenDesk(HrStaff.Stations(grown), new[] { "lm-1" }));

        var seated = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            TwoWarehouses(),
            binds,
            Seated("lm-2", 23f),
            30,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, seated.Step);
        Assert.Equal(SecondNumber, seated.WarehouseNumber);
        Assert.True(LogisticsStaff.WarehousesReady(
            TwoWarehouses(),
            new[]
            {
                new LogisticsBind(WarehouseStreet, WarehouseNumber, "lm-1"),
                new LogisticsBind(SecondStreet, SecondNumber, "lm-2"),
            }));
        Assert.Contains("lm.ready", LogisticsStaff.Ready(30, HqStreet, HqNumber, 2));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_a_redo_plan_with_no_manager_is_assigned_instead_of_creating_a_second_plan()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer → hire LM → seat LM → AssignPlans live
        // Winner: the open redo plan for 23rd Street 11 is filled. A second plan is not created.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        var bind = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            new[] { new LogisticsBind(WarehouseStreet, WarehouseNumber, "") },
            Seated("lm-redo", 21f),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.Equal("lm-redo", bind.EmployeeId);
        Assert.Equal(WarehouseStreet, bind.WarehouseStreet);
        Assert.Equal(WarehouseNumber, bind.WarehouseNumber);
        Assert.Contains(LogisticsStaff.PlanAssignCall, bind.BoundLine);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_a_factory_lot_stays_unbound_while_the_warehouse_takes_the_manager()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer → hire LM → seat LM → AssignPlans live
        // Winner: the warehouse binds. The factory lot stays for 10.6.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        var bind = LogisticsStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            new[]
            {
                new LogisticsWarehouse("ba:street_seventhstreet", 4, factory: true),
                Warehouse(WarehouseStreet, WarehouseNumber),
            },
            System.Array.Empty<LogisticsBind>(),
            Seated("lm-1", 21f),
            28,
            HqStreet,
            HqNumber);
        Assert.Equal(LogisticsStep.Bind, bind.Step);
        Assert.Equal(WarehouseStreet, bind.WarehouseStreet);
        Assert.Equal(WarehouseNumber, bind.WarehouseNumber);
        Assert.NotEqual(4, bind.WarehouseNumber);
        Assert.False(LogisticsStaff.WritesDestinations);
        WinRun.ClearPending();
    }

    private static LogisticsPick AssignDecide(
        LogisticsPerson? person = null,
        IReadOnlyList<LogisticsBind>? binds = null)
    {
        return LogisticsStaff.AssignDecide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            OneWarehouse(),
            binds ?? System.Array.Empty<LogisticsBind>(),
            person,
            28,
            HqStreet,
            HqNumber);
    }

    private static LogisticsPick Decide(
        bool warehouseOwned = true,
        bool hqFitted = true,
        bool hrReady = true,
        IReadOnlyList<LogisticsWarehouse>? warehouses = null,
        IReadOnlyList<LogisticsBind>? binds = null,
        LogisticsPerson? person = null,
        int day = 28)
    {
        return LogisticsStaff.Decide(
            warehouseOwned,
            hqFitted,
            hrReady,
            HqAddress,
            warehouses ?? OneWarehouse(),
            binds ?? System.Array.Empty<LogisticsBind>(),
            person,
            day,
            HqStreet,
            HqNumber);
    }

    private static LogisticsPerson Candidate(string id = "lm-1", float skill = 22f)
    {
        return new LogisticsPerson(id, skill, candidate: true, seated: false);
    }

    private static LogisticsPerson Seated(string id = "lm-1", float skill = 22f)
    {
        return new LogisticsPerson(id, skill, candidate: false, seated: true);
    }

    private static LogisticsWarehouse Warehouse(string street, int number)
    {
        return new LogisticsWarehouse(street, number, factory: false);
    }

    private static LogisticsWarehouse[] OneWarehouse()
    {
        return new[] { Warehouse(WarehouseStreet, WarehouseNumber) };
    }

    private static LogisticsWarehouse[] TwoWarehouses()
    {
        return new[]
        {
            Warehouse(WarehouseStreet, WarehouseNumber),
            Warehouse(SecondStreet, SecondNumber),
        };
    }

    private static PurchasingImporter[] RetailImporters()
    {
        return new[]
        {
            new PurchasingImporter("ba:street_pier", 1, false, new[] { "food" }),
            new PurchasingImporter("ba:street_pier", 2, false, new[] { "food", "specialty" }),
            new PurchasingImporter("ba:street_pier", 3, false, new[] { "food", "durables" }),
            new PurchasingImporter("ba:street_pier", 4, false, new[] { "specialty", "durables" }),
        };
    }

    private static string[] IndustrialI1Placed()
    {
        var placed = new List<string>
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_flatbedspawner",
            "ba:itemname_handtruckspawner",
        };
        for (var i = 0; i < 42; i++)
        {
            placed.Add("ba:itemname_palletshelf");
        }

        return placed.ToArray();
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

    private static WarehouseLot Lot(
        string street,
        int number,
        string neighborhood,
        string size,
        int bays,
        decimal dailyRent,
        decimal cost,
        decimal traffic = 40m)
    {
        return new WarehouseLot(street, number, neighborhood, size, bays, dailyRent, cost, traffic);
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

    private static SiteCandidate OfficeLot(
        string street,
        int number,
        string neighborhood,
        int capacity)
    {
        return new SiteCandidate(
            street,
            number,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 40m,
            cost: 8_000m,
            neighborhood: neighborhood,
            businessesInNeighborhood: 0,
            capacity: capacity,
            fullCapexNeed: 8_000m);
    }

    private sealed class TempLm : System.IDisposable
    {
        public TempLm()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-lm").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
