using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class DevTestHarnessTests
{
    [Fact]
    public void Production_holds_stay_off_unless_the_dev_test_harness_is_on()
    {
        Assert.False(DevTestHarness.Enabled);
        Assert.False(DevTestHarness.HoldsAllowed);
    }

    [Fact]
    public void Production_needs_tick_writes_nothing_and_does_not_fill()
    {
        using var dir = new TempNeeds();
        var watch = new NeedsWatch();
        var before = new PlayerNeeds(37.25f, 12f, 64.5f, false, false);

        var write = ProductionHolds.TickNeeds(watch, dir.Path, new object(), 1016, before);

        Assert.Null(write);
        Assert.False(File.Exists(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void Harness_needs_tick_logs_once_and_fills()
    {
        var prior = DevTestHarness.Enabled;
        try
        {
            DevTestHarness.Enabled = true;
            using var dir = new TempNeeds();
            var watch = new NeedsWatch();
            var before = new PlayerNeeds(37.25f, 12f, 64.5f, false, false);

            var write = ProductionHolds.TickNeeds(watch, dir.Path, new object(), 1016, before);

            Assert.NotNull(write);
            Assert.Equal(Needs.Full, write!.Energy);
            Assert.Equal(
                new[]
                {
                    "needs.held version=" + LoadLog.Version
                    + " day=1016 energy=37.25 hunger=12 happiness=64.5 energyOff=false happinessOff=false",
                },
                LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path)));
        }
        finally
        {
            DevTestHarness.Enabled = prior;
        }
    }

    [Fact]
    public void Production_staff_tick_writes_nothing()
    {
        using var dir = new TempNeeds();
        var watch = new StaffHoldWatch();

        var line = ProductionHolds.TickStaff(watch, dir.Path, 1, 8, 1, 1, 0, 0, 0, 1);

        Assert.Equal("", line);
        Assert.False(File.Exists(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void Harness_staff_tick_logs_the_hold()
    {
        var prior = DevTestHarness.Enabled;
        try
        {
            DevTestHarness.Enabled = true;
            using var dir = new TempNeeds();
            var watch = new StaffHoldWatch();

            var line = ProductionHolds.TickStaff(watch, dir.Path, 1, 8, 1, 1, 0, 0, 0, 1);

            Assert.StartsWith("staff.held version=" + LoadLog.Version, line);
            Assert.Contains(" employees=1 ", line);
            Assert.Contains(" sick=1", line);
        }
        finally
        {
            DevTestHarness.Enabled = prior;
        }
    }

    [Fact]
    public void Chain_soak_boot_production_holds_write_no_cheat_lines()
    {
        // Chain: soak boot → no cheat holds
        using var dir = new TempNeeds();
        var loaded = LoadLog.StartSession(dir.Path);
        var needs = new NeedsWatch();
        var staff = new StaffHoldWatch();
        var save = new object();

        var held = ProductionHolds.TickNeeds(
            needs,
            dir.Path,
            save,
            1,
            new PlayerNeeds(50f, 100f, 100f, false, false));
        var staffLine = ProductionHolds.TickStaff(staff, dir.Path, 1, 8, 0, 0, 0, 0, 0, 0);

        Assert.StartsWith("mod.loaded version=" + LoadLog.Version, loaded);
        Assert.Null(held);
        Assert.Equal("", staffLine);
        var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Equal(loaded, lines[0]);
        Assert.DoesNotContain(lines, line => line.StartsWith("needs.held "));
        Assert.DoesNotContain(lines, line => line.StartsWith("staff.held "));
    }

    [Fact]
    public void Chain_harness_on_soak_boot_still_writes_cheat_holds()
    {
        // Chain: soak boot → harness hold → needs.held then staff.held
        var prior = DevTestHarness.Enabled;
        try
        {
            DevTestHarness.Enabled = true;
            using var dir = new TempNeeds();
            var loaded = LoadLog.StartSession(dir.Path);
            var needs = new NeedsWatch();
            var staff = new StaffHoldWatch();

            var held = ProductionHolds.TickNeeds(
                needs,
                dir.Path,
                new object(),
                1,
                new PlayerNeeds(50f, 100f, 100f, false, false));
            var staffLine = ProductionHolds.TickStaff(staff, dir.Path, 1, 8, 1, 1, 0, 0, 0, 1);

            Assert.StartsWith("mod.loaded version=" + LoadLog.Version, loaded);
            Assert.NotNull(held);
            Assert.StartsWith("staff.held ", staffLine);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
            Assert.Contains(lines, line => line.StartsWith("needs.held "));
            Assert.Contains(lines, line => line.StartsWith("staff.held "));
        }
        finally
        {
            DevTestHarness.Enabled = prior;
        }
    }

    private sealed class TempNeeds : IDisposable
    {
        public TempNeeds()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-harness").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
