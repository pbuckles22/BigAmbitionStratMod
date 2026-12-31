using System.Diagnostics;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(LinkWriterState))]
public class LinkWriterTests
{
    [Fact]
    public void Writer_thread_is_background()
    {
        LinkWriter.Start();
        try
        {
            Assert.True(LinkWriter.Running);
            Assert.True(LinkWriter.IsBackground);
        }
        finally
        {
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Append_while_the_writer_runs_does_not_write_on_the_caller_thread()
    {
        using var dir = new TempLog();
        var path = Path.Combine(dir.Path, "ChaoticCEO", "ceo.log");
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            LinkWriter.Pause();
            LoadLog.Append(path, "writer.probe caller=1");

            Assert.Contains("writer.probe caller=1", LoadLog.ReadAllText(path));
            Assert.DoesNotContain("writer.probe caller=1", ReadDisk(path));
            Assert.NotEqual(Environment.CurrentManagedThreadId, LinkWriter.LastWriteThreadId);
        }
        finally
        {
            LinkWriter.Resume();
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Flush_makes_queued_ceo_log_lines_readable_on_disk()
    {
        using var dir = new TempLog();
        var path = Path.Combine(dir.Path, "ChaoticCEO", "ceo.log");
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            LinkWriter.Pause();
            LoadLog.Append(path, "writer.probe flush=1");
            Assert.DoesNotContain("writer.probe flush=1", ReadDisk(path));

            LinkWriter.Resume();
            Assert.True(LinkWriter.Flush());
            Assert.Contains("writer.probe flush=1", ReadDisk(path));
        }
        finally
        {
            LinkWriter.Resume();
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Crash_caught_drains_the_writer_before_returning()
    {
        CrashTrace.Reset();
        using var dir = new TempLog();
        var path = Path.Combine(dir.Path, "ceo.log");
        LinkWriter.Start();
        try
        {
            CrashTrace.Bind(dir.Path);
            CrashTrace.Pulse(4);
            LinkWriter.Pause();
            LoadLog.Append(path, "writer.probe before-crash=1");

            Exception thrown;
            try
            {
                throw new InvalidOperationException("writer crash");
            }
            catch (Exception ex)
            {
                thrown = ex;
            }

            LinkWriter.Resume();
            var line = CrashTrace.Catch(path, thrown, "TryWriter", "queued=1");
            var disk = ReadDisk(path);

            Assert.StartsWith("crash.caught version=" + LoadLog.Version, line);
            Assert.Contains("writer.probe before-crash=1", disk);
            Assert.Contains("crash.caught ", disk);
        }
        finally
        {
            LinkWriter.Resume();
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Stop_drains_queued_writes_inside_the_unload_budget()
    {
        using var dir = new TempLog();
        var path = Path.Combine(dir.Path, "ChaoticCEO", "ceo.log");
        LinkWriter.Start();
        LoadLog.StartSession(dir.Path);
        LinkWriter.Pause();
        LoadLog.Append(path, "writer.probe unload=1");
        LinkWriter.Resume();

        var clock = Stopwatch.StartNew();
        LinkWriter.Stop();
        clock.Stop();

        Assert.False(LinkWriter.Running);
        Assert.True(clock.ElapsedMilliseconds <= LinkWriter.DrainBudgetMs);
        Assert.Contains("writer.probe unload=1", ReadDisk(path));
    }

    [Fact]
    public void Sidecar_rows_drain_through_the_same_writer()
    {
        using var dir = new TempLog();
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            LogRouter.Open(dir.Path, 68);
            Assert.True(LinkWriter.Flush());
            LinkWriter.Pause();
            StockTrace.Write(
                dir.Path,
                68,
                "open",
                new[] { new WarehouseHold("Import Hub", "ba:street_twentythirdstreet", 11, "ba:itemname_paperbag", 500) },
                new[] { new StockRow("ba:street_fifthavenue 57", "ba:itemname_paperbag", 0) },
                null,
                null,
                null,
                hour: 8);
            var trace = Path.Combine(dir.Path, "ChaoticCEO", "trace", "day-0068.jsonl");
            Assert.False(File.Exists(trace) && ReadDisk(trace).Contains("hub.stock"));

            LinkWriter.Resume();
            Assert.True(LinkWriter.Flush());
            Assert.Contains("hub.stock", ReadDisk(trace));
        }
        finally
        {
            LinkWriter.Resume();
            LinkWriter.Stop();
            LogRouter.Close(dir.Path);
        }
    }

    [Fact]
    public void Day_roll_flush_puts_day_rolled_and_csv_views_on_disk()
    {
        using var dir = new TempLog();
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            var watch = new DayWatch();
            watch.Tick(dir.Path, 1013, Days(1013), Routes(), Holds());
            var rolled = watch.Tick(dir.Path, 1014, Days(1013), Routes(), Holds());
            var log = ReadDisk(LoadLog.CeoLogPath(dir.Path));

            Assert.Equal("day.rolled version=" + LoadLog.Version + " day=1014", rolled);
            Assert.Contains("day.rolled version=" + LoadLog.Version + " day=1014", log);
            Assert.Contains("1013,ba:street_fourthavenue,28,", ReadDisk(StatementDump.CsvPath(dir.Path)));
            Assert.Contains("ba:street_firstavenue 38", ReadDisk(RouteDump.RoutesPath(dir.Path)));
        }
        finally
        {
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Health_latest_sees_audit_lines_before_the_disk_flush()
    {
        using var dir = new TempLog();
        var path = LoadLog.CeoLogPath(dir.Path);
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            LinkWriter.Pause();
            LoadLog.Append(path, "audit.summary unconnected=0 emptySlots=0 dry=0 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 healed=0");
            var shown = Health.Latest(dir.Path);

            Assert.Contains("unconnected=0", shown);
            Assert.DoesNotContain("audit.summary ", ReadDisk(path));
        }
        finally
        {
            LinkWriter.Resume();
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Chain_crash_caught_then_writer_then_flush()
    {
        // Chain: day roll → writer → crash.caught → flush
        CrashTrace.Reset();
        using var dir = new TempLog();
        LinkWriter.Start();
        try
        {
            LoadLog.StartSession(dir.Path);
            var watch = new DayWatch();
            watch.Tick(dir.Path, 1013, Days(1013), Routes(), Holds());
            watch.Tick(dir.Path, 1014, Days(1013), Routes(), Holds());
            CrashTrace.Bind(dir.Path);
            CrashTrace.Pulse(1014);

            Exception thrown;
            try
            {
                throw new InvalidOperationException("writer chain");
            }
            catch (Exception ex)
            {
                thrown = ex;
            }

            var line = CrashTrace.Catch(LoadLog.CeoLogPath(dir.Path), thrown, "TryWriter", "day=1014");
            var disk = ReadDisk(LoadLog.CeoLogPath(dir.Path));

            Assert.Contains("day.rolled version=" + LoadLog.Version + " day=1014", disk);
            Assert.StartsWith("crash.caught version=" + LoadLog.Version, line);
            Assert.Contains("crash.caught ", disk);
        }
        finally
        {
            LinkWriter.Stop();
        }
    }

    [Fact]
    public void Chain_day_roll_then_writer_then_flush()
    {
        // Chain: day roll → writer → flush
        using var dir = new TempLog();
        LinkWriter.Start();
        try
        {
            var loaded = LoadLog.StartSession(dir.Path);
            var watch = new DayWatch();
            var armed = watch.Tick(dir.Path, 1013, Days(1013), Routes(), Holds());
            var rolled = watch.Tick(dir.Path, 1014, Days(1013), Routes(), Holds());

            Assert.Equal(LoadLog.Line(LoadLog.PinnedBuild), loaded);
            Assert.Null(armed);
            Assert.Equal("day.rolled version=" + LoadLog.Version + " day=1014", rolled);
            Assert.Contains("day.rolled version=" + LoadLog.Version + " day=1014", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));

            Assert.True(LinkWriter.Flush());
            var disk = ReadDisk(LoadLog.CeoLogPath(dir.Path));
            Assert.StartsWith(loaded, disk);
            Assert.Contains("csv.written version=" + LoadLog.Version, disk);
            Assert.Contains("routes.written version=" + LoadLog.Version, disk);
            Assert.Contains("day.rolled version=" + LoadLog.Version + " day=1014", disk);
            Assert.True(File.Exists(StatementDump.CsvPath(dir.Path)));
            Assert.True(File.Exists(RouteDump.RoutesPath(dir.Path)));
        }
        finally
        {
            LinkWriter.Stop();
        }
    }

    private static string ReadDisk(string path)
    {
        if (!File.Exists(path))
        {
            return "";
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static FinancialDay[] Days(int day)
    {
        return new[]
        {
            new FinancialDay(
                day,
                new[]
                {
                    new StatementRow(
                        "ba:street_fourthavenue",
                        28,
                        65477f,
                        3897.2825f,
                        9793.2383f,
                        1099f,
                        0f,
                        0f,
                        50687.4805f),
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

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-writer").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            LinkWriter.Stop();
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}

[CollectionDefinition(nameof(LinkWriterState), DisableParallelization = true)]
public sealed class LinkWriterState
{
}
