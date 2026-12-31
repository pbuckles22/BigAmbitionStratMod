using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using ChaoticCEO;
using ChaoticCEO.Core;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class CutoverTests
{
    private const int Day = 68;
    private const string Gym = "ba:businesstype_gym";
    private const string Street = "ba:street_seventhavenue";

    [Fact]
    public void Intent_path_is_the_loopback_planner_route()
    {
        Assert.Equal("/decide", BrainProtocol.DecidePath);
        Assert.Equal("/intent", BrainProtocol.IntentPath);
    }

    [Fact]
    public void Brain_intent_is_the_core_playbook_pick()
    {
        WinRun.ClearPending();
        var intent = PlannerIntent.FromDecide(
            ShadowPlanner.Line(Day, ShadowPlanner.Decide(Snapshot(NewSaveFacts()))),
            clearPending: false);

        Assert.Equal("open", intent.Step.Kind);
        Assert.Equal(Gym, intent.Step.Detail);
        Assert.True(intent.Step.Chosen);
        Assert.False(intent.ClearPending);
        WinRun.ClearPending();
    }

    [Fact]
    public void Link_choose_executes_the_brain_intent_when_brain_answers()
    {
        var brain = new PlaybookStep("where", Street + " 30", true);
        var local = new PlaybookStep("open", Gym, true);
        var pick = PlannerIntent.Choose(brain, local, brainReady: true);

        Assert.Equal("where", pick.Step.Kind);
        Assert.Equal(Street + " 30", pick.Step.Detail);
        Assert.Equal("brain", pick.Source);
        Assert.True(pick.Thin);
        Assert.NotEqual(local.Kind, pick.Step.Kind);
    }

    [Fact]
    public void Link_choose_fail_safes_to_the_local_pick_when_brain_is_silent()
    {
        var local = new PlaybookStep("open", Gym, true);
        var pick = PlannerIntent.Choose(PlaybookStep.None(), local, brainReady: false);

        Assert.Equal("open", pick.Step.Kind);
        Assert.Equal(Gym, pick.Step.Detail);
        Assert.Equal("failsafe", pick.Source);
        Assert.False(pick.Thin);
    }

    [Fact]
    public void Clock_survival_hotkeys_and_checkpoints_are_not_brain_intents()
    {
        Assert.False(PlannerIntent.IsBrainKind("clock"));
        Assert.False(PlannerIntent.IsBrainKind("survival"));
        Assert.False(PlannerIntent.IsBrainKind("hotkey"));
        Assert.False(PlannerIntent.IsBrainKind("checkpoint"));
        Assert.True(PlannerIntent.IsBrainKind("open"));
        Assert.True(PlannerIntent.IsBrainKind("where"));
        Assert.True(PlannerIntent.IsBrainKind("run"));
        Assert.True(PlannerIntent.IsBrainKind("money"));
        Assert.True(PlannerIntent.IsBrainKind("realestate"));
        Assert.False(PlannerIntent.IsBrainKind("estate"));
    }

    [Fact]
    public void Intent_before_handshake_is_rejected_even_with_the_boot_token()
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
                BrainProtocol.IntentPath,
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
    public void Cutover_matches_the_local_open_on_a_new_save()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            var facts = NewSaveFacts();
            var local = LinkDecide(facts);
            var pick = PlannerCutover.Pick(dir.Path, Day, facts);

            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.Equal(local.Kind, pick.Step.Kind);
            Assert.Equal(local.Detail, pick.Step.Detail);
            Assert.Equal(local.Chosen, pick.Step.Chosen);
            Assert.Equal("open", pick.Step.Kind);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Sleep_run_cutover_executes_sleep_ahead_of_open()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        PlaybookStep? executed = null;
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts(run: new RunPick("sleep", true)));
            WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });

            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.Equal("run", pick.Step.Kind);
            Assert.Equal("sleep", pick.Step.Detail);
            Assert.NotNull(executed);
            Assert.Equal("sleep", executed!.Detail);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Intent_parse_keeps_the_street_number_in_where_detail()
    {
        var line = PlannerIntent.Line(Day, new PlaybookStep("where", Street + " 30", true), clearPending: false);
        var parsed = PlannerIntent.Parse(line);

        Assert.Equal("where", parsed.Step.Kind);
        Assert.Equal(Street + " 30", parsed.Step.Detail);
        Assert.True(parsed.Step.Chosen);
        Assert.False(parsed.ClearPending);
    }

    [Fact]
    public void Pending_open_stays_when_brain_where_is_chosen()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            WinRun.NotePending(Gym);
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
            var pick = PlannerCutover.Pick(dir.Path, Day, facts);

            Assert.Equal("brain", pick.Source);
            Assert.Equal("where", pick.Step.Kind);
            Assert.Equal(Street + " 30", pick.Step.Detail);
            Assert.Equal(Gym, WinRun.PendingOpen);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Handshake_then_snapshot_returns_the_brain_intent()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var intent = BrainHost.ReadIntent();

            Assert.Contains("brain.intent ", intent);
            Assert.Contains(" kind=open", intent);
            Assert.Contains(" detail=" + Gym, intent);
            Assert.Contains(" chosen=true", intent);
            Assert.Contains(" clearPending=false", intent);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Unauthenticated_intent_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.IntentPath,
                host: Host(session.Port),
                token: null,
                origin: null);

            Assert.Equal(401, denied.Status);
            Assert.DoesNotContain("brain.intent ", denied.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Intent_before_snapshot_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.IntentPath,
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
    public void Cutover_executes_the_brain_open_on_a_new_save()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        PlaybookStep? executed = null;
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            var day = WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });
            LinkWriter.Ready();

            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.Equal("open", pick.Step.Kind);
            Assert.Equal(Gym, pick.Step.Detail);
            Assert.NotNull(executed);
            Assert.Equal("open", executed!.Kind);
            Assert.Equal(Gym, executed.Detail);
            Assert.Contains("brain.intent ", pick.Line);
            Assert.Contains(" source=brain", pick.Line);
            Assert.Contains(" thin=true", pick.Line);
            Assert.True(day.Loop.Ran);
            Assert.Contains("autopilot.action ", day.Loop.Action);
            Assert.Contains("kind=open", day.Loop.Action);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Missing_brain_fail_safes_and_still_executes_the_local_open()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        BrainHost.StopCurrent();
        PlaybookStep? executed = null;
        WinRun.ClearPending();
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
        WinRun.Day(
            dir.Path,
            Day,
            netWorth: 20_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            pick.Step,
            Needs.Hold(),
            Bar(),
            Health(),
            timeBridge: skip => true,
            actionBridge: (step, call) =>
            {
                executed = step;
                return true;
            });
        LinkWriter.Ready();

        Assert.Equal("failsafe", pick.Source);
        Assert.False(pick.Thin);
        Assert.Equal("open", pick.Step.Kind);
        Assert.Equal(Gym, pick.Step.Detail);
        Assert.NotNull(executed);
        Assert.Equal(Gym, executed!.Detail);
        Assert.Contains("brain.failsafe ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
        Assert.Contains(" reason=timeout", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
        WinRun.ClearPending();
    }

    [Fact]
    public void Cutover_keeps_clock_and_checkpoint_on_link()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        var skipped = false;
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            var day = WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip =>
                {
                    skipped = skip.Advanced;
                    return true;
                },
                actionBridge: (step, call) => true,
                checkpoints: ReadyGymWorld());
            LinkWriter.Ready();

            Assert.Equal("brain", pick.Source);
            Assert.True(PlannerIntent.IsBrainKind(pick.Step.Kind));
            Assert.True(skipped);
            Assert.StartsWith("time.advanced ", day.Loop.Advanced);
            Assert.NotNull(day.Checkpoints);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Pending_open_clears_when_brain_where_is_not_chosen()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            WinRun.NotePending(Gym);
            var facts = new PlannerFacts(
                Day,
                1,
                Array.Empty<OpenCandidate>(),
                Gym,
                Array.Empty<SiteCandidate>(),
                20_000m,
                100m,
                new MoneyPick("loan", 500m, 40, true),
                RunPick.None());
            var pick = PlannerCutover.Pick(dir.Path, Day, facts);

            Assert.Equal("brain", pick.Source);
            Assert.Equal("money", pick.Step.Kind);
            Assert.Equal("", WinRun.PendingOpen);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Cutover_keeps_brain_off_appdata()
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
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            LinkWriter.Ready();

            Assert.Equal("brain", pick.Source);
            Assert.Equal(before, SnapshotAppDataExceptCeoLog(dir.Path));
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_handshake_then_snapshot_then_brain_intent_then_link_execute_then_hot_path_thin()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain decide → Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string health;
        string pushed;
        string decided;
        string intent;
        CutoverPick pick;
        PlaybookStep? executed = null;
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            health = BrainHost.ReadHealth(session);
            pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            decided = BrainHost.ReadDecide();
            intent = BrainHost.ReadIntent();
            pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });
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
        var intentAt = log.IndexOf("brain.intent ", StringComparison.Ordinal);

        Assert.StartsWith(loaded, log);
        Assert.True(session.Handshake);
        Assert.Equal(Packaging.HealthBody, health);
        Assert.Contains("brain.snapshot ", pushed);
        Assert.Contains("brain.decide ", decided);
        Assert.Contains("brain.intent ", intent);
        Assert.Equal("brain", pick.Source);
        Assert.True(pick.Thin);
        Assert.Equal("open", pick.Step.Kind);
        Assert.NotNull(executed);
        Assert.Equal(Gym, executed!.Detail);
        Assert.True(tokenAt >= 0 && handshakeAt > tokenAt && healthAt > handshakeAt);
        Assert.True(snapshotAt > healthAt && intentAt > snapshotAt);
    }

    [Fact]
    public void Chain_day_roll_then_snapshot_then_brain_intent_then_link_execute()
    {
        // Chain: day roll → snapshot → Brain decide → Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var rolled = DayRoll.Apply(
                dir.Path,
                Day,
                Day + 1,
                Array.Empty<FinancialDay>(),
                Array.Empty<DeliveryStop>(),
                Array.Empty<WarehouseHold>());
            Assert.Contains("day.rolled ", rolled);
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            var intent = BrainHost.ReadIntent();
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            PlaybookStep? executed = null;
            WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", pushed);
            Assert.Contains(" kind=open", intent);
            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.NotNull(executed);
            Assert.Equal("open", executed!.Kind);
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            var rolledAt = log.IndexOf("day.rolled ", StringComparison.Ordinal);
            var snapshotAt = log.IndexOf("brain.snapshot ", StringComparison.Ordinal);
            var intentAt = log.IndexOf("brain.intent ", StringComparison.Ordinal);
            Assert.True(rolledAt >= 0 && snapshotAt > rolledAt && intentAt > snapshotAt);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_timeout_fail_safes_then_link_executes_the_local_pick()
    {
        // Chain: Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        BrainHost.StopCurrent();
        WinRun.ClearPending();
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        var local = LinkDecide(NewSaveFacts());
        var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
        PlaybookStep? executed = null;
        WinRun.Day(
            dir.Path,
            Day,
            netWorth: 20_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            pick.Step,
            Needs.Hold(),
            Bar(),
            Health(),
            timeBridge: skip => true,
            actionBridge: (step, call) =>
            {
                executed = step;
                return true;
            });
        LinkWriter.Ready();

        Assert.Equal("open", local.Kind);
        Assert.Equal("failsafe", pick.Source);
        Assert.False(pick.Thin);
        Assert.Equal(local.Kind, pick.Step.Kind);
        Assert.Equal(local.Detail, pick.Step.Detail);
        Assert.NotNull(executed);
        Assert.Equal(local.Detail, executed!.Detail);
        Assert.Contains("brain.failsafe ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_snapshot_push_then_brain_intent_then_link_execute()
    {
        // Chain: snapshot → Brain decide → Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        SeedLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            PlannerCapture.Last = NewSaveFacts();
            var pushed = SnapshotPush.Run(dir.Path, Day, Bar(), Health(), Controls());
            var decided = BrainHost.ReadDecide();
            var intent = BrainHost.ReadIntent();
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            PlaybookStep? executed = null;
            WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });
            LinkWriter.Ready();

            Assert.Contains("brain.snapshot ", pushed);
            Assert.Contains(" kind=open", decided);
            Assert.Contains(" kind=open", intent);
            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.NotNull(executed);
            Assert.Equal(Gym, executed!.Detail);
        }
        finally
        {
            BrainHost.Stop(session);
            PlannerCapture.Last = null;
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_unauthenticated_intent_loses_to_the_handshake()
    {
        // Chain: Link boot → token → Brain handshake → snapshot → Brain decide → Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var denied = RawRequest(
                session.Port,
                "GET",
                BrainProtocol.IntentPath,
                host: Host(session.Port),
                token: null,
                origin: null,
                body: null);
            Assert.True(BrainHost.PushSnapshot(Snapshot(NewSaveFacts())));
            var allowed = BrainHost.ReadIntent();
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            PlaybookStep? executed = null;
            WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) =>
                {
                    executed = step;
                    return true;
                });

            Assert.True(session.Handshake);
            Assert.Equal(401, denied.Status);
            Assert.Contains(" kind=open", allowed);
            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.NotNull(executed);
            Assert.Equal(Gym, executed!.Detail);
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_cutover_then_link_keeps_the_checkpoint_on_the_day()
    {
        // Chain: Brain intent → Link execute → hot path thin
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            WinRun.ClearPending();
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            var pick = PlannerCutover.Pick(dir.Path, Day, NewSaveFacts());
            var day = WinRun.Day(
                dir.Path,
                Day,
                netWorth: 20_000m,
                GameApi.Live(),
                ClearWorld(),
                LiveGuard(),
                heal => HealFate.Done,
                pick.Step,
                Needs.Hold(),
                Bar(),
                Health(),
                timeBridge: skip => true,
                actionBridge: (step, call) => true,
                checkpoints: ReadyGymWorld());

            Assert.Equal("brain", pick.Source);
            Assert.True(pick.Thin);
            Assert.Equal("open", pick.Step.Kind);
            Assert.StartsWith("time.advanced ", day.Loop.Advanced);
            Assert.NotNull(day.Checkpoints);
            Assert.True(PlannerIntent.IsBrainKind(pick.Step.Kind));
        }
        finally
        {
            BrainHost.Stop(session);
            WinRun.ClearPending();
        }
    }

    [Fact]
    public void Chain_brain_intent_wins_when_the_local_pick_would_differ()
    {
        // Chain: snapshot → Brain decide → Brain intent → Link execute → hot path thin
        var brain = new PlaybookStep("run", "sleep", true);
        var local = new PlaybookStep("open", Gym, true);
        var pick = PlannerIntent.Choose(brain, local, brainReady: true);

        Assert.Equal("run", pick.Step.Kind);
        Assert.Equal("sleep", pick.Step.Detail);
        Assert.Equal("brain", pick.Source);
        Assert.True(pick.Thin);
        Assert.Equal("open", local.Kind);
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

    private static AuditWorld ClearWorld()
    {
        return new AuditWorld(
            Array.Empty<DeliveryStop>(),
            Array.Empty<WarehouseHold>(),
            Array.Empty<GoodsNeed>(),
            Array.Empty<DailyUnits>(),
            Array.Empty<GarageSlot>(),
            Array.Empty<string>(),
            Array.Empty<WarehouseLevel>(),
            pricingPlan: true,
            Array.Empty<HqSeat>(),
            Array.Empty<HiredHand>(),
            Array.Empty<string>(),
            Array.Empty<string>());
    }

    private static AuditGuard LiveGuard()
    {
        return new AuditGuard(true, false, 1000m, 10m, 1, LoadLog.PinnedBuild);
    }

    private static CheckpointWorld ReadyGymWorld()
    {
        return new CheckpointWorld(
            gym1Ready: true,
            gym1ReadyOpenDays: 2,
            gymCount: 1,
            allGymsReady: false,
            bareLots: 0,
            hqStaffed: false,
            lawFirmReady: false,
            warehouseReady: false,
            importerBound: false,
            retailFlagshipReady: false,
            factoriesRunning: false,
            goldInsurance: false,
            warChestReady: false,
            rivalsDefeated: 0,
            midtownStores: 0,
            currentSaveGameName: "Friday Night",
            characterId: "char-a",
            runStartDay: 1,
            cash: 20_000m,
            existingCheckpoints: Array.Empty<string>());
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
