using ChaoticCEO;
using Xunit;

public class PerfProbeTests
{
    [Fact]
    public void PerfProbe_line_is_slim_day_roll_summary()
    {
        // Harvest 18.2b.4d hitch audit: one compact line, not per-tick spam.
        Assert.Equal(
            "perf.summary day=2 skipActive=12.5 skipHeld=3.25 toggles=1 hitches=4 top=IntroLive topMaxMs=18.5",
            PerfProbe.Line(2, 12.5f, 3.25f, 1, 4, "IntroLive", 18.5f));
    }

    [Fact]
    public void PerfProbe_flush_resets_and_names_top_phase()
    {
        PerfProbe.Reset();
        using (PerfProbe.Measure(TimingPhase.IntroLive))
        {
            Busy(2);
        }

        using (PerfProbe.Measure(TimingPhase.FastTick))
        {
            Busy(0);
        }

        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 1.5f);
        PerfProbe.NoteSkip(skipActive: false, unscaledDeltaSec: 0.5f);
        PerfProbe.NoteHitch(30f);
        var line = PerfProbe.FlushDaySummary(2);
        Assert.StartsWith("perf.summary day=2 ", line);
        Assert.Contains("top=IntroLive", line);
        Assert.Contains("toggles=1", line);
        Assert.Contains("hitches=1", line);
        Assert.Contains("skipActive=", line);
        Assert.Contains("skipHeld=", line);
        var again = PerfProbe.FlushDaySummary(3);
        Assert.Equal(
            "perf.summary day=3 skipActive=0 skipHeld=0 toggles=0 hitches=0 top=FastTick topMaxMs=0",
            again);
    }

    [Fact]
    public void IntroScan_settles_after_started_and_customizer_gone()
    {
        // Hitch #1: stop FindObjectOfType once intro has started and the panel is gone.
        Assert.False(IntroScan.SkipFind(settled: false));
        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: true));
        Assert.False(IntroScan.ShouldSettle(customizerPresent: true, startedAlready: true));
        Assert.False(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: false));
    }

    [Fact]
    public void SceneCache_skips_find_while_live_ref_is_fresh()
    {
        Assert.True(SceneCache.NeedFind(hasLiveRef: false));
        Assert.False(SceneCache.NeedFind(hasLiveRef: true));
        Assert.True(SceneCache.Fresh(now: 3.5f, cachedAt: 1.0f, ttlSec: 3.0f));
        Assert.False(SceneCache.Fresh(now: 4.1f, cachedAt: 1.0f, ttlSec: 3.0f));
        Assert.False(SceneCache.Fresh(now: 1.0f, cachedAt: 0f, ttlSec: 3.0f));
        Assert.Equal(3.0f, SceneCache.DefaultTtlSec);
    }

    [Fact]
    public void Chain_skipping_leave_skip_alone_intro_scan_perf_summary()
    {
        // Chain: skipping → LeaveSkipAlone → IntroScan settle → PerfSummary flush
        var skipping = true;
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: false));
        Assert.Equal(3.0f, TimeAdvance.BusinessInterval);
        Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: true));
        Assert.True(IntroScan.SkipFind(settled: true));
        Assert.False(SceneCache.NeedFind(hasLiveRef: true));
        PerfProbe.Reset();
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 2f);
        var line = PerfProbe.FlushDaySummary(2);
        Assert.StartsWith("perf.summary day=2 ", line);
        Assert.Contains("skipActive=2", line);
        Assert.Contains("hitches=0", line);
    }

    private static void Busy(int spins)
    {
        var x = 0;
        for (var i = 0; i < spins * 1000; i++)
        {
            x += i;
        }

        _ = x;
    }
}
