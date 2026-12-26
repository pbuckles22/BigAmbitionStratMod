using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class VehicleTierTests
{
    [Fact]
    public void VehicleTier_picks_dash_courier_then_freight_from_confirmed_skill_gates()
    {
        Assert.Equal(50, VehicleTier.DashSkill);
        Assert.Equal(75, VehicleTier.CourierSkill);
        Assert.Equal(95, VehicleTier.FreightSkill);
        Assert.Equal("ba:vehicletype_mersaididash", VehicleTier.Dash);
        Assert.Equal("ba:vehicletype_deliverytruck", VehicleTier.Courier);
        Assert.Equal("ba:vehicletype_freighttruckt1", VehicleTier.Freight);
        Assert.Equal("ba:skill_deliverydriver", VehicleTier.DriverSkill);
        Assert.Equal("", VehicleTier.Pick(49f));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(74f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(75f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(94f));
        Assert.Equal(VehicleTier.Freight, VehicleTier.Pick(95f));
        Assert.Equal(VehicleTier.Freight, VehicleTier.Pick(100f));
        Assert.Equal(50, VehicleTier.Required(VehicleTier.Dash));
        Assert.Equal(75, VehicleTier.Required(VehicleTier.Courier));
        Assert.Equal(95, VehicleTier.Required(VehicleTier.Freight));
        Assert.False(VehicleTier.CanOperate(49f, VehicleTier.Dash));
        Assert.True(VehicleTier.CanOperate(50f, VehicleTier.Dash));
        Assert.False(VehicleTier.CanOperate(74f, VehicleTier.Courier));
        Assert.True(VehicleTier.CanOperate(75f, VehicleTier.Courier));
        Assert.False(VehicleTier.CanOperate(94f, VehicleTier.Freight));
        Assert.True(VehicleTier.CanOperate(95f, VehicleTier.Freight));
        Assert.False(VehicleTier.CanOperate(100f, ""));
    }

    [Fact]
    public void VehicleTier_holds_the_truck_order_until_a_driver_can_operate_it()
    {
        Assert.False(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 49f));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 50f));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.Equal(53_500m, WarehouseFill.Cost(VehicleTier.DashPrice, WarehouseFill.DeliveryFee));
        Assert.False(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 56_000m,
            reserve: 3_500m,
            driverSkill: 50f));
        Assert.False(VehicleTier.ShouldOrder(
            warehouseFitted: false,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 95f));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 95f));
        Assert.Equal(VehicleTier.Freight, VehicleTier.Pick(95f));
        Assert.NotEqual(VehicleTier.Freight, VehicleTier.Pick(94f));
    }

    [Fact]
    public void VehicleTier_seats_a_driver_only_when_skill_meets_the_vehicle_gate()
    {
        Assert.Equal("Entities.VehicleSlot.employeeDriverId", VehicleTier.SeatCall);
        Assert.False(VehicleTier.ShouldSeat(
            vehicleReady: false,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.False(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Freight));
        Assert.False(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: true,
            driverSkill: 95f,
            vehicleType: VehicleTier.Freight));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 95f,
            vehicleType: VehicleTier.Freight));
        var line = VehicleTier.SeatLine(
            day: 20,
            warehouse: "ba:street_twentythirdstreet 11",
            slot: 1,
            driver: "drv-1",
            skill: 50f,
            vehicle: VehicleTier.Dash);
        Assert.Contains("driver.seated", line);
        Assert.Contains("driver=drv-1", line);
        Assert.Contains("skill=50", line);
        Assert.Contains("vehicle=" + VehicleTier.Dash, line);
        Assert.Contains("call=" + VehicleTier.SeatCall, line);
    }

    [Fact]
    public void VehicleTier_hires_one_anderson_driver_per_empty_garage_slot()
    {
        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: 2));
        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 1, slots: 2));
        Assert.False(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 2, slots: 2));
        Assert.False(VehicleTier.ShouldHire(warehouseFitted: false, hiredDrivers: 0, slots: 2));
        Assert.Equal(50f, AgencyHire.SkillFloor(VehicleTier.DriverSkill));
        Assert.Equal("anderson", AgencyHire.Anderson);
        Assert.False(AgencyHire.HqRole(VehicleTier.DriverSkill));
        Assert.False(AgencyHire.UsesWorkforce(VehicleTier.DriverSkill));
    }

    [Fact]
    public void VehicleTier_upgrades_when_training_crosses_the_next_gate()
    {
        Assert.Equal(100, VehicleTier.TrainTarget);
        Assert.Equal(100, HrStaff.TrainingTarget);
        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 74f));
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 75f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(75f));
        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Courier, 94f));
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Courier, 95f));
        Assert.Equal(VehicleTier.Freight, VehicleTier.Pick(95f));
        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Freight, 100f));
        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Freight, 50f));
        Assert.False(VehicleTier.ShouldUpgrade("", 95f));
        Assert.Equal(76f, VehicleTier.OrderSkill(freeDriverSkill: 0f, seatedDriverSkill: 76f));
        Assert.Equal(50f, VehicleTier.OrderSkill(freeDriverSkill: 50f, seatedDriverSkill: 76f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(VehicleTier.OrderSkill(0f, 76f)));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: VehicleTier.OrderSkill(0f, 76f)));
        Assert.False(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: VehicleTier.OrderSkill(0f, 0f)));
        Assert.Equal(77_500m, WarehouseFill.Cost(VehicleTier.CourierPrice, WarehouseFill.DeliveryFee));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 75f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(75f));
        var line = VehicleTier.UpgradeLine(
            day: 40,
            warehouse: "ba:street_twentythirdstreet 11",
            slot: 1,
            from: VehicleTier.Dash,
            to: VehicleTier.Courier,
            skill: 75f);
        Assert.Contains("vehicle.upgraded", line);
        Assert.Contains("from=" + VehicleTier.Dash, line);
        Assert.Contains("to=" + VehicleTier.Courier, line);
        Assert.Contains("skill=75", line);
    }

    [Fact]
    public void VehicleTier_morning_repair_pays_the_live_damage_cost()
    {
        Assert.Equal(0m, VehicleTier.RepairCost(0f, VehicleTier.DashPrice));
        Assert.Equal(12_125m, VehicleTier.RepairCost(0.5f, VehicleTier.DashPrice));
        Assert.Equal(49_000m, VehicleTier.RepairCost(1f, VehicleTier.FreightPrice));
        Assert.Equal(36_250m, VehicleTier.RepairCost(1f, VehicleTier.CourierPrice));
        Assert.False(VehicleTier.ShouldRepair(0f));
        Assert.True(VehicleTier.ShouldRepair(0.01f));
        Assert.True(VehicleTier.MorningDue(day: 21, lastCheckDay: 20));
        Assert.False(VehicleTier.MorningDue(day: 21, lastCheckDay: 21));
        Assert.Equal("GameManager.ChangeMoneySafe", VehicleTier.RepairPayCall);
        Assert.Equal("VehicleController.Repair", VehicleTier.RepairCall);
        var check = VehicleTier.CheckLine(21, "ba:street_twentythirdstreet 11", 1, 0f);
        Assert.Contains("vehicle.checked", check);
        Assert.Contains("damage=0", check);
        var repaired = VehicleTier.RepairLine(
            21,
            "ba:street_twentythirdstreet 11",
            1,
            0.5f,
            12_125m);
        Assert.Contains("vehicle.repaired", repaired);
        Assert.Contains("cost=12125", repaired);
        Assert.Contains("pay=" + VehicleTier.RepairPayCall, repaired);
        Assert.Contains("call=" + VehicleTier.RepairCall, repaired);
    }

    [Fact]
    public void VehicleTier_records_seat_and_upgrade_once_per_slot()
    {
        using var dir = new TempTier();
        var first = VehicleTier.RecordSeat(
            dir.Path,
            20,
            "ba:street_twentythirdstreet 11",
            1,
            "drv-1",
            50f,
            VehicleTier.Dash);
        var again = VehicleTier.RecordSeat(
            dir.Path,
            21,
            "ba:street_twentythirdstreet 11",
            1,
            "drv-1",
            52f,
            VehicleTier.Dash);
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Equal(first, again);
        Assert.Single(log, line => line.StartsWith("driver.seated "));
        Assert.DoesNotContain(log, line => line.Contains("day=21") && line.StartsWith("driver.seated "));
    }

    [Fact]
    public void VehicleTier_game_api_records_skill_gates_seat_and_repair()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5e.5", note);
        Assert.Contains("requiredDeliveryDriverSkillValue", note);
        Assert.Contains("ba:vehicletype_mersaididash", note);
        Assert.Contains("ba:vehicletype_deliverytruck", note);
        Assert.Contains("ba:skill_deliverydriver", note);
        Assert.Contains("employeeDriverId", note);
        Assert.Contains("CalculateRepairCost", note);
        var live = GameApi.Live();
        Assert.Equal("Entities.VehicleSlot.employeeDriverId", live.Call("driver seat"));
        Assert.Equal("VehicleController.Repair", live.Call("vehicle repair"));
        Assert.Equal("GameManager.ChangeMoneySafe", live.Call("vehicle repair pay"));
    }

    [Fact]
    public void Chain_driver_skill_picks_the_bridge_vehicle_then_seats_and_trains()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair
        // Winner at skill 50: Mersaidi Dash. Freight Truck T1 stays off until 95.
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
        Assert.Equal(50f, AgencyHire.SkillFloor(VehicleTier.DriverSkill));

        var slots = WarehouseFill.Slots(
            businessName: "",
            street: pick.Street,
            number: pick.Number,
            filled: new[] { false, false },
            drivers: new[] { "", "" });
        Assert.False(slots[0].Filled);

        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: slots[0].Filled,
            pending: false,
            cash: 237_010.4m,
            reserve: Money.Reserve(500m),
            driverSkill: 50f));
        Assert.Equal("Buildings.ContractVehicleForSale.Order", WarehouseFill.OrderCall);
        Assert.True(WarehouseFill.ShouldAssign(slotFilled: false, vehicleReady: true));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.False(VehicleTier.CanOperate(50f, VehicleTier.Freight));

        var hr = HrStaff.Grow(
            true,
            true,
            "ba:street_thirdavenue 12",
            new[]
            {
                new HrDesk("hr-1", 50f, Array.Empty<string>()),
                new HrDesk("hr-2", 50f, Array.Empty<string>()),
            },
            spare: null,
            new[]
            {
                new HrWorker("hr-1", store: false, bound: true, hq: true),
                new HrWorker("hr-2", store: false, bound: true, hq: true),
                new HrWorker("drv-1", store: false, bound: false, hq: false, warehouse: true),
            },
            20,
            "ba:street_thirdavenue",
            12);
        Assert.Equal(HrStep.Bind, hr.Step);
        Assert.Contains("drv-1", hr.Bind);
        Assert.Equal(100, hr.TrainingTarget);

        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 50f));
        Assert.True(VehicleTier.MorningDue(day: 21, lastCheckDay: 20));
        Assert.False(VehicleTier.ShouldRepair(0f));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_trained_driver_upgrades_dash_to_freight_at_95()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair
        // Winner at skill 95: replace the Dash with Freight Truck T1, then seat the same driver.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.True(WarehouseFit.Fitted(pick.Size, 42));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));

        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 95f));
        Assert.Equal(VehicleTier.Freight, VehicleTier.Pick(95f));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: Money.Reserve(500m),
            driverSkill: 95f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 95f,
            vehicleType: VehicleTier.Freight));
        Assert.False(VehicleTier.ShouldUpgrade(VehicleTier.Freight, 100f));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_under_skilled_driver_does_not_order_or_seat_freight()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair
        // Winner at skill 49: hold. No Dash, no Freight Truck T1, no seat.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: 2));
        Assert.Equal("", VehicleTier.Pick(49f));
        Assert.False(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 49f));
        Assert.False(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 49f,
            vehicleType: VehicleTier.Dash));
        Assert.False(VehicleTier.CanOperate(49f, VehicleTier.Freight));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_skill_75_orders_courier_then_morning_repair_pays_damage()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair
        // Winner at skill 75: Vord Courier D500. A damaged truck pays CalculateRepairCost on the morning check.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(75f));
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: 75f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 75f,
            vehicleType: VehicleTier.Courier));
        Assert.False(VehicleTier.CanOperate(75f, VehicleTier.Freight));
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Courier, 95f));
        Assert.True(VehicleTier.MorningDue(day: 22, lastCheckDay: 21));
        Assert.True(VehicleTier.ShouldRepair(0.5f));
        Assert.Equal(12_125m, VehicleTier.RepairCost(0.5f, VehicleTier.DashPrice));
        var repaired = VehicleTier.RepairLine(
            22,
            "ba:street_sixthavenue 12",
            1,
            0.5f,
            12_125m);
        Assert.Contains("vehicle.repaired", repaired);
        Assert.Contains("pay=" + VehicleTier.RepairPayCall, repaired);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_upgrade_sells_dash_then_empty_slot_reorders_from_seated_skill()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → empty slot refill from seated driver
        // Winner after the Dash is sold: the seated skill-76 driver still orders a Vord Courier.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(76f));
        var refillSkill = VehicleTier.OrderSkill(freeDriverSkill: 0f, seatedDriverSkill: 76f);
        Assert.Equal(76f, refillSkill);
        Assert.True(VehicleTier.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            driverSkill: refillSkill));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(refillSkill));
        WinRun.ClearPending();
    }

    private sealed class TempTier : System.IDisposable
    {
        public TempTier()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-tier").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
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
}
