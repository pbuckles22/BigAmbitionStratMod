using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class StoreWalkTests
{
    private const string Gift = "ba:itemname_cheapgift";

    [Fact]
    public void One_morning_of_the_one_stocked_store_is_ready()
    {
        var shelf = RemoteShelf.StockLine(4, "ba:street_seventhavenue", 22, Gift, displayCap: 40, boxes: 3);
        var morning = StoreWalk.Morning(shelf, openStores: 1, mornings: 1);

        Assert.True(morning.Ready);
        Assert.Equal("ready", morning.Reason);
        Assert.Contains("store.ready ", morning.Line);
        Assert.Contains("street=ba:street_seventhavenue", morning.Line);
        Assert.Contains("number=22", morning.Line);
        Assert.Contains("stores=1", morning.Line);
        Assert.Contains("mornings=1", morning.Line);
        Assert.Contains("item=" + Gift, morning.Line);
        Assert.DoesNotContain("walkin.", morning.Line);
        Assert.DoesNotContain("HireBoard", morning.Line);
    }

    [Fact]
    public void Frame1_zero_despawn_and_a_walkable_aisle_passes()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
        var partner = Facing(wall);
        var floor = OpenRoom(994f, 1002f, 52f, 58f);
        var walkable = StoreWalk.ShelvesWalkable(floor, new[] { wall, partner });
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 2, staffAfter: 2, walkable);

        Assert.True(walkable);
        Assert.True(spot.Passed);
        Assert.Equal(0, spot.Despawn);
        Assert.True(spot.Walkable);
        Assert.Equal("checked", spot.Reason);
        Assert.Contains("walkin.checked ", spot.Line);
        Assert.Contains("frame=1", spot.Line);
        Assert.Contains("despawn=0", spot.Line);
        Assert.Contains("walkable=true", spot.Line);
        Assert.Contains("staff=2", spot.Line);
        Assert.DoesNotContain("walkin.missed ", spot.Line);
    }

    [Fact]
    public void Chain_remote_shelf_one_store_ready_walk_in()
    {
        // Chain: remote shelf → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[]
                {
                    new RentLot("ba:street_high", 2, 80m),
                    new RentLot("ba:street_seventhavenue", 22, 33m),
                },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 4);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var layoutLine = Starter.Stamp(dir.FullName, pick, rented, 4);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                4,
                "station-1");
            var cashierLine = RemoteCashier.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                opsLine,
                pick,
                4,
                new[]
                {
                    new ServiceRegister("reg-1", Cashier.Skill),
                    new ServiceRegister("station-1", StoreOps.CleanerSkill),
                },
                OpenWeek(),
                null,
                null);
            var shelfLine = RemoteShelf.Open(
                dir.FullName,
                rented,
                cashierLine,
                4,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: 0);
            var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
            var recorded = StoreWalk.Open(
                dir.FullName,
                shelfLine,
                openStores: 1,
                mornings: 1,
                frame: 1,
                staffBefore: 2,
                staffAfter: 2,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { wall, Facing(wall) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=ba:street_seventhavenue", rentLine);
            Assert.StartsWith("layout.stamped ", layoutLine);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.Contains("hire.cashier ", cashierLine);
            Assert.Contains("shelf.remote ", shelfLine);
            Assert.True(CapOf(shelfLine) > 0);
            Assert.Contains("store.ready ", recorded);
            Assert.Contains("street=ba:street_seventhavenue", recorded);
            Assert.Contains("number=22", recorded);
            Assert.Contains("walkin.checked ", recorded);
            Assert.Contains("despawn=0", recorded);
            Assert.Contains("walkable=true", recorded);
            Assert.True(
                text.IndexOf("shelf.remote ", StringComparison.Ordinal)
                < text.IndexOf("store.ready ", StringComparison.Ordinal));
            Assert.True(
                text.IndexOf("store.ready ", StringComparison.Ordinal)
                < text.IndexOf("walkin.checked ", StringComparison.Ordinal));
            Assert.DoesNotContain("walkin.missed ", text);
            Assert.DoesNotContain("HireBoard", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Twenty_day_apartment_lockdown_is_not_the_one_morning_check()
    {
        var locked = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 20);
        var idle = StoreWalk.Morning("", openStores: 1, mornings: 20);

        Assert.False(locked.Ready);
        Assert.Equal("not-one-morning", locked.Reason);
        Assert.Equal("", locked.Line);
        Assert.False(idle.Ready);
        Assert.Equal("not-one-morning", idle.Reason);
        Assert.DoesNotContain("store.ready ", locked.Line);
    }

    [Fact]
    public void A_second_open_store_is_not_this_check()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 2, mornings: 1);

        Assert.False(morning.Ready);
        Assert.Equal("not-one-store", morning.Reason);
        Assert.Equal("", morning.Line);
    }

    [Fact]
    public void A_stocked_shelf_box_makes_the_one_store_ready()
    {
        var box = StorageShelf.BoxLine(
            new ShelfStock(Gift, units: 250, displayCap: 300, boxSize: 300),
            day: 2,
            street: "ba:street_seventhavenue",
            number: 30);
        var morning = StoreWalk.Morning(box, openStores: 1, mornings: 1);
        var empty = StorageShelf.BoxLine(
            new ShelfStock(Gift, units: 0, displayCap: 0, boxSize: 300),
            day: 2,
            street: "ba:street_seventhavenue",
            number: 30);

        Assert.True(StoreWalk.Notes(box));
        Assert.False(StoreWalk.Notes(empty));
        Assert.True(morning.Ready);
        Assert.Contains("store.ready ", morning.Line);
        Assert.Contains("street=ba:street_seventhavenue", morning.Line);
        Assert.Contains("number=30", morning.Line);
        Assert.Contains("item=" + Gift, morning.Line);
        Assert.False(StoreWalk.Morning(empty, openStores: 1, mornings: 1).Ready);
    }

    [Fact]
    public void Chain_shelf_box_one_store_ready_walk_in()
    {
        // Chain: shelf box → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-box-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var box = StorageShelf.BoxLine(
                new ShelfStock(Gift, units: 250, displayCap: 40, boxSize: 100),
                day: 2,
                street: "ba:street_seventhavenue",
                number: 30);
            var logPath = LoadLog.CeoLogPath(dir.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            LoadLog.WriteAllText(logPath, box + Environment.NewLine);
            var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
            var recorded = StoreWalk.Open(
                dir.FullName,
                box,
                openStores: 1,
                mornings: 1,
                frame: 1,
                staffBefore: 2,
                staffAfter: 2,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { wall, Facing(wall) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("shelf.box ", box);
            Assert.Contains("displayCap=40", box);
            Assert.Contains("store.ready ", recorded);
            Assert.Contains("walkin.checked ", recorded);
            Assert.Contains("despawn=0", recorded);
            Assert.True(
                text.IndexOf("shelf.box ", StringComparison.Ordinal)
                < text.IndexOf("store.ready ", StringComparison.Ordinal));
            Assert.True(
                text.IndexOf("store.ready ", StringComparison.Ordinal)
                < text.IndexOf("walkin.checked ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void A_shelf_that_did_not_stock_is_not_ready()
    {
        var morning = StoreWalk.Morning("", openStores: 1, mornings: 1);

        Assert.False(morning.Ready);
        Assert.Equal("noshelf", morning.Reason);
        Assert.Equal("", morning.Line);
    }

    [Fact]
    public void Frame1_despawn_fails_the_walk_in()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 2, staffAfter: 1, walkable: true);

        Assert.False(spot.Passed);
        Assert.Equal(1, spot.Despawn);
        Assert.Equal("frame1-despawn", spot.Reason);
        Assert.Contains("walkin.missed ", spot.Line);
        Assert.Contains("reason=frame1-despawn", spot.Line);
        Assert.Contains("despawn=1", spot.Line);
        Assert.Contains("walkable=true", spot.Line);
        Assert.DoesNotContain("walkin.checked ", spot.Line);
    }

    [Fact]
    public void A_buried_aisle_fails_the_walk_in()
    {
        StorageShelf.ApplyGap(0f);
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var rear = new ShelfSpot(997f, 8.5f, 90f, width: 2.97f, depth: 0.50f);
        var front = new ShelfSpot(997.5f, 8.5f, 90f, width: 2.97f, depth: 0.50f);
        var floor = OpenRoom(995f, 1002f, 6f, 11f);
        var walkable = StoreWalk.ShelvesWalkable(floor, new[] { rear, front });
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 2, staffAfter: 2, walkable);

        Assert.False(walkable);
        Assert.False(spot.Passed);
        Assert.Equal(0, spot.Despawn);
        Assert.Equal("blocked", spot.Reason);
        Assert.Contains("walkin.missed ", spot.Line);
        Assert.Contains("reason=blocked", spot.Line);
        Assert.Contains("walkable=false", spot.Line);
    }

    [Fact]
    public void Frame1_despawn_wins_when_the_aisle_is_also_blocked()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 2, staffAfter: 0, walkable: false);

        Assert.False(spot.Passed);
        Assert.Equal(2, spot.Despawn);
        Assert.Equal("frame1-despawn", spot.Reason);
        Assert.Contains("reason=frame1-despawn", spot.Line);
        Assert.Contains("walkable=false", spot.Line);
        Assert.DoesNotContain("reason=blocked", spot.Line);
    }

    [Fact]
    public void Frame_0_is_not_the_spot_check()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 0, staffBefore: 2, staffAfter: 0, walkable: true);

        Assert.False(spot.Passed);
        Assert.Equal("not-frame1", spot.Reason);
        Assert.Equal("", spot.Line);
    }

    [Fact]
    public void Staff_present_on_frame_1_is_not_unstaffed()
    {
        // Harvest: day-2 walkin.missed reason=unstaffed staff=2 while bodies were present.
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 0, staffAfter: 2, walkable: true);

        Assert.Equal(0, spot.Despawn);
        Assert.NotEqual("unstaffed", spot.Reason);
        Assert.True(spot.Passed);
        Assert.Contains("walkin.checked ", spot.Line);
        Assert.Contains("staff=2", spot.Line);
    }

    [Fact]
    public void Chain_shelf_box_ready_then_frame_1_staff_that_arrive_are_checked()
    {
        // Chain: shelf box → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-present-" + Guid.NewGuid().ToString("N")));
        try
        {
            var shelfLine = StorageShelf.BoxLine(
                new ShelfStock(Gift, units: 250, displayCap: 40, boxSize: 100),
                day: 2,
                street: "ba:street_seventhavenue",
                number: 30);
            StoreWalk.Append(dir.FullName, shelfLine);
            var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
            var recorded = StoreWalk.Open(
                dir.FullName,
                shelfLine,
                openStores: 1,
                mornings: 1,
                frame: 1,
                staffBefore: 0,
                staffAfter: 2,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { wall, Facing(wall) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("shelf.box ", shelfLine);
            Assert.Contains("store.ready ", recorded);
            Assert.Contains("walkin.checked ", recorded);
            Assert.Contains("staff=2", recorded);
            Assert.DoesNotContain("reason=unstaffed", text);
            Assert.True(
                text.IndexOf("store.ready ", StringComparison.Ordinal)
                < text.IndexOf("walkin.checked ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void An_unstaffed_walk_in_does_not_pass()
    {
        var morning = StoreWalk.Morning(Stocked(), openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 0, staffAfter: 0, walkable: true);

        Assert.False(spot.Passed);
        Assert.Equal("unstaffed", spot.Reason);
        Assert.Contains("walkin.missed ", spot.Line);
        Assert.Contains("reason=unstaffed", spot.Line);
        Assert.DoesNotContain("walkin.checked ", spot.Line);
    }

    [Fact]
    public void A_walk_in_before_the_store_is_ready_does_not_pass()
    {
        var morning = StoreWalk.Morning("", openStores: 1, mornings: 1);
        var spot = StoreWalk.Spot(morning, frame: 1, staffBefore: 2, staffAfter: 2, walkable: true);

        Assert.False(spot.Passed);
        Assert.Equal("not-ready", spot.Reason);
        Assert.Equal("", spot.Line);
    }

    [Fact]
    public void Chain_remote_shelf_walk_in_misses_when_frame1_despawns()
    {
        // Chain: remote shelf → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-despawn-" + Guid.NewGuid().ToString("N")));
        try
        {
            var shelfLine = ShelfOf(dir.FullName);
            var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
            var recorded = StoreWalk.Open(
                dir.FullName,
                shelfLine,
                openStores: 1,
                mornings: 1,
                frame: 1,
                staffBefore: 2,
                staffAfter: 1,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { wall, Facing(wall) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("shelf.remote ", shelfLine);
            Assert.Contains("store.ready ", recorded);
            Assert.Contains("walkin.missed ", recorded);
            Assert.Contains("reason=frame1-despawn", recorded);
            Assert.DoesNotContain("walkin.checked ", text);
            Assert.True(
                text.IndexOf("shelf.remote ", StringComparison.Ordinal)
                < text.IndexOf("store.ready ", StringComparison.Ordinal));
            Assert.True(
                text.IndexOf("store.ready ", StringComparison.Ordinal)
                < text.IndexOf("walkin.missed ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_remote_shelf_pause_is_not_one_store_ready()
    {
        // Chain: remote shelf → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-pause-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 22, 33m) },
                cash: 15000m,
                anyRented: false,
                api);
            Rent.Record(dir.FullName, rented, 4);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                4,
                "station-1");
            var cashierLine = RemoteCashier.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                opsLine,
                pick,
                4,
                new[]
                {
                    new ServiceRegister("reg-1", Cashier.Skill),
                    new ServiceRegister("station-1", StoreOps.CleanerSkill),
                },
                OpenWeek(),
                null,
                null);
            var shelfLine = RemoteShelf.Open(
                dir.FullName,
                rented,
                cashierLine,
                4,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: RemoteShelf.HealStrikeMax);
            var recorded = StoreWalk.Open(
                dir.FullName,
                shelfLine,
                openStores: 1,
                mornings: 1,
                frame: 1,
                staffBefore: 2,
                staffAfter: 2,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("breaker.tripped ", shelfLine);
            Assert.Contains("slug=heal-strike-windup", shelfLine);
            Assert.Equal("", recorded);
            Assert.DoesNotContain("store.ready ", text);
            Assert.DoesNotContain("walkin.checked ", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_twenty_mornings_do_not_replace_the_one_morning_check()
    {
        // Chain: remote shelf → one store ready → walk-in
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-walk-lock-" + Guid.NewGuid().ToString("N")));
        try
        {
            var shelfLine = ShelfOf(dir.FullName);
            var wall = new ShelfSpot(995.5f, 54.5f, 90f, width: 2.97f, depth: 0.50f);
            var recorded = StoreWalk.Open(
                dir.FullName,
                shelfLine,
                openStores: 1,
                mornings: 20,
                frame: 1,
                staffBefore: 2,
                staffAfter: 2,
                floor: OpenRoom(994f, 1002f, 52f, 58f),
                seats: new[] { wall, Facing(wall) });
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("shelf.remote ", shelfLine);
            Assert.Equal("", recorded);
            Assert.DoesNotContain("store.ready ", text);
            Assert.DoesNotContain("walkin.checked ", text);
            Assert.DoesNotContain("walkin.missed ", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    private static string ShelfOf(string dir)
    {
        CeoLedger.Clear();
        var api = GameApi.Live();
        var rented = Rent.Choose(
            new[] { new RentLot("ba:street_seventhavenue", 22, 33m) },
            cash: 15000m,
            anyRented: false,
            api);
        Rent.Record(dir, rented, 4);
        var pick = Starter.Choose(
            new[] { new StarterOffer("ba:businesstype_giftshop", "GiftShopWholesalers", 40m) },
            alreadyOpen: false,
            api);
        var opsLine = RemoteOps.Open(
            dir,
            rented,
            entered: false,
            layoutApplied: true,
            pick,
            StoreFixtures.GiftShopWholesalers(),
            StoreOps.Opening(),
            4,
            "station-1");
        var cashierLine = RemoteCashier.Open(
            dir,
            rented,
            entered: false,
            layoutApplied: true,
            opsLine,
            pick,
            4,
            new[]
            {
                new ServiceRegister("reg-1", Cashier.Skill),
                new ServiceRegister("station-1", StoreOps.CleanerSkill),
            },
            OpenWeek(),
            null,
            null);
        return RemoteShelf.Open(
            dir,
            rented,
            cashierLine,
            4,
            Gift,
            displayCap: 0,
            nested: new[] { new NestedCargo(Gift, 65) },
            priorUnmet: 0);
    }

    private static string Stocked()
    {
        return RemoteShelf.StockLine(4, "ba:street_seventhavenue", 22, Gift, displayCap: 40, boxes: 3);
    }

    private static ShelfSpot Facing(ShelfSpot wall)
    {
        StorageShelf.ApplyGap(0f);
        var step = StorageShelf.AisleCenterStep(wall.Depth);
        return new ShelfSpot(wall.X + step, wall.Z, 270f, wall.Width, wall.Depth);
    }

    private static ShelfFloor OpenRoom(float xLow, float xHigh, float zLow, float zHigh)
    {
        var cells = new List<ShelfCell>();
        for (var x = xLow + 0.125f; x < xHigh; x += 0.25f)
        {
            for (var z = zLow + 0.125f; z < zHigh; z += 0.25f)
            {
                cells.Add(new ShelfCell(x, z, true));
            }
        }

        return new ShelfFloor(0.25f, cells);
    }

    private static int CapOf(string line)
    {
        const string key = "displayCap=";
        var at = line.IndexOf(key, StringComparison.Ordinal);
        if (at < 0)
        {
            return 0;
        }

        var start = at + key.Length;
        var end = line.IndexOf(' ', start);
        var token = end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        return int.TryParse(token, out var cap) ? cap : 0;
    }

    private static bool[] OpenWeek()
    {
        return new[] { true, true, true, true, true, true, false };
    }
}
