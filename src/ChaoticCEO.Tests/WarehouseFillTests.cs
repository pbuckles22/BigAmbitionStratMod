using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class WarehouseFillTests
{
    [Fact]
    public void WarehouseFill_orders_only_after_the_warehouse_is_fitted()
    {
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: false,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.True(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: true,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: true,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.Equal("ba:vehicletype_freighttruckt1", WarehouseFill.VehicleType);
        Assert.Equal("ba:street_seventhavenue", WarehouseFill.StoreStreet);
        Assert.Equal(1, WarehouseFill.StoreNumber);
    }

    [Fact]
    public void WarehouseFill_holds_when_cash_cannot_cover_truck_and_delivery_after_reserve()
    {
        Assert.Equal(103_000m, WarehouseFill.Cost(WarehouseFill.CatalogPrice, WarehouseFill.DeliveryFee));
        Assert.True(WarehouseFill.Afford(103_000m, cash: 237_010.4m, reserve: 3_500m));
        Assert.False(WarehouseFill.Afford(103_000m, cash: 106_000m, reserve: 3_500m));
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 106_000m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.Equal(98_000m, WarehouseFill.CatalogPrice);
        Assert.Equal(5_000m, WarehouseFill.DeliveryFee);
    }

    [Fact]
    public void WarehouseFill_keys_an_unnamed_rented_warehouse_by_street_and_number()
    {
        Assert.Equal(
            "ba:street_twentythirdstreet 11",
            WarehouseFill.Key("", "ba:street_twentythirdstreet", 11));
        Assert.Equal(
            "ba:street_twentythirdstreet 11",
            WarehouseFill.Key(null, "ba:street_twentythirdstreet", 11));
        Assert.Equal("W7", WarehouseFill.Key("W7", "ba:street_fourthstreet", 46));
        Assert.Equal("", WarehouseFill.Key("", "", 0));

        var slots = WarehouseFill.Slots(
            businessName: "",
            street: "ba:street_twentythirdstreet",
            number: 11,
            filled: new[] { false, false },
            drivers: new[] { "", "" });
        Assert.Equal(2, slots.Count);
        Assert.Equal("ba:street_twentythirdstreet 11", slots[0].Warehouse);
        Assert.Equal(1, slots[0].Index);
        Assert.False(slots[0].Filled);
        Assert.Equal(2, slots[1].Index);
        Assert.False(slots[1].Filled);
    }

    [Fact]
    public void WarehouseFill_assigns_only_when_a_vehicle_is_ready_and_the_slot_is_empty()
    {
        Assert.False(WarehouseFill.ShouldAssign(slotFilled: false, vehicleReady: false));
        Assert.True(WarehouseFill.ShouldAssign(slotFilled: false, vehicleReady: true));
        Assert.False(WarehouseFill.ShouldAssign(slotFilled: true, vehicleReady: true));
        Assert.False(WarehouseFill.Ready(warehouseFitted: true, filledSlots: 0));
        Assert.True(WarehouseFill.Ready(warehouseFitted: true, filledSlots: 1));
        Assert.False(WarehouseFill.Ready(warehouseFitted: false, filledSlots: 1));
    }

    [Fact]
    public void WarehouseFill_records_order_and_assign_and_rejects_purchase()
    {
        Assert.Equal("Buildings.ContractVehicleForSale.Order", WarehouseFill.OrderCall);
        Assert.Equal("Entities.VehicleSlot.AssignVehicle", WarehouseFill.AssignCall);
        Assert.NotEqual("Buildings.ContractVehicleForSale.Purchase", WarehouseFill.OrderCall);
        Assert.NotEqual("UI.PurchaseVehicle.PurchaseVehicleUI.Purchase", WarehouseFill.OrderCall);
        Assert.NotEqual("UI.Smartphone.Apps.BizMan.Warehouse.DriverStation.SetUp", WarehouseFill.AssignCall);

        var line = WarehouseFill.Line(
            day: 20,
            warehouse: "ba:street_twentythirdstreet 11",
            slot: 1,
            driver: "");
        Assert.Contains("slot.filled", line);
        Assert.Contains("version=" + LoadLog.Version, line);
        Assert.Contains("day=20", line);
        Assert.Contains("warehouse=ba:street_twentythirdstreet 11", line);
        Assert.Contains("slot=1", line);
        Assert.Contains("order=" + WarehouseFill.OrderCall, line);
        Assert.Contains("assign=" + WarehouseFill.AssignCall, line);
        Assert.Contains("driver=", line);
        Assert.DoesNotContain("Purchase", line);

        var miss = WarehouseFill.MissLine(20, "cash");
        Assert.Contains("slot.missed", miss);
        Assert.Contains("reason=cash", miss);
    }

    [Fact]
    public void WarehouseFill_harvest_live_1_25_8_later_day_does_not_rewrite_slot_filled()
    {
        using var dir = new TempFill();
        var first = WarehouseFill.Record(dir.Path, 20, "ba:street_twentythirdstreet 11", 1, "");
        var again = WarehouseFill.Record(dir.Path, 21, "ba:street_twentythirdstreet 11", 1, "");
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));

        Assert.Contains("day=20", first);
        Assert.Equal(first, again);
        Assert.Single(log, line => line.StartsWith("slot.filled "));
        Assert.DoesNotContain(log, line => line.Contains("day=21") && line.StartsWith("slot.filled "));
    }

    [Fact]
    public void WarehouseFill_second_slot_still_writes_after_the_first_slot_is_recorded()
    {
        using var dir = new TempFill();
        WarehouseFill.Record(dir.Path, 20, "ba:street_twentythirdstreet 11", 1, "");
        var second = WarehouseFill.Record(dir.Path, 24, "ba:street_twentythirdstreet 11", 2, "");
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));

        Assert.Contains("slot=2", second);
        Assert.Contains("day=24", second);
        Assert.Equal(2, CountFilled(log));
    }

    [Fact]
    public void WarehouseFill_second_truck_holds_when_cash_covers_only_one()
    {
        var one = WarehouseFill.Cost(WarehouseFill.CatalogPrice, WarehouseFill.DeliveryFee);
        Assert.True(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 150_000m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.True(WarehouseFill.Afford(one, cash: 150_000m, reserve: 3_500m));
        Assert.False(WarehouseFill.Afford(one + one, cash: 150_000m, reserve: 3_500m));
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 150_000m - one,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
    }

    [Fact]
    public void WarehouseFill_game_api_records_live_order_and_assign()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5e.4", note);
        Assert.Contains("ContractVehicleForSale.Order", note);
        Assert.Contains("VehicleSlot.AssignVehicle", note);
        Assert.Contains("ba:vehicletype_freighttruckt1", note);
        var live = GameApi.Live();
        Assert.Equal("Buildings.ContractVehicleForSale.Order", live.Call("truck buy"));
        Assert.Equal("Entities.VehicleSlot.AssignVehicle", live.Call("slot assign"));
        Assert.NotEqual("Buildings.ContractVehicleForSale.Purchase", live.Call("truck buy"));
    }

    [Fact]
    public void Chain_fitted_warehouse_orders_truck_then_assigns_slot()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → order truck → assign slot → slot.filled
        // Winner after the I1 Industrial stamp: Freight Truck T1 order, then AssignVehicle. Purchase does not win.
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

        var slots = WarehouseFill.Slots(
            businessName: "",
            street: pick.Street,
            number: pick.Number,
            filled: new[] { false, false },
            drivers: new[] { "", "" });
        Assert.Equal(pick.Street + " " + pick.Number, slots[0].Warehouse);
        Assert.False(slots[0].Filled);

        Assert.True(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: slots[0].Filled,
            pending: false,
            cash: 237_010.4m,
            reserve: Money.Reserve(500m),
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.Equal("Buildings.ContractVehicleForSale.Order", WarehouseFill.OrderCall);
        Assert.NotEqual("Buildings.ContractVehicleForSale.Purchase", WarehouseFill.OrderCall);

        Assert.True(WarehouseFill.ShouldAssign(slotFilled: false, vehicleReady: true));
        Assert.Equal("Entities.VehicleSlot.AssignVehicle", WarehouseFill.AssignCall);
        Assert.True(WarehouseFill.Ready(warehouseFitted: true, filledSlots: 1));

        var line = WarehouseFill.Line(19, slots[0].Warehouse, slots[0].Index, "");
        Assert.Contains("slot.filled", line);
        Assert.Contains("order=" + WarehouseFill.OrderCall, line);
        Assert.Contains("assign=" + WarehouseFill.AssignCall, line);

        using var dir = new TempFill();
        var first = WarehouseFill.Record(dir.Path, 20, slots[0].Warehouse, slots[0].Index, "");
        var later = WarehouseFill.Record(dir.Path, 21, slots[0].Warehouse, slots[0].Index, "");
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Equal(first, later);
        Assert.Equal(1, CountFilled(log));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_unfitted_warehouse_does_not_order_a_truck()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → order truck → assign slot → slot.filled
        // Winner while pallets are still short: hold. Truck order stays off.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.False(WarehouseFit.Fitted(pick.Size, 0));
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: false,
            slotFilled: false,
            pending: false,
            cash: 237_010.4m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.False(WarehouseFill.Ready(warehouseFitted: false, filledSlots: 0));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_short_cash_holds_the_truck_order_after_the_stamp()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → order truck → assign slot → slot.filled
        // Winner when cash after reserve cannot pay the truck and delivery: hold. Ready stays false.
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
        Assert.False(WarehouseFill.ShouldOrder(
            warehouseFitted: true,
            slotFilled: false,
            pending: false,
            cash: 90_000m,
            reserve: 3_500m,
            truckPrice: WarehouseFill.CatalogPrice,
            deliveryFee: WarehouseFill.DeliveryFee));
        Assert.False(WarehouseFill.Ready(warehouseFitted: true, filledSlots: 0));
        Assert.Contains("reason=cash", WarehouseFill.MissLine(19, "cash"));
        WinRun.ClearPending();
    }

    private sealed class TempFill : IDisposable
    {
        public TempFill()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-fill").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }

    private static int CountFilled(string[] log)
    {
        var count = 0;
        foreach (var line in log)
        {
            if (line.StartsWith("slot.filled "))
            {
                count++;
            }
        }

        return count;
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
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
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
