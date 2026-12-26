using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class RemoteShelfTests
{
    private const string Gift = "ba:itemname_cheapgift";

    private const string Soda = "ba:itemname_sodacan";

    [Fact]
    public void Nested_boxes_with_an_empty_display_stock_that_shelf()
    {
        var plan = RemoteShelf.Decide(
            cashierApplied: true,
            day: 4,
            street: "ba:street_seventhavenue",
            number: 15,
            item: Gift,
            displayCap: 0,
            nested: new[] { new NestedCargo(Gift, 65), new NestedCargo(StorageShelf.Item, 1) },
            priorUnmet: 0);

        Assert.True(plan.Stock);
        Assert.False(plan.Tripped);
        Assert.True(plan.DisplayCap > 0);
        Assert.Equal(65, plan.Boxes);
        Assert.Equal("stock", plan.Reason);
        Assert.Contains("shelf.remote ", plan.Line);
        Assert.Contains("item=" + Gift, plan.Line);
        Assert.Contains("displayCap=" + plan.DisplayCap.ToString(), plan.Line);
        Assert.Contains("boxes=65", plan.Line);
        Assert.DoesNotContain("displayCap=0", plan.Line);
        Assert.DoesNotContain("HireBoard", plan.Line);
        Assert.DoesNotContain("hire.cashier", plan.Line);
    }

    [Fact]
    public void Three_identical_unmet_shelf_heals_pause_that_entity()
    {
        var unmet = 0;
        for (var i = 0; i < RemoteShelf.HealStrikeMax; i++)
        {
            var attempt = Decide(Gift, displayCap: 0, priorUnmet: unmet);
            Assert.True(attempt.Stock);
            Assert.False(attempt.Tripped);
            unmet = RemoteShelf.Record(unmet, met: false);
        }

        Assert.Equal(RemoteShelf.HealStrikeMax, unmet);
        Assert.True(RemoteShelf.Paused(unmet));
        var paused = Decide(Gift, displayCap: 0, priorUnmet: unmet);
        Assert.False(paused.Stock);
        Assert.True(paused.Tripped);
        Assert.Equal("heal-strike-windup", paused.Reason);
        Assert.Contains("breaker.tripped ", paused.Line);
        Assert.Contains("slug=heal-strike-windup", paused.Line);
        Assert.Contains("street=ba:street_seventhavenue", paused.Line);
        Assert.Contains("number=15", paused.Line);
        Assert.Contains("item=" + Gift, paused.Line);
        Assert.DoesNotContain("shelf.remote ", paused.Line);
    }

    [Fact]
    public void A_paused_shelf_does_not_stop_a_different_entity()
    {
        var paused = Decide(Gift, displayCap: 0, priorUnmet: RemoteShelf.HealStrikeMax);
        var other = Decide(Soda, displayCap: 0, priorUnmet: 0, boxes: 10);

        Assert.True(paused.Tripped);
        Assert.False(paused.Stock);
        Assert.True(other.Stock);
        Assert.False(other.Tripped);
        Assert.True(other.DisplayCap > 0);
        Assert.Equal(10, other.Boxes);
        Assert.Equal(Soda, other.Item);
    }

    [Fact]
    public void Nested_furniture_is_not_a_product_box()
    {
        var plan = RemoteShelf.Decide(
            cashierApplied: true,
            day: 4,
            street: "ba:street_seventhavenue",
            number: 15,
            item: Gift,
            displayCap: 0,
            nested: new[] { new NestedCargo(StorageShelf.Item, 2) },
            priorUnmet: 0);

        Assert.False(plan.Stock);
        Assert.False(plan.Tripped);
        Assert.Equal(0, plan.DisplayCap);
        Assert.Equal(0, plan.Boxes);
        Assert.Equal("nobox", plan.Reason);
        Assert.Equal("", plan.Line);
    }

    [Fact]
    public void A_shelf_that_already_shows_the_item_is_left_alone()
    {
        var plan = Decide(Gift, displayCap: 30, priorUnmet: 0);

        Assert.False(plan.Stock);
        Assert.Equal(30, plan.DisplayCap);
        Assert.Equal("shown", plan.Reason);
        Assert.Equal("", plan.Line);
    }

    [Fact]
    public void The_shelf_waits_until_the_cashier_is_on()
    {
        var plan = RemoteShelf.Decide(
            cashierApplied: false,
            day: 4,
            street: "ba:street_seventhavenue",
            number: 15,
            item: Gift,
            displayCap: 0,
            nested: new[] { new NestedCargo(Gift, 65) },
            priorUnmet: 0);

        Assert.False(plan.Stock);
        Assert.Equal("nocashier", plan.Reason);
        Assert.Equal("", plan.Line);
    }

    [Fact]
    public void An_uncached_selling_fixture_still_has_display_cap_when_it_sells_the_box()
    {
        Assert.True(RemoteShelf.UncachedCap("ba:itemname_productpanel", Gift, Gift, boxSize: 20) > 0);
        Assert.Equal(0, RemoteShelf.UncachedCap("ba:itemname_storageshelf", Gift, Gift, boxSize: 20));
        Assert.Equal(0, RemoteShelf.UncachedCap("ba:itemname_productpanel", Gift, Soda, boxSize: 20));
        Assert.Equal(0, RemoteShelf.UncachedCap("ba:itemname_productpanel", Gift, Gift, boxSize: 0));
        Assert.True(Wholesaler.IsSellingFixture("ba:itemname_productpanel"));
        Assert.False(Wholesaler.IsSellingFixture("ba:itemname_storageshelf"));
        Assert.False(Wholesaler.IsSellingFixture("ba:itemname_cashregister"));
    }

    [Fact]
    public void A_met_heal_clears_the_strike_count()
    {
        var unmet = RemoteShelf.Record(2, met: false);
        Assert.Equal(RemoteShelf.HealStrikeMax, unmet);
        Assert.Equal(0, RemoteShelf.Record(unmet, met: true));
    }

    [Fact]
    public void A_cashier_shift_stocks_the_shelf_without_another_hire()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-shelf-shift-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rent = new BuildingRent("ba:street_ninthavenue", 15, true, api.Call("rent"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var hired = Cashier.Hire(
                rent,
                pick,
                Wholesaler.Sign(rent, pick, Wholesaler.StageOne(), alreadySigned: false, api),
                alreadyHired: false,
                api);
            var plan = RemoteCashier.Decide(
                false,
                hired,
                new[]
                {
                    new ServiceRegister("reg-1", Cashier.Skill),
                    new ServiceRegister("station-1", StoreOps.CleanerSkill),
                },
                OpenWeek(),
                null,
                null);
            var shift = RemoteCashier.Note(dir.FullName, rent, 23, plan, "reg-1");
            var shelf = RemoteShelf.Open(
                dir.FullName,
                rent,
                shift,
                23,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: 0);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("cashier.shift ", shift);
            Assert.DoesNotContain("hire.cashier ", shift);
            Assert.Contains("shelf.remote ", shelf);
            Assert.True(CapOf(shelf) > 0);
            Assert.Equal(0, CountOf(text, "hire.cashier "));
            Assert.DoesNotContain("HireBoard", text);
            Assert.True(
                text.IndexOf("cashier.shift ", StringComparison.Ordinal)
                < text.IndexOf("shelf.remote ", StringComparison.Ordinal));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_cashier_remote_shelf()
    {
        // Chain: cashier remote → shelf
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-shelf-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[]
                {
                    new RentLot("ba:street_high", 2, 80m),
                    new RentLot("ba:street_ninthavenue", 15, 33m),
                },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 23);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var layoutLine = Starter.Stamp(dir.FullName, pick, rented, 23);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                23,
                "station-1");
            var registers = new[]
            {
                new ServiceRegister("reg-1", Cashier.Skill),
                new ServiceRegister("station-1", StoreOps.CleanerSkill),
            };
            var hired = Cashier.Hire(
                rented,
                pick,
                Wholesaler.Sign(rented, pick, Wholesaler.StageOne(), alreadySigned: false, api),
                alreadyHired: false,
                api);
            var cashierLine = RemoteCashier.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                opsLine,
                pick,
                23,
                registers,
                OpenWeek(),
                null,
                null);
            var shelfLine = RemoteShelf.Open(
                dir.FullName,
                rented,
                cashierLine,
                23,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: 0);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=ba:street_ninthavenue", rentLine);
            Assert.StartsWith("layout.stamped ", layoutLine);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.True(hired.Hired);
            Assert.Contains("hire.cashier ", cashierLine);
            Assert.Contains("shelf.remote ", shelfLine);
            Assert.Contains("item=" + Gift, shelfLine);
            Assert.Contains("boxes=65", shelfLine);
            Assert.DoesNotContain("displayCap=0", shelfLine);
            Assert.True(shelfLine.IndexOf("displayCap=", StringComparison.Ordinal) >= 0);
            var cap = CapOf(shelfLine);
            Assert.True(cap > 0);
            Assert.True(
                text.IndexOf("hire.cashier ", StringComparison.Ordinal)
                < text.IndexOf("shelf.remote ", StringComparison.Ordinal));
            Assert.Equal(1, CountOf(text, "hire.cashier "));
            Assert.DoesNotContain("HireBoard", text);
            Assert.DoesNotContain("hire.missed", text);
            Assert.DoesNotContain("breaker.tripped ", shelfLine);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_cashier_remote_shelf_stays_quiet_without_the_cashier()
    {
        // Chain: cashier remote → shelf
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-shelf-quiet-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_ninthavenue", 15, 33m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 23);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: true, api);
            var layoutLine = Starter.Stamp(dir.FullName, pick, rented, 23);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: false,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                23,
                "station-1");
            var cashierLine = RemoteCashier.Open(
                dir.FullName,
                rented,
                false,
                false,
                opsLine,
                pick,
                23,
                new[] { new ServiceRegister("reg-1", Cashier.Skill) },
                OpenWeek(),
                null,
                null);
            var shelfLine = RemoteShelf.Open(
                dir.FullName,
                rented,
                cashierLine,
                23,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: 0);
            var text = File.Exists(LoadLog.CeoLogPath(dir.FullName))
                ? LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName))
                : "";

            Assert.Contains("street=" + rented.Street, rentLine);
            Assert.Equal("", layoutLine);
            Assert.Equal("", opsLine);
            Assert.Equal("", cashierLine);
            Assert.Equal("", shelfLine);
            Assert.DoesNotContain("hire.cashier ", text);
            Assert.DoesNotContain("shelf.remote ", text);
            Assert.DoesNotContain("breaker.tripped ", text);
            Assert.DoesNotContain("HireBoard", text);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_cashier_remote_shelf_pauses_after_three_unmet_heals()
    {
        // Chain: cashier remote → shelf
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-remote-shelf-strike-" + Guid.NewGuid().ToString("N")));
        try
        {
            CeoLedger.Clear();
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_ninthavenue", 15, 33m) },
                cash: 15000m,
                anyRented: false,
                api);
            var rentLine = Rent.Record(dir.FullName, rented, 23);
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, api);
            var layoutLine = Starter.Stamp(dir.FullName, pick, rented, 23);
            var opsLine = RemoteOps.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                pick,
                StoreFixtures.GiftShopWholesalers(),
                StoreOps.Opening(),
                23,
                "station-1");
            var cashierLine = RemoteCashier.Open(
                dir.FullName,
                rented,
                entered: false,
                layoutApplied: true,
                opsLine,
                pick,
                23,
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
                23,
                Gift,
                displayCap: 0,
                nested: new[] { new NestedCargo(Gift, 65) },
                priorUnmet: RemoteShelf.HealStrikeMax);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));

            Assert.Contains("street=" + rented.Street, rentLine);
            Assert.StartsWith("layout.stamped ", layoutLine);
            Assert.Contains("ops.assigned ", opsLine);
            Assert.Contains("hire.cashier ", cashierLine);
            Assert.Contains("breaker.tripped ", shelfLine);
            Assert.Contains("slug=heal-strike-windup", shelfLine);
            Assert.Contains("item=" + Gift, shelfLine);
            Assert.DoesNotContain("shelf.remote ", shelfLine);
            Assert.DoesNotContain("HireBoard", text);
            Assert.True(
                text.IndexOf("hire.cashier ", StringComparison.Ordinal)
                < text.IndexOf("breaker.tripped ", StringComparison.Ordinal));
            Assert.Equal(1, CountOf(text, "hire.cashier "));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    private static ShelfPlan Decide(string item, int displayCap, int priorUnmet, int boxes = 65)
    {
        return RemoteShelf.Decide(
            cashierApplied: true,
            day: 4,
            street: "ba:street_seventhavenue",
            number: 15,
            item: item,
            displayCap: displayCap,
            nested: new[] { new NestedCargo(item, boxes) },
            priorUnmet: priorUnmet);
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

    private static int CountOf(string text, string token)
    {
        var count = 0;
        var at = 0;
        while (at >= 0 && at < text.Length)
        {
            at = text.IndexOf(token, at, StringComparison.Ordinal);
            if (at < 0)
            {
                break;
            }

            count++;
            at += token.Length;
        }

        return count;
    }

    private static bool[] OpenWeek()
    {
        return new[] { true, true, true, true, true, true, false };
    }
}
