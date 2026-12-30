using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class HistoryCostTests
{
    [Fact]
    public void LoadLog_append_extends_the_cache_without_rebuilding_prior_text()
    {
        using var dir = new TempHistory();
        var path = LoadLog.CeoLogPath(dir.Path);
        LoadLog.StartSession(dir.Path);
        HistoryWork.Reset();

        for (var i = 0; i < 200; i++)
        {
            LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=80 n=" + i);
        }

        var text = LoadLog.ReadAllText(path);
        Assert.Contains("spend.move version=" + LoadLog.Version + " day=80 n=0", text);
        Assert.Contains("spend.move version=" + LoadLog.Version + " day=80 n=199", text);
        Assert.Equal(200, HistoryWork.LogAppends);
        Assert.Equal(0, HistoryWork.CacheRebuilds);
        Assert.Equal(200, HistoryWork.CacheAppends);
    }

    [Fact]
    public void DailyCost_RecordMany_writes_the_spend_block_in_one_append()
    {
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        var lines = SpendBlock(81, 40);
        HistoryWork.Reset();

        var written = DailyCost.RecordMany(dir.Path, lines);
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

        Assert.Equal(lines, written);
        Assert.Equal(1, HistoryWork.LogAppends);
        Assert.Equal(0, HistoryWork.CacheRebuilds);
        foreach (var line in lines)
        {
            Assert.Contains(line, body);
        }
    }

    [Fact]
    public void Telemetry_a_later_day_reads_the_new_tail_and_appends_the_csv_row()
    {
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        SeedDay(dir.Path, 90, dry: 3);
        Telemetry.Reset();
        HistoryWork.Reset();
        Telemetry.Record(
            dir.Path,
            TopBar.Line(90, 1000m, 20m, 7m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));

        SeedDay(dir.Path, 91, dry: 4);
        HistoryWork.Reset();
        var written = Telemetry.Record(
            dir.Path,
            TopBar.Line(91, 1100m, 21m, 8m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));
        var rows = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));

        Assert.Contains("day=91", written);
        Assert.Equal(3, rows.Length);
        Assert.StartsWith("90,", rows[1]);
        Assert.StartsWith("91,", rows[2]);
        Assert.Equal("4", rows[2].Split(',')[7]);
        Assert.Equal(0, HistoryWork.FullLogSplits);
        Assert.Equal(1, HistoryWork.CsvAppends);
        Assert.Equal(0, HistoryWork.CsvRewrites);
    }

    [Fact]
    public void Telemetry_same_day_replace_rewrites_the_row_and_keeps_the_first_dry_count()
    {
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        SeedDay(dir.Path, 85, dry: 3);
        Telemetry.Reset();
        var bar = TopBar.Line(85, 1000m, 20m, 7m, 1, true, 1);
        Telemetry.Record(dir.Path, bar, Health(), Controls.Row(autopilot: true, dryRun: false));
        LoadLog.AppendRaw(
            LoadLog.CeoLogPath(dir.Path),
            "audit.summary version=x day=85 unconnected=1 emptySlots=2 dry=99 mixed=1 unstaffed=4 missingPlans=5 cashBelowReserve=6 pinMismatch=0 bareLeases=0 healed=1\n");
        HistoryWork.Reset();

        var second = Telemetry.Record(dir.Path, bar, Health(), Controls.Row(autopilot: true, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("", second);
        Assert.Equal("3", cells[7]);
        Assert.Equal(1, HistoryWork.CsvRewrites);
        Assert.Equal(0, HistoryWork.CsvAppends);
    }

    [Fact]
    public void LoadLog_NoteOnce_still_dedups_after_a_long_cached_log()
    {
        using var dir = new TempHistory();
        var path = LoadLog.CeoLogPath(dir.Path);
        LoadLog.StartSession(dir.Path);
        for (var i = 0; i < 80; i++)
        {
            LoadLog.Append(path, "spend.move version=" + LoadLog.Version + " day=80 n=" + i);
        }

        var line = "hq.fitted version=" + LoadLog.Version + " day=80";
        Assert.True(LoadLog.NoteOnce(path, line));
        Assert.False(LoadLog.NoteOnce(path, line));
        Assert.Single(LoadLog.ReadAllLines(path), existing => existing == line);
    }

    [Fact]
    public void DailyCost_RecordMany_keeps_an_empty_block_silent()
    {
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        HistoryWork.Reset();

        var written = DailyCost.RecordMany(dir.Path, Array.Empty<string>());

        Assert.Empty(written);
        Assert.Equal(0, HistoryWork.LogAppends);
        Assert.DoesNotContain("spend.move ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void Telemetry_a_long_prior_history_still_counts_only_that_day()
    {
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        for (var day = 70; day <= 89; day++)
        {
            SeedDay(dir.Path, day, dry: 9);
        }

        SeedDay(dir.Path, 90, dry: 2);
        Telemetry.Reset();
        HistoryWork.Reset();
        Telemetry.Record(
            dir.Path,
            TopBar.Line(90, 1000m, 20m, 7m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("90", cells[0]);
        Assert.Equal("2", cells[7]);
        Assert.Equal(0, HistoryWork.FullLogSplits);
    }

    [Fact]
    public void Chain_batched_spend_dump_then_telemetry_keeps_the_same_day_row()
    {
        // Chain: long history → batched spend dump → telemetry day row
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        for (var i = 0; i < 30; i++)
        {
            LoadLog.Append(LoadLog.CeoLogPath(dir.Path), "spend.move version=" + LoadLog.Version + " day=69 n=" + i);
        }

        HistoryWork.Reset();
        Telemetry.Reset();
        var spent = SpendBlock(70, 12);
        DailyCost.RecordMany(dir.Path, spent);
        LoadLog.AppendRaw(
            LoadLog.CeoLogPath(dir.Path),
            "spend.blocked version=x day=70 reason=no_summary\n"
                + "audit.summary version=x day=70 unconnected=0 emptySlots=0 dry=5 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
        Telemetry.Record(
            dir.Path,
            TopBar.Line(70, 800m, 20m, 4m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

        Assert.True(HistoryWork.LogAppends < spent.Length);
        foreach (var line in spent)
        {
            Assert.Contains(line, body);
        }

        Assert.Equal("5", cells[7]);
        Assert.Equal("1", cells[15]);
        Assert.Equal(0, HistoryWork.CacheRebuilds);
        Assert.Equal(0, HistoryWork.FullLogSplits);
    }

    [Fact]
    public void Chain_long_history_day_roll_bounded_work_same_decisions()
    {
        // Chain: long history → day roll → bounded work → same decisions
        // Winner: a same-day telemetry replace keeps the first dry count, ahead of a later summary.
        using var dir = new TempHistory();
        LoadLog.StartSession(dir.Path);
        var path = LoadLog.CeoLogPath(dir.Path);
        for (var day = 70; day <= 89; day++)
        {
            foreach (var line in SpendBlock(day, 8))
            {
                LoadLog.Append(path, line);
            }

            SeedDay(dir.Path, day, dry: 1);
        }

        var watch = new DayWatch();
        Assert.Null(watch.Tick(dir.Path, 90, Days(89), Routes(), Holds()));
        HistoryWork.Reset();
        Telemetry.Reset();

        var spent = SpendBlock(90, 24);
        DailyCost.RecordMany(dir.Path, spent);
        SeedDay(dir.Path, 90, dry: 2);
        Telemetry.Record(
            dir.Path,
            TopBar.Line(90, 1100m, 21m, 8m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));
        var rolled = watch.Tick(dir.Path, 91, Days(90), Routes(), Holds());
        Telemetry.Seal(dir.Path, 90);
        SeedDay(dir.Path, 91, dry: 0);
        var written = Telemetry.Record(
            dir.Path,
            TopBar.Line(91, 1200m, 22m, 9m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));
        LoadLog.AppendRaw(
            path,
            "audit.summary version=x day=91 unconnected=0 emptySlots=0 dry=77 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
        var replaced = Telemetry.Record(
            dir.Path,
            TopBar.Line(91, 1200m, 22m, 9m, 1, true, 1),
            Health(),
            Controls.Row(autopilot: true, dryRun: false));

        var body = LoadLog.ReadAllText(path);
        var rows = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));
        var day90 = rows.Single(row => row.StartsWith("90,", StringComparison.Ordinal)).Split(',');
        var day91 = rows.Single(row => row.StartsWith("91,", StringComparison.Ordinal)).Split(',');

        Assert.Equal("day.rolled version=" + LoadLog.Version + " day=91", rolled);
        foreach (var line in spent)
        {
            Assert.Contains(line, body);
        }

        Assert.Contains("spend.move version=" + LoadLog.Version + " day=70 n=0", body);
        Assert.Equal("2", day90[7]);
        Assert.Equal("0", day91[7]);
        Assert.Contains("day=91", written);
        Assert.Equal("", replaced);
        Assert.Equal(0, HistoryWork.CacheRebuilds);
        Assert.True(HistoryWork.LogAppends < spent.Length);
        Assert.Equal(0, HistoryWork.FullLogSplits);
        Assert.True(HistoryWork.CsvAppends >= 1);
    }

    private static string[] SpendBlock(int day, int count)
    {
        var lines = new string[count];
        for (var i = 0; i < count; i++)
        {
            lines[i] = "spend.move version=" + LoadLog.Version + " day=" + day + " n=" + i;
        }

        return lines;
    }

    private static void SeedDay(string localAppData, int day, int dry)
    {
        LoadLog.AppendRaw(
            LoadLog.CeoLogPath(localAppData),
            "audit.summary version=x day=" + day
                + " unconnected=0 emptySlots=0 dry=" + dry
                + " mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
    }

    private static string Health()
    {
        return "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none";
    }

    private static FinancialDay[] Days(int day)
    {
        return new[]
        {
            new FinancialDay(
                day,
                new[]
                {
                    new StatementRow("ba:street_today", 1, 10f, 1f, 1f, 1f, 0f, 0f, 9f),
                }),
        };
    }

    private static DeliveryStop[] Routes()
    {
        return new[]
        {
            new DeliveryStop(
                "ba:street_fourthstreet 46",
                "ba:street_firstavenue 38",
                "ba:itemname_sodacan",
                1016,
                ""),
        };
    }

    private static WarehouseHold[] Holds()
    {
        return new[]
        {
            new WarehouseHold("W1", "ba:street_fourthstreet", 46, "ba:itemname_sodacan", 45),
        };
    }

    private sealed class TempHistory : IDisposable
    {
        public TempHistory()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-history").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
