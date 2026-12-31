using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using ChaoticCEO;
using ChaoticCEO.Core;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class SnapshotTests
{
    private const int Day = 68;
    private const string Store = "ba:street_fifthavenue 57";
    private const string Factory = "ba:street_fourthstreet 46";

    [Fact]
    public void Snapshot_paths_are_loopback_analytics_routes()
    {
        Assert.Equal("/snapshot", BrainProtocol.SnapshotPath);
        Assert.Equal("/analytics", BrainProtocol.AnalyticsPath);
        Assert.Equal("snapshot-ok", BrainProtocol.SnapshotBody);
    }

    [Fact]
    public void Snapshot_body_is_read_only_facts_without_save_bytes()
    {
        var body = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());

        Assert.StartsWith("snapshot version=", body);
        Assert.Contains(" day=" + Day, body);
        Assert.Contains("hud ", body);
        Assert.Contains("spend.store ", body);
        Assert.Contains("factory.raw.capped ", body);
        Assert.DoesNotContain(".hsg", body);
        Assert.DoesNotContain("/save", body);
        Assert.DoesNotContain("GameInstance", body);
        Assert.True(EmpireSnapshot.IsReadOnly(body));
    }

    [Fact]
    public void Brain_analytics_builds_a_telemetry_row_from_the_snapshot()
    {
        var snapshot = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());
        var analytics = BrainAnalytics.Compute(snapshot);

        Assert.Contains("telemetry.header " + Telemetry.Header, analytics);
        Assert.Contains("telemetry.row " + Day + ",1000,20,7,1,9,8,3,1,4,7,6,0,1,connect,", analytics);
        Assert.Contains("brain.analytics day=" + Day, analytics);
    }

    [Fact]
    public void Brain_analytics_builds_store_daily_from_spend_store()
    {
        var snapshot = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());
        var analytics = BrainAnalytics.Compute(snapshot);

        Assert.Contains("daily.header " + LogRouter.DailyHeader, analytics);
        Assert.Contains("daily.row ", analytics);
        Assert.Contains("," + Day + "," + Store + ",retail,900,", analytics);
    }

    [Fact]
    public void Brain_analytics_builds_a_dream_decision_from_a_raw_clip()
    {
        var snapshot = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());
        var analytics = BrainAnalytics.Compute(snapshot);

        Assert.Contains("decision.row ", analytics);
        Assert.Contains("\"action\":\"raw_capped\"", analytics);
        Assert.Contains("\"reason\":\"cash_reserve\"", analytics);
        Assert.Contains("\"node_id\":\"" + Factory + "\"", analytics);
        Assert.Contains("\"avail\":300000", analytics);
    }

    [Fact]
    public void Unauthenticated_snapshot_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            var raw = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(session.Port),
                token: null,
                origin: null,
                body: EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));
            Assert.Equal(401, raw.Status);
            Assert.NotEqual(BrainProtocol.SnapshotBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Snapshot_before_handshake_is_rejected_even_with_the_boot_token()
    {
        var port = FirstFreePort();
        var token = BrainProtocol.NewToken();
        using var brain = StartBrain(port, token, BrainProtocol.Version);
        try
        {
            WaitPort(port);
            var raw = RawRequest(
                port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(port),
                token: token,
                origin: null,
                body: EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));
            Assert.Equal(401, raw.Status);
            Assert.NotEqual(BrainProtocol.SnapshotBody, raw.Body);
        }
        finally
        {
            StopBrain(brain, port, token);
        }
    }

    [Fact]
    public void Analytics_before_snapshot_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            var raw = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.AnalyticsPath,
                host: Host(session.Port),
                token: session.Token,
                origin: null);
            Assert.Equal(409, raw.Status);
            Assert.NotEqual("brain.analytics", raw.Body.Split('\n')[0]);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Handshake_then_snapshot_returns_analytics_rows()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            var snapshot = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());
            var pushed = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(session.Port),
                token: session.Token,
                origin: null,
                body: snapshot);
            Assert.Equal(200, pushed.Status);
            Assert.Equal(BrainProtocol.SnapshotBody, pushed.Body);

            var analytics = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.AnalyticsPath,
                host: Host(session.Port),
                token: session.Token,
                origin: null);
            Assert.Equal(200, analytics.Status);
            Assert.Contains("telemetry.row " + Day + ",1000,", analytics.Body);
            Assert.Contains("\"action\":\"raw_capped\"", analytics.Body);
            Assert.Contains(Store, analytics.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Snapshot_push_keeps_brain_off_appdata()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var before = SnapshotAppDataExceptCeoLog(dir.Path);
            var snapshot = EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines());
            Assert.True(BrainHost.PushSnapshot(snapshot));
            var analytics = BrainHost.ReadAnalytics();
            Assert.Contains("telemetry.row ", analytics);
            Assert.Equal(before, SnapshotAppDataExceptCeoLog(dir.Path));
            Assert.False(File.Exists(Telemetry.CsvPath(dir.Path)));
            Assert.False(Directory.Exists(Path.Combine(dir.Path, "ChaoticCEO", "analytics")));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Link_writer_persists_brain_analytics_rows()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var line = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", line);
            Assert.Contains(" bytes=", line);
            Assert.Contains(" ms=", line);
            var telemetry = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));
            Assert.Equal(Telemetry.Header, telemetry[0]);
            Assert.StartsWith(Day + ",1000,20,7,1,", telemetry[1]);
            var daily = LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "analytics", "store_daily.csv"));
            Assert.Contains(Store, daily);
            var decisions = LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "analytics", "dream_decisions.jsonl"));
            Assert.Contains("\"action\":\"raw_capped\"", decisions);
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            Assert.Contains("brain.snapshot ", log);
            Assert.Contains("brain.analytics ", log);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Missing_brain_leaves_existing_telemetry_unchanged()
    {
        using var dir = new TempLog();
        BrainHost.StopCurrent();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        Telemetry.Record(dir.Path, Bar(), Health(), Controls());
        var before = LoadLog.ReadAllText(Telemetry.CsvPath(dir.Path));

        var line = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());

        Assert.Equal("", line);
        Assert.Equal(before, LoadLog.ReadAllText(Telemetry.CsvPath(dir.Path)));
        Assert.DoesNotContain("brain.snapshot ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void Save_bytes_are_rejected_as_a_snapshot()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(session.Port),
                token: session.Token,
                origin: null,
                body: "snapshot version=x day=68\n/save GameInstance");
            Assert.Equal(400, raw.Status);
            Assert.NotEqual(BrainProtocol.SnapshotBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Unauthenticated_analytics_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(BrainHost.PushSnapshot(EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines())));
            var raw = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.AnalyticsPath,
                host: Host(session.Port),
                token: null,
                origin: null);
            Assert.Equal(401, raw.Status);
            Assert.DoesNotContain("telemetry.row ", raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Brain_telemetry_row_matches_the_link_record()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        Telemetry.Record(dir.Path, Bar(), Health(), Controls());
        var link = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path))[1];
        var analytics = BrainAnalytics.Compute(EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));
        var brain = BrainAnalytics.TelemetryCsv(analytics).Split('\n')[1];

        Assert.Equal(link, brain);
    }

    [Fact]
    public void Foreign_host_cannot_push_a_snapshot()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: "example.com:" + session.Port,
                token: session.Token,
                origin: null,
                body: EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));
            Assert.Equal(403, raw.Status);
            Assert.NotEqual(BrainProtocol.SnapshotBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Chain_handshake_then_snapshot_then_brain_analytics_then_link_writer()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain analytics → Link writer
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string health;
        string pushed;
        try
        {
            health = BrainHost.ReadHealth(session);
            pushed = SnapshotPush.Run(dir.Path, Day, Bar(), HealthLine(), Controls());
            LinkWriter.Ready();
        }
        finally
        {
            var stopped = BrainHost.Stop(session);
            Assert.True(stopped.Exited);
            Assert.True(stopped.ElapsedMs <= Packaging.UnloadBudgetMs);
        }

        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var tokenAt = log.IndexOf("brain.token ", StringComparison.Ordinal);
        var handshakeAt = log.IndexOf("brain.handshake ", StringComparison.Ordinal);
        var healthAt = log.IndexOf("brain.health ", StringComparison.Ordinal);
        var snapshotAt = log.IndexOf("brain.snapshot ", StringComparison.Ordinal);
        var analyticsAt = log.IndexOf("brain.analytics ", StringComparison.Ordinal);

        Assert.StartsWith(loaded, log);
        Assert.True(session.Handshake);
        Assert.Equal(Packaging.HealthBody, health);
        Assert.Contains("brain.snapshot ", pushed);
        Assert.True(tokenAt >= 0 && handshakeAt > tokenAt && healthAt > handshakeAt);
        Assert.True(snapshotAt > healthAt && analyticsAt > snapshotAt);
        var telemetry = LoadLog.ReadAllLines(Telemetry.CsvPath(dir.Path));
        Assert.Equal(Day.ToString(), telemetry[1].Split(',')[0]);
        Assert.Equal("1000", telemetry[1].Split(',')[1]);
        Assert.Contains("\"action\":\"raw_capped\"", LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "analytics", "dream_decisions.jsonl")));
        Assert.Contains(Store, LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "analytics", "store_daily.csv")));
    }

    [Fact]
    public void Chain_day_roll_then_snapshot_then_brain_analytics_then_link_writer()
    {
        // Chain: day roll → snapshot → Brain analytics → Link writer
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var rolled = DayRoll.Apply(
                dir.Path,
                Day,
                Day + 1,
                Array.Empty<FinancialDay>(),
                Array.Empty<DeliveryStop>(),
                Array.Empty<WarehouseHold>());
            Assert.Contains("day.rolled ", rolled);
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), HealthLine(), Controls());
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", pushed);
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            var rolledAt = log.IndexOf("day.rolled ", StringComparison.Ordinal);
            var snapshotAt = log.IndexOf("brain.snapshot ", StringComparison.Ordinal);
            var analyticsAt = log.IndexOf("brain.analytics ", StringComparison.Ordinal);
            Assert.True(rolledAt >= 0 && snapshotAt > rolledAt && analyticsAt > snapshotAt);
            Assert.True(File.Exists(Telemetry.CsvPath(dir.Path)));
            Assert.Contains("\"action\":\"raw_capped\"", LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "analytics", "dream_decisions.jsonl")));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Chain_telemetry_record_then_snapshot_keeps_the_link_row()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain analytics → Link writer
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        Telemetry.Record(dir.Path, Bar(), Health(), Controls());
        var before = LoadLog.ReadAllText(Telemetry.CsvPath(dir.Path));
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            LinkWriter.Ready();
            Assert.Contains("brain.snapshot ", pushed);
            Assert.Equal(before, LoadLog.ReadAllText(Telemetry.CsvPath(dir.Path)));
            Assert.Contains("brain.analytics ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Chain_unauthenticated_snapshot_loses_to_the_handshake()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain analytics → Link writer
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var denied = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(session.Port),
                token: null,
                origin: null,
                body: EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));
            var allowed = BrainHost.PushSnapshot(EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines()));

            Assert.True(session.Handshake);
            Assert.Equal(401, denied.Status);
            Assert.True(allowed);
            Assert.Contains("telemetry.row ", BrainHost.ReadAnalytics());
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    private static string Bar()
    {
        return TopBar.Line(Day, 1000m, 20m, 7m, 1, true, 1);
    }

    private static string Health()
    {
        return "Stores supplied unconnected=9  Slots filled emptySlots=8  Plans present missingPlans=7  Last heal healed=1 action=connect";
    }

    private static string HealthLine()
    {
        return Health();
    }

    private static string Controls()
    {
        return ChaoticCEO.Controls.Row(autopilot: true, dryRun: false);
    }

    private static string[] SeedLines()
    {
        return new[]
        {
            "audit.summary version=x day=" + Day + " unconnected=1 emptySlots=2 dry=3 mixed=1 unstaffed=4 missingPlans=5 cashBelowReserve=6 pinMismatch=0 bareLeases=0 healed=1",
            "audit.healed version=x day=" + Day + " action=connect store=ba:street_fourthavenue 28 warehouse=W11 item=ba:itemname_haircareproduct call=Add dry=false",
            "spend.store version=x day=" + Day + " street=ba:street_fifthavenue number=57 kind=retail sales=900 goods=0 wages=45 rent=23 marketing=0 theft=0 license=0 ongoing=68 profit=900 check=900 gap=0",
            "factory.raw.capped version=x day=" + Day + " street=ba:street_fourthstreet number=46 item=ba:itemname_uncutgemsexpensive reason=cash_reserve rawCapBy=cash_reserve avail=300000 need=400000 reserve=7000",
        };
    }

    private static void SeedLog(string localAppData)
    {
        var path = LoadLog.CeoLogPath(localAppData);
        foreach (var line in SeedLines())
        {
            LoadLog.Append(path, line);
        }
    }

    private static string Host(int port)
    {
        return Packaging.Loopback + ":" + port;
    }

    private static string ModsLocalRoot()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(
            local.Replace(@"\Local", @"\LocalLow"),
            "Hovgaard Games",
            "Big Ambitions",
            "ModsLocal");
    }

    private static string SnapshotAppDataExceptCeoLog(string localAppData)
    {
        var root = Path.Combine(localAppData, LoadLog.ModId);
        if (!Directory.Exists(root))
        {
            return "";
        }

        var rows = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("ceo.log", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => path + "=" + new FileInfo(path).Length);
        return string.Join("|", rows);
    }

    private static int FirstFreePort()
    {
        for (var port = Packaging.PortMin; port <= Packaging.PortMax; port++)
        {
            TcpListener? listener = null;
            try
            {
                listener = new TcpListener(System.Net.IPAddress.Loopback, port);
                listener.Start();
                return port;
            }
            catch (SocketException)
            {
            }
            finally
            {
                listener?.Stop();
            }
        }

        throw new InvalidOperationException("no loopback port");
    }

    private static Process StartBrain(int port, string token, int protocol)
    {
        var start = new ProcessStartInfo
        {
            FileName = Packaging.BrainPath(ModsLocalRoot()),
            Arguments = "--port " + port + " --token " + token + " --protocol " + protocol,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        return Process.Start(start) ?? throw new InvalidOperationException("Brain did not start");
    }

    private static void WaitPort(int port)
    {
        var until = DateTime.UtcNow.AddMilliseconds(Packaging.UnloadBudgetMs);
        while (DateTime.UtcNow < until)
        {
            try
            {
                var raw = RawRequest(port, "GET", "/health", host: Host(port), token: null, origin: null);
                if (raw.Status > 0)
                {
                    return;
                }
            }
            catch (Exception)
            {
            }

            Thread.Sleep(20);
        }
    }

    private static void StopBrain(Process brain, int port, string token)
    {
        try
        {
            RawRequest(port, "GET", "/shutdown", host: Host(port), token: token, origin: null);
        }
        catch (Exception)
        {
        }

        if (!brain.WaitForExit(Packaging.UnloadBudgetMs))
        {
            brain.Kill(entireProcessTree: true);
            brain.WaitForExit(Packaging.UnloadBudgetMs);
        }
    }

    private static RawResponse RawRequest(
        int port,
        string method,
        string path,
        string host,
        string? token,
        string? origin,
        string? body = null)
    {
        using var client = new TcpClient();
        client.Connect(Packaging.Loopback, port);
        using var stream = client.GetStream();
        stream.ReadTimeout = 1000;
        stream.WriteTimeout = 1000;
        var payload = body ?? "";
        var request = method + " " + path + " HTTP/1.1\r\nHost: " + host + "\r\nConnection: close\r\n";
        if (!string.IsNullOrEmpty(token))
        {
            request += "Authorization: Bearer " + token + "\r\n";
        }

        if (!string.IsNullOrEmpty(origin))
        {
            request += "Origin: " + origin + "\r\n";
        }

        if (payload.Length > 0)
        {
            request += "Content-Length: " + Encoding.ASCII.GetByteCount(payload) + "\r\n";
        }

        request += "\r\n" + payload;
        var bytes = Encoding.ASCII.GetBytes(request);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd();
        var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var head = split < 0 ? text : text.Substring(0, split);
        var responseBody = split < 0 ? "" : text.Substring(split + 4);
        var status = 0;
        var first = head.Split('\n')[0].Trim();
        var parts = first.Split(' ');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[1], out status);
        }

        return new RawResponse(status, responseBody);
    }

    private sealed class RawResponse
    {
        public RawResponse(int status, string body)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; }
        public string Body { get; }
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-ceo").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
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
