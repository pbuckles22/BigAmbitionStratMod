using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using ChaoticCEO;
using ChaoticCEO.Core;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class ParityTests
{
    private const int Day = 68;
    private const string Gym = "ba:businesstype_gym";
    private const string Street = "ba:street_seventhavenue";

    [Fact]
    public void Decide_path_is_the_loopback_planner_route()
    {
        Assert.Equal("/decide", BrainProtocol.DecidePath);
    }

    [Fact]
    public void Planner_facts_round_trip_keeps_the_open_candidate()
    {
        var facts = NewSaveFacts();
        var text = PlannerFacts.Format(facts);
        var parsed = PlannerFacts.Parse(text);

        Assert.Contains("plan ", text);
        Assert.Equal(1, parsed.Stage);
        Assert.Equal(facts.Opens.Count, parsed.Opens.Count);
        Assert.Contains(parsed.Opens, open => open.Type == Gym);
        Assert.Equal(20_000m, parsed.Cash);
        Assert.True(EmpireSnapshot.IsReadOnly(Snapshot(facts)));
        Assert.DoesNotContain(".hsg", text);
        Assert.DoesNotContain("/save", text);
    }

    [Fact]
    public void Shadow_planner_picks_gym_open_on_a_new_save()
    {
        WinRun.ClearPending();
        var pick = ShadowPlanner.Decide(Snapshot(NewSaveFacts()));

        Assert.Equal("open", pick.Kind);
        Assert.Equal(Gym, pick.Detail);
        Assert.True(pick.Chosen);
        WinRun.ClearPending();
    }

    [Fact]
    public void Shadow_planner_matches_link_winrun_next()
    {
        WinRun.ClearPending();
        var facts = NewSaveFacts();
        var link = LinkDecide(facts);
        var brain = ShadowPlanner.Decide(Snapshot(facts));

        Assert.Equal(link.Kind, brain.Kind);
        Assert.Equal(link.Detail, brain.Detail);
        Assert.Equal(link.Chosen, brain.Chosen);
        Assert.Equal("open", link.Kind);
        WinRun.ClearPending();
    }

    [Fact]
    public void Parity_diffs_are_zero_when_picks_match()
    {
        var link = new PlaybookStep("open", Gym, true);
        var brain = new PlaybookStep("open", Gym, true);

        Assert.Equal(0, PlannerParity.Diffs(link, brain));
        Assert.Contains("brain.parity ", PlannerParity.Line(Day, link, brain));
        Assert.Contains(" diffs=0", PlannerParity.Line(Day, link, brain));
    }

    [Fact]
    public void Parity_diffs_are_one_when_picks_differ()
    {
        var link = new PlaybookStep("open", Gym, true);
        var brain = new PlaybookStep("where", Street + " 30", true);

        Assert.Equal(1, PlannerParity.Diffs(link, brain));
        Assert.Contains(" diffs=1", PlannerParity.Line(Day, link, brain));
        Assert.Contains(" link=open:" + Gym, PlannerParity.Line(Day, link, brain));
        Assert.Contains(" brain=where:" + Street + " 30", PlannerParity.Line(Day, link, brain));
    }

    [Fact]
    public void Pending_open_picks_the_same_site_on_both_planners()
    {
        WinRun.ClearPending();
        var facts = new PlannerFacts(
            Day,
            1,
            Array.Empty<OpenCandidate>(),
            Gym,
            new[]
            {
                new SiteCandidate(Street, 30, familyOnStreet: 0, traffic: 20m, dailyRent: 10m, cost: 5_000m),
            },
            20_000m,
            100m,
            MoneyPick.None(),
            RunPick.None());
        var link = LinkDecide(facts);
        var brain = ShadowPlanner.Decide(Snapshot(facts));

        Assert.Equal("where", link.Kind);
        Assert.Equal(Street + " 30", link.Detail);
        Assert.Equal(0, PlannerParity.Diffs(link, brain));
        WinRun.ClearPending();
    }

    [Fact]
    public void Sleep_run_beats_open_on_both_planners()
    {
        WinRun.ClearPending();
        var facts = NewSaveFacts(run: new RunPick("sleep", true));
        var link = LinkDecide(facts);
        var brain = ShadowPlanner.Decide(Snapshot(facts));

        Assert.Equal("run", link.Kind);
        Assert.Equal("sleep", link.Detail);
        Assert.Equal(link.Kind, brain.Kind);
        Assert.Equal(link.Detail, brain.Detail);
        Assert.Equal(0, PlannerParity.Diffs(link, brain));
        WinRun.ClearPending();
    }

    [Fact]
    public void Unauthenticated_decide_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.DecidePath,
                host: Host(session.Port),
                token: null,
                origin: null);

            Assert.Equal(401, denied.Status);
            Assert.DoesNotContain("brain.decide ", denied.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Decide_before_snapshot_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.DecidePath,
                host: Host(session.Port),
                token: session.Token,
                origin: null);

            Assert.Equal(409, denied.Status);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Decide_before_handshake_is_rejected_even_with_the_boot_token()
    {
        var port = FirstFreePort();
        var token = BrainProtocol.NewToken();
        using var brain = StartBrain(port, token, BrainProtocol.Version);
        try
        {
            WaitPort(port);
            var denied = RawRequest(
                port,
                "GET",
                BrainProtocol.DecidePath,
                host: Host(port),
                token: token,
                origin: null);

            Assert.Equal(401, denied.Status);
        }
        finally
        {
            StopBrain(brain, port, token);
        }
    }

    [Fact]
    public void Handshake_then_snapshot_returns_the_brain_decide()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var decided = BrainHost.ReadDecide();

            Assert.Contains("brain.decide ", decided);
            Assert.Contains(" kind=open", decided);
            Assert.Contains(" detail=" + Gym, decided);
            Assert.Contains(" chosen=true", decided);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Missing_brain_leaves_the_link_decide_unchanged()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        WinRun.ClearPending();
        var facts = NewSaveFacts();
        var before = LinkDecide(facts);
        var line = PlannerShadow.Run(dir.Path, Day, facts);
        var after = LinkDecide(facts);

        Assert.Equal("", line);
        Assert.Equal(before.Kind, after.Kind);
        Assert.Equal(before.Detail, after.Detail);
        Assert.DoesNotContain("brain.parity ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
        WinRun.ClearPending();
    }

    [Fact]
    public void Save_bytes_are_rejected_as_a_planner_snapshot()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var denied = RawRequest(
                session.Port,
                "POST",
                BrainProtocol.SnapshotPath,
                host: Host(session.Port),
                token: session.Token,
                origin: null,
                body: Snapshot(NewSaveFacts()) + "\n/save GameInstance.hsg\n");

            Assert.Equal(400, denied.Status);
            Assert.False(EmpireSnapshot.IsReadOnly(Snapshot(NewSaveFacts()) + "\n/save GameInstance.hsg\n"));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Planner_shadow_keeps_brain_off_appdata()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            LinkWriter.Ready();
            var before = SnapshotAppDataExceptCeoLog(dir.Path);
            var line = PlannerShadow.Run(dir.Path, Day, NewSaveFacts());
            LinkWriter.Ready();

            Assert.Contains("brain.parity ", line);
            Assert.Contains(" diffs=0", line);
            Assert.Equal(before, SnapshotAppDataExceptCeoLog(dir.Path));
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_handshake_then_snapshot_then_brain_decide_then_link_decide_then_diffs_zero()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain decide → Link decide → diffs=0
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string health;
        string pushed;
        string decided;
        PlaybookStep link;
        string parity;
        try
        {
            WinRun.ClearPending();
            health = BrainHost.ReadHealth(session);
            pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            decided = BrainHost.ReadDecide();
            link = LinkDecide(NewSaveFacts());
            parity = PlannerShadow.Run(dir.Path, Day, NewSaveFacts());
            LinkWriter.Ready();
        }
        finally
        {
            var stopped = BrainHost.Stop(session);
            Assert.True(stopped.Exited);
            Assert.True(stopped.ElapsedMs <= Packaging.UnloadBudgetMs);
            WinRun.ClearPending();
        }

        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var tokenAt = log.IndexOf("brain.token ", StringComparison.Ordinal);
        var handshakeAt = log.IndexOf("brain.handshake ", StringComparison.Ordinal);
        var healthAt = log.IndexOf("brain.health ", StringComparison.Ordinal);
        var snapshotAt = log.IndexOf("brain.snapshot ", StringComparison.Ordinal);
        var analyticsAt = log.IndexOf("brain.analytics ", StringComparison.Ordinal);
        var parityAt = log.IndexOf("brain.parity ", StringComparison.Ordinal);

        Assert.StartsWith(loaded, log);
        Assert.True(session.Handshake);
        Assert.Equal(Packaging.HealthBody, health);
        Assert.Contains("brain.snapshot ", pushed);
        Assert.Contains("brain.decide ", decided);
        Assert.Equal("open", link.Kind);
        Assert.Equal(Gym, link.Detail);
        Assert.Contains(" diffs=0", parity);
        Assert.True(tokenAt >= 0 && handshakeAt > tokenAt && healthAt > handshakeAt);
        Assert.True(snapshotAt > healthAt && analyticsAt > snapshotAt && parityAt > analyticsAt);
    }

    [Fact]
    public void Chain_day_roll_then_snapshot_then_brain_decide_then_link_decide()
    {
        // Chain: day roll → snapshot → Brain decide → Link decide → diffs=0
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            var rolled = DayRoll.Apply(
                dir.Path,
                Day,
                Day + 1,
                Array.Empty<FinancialDay>(),
                Array.Empty<DeliveryStop>(),
                Array.Empty<WarehouseHold>());
            Assert.Contains("day.rolled ", rolled);
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            var decided = BrainHost.ReadDecide();
            var link = LinkDecide(NewSaveFacts());
            var parity = PlannerShadow.Run(dir.Path, Day, NewSaveFacts());
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", pushed);
            Assert.Contains(" kind=open", decided);
            Assert.Equal("open", link.Kind);
            Assert.Contains(" diffs=0", parity);
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            var rolledAt = log.IndexOf("day.rolled ", StringComparison.Ordinal);
            var snapshotAt = log.IndexOf("brain.snapshot ", StringComparison.Ordinal);
            var parityAt = log.IndexOf("brain.parity ", StringComparison.Ordinal);
            Assert.True(rolledAt >= 0 && snapshotAt > rolledAt && parityAt > snapshotAt);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_unauthenticated_decide_loses_to_the_handshake()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain decide → Link decide → diffs=0
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.DecidePath,
                host: Host(session.Port),
                token: null,
                origin: null,
                body: null);
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var allowed = BrainHost.ReadDecide();
            var link = LinkDecide(NewSaveFacts());

            Assert.True(session.Handshake);
            Assert.Equal(401, denied.Status);
            Assert.Contains(" kind=open", allowed);
            Assert.Equal("open", link.Kind);
            Assert.Equal(0, PlannerParity.Diffs(link, ShadowPlanner.Parse(allowed)));
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_snapshot_push_then_brain_decide_then_link_decide()
    {
        // Chain: snapshot → Brain decide → Link decide → diffs=0
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            PlannerCapture.Last = NewSaveFacts();
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            var decided = BrainHost.ReadDecide();
            var link = LinkDecide(NewSaveFacts());
            var parity = PlannerShadow.Run(dir.Path, Day, NewSaveFacts());
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", pushed);
            Assert.Contains(" kind=open", decided);
            Assert.Equal("open", link.Kind);
            Assert.Contains(" diffs=0", parity);
        }
        finally
        {
            BrainHost.Stop(session);
            PlannerCapture.Last = null;
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_brain_mismatch_does_not_change_the_link_pick()
    {
        // Chain: snapshot → Brain decide → Link decide → diffs=0
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            var facts = NewSaveFacts();
            Assert.True(BrainHost.PushSnapshot(Snapshot(facts)));
            var link = LinkDecide(facts);
            var forced = new PlaybookStep("where", Street + " 30", true);
            var diffs = PlannerParity.Diffs(link, forced);
            var after = LinkDecide(facts);

            Assert.Equal("open", link.Kind);
            Assert.Equal(Gym, link.Detail);
            Assert.Equal(1, diffs);
            Assert.Equal(link.Kind, after.Kind);
            Assert.Equal(link.Detail, after.Detail);
            Assert.True(link.Chosen);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    private static PlannerFacts NewSaveFacts(RunPick? run = null)
    {
        return new PlannerFacts(
            Day,
            1,
            Open.StageOneCandidates(Starter.Catalog(), new Dictionary<string, int>(), ""),
            "",
            new[]
            {
                new SiteCandidate(Street, 30, familyOnStreet: 0, traffic: 20m, dailyRent: 10m, cost: 5_000m),
            },
            20_000m,
            100m,
            MoneyPick.None(),
            run ?? RunPick.None());
    }

    private static PlaybookStep LinkDecide(PlannerFacts facts)
    {
        return WinRun.Next(
            facts.Stage,
            facts.Opens,
            facts.PendingOpen,
            facts.Sites,
            facts.Cash,
            facts.Reserve,
            facts.Money,
            facts.Run,
            facts.OwnedHealth,
            facts.Tax,
            facts.TruckLoadFraction,
            facts.RequiredCourse,
            facts.RoiStores,
            facts.Hard,
            facts.OwnedLots,
            facts.LoanRoom,
            facts.OfficeLeap);
    }

    private static string Snapshot(PlannerFacts facts)
    {
        return EmpireSnapshot.Build(Day, Bar(), Health(), Controls(), SeedLines(), facts);
    }

    private static string Bar()
    {
        return TopBar.Line(Day, 1000m, 20m, 7m, 1, true, 1);
    }

    private static string Health()
    {
        return "Stores supplied unconnected=9  Slots filled emptySlots=8  Plans present missingPlans=7  Last heal healed=1 action=connect";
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
