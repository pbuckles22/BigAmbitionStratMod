using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(PerfProbeState))]
public class WorkBudgetTests
{
    [Fact]
    public void WorkBudget_disk_read_counts_a_full_file_read()
    {
        using var dir = new TempBudget();
        var path = Path.Combine(dir.Path, "notes.txt");
        File.WriteAllText(path, "one\ntwo\n");
        WorkBudget.Reset();

        var text = LoadLog.ReadAllText(path);

        Assert.Equal("one\ntwo\n", text);
        Assert.Equal(1, WorkBudget.FullFileReads);
        Assert.Equal(0, WorkBudget.FileWrites);
    }

    [Fact]
    public void WorkBudget_cached_ceo_log_read_skips_a_second_full_file_read()
    {
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        var path = LoadLog.CeoLogPath(dir.Path);
        LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=4 n=0");
        WorkBudget.Reset();

        var first = LoadLog.ReadAllText(path);
        var second = LoadLog.ReadAllText(path);

        Assert.Contains("spend.move version=" + LoadLog.Version + " day=4 n=0", first);
        Assert.Equal(first, second);
        Assert.Equal(0, WorkBudget.FullFileReads);
    }

    [Fact]
    public void WorkBudget_read_all_lines_counts_history_rows_visited()
    {
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        var path = LoadLog.CeoLogPath(dir.Path);
        LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=4 n=0");
        LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=4 n=1");
        WorkBudget.Reset();

        var lines = LoadLog.ReadAllLines(path);

        Assert.Equal(3, lines.Length);
        Assert.Equal(3, WorkBudget.HistoryRows);
        Assert.Equal(0, WorkBudget.FullFileReads);
    }

    [Fact]
    public void WorkBudget_append_counts_one_file_write()
    {
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        WorkBudget.Reset();

        LoadLog.Append(LoadLog.CeoLogPath(dir.Path), "day.rolled version=" + LoadLog.Version + " day=5");

        Assert.Equal(1, WorkBudget.FileWrites);
        Assert.Equal(0, WorkBudget.FullFileReads);
    }

    [Fact]
    public void WorkBudget_statement_dump_counts_the_csv_write()
    {
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        WorkBudget.Reset();

        StatementDump.Write(dir.Path, 6, Days(5, 3));

        Assert.True(WorkBudget.FileWrites >= 2);
        Assert.True(File.Exists(StatementDump.CsvPath(dir.Path)));
    }

    [Fact]
    public void WorkBudget_populated_hold_skips_later_scene_scans()
    {
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        SceneCache.Forget();
        WorkBudget.Reset();

        Assert.True(SceneCache.TakeSceneScan(populated: false, cachedScene: "", scene: scene, playerInside: true));
        SceneCache.Remember(scene, populated: true);
        Assert.False(SceneCache.TakeSceneScan(
            populated: true,
            cachedScene: SceneCache.HeldScene,
            scene: scene,
            playerInside: true));
        Assert.False(SceneCache.TakeSceneScan(
            populated: true,
            cachedScene: SceneCache.HeldScene,
            scene: scene,
            playerInside: true));

        Assert.Equal(1, WorkBudget.SceneScans);
    }

    [Fact]
    public void WorkBudget_outside_city_does_not_scan_the_scene()
    {
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: false);
        SceneCache.Forget();
        WorkBudget.Reset();

        Assert.False(SceneCache.TakeSceneScan(populated: false, cachedScene: "", scene: scene, playerInside: false));
        Assert.Equal(0, WorkBudget.SceneScans);
    }

    [Fact]
    public void WorkBudget_over_limit_fails_the_named_counter()
    {
        var sample = new WorkSample(fileWrites: 9, fullFileReads: 1, historyRows: 4, sceneScans: 1);
        var limit = new WorkLimit(fileWrites: 8, fullFileReads: 2, historyRows: 10, sceneScans: 2);

        var verdict = WorkBudget.Judge(sample, limit);

        Assert.False(verdict.Pass);
        Assert.Equal("fileWrites", verdict.Over);
        Assert.Equal(9, verdict.Sample.FileWrites);
        Assert.Equal(8, verdict.Limit.FileWrites);
    }

    [Fact]
    public void WorkBudget_two_over_limits_names_file_writes_ahead_of_scene_scans()
    {
        // Winner: fileWrites, ahead of sceneScans, when both exceed the budget.
        var sample = new WorkSample(fileWrites: 9, fullFileReads: 0, historyRows: 1, sceneScans: 5);
        var limit = new WorkLimit(fileWrites: 8, fullFileReads: 2, historyRows: 10, sceneScans: 2);

        var verdict = WorkBudget.Judge(sample, limit);

        Assert.False(verdict.Pass);
        Assert.Equal("fileWrites", verdict.Over);
    }

    [Fact]
    public void WorkBudget_short_history_small_city_stays_inside_budget()
    {
        AssertInside(historyDays: 3, buildings: 3, WorkBudget.LimitShortSmall);
    }

    [Fact]
    public void WorkBudget_short_history_forty_building_city_stays_inside_budget()
    {
        AssertInside(historyDays: 3, buildings: 40, WorkBudget.LimitShortLarge);
    }

    [Fact]
    public void WorkBudget_long_history_small_city_stays_inside_budget()
    {
        AssertInside(historyDays: 80, buildings: 3, WorkBudget.LimitLongSmall);
    }

    [Fact]
    public void WorkBudget_long_history_forty_building_city_stays_inside_budget()
    {
        AssertInside(historyDays: 80, buildings: 40, WorkBudget.LimitLongLarge);
    }

    [Fact]
    public void WorkBudget_forty_buildings_do_not_multiply_scene_scans()
    {
        var small = Measure(historyDays: 3, buildings: 3);
        var large = Measure(historyDays: 3, buildings: 40);

        Assert.Equal(small.SceneScans, large.SceneScans);
        Assert.Equal(small.FileWrites, large.FileWrites);
        Assert.Equal(small.FullFileReads, large.FullFileReads);
    }

    [Fact]
    public void WorkBudget_long_history_does_not_reread_the_whole_log()
    {
        var shortDay = Measure(historyDays: 3, buildings: 3);
        var longDay = Measure(historyDays: 80, buildings: 3);

        Assert.Equal(shortDay.FullFileReads, longDay.FullFileReads);
        Assert.Equal(shortDay.FileWrites, longDay.FileWrites);
        Assert.Equal(shortDay.HistoryRows, longDay.HistoryRows);
        Assert.Equal(shortDay.SceneScans, longDay.SceneScans);
    }

    [Fact]
    public void Chain_simulated_city_day_roll_work_counters_budget_verdict()
    {
        // Chain: simulated city → day roll → work counters → budget verdict
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        LogRouter.Open(dir.Path, 3);
        SeedHistory(dir.Path, days: 3);
        WarmTelemetry(dir.Path, 3);
        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, 3, Days(2, 3), Routes(3), Holds(3)));

        var sample = WorkBudget.RunDay(
            dir.Path,
            watch,
            day: 4,
            buildings: 3,
            pulses: 8,
            playerInside: true);
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var verdict = WorkBudget.Judge(sample, WorkBudget.LimitShortSmall);

        Assert.Contains("day.rolled version=" + LoadLog.Version + " day=4", body);
        Assert.True(sample.FileWrites > 0);
        Assert.True(verdict.Pass);
        Assert.Equal("", verdict.Over);
        Assert.Equal(sample.FileWrites, verdict.Sample.FileWrites);
        Assert.Equal(WorkBudget.LimitShortSmall.FileWrites, verdict.Limit.FileWrites);
    }

    [Fact]
    public void Chain_long_history_forty_building_city_still_passes_the_budget()
    {
        // Chain: simulated city → long history → day roll → work counters → budget verdict
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        LogRouter.Open(dir.Path, 80);
        SeedHistory(dir.Path, days: 80);
        WarmTelemetry(dir.Path, 80);
        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, 80, Days(79, 40), Routes(40), Holds(40)));

        var sample = WorkBudget.RunDay(
            dir.Path,
            watch,
            day: 81,
            buildings: 40,
            pulses: 8,
            playerInside: true);
        var verdict = WorkBudget.Judge(sample, WorkBudget.LimitLongLarge);
        var rows = LoadLog.ReadAllLines(StatementDump.CsvPath(dir.Path));

        Assert.Equal(41, rows.Length);
        Assert.True(verdict.Pass);
        Assert.Equal("", verdict.Over);
        Assert.Equal(1, sample.SceneScans);
        Assert.Equal(12, sample.FileWrites);
    }

    [Fact]
    public void Chain_outside_city_day_roll_skips_scene_scans()
    {
        // Chain: simulated city → outside pulse → day roll → work counters → budget verdict
        // Winner: NeedSceneFind false while the player is outside, ahead of a populated hold.
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        LogRouter.Open(dir.Path, 3);
        SeedHistory(dir.Path, days: 3);
        WarmTelemetry(dir.Path, 3);
        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, 3, Days(2, 3), Routes(3), Holds(3)));

        var sample = WorkBudget.RunDay(
            dir.Path,
            watch,
            day: 4,
            buildings: 3,
            pulses: 8,
            playerInside: false);
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var verdict = WorkBudget.Judge(sample, WorkBudget.LimitShortSmall);

        Assert.Contains("day.rolled version=" + LoadLog.Version + " day=4", body);
        Assert.Equal(0, sample.SceneScans);
        Assert.True(verdict.Pass);
        Assert.Equal("", verdict.Over);
    }

    [Fact]
    public void Chain_over_budget_day_fails_before_install()
    {
        // Chain: simulated city → day roll → work counters → budget verdict
        // Winner: a file-write overrun, ahead of a passing scene-scan count.
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        LogRouter.Open(dir.Path, 3);
        SeedHistory(dir.Path, days: 3);
        WarmTelemetry(dir.Path, 3);
        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, 3, Days(2, 3), Routes(3), Holds(3)));

        var sample = WorkBudget.RunDay(
            dir.Path,
            watch,
            day: 4,
            buildings: 3,
            pulses: 8,
            playerInside: true);
        var tight = new WorkLimit(
            fileWrites: 0,
            fullFileReads: sample.FullFileReads,
            historyRows: sample.HistoryRows,
            sceneScans: sample.SceneScans);
        var verdict = WorkBudget.Judge(sample, tight);

        Assert.True(sample.FileWrites > 0);
        Assert.False(verdict.Pass);
        Assert.Equal("fileWrites", verdict.Over);
    }

    private static void AssertInside(int historyDays, int buildings, WorkLimit limit)
    {
        var sample = Measure(historyDays, buildings);
        var verdict = WorkBudget.Judge(sample, limit);

        Assert.True(sample.FileWrites > 0);
        Assert.True(verdict.Pass, verdict.Over + " writes=" + sample.FileWrites
            + " reads=" + sample.FullFileReads
            + " rows=" + sample.HistoryRows
            + " scans=" + sample.SceneScans);
        Assert.Equal("", verdict.Over);
    }

    private static WorkSample Measure(int historyDays, int buildings)
    {
        using var dir = new TempBudget();
        LoadLog.StartSession(dir.Path);
        LogRouter.Open(dir.Path, historyDays);
        SeedHistory(dir.Path, historyDays);
        WarmTelemetry(dir.Path, historyDays);
        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, historyDays, Days(historyDays - 1, buildings), Routes(buildings), Holds(buildings)));
        return WorkBudget.RunDay(
            dir.Path,
            watch,
            day: historyDays + 1,
            buildings: buildings,
            pulses: 8,
            playerInside: true);
    }

    private static void SeedHistory(string localAppData, int days)
    {
        var path = LoadLog.CeoLogPath(localAppData);
        for (var day = 1; day <= days; day++)
        {
            for (var i = 0; i < 8; i++)
            {
                LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=" + day + " n=" + i);
            }

            LoadLog.AppendRaw(
                path,
                "audit.summary version=x day=" + day
                    + " unconnected=0 emptySlots=0 dry=1 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
        }
    }

    private static void WarmTelemetry(string localAppData, int day)
    {
        Telemetry.Reset();
        Telemetry.Record(
            localAppData,
            TopBar.Line(day, 1000m, 20m, 7m, 1, true, 1),
            "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
            Controls.Row(autopilot: true, dryRun: false));
    }

    private static FinancialDay[] Days(int day, int buildings)
    {
        var rows = new StatementRow[buildings];
        for (var i = 0; i < buildings; i++)
        {
            rows[i] = new StatementRow("ba:street_budget", i + 1, 10f, 1f, 1f, 1f, 0f, 0f, 9f);
        }

        return new[] { new FinancialDay(day, rows) };
    }

    private static DeliveryStop[] Routes(int buildings)
    {
        var routes = new DeliveryStop[buildings];
        for (var i = 0; i < buildings; i++)
        {
            routes[i] = new DeliveryStop(
                "ba:street_fourthstreet 46",
                "ba:street_budget " + (i + 1),
                "ba:itemname_sodacan",
                100 + i,
                "");
        }

        return routes;
    }

    private static WarehouseHold[] Holds(int buildings)
    {
        var holds = new WarehouseHold[buildings];
        for (var i = 0; i < buildings; i++)
        {
            holds[i] = new WarehouseHold("W1", "ba:street_fourthstreet", 46, "ba:itemname_sodacan", 45 + i);
        }

        return holds;
    }

    private sealed class TempBudget : IDisposable
    {
        public TempBudget()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-budget").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                LogRouter.Close(Path);
            }
            catch (Exception)
            {
            }

            Directory.Delete(Path, recursive: true);
        }
    }
}
