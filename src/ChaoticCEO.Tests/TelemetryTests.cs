using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class TelemetryTests
{
    [Fact]
    public void Telemetry_one_day_stays_one_row()
    {
        using var dir = new TempTelemetry();
        var summary = "audit.summary version=x day=1016 unconnected=1 emptySlots=2 dry=3 mixed=1 unstaffed=4 missingPlans=5 cashBelowReserve=6 pinMismatch=0 bareLeases=0 healed=1";
        var heal = "audit.healed version=x day=1016 action=connect store=ba:street_fourthavenue 28 warehouse=W11 item=ba:itemname_haircareproduct call=Add dry=false";
        Seed(dir.Path, heal + "\n" + summary + "\n");
        var bar = TopBar.Line(1016, 1000m, 20m, 7m, 1, true, 1);
        var health = "Stores supplied unconnected=9  Slots filled emptySlots=8  Plans present missingPlans=7  Last heal healed=1 action=connect";
        var controls = Controls.Row(autopilot: true, dryRun: false);

        var first = Telemetry.Record(dir.Path, bar, health, controls);
        var second = Telemetry.Record(dir.Path, bar, health, controls);
        var lines = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));
        var cells = lines[1].Split(',');

        Assert.Equal(Telemetry.Header, lines[0]);
        Assert.Equal(2, lines.Length);
        Assert.Equal("1016", cells[0]);
        Assert.Equal("1000", cells[1]);
        Assert.Equal("20", cells[2]);
        Assert.Equal("7", cells[3]);
        Assert.Equal("1", cells[4]);
        Assert.Equal("9", cells[5]);
        Assert.Equal("8", cells[6]);
        Assert.Equal("3", cells[7]);
        Assert.Equal("1", cells[8]);
        Assert.Equal("4", cells[9]);
        Assert.Equal("7", cells[10]);
        Assert.Equal("6", cells[11]);
        Assert.Equal("0", cells[12]);
        Assert.Equal("1", cells[13]);
        Assert.Equal("connect", cells[14]);
        Assert.DoesNotContain("+", cells[3]);
        Assert.Contains("telemetry.written version=" + LoadLog.Version + " day=1016 rows=1 autopilot=on dry=off actions=connect", first);
        Assert.Equal("", second);
        Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path)).Count(line => line.StartsWith("telemetry.written ")));
    }

    [Fact]
    public void Telemetry_a_loss_stays_minus_and_a_new_day_adds_a_row()
    {
        using var dir = new TempTelemetry();
        Seed(
            dir.Path,
            "audit.healed version=x day=1016 action=connect store=a warehouse=W1 item=hair call=Add dry=false\n"
                + "audit.healed version=x day=1016 action=slot warehouse=W7 slot=1 order=Order assign=Assign driver= dry=false\n"
                + "audit.summary version=x day=1016 unconnected=1 emptySlots=2 dry=0 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=2\n");
        var bar = TopBar.Line(1016, 10m, 20m, -40.5m, 2, true, 0);
        var health = "Stores supplied unconnected=1  Slots filled emptySlots=2  Plans present missingPlans=0  Last heal healed=2 action=slot";
        var controls = Controls.Row(autopilot: true, dryRun: true);
        var first = Telemetry.Record(dir.Path, bar, health, controls);

        Seed(
            dir.Path,
            LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path))
                + "audit.summary version=x day=1017 unconnected=0 emptySlots=0 dry=0 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
        var nextBar = TopBar.Line(1017, 11m, 21m, 4m, 2, true, 0);
        var nextHealth = "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none";
        var second = Telemetry.Record(dir.Path, nextBar, nextHealth, controls);
        var lines = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));
        var loss = lines[1].Split(',');
        var added = lines[2].Split(',');

        Assert.Contains("Profit -41", bar);
        Assert.Equal("-41", loss[3]);
        Assert.Equal("connect|slot", loss[14]);
        Assert.DoesNotContain("+", loss[3]);
        Assert.Equal("1017", added[0]);
        Assert.Equal("11", added[1]);
        Assert.Equal("4", added[3]);
        Assert.Equal("", added[14]);
        Assert.Equal(3, lines.Length);
        Assert.Contains("actions=connect|slot", first);
        Assert.Contains("dry=on", first);
        Assert.Contains("day=1017 rows=2", second);
        Assert.Equal(2, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path)).Count(line => line.StartsWith("telemetry.written ")));
    }

    [Fact]
    public void Telemetry_a_blank_log_still_writes_one_row()
    {
        using var dir = new TempTelemetry();
        var bar = TopBar.Line(1016, 5m, 6m, 0m, 1, false, 0);
        var health = "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none";
        var written = Telemetry.Record(dir.Path, bar, health, Controls.Row(autopilot: false, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("1016", cells[0]);
        Assert.Equal("5", cells[1]);
        Assert.Equal("0", cells[7]);
        Assert.Equal("0", cells[12]);
        Assert.Equal("", cells[14]);
        Assert.Contains("autopilot=off", written);
        Assert.Contains("dry=off", written);
        Assert.EndsWith("actions=", written);
    }

    [Fact]
    public void Telemetry_rolls_up_forensic_anomalies_from_the_daily_log()
    {
        using var dir = new TempTelemetry();
        Seed(
            dir.Path,
            "audit.summary version=x day=1016 unconnected=1 emptySlots=2 dry=0 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n"
                + "spend.blocked version=x day=1016 reason=no_summary\n"
                + "block.named version=x day=1016 where=layout slug=waiting street=ba:street_seventhavenue number=15\n"
                + "block.named version=x day=1016 where=layout slug=waiting street=ba:street_seventhavenue number=15\n"
                + "SILENT_NOOP version=x day=1016 where=layout expected=ba:businesstype_giftshop actual= street=ba:street_seventhavenue number=15\n"
                + "PARTIAL_MUTATION version=x day=1016 where=shelf expected=cash actual=cargo street=ba:street_seventhavenue number=15\n"
                + "crash.caught version=x day=1016 where=Shelf type=NullReferenceException slug=UNHANDLED mutation=rolled_back\n"
                + "breaker.tripped version=x day=1016 slug=bare-open street=ba:street_ninthavenue number=15\n"
                + "spend.cash version=x day=1016 open=100 close=90 delta=-10 moves=0 gap=-10\n"
                + "spend.blocked version=x day=1015 reason=no_summary\n");
        var bar = TopBar.Line(1016, 90m, 20m, -10m, 1, true, 0);
        var health = "Stores supplied unconnected=1  Slots filled emptySlots=2  Plans present missingPlans=0  Last heal healed=0 none";

        Telemetry.Record(dir.Path, bar, health, Controls.Row(autopilot: true, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("1", cells[15]);
        Assert.Equal("2", cells[16]);
        Assert.Equal("1", cells[17]);
        Assert.Equal("1", cells[18]);
        Assert.Equal("1", cells[19]);
        Assert.Equal("1", cells[20]);
        Assert.Equal("1", cells[21]);
        Assert.Equal("1", cells[22]);
        Assert.Equal("1", cells[23]);
        Assert.Equal("10", cells[24]);
    }

    [Fact]
    public void Telemetry_a_zero_or_missing_cash_gap_is_not_an_alert()
    {
        using var dir = new TempTelemetry();
        Seed(
            dir.Path,
            "spend.cash version=x day=1016 open=10 close=10 delta=0 moves=0 gap=0\n"
                + "spend.cash version=x day=1016 open=missing close=10 delta=missing moves=0 gap=missing\n"
                + "spend.cash version=x day=1016 open=1 close=1 delta=0.0 moves=0 gap=0.00\n");

        Telemetry.Record(
            dir.Path,
            TopBar.Line(1016, 10m, 20m, 0m, 1, false, 0),
            "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
            Controls.Row(autopilot: false, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("0", cells[23]);
        Assert.Equal("0", cells[24]);
    }

    [Fact]
    public void Telemetry_migrates_an_old_header_and_keeps_rows_sorted_by_day()
    {
        using var dir = new TempTelemetry();
        Directory.CreateDirectory(Path.GetDirectoryName(Telemetry.CsvPath(dir.Path))!);
        LoadLog.WriteAllText(
            Telemetry.CsvPath(dir.Path),
            "day,cash,netWorth,profit,stage,unconnected,emptySlots,dry,mixed,unstaffed,missingPlans,cashBelowReserve,pinMismatch,healed,actions\n"
                + "1017,11,21,4,2,0,0,0,0,0,0,0,0,0,\n"
                + "1015,10,20,7,1,0,0,0,0,0,0,0,0,0,connect\n");
        Seed(dir.Path, "audit.summary version=x day=1016 unconnected=0 emptySlots=0 dry=0 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");

        Telemetry.Record(
            dir.Path,
            TopBar.Line(1016, 12m, 22m, 3m, 2, true, 0),
            "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
            Controls.Row(autopilot: false, dryRun: false));
        var lines = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));

        Assert.Equal(Telemetry.Header, lines[0]);
        Assert.Contains("spendBlocked", lines[0]);
        Assert.StartsWith("1015,", lines[1]);
        Assert.StartsWith("1016,", lines[2]);
        Assert.StartsWith("1017,", lines[3]);
        Assert.EndsWith(",0,0,0,0,0,0,0,0,0,0", lines[1]);
        Assert.EndsWith(",0,0,0,0,0,0,0,0,0,0", lines[3]);
    }

    [Fact]
    public void Telemetry_spend_block_named_block_and_silent_noop_roll_into_the_daily_row()
    {
        // Chain: spend.blocked → block.named → SILENT_NOOP → daily roll-up
        using var dir = new TempTelemetry();
        var day = 10;
        var blocked = SpendMath.Blocked(day, "no_summary");
        NamedBlock.Forget(LoadLog.CeoLogPath(dir.Path));
        var named = NamedBlock.Record(dir.Path, day, "layout", "waiting", "ba:street_seventhavenue", 15);
        var silent = StateCheck.Record(dir.Path, day, "layout", "ba:street_seventhavenue", 15, "ba:businesstype_giftshop", "");
        var path = LoadLog.CeoLogPath(dir.Path);
        LoadLog.AppendRaw(path, blocked + Environment.NewLine);
        Assert.StartsWith("spend.blocked ", blocked);
        Assert.StartsWith("block.named ", named);
        Assert.StartsWith("SILENT_NOOP ", silent);

        Telemetry.Record(
            dir.Path,
            TopBar.Line(day, 90m, 20m, 0m, 1, true, 0),
            "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
            Controls.Row(autopilot: true, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("1", cells[15]);
        Assert.Equal("1", cells[16]);
        Assert.Equal("1", cells[18]);
        Assert.Equal("3", cells[24]);
    }

    [Fact]
    public void Telemetry_a_dirty_mutation_counts_as_a_rollback_not_a_crash()
    {
        using var dir = new TempTelemetry();
        Seed(dir.Path, "shelf.placed version=x day=1016 mutation=dirty\n");

        Telemetry.Record(
            dir.Path,
            TopBar.Line(1016, 10m, 20m, 1m, 1, false, 0),
            "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
            Controls.Row(autopilot: false, dryRun: false));
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("0", cells[20]);
        Assert.Equal("1", cells[22]);
        Assert.Equal("1", cells[24]);
    }

    [Fact]
    public void Telemetry_seals_a_closed_day_that_has_no_row_yet()
    {
        using var dir = new TempTelemetry();
        var produced = SpendMath.Lines(10, null, null, null, null, null, null, 100m, 90m);
        Seed(dir.Path, string.Join("\n", produced) + "\n");

        Telemetry.Seal(dir.Path, 10);
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');

        Assert.Equal("10", cells[0]);
        Assert.Equal("", cells[1]);
        Assert.Equal("1", cells[23]);
        Assert.Equal("1", cells[24]);
    }

    [Fact]
    public void Telemetry_spend_cash_seals_onto_the_closed_day_and_leaves_cash()
    {
        // Chain: spend.cash → seal closed day → cash gap on that day
        using var dir = new TempTelemetry();
        var csv = Telemetry.CsvPath(dir.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(csv)!);
        LoadLog.WriteAllText(
            csv,
            Telemetry.Header + "\n"
                + "10,1000,20,7,1,0,0,0,0,0,0,0,0,0,,0,0,0,0,0,0,0,0,0,0\n");
        var produced = SpendMath.Lines(10, null, null, null, null, null, null, 100m, 90m);
        Seed(
            dir.Path,
            string.Join("\n", produced) + "\n"
                + "block.named version=x day=11 where=layout slug=waiting street=ba:street_seventhavenue number=15\n");
        Assert.Contains(produced, line => line.StartsWith("spend.cash ", StringComparison.Ordinal));

        Telemetry.Seal(dir.Path, 10);
        var cells = LoadLog.ReadAllLines(csv)[1].Split(',');

        Assert.Equal("10", cells[0]);
        Assert.Equal("1000", cells[1]);
        Assert.Equal("7", cells[3]);
        Assert.Equal("0", cells[16]);
        Assert.Equal("1", cells[23]);
        Assert.Equal("1", cells[24]);
    }

    private static void Seed(string localAppData, string body)
    {
        var path = LoadLog.CeoLogPath(localAppData);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        LoadLog.WriteAllText(path, body);
    }

    [Fact]
    public void Telemetry_record_does_not_reread_the_log_on_the_same_day()
    {
        // Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.9 continue wall.
        using var dir = new TempTelemetry();
        Seed(
            dir.Path,
            "audit.summary version=x day=85 unconnected=1 emptySlots=2 dry=3 mixed=1 unstaffed=4 missingPlans=5 cashBelowReserve=6 pinMismatch=0 bareLeases=0 healed=1\n");
        var bar = TopBar.Line(85, 1000m, 20m, 7m, 1, true, 1);
        var health = "Stores supplied unconnected=9  Slots filled emptySlots=8  Plans present missingPlans=7  Last heal healed=1 action=connect";
        var controls = Controls.Row(autopilot: true, dryRun: false);
        Telemetry.Reset();
        var first = Telemetry.Record(dir.Path, bar, health, controls);
        LoadLog.AppendRaw(
            LoadLog.CeoLogPath(dir.Path),
            "audit.summary version=x day=85 unconnected=1 emptySlots=2 dry=99 mixed=1 unstaffed=4 missingPlans=5 cashBelowReserve=6 pinMismatch=0 bareLeases=0 healed=1\n");
        var second = Telemetry.Record(dir.Path, bar, health, controls);
        var cells = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1].Split(',');
        Assert.Contains("telemetry.written ", first);
        Assert.Equal("", second);
        Assert.Equal("3", cells[7]);
        Assert.NotEqual("99", cells[7]);
    }

    private sealed class TempTelemetry : IDisposable
    {
        public TempTelemetry()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-telemetry").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
