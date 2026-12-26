using ChaoticCEO;
using System.IO;

namespace ChaoticCEO.Tests;

public class DeliveryPadTests
{
    [Fact]
    public void DeliveryPad_keeps_one_spot_and_one_hand_truck_station()
    {
        var drop = DeliveryPad.Drop(new[]
        {
            DeliveryPad.Spot,
            "ba:itemname_treadmill",
            DeliveryPad.Truck,
        });

        Assert.Empty(drop);
        Assert.Equal("", DeliveryPad.Missing(1, 1));
    }

    [Fact]
    public void DeliveryPad_drops_a_second_copy_and_names_a_missing_hand_truck()
    {
        var drop = DeliveryPad.Drop(new[]
        {
            DeliveryPad.Spot,
            DeliveryPad.Spot,
            DeliveryPad.Truck,
            DeliveryPad.Truck,
        });

        Assert.Equal(new[] { 1, 3 }, drop);
        Assert.Equal(DeliveryPad.Truck, DeliveryPad.Missing(1, 0));
        Assert.Equal(DeliveryPad.Spot, DeliveryPad.Missing(0, 1));
        Assert.Equal(90f, DeliveryPad.Yaw(0.7071068f, 0f, 0.7071068f, 0f), 1);
        Assert.Equal(0f, DeliveryPad.Yaw(1f, 0f, 0f, 0f), 1);
    }

    [Fact]
    public void DeliveryPad_copies_the_blueprint_offset_from_the_treadmill()
    {
        DeliveryPad.At(998.785f, 9.475f, 997.76f, 2.5f, 1007.76f, 2.5f, 0f, out var x, out var z);

        Assert.Equal(1008.785f, x, 3);
        Assert.Equal(9.475f, z, 3);
    }

    [Fact]
    public void DeliveryPad_leaves_a_lone_hand_truck_when_there_is_no_spot()
    {
        var drop = DeliveryPad.Drop(new[] { DeliveryPad.Truck });

        Assert.Empty(drop);
    }

    [Fact]
    public void Chain_gym_catalog_keeps_one_delivery_pad()
    {
        // Chain: rent → gym catalog → one delivery spot and one hand truck
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 22, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        var pads = new[] { DeliveryPad.Spot, DeliveryPad.Truck };
        var drop = DeliveryPad.Drop(pads);

        Assert.True(rent.Rented);
        Assert.Equal(22, rent.Number);
        Assert.Equal("ba:businesstype_gym", pick.BusinessType);
        Assert.Equal("GymWholesalers", pick.Layout);
        Assert.Empty(drop);
        Assert.Equal("", DeliveryPad.Missing(1, 1));
        Assert.Equal(DeliveryPad.Spot, pads[0]);
        Assert.Equal(DeliveryPad.Truck, pads[1]);
    }

    [Fact]
    public void Chain_gym_catalog_places_the_blueprint_delivery_square_and_hand_truck()
    {
        // Chain: rent → gym catalog → blueprint delivery spot and hand truck
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        DeliveryPad.At(998.785f, 9.475f, 997.76f, 2.5f, 997.76f, 2.5f, 0f, out var spotX, out var spotZ);
        DeliveryPad.At(996.902f, 9.138f, 997.76f, 2.5f, 997.76f, 2.5f, 0f, out var truckX, out var truckZ);

        Assert.True(rent.Rented);
        Assert.Equal(15, rent.Number);
        Assert.Equal("GymWholesalers", pick.Layout);
        Assert.Equal(998.785f, spotX, 3);
        Assert.Equal(9.475f, spotZ, 3);
        Assert.Equal(996.902f, truckX, 3);
        Assert.Equal(9.138f, truckZ, 3);
        Assert.True(DeliveryPad.Near(spotX, spotZ, 998.785f, 9.475f));
        Assert.False(DeliveryPad.Near(truckX, truckZ, spotX, spotZ));
    }

    [Fact]
    public void Chain_rent_florist_catalog_copies_the_blueprint_pads()
    {
        // Chain: rent → florist catalog → blueprint delivery spot and hand truck
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api, "ba:businesstype_florist");

        Assert.True(rent.Rented);
        Assert.Equal("ba:businesstype_florist", pick.BusinessType);
        Assert.Equal("FloristWholesalers", pick.Layout);
        Assert.True(pick.Loaded);
        Assert.True(DeliveryPad.Copies(pick.BusinessType));
        Assert.True(DeliveryPad.Copies("ba:businesstype_giftshop"));
        Assert.True(DeliveryPad.Copies("ba:businesstype_fastfoodrestaurant"));
        Assert.False(DeliveryPad.Copies(""));
    }

    [Fact]
    public void DeliveryPad_old_kept_line_does_not_block_a_new_build()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-pad-" + Guid.NewGuid().ToString("N")));
        try
        {
            var folder = Path.Combine(dir.FullName, LoadLog.ModId);
            Directory.CreateDirectory(folder);
            LoadLog.WriteAllText(
                Path.Combine(folder, "ceo.log"),
                "delivery.kept version=1.21.13.1 day=17 street=ba:street_seventhavenue number=20 spots=1 trucks=1 dropped=0 placed=0\n");

            Assert.False(DeliveryPad.Kept(dir.FullName, "ba:street_seventhavenue", 20));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void DeliveryPad_installs_the_blueprint_pose_and_rejects_the_prefab_default()
    {
        // A1 GymWholesalers. The authored spot is clear. The uniform locker is the prefab default that clips.
        const float lockerX = 997.25f;
        const float lockerZ = 5.75f;
        var installed = DeliveryPad.Install(
            hasLayoutPad: true,
            layoutX: 998.785f,
            layoutZ: 9.475f,
            anchorLayoutX: 997.755f,
            anchorLayoutZ: 2.496f,
            anchorX: 997.755f,
            anchorZ: 2.496f,
            buildingYaw: 0f,
            out var x,
            out var z);

        Assert.True(installed);
        Assert.Equal(998.785f, x, 2);
        Assert.Equal(9.475f, z, 2);
        Assert.False(DeliveryPad.Near(x, z, lockerX, lockerZ));
        var truck = DeliveryPad.Install(
            hasLayoutPad: true,
            layoutX: 996.902f,
            layoutZ: 9.138f,
            anchorLayoutX: 997.755f,
            anchorLayoutZ: 2.496f,
            anchorX: 997.755f,
            anchorZ: 2.496f,
            buildingYaw: 0f,
            out var truckX,
            out var truckZ);
        Assert.True(truck);
        Assert.Equal(996.902f, truckX, 2);
        Assert.Equal(9.138f, truckZ, 2);
        Assert.False(DeliveryPad.Near(truckX, truckZ, x, z));
        Assert.False(DeliveryPad.Near(truckX, truckZ, lockerX, lockerZ));
        Assert.False(DeliveryPad.Install(
            hasLayoutPad: false,
            layoutX: 998.785f,
            layoutZ: 9.475f,
            anchorLayoutX: 997.755f,
            anchorLayoutZ: 2.496f,
            anchorX: lockerX,
            anchorZ: lockerZ,
            buildingYaw: 0f,
            out _,
            out _));
        Assert.False(DeliveryPad.Accept(fromBlueprint: false, spots: 1, trucks: 1));
        Assert.True(DeliveryPad.Accept(fromBlueprint: true, spots: 1, trucks: 1));
    }

    [Fact]
    public void Chain_rent_gym_installs_the_blueprint_pad_not_the_prefab_locker()
    {
        // Chain: rent → gym catalog → blueprint delivery spot, not the prefab locker
        const float lockerX = 997.25f;
        const float lockerZ = 5.75f;
        var api = GameApi.Live();
        var rent = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 26, 40m) },
            cash: 15000m,
            anyRented: false,
            api);
        var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        var installed = DeliveryPad.Install(
            hasLayoutPad: pick.Layout == "GymWholesalers",
            layoutX: 998.785f,
            layoutZ: 9.475f,
            anchorLayoutX: 997.755f,
            anchorLayoutZ: 2.496f,
            anchorX: 1007.755f,
            anchorZ: 2.496f,
            buildingYaw: 0f,
            out var x,
            out var z);

        Assert.True(rent.Rented);
        Assert.Equal(26, rent.Number);
        Assert.Equal("ba:businesstype_gym", pick.BusinessType);
        Assert.Equal("GymWholesalers", pick.Layout);
        Assert.True(installed);
        Assert.Equal(1008.785f, x, 2);
        Assert.Equal(9.475f, z, 2);
        Assert.False(DeliveryPad.Near(x, z, lockerX, lockerZ));
        Assert.True(DeliveryPad.Accept(installed, spots: 1, trucks: 1));
        Assert.False(DeliveryPad.Accept(fromBlueprint: false, spots: 1, trucks: 1));
    }

    [Fact]
    public void DeliveryPad_ReadyForPad_requires_non_pad_furniture_before_logging_kept()
    {
        Assert.False(DeliveryPad.ReadyForPad("ba:businesstype_gym", "GymWholesalers", hasNonPadItems: false));
        Assert.True(DeliveryPad.ReadyForPad("ba:businesstype_gym", "GymWholesalers", hasNonPadItems: true));
    }

    [Fact]
    public void DeliveryPad_remembers_a_kept_pad_after_the_log_moves_on()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-pad-" + Guid.NewGuid().ToString("N")));
        try
        {
            var folder = Path.Combine(dir.FullName, LoadLog.ModId);
            Directory.CreateDirectory(folder);
            var log = Path.Combine(folder, "ceo.log");
            var line = DeliveryPad.Line(4, "ba:street_seventhavenue", 20, 1, 1, 0, 0);
            LoadLog.WriteAllText(log, line + Environment.NewLine);

            Assert.True(DeliveryPad.Kept(dir.FullName, "ba:street_seventhavenue", 20));

            LoadLog.WriteAllText(log, "day.rolled day=5" + Environment.NewLine);

            Assert.Contains("number=20", LoadLog.ReadAllText(DeliveryPad.PadPath(dir.FullName)));
            Assert.True(DeliveryPad.Kept(dir.FullName, "ba:street_seventhavenue", 20));
            Assert.False(DeliveryPad.Kept(dir.FullName, "ba:street_seventhavenue", 21));

            DeliveryPad.Record(dir.FullName, DeliveryPad.Line(6, "ba:street_seventhavenue", 21, 1, 1, 0, 0));
            LoadLog.WriteAllText(log, "day.rolled day=7" + Environment.NewLine);
            Assert.True(DeliveryPad.Kept(dir.FullName, "ba:street_seventhavenue", 21));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_gym_remembers_the_kept_pad_after_the_log_moves_on()
    {
        // Chain: rent → gym catalog → record kept pad → remembered after the log moves on
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-pad-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 22, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            var line = DeliveryPad.Line(3, rent.Street, rent.Number, 1, 1, 0, 0);
            DeliveryPad.Record(dir.FullName, line);
            Assert.True(DeliveryPad.Kept(dir.FullName, rent.Street, rent.Number));
            var log = Path.Combine(dir.FullName, LoadLog.ModId, "ceo.log");
            LoadLog.WriteAllText(log, "day.rolled day=4" + Environment.NewLine);

            Assert.True(rent.Rented);
            Assert.Equal(22, rent.Number);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Equal("GymWholesalers", pick.Layout);
            Assert.True(DeliveryPad.Kept(dir.FullName, rent.Street, rent.Number));
            Assert.False(DeliveryPad.Kept(dir.FullName, rent.Street, rent.Number + 1));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_rent_gym_new_session_forgets_the_kept_pad()
    {
        // Chain: rent → gym catalog → record kept pad → new session archives it and forgets it
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-pad-" + Guid.NewGuid().ToString("N")));
        try
        {
            var api = GameApi.Live();
            var rent = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 22, 40m) },
                cash: 15000m,
                anyRented: false,
                api);
            var pick = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
            DeliveryPad.Record(dir.FullName, DeliveryPad.Line(3, rent.Street, rent.Number, 1, 1, 0, 0));
            Assert.True(DeliveryPad.Kept(dir.FullName, rent.Street, rent.Number));

            LoadLog.StartSession(dir.FullName);

            var archived = Path.Combine(dir.FullName, LoadLog.ModId, "games", "1", "delivery-kept.txt");
            Assert.True(rent.Rented);
            Assert.Equal("ba:businesstype_gym", pick.BusinessType);
            Assert.Contains("number=" + rent.Number.ToString(), LoadLog.ReadAllText(archived));
            Assert.False(File.Exists(DeliveryPad.PadPath(dir.FullName)));
            Assert.False(DeliveryPad.Kept(dir.FullName, rent.Street, rent.Number));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
