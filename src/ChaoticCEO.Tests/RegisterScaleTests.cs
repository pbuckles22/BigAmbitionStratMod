using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class RegisterScaleTests
{
    [Fact]
    public void RegisterScale_adds_a_second_register_at_eighty_five_percent_when_the_building_has_room()
    {
        Assert.Equal(0.85m, RegisterScale.Busy);
        Assert.Equal(20, RegisterScale.SmallCap);
        Assert.Equal(30, RegisterScale.LargeCap);
        Assert.Equal(20, RegisterScale.CapEach("ba:itemname_cashregister"));
        Assert.Equal(30, RegisterScale.CapEach("ba:itemname_checkoutcounterleft"));
        Assert.Equal(30, RegisterScale.CapEach("ba:itemname_checkoutcounterright"));
        Assert.Equal(0, RegisterScale.CapEach("ba:itemname_storageshelf"));
        Assert.Equal(20, RegisterScale.Throughput(registerCount: 1, capEach: RegisterScale.SmallCap));
        Assert.Equal(80, RegisterScale.Throughput(registerCount: 4, capEach: RegisterScale.SmallCap));
        Assert.Equal(17, RegisterScale.BusyLine(throughput: 20));
        Assert.True(RegisterScale.PeakHits(peakHourly: 17, throughput: 20));
        Assert.False(RegisterScale.PeakHits(peakHourly: 16, throughput: 20));
        Assert.True(RegisterScale.HasRoom(buildingCapacity: 35, throughput: 20));
        Assert.False(RegisterScale.HasRoom(buildingCapacity: 20, throughput: 20));
        Assert.False(RegisterScale.HasRoom(buildingCapacity: 75, throughput: 80));
        Assert.True(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 17,
            throughput: 20,
            buildingCapacity: 35));
        Assert.True(RegisterScale.ShouldAdd(
            stage: Stage.Warehouse,
            peakHourly: 17,
            throughput: 20,
            buildingCapacity: 35));
        Assert.False(RegisterScale.ShouldAdd(
            stage: Stage.Starter,
            peakHourly: 17,
            throughput: 20,
            buildingCapacity: 35));
        Assert.False(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 16,
            throughput: 20,
            buildingCapacity: 35));
        Assert.False(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 17,
            throughput: 20,
            buildingCapacity: 20));
        Assert.False(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 17,
            throughput: 80,
            buildingCapacity: 75));
        Assert.Equal("ba:itemname_cashregister", RegisterScale.RegisterItem);
        Assert.Equal(2, RegisterScale.CashierKeep(registerCount: 1, shouldAdd: true, peakHourly: 17));
        Assert.Equal(1, RegisterScale.CashierKeep(registerCount: 1, shouldAdd: false, peakHourly: 16));
        Assert.Equal(2, RegisterScale.CashierKeep(registerCount: 4, shouldAdd: false, peakHourly: 17));
        Assert.Equal(1, RegisterScale.CashierKeep(registerCount: 4, shouldAdd: false, peakHourly: 16));
        Assert.Equal(
            "Helpers.EmployeeHelper.HireCandidate",
            GameApi.Live().Call("hire"));
        Assert.Equal(
            "Controllers.CashRegisterController.AssignEmployee",
            GameApi.Live().Call("cashier"));
    }

    [Fact]
    public void RegisterScale_stage_one_and_a_full_building_leave_the_register_alone()
    {
        Assert.Equal(1, Stage.Decide(
            day: 6,
            cash: 20_000m,
            goodsStores: 1,
            suppliedStores: 0,
            warehouses: 0,
            emptySlots: 0,
            plans: 0));
        Assert.Equal(2, Stage.Decide(
            day: 20,
            cash: 180_000m,
            goodsStores: 3,
            suppliedStores: 3,
            warehouses: 1,
            emptySlots: 0,
            plans: 1));
        Assert.False(RegisterScale.ShouldAdd(
            stage: 1,
            peakHourly: 18,
            throughput: 20,
            buildingCapacity: 30));
        Assert.False(RegisterScale.ShouldAdd(
            stage: 2,
            peakHourly: 70,
            throughput: 80,
            buildingCapacity: 75));
        Assert.Equal(1, RegisterScale.CashierKeep(registerCount: 1, shouldAdd: false, peakHourly: 18));
        var plan = Headcount.Decide(new[]
        {
            Seat("ada", Cashier.Skill, 12m, scheduled: true, "ba:street_fifthavenue 57"),
            Seat("bob", Cashier.Skill, 0m, scheduled: false, "ba:street_fifthavenue 57"),
        });
        Assert.Equal("ada", plan.Cashier.Keep);
        Assert.Equal(new[] { "bob" }, plan.Cashier.Drop);
        var keepTwo = Headcount.Cashier(
            18,
            new[]
            {
                Seat("ada", Cashier.Skill, 12m, scheduled: true, "ba:street_fifthavenue 57"),
                Seat("bob", Cashier.Skill, 11m, scheduled: true, "ba:street_fifthavenue 57"),
                Seat("cy", Cashier.Skill, 10m, scheduled: false, "ba:street_fifthavenue 57"),
            },
            keepCount: 2);
        Assert.Equal(3, keepTwo.Count);
        Assert.False(keepTwo.Hire);
        Assert.Equal(new[] { "cy" }, keepTwo.Drop);
    }

    [Fact]
    public void RegisterScale_checkout_eighty_five_wins_over_a_price_only_hold()
    {
        // Winner when FluidPricing also sees 85% util: 14.9.7 still adds the register.
        var peak = 17;
        var throughput = RegisterScale.Throughput(1, RegisterScale.SmallCap);
        var util = FluidPricing.CapacityUtilization(peak, buildingCapacity: 35, registerThroughputCap: throughput);
        Assert.Equal(0.85m, util);
        Assert.Equal(0.85m, FluidPricing.SqueezeUtilization);
        Assert.True(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: peak,
            throughput: throughput,
            buildingCapacity: 35));
        Assert.Equal("register", RegisterScale.Winner(
            stage: Stage.Scale,
            peakHourly: peak,
            throughput: throughput,
            buildingCapacity: 35,
            priceSqueeze: true));
        Assert.Equal("price", RegisterScale.Winner(
            stage: Stage.Starter,
            peakHourly: peak,
            throughput: throughput,
            buildingCapacity: 35,
            priceSqueeze: true));
        Assert.Equal("hold", RegisterScale.Winner(
            stage: Stage.Scale,
            peakHourly: 16,
            throughput: throughput,
            buildingCapacity: 35,
            priceSqueeze: false));
    }

    [Fact]
    public void RegisterScale_large_counter_busy_line_is_eighty_five_percent_of_thirty()
    {
        var throughput = RegisterScale.Throughput(1, RegisterScale.LargeCap);
        Assert.Equal(30, throughput);
        Assert.Equal(26, RegisterScale.BusyLine(throughput));
        Assert.False(RegisterScale.PeakHits(25, throughput));
        Assert.True(RegisterScale.PeakHits(26, throughput));
        Assert.True(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 26,
            throughput: throughput,
            buildingCapacity: 50));
        Assert.False(RegisterScale.ShouldAdd(
            stage: Stage.Scale,
            peakHourly: 25,
            throughput: throughput,
            buildingCapacity: 50));
    }

    [Fact]
    public void RegisterScale_competitive_m1_four_registers_have_no_floor_room()
    {
        // Build 3682 Competitive M1 clothing stamps four cash registers.
        // Throughput 80 is already above building capacity 75, so 14.9.7 holds.
        var throughput = RegisterScale.Throughput(4, RegisterScale.SmallCap);
        Assert.Equal(80, throughput);
        Assert.False(RegisterScale.HasRoom(RetailFlagship.Capacity, throughput));
        Assert.False(RegisterScale.ShouldAdd(
            Stage.Scale,
            peakHourly: 17,
            throughput: throughput,
            buildingCapacity: RetailFlagship.Capacity));
        Assert.Equal(2, RegisterScale.CashierKeep(
            registerCount: 4,
            shouldAdd: false,
            peakHourly: 17));
    }

    [Fact]
    public void RegisterScale_records_register_added_once_per_store()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-reg-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = RegisterScale.RecordAdd(
                dir.FullName,
                44,
                "ba:street_ninthavenue",
                4,
                peak: 17,
                throughput: 20,
                registers: 2,
                cashiers: 2);
            var second = RegisterScale.RecordAdd(
                dir.FullName,
                45,
                "ba:street_ninthavenue",
                4,
                peak: 18,
                throughput: 20,
                registers: 2,
                cashiers: 2);

            Assert.Contains("register.added ", first);
            Assert.Contains("peak=17", first);
            Assert.Contains("throughput=20", first);
            Assert.Contains("registers=2", first);
            Assert.Contains("cashiers=2", first);
            Assert.Equal(first, second);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_checkout_85_then_floor_room_then_register_then_cashier()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → HR train 100 → checkout 85% → floor room → register → cashier
        // Winner after HR-trained guards: Stage 2 peak 17 on a 20-cap register with building room 35 adds one register and cashier 2. Stage 1 holds. M1 with four registers (80) and building 75 has no floor room.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Fitted("M1", 12, 100));
        Assert.True(RetailSecurity.Covered(
            RetailFlagship.Type,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: RetailSecurity.TrainingTarget));
        Assert.Equal(2, Stage.Decide(
            day: 37,
            cash: 280_000m,
            goodsStores: 3,
            suppliedStores: 3,
            warehouses: 1,
            emptySlots: 0,
            plans: 1));

        var throughput = RegisterScale.Throughput(1, RegisterScale.CapEach(RegisterScale.RegisterItem));
        Assert.Equal(20, throughput);
        Assert.True(RegisterScale.PeakHits(17, throughput));
        Assert.True(RegisterScale.HasRoom(35, throughput));
        Assert.True(RegisterScale.ShouldAdd(Stage.Scale, 17, throughput, 35));
        Assert.Equal(2, RegisterScale.CashierKeep(1, shouldAdd: true, peakHourly: 17));
        Assert.False(RegisterScale.ShouldAdd(Stage.Starter, 17, throughput, 35));
        Assert.Equal("register", RegisterScale.Winner(Stage.Scale, 17, throughput, 35, priceSqueeze: true));

        var flagshipThroughput = RegisterScale.Throughput(4, RegisterScale.SmallCap);
        Assert.Equal(80, flagshipThroughput);
        Assert.False(RegisterScale.HasRoom(RetailFlagship.Capacity, flagshipThroughput));
        Assert.False(RegisterScale.ShouldAdd(
            Stage.Scale,
            peakHourly: 17,
            throughput: flagshipThroughput,
            buildingCapacity: RetailFlagship.Capacity));
        Assert.Equal(2, RegisterScale.CashierKeep(
            registerCount: 4,
            shouldAdd: false,
            peakHourly: 17));
        var added = RegisterScale.RecordAdd(
            "",
            44,
            "ba:street_ninthavenue",
            4,
            peak: 17,
            throughput: 20,
            registers: 2,
            cashiers: 2);
        Assert.Contains("register.added ", added);
        Assert.Contains("cashiers=2", added);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_peak_under_eighty_five_keeps_one_register()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → HR train 100 → checkout 85% → floor room → register → cashier
        // Winner when peak is 16 of 20: hold. No second register and cashier keep stays 1.
        WinRun.ClearPending();
        Assert.True(RetailSecurity.Covered(
            BusinessTypes.ClothingStore,
            stage: 2,
            guardsOnOpenShifts: 2,
            minSkill: 100));
        var throughput = RegisterScale.Throughput(1, RegisterScale.SmallCap);
        Assert.False(RegisterScale.PeakHits(16, throughput));
        Assert.False(RegisterScale.ShouldAdd(Stage.Scale, 16, throughput, 35));
        Assert.Equal(1, RegisterScale.CashierKeep(1, shouldAdd: false, peakHourly: 16));
        Assert.Equal("hold", RegisterScale.Winner(Stage.Scale, 16, throughput, 35, priceSqueeze: false));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_stamp_cash_drop_still_allows_stage_two_register_scale()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp earmark → stamp Competitive → backroom storage → interior 100 → locker → guard every open shift → HR train 100 → stamp cash drop → hours stay Stage 2 → checkout 85% → floor room → register → cashier
        // Winner after stamp cash falls under Stage2Cash: warehouse-owned hours stay Stage 2, so the 85% register rule still applies. M1 four registers and building 75 still has no floor room.
        WinRun.ClearPending();
        Assert.Equal(1, Stage.Decide(39, 114_097.1m, 3, 3, 2, 0, 2));
        var hoursStage = RetailSecurity.HoursStage(stage: 1, fitted: true);
        Assert.Equal(Stage.Scale, hoursStage);
        Assert.True(RegisterScale.ShouldAdd(
            hoursStage,
            peakHourly: 17,
            throughput: 20,
            buildingCapacity: 35));
        Assert.False(RegisterScale.ShouldAdd(
            hoursStage,
            peakHourly: 17,
            throughput: 80,
            buildingCapacity: RetailFlagship.Capacity));
        WinRun.ClearPending();
    }

    private static HeadcountSeat Seat(
        string id,
        string skill,
        decimal weeklyHours,
        bool scheduled,
        string building)
    {
        return new HeadcountSeat(id, skill, weeklyHours, scheduled, building);
    }
}
