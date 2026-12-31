using System.Diagnostics;
using System.Reflection;
using ChaoticCEO;
using ChaoticCEO.Core;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class PackagingTests
{
    [Fact]
    public void Packaging_root_dll_is_ChaoticCEO_Link()
    {
        Assert.Equal("ChaoticCEO.Link.dll", Packaging.RootDll);
        Assert.Equal(
            Path.Combine(@"D:\ModsLocal", "ChaoticCEO", "ChaoticCEO.Link.dll"),
            LoadLog.InstallDll(@"D:\ModsLocal"));
    }

    [Fact]
    public void Packaging_core_lives_in_Dependencies()
    {
        Assert.Equal("ChaoticCEO.Core.dll", Packaging.CoreDll);
        Assert.Equal(
            Path.Combine(@"D:\ModsLocal", "ChaoticCEO", "Dependencies", "ChaoticCEO.Core.dll"),
            Packaging.CorePath(@"D:\ModsLocal"));
    }

    [Fact]
    public void Packaging_brain_lives_in_Brain_outside_root_and_Dependencies()
    {
        Assert.Equal("ChaoticCEO.Brain.exe", Packaging.BrainExe);
        Assert.Equal(
            Path.Combine(@"D:\ModsLocal", "ChaoticCEO", "Brain", "ChaoticCEO.Brain.exe"),
            Packaging.BrainPath(@"D:\ModsLocal"));
        Assert.DoesNotContain("Dependencies", Packaging.BrainPath(@"D:\ModsLocal"));
    }

    [Fact]
    public void Packaging_ports_stay_on_loopback_8340_to_8349()
    {
        Assert.Equal("127.0.0.1", Packaging.Loopback);
        Assert.Equal(8340, Packaging.PortMin);
        Assert.Equal(8349, Packaging.PortMax);
        Assert.True(Packaging.PortAllowed(8340));
        Assert.True(Packaging.PortAllowed(8349));
        Assert.False(Packaging.PortAllowed(8322));
        Assert.False(Packaging.PortAllowed(8350));
    }

    [Fact]
    public void Packaging_unload_budget_is_1000_ms()
    {
        Assert.Equal(1000, Packaging.UnloadBudgetMs);
    }

    [Fact]
    public void Packaging_core_token_is_core_ok()
    {
        Assert.Equal("core-ok", CoreStamp.Token);
        Assert.Equal(CoreStamp.Token, Packaging.CoreToken());
    }

    [Fact]
    public void Install_root_holds_exactly_one_dll_named_Link()
    {
        var root = InstalledModRoot();
        var dlls = Directory.GetFiles(root, "*.dll", SearchOption.TopDirectoryOnly);

        Assert.Single(dlls);
        Assert.Equal("ChaoticCEO.Link.dll", Path.GetFileName(dlls[0]));
        Assert.False(File.Exists(Path.Combine(root, "ChaoticCEO.dll")));
        Assert.False(File.Exists(Path.Combine(root, "ChaoticCEO.Core.dll")));
        Assert.False(File.Exists(Path.Combine(root, "ChaoticCEO.Brain.exe")));
    }

    [Fact]
    public void Install_copies_the_built_Link_dll()
    {
        var installed = LoadLog.InstallDll(ModsLocalRoot());

        Assert.Equal(
            File.ReadAllBytes(typeof(LoadLog).Assembly.Location),
            File.ReadAllBytes(installed));
        Assert.Equal("ChaoticCEO.Link", typeof(LoadLog).Assembly.GetName().Name);
    }

    [Fact]
    public void Install_places_Core_in_Dependencies()
    {
        var core = Packaging.CorePath(ModsLocalRoot());

        Assert.True(File.Exists(core), core);
        Assert.Equal("core-ok", CoreStamp.Token);
        var loaded = Assembly.LoadFrom(core);
        Assert.Equal("ChaoticCEO.Core", loaded.GetName().Name);
    }

    [Fact]
    public void Install_places_framework_dependent_Brain_exe()
    {
        var brain = Packaging.BrainPath(ModsLocalRoot());
        var config = Path.Combine(Path.GetDirectoryName(brain)!, "ChaoticCEO.Brain.runtimeconfig.json");

        Assert.True(File.Exists(brain), brain);
        Assert.True(File.Exists(config), config);
        Assert.True(Packaging.IsFrameworkDependent(brain));
        Assert.True(new FileInfo(brain).Length < 20_000_000);
        Assert.Contains("net8.0", File.ReadAllText(config));
        Assert.DoesNotContain("includedFrameworks", File.ReadAllText(config));
    }

    [Fact]
    public void Brain_health_body_is_brain_ok()
    {
        Assert.Equal("brain-ok", Packaging.HealthBody);
    }

    [Fact]
    public void Shadow_Brain_answers_health_on_loopback()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var before = SnapshotAppDataExceptCeoLog(dir.Path);

        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            Assert.True(session.JobAssigned);
            Assert.True(Packaging.PortAllowed(session.Port));
            Assert.Equal(Packaging.HealthBody, session.Health);
            Assert.Equal(before, SnapshotAppDataExceptCeoLog(dir.Path));
            Assert.False(Directory.Exists(Path.Combine(dir.Path, "ChaoticCEO", "Brain")));
            Assert.False(File.Exists(Path.Combine(dir.Path, "brain-ok")));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Shadow_Brain_stop_finishes_inside_the_unload_budget()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        var watch = Stopwatch.StartNew();

        var stopped = BrainHost.Stop(session);
        watch.Stop();

        Assert.True(stopped.Exited);
        Assert.True(watch.ElapsedMilliseconds <= Packaging.UnloadBudgetMs);
        Assert.True(stopped.ElapsedMs <= Packaging.UnloadBudgetMs);
    }

    [Fact]
    public void Job_object_kill_on_close_ends_the_Brain_child()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        var pid = session.Pid;

        Assert.True(session.JobAssigned);
        Assert.False(Process.GetProcessById(pid).HasExited);

        BrainHost.CloseJob(session);

        Assert.True(WaitExited(pid, Packaging.UnloadBudgetMs));
        BrainHost.Stop(session);
    }

    [Fact]
    public void Dll_pin_loaded_packaged_locks_the_split_layout()
    {
        // Chain: dll → pin → loaded → packaged
        var pin = PinBuild();
        using var dir = new TempLog();
        var loaded = LoadLog.RecordPinned(dir.Path);
        var root = InstalledModRoot();
        var dlls = Directory.GetFiles(root, "*.dll", SearchOption.TopDirectoryOnly);
        var recorded = LoadLog.ReadAllText(Path.Combine(dir.Path, "ChaoticCEO", "ceo.log"));

        Assert.Equal(LoadLog.PinnedBuild, pin);
        Assert.Equal(LoadLog.Line(pin), loaded);
        Assert.Contains("build=" + pin, recorded);
        Assert.Single(dlls);
        Assert.Equal(Packaging.RootDll, Path.GetFileName(dlls[0]));
        Assert.True(File.Exists(Packaging.CorePath(ModsLocalRoot())));
        Assert.True(File.Exists(Packaging.BrainPath(ModsLocalRoot())));
        Assert.Equal("core-ok", Packaging.CoreToken());
        Assert.Equal(loaded, recorded.TrimEnd('\r', '\n'));
    }

    [Fact]
    public void Dll_pin_loaded_packaged_shadow_health_then_unload()
    {
        // Chain: dll → pin → loaded → packaged → shadow → unload
        var pin = PinBuild();
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string health;
        try
        {
            health = BrainHost.ReadHealth(session);
        }
        finally
        {
            var stopped = BrainHost.Stop(session);
            Assert.True(stopped.Exited);
            Assert.True(stopped.ElapsedMs <= Packaging.UnloadBudgetMs);
        }

        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        Assert.Equal(LoadLog.PinnedBuild, pin);
        Assert.Equal(LoadLog.Line(pin), loaded);
        Assert.StartsWith(loaded, log);
        Assert.Equal(Packaging.HealthBody, health);
        Assert.Contains("brain.started ", log);
        Assert.Contains(" port=" + session.Port, log);
        Assert.Contains("brain.health ", log);
        Assert.Contains("brain.stopped ", log);
        Assert.DoesNotContain("8322", log);
    }

    [Fact]
    public void Leftover_ChaoticCEO_dll_is_not_beside_Link()
    {
        var root = InstalledModRoot();

        Assert.False(File.Exists(Path.Combine(root, "ChaoticCEO.dll")));
        Assert.True(File.Exists(Path.Combine(root, Packaging.RootDll)));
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

    private static string InstalledModRoot()
    {
        return Path.Combine(ModsLocalRoot(), LoadLog.ModId);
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

    private static bool WaitExited(int pid, int budgetMs)
    {
        var until = DateTime.UtcNow.AddMilliseconds(budgetMs);
        while (DateTime.UtcNow < until)
        {
            try
            {
                if (Process.GetProcessById(pid).HasExited)
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return false;
    }

    private static string PinBuild()
    {
        var repo = RepoRoot();
        var start = new ProcessStartInfo("python")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(
            "from pathlib import Path; import sys; sys.path.insert(0, str(Path(sys.argv[1]) / 'script')); "
            + "import game_build; print(game_build.read_build((Path(sys.argv[1]) / 'doc' / 'requirements' / 'game-build.md').read_text(encoding='utf-8')))");
        start.ArgumentList.Add(repo);
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("python did not start");
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(stderr);
        }

        return stdout.Trim();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("repo root not found");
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
            Directory.Delete(Path, recursive: true);
        }
    }
}
