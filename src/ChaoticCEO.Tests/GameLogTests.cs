using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class GameLogTests
{
    [Fact]
    public void GameLog_a_new_game_keeps_the_previous_log_and_starts_empty()
    {
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "game-log-" + Guid.NewGuid().ToString("N")));
        try
        {
            var saved = new object();
            var fresh = new object();
            Assert.Equal("", GameLog.Key(null));
            Assert.Equal(GameLog.Key(saved), GameLog.Key(saved));
            Assert.NotEqual(GameLog.Key(saved), GameLog.Key(fresh));

            var opened = GameLog.Bind(dir.FullName, GameLog.Key(saved));
            var rent = new BuildingRent("ba:street_seventhavenue", 22, true, "rent");
            var rented = Rent.Record(dir.FullName, rent, 1588);
            var skipped = Starter.Skip(dir.FullName, 1588);
            Assert.StartsWith("game.opened ", opened);
            Assert.Contains("key=" + GameLog.Key(saved), opened);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out _, out _, out var skippedLayout));
            Assert.True(skippedLayout);

            var again = GameLog.Bind(dir.FullName, GameLog.Key(saved));
            Assert.Equal("", again);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out _, out _, out skippedLayout));
            Assert.True(skippedLayout);

            var next = GameLog.Bind(dir.FullName, GameLog.Key(fresh));
            Assert.StartsWith("game.opened ", next);
            Assert.Contains("key=" + GameLog.Key(fresh), next);
            Assert.False(CeoLedger.TryLayout(dir.FullName, out _, out _, out _));
            Assert.False(CeoLedger.TryRent(dir.FullName, out _, out _));

            var later = new object();
            var third = GameLog.Bind(dir.FullName, GameLog.Key(later));
            Assert.StartsWith("game.opened ", third);
            Assert.Contains(next, LoadLog.ReadAllText(GameLog.ArchivePath(dir.FullName, 2)));
            Assert.DoesNotContain(skipped, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));

            var current = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));
            var archive = LoadLog.ReadAllText(GameLog.ArchivePath(dir.FullName, 1));
            Assert.DoesNotContain("layout.skipped ", current);
            Assert.DoesNotContain("building.rented ", current);
            Assert.Contains(skipped, archive);
            Assert.Contains(rented, archive);
            Assert.Contains(opened, archive);
            Assert.Contains(third, current);
            Assert.Contains(LoadLog.Line(LoadLog.PinnedBuild), current);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_layout_skip_then_new_game_does_not_keep_it()
    {
        // Chain: rent → layout skip → game switch → new layout gate
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "game-log-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var saved = new object();
            var fresh = new object();
            LiveDump.BeginGame(dir.FullName, saved);
            var previous = new BuildingRent("ba:street_seventhavenue", 22, true, "rent");
            Rent.Record(dir.FullName, previous, 1588);
            var skipped = Starter.Skip(dir.FullName, 1588);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out _, out _, out var skippedLayout));
            Assert.True(skippedLayout);

            var opened = LiveDump.BeginGame(dir.FullName, fresh);
            Assert.False(CeoLedger.TryLayout(dir.FullName, out _, out _, out _));

            var rent = new BuildingRent("ba:street_seventhavenue", 30, true, GameApi.Live().Call("clone"));
            var pick = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live());
            var loaded = Starter.Record(dir.FullName, pick, rent, 1);
            Assert.StartsWith("layout.loaded ", loaded);
            Assert.True(CeoLedger.TryLayout(dir.FullName, out var street, out var number, out skippedLayout));
            Assert.Equal(rent.Street, street);
            Assert.Equal(rent.Number, number);
            Assert.False(skippedLayout);

            var current = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));
            var archive = LoadLog.ReadAllText(GameLog.ArchivePath(dir.FullName, 1));
            Assert.Contains(loaded, current);
            Assert.DoesNotContain(skipped, current);
            Assert.Contains(skipped, archive);
            Assert.DoesNotContain(loaded, archive);
            Assert.Contains(opened, current);
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_new_game_clears_agency_and_shelf_bridges()
    {
        // Chain: rent → game switch → agency orders and shelf strikes cleared
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "bridge-reset-" + Guid.NewGuid().ToString("N")));
        try
        {
            var saved = new object();
            var fresh = new object();
            LiveDump.BeginGame(dir.FullName, saved);
            var rent = new BuildingRent("ba:street_seventhavenue", 22, true, "rent");
            Rent.Record(dir.FullName, rent, 6);

            var order = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: false,
                hqCourse: false,
                hqOffice: false,
                cash: 500m,
                day: 2,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_cleaning",
                seat: "mop@10-16",
                street: rent.Street,
                number: rent.Number);
            var key = rent.Street + "|22|ba:skill_cleaning";
            AgencyHireBridge.Open[key] = order;
            AgencyHireBridge.Left[key] = 1;
            AgencyHireBridge.Seen.Add(order.Line);
            AgencyHireBridge.Loaded = true;
            AgencyHire.NoteClaim("ba:skill_cleaning");
            var shelf = rent.Street + "\n22\nba:itemname_cheapgift";
            RemoteShelfBridge.Unmet[shelf] = 3;
            RemoteShelfBridge.Finished.Add(shelf);

            var opened = LiveDump.BeginGame(dir.FullName, fresh);
            Assert.StartsWith("game.opened ", opened);
            Assert.Empty(AgencyHireBridge.Open);
            Assert.Empty(AgencyHireBridge.Left);
            Assert.Empty(AgencyHireBridge.Seen);
            Assert.False(AgencyHireBridge.Loaded);
            Assert.False(AgencyHire.LookingToHire);
            Assert.Empty(RemoteShelfBridge.Unmet);
            Assert.Empty(RemoteShelfBridge.Finished);
        }
        finally
        {
            AgencyHireBridge.Open.Clear();
            AgencyHireBridge.Left.Clear();
            AgencyHireBridge.Seen.Clear();
            AgencyHireBridge.Loaded = false;
            AgencyHire.ResetSearch();
            RemoteShelfBridge.Unmet.Clear();
            RemoteShelfBridge.Finished.Clear();
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void GameLog_a_boot_keeps_the_previous_game_log()
    {
        CeoLedger.Clear();
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "game-log-boot-" + Guid.NewGuid().ToString("N")));
        try
        {
            var current = LoadLog.CeoLogPath(dir.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(current)!);
            LoadLog.WriteAllText(
                current,
                "layout.skipped version=1.17.12 day=1588 reason=open" + Environment.NewLine);

            var loaded = LoadLog.StartSession(dir.FullName);

            Assert.Equal(LoadLog.Line(LoadLog.PinnedBuild), loaded);
            Assert.Equal(loaded + Environment.NewLine, LoadLog.ReadAllText(current));
            Assert.Contains(
                "layout.skipped version=1.17.12 day=1588 reason=open",
                LoadLog.ReadAllText(GameLog.ArchivePath(dir.FullName, 1)));
            Assert.False(CeoLedger.TryLayout(dir.FullName, out _, out _, out _));
        }
        finally
        {
            CeoLedger.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }
}
