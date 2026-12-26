using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class WarehouseFitTests
{
    [Fact]
    public void WarehouseFit_stamps_industrial_only_after_the_warehouse_is_owned()
    {
        Assert.False(WarehouseFit.ShouldFit(
            warehouseOwned: false,
            size: "I1",
            palletCount: 0));
        Assert.True(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: "I1",
            palletCount: 0));
        Assert.True(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: "I3",
            palletCount: 0));
        Assert.True(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: "H1",
            palletCount: 0));
        Assert.False(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: "I1",
            palletCount: 42));
        Assert.False(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: "I3",
            palletCount: 39));
        Assert.Equal("Industrial", WarehouseFit.Design);
        Assert.Equal("Industrial", WarehouseFit.PickDesign(new[] { "Nature", "Industrial" }));
        Assert.Equal("Industrial", WarehouseFit.PickDesign(new[] { "Industrial" }));
        Assert.Equal("", WarehouseFit.PickDesign(new[] { "Nature" }));
        Assert.Equal("", WarehouseFit.PickDesign(Array.Empty<string>()));
        Assert.Equal("", WarehouseFit.PickDesign(null));
        Assert.Equal("", WarehouseFit.PickDesign(new[] { "Warehouse I1", "Nature" }));
        Assert.Equal("Industrial", WarehouseFit.PickDesign(new[] { "Warehouse I1", "Industrial" }));
    }

    [Fact]
    public void WarehouseFit_locks_vanilla_industrial_pallet_floors_by_size()
    {
        Assert.Equal(42, WarehouseFit.PalletFloor("I1"));
        Assert.Equal(39, WarehouseFit.PalletFloor("I3"));
        Assert.Equal(24, WarehouseFit.PalletFloor("H1"));
        Assert.Equal(0, WarehouseFit.PalletFloor("I2"));
        Assert.Equal(0, WarehouseFit.PalletFloor(""));
        Assert.False(WarehouseFit.Fitted("I1", 41));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.False(WarehouseFit.Fitted("I3", 38));
        Assert.True(WarehouseFit.Fitted("I3", 39));
        Assert.False(WarehouseFit.Fitted("I1", 39));
        Assert.False(WarehouseFit.SizeMatch("I1", "I3"));
        Assert.True(WarehouseFit.SizeMatch("I1", "I1"));
        Assert.True(WarehouseFit.SizeMatch("i3", "I3"));
        Assert.Equal(2, WarehouseFit.PalletCount(new[]
        {
            "ba:itemname_palletshelf",
            "ba:itemname_deliveryspot",
            "ba:itemname_palletshelf",
            "ba:itemname_storageshelf",
        }));
        Assert.Equal(0, WarehouseFit.PalletCount(null));
        Assert.Equal("ba:itemname_palletshelf", WarehouseFit.Pallet);
    }

    [Fact]
    public void WarehouseFit_holds_when_cash_cannot_cover_the_layout_after_reserve()
    {
        Assert.Equal(90_000m, WarehouseFit.Price(layout: 100_000m, sold: 10_000m));
        Assert.Equal(0m, WarehouseFit.Price(layout: 5_000m, sold: 8_000m));
        Assert.True(WarehouseFit.Afford(price: 90_000m, cash: 237_010.4m, reserve: 3_500m));
        Assert.False(WarehouseFit.Afford(price: 90_000m, cash: 92_000m, reserve: 3_500m));
        Assert.True(WarehouseFit.Afford(price: 0m, cash: 1_000m, reserve: 3_500m));
        Assert.False(WarehouseFit.ShouldStamp(
            warehouseOwned: true,
            size: "I1",
            palletCount: 0,
            cash: 92_000m,
            reserve: 3_500m,
            layoutPrice: 100_000m,
            sold: 10_000m));
        Assert.True(WarehouseFit.ShouldStamp(
            warehouseOwned: true,
            size: "I1",
            palletCount: 0,
            cash: 237_010.4m,
            reserve: 3_500m,
            layoutPrice: 100_000m,
            sold: 10_000m));
    }

    [Fact]
    public void WarehouseFit_keeps_the_delivery_pad_and_does_not_use_retail_shelf_expansion()
    {
        Assert.True(WarehouseFit.NeedsPad(new[]
        {
            "ba:itemname_palletshelf",
            "ba:itemname_handtruckspawner",
        }));
        Assert.True(WarehouseFit.NeedsPad(new[]
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_palletshelf",
        }));
        Assert.False(WarehouseFit.NeedsPad(new[]
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_flatbedspawner",
            "ba:itemname_palletshelf",
        }));
        Assert.True(WarehouseFit.NeedsPad(null));
        Assert.Equal("ba:itemname_deliveryspot", WarehouseFit.DeliverySpot);
        Assert.Equal("ba:itemname_flatbedspawner", WarehouseFit.Flatbed);
        Assert.NotEqual("ba:itemname_storageshelf", WarehouseFit.Pallet);
        Assert.False(WarehouseFit.UsesRetailShelfExpansion());
    }

    [Fact]
    public void WarehouseFit_records_insert_layout_and_rejects_inside_load_and_firm_booking()
    {
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout",
            WarehouseFit.LayoutCall);
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            WarehouseFit.StampCall);
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            WarehouseFit.StampCall);
        Assert.NotEqual("Blueprints.BlueprintsLayoutHelper.LoadBlueprint", WarehouseFit.StampCall);
        Assert.NotEqual("BuildingRegistration.Stamp", WarehouseFit.StampCall);
        Assert.DoesNotContain("InteriorInstallationFirmContract", WarehouseFit.StampCall);
        Assert.DoesNotContain("GetBlueprintNames", WarehouseFit.LayoutCall);

        var line = WarehouseFit.Line(
            day: 19,
            street: "ba:street_twentythirdstreet",
            number: 11,
            size: "I1",
            design: "Industrial",
            pallets: 42);
        Assert.Contains("warehouse.fitted", line);
        Assert.Contains("version=" + LoadLog.Version, line);
        Assert.Contains("day=19", line);
        Assert.Contains("street=ba:street_twentythirdstreet", line);
        Assert.Contains("number=11", line);
        Assert.Contains("size=I1", line);
        Assert.Contains("design=Industrial", line);
        Assert.Contains("pallets=42", line);
        Assert.Contains("call=" + WarehouseFit.StampCall, line);
        Assert.DoesNotContain("LoadBusinessLayoutSet", line);

        var miss = WarehouseFit.MissLine(19, "cash");
        Assert.Contains("warehouse.fit.missed", miss);
        Assert.Contains("reason=cash", miss);
    }

    [Fact]
    public void WarehouseFit_game_api_records_the_remote_industrial_stamp()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5e.3", note);
        Assert.Contains("GetInteriorDesignLayout", note);
        Assert.Contains("InsertLayoutSet", note);
        Assert.Contains("Industrial", note);
        Assert.Contains("42", note);
        Assert.Contains("39", note);
        Assert.DoesNotContain(
            "| warehouse / factory / retail blueprint book | **10.5e.3**, **10.6a.3**, **10.5-rb.1** |",
            note);
        var live = GameApi.Live();
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout+BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            live.Call("warehouse blueprint"));
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            live.Call("warehouse blueprint"));
    }

    [Fact]
    public void Chain_owned_warehouse_stamps_industrial_then_verifies_pallet_slots()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots
        // Winner after the I1 rent: Industrial stamp. I3 layout does not match. Pallet floor is 42.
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
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", WarehouseRent.RentCall);

        Assert.False(WarehouseRent.NeedHealthScan(warehouseOwned: true));
        Assert.False(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: true));

        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        Assert.Equal("Industrial", WarehouseFit.PickDesign(new[] { "Nature", "Industrial" }));
        Assert.True(WarehouseFit.SizeMatch(pick.Size, "I1"));
        Assert.False(WarehouseFit.SizeMatch(pick.Size, "I3"));
        Assert.True(WarehouseFit.ShouldStamp(
            warehouseOwned: true,
            size: pick.Size,
            palletCount: 0,
            cash: 237_010.4m,
            reserve: Money.Reserve(500m),
            layoutPrice: 110_000m,
            sold: 2_000m));
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            WarehouseFit.StampCall);

        var placed = IndustrialI1Placed();
        Assert.Equal(42, WarehouseFit.PalletCount(placed));
        Assert.True(WarehouseFit.Fitted(pick.Size, WarehouseFit.PalletCount(placed)));
        Assert.False(WarehouseFit.NeedsPad(placed));
        Assert.False(WarehouseFit.ShouldFit(
            warehouseOwned: true,
            size: pick.Size,
            palletCount: WarehouseFit.PalletCount(placed)));
        Assert.False(WarehouseFit.UsesRetailShelfExpansion());
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_i3_fallback_stamps_industrial_39_and_does_not_reuse_the_i1_floor()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots
        // Winner when I1 is missing: I3 Industrial. Floor 39. I1 floor 42 does not apply.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H1", 1, 200m, 4_000m),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I3", pick.Size);
        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        Assert.Equal(39, WarehouseFit.PalletFloor(pick.Size));
        Assert.NotEqual(WarehouseFit.PalletFloor("I1"), WarehouseFit.PalletFloor(pick.Size));
        Assert.False(WarehouseFit.Fitted("I3", 38));
        Assert.True(WarehouseFit.Fitted("I3", 39));
        Assert.False(WarehouseFit.SizeMatch("I3", "I1"));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_short_cash_holds_the_stamp_and_does_not_mark_fitted()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots
        // Winner when cash after reserve cannot pay the layout: hold. Fitted stays false.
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
        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        Assert.False(WarehouseFit.ShouldStamp(
            warehouseOwned: true,
            size: pick.Size,
            palletCount: 0,
            cash: 50_000m,
            reserve: 3_500m,
            layoutPrice: 110_000m,
            sold: 0m));
        Assert.False(WarehouseFit.Fitted(pick.Size, 0));
        Assert.Contains("reason=cash", WarehouseFit.MissLine(19, "cash"));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_unowned_warehouse_never_reaches_the_industrial_stamp()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots
        // Winner while the warehouse is still unrented: hold. Industrial stamp stays off.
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
        Assert.False(WarehouseFit.ShouldFit(warehouseOwned: false, size: "I1", palletCount: 0));
        Assert.False(WarehouseFit.ShouldStamp(
            warehouseOwned: false,
            size: "I1",
            palletCount: 0,
            cash: 237_010.4m,
            reserve: 3_500m,
            layoutPrice: 110_000m,
            sold: 0m));
        WinRun.ClearPending();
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
