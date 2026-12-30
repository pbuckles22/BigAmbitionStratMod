using ChaoticCEO;

namespace ChaoticCEO.Tests;

[CollectionDefinition(nameof(TickCostState), DisableParallelization = true)]
public sealed class TickCostState
{
}

[Collection(nameof(TickCostState))]
public class TickCostTests
{
    [Fact]
    public void SceneCache_holds_a_populated_find_across_many_business_pulses()
    {
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: "", scene: scene));
        Assert.True(SceneCache.HoldFind(populated: true, cachedScene: scene, scene: scene));
        Assert.False(SceneCache.ShouldScan(populated: true, cachedScene: scene, scene: scene));
        Assert.True(SceneCache.HoldFind(
            populated: true,
            cachedScene: scene,
            scene: SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true)));
    }

    [Fact]
    public void SceneCache_empty_find_does_not_hold()
    {
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        Assert.False(SceneCache.HoldFind(populated: false, cachedScene: scene, scene: scene));
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: scene, scene: scene));
    }

    [Fact]
    public void SceneCache_scene_change_drops_the_hold()
    {
        var inside = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        var other = SceneCache.SceneKey("ba:street_thirdstreet", 41, inside: true);
        var outside = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: false);
        Assert.False(SceneCache.HoldFind(populated: true, cachedScene: inside, scene: other));
        Assert.True(SceneCache.ShouldScan(populated: true, cachedScene: inside, scene: other));
        Assert.False(SceneCache.HoldFind(populated: true, cachedScene: inside, scene: outside));
        Assert.False(SceneCache.NeedSceneFind(playerInside: false));
    }

    [Fact]
    public void SceneCache_blank_scene_does_not_hold()
    {
        Assert.False(SceneCache.HoldFind(populated: true, cachedScene: "", scene: ""));
        Assert.True(SceneCache.ShouldScan(populated: true, cachedScene: "", scene: "ba:street_fifthavenue 57 in"));
    }

    [Fact]
    public void DailyCost_RecordRoll_keeps_midnight_line_order()
    {
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        var lines = RollBlock(68);
        DailyCost.RecordRoll(dir.Path, lines);
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var truck = body.IndexOf(lines[1], StringComparison.Ordinal);
        var payback = body.IndexOf(lines[2], StringComparison.Ordinal);
        var building = body.IndexOf(lines[3], StringComparison.Ordinal);

        Assert.True(truck >= 0);
        Assert.True(payback > truck);
        Assert.True(building > payback);
    }

    [Fact]
    public void TickGate_day_zero_skips_cover()
    {
        Assert.False(TickGate.CoverDue(day: 0, coveredDay: 0));
        Assert.Equal(0, Morning.CoverDay(null, autopilotOn: true, day: 0, coveredDay: 0));
    }

    [Fact]
    public void SceneCache_forget_clears_the_hold()
    {
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        SceneCache.Remember(scene, populated: true);
        Assert.True(SceneCache.HoldFind(populated: true, cachedScene: SceneCache.HeldScene, scene: scene));
        SceneCache.Forget();
        Assert.Equal("", SceneCache.HeldScene);
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: SceneCache.HeldScene, scene: scene));
    }

    [Fact]
    public void IntroDismiss_Already_walks_the_log_once_per_boot()
    {
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        for (var i = 0; i < 40; i++)
        {
            LoadLog.Append(LoadLog.CeoLogPath(dir.Path), "spend.move version=" + LoadLog.Version + " day=1 n=" + i);
        }

        TickWork.Reset();
        Assert.False(IntroDismiss.Already(dir.Path, "started"));
        Assert.Equal(1, TickWork.LogWalks);

        LoadLog.Append(LoadLog.CeoLogPath(dir.Path), "time.advanced version=" + LoadLog.Version + " day=1");
        for (var i = 0; i < 20; i++)
        {
            Assert.False(IntroDismiss.Already(dir.Path, "started"));
            Assert.False(IntroDismiss.Already(dir.Path, "continued"));
        }

        Assert.Equal(1, TickWork.LogWalks);
    }

    [Fact]
    public void IntroDismiss_Already_still_ignores_prior_boot_after_the_cache()
    {
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        IntroDismiss.Record(dir.Path, 1, "continued", "Intro.IntroToGameTransition.Continue");
        Assert.True(IntroDismiss.Already(dir.Path, "continued"));

        LoadLog.StartSession(dir.Path);
        TickWork.Reset();
        Assert.False(IntroDismiss.Already(dir.Path, "continued"));
        Assert.Equal(1, TickWork.LogWalks);
        var again = IntroDismiss.Record(
            dir.Path,
            1,
            "continued",
            "Intro.IntroToGameTransition.Continue");
        Assert.StartsWith("intro.continued ", again);
        Assert.True(IntroDismiss.Already(dir.Path, "continued"));
    }

    [Fact]
    public void DailyCost_RecordRoll_writes_the_midnight_block_in_one_append()
    {
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        HistoryWork.Reset();
        var lines = RollBlock(68);
        var written = DailyCost.RecordRoll(dir.Path, lines);
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

        Assert.Equal(lines, written);
        Assert.Equal(1, HistoryWork.LogAppends);
        foreach (var line in lines)
        {
            Assert.Contains(line, body);
        }
    }

    [Fact]
    public void DailyCost_RecordRoll_keeps_an_empty_block_silent()
    {
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        HistoryWork.Reset();

        var written = DailyCost.RecordRoll(dir.Path, Array.Empty<string>());

        Assert.Empty(written);
        Assert.Equal(0, HistoryWork.LogAppends);
        Assert.DoesNotContain("cost.read ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path)));
    }

    [Fact]
    public void TickGate_same_day_skips_cover_and_roll()
    {
        var watch = new DayWatch();
        Assert.False(watch.Due(68));
        Assert.False(TickGate.RollDue(watch, 68));
        Assert.Equal(0, Morning.CoverDay(null, autopilotOn: true, day: 68, coveredDay: 68));
        Assert.False(TickGate.CoverDue(day: 68, coveredDay: 68));
        Assert.True(TickGate.CoverDue(day: 69, coveredDay: 68));
        Assert.True(watch.Due(69));
        Assert.True(TickGate.RollDue(watch, 69));
    }

    [Fact]
    public void IntroScan_load_settles_once_the_city_is_ready()
    {
        Assert.True(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: true,
            greyPresent: false));
        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.False(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: false,
            greyPresent: false));
    }

    [Fact]
    public void ClockOnly_Enabled_reads_the_cfg_once_until_the_file_changes()
    {
        using var dir = new TempTick();
        var cfg = ClockOnly.Path(dir.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
        File.WriteAllText(cfg, "clock=only\n");
        TickWork.Reset();

        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.Equal(1, TickWork.CfgReads);

        File.WriteAllText(cfg, "# off\n");
        Assert.False(ClockOnly.Enabled(dir.Path));
        Assert.Equal(2, TickWork.CfgReads);
    }

    [Fact]
    public void Chain_business_tick_cached_reads_batched_writes_shorter_tick()
    {
        // Chain: business tick → cached reads → batched writes → shorter tick
        // Winner: a populated same-scene hold, ahead of the old 6 s TTL rescan.
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        Assert.True(SceneCache.NeedSceneFind(playerInside: true));
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: "", scene: scene));
        SceneCache.Remember(scene, populated: true);
        Assert.True(SceneCache.HoldFind(populated: true, cachedScene: SceneCache.HeldScene, scene: scene));
        Assert.False(SceneCache.ShouldScan(
            populated: true,
            cachedScene: SceneCache.HeldScene,
            scene: scene));

        TickWork.Reset();
        Assert.False(IntroDismiss.Already(dir.Path, "started"));
        LoadLog.Append(LoadLog.CeoLogPath(dir.Path), "layout.loaded version=" + LoadLog.Version + " day=68");
        Assert.False(IntroDismiss.Already(dir.Path, "started"));
        Assert.Equal(1, TickWork.LogWalks);

        HistoryWork.Reset();
        var lines = RollBlock(68);
        DailyCost.RecordRoll(dir.Path, lines);
        var watch = new DayWatch();
        Assert.False(TickGate.RollDue(watch, 68));
        Assert.False(TickGate.CoverDue(day: 68, coveredDay: 68));
        var body = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));

        Assert.Equal(1, HistoryWork.LogAppends);
        foreach (var line in lines)
        {
            Assert.Contains(line, body);
        }

        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.False(SceneCache.NeedFind(hasLiveRef: true));
    }

    [Fact]
    public void Chain_layout_load_forgets_the_hold_then_rescans_until_populated()
    {
        // Chain: business tick → layout load → empty rescan → populated hold
        // Winner: an empty find after a stamp stays live, ahead of a stale populated hold.
        var scene = SceneCache.SceneKey("ba:street_fifthavenue", 57, inside: true);
        SceneCache.Remember(scene, populated: true);
        Assert.True(SceneCache.HoldFind(populated: true, cachedScene: SceneCache.HeldScene, scene: scene));

        SceneCache.Forget();
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: SceneCache.HeldScene, scene: scene));
        SceneCache.Remember(scene, populated: false);
        Assert.False(SceneCache.HoldFind(populated: false, cachedScene: SceneCache.HeldScene, scene: scene));
        Assert.True(SceneCache.ShouldScan(populated: false, cachedScene: SceneCache.HeldScene, scene: scene));

        SceneCache.Remember(scene, populated: true);
        Assert.True(SceneCache.HoldFind(populated: true, cachedScene: SceneCache.HeldScene, scene: scene));
        Assert.False(SceneCache.NeedSceneFind(playerInside: false));
    }

    [Fact]
    public void Chain_continue_load_intro_already_then_settle_skips_the_find()
    {
        // Chain: continue load → intro Already cache → city ready → SkipFind
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        TickWork.Reset();
        Assert.False(IntroDismiss.Already(dir.Path, "started"));
        Assert.False(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: false,
            greyPresent: false));
        Assert.True(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: IntroDismiss.Already(dir.Path, "started"),
            cityReady: true,
            greyPresent: false));
        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.Equal(1, TickWork.LogWalks);
    }

    [Fact]
    public void Chain_prior_boot_forget_then_continue_load_already_cache()
    {
        // Chain: prior boot intro line → new session forget → continue load Already cache → SkipFind
        using var dir = new TempTick();
        LoadLog.StartSession(dir.Path);
        IntroDismiss.Record(dir.Path, 1, "continued", "Intro.IntroToGameTransition.Continue");
        Assert.True(IntroDismiss.Already(dir.Path, "continued"));

        LoadLog.StartSession(dir.Path);
        TickWork.Reset();
        Assert.False(IntroDismiss.Already(dir.Path, "continued"));
        Assert.False(IntroDismiss.Already(dir.Path, "started"));
        Assert.True(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: true,
            greyPresent: false));
        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.Equal(1, TickWork.LogWalks);
    }

    private static string[] RollBlock(int day)
    {
        return new[]
        {
            "cost.read version=" + LoadLog.Version + " day=" + day + " cash=1000 daily=20 reserve=7",
            "truck.load version=" + LoadLog.Version + " day=" + day + " cargo=0",
            "payback.best version=" + LoadLog.Version + " day=" + day + " rate=0",
            "building.signal version=" + LoadLog.Version + " day=" + day + " owned=11",
        };
    }

    private sealed class TempTick : IDisposable
    {
        public TempTick()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-tick").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
