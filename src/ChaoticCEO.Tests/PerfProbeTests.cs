using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using ChaoticCEO;
using Xunit;

// Every DayRoll.Apply writes the shared PerfProbe totals, so these run alone.
[CollectionDefinition(nameof(PerfProbeState), DisableParallelization = true)]
public sealed class PerfProbeState
{
}

[Collection(nameof(PerfProbeState))]
public class PerfProbeTests
{
    private const string ZeroPhases =
        "fastMs=0 fastN=0 bizMs=0 bizN=0 rollMs=0 rollN=0 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=0 scanN=0";

    private const string ZeroAttrib =
        "modMs=0 buildings=0 topCall= topCallMs=0 call2= call2Ms=0 call3= call3Ms=0";

    [Fact]
    public void PerfProbe_line_is_slim_day_roll_summary()
    {
        // Harvest 18.2b.4d hitch audit: one compact line, not per-tick spam.
        Assert.Equal(
            "perf.summary day=2 skipActive=12.5 skipHeld=3.25 toggles=1 hitches=4 top=IntroLive topMaxMs=18.5 "
                + ZeroPhases,
            PerfProbe.Line(2, 12.5f, 3.25f, 1, 4, "IntroLive", 18.5f, ZeroPhases));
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
            "perf.summary day=3 skipActive=0 skipHeld=0 toggles=0 hitches=0 top=FastTick topMaxMs=0 "
                + ZeroPhases + " " + ZeroAttrib,
            again);
    }

    [Fact]
    public void PerfProbe_flush_sums_each_phase_and_keeps_the_worst_call()
    {
        PerfProbe.Reset();
        var oneSec = Stopwatch.Frequency;
        PerfProbe.Add(TimingPhase.BizTick, oneSec);
        PerfProbe.Add(TimingPhase.BizTick, oneSec / 2);
        PerfProbe.Add(TimingPhase.FastTick, oneSec / 10);
        PerfProbe.Add(TimingPhase.DayRoll, oneSec / 5);
        PerfProbe.Add(TimingPhase.SceneScan, oneSec / 4);
        var line = PerfProbe.FlushDaySummary(49);
        Assert.Contains("top=BizTick", line);
        Assert.Contains("topMaxMs=" + Ms(oneSec), line);
        Assert.Contains("bizN=2", line);
        Assert.Contains("bizMs=" + Ms(oneSec + oneSec / 2), line);
        Assert.Contains("fastN=1", line);
        Assert.Contains("fastMs=" + Ms(oneSec / 10), line);
        Assert.Contains("rollN=1", line);
        Assert.Contains("rollMs=" + Ms(oneSec / 5), line);
        Assert.Contains("scanN=1", line);
        Assert.Contains("scanMs=" + Ms(oneSec / 4), line);
        Assert.Contains("panelN=0", line);
        Assert.Contains("introN=0", line);
        var cleared = PerfProbe.FlushDaySummary(50);
        Assert.Contains("bizN=0", cleared);
        Assert.Contains("bizMs=0", cleared);
    }

    [Fact]
    public void PerfProbe_flush_biztick_names_the_slowest_call_on_the_worst_tick()
    {
        PerfProbe.Reset();
        var tick = Stopwatch.Frequency / 1000;
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryOps", tick * 2);
        PerfProbe.AddBizCall("TryHr", tick);
        PerfProbe.EndBizTick();
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryCapacity", tick * 8);
        PerfProbe.AddBizCall("TryLoan", tick);
        PerfProbe.EndBizTick();
        var line = PerfProbe.FlushBizTickLine(20);
        Assert.StartsWith("perf.biztick day=20 ", line);
        Assert.Contains("top=TryCapacity", line);
        Assert.Contains("calls=2", line);
        Assert.DoesNotContain("TryOps", line);
        var cleared = PerfProbe.FlushBizTickLine(21);
        Assert.Equal("", cleared);
    }

    [Fact]
    public void PerfProbe_flush_roll_names_the_slowest_roll_step()
    {
        PerfProbe.Reset();
        var tick = Stopwatch.Frequency / 1000;
        PerfProbe.AddRollStep("Roll.ReadStores", tick * 2);
        PerfProbe.AddRollStep("Roll.StatementDump", tick * 9);
        PerfProbe.AddRollStep("Roll.SupplyNight", tick);
        var line = PerfProbe.FlushRollLine(1130);
        Assert.StartsWith("perf.roll day=1130 ", line);
        Assert.Contains("top=Roll.StatementDump", line);
        Assert.Contains("StatementDumpMs=", line);
        Assert.DoesNotContain("top=Roll.ReadStores", line);
        Assert.Equal("", PerfProbe.FlushRollLine(1131));
    }

    [Fact]
    public void PerfProbe_end_biztick_before_flush_keeps_the_midnight_roll_on_that_day()
    {
        PerfProbe.Reset();
        var tick = Stopwatch.Frequency / 1000;
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("Roll", tick * 8);
        PerfProbe.EndBizTick();
        var line = PerfProbe.FlushBizTickLine(1129);
        Assert.StartsWith("perf.biztick day=1129 ", line);
        Assert.Contains("top=Roll", line);
        Assert.Contains("calls=1", line);
        PerfProbe.EndBizTick();
        Assert.Equal("", PerfProbe.FlushBizTickLine(1130));
    }

    [Fact]
    public void PerfProbe_measure_biz_call_records_the_named_scope()
    {
        PerfProbe.Reset();
        PerfProbe.BeginBizTick();
        using (PerfProbe.MeasureBizCall("TryHr"))
        {
            Thread.Sleep(2);
        }

        PerfProbe.EndBizTick();
        var line = PerfProbe.FlushBizTickLine(4);
        Assert.StartsWith("perf.biztick day=4 ", line);
        Assert.Contains("top=TryHr", line);
        Assert.Contains("calls=1", line);
    }

    [Fact]
    public void IntroScan_continue_city_stops_the_find_without_a_started_line()
    {
        // Continue loads the city with no intro.started line. Title screen stays a scan.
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
        Assert.True(NewGameDismiss.ShouldSettle(alreadyNewGame: false, panelsAbsent: true, cityReady: true));
        Assert.False(NewGameDismiss.ShouldSettle(alreadyNewGame: false, panelsAbsent: true, cityReady: false));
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
        Assert.True(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: true,
            greyPresent: false));
        Assert.False(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: true,
            greyPresent: true));
        Assert.False(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: false,
            greyPresent: false));
    }

    [Fact]
    public void SceneCache_skips_find_while_live_ref_is_fresh()
    {
        Assert.True(SceneCache.NeedFind(hasLiveRef: false));
        Assert.False(SceneCache.NeedFind(hasLiveRef: true));
        Assert.True(SceneCache.Fresh(now: 3.5f, cachedAt: 1.0f, ttlSec: 3.0f));
        Assert.False(SceneCache.Fresh(now: 4.1f, cachedAt: 1.0f, ttlSec: 3.0f));
        Assert.False(SceneCache.Fresh(now: 1.0f, cachedAt: 0f, ttlSec: 3.0f));
        Assert.Equal(6.0f, SceneCache.DefaultTtlSec);
    }

    [Fact]
    public void SceneCache_ttl_outlives_one_business_pulse()
    {
        Assert.True(SceneCache.DefaultTtlSec > TimeAdvance.BusinessInterval);
        Assert.True(SceneCache.Fresh(
            now: 1.0f + TimeAdvance.BusinessInterval,
            cachedAt: 1.0f,
            ttlSec: SceneCache.DefaultTtlSec));
        Assert.True(SceneCache.ReuseFind(
            cachedType: "CleaningStationController",
            wantType: "CleaningStationController",
            now: 4.0f,
            cachedAt: 1.0f,
            ttlSec: SceneCache.DefaultTtlSec));
        Assert.False(SceneCache.ReuseFind(
            cachedType: "CleaningStationController",
            wantType: "ItemController",
            now: 4.0f,
            cachedAt: 1.0f,
            ttlSec: SceneCache.DefaultTtlSec));
    }

    [Fact]
    public void Chain_unready_law_firm_reuses_station_find_on_the_next_pulse()
    {
        // Chain: office fit-out → unready G3 → HasCleaner scan → next BizTick cache hit
        // Winner: TTL longer than BusinessInterval, and a second type does not evict the first.
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.LawFirm));
        Assert.False(StoreStaff.ReadsCashRegister(BusinessTypes.LawFirm));
        Assert.Equal(3.0f, TimeAdvance.BusinessInterval);
        Assert.True(SceneCache.ReuseFind(
            "CleaningStationController",
            "CleaningStationController",
            now: 1.0f + TimeAdvance.BusinessInterval,
            cachedAt: 1.0f,
            ttlSec: SceneCache.DefaultTtlSec));
        Assert.True(SceneCache.KeepFind("CleaningStationController", "ItemController"));
    }

    [Fact]
    public void SceneCache_outside_store_does_not_need_a_station_find()
    {
        Assert.False(SceneCache.NeedSceneFind(playerInside: false));
        Assert.True(SceneCache.NeedSceneFind(playerInside: true));
    }

    [Fact]
    public void Chain_outside_skip_skips_register_find_then_reuses_cashier_line()
    {
        // Chain: CSV hub parse → hub paper-bag stock → flagship register bags > 0.
        Assert.False(SceneCache.NeedSceneFind(playerInside: false));
        Assert.False(Cashier.NeedRegisterFind(playerInside: false));
        Assert.True(Cashier.NeedRegisterFind(playerInside: true));
        Assert.True(SceneCache.NeedFind(hasLiveRef: false));
        Assert.False(SceneCache.NeedFind(hasLiveRef: true));
    }

    [Fact]
    public void StoreFixtures_outside_store_skips_the_scene_fallback()
    {
        Assert.False(StoreFixtures.NeedSceneFallback(playerInside: false, named: false));
        Assert.False(StoreFixtures.NeedSceneFallback(playerInside: false, named: true));
        Assert.True(StoreFixtures.NeedSceneFallback(playerInside: true, named: false));
        Assert.False(StoreFixtures.NeedSceneFallback(playerInside: true, named: true));
    }

    [Fact]
    public void StoreStaff_remote_unready_cleaner_does_not_live_read()
    {
        var reads = 0;
        var probe = StoreStaff.CleanerOnStation(
            shiftStaffed: false,
            playerInside: false,
            () =>
            {
                reads++;
                return true;
            });

        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.False(probe.Staffed);
    }

    [Fact]
    public void StoreStaff_inside_unready_cleaner_still_live_reads()
    {
        var reads = 0;
        var probe = StoreStaff.CleanerOnStation(
            shiftStaffed: false,
            playerInside: true,
            () =>
            {
                reads++;
                return false;
            });

        Assert.Equal(1, reads);
        Assert.True(probe.ReadLive);
        Assert.False(probe.Staffed);
    }

    [Fact]
    public void Chain_gym_cap_office_diploma_law_firm_open_remote_skip_station_find()
    {
        // Chain: gym cap → office diploma → law firm open → unready G3 → remote skip station find
        // Winner while the player is outside: schedule G3. A live station find would hitch the tick.
        Assert.True(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: true, diplomaDone: false));
        Assert.Equal(
            BusinessTypes.LawFirm,
            OfficeLeap.NextType(3, hqFitted: true, diplomaDone: true, lawFirmOwned: false));
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.LawFirm));
        Assert.False(StoreStaff.ReadsCashRegister(BusinessTypes.LawFirm));

        var shifts = StoreStaff.FromShifts(Array.Empty<StaffShift>(), warnedNoEmployee: false);
        Assert.False(shifts.CleanerStaffed);

        var reads = 0;
        var probe = StoreStaff.CleanerOnStation(
            shifts.CleanerStaffed,
            playerInside: false,
            () =>
            {
                reads++;
                return false;
            });
        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.False(probe.Staffed);
        Assert.False(SceneCache.NeedSceneFind(playerInside: false));
        Assert.False(StoreFixtures.NeedSceneFallback(playerInside: false, named: true));
    }

    [Fact]
    public void Chain_remote_staffed_cleaner_shift_stays_on_station_without_a_find()
    {
        // Chain: gym cap → office diploma → law firm open → cleaner shift → remote skip station find
        // Winner: the staffed shift. Outside or inside, the live read stays off.
        Assert.Equal(
            BusinessTypes.LawFirm,
            OfficeLeap.NextType(3, hqFitted: true, diplomaDone: true, lawFirmOwned: false));

        var shifts = StoreStaff.FromShifts(
            new[] { new StaffShift("cleaner-1", "station-1", StaffShift.Cleaner) },
            warnedNoEmployee: false);
        Assert.True(shifts.CleanerStaffed);

        var reads = 0;
        var probe = StoreStaff.CleanerOnStation(
            shifts.CleanerStaffed,
            playerInside: false,
            () =>
            {
                reads++;
                return false;
            });
        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.True(probe.Staffed);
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

    [Fact]
    public void Chain_skipping_through_perf_summary_phase_sums()
    {
        // Chain: skipping → LeaveSkipAlone → IntroScan settle → PerfSummary flush → phase sums
        var skipping = true;
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: false));
        Assert.Equal(3.0f, TimeAdvance.BusinessInterval);
        Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: true));
        Assert.True(IntroScan.SkipFind(settled: true));
        PerfProbe.Reset();
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 2f);
        var oneSec = Stopwatch.Frequency;
        PerfProbe.Add(TimingPhase.FastTick, oneSec / 10);
        PerfProbe.Add(TimingPhase.BizTick, oneSec);
        PerfProbe.Add(TimingPhase.BizTick, oneSec);
        var line = PerfProbe.FlushDaySummary(49);
        Assert.StartsWith("perf.summary day=49 ", line);
        Assert.Contains("skipActive=2", line);
        Assert.Contains("top=BizTick", line);
        Assert.Contains("topMaxMs=" + Ms(oneSec), line);
        Assert.Contains("bizN=2", line);
        Assert.Contains("bizMs=" + Ms(oneSec + oneSec), line);
        Assert.Contains("fastN=1", line);
        Assert.Contains("fastMs=" + Ms(oneSec / 10), line);
    }

    [Fact]
    public void Chain_skipping_through_perf_biztick_names_the_slow_call()
    {
        // Chain: skipping → LeaveSkipAlone → IntroScan settle → PerfSummary flush → perf.biztick names the slow call
        var skipping = true;
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: false));
        Assert.Equal(3.0f, TimeAdvance.BusinessInterval);
        Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: true));
        Assert.True(IntroScan.SkipFind(settled: true));
        PerfProbe.Reset();
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 2f);
        var tick = Stopwatch.Frequency / 1000;
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryOps", tick);
        PerfProbe.AddBizCall("TryHr", tick * 6);
        PerfProbe.EndBizTick();
        var biz = PerfProbe.FlushBizTickLine(20);
        var line = PerfProbe.FlushDaySummary(20);
        Assert.StartsWith("perf.summary day=20 ", line);
        Assert.StartsWith("perf.biztick day=20 ", biz);
        Assert.Contains("top=TryHr", biz);
        Assert.Contains("calls=1", biz);
        Assert.Equal("", PerfProbe.FlushBizTickLine(21));
    }

    [Fact]
    public void PerfProbe_flush_after_the_biztick_measure_closes_keeps_the_roll_on_that_day()
    {
        PerfProbe.Reset();
        using (PerfProbe.Measure(TimingPhase.BizTick))
        {
            PerfProbe.BeginBizTick();
            Thread.Sleep(5);
            PerfProbe.EndBizTick();
        }

        var day20 = PerfProbe.FlushDaySummary(20);
        var day21 = PerfProbe.FlushDaySummary(21);

        Assert.Contains("bizN=1", day20);
        Assert.DoesNotContain("bizN=0", day20);
        Assert.Contains("bizN=0", day21);
        Assert.Contains("bizMs=0", day21);
    }

    [Fact]
    public void PerfProbe_closes_the_day_at_the_day_change()
    {
        // 10.6e.1: freeze skipActive when Current.Day advances, not on the next 3 s business tick.
        PerfProbe.Reset();
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 10f);
        Assert.True(DayRoll.ShouldDump(68, 69));
        Assert.True(PerfProbe.NoteDay(69));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 2.8f);
        var line = PerfProbe.FlushDaySummary(68);
        Assert.StartsWith("perf.summary day=68 ", line);
        Assert.Contains("skipActive=10", line);
        Assert.DoesNotContain("skipActive=12.8", line);
        var next = PerfProbe.FlushDaySummary(69);
        Assert.Contains("skipActive=2.8", next);
    }

    [Fact]
    public void PerfProbe_day_change_freezes_hitches_with_the_skip_sample()
    {
        PerfProbe.Reset();
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 10f);
        PerfProbe.NoteHitch(30f);
        Assert.True(PerfProbe.NoteDay(69));
        PerfProbe.NoteHitch(40f);
        var line = PerfProbe.FlushDaySummary(68);
        Assert.Contains("hitches=1", line);
        var next = PerfProbe.FlushDaySummary(69);
        Assert.Contains("hitches=1", next);
    }

    [Fact]
    public void PerfProbe_first_day_sighting_does_not_close_the_sample()
    {
        PerfProbe.Reset();
        Assert.False(PerfProbe.NoteDay(68));
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 4f);
        var line = PerfProbe.FlushDaySummary(68);
        Assert.Contains("skipActive=4", line);
    }

    [Fact]
    public void PerfProbe_flush_top_ignores_the_outer_modwork_wrapper()
    {
        // Live 1.25.38 named top=ModWork because the outer frame wrap beat BizTick.
        PerfProbe.Reset();
        var oneSec = Stopwatch.Frequency;
        PerfProbe.Add(TimingPhase.ModWork, oneSec);
        PerfProbe.Add(TimingPhase.BizTick, oneSec / 2);
        PerfProbe.Add(TimingPhase.SagaLoad, oneSec / 4);
        PerfProbe.Add(TimingPhase.Telemetry, oneSec / 5);
        var line = PerfProbe.FlushDaySummary(69);
        Assert.Contains("modMs=" + Ms(oneSec), line);
        Assert.Contains("top=BizTick", line);
        Assert.Contains("topMaxMs=" + Ms(oneSec / 2), line);
        Assert.DoesNotContain("top=ModWork", line);
    }

    [Fact]
    public void PerfProbe_modMs_counts_frame_saga_and_telemetry_without_double_counting_roll_or_scan()
    {
        PerfProbe.Reset();
        var oneSec = Stopwatch.Frequency;
        PerfProbe.Add(TimingPhase.ModWork, oneSec);
        PerfProbe.Add(TimingPhase.FastTick, oneSec / 10);
        PerfProbe.Add(TimingPhase.BizTick, oneSec / 5);
        PerfProbe.Add(TimingPhase.DayRoll, oneSec / 5);
        PerfProbe.Add(TimingPhase.SceneScan, oneSec / 4);
        PerfProbe.Add(TimingPhase.SagaLoad, oneSec / 20);
        PerfProbe.Add(TimingPhase.Telemetry, oneSec / 25);
        var line = PerfProbe.FlushDaySummary(70);
        Assert.Contains("modMs=" + Ms(oneSec), line);
        Assert.Contains("rollMs=" + Ms(oneSec / 5), line);
        Assert.Contains("scanMs=" + Ms(oneSec / 4), line);
        Assert.DoesNotContain("modMs=" + Ms(oneSec + oneSec / 5 + oneSec / 4), line);
        Assert.DoesNotContain("modMs=" + Ms(oneSec / 10 + oneSec / 5 + oneSec / 5 + oneSec / 4), line);
    }

    [Fact]
    public void PerfProbe_flush_names_the_top_calls_across_the_day()
    {
        PerfProbe.Reset();
        var tick = Stopwatch.Frequency / 1000;
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryHr", tick * 3);
        PerfProbe.AddBizCall("TryOps", tick);
        PerfProbe.EndBizTick();
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryHr", tick * 4);
        PerfProbe.AddBizCall("TryCover", tick * 2);
        PerfProbe.EndBizTick();
        PerfProbe.AddRollStep("Roll.SpendDump", tick * 9);
        var line = PerfProbe.FlushDaySummary(71);
        Assert.Contains("topCall=Roll.SpendDump", line);
        Assert.Contains("topCallMs=", line);
        Assert.Contains("call2=TryHr", line);
        Assert.DoesNotContain("topCall=TryOps", line);
    }

    [Fact]
    public void PerfProbe_flush_records_building_count()
    {
        PerfProbe.Reset();
        PerfProbe.NoteBuildings(10);
        var line = PerfProbe.FlushDaySummary(72);
        Assert.Contains("buildings=10", line);
        var cleared = PerfProbe.FlushDaySummary(73);
        Assert.Contains("buildings=0", cleared);
    }

    [Fact]
    public void ClockOnly_stays_off_until_ceo_cfg_opts_in()
    {
        using var dir = new TempPerfDir();
        Assert.False(ClockOnly.Enabled(dir.Path));
        Directory.CreateDirectory(Path.Combine(dir.Path, "ChaoticCEO"));
        File.WriteAllText(Path.Combine(dir.Path, "ChaoticCEO", "ceo.cfg"), "checkpoints=on\n");
        Assert.False(ClockOnly.Enabled(dir.Path));
        File.WriteAllText(Path.Combine(dir.Path, "ChaoticCEO", "ceo.cfg"), "clock=only\n");
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.True(ClockOnly.RunsSkip(true));
        Assert.True(ClockOnly.RunsTiming(true));
        Assert.False(ClockOnly.RunsBrain(true));
        Assert.True(ClockOnly.RunsBrain(false));
    }

    [Fact]
    public void ClockOnly_turns_off_when_the_cfg_line_is_removed()
    {
        // Live 1.25.38: deleting clock=only mid-run must turn the brain back on.
        using var dir = new TempPerfDir();
        Directory.CreateDirectory(Path.Combine(dir.Path, "ChaoticCEO"));
        var cfg = Path.Combine(dir.Path, "ChaoticCEO", "ceo.cfg");
        File.WriteAllText(cfg, "checkpoints=on\nclock=only\n");
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.False(ClockOnly.RunsBrain(true));
        File.WriteAllText(cfg, "checkpoints=on\n");
        Assert.False(ClockOnly.Enabled(dir.Path));
        Assert.True(ClockOnly.RunsBrain(false));
        Assert.True(ClockOnly.RunsSkip(false));
        Assert.True(ClockOnly.RunsTiming(false));
    }

    [Fact]
    public void Chain_day_change_day_sample_mod_attribution_trend_report()
    {
        // Chain: day change → day sample → mod attribution → trend report
        // Winner: skipActive frozen at the day change, ahead of later skip time on the next sample.
        using var dir = new TempPerfDir();
        var log = LoadLog.CeoLogPath(dir.Path);
        PerfProbe.Reset();
        Assert.False(DayRoll.ShouldDump(null, 68));
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 12.4f);
        var oneSec = Stopwatch.Frequency;
        PerfProbe.Add(TimingPhase.ModWork, oneSec / 2);
        PerfProbe.Add(TimingPhase.BizTick, oneSec / 5);
        PerfProbe.Add(TimingPhase.DayRoll, oneSec / 10);
        PerfProbe.Add(TimingPhase.SceneScan, oneSec / 20);
        PerfProbe.NoteBuildings(10);
        PerfProbe.BeginBizTick();
        PerfProbe.AddBizCall("TryHr", oneSec / 50);
        PerfProbe.EndBizTick();
        Assert.True(DayRoll.ShouldDump(68, 69));
        Assert.True(PerfProbe.NoteDay(69));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 3f);
        var sample = PerfProbe.FlushDaySummary(68);
        Assert.Contains("skipActive=12.4", sample);
        Assert.Contains("modMs=" + Ms(oneSec / 2), sample);
        Assert.Contains("buildings=10", sample);
        Assert.Contains("topCall=TryHr", sample);
        LoadLog.AppendRaw(log, sample + Environment.NewLine);
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 9.1f);
        PerfProbe.Add(TimingPhase.ModWork, oneSec / 2);
        PerfProbe.NoteBuildings(10);
        Assert.True(PerfProbe.NoteDay(70));
        var next = PerfProbe.FlushDaySummary(69);
        Assert.Contains("skipActive=12.1", next);
        LoadLog.AppendRaw(log, next + Environment.NewLine);

        var trend = RunPerf("--log", log);
        Assert.Contains("perf.trend status=scored", trend);
        Assert.Contains("days=2", trend);
        Assert.Contains("meanDay=12.25", trend);
        Assert.Contains("meanMod=", trend);
        Assert.Contains("growthPer100=", trend);
    }

    [Fact]
    public void Chain_clock_only_day_change_still_writes_the_trend_report()
    {
        // Chain: day change → day sample → mod attribution → trend report
        // Winner: clock-only still closes the sample at the day change and skips the brain.
        using var dir = new TempPerfDir();
        Directory.CreateDirectory(Path.Combine(dir.Path, "ChaoticCEO"));
        File.WriteAllText(Path.Combine(dir.Path, "ChaoticCEO", "ceo.cfg"), "clock=only\n");
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.False(ClockOnly.RunsBrain(true));
        var log = LoadLog.CeoLogPath(dir.Path);
        PerfProbe.Reset();
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 9.4f);
        PerfProbe.Add(TimingPhase.ModWork, Stopwatch.Frequency / 20);
        PerfProbe.NoteBuildings(10);
        Assert.True(PerfProbe.NoteDay(69));
        var sample = PerfProbe.FlushDaySummary(68);
        Assert.Contains("skipActive=9.4", sample);
        Assert.Contains("modMs=", sample);
        LoadLog.AppendRaw(log, sample + Environment.NewLine);
        var trend = RunPerf("--log", log);
        Assert.Contains("perf.trend status=scored", trend);
        Assert.Contains("days=1", trend);
        Assert.Contains("meanDay=9.4", trend);
    }

    [Fact]
    public void Chain_clock_only_cfg_off_runs_the_brain_and_still_writes_the_trend_report()
    {
        // Chain: day change → day sample → mod attribution → trend report
        // Winner: after clock=only leaves ceo.cfg, the brain runs again and the trend still scores.
        using var dir = new TempPerfDir();
        Directory.CreateDirectory(Path.Combine(dir.Path, "ChaoticCEO"));
        var cfg = Path.Combine(dir.Path, "ChaoticCEO", "ceo.cfg");
        File.WriteAllText(cfg, "clock=only\n");
        Assert.True(ClockOnly.Enabled(dir.Path));
        Assert.False(ClockOnly.RunsBrain(ClockOnly.Enabled(dir.Path)));
        var log = LoadLog.CeoLogPath(dir.Path);
        PerfProbe.Reset();
        Assert.False(PerfProbe.NoteDay(68));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 10.7f);
        PerfProbe.Add(TimingPhase.ModWork, Stopwatch.Frequency / 20);
        PerfProbe.NoteBuildings(10);
        Assert.True(PerfProbe.NoteDay(69));
        var clockSample = PerfProbe.FlushDaySummary(68);
        Assert.Contains("skipActive=10.7", clockSample);
        Assert.Contains("modMs=", clockSample);
        LoadLog.AppendRaw(log, clockSample + Environment.NewLine);

        File.WriteAllText(cfg, "checkpoints=on\n");
        Assert.False(ClockOnly.Enabled(dir.Path));
        Assert.True(ClockOnly.RunsBrain(ClockOnly.Enabled(dir.Path)));
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 12.0f);
        PerfProbe.Add(TimingPhase.ModWork, Stopwatch.Frequency / 10);
        PerfProbe.Add(TimingPhase.BizTick, Stopwatch.Frequency / 20);
        PerfProbe.NoteBuildings(10);
        Assert.True(PerfProbe.NoteDay(70));
        var brainSample = PerfProbe.FlushDaySummary(69);
        Assert.Contains("skipActive=12", brainSample);
        Assert.Contains("top=BizTick", brainSample);
        LoadLog.AppendRaw(log, brainSample + Environment.NewLine);

        var trend = RunPerf("--log", log);
        Assert.Contains("perf.trend status=scored", trend);
        Assert.Contains("days=2", trend);
        Assert.Contains("meanDay=11.35", trend);
    }

    [Fact]
    public void Chain_midnight_roll_measure_closes_then_flush_keeps_biztick_on_that_day()
    {
        // Chain: skipping → LeaveSkipAlone → IntroScan settle → PerfSummary flush → perf.biztick names the slow call → midnight measure closes → flush keeps BizTick on that day
        var skipping = true;
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: false));
        Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: true));
        PerfProbe.Reset();
        PerfProbe.NoteSkip(skipActive: true, unscaledDeltaSec: 2f);
        using (PerfProbe.Measure(TimingPhase.BizTick))
        {
            PerfProbe.BeginBizTick();
            using (PerfProbe.MeasureBizCall("Roll"))
            {
                Thread.Sleep(5);
            }

            PerfProbe.EndBizTick();
        }

        var biz = PerfProbe.FlushBizTickLine(20);
        var day20 = PerfProbe.FlushDaySummary(20);
        var day21 = PerfProbe.FlushDaySummary(21);

        Assert.Contains("top=Roll", biz);
        Assert.Contains("bizN=1", day20);
        Assert.Contains("bizN=0", day21);
    }

    private static string Ms(long ticks)
    {
        var ms = (float)(ticks * (1000.0 / Stopwatch.Frequency));
        return ms.ToString("0.##", CultureInfo.InvariantCulture);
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

    private static string RunPerf(params string[] args)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "script", "game_build.py")))
        {
            root = root.Parent;
        }

        var start = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(root!.FullName, "script", "Report-Perf.py"));
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output + error.Result);
        return output;
    }

    private sealed class TempPerfDir : IDisposable
    {
        public TempPerfDir()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-perf").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
