using System.Reflection;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class TimeAdvancePausedTests
{
    private const string GameManaged =
        @"C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed";

    private static readonly Type ClockType;
    private static readonly FieldInfo PlayerSpeedField;
    private static readonly FieldInfo CurrentSpeedField;
    private static readonly Type SpeedType;
    private static readonly Type TimeSpeedType;

    static TimeAdvancePausedTests()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveGameAssembly;
        LoadGame("UnityEngine.CoreModule.dll");
        LoadGame("UnityEngine.UIModule.dll");
        LoadGame("BigAmbitions.dll");

        ClockType = LoadGame("BigAmbitions.dll").GetType("GameSpeedController")
            ?? throw new InvalidOperationException("GameSpeedController");
        PlayerSpeedField = ClockType.GetField("playerGameSpeed")
            ?? throw new InvalidOperationException("GameSpeedController.playerGameSpeed");
        CurrentSpeedField = ClockType.GetField("currentGameSpeed", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("GameSpeedController.currentGameSpeed");
        SpeedType = PlayerSpeedField.FieldType;
        TimeSpeedType = SpeedType.GetField("speed")!.FieldType;
    }

    [Fact]
    public void Paused_returns_false_when_playerGameSpeed_is_null()
    {
        // Clock found, playerGameSpeed still null (Awake window). Must not throw or Seen.
        var clock = NewClock();
        PlayerSpeedField.SetValue(clock, null);
        CurrentSpeedField.SetValue(clock, NewSpeed(paused: true));

        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            BindClock(clock);
            var paused = TimeAdvanceBridge.Paused();
            var log = ReadLog(dir.Path);

            Assert.False(paused);
            Assert.DoesNotContain("crash.caught ", log);
            Assert.DoesNotContain("where=TimeAdvanceBridge.Paused.1", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Paused_returns_false_when_playerGameSpeed_is_null_and_clock_is_running()
    {
        // Missing unit: currentGameSpeed is live and unpaused, playerGameSpeed still null.
        // now.paused would NRE if the player-speed guard is missing.
        var clock = NewClock();
        PlayerSpeedField.SetValue(clock, null);
        CurrentSpeedField.SetValue(clock, NewSpeed(paused: false));

        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            BindClock(clock);
            var paused = TimeAdvanceBridge.Paused();
            var log = ReadLog(dir.Path);

            Assert.False(paused);
            Assert.DoesNotContain("crash.caught ", log);
            Assert.DoesNotContain("where=TimeAdvanceBridge.Paused.1", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Paused_returns_false_when_currentGameSpeed_is_null()
    {
        // Missing unit: Start set playerGameSpeed, Init has not assigned currentGameSpeed.
        // clock.Paused dereferences currentGameSpeed.
        var clock = NewClock();
        PlayerSpeedField.SetValue(clock, NewSpeed(paused: true));
        CurrentSpeedField.SetValue(clock, null);

        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            BindClock(clock);
            var paused = TimeAdvanceBridge.Paused();
            var log = ReadLog(dir.Path);

            Assert.False(paused);
            Assert.DoesNotContain("crash.caught ", log);
            Assert.DoesNotContain("where=TimeAdvanceBridge.Paused.1", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Paused_returns_false_when_clock_is_null()
    {
        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            BindClock(null);
            var paused = TimeAdvanceBridge.Paused();
            var log = ReadLog(dir.Path);

            Assert.False(paused);
            Assert.DoesNotContain("crash.caught ", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Paused_reports_pause_when_both_speeds_are_set()
    {
        // Winner: a live clock still reports pause. Always-false would hide a real pause.
        var pausedClock = NewClock();
        PlayerSpeedField.SetValue(pausedClock, NewSpeed(paused: true));
        CurrentSpeedField.SetValue(pausedClock, NewSpeed(paused: true));

        var runningClock = NewClock();
        PlayerSpeedField.SetValue(runningClock, NewSpeed(paused: false));
        CurrentSpeedField.SetValue(runningClock, NewSpeed(paused: false));

        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            BindClock(pausedClock);
            var paused = TimeAdvanceBridge.Paused();
            var pausedLog = ReadLog(dir.Path);
            Assert.True(paused, pausedLog);

            BindClock(runningClock);
            Assert.False(TimeAdvanceBridge.Paused(), ReadLog(dir.Path));

            var playerPaused = NewClock();
            PlayerSpeedField.SetValue(playerPaused, NewSpeed(paused: true));
            CurrentSpeedField.SetValue(playerPaused, NewSpeed(paused: false));
            BindClock(playerPaused);
            // Winner: playerGameSpeed.paused still reports pause when currentGameSpeed is running.
            Assert.True(TimeAdvanceBridge.Paused(), ReadLog(dir.Path));
            Assert.DoesNotContain("crash.caught ", ReadLog(dir.Path));
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Fast_reads_FastForward_and_NoteIdle_writes_slow_on_Normal()
    {
        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            var crawl = NewClock();
            PlayerSpeedField.SetValue(crawl, NewSpeed(paused: false));
            CurrentSpeedField.SetValue(crawl, NewSpeed(paused: false));
            BindClock(crawl);
            Assert.False(TimeAdvanceBridge.Fast());
            var slow = TimeAdvanceBridge.NoteIdle(dir.Path, 4, running: false);
            Assert.Equal("time.idle version=" + LoadLog.Version + " day=4 reason=slow", slow);

            var fast = NewClock();
            PlayerSpeedField.SetValue(fast, NewSpeed(paused: false, fast: true));
            CurrentSpeedField.SetValue(fast, NewSpeed(paused: false, fast: true));
            BindClock(fast);
            Assert.True(TimeAdvanceBridge.Fast());
            Assert.Equal(
                "time.idle version=" + LoadLog.Version + " day=4 reason=notrunning",
                TimeAdvanceBridge.NoteIdle(dir.Path, 4, running: false));
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Chain_sync_stopped_normal_clock_writes_time_idle_slow()
    {
        // Chain: TryTime Sync → machine stopped → Fast false → time.idle reason=slow
        using var dir = new TempLog();
        BindCrash(dir.Path);
        try
        {
            var crawl = NewClock();
            PlayerSpeedField.SetValue(crawl, NewSpeed(paused: false));
            CurrentSpeedField.SetValue(crawl, NewSpeed(paused: false));
            BindClock(crawl);
            Assert.False(TimeAdvanceBridge.Paused());
            Assert.False(TimeAdvanceBridge.Fast());
            var line = TimeAdvanceBridge.NoteIdle(dir.Path, 5, running: false);
            Assert.Equal("time.idle version=" + LoadLog.Version + " day=5 reason=slow", line);
            Assert.Contains("reason=slow", ReadLog(dir.Path));
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Chain_intro_load_Paused_no_crash_caught()
    {
        // Chain: intro load → Paused → no crash.caught
        CrashTrace.Reset();
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        CrashTrace.Arm(dir.Path);
        CrashTrace.Pulse(1);
        CrashTrace.Begin();
        CrashTrace.Note("TryIntro", "day=1");
        CrashTrace.Note("TryTime", "day=1");

        var clock = NewClock();
        PlayerSpeedField.SetValue(clock, NewSpeed(paused: true));
        CurrentSpeedField.SetValue(clock, null);

        try
        {
            BindClock(clock);
            var paused = TimeAdvanceBridge.Paused();
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

            Assert.Contains(loaded, log);
            Assert.False(paused);
            Assert.DoesNotContain("crash.caught ", log);
            Assert.DoesNotContain("where=TimeAdvanceBridge.Paused.1", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    [Fact]
    public void Chain_intro_Paused_false_SkipWanted_allows_skip()
    {
        // Missing chain: intro load → Paused false → SkipWanted → skip allowed
        CrashTrace.Reset();
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        CrashTrace.Arm(dir.Path);
        CrashTrace.Pulse(1);
        CrashTrace.Begin();
        CrashTrace.Note("TryIntro", "day=1");
        CrashTrace.Note("TryTime", "day=1");

        var clock = NewClock();
        PlayerSpeedField.SetValue(clock, null);
        CurrentSpeedField.SetValue(clock, null);

        try
        {
            BindClock(clock);
            var paused = TimeAdvanceBridge.Paused();
            var ready = TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1);
            var wanted = TimeAdvance.SkipWanted(paused, ready);
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

            Assert.False(paused);
            Assert.True(ready);
            Assert.True(wanted);
            Assert.DoesNotContain("crash.caught ", log);
            Assert.DoesNotContain("where=TimeAdvanceBridge.Paused.1", log);
        }
        finally
        {
            ClearClock();
            CrashTrace.Reset();
        }
    }

    private static Assembly? ResolveGameAssembly(object? sender, ResolveEventArgs args)
    {
        _ = sender;
        var name = new AssemblyName(args.Name).Name;
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var path = Path.Combine(GameManaged, name + ".dll");
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }

    private static Assembly LoadGame(string fileName)
    {
        return Assembly.LoadFrom(Path.Combine(GameManaged, fileName));
    }

    private static object NewClock()
    {
        return Activator.CreateInstance(ClockType)
            ?? throw new InvalidOperationException("GameSpeedController");
    }

    private static object NewSpeed(bool paused, bool fast = false)
    {
        var speed = Enum.Parse(TimeSpeedType, fast ? "FastForward" : "Normal");
        return Activator.CreateInstance(SpeedType, paused, speed, true)
            ?? throw new InvalidOperationException("GameSpeed");
    }

    private static void BindClock(object? clock)
    {
        typeof(TimeAdvanceBridge).GetMethod(
                "BindClockForTests",
                BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, new[] { clock });
    }

    private static void ClearClock()
    {
        typeof(TimeAdvanceBridge).GetMethod(
                "ClearClockForTests",
                BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, null);
    }

    private static void BindCrash(string localAppData)
    {
        CrashTrace.Reset();
        LoadLog.StartSession(localAppData);
        CrashTrace.Arm(localAppData);
        CrashTrace.Pulse(1);
        CrashTrace.Begin();
    }

    private static string ReadLog(string localAppData)
    {
        var path = LoadLog.CeoLogPath(localAppData);
        return File.Exists(path) ? LoadLog.ReadAllText(path) : "";
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ceo-paused-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (Exception)
            {
            }
        }
    }
}
