using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class TimeAdvanceTests
{
    [Fact]
    public void TimeAdvance_need_floor_is_twenty_and_locks_the_day_span()
    {
        Assert.Equal(80f, TimeAdvance.NeedFloor);
        Assert.Equal(80f, TimeAdvance.HappinessFloor);
        Assert.Equal("1d", TimeAdvance.DaySpan);
        Assert.Equal(7, TimeAdvance.WeekDays);
    }

    [Fact]
    public void TimeAdvance_a_need_at_or_below_the_floor_is_due_and_one_above_is_not()
    {
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(80f, 100f, 100f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(100f, 79.9f, 100f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(100f, 100f, 79.9f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(64f, 71f, 70f, true, true)));
        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(80.01f, 80.01f, 80f, true, true)));
        Assert.False(TimeAdvance.BelowFloor(new PlayerNeeds(TimeAdvance.CareFloor + 0.01f, TimeAdvance.CareFloor + 0.01f, 80f, true, true)));
        Assert.False(TimeAdvance.BelowFloor(Needs.Hold()));
    }

    [Fact]
    public void TimeAdvance_cares_with_sleep_when_energy_hits_the_floor()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(80f, 100f, 100f, true, true), api);

        Assert.True(care.Due);
        Assert.True(care.Slept);
        Assert.False(care.Ate);
        Assert.Equal("BedController.PerformActivity", care.SleepCall);
        Assert.Equal(care.SleepCall, api.Call("sleep"));
        Assert.Equal("", care.FoodCall);
    }

    [Fact]
    public void TimeAdvance_cares_with_food_when_hunger_hits_the_floor()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(100f, 80f, 100f, true, true), api);

        Assert.True(care.Due);
        Assert.False(care.Slept);
        Assert.True(care.Ate);
        Assert.Equal("ItemHelper.TryToConsume", care.FoodCall);
        Assert.Equal(care.FoodCall, api.Call("food"));
        Assert.Equal("", care.SleepCall);
    }

    [Fact]
    public void TimeAdvance_happiness_at_the_floor_raises_happiness_without_sleep_or_food()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(100f, 100f, 20f, true, true), api);

        Assert.True(care.Due);
        Assert.False(care.Slept);
        Assert.False(care.Ate);
        Assert.True(care.Happy);
        Assert.Equal("", care.SleepCall);
        Assert.Equal("", care.FoodCall);
        Assert.Equal("Helpers.HappinessHelper.AddModifier", care.HappinessCall);
        Assert.Equal(api.Call("happiness"), care.HappinessCall);
    }

    [Fact]
    public void TimeAdvance_energy_and_hunger_both_low_sleeps_and_eats()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(10f, 5f, 90f, true, true), api);

        Assert.True(care.Due);
        Assert.True(care.Slept);
        Assert.True(care.Ate);
        Assert.Equal(api.Call("sleep"), care.SleepCall);
        Assert.Equal(api.Call("food"), care.FoodCall);
    }

    [Fact]
    public void Harvest_live_1_25_4_skip_tick_can_drop_hunger_under_eighty()
    {
        // Harvest: 2026-12-21 1.25.4 day 126 needs.read energy=83.99 hunger=78.36
        // after care waited until hunger <= 80. One skip tick at rate 153 drops ~4.6 hunger.
        var api = GameApi.Live();
        var morning = new PlayerNeeds(83.99f, 78.36f, 85f, false, false);
        var beforeTick = new PlayerNeeds(90f, 84.5f, 85f, false, false);
        var care = TimeAdvance.Care(beforeTick, api);

        Assert.Equal(80f, TimeAdvance.NeedFloor);
        Assert.True(morning.Hunger < TimeAdvance.NeedFloor);
        Assert.True(beforeTick.Hunger > TimeAdvance.NeedFloor);
        Assert.True(TimeAdvance.BelowFloor(beforeTick));
        Assert.True(care.Due);
        Assert.True(care.Ate);
        Assert.False(care.Slept);
        Assert.Equal("ItemHelper.TryToConsume", care.FoodCall);
    }

    [Fact]
    public void Harvest_live_1_25_4_skip_tick_can_drop_energy_under_eighty()
    {
        // Harvest: 2026-12-21 1.25.4 day 128 needs.read energy=78.99 hunger=81.58
        var api = GameApi.Live();
        var morning = new PlayerNeeds(78.99f, 81.58f, 60f, false, false);
        var beforeTick = new PlayerNeeds(84.5f, 90f, 85f, false, false);
        var care = TimeAdvance.Care(beforeTick, api);

        Assert.True(morning.Energy < TimeAdvance.NeedFloor);
        Assert.True(beforeTick.Energy > TimeAdvance.NeedFloor);
        Assert.True(TimeAdvance.BelowFloor(beforeTick));
        Assert.True(care.Due);
        Assert.True(care.Slept);
        Assert.False(care.Ate);
        Assert.Equal("BedController.PerformActivity", care.SleepCall);
    }

    [Fact]
    public void TimeAdvance_skips_care_when_every_need_is_above_the_floor()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(TimeAdvance.CareFloor + 0.01f, TimeAdvance.CareFloor + 0.01f, 80f, true, true), api);
        var noCall = TimeAdvance.Care(new PlayerNeeds(10f, 10f, 10f, true, true), api: null);

        Assert.False(care.Due);
        Assert.False(care.Slept);
        Assert.False(care.Ate);
        Assert.Equal("", care.SleepCall);
        Assert.Equal("", care.FoodCall);
        Assert.False(noCall.Due);
    }

    [Fact]
    public void TimeAdvance_advances_one_day_when_needs_are_safe()
    {
        var api = GameApi.Live();
        var advanced = TimeAdvance.Skip(Needs.Hold(), alreadyAdvanced: false, api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.RecordSkip(dir.FullName, advanced, 1);
            var again = TimeAdvance.RecordSkip(dir.FullName, advanced, 1);

            Assert.True(advanced.Advanced);
            Assert.Equal(TimeAdvance.DaySpan, advanced.Span);
            Assert.Equal("Timemachine.TimeMachine.SkipTime", advanced.Call);
            Assert.Equal(advanced.Call, api.Call("time advance"));
            Assert.Equal(
                "time.advanced version=" + LoadLog.Version
                    + " day=1 span=1d call=" + advanced.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("time.advanced ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_records_sleep_and_food_care()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(10f, 5f, 90f, true, true), api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.RecordCare(dir.FullName, care, 1);
            var again = TimeAdvance.RecordCare(dir.FullName, care, 1);

            Assert.Equal(
                "time.cared version=" + LoadLog.Version
                    + " day=1 sleep=true food=true sleepCall=" + care.SleepCall
                    + " foodCall=" + care.FoodCall,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("time.cared ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_record_care_keeps_the_first_line_after_the_log_is_cleared()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(10f, 5f, 90f, true, true), api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-cache-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.RecordCare(dir.FullName, care, 1);
            var path = LoadLog.CeoLogPath(dir.FullName);
            LoadLog.WriteAllText(path, "");
            var again = TimeAdvance.RecordCare(dir.FullName, care, 1);
            Assert.Equal(written, again);
            Assert.Equal("", LoadLog.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_refuses_a_skip_at_the_floor_and_a_second_skip()
    {
        var api = GameApi.Live();
        var blocked = TimeAdvance.Skip(new PlayerNeeds(20f, 100f, 100f, true, true), alreadyAdvanced: false, api);
        var again = TimeAdvance.Skip(Needs.Hold(), alreadyAdvanced: true, api);
        var noCall = TimeAdvance.Skip(Needs.Hold(), alreadyAdvanced: false, api: null);

        Assert.False(blocked.Advanced);
        Assert.Equal("", blocked.Call);
        Assert.False(again.Advanced);
        Assert.False(noCall.Advanced);
    }

    [Fact]
    public void TimeAdvance_watch_stays_due_past_week_days_for_hands_off_soak()
    {
        // Harvest: WeekDays=7 stopped TryTime after day 8; soak cannot force-skip forever.
        var watch = new TimeAdvanceWatch();
        var save = new object();
        for (var i = 0; i < TimeAdvance.WeekDays + 3; i++)
        {
            Assert.True(watch.Due(save));
            watch.WaitFor(i + 1);
            Assert.True(watch.Arrive(i + 1));
        }

        Assert.True(watch.Due(save));
        Assert.True(watch.Completed > TimeAdvance.WeekDays);
    }

    [Fact]
    public void TimeAdvance_watch_keeps_skipping_after_week_and_ignores_finish_mark()
    {
        // Harvest: TryTime Mark after WeekDays made Finished=true; soak fell back to slow game speed.
        var watch = new TimeAdvanceWatch();
        var save = new object();
        for (var i = 0; i < TimeAdvance.WeekDays; i++)
        {
            watch.WaitFor(i + 1);
            Assert.True(watch.Arrive(i + 1));
        }

        Assert.Equal(TimeAdvance.WeekDays, watch.Completed);
        Assert.True(TimeAdvance.KeepSkipping(watch, save));
        Assert.False(watch.Finished(save));

        watch.Mark(save);
        Assert.True(watch.Finished(save));
        Assert.True(TimeAdvance.KeepSkipping(watch, save));
        Assert.True(watch.Due(save));
    }

    [Fact]
    public void TimeAdvance_ClearWait_unblocks_stuck_skip_after_interrupted_SkipTime()
    {
        // Harvest: opening F9 / looking at stats mid-SkipTime left Waiting(day) true forever.
        var watch = new TimeAdvanceWatch();
        watch.WaitFor(12);
        Assert.True(watch.Waiting(11));
        watch.ClearWait();
        Assert.False(watch.Waiting(11));
        Assert.False(watch.Waiting(12));
    }

    [Fact]
    public void TimeAdvance_hands_off_calls_SkipTime_after_the_boost()
    {
        // Harvest: day 126 logged time.boosted boosted=false and never time.advanced.
        var api = GameApi.Live();
        var pick = TimeAdvance.HandsOff(Needs.Hold(), api);

        Assert.True(TimeAdvance.PreferFastForward);
        Assert.True(TimeAdvance.NeedsBoost(alreadyFast: false));
        Assert.False(TimeAdvance.NeedsBoost(alreadyFast: true));
        Assert.True(pick.Advanced);
        Assert.Equal("1d", pick.Span);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", pick.Call);
    }

    [Fact]
    public void TimeAdvance_does_not_call_a_skip_started_when_the_machine_is_stopped()
    {
        // Harvest: time.advanced logged and WaitFor latched while Speed stayed 0/1 and boost=false.
        // Winner: paused. A stopped machine with a clock that is paused is "paused", not "slow".
        Assert.False(TimeAdvance.Engaged(called: true, machineRunning: false));
        Assert.False(TimeAdvance.Engaged(called: false, machineRunning: true));
        Assert.True(TimeAdvance.Engaged(called: true, machineRunning: true));
        Assert.Equal("paused", TimeAdvance.IdleReason(clockFound: true, paused: true, fast: false, running: false));
        Assert.Equal("slow", TimeAdvance.IdleReason(clockFound: true, paused: false, fast: false, running: false));
        Assert.Equal("noclock", TimeAdvance.IdleReason(clockFound: false, paused: true, fast: false, running: false));
        Assert.Equal("notrunning", TimeAdvance.IdleReason(clockFound: true, paused: false, fast: true, running: false));
        Assert.Equal("", TimeAdvance.IdleReason(clockFound: true, paused: true, fast: false, running: true));
        Assert.Equal("call", TimeAdvance.Next(machineRunning: false, armed: false, idleFrames: 0));
        Assert.Equal("wait", TimeAdvance.Next(machineRunning: false, armed: true, idleFrames: TimeAdvance.RetryFrames - 1));
        Assert.Equal("call", TimeAdvance.Next(machineRunning: false, armed: true, idleFrames: TimeAdvance.RetryFrames));
        Assert.Equal("advanced", TimeAdvance.Next(machineRunning: true, armed: true, idleFrames: 0));

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.RecordIdle(dir.FullName, 131, "paused");
            var again = TimeAdvance.RecordIdle(dir.FullName, 131, "paused");
            Assert.Equal(
                "time.idle version=" + LoadLog.Version + " day=131 reason=paused",
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("time.idle ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_NoteIdle_writes_slow_when_the_clock_crawls()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-idle-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.NoteIdle(
                dir.FullName,
                72,
                clockFound: true,
                paused: false,
                fast: false,
                running: false);
            Assert.Equal("time.idle version=" + LoadLog.Version + " day=72 reason=slow", written);
            Assert.Equal("", TimeAdvance.NoteIdle(dir.FullName, 72, clockFound: true, paused: false, fast: true, running: true));
            Assert.Equal(
                "time.idle version=" + LoadLog.Version + " day=72 reason=paused",
                TimeAdvance.NoteIdle(dir.FullName, 72, clockFound: true, paused: true, fast: false, running: false));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_stopped_normal_clock_note_idle_slow()
    {
        // Chain: clock found → not paused → not fast → machine stopped → time.idle reason=slow
        Assert.Equal("slow", TimeAdvance.IdleReason(clockFound: true, paused: false, fast: false, running: false));
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-idle-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.NoteIdle(
                dir.FullName,
                3,
                clockFound: true,
                paused: false,
                fast: false,
                running: false);
            Assert.Equal("time.idle version=" + LoadLog.Version + " day=3 reason=slow", line);
            Assert.Contains("reason=slow", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_load_window_before_skip_start_does_not_note_idle()
    {
        // Harvest: 1.26.1 cp_04 load wrote time.idle slow before SkipTime started.
        Assert.False(TimeAdvance.NoteIdleDue(skipAttempted: false, running: false));
        Assert.False(TimeAdvance.NoteIdleDue(skipAttempted: false, running: true));
        Assert.True(TimeAdvance.NoteIdleDue(skipAttempted: true, running: false));
        Assert.False(TimeAdvance.NoteIdleDue(skipAttempted: true, running: true));

        var skip = new SleepSkip();
        var first = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, first, allowed: true, running: false));
        Assert.True(skip.Attempted);
        var next = new object();
        Assert.Equal("hold", skip.Sync(sceneReady: false, next, allowed: true, running: false));
        Assert.False(skip.Attempted);
    }

    [Fact]
    public void Chain_sleepskip_hold_before_start_skips_idle_then_stopped_normal_writes_slow()
    {
        // Chain: load hold → skip not attempted → no idle; start → machine stopped → time.idle reason=slow
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("hold", skip.Sync(sceneReady: false, save, allowed: true, running: false));
        Assert.False(skip.Attempted);
        Assert.False(TimeAdvance.NoteIdleDue(skip.Attempted, running: false));

        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.True(skip.Attempted);
        Assert.False(TimeAdvance.NoteIdleDue(skip.Attempted, running: true));
        Assert.Equal("interrupted", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.True(skip.Attempted);
        Assert.True(TimeAdvance.NoteIdleDue(skip.Attempted, running: false));

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-idle-load-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.NoteIdle(
                dir.FullName,
                68,
                clockFound: true,
                paused: false,
                fast: false,
                running: false);
            Assert.Equal("time.idle version=" + LoadLog.Version + " day=68 reason=slow", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_start_retries_until_the_machine_is_running_and_a_new_save_clears_the_wait()
    {
        // Chain: safe needs → SkipTime → not running → retry → running → reload → SkipTime
        var api = GameApi.Live();
        var needs = Needs.Hold();
        Assert.False(TimeAdvance.BelowFloor(needs));
        var pick = TimeAdvance.HandsOff(needs, api);
        Assert.True(pick.Advanced);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", pick.Call);
        Assert.False(TimeAdvance.Engaged(pick.Advanced, machineRunning: false));

        var watch = new TimeAdvanceWatch();
        var first = new object();
        Assert.True(watch.Bind(first));
        Assert.Equal("call", TimeAdvance.Next(machineRunning: false, watch.Armed, watch.IdleFrames));
        watch.Arm();
        Assert.Equal("wait", TimeAdvance.Next(machineRunning: false, watch.Armed, watch.IdleFrames));
        Assert.False(watch.Waiting(131));
        for (var i = 0; i < TimeAdvance.RetryFrames; i++)
        {
            watch.NoteIdle();
        }

        Assert.Equal("call", TimeAdvance.Next(machineRunning: false, watch.Armed, watch.IdleFrames));
        Assert.True(TimeAdvance.Engaged(pick.Advanced, machineRunning: true));
        Assert.Equal("advanced", TimeAdvance.Next(machineRunning: true, watch.Armed, watch.IdleFrames));
        watch.ClearArm();
        watch.WaitFor(132);
        Assert.True(watch.Waiting(131));
        Assert.False(watch.Bind(first));
        Assert.True(watch.Waiting(131));

        var reloaded = new object();
        Assert.True(watch.Bind(reloaded));
        Assert.False(watch.Waiting(131));
        Assert.False(watch.Armed);
        var again = TimeAdvance.HandsOff(needs, api);
        Assert.True(again.Advanced);
        Assert.Equal("1d", again.Span);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", again.Call);
        Assert.True(TimeAdvance.ConstantSkip);
    }

    [Fact]
    public void TimeAdvance_resume_clears_the_wait_and_calls_SkipTime_again()
    {
        // Chain: safe needs → SkipTime → resume → SkipTime
        var api = GameApi.Live();
        var watch = new TimeAdvanceWatch();
        var first = TimeAdvance.HandsOff(Needs.Hold(), api);
        watch.WaitFor(127);
        Assert.True(watch.Waiting(126));
        watch.ClearWait();
        Assert.False(watch.Waiting(126));
        var second = TimeAdvance.HandsOff(Needs.Hold(), api);

        Assert.True(first.Advanced);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", first.Call);
        Assert.True(second.Advanced);
        Assert.Equal("1d", second.Span);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", second.Call);
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 126));
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1));
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: true, logRecorded: false, day: 1));
    }

    [Fact]
    public void TimeAdvance_soak_boosts_game_speed_before_SkipTime()
    {
        // Harvest: the skip screen came up and stayed slow. FastForward cannot move it.
        // Constant speed is the fast rate for a 1-day skip.
        Assert.True(TimeAdvance.SoakBoostsGameSpeed);
        Assert.True(TimeAdvance.ConstantSkip);
        Assert.Equal("1d", TimeAdvance.DaySpan);
    }

    [Fact]
    public void TimeAdvance_sync_holds_a_same_day_recall_and_stops_on_toggle()
    {
        // Harvest: SkipTime("1d") on every day reset timeSpeedCurve to the slow start.
        // Winner: a start already issued for this day holds. It does not start again.
        var sync = new TimeSkipSync();
        var save = new object();

        Assert.Equal("hold", sync.Apply(clockReady: false, skipping: false, save, toggle: false, allowed: true, day: 5));
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 5));
        Assert.True(sync.DesiredOn);
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 5));
        Assert.Equal("hold", sync.Apply(clockReady: false, skipping: false, save, toggle: false, allowed: true, day: 6));
        Assert.Equal("stop", sync.Apply(clockReady: false, skipping: false, save, toggle: true, allowed: true, day: 6));
        Assert.False(sync.DesiredOn);
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 5));
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: true, allowed: false, day: 5));
        Assert.True(sync.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_a_loaded_day_past_one_starts_skip()
    {
        // Chain: day 1 with no loan → ready → activity start
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 2));
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1));
        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 2));
        Assert.True(sync.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_load_screen_blocks_skip_on_a_loaded_day()
    {
        // Chain: day past 1 → loading screen still up → hold
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 886));
        Assert.False(TimeAdvance.CityReady(loadFlag: true, screenUp: false));
        Assert.False(TimeAdvance.CityReady(loadFlag: false, screenUp: true));
        Assert.True(TimeAdvance.CityReady(loadFlag: false, screenUp: false));
    }

    [Fact]
    public void Exit_fade_does_not_run_the_business_tick()
    {
        Assert.False(TimeAdvance.RunBusiness(due: true, sceneSettled: false));
        Assert.False(TimeAdvance.RunBusiness(due: false, sceneSettled: true));
        Assert.False(TimeAdvance.RunBusiness(due: true, sceneSettled: TimeAdvance.CityReady(loadFlag: true, screenUp: true)));
        Assert.True(TimeAdvance.RunBusiness(due: true, sceneSettled: TimeAdvance.CityReady(loadFlag: false, screenUp: false)));
    }

    [Fact]
    public void TimeAdvance_resume_stays_on_when_the_clock_is_not_ready()
    {
        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("stop", sync.Apply(clockReady: true, skipping: false, save, toggle: true, allowed: true, day: 3));
        Assert.False(sync.DesiredOn);
        Assert.Equal("hold", sync.Resume(clockReady: false, skipping: false, save, day: 3));
        Assert.True(sync.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_resume_restarts_a_held_skip_that_is_not_running()
    {
        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 20));
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 20));
        Assert.Equal("start", sync.Resume(clockReady: true, skipping: false, save, day: 20));
        Assert.True(sync.DesiredOn);
        Assert.Equal("hold", sync.Resume(clockReady: true, skipping: true, save, day: 20));
        Assert.True(sync.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_resume_skip_starts_again_after_f6()
    {
        // Chain: safe needs → SkipTime → F6 stop → Resume skip → SkipTime
        var api = GameApi.Live();
        var needs = Needs.Hold();
        Assert.False(TimeAdvance.BelowFloor(needs));
        var pick = TimeAdvance.Skip(needs, alreadyAdvanced: false, api);
        Assert.True(pick.Advanced);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", pick.Call);

        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 12));
        Assert.Equal("stop", sync.Apply(clockReady: true, skipping: true, save, toggle: true, allowed: true, day: 12));
        Assert.False(sync.DesiredOn);
        Assert.Equal("start", sync.Resume(clockReady: true, skipping: false, save, day: 12));
        Assert.True(sync.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_esc_on_the_same_day_disarms_skip()
    {
        // Chain: safe needs → SkipTime → Esc on the same day → hold
        var api = GameApi.Live();
        var needs = Needs.Hold();
        Assert.False(TimeAdvance.BelowFloor(needs));
        var pick = TimeAdvance.Skip(needs, alreadyAdvanced: false, api);
        Assert.True(pick.Advanced);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", pick.Call);

        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 12));
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: true, save, toggle: false, allowed: true, day: 12));
        Assert.Equal("stop", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 12));
        Assert.False(sync.DesiredOn);
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 12));
        Assert.False(sync.DesiredOn);
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 13));
    }

    [Fact]
    public void TimeAdvance_sync_chains_the_next_day_after_safe_needs()
    {
        // Chain: safe needs → one 365d constant skip → hold the next day → stop while the overlay hides the clock
        var api = GameApi.Live();
        var needs = Needs.Hold();
        Assert.False(TimeAdvance.BelowFloor(needs));
        var pick = TimeAdvance.Skip(needs, alreadyAdvanced: false, api);
        Assert.True(pick.Advanced);
        Assert.Equal("1d", pick.Span);
        Assert.Equal("Timemachine.TimeMachine.SkipTime", pick.Call);
        Assert.True(TimeAdvance.ConstantSkip);
        Assert.Equal("365d", TimeAdvance.SoakSpan);

        var sync = new TimeSkipSync();
        var save = new object();
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: false, day: 8));
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 8));
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: true, save, toggle: false, allowed: true, day: 8));
        // Winner: the next day holds. A new SkipTime here is the pause between jumps.
        Assert.Equal("hold", sync.Apply(clockReady: true, skipping: false, save, toggle: false, allowed: true, day: 9));
        Assert.Equal("hold", sync.Apply(clockReady: false, skipping: false, save, toggle: false, allowed: true, day: 40));

        var paused = sync.Apply(clockReady: true, skipping: true, save, toggle: true, allowed: true, day: 9);
        Assert.Equal("stop", paused);
        Assert.False(sync.DesiredOn);
        var reloaded = new object();
        Assert.Equal("start", sync.Apply(clockReady: true, skipping: false, reloaded, toggle: false, allowed: true, day: 1));
        Assert.True(sync.DesiredOn);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var started = TimeAdvance.RecordSynced(dir.FullName, 9, "start", "frame", 120.4f);
            var stopped = TimeAdvance.RecordSynced(dir.FullName, 9, "stop", "f6");
            Assert.Equal(
                "time.advanced version=" + LoadLog.Version
                    + " day=9 span=365d rate=120 reason=frame call=Timemachine.TimeMachine.SkipTime",
                started);
            Assert.Equal(
                "time.stopped version=" + LoadLog.Version
                    + " day=9 reason=f6 call=Timemachine.TimeMachine.CancelTimeMachine",
                stopped);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void BankLoan_SoakUnlocked_accepts_save_loan_without_log_line()
    {
        // Harvest: loaded save with Loans.Count>0 but StartSession wiped loan.taken — Resume did nothing.
        Assert.True(BankLoan.SoakUnlocked(saveHasLoan: true, logRecorded: false));
        Assert.True(BankLoan.SoakUnlocked(saveHasLoan: false, logRecorded: true));
        Assert.False(BankLoan.SoakUnlocked(saveHasLoan: false, logRecorded: false));
    }

    [Fact]
    public void TimeAdvance_a_week_is_seven_safe_day_skips()
    {
        var api = GameApi.Live();
        var days = 0;
        for (var i = 0; i < TimeAdvance.WeekDays; i++)
        {
            var needs = Needs.Hold();
            Assert.False(TimeAdvance.BelowFloor(needs));
            var care = TimeAdvance.Care(needs, api);
            Assert.False(care.Due);
            var advanced = TimeAdvance.Skip(needs, alreadyAdvanced: false, api);
            Assert.True(advanced.Advanced);
            Assert.Equal("1d", advanced.Span);
            days++;
        }

        Assert.Equal(7, days);
    }

    [Fact]
    public void TimeAdvance_records_sleep_only_care_and_skips_a_blank_care()
    {
        var api = GameApi.Live();
        var sleepOnly = TimeAdvance.Care(new PlayerNeeds(12f, 100f, 100f, true, true), api);
        var none = TimeAdvance.Care(Needs.Hold(), api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = TimeAdvance.RecordCare(dir.FullName, sleepOnly, 2);
            var blank = TimeAdvance.RecordCare(dir.FullName, none, 2);

            Assert.True(sleepOnly.Slept);
            Assert.False(sleepOnly.Ate);
            Assert.Equal(
                "time.cared version=" + LoadLog.Version
                    + " day=2 sleep=true food=false sleepCall=" + sleepOnly.SleepCall
                    + " foodCall=",
                written);
            Assert.Equal("", blank);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("time.cared ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_day_one_runs_without_a_loan()
    {
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1));
        Assert.False(TimeAdvance.ReadyToSkip(saveHasLoan: true, logRecorded: true, day: 0));
    }

    [Fact]
    public void TimeAdvance_holds_day1_skip_until_starter_opening_without_cashier()
    {
        // Harvest: SkipTime started before layout; scene load + morning work stalled the overlay.
        // Harvest 18.2b.4e: hire.cashier never landed outside → must not gate SkipAllowed.
        Assert.False(TimeAdvance.StarterOpeningDone(layout: false, ops: false, contract: false));
        Assert.False(TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: false));
        Assert.True(TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: true));
        Assert.Equal("layout", TimeAdvance.OpeningHoldReason(layout: false, ops: false, contract: false));
        Assert.Equal("ops", TimeAdvance.OpeningHoldReason(layout: true, ops: false, contract: false));
        Assert.Equal("contract", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: false));
        Assert.Equal("", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: true));
        Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: false));
        Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: true));
        Assert.True(TimeAdvance.SkipAllowed(day: 2, dayReady: true, openingDone: false));
        Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: false, openingDone: true));
        Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: true, settled: false));
        Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: true, settled: true));
        Assert.Equal("settle", TimeAdvance.Day1SkipHoldReason(layout: true, ops: true, contract: true, settleFrames: 0));
        Assert.Equal("", TimeAdvance.Day1SkipHoldReason(
            layout: true, ops: true, contract: true, settleFrames: TimeAdvance.OpeningSettleFrames));
        Assert.False(TimeAdvance.OpeningSettled(openingDone: true, settleFrames: 0));
        Assert.True(TimeAdvance.OpeningSettled(openingDone: true, settleFrames: TimeAdvance.OpeningSettleFrames));
    }

    [Fact]
    public void TimeAdvance_day1_opening_layout_needs_loaded_not_stamped()
    {
        // Harvest 18.2d / 18.2c: outside stamp is not opening done; hold until layout.loaded.
        CeoLedger.Clear();
        try
        {
            CeoLedger.Ingest(
                "building.rented version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=22 call=x");
            Assert.True(CeoLedger.TryRent(out _, out _));
            Assert.False(CeoLedger.TryOpeningLayout(out _, out _, out _));
            Assert.Equal(
                "layout",
                TimeAdvance.OpeningHoldReason(
                    layout: CeoLedger.TryOpeningLayout(out _, out _, out var layoutSkip) && !layoutSkip,
                    ops: false,
                    contract: false));
            Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: false));

            CeoLedger.Ingest(
                "layout.stamped version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=22"
                    + " type=ba:businesstype_giftshop layout=GiftShopWholesalers open=8-16"
                    + " call=BuildingRegistration.Stamp");
            Assert.True(CeoLedger.TryLayout(out var street, out var number, out var stampedSkip));
            Assert.Equal("ba:street_seventhavenue", street);
            Assert.Equal(22, number);
            Assert.False(stampedSkip);
            Assert.False(CeoLedger.TryOpeningLayout(out _, out _, out _));
            Assert.Equal(
                "layout",
                TimeAdvance.Day1SkipHoldReason(
                    layout: false, ops: false, contract: false, settleFrames: 0));

            CeoLedger.Ingest(
                "layout.loaded version=" + LoadLog.Version
                    + " day=1 street=ba:street_seventhavenue number=22"
                    + " type=ba:businesstype_giftshop layout=GiftShopWholesalers open=8-16"
                    + " call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet");
            Assert.True(CeoLedger.TryOpeningLayout(out street, out number, out layoutSkip));
            Assert.Equal("ba:street_seventhavenue", street);
            Assert.Equal(22, number);
            Assert.False(layoutSkip);
            Assert.Equal("ops", TimeAdvance.OpeningHoldReason(layout: true, ops: false, contract: false));
        }
        finally
        {
            CeoLedger.Clear();
        }
    }

    [Fact]
    public void TimeAdvance_gym_or_office_day1_skip_does_not_wait_on_contract()
    {
        // Harvest 18.2b.4e / MOD_PLAN_AUDIT: Gym/Office opening is layout → ops (+ settle); no wholesaler.
        Assert.False(Modes.SignsContract("ba:businesstype_gym"));
        Assert.False(Modes.SignsContract("ba:businesstype_lawfirm"));
        Assert.True(Modes.SignsContract("ba:businesstype_giftshop"));
        Assert.False(TimeAdvance.NeedsContract("ba:businesstype_gym"));
        Assert.False(TimeAdvance.NeedsContract("ba:businesstype_lawfirm"));
        Assert.True(TimeAdvance.NeedsContract("ba:businesstype_giftshop"));

        Assert.False(TimeAdvance.ContractReady(signed: false, needsContract: true));
        Assert.True(TimeAdvance.ContractReady(signed: false, needsContract: false));
        Assert.True(TimeAdvance.ContractReady(signed: true, needsContract: true));

        Assert.True(TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: false, needsContract: false));
        Assert.False(TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: false, needsContract: true));
        Assert.Equal("", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: false, needsContract: false));
        Assert.Equal("contract", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: false, needsContract: true));
        Assert.Equal("ops", TimeAdvance.OpeningHoldReason(layout: true, ops: false, contract: false, needsContract: false));
        Assert.Equal("settle", TimeAdvance.Day1SkipHoldReason(
            layout: true, ops: true, contract: false, settleFrames: 0, needsContract: false));
        Assert.Equal("", TimeAdvance.Day1SkipHoldReason(
            layout: true,
            ops: true,
            contract: false,
            settleFrames: TimeAdvance.OpeningSettleFrames,
            needsContract: false));
        Assert.True(TimeAdvance.SkipAllowed(
            day: 1,
            dayReady: true,
            openingDone: TimeAdvance.StarterOpeningDone(true, true, false, needsContract: false),
            settled: true));
    }

    [Fact]
    public void TimeAdvance_day1_skip_releases_without_cashier_and_logs_time_held()
    {
        // Harvest 18.2b.4e: layout/ops/contract enough; no hire.cashier required.
        var opened = TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: true);
        Assert.True(opened);
        Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened));
        Assert.Equal("contract", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: false));

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-held-" + Guid.NewGuid().ToString("N")));
        try
        {
            var held = TimeAdvance.RecordHeld(dir.FullName, 1, "contract");
            var again = TimeAdvance.RecordHeld(dir.FullName, 1, "contract");
            Assert.Equal(
                "time.held version=" + LoadLog.Version + " day=1 reason=contract",
                held);
            Assert.Equal(held, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("time.held ")));
            Assert.Equal("", TimeAdvance.RecordHeld(dir.FullName, 1, ""));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_opening_skip_allowed_without_cashier()
    {
        // Chain: opening → SkipAllowed without cashier
        Assert.True(TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1));
        Assert.Equal("layout", TimeAdvance.OpeningHoldReason(layout: false, ops: false, contract: false));
        Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: false));

        Assert.Equal("ops", TimeAdvance.OpeningHoldReason(layout: true, ops: false, contract: false));
        Assert.Equal("contract", TimeAdvance.OpeningHoldReason(layout: true, ops: true, contract: false));
        var opened = TimeAdvance.StarterOpeningDone(layout: true, ops: true, contract: true);
        Assert.True(opened);
        Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
        // Cashier is not part of opening — day 1 still allows skip after settle.
        Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: true, settled: true));
        Assert.True(TimeAdvance.SkipAllowed(day: 2, dayReady: true, openingDone: false));
        var clock = new TimeAdvanceWatch();
        clock.NoteOpening(openingDone: true);
        Assert.Equal(0, clock.OpeningSettleFrames);
        Assert.Equal("settle", TimeAdvance.Day1SkipHoldReason(true, true, true, clock.OpeningSettleFrames));
        for (var i = 0; i < TimeAdvance.OpeningSettleFrames; i++)
        {
            clock.NoteOpening(openingDone: true);
        }

        Assert.True(TimeAdvance.OpeningSettled(true, clock.OpeningSettleFrames));
        Assert.Equal("", TimeAdvance.Day1SkipHoldReason(true, true, true, clock.OpeningSettleFrames));
    }

    [Fact]
    public void Chain_ledger_layout_ops_contract_then_skip_allowed()
    {
        // Chain: layout.loaded → ops.assigned → contract.signed → SkipAllowed (no hire.cashier)
        CeoLedger.Clear();
        try
        {
            Assert.False(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: false));
            CeoLedger.Ingest("layout.loaded version=" + LoadLog.Version + " day=1 street=ba:street_seventhavenue number=22 type=g layout=Gift call=y");
            Assert.Equal("ops", TimeAdvance.OpeningHoldReason(
                layout: CeoLedger.TryOpeningLayout(out _, out _, out var layoutSkip) && !layoutSkip,
                ops: false,
                contract: false));
            CeoLedger.Ingest("ops.assigned version=" + LoadLog.Version + " day=1 street=ba:street_seventhavenue number=22 cleaner=Cleaner guard= uniforms=false cleanerCall=x guardCall= uniformsCall=");
            CeoLedger.Ingest("contract.signed version=" + LoadLog.Version + " day=1 street=ba:street_seventhavenue number=22 wholesale=ba:street_firststreet 37 call=z");
            var layout = CeoLedger.TryOpeningLayout(out _, out _, out layoutSkip) && !layoutSkip;
            var ops = CeoLedger.TryOps(out _, out _, out var opsSkip) && !opsSkip;
            var contract = CeoLedger.TryContract(out _, out _, out var contractSkip) && !contractSkip;
            Assert.False(CeoLedger.TryCashier(out _, out _, out _));
            var opened = TimeAdvance.StarterOpeningDone(layout, ops, contract);
            Assert.True(opened);
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
        }
        finally
        {
            CeoLedger.Clear();
        }
    }

    [Fact]
    public void Chain_gym_layout_ops_then_skip_allowed_without_contract()
    {
        // Chain: layout.loaded → ops.assigned → SkipAllowed without contract (Gym)
        CeoLedger.Clear();
        try
        {
            var gym = "ba:businesstype_gym";
            Assert.False(TimeAdvance.NeedsContract(gym));
            CeoLedger.Ingest("layout.loaded version=" + LoadLog.Version
                + " day=1 street=ba:street_firststreet number=10 type=" + gym + " layout=Gym call=y");
            var layout = CeoLedger.TryOpeningLayout(out _, out _, out var layoutSkip) && !layoutSkip;
            Assert.True(layout);
            Assert.Equal("ops", TimeAdvance.OpeningHoldReason(
                layout, ops: false, contract: false, needsContract: TimeAdvance.NeedsContract(gym)));
            CeoLedger.Ingest("ops.assigned version=" + LoadLog.Version
                + " day=1 street=ba:street_firststreet number=10 cleaner=Cleaner guard= uniforms=false cleanerCall=x guardCall= uniformsCall=");
            var ops = CeoLedger.TryOps(out _, out _, out var opsSkip) && !opsSkip;
            var signed = CeoLedger.TryContract(out _, out _, out var contractSkip) && !contractSkip;
            Assert.False(signed);
            Assert.False(CeoLedger.TryCashier(out _, out _, out _));
            var needsContract = TimeAdvance.NeedsContract(gym);
            Assert.True(TimeAdvance.ContractReady(signed, needsContract));
            var opened = TimeAdvance.StarterOpeningDone(layout, ops, signed, needsContract);
            Assert.True(opened);
            Assert.Equal("", TimeAdvance.OpeningHoldReason(layout, ops, signed, needsContract));
            Assert.True(TimeAdvance.SkipAllowed(day: 1, dayReady: true, openingDone: opened, settled: true));
        }
        finally
        {
            CeoLedger.Clear();
        }
    }

    [Fact]
    public void TimeAdvance_sleep_rate_is_the_top_of_the_sleep_curve()
    {
        // Harvest: 6× GameSpeed moved 1494 → 1494. Sleep runs the time machine on timeSpeedCurve.
        Assert.Equal(180f, TimeAdvance.SleepRate(new[] { 5f, 180f, 40f }));
        Assert.Equal(SleepSkip.MaxRate, TimeAdvance.SleepRate(new[] { 525600f }));
    }

    [Fact]
    public void TimeAdvance_sleep_rate_floors_crawl_curve_at_fallback()
    {
        // Harvest 18.2b.4c: Normal/crawl curve tops (1–5) logged rate below MinSoakRate.
        Assert.True(TimeAdvance.SleepRate(new[] { 1f, 5f }) >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.SleepRate(new[] { 15f }) >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.SleepRate(null) >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.SleepRate(new[] { 0f, float.NaN }) >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.SleepRate(new[] { SleepSkip.FallbackRate }) >= SleepSkip.FallbackRate);
    }

    [Fact]
    public void TimeAdvance_sleep_rate_floors_tip_fifteen_sec_day_to_wall_hwm()
    {
        // Harvest 18.2b.4a: Day 2+ wall ~15 s ⇒ effective ~96 min/s. Pin must make DayWallSec ≤ 13.
        Assert.Equal(13f, TimeAdvance.MaxDayWallSec);
        var tipCrawl = TimeAdvance.SleepRate(new[] { 40f, 96f, 72f });
        Assert.True(tipCrawl >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.DayWallSec(tipCrawl) <= TimeAdvance.MaxDayWallSec);
        Assert.True(TimeAdvance.SleepRate(new[] { 1f, 5f }) >= TimeAdvance.MinRateForWall);
        Assert.True(TimeAdvance.DayWallSec(TimeAdvance.SleepRate(new[] { 1f, 5f })) <= TimeAdvance.MaxDayWallSec);
    }

    [Fact]
    public void Chain_curve_sample_sleep_rate_wall_hwm_time_advanced()
    {
        // Chain: curve sample → SleepRate ≥ 60 → wall ≤ 13 → time.advanced
        var samples = new[] { 1f, 5f, 96f };
        var rate = TimeAdvance.SleepRate(samples);
        Assert.True(rate >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.DayWallSec(rate) <= TimeAdvance.MaxDayWallSec);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.RecordSynced(dir.FullName, 2, "start", "frame", rate);
            Assert.Contains("time.advanced ", line);
            Assert.Contains("span=365d", line);
            Assert.Contains(
                "rate=" + Math.Round(rate).ToString(System.Globalization.CultureInfo.InvariantCulture),
                line);
            Assert.True(Math.Round(rate) >= SleepSkip.FallbackRate);
            Assert.True(TimeAdvance.DayWallSec((float)Math.Round(rate)) <= TimeAdvance.MaxDayWallSec);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_day_wall_sec_locks_min_rate_and_zero_rate()
    {
        // Missing unit after 4c floor: MinRateForWall is exactly the HWM; rate 0 is infinite wall.
        Assert.Equal(TimeAdvance.MaxDayWallSec, TimeAdvance.DayWallSec(TimeAdvance.MinRateForWall));
        Assert.True(float.IsPositiveInfinity(TimeAdvance.DayWallSec(0f)));
        Assert.Equal(180f, TimeAdvance.SleepRate(new[] { 5f, 180f, 40f }));
    }

    [Fact]
    public void Chain_city_ready_skip_start_crawl_rate_time_advanced()
    {
        // Chain: city ready → SleepSkip start → crawl SleepRate → wall ≤ 13 → time.advanced
        var skip = new SleepSkip();
        var save = new object();
        var city = TimeAdvance.CityReady(loadFlag: false, screenUp: false);
        Assert.True(city);
        Assert.Equal("start", skip.Sync(city, save, allowed: true, running: false));
        var rate = TimeAdvance.SleepRate(new[] { 1f, 5f });
        Assert.True(rate >= SleepSkip.FallbackRate);
        Assert.True(TimeAdvance.DayWallSec(rate) <= TimeAdvance.MaxDayWallSec);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.RecordSynced(dir.FullName, 1, "start", "frame", rate);
            Assert.StartsWith("time.advanced version=" + LoadLog.Version, line);
            Assert.Contains("rate=" + Math.Round(rate).ToString(System.Globalization.CultureInfo.InvariantCulture), line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_a_not_ready_frame_holds_a_wanted_skip()
    {
        // Harvest: 1.17.6 logged time.stopped reason=frame on the frame after F6 turned it on.
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("hold", skip.Sync(sceneReady: false, save, allowed: true, running: false));
        Assert.True(skip.DesiredOn);
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: false, running: false));
        Assert.True(skip.DesiredOn);
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.Equal("hold", skip.Sync(sceneReady: false, save, allowed: true, running: true));
        Assert.True(skip.DesiredOn);
        Assert.True(skip.Started);
    }

    [Fact]
    public void TimeAdvance_f6_off_then_on_starts_the_skip_again()
    {
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.False(skip.Toggle());
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.True(skip.Toggle());
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
    }

    [Fact]
    public void TimeAdvance_AfterMachineStop_names_interrupted_vs_ended()
    {
        Assert.Equal("interrupted", TimeAdvance.AfterMachineStop(playerStopped: false));
        Assert.Equal("ended", TimeAdvance.AfterMachineStop(playerStopped: true));
    }

    [Fact]
    public void TimeAdvance_scene_interrupt_keeps_desired_on_and_cools_down_before_rearm()
    {
        // Harvest 18.2b.4b: layout/scene load stopped SkipTime; treating it as Esc
        // (DesiredOn=false) left the soak clock on Normal forever.
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.True(skip.DesiredOn);
        Assert.True(skip.Started);

        Assert.Equal("interrupted", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.True(skip.DesiredOn);
        Assert.False(skip.Started);

        // Cooldown + settle: not ready to rearm yet.
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0.1f));
        var readyAt = SleepSkip.RearmCooldownSec;
        for (var i = 0; i < SleepSkip.RearmSettleFrames - 1; i++)
        {
            Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: readyAt));
        }

        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: readyAt));
        Assert.True(skip.DesiredOn);
        Assert.True(skip.Started);
    }

    [Fact]
    public void TimeAdvance_interrupt_after_machine_ran_does_not_count_as_refusal()
    {
        // Missing unit: a clean mid-run stop (saw running) rearms; it is not a storm strike.
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: true, now: 1f));
        Assert.Equal("interrupted", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 2f));
        Assert.True(skip.DesiredOn);
        Assert.False(skip.BreakerOpen);

        var readyAt = 2f + SleepSkip.RearmCooldownSec;
        for (var i = 0; i < SleepSkip.RearmSettleFrames - 1; i++)
        {
            Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: readyAt));
        }

        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: readyAt));
        Assert.False(skip.BreakerOpen);
    }

    [Fact]
    public void TimeAdvance_immediate_refusal_storm_trips_breaker()
    {
        // Immediate stop after Start (never saw running) counts toward the storm window.
        var skip = new SleepSkip();
        var save = new object();
        var now = 0f;
        for (var i = 0; i < SleepSkip.StormLimit; i++)
        {
            Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: now));
            now += 0.05f;
            var action = skip.Sync(sceneReady: true, save, allowed: true, running: false, now: now);
            if (i < SleepSkip.StormLimit - 1)
            {
                Assert.Equal("interrupted", action);
                Assert.True(skip.DesiredOn);
                Assert.False(skip.BreakerOpen);
                now += SleepSkip.RearmCooldownSec + 0.1f;
                for (var s = 0; s < SleepSkip.RearmSettleFrames; s++)
                {
                    // allowed=false burns settle without starting the next SkipTime.
                    skip.Sync(sceneReady: true, save, allowed: false, running: false, now: now);
                }
            }
            else
            {
                Assert.Equal("storm", action);
                Assert.False(skip.DesiredOn);
                Assert.True(skip.BreakerOpen);
            }
        }

        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: now + 1f));
    }

    [Fact]
    public void TimeAdvance_player_stop_ends_desired_and_a_new_save_rearms_it()
    {
        // Winner: player Esc/F6 clears DesiredOn. A spontaneous machine stop is "interrupted".
        var skip = new SleepSkip();
        var first = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, first, allowed: true, running: false, now: 0f));
        Assert.Equal("interrupted", skip.Sync(sceneReady: true, first, allowed: true, running: false, now: 0.1f));
        Assert.True(skip.DesiredOn);
        skip.Stop();
        Assert.False(skip.DesiredOn);
        Assert.Equal("hold", skip.Sync(sceneReady: true, first, allowed: true, running: false, now: 1f));
        var second = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, second, allowed: true, running: false, now: 2f));
        Assert.True(skip.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_RecordRearmStorm_writes_time_rearm_storm()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-storm-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.RecordRearmStorm(dir.FullName, day: 2, count: SleepSkip.StormLimit);
            Assert.Equal(
                "time.rearm.storm version=" + LoadLog.Version
                    + " day=2 count=" + SleepSkip.StormLimit
                    + " windowSec=" + SleepSkip.StormWindowSec.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                    + " reason=immediate_stop_or_refusal",
                line);
            Assert.Equal(line, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)).TrimEnd());
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_SkipTime_start_scene_interrupt_cooldown_rearm_or_breaker()
    {
        // Chain: SkipTime start → scene interrupt → cooldown → rearm|breaker
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.Equal("interrupted", skip.Sync(sceneReady: false, save, allowed: true, running: false, now: 0f));
        Assert.True(skip.DesiredOn);
        Assert.Equal("hold", skip.Sync(sceneReady: false, save, allowed: true, running: false, now: 0.1f));

        var city = TimeAdvance.CityReady(loadFlag: false, screenUp: false);
        var now = SleepSkip.RearmCooldownSec;
        for (var i = 0; i < SleepSkip.RearmSettleFrames - 1; i++)
        {
            Assert.Equal("hold", skip.Sync(city, save, allowed: true, running: false, now: now));
        }

        Assert.Equal("start", skip.Sync(city, save, allowed: true, running: false, now: now));
        Assert.True(skip.DesiredOn);
        Assert.True(skip.Started);

        // Missing chain: interrupt then EscStops parks (DesiredOn off) — rearm never fights Esc.
        Assert.Equal("interrupted", skip.Sync(city, save, allowed: true, running: false, now: now + 0.05f));
        Assert.True(TimeAdvance.EscStops(escapeDown: true, skipping: true));
        skip.Stop();
        Assert.False(skip.DesiredOn);
        Assert.Equal("hold", skip.Sync(city, save, allowed: true, running: false, now: now + 10f));
    }

    [Fact]
    public void TimeAdvance_a_sleep_the_player_runs_is_not_our_skip()
    {
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: true));
        Assert.False(skip.Started);
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
    }

    [Fact]
    public void TimeAdvance_sleep_skip_chain_from_load_through_f6_and_esc()
    {
        // Chain: load screen up → city ready → day 1 ready → sleep-rate start → day roll holds → F6 off → F6 on → Esc ends
        var skip = new SleepSkip();
        var save = new object();
        var loading = TimeAdvance.CityReady(loadFlag: true, screenUp: true);
        var ready = TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day: 1);
        Assert.Equal("hold", skip.Sync(loading, save, ready, running: false));

        var city = TimeAdvance.CityReady(loadFlag: false, screenUp: false);
        var started = skip.Sync(city, save, ready, running: false);
        Assert.Equal("start", started);
        var rate = TimeAdvance.SleepRate(new[] { 10f, 240f, 90f });
        Assert.Equal(240f, rate);
        Assert.False(TimeAdvanceBridge.Defer(new TimeSkipPick(true, TimeAdvance.DaySpan, "Timemachine.TimeMachine.SkipTime")));
        Assert.Equal("hold", skip.Sync(city, save, ready, running: started == "start"));

        Assert.False(skip.Toggle());
        Assert.Equal("hold", skip.Sync(city, save, ready, running: false));
        Assert.True(skip.Toggle());
        var again = skip.Sync(city, save, ready, running: false);
        Assert.Equal("start", again);
        Assert.Equal("interrupted", skip.Sync(city, save, ready, running: false));
        Assert.True(skip.DesiredOn);
        skip.Stop();
        Assert.False(skip.DesiredOn);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = TimeAdvance.RecordSynced(dir.FullName, 1, again, "f6", rate);
            Assert.Equal(
                "time.advanced version=" + LoadLog.Version
                    + " day=1 span=365d rate=240 reason=f6 call=" + SleepSkip.Call,
                line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_RecordSynced_appends_repeated_same_day_transitions()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-time-" + Guid.NewGuid().ToString("N")));
        try
        {
            TimeAdvance.RecordSynced(dir.FullName, 5, "stop", "f6");
            TimeAdvance.RecordSynced(dir.FullName, 5, "start", "frame", 153f);
            TimeAdvance.RecordSynced(dir.FullName, 5, "stop", "f6");
            TimeAdvance.RecordSynced(dir.FullName, 5, "start", "frame", 153f);

            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));
            Assert.Equal(4, lines.Length);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void TimeAdvance_a_running_skip_keeps_the_delivery_day_and_esc_stops_it()
    {
        // Harvest: 1.17.22 days 57–60 moved the truck and opened rent and loan during SkipTime.
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping: false));
        Assert.False(TimeAdvance.MoveDelivery(replace: true, skipping: true));
        Assert.True(TimeAdvance.MoveDelivery(replace: true, skipping: false));
        Assert.False(TimeAdvance.MoveDelivery(replace: false, skipping: false));
        Assert.True(TimeAdvance.MoveDelivery(replace: true, skipping: true, stockShort: true));
        Assert.False(TimeAdvance.MoveDelivery(replace: true, skipping: true, stockShort: false));
        Assert.True(TimeAdvance.EscStops(escapeDown: true, skipping: true));
        Assert.False(TimeAdvance.EscStops(escapeDown: true, skipping: false));
        Assert.False(TimeAdvance.EscStops(escapeDown: false, skipping: true));
    }

    [Fact]
    public void TimeAdvance_leave_skip_alone_only_defers_clock_hostile_work()
    {
        // Harvest 18.2b.4d: cleaner stuttered under FF while per-frame business scanned.
        // LeaveSkipAlone must not pause hire/ops; only clock-hostile work yields.
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping: true, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping: true, clockHostile: false));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping: false, clockHostile: true));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping: false, clockHostile: false));
        Assert.Equal(3.0f, TimeAdvance.BusinessInterval);
        Assert.False(TimeAdvance.BusinessDue(now: 0.5f, nextAt: 3.0f));
        Assert.True(TimeAdvance.BusinessDue(now: 3.0f, nextAt: 3.0f));
        Assert.True(TimeAdvance.BusinessDue(now: 3.1f, nextAt: 3.0f));
        Assert.Equal(6.0f, TimeAdvance.BusinessNext(now: 3.0f), 3);
    }

    [Fact]
    public void Chain_skipping_leave_skip_alone_defers_hostile_only()
    {
        // Chain: skipping → LeaveSkipAlone → hostile deferred
        var skipping = true;
        Assert.True(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.False(TimeAdvance.MoveDelivery(replace: true, skipping));
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: false));
        Assert.True(TimeAdvance.BusinessDue(now: 3.0f, nextAt: 3.0f));
        Assert.False(TimeAdvance.BusinessDue(now: 1.0f, nextAt: TimeAdvance.BusinessNext(0f)));
        skipping = false;
        Assert.False(TimeAdvance.LeaveSkipAlone(skipping, clockHostile: true));
        Assert.True(TimeAdvance.MoveDelivery(replace: true, skipping));
    }

    [Fact]
    public void Chain_green_pull_holds_the_date_while_the_skip_runs_and_esc_stops()
    {
        // Chain: open days → green pull → skip holds the date → Esc stops
        var plan = Wholesaler.Cover(
            "ba:itemname_cheapgift",
            currentDay: 58,
            nextDeliveryDay: 64,
            new[]
            {
                new CoverSale(56, 77, open: true),
                new CoverSale(57, 68, open: true),
            },
            onHand: 152,
            fixtureCap: 250,
            stands: Wholesaler.RetailStands("ba:itemname_cheapgift"));
        Assert.True(plan.Replace);
        Assert.Equal(58, plan.NextDay);
        Assert.False(TimeAdvance.MoveDelivery(plan.Replace, skipping: true));
        Assert.True(TimeAdvance.MoveDelivery(plan.Replace, skipping: false));

        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.Equal("interrupted", skip.Sync(sceneReady: true, save, allowed: true, running: false));
        Assert.True(skip.DesiredOn);
        var now = SleepSkip.RearmCooldownSec + 0.1f;
        for (var i = 0; i < SleepSkip.RearmSettleFrames - 1; i++)
        {
            Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: now));
        }

        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: now));
        Assert.True(skip.DesiredOn);
    }

    [Fact]
    public void TimeAdvance_SkipWhilePaused_holds_then_unpause_allows_skip()
    {
        Assert.False(TimeAdvance.SkipWhilePaused(paused: true, allowed: true));
        Assert.True(TimeAdvance.SkipWhilePaused(paused: false, allowed: true));
        Assert.False(TimeAdvance.SkipWhilePaused(paused: false, allowed: false));
        Assert.False(TimeAdvance.SkipWhilePaused(paused: true, allowed: false));
    }

    [Fact]
    public void TimeAdvance_SkipWanted_ignores_autopilot_and_holds_while_paused()
    {
        Assert.True(TimeAdvance.SkipWanted(paused: false, readyToSkip: true));
        Assert.False(TimeAdvance.SkipWanted(paused: true, readyToSkip: true));
        Assert.False(TimeAdvance.SkipWanted(paused: false, readyToSkip: false));
    }

    [Fact]
    public void TimeAdvance_EscParks_when_desired_even_if_not_skipping()
    {
        // Harvest 18.2b.4f: EscStops required Skipping (Started&&Running). After a scene
        // interrupt DesiredOn stayed true in rearm-pending and Esc did nothing — rearm fought.
        Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: true));
        Assert.False(TimeAdvance.EscParks(escapeDown: true, desiredOn: false));
        Assert.False(TimeAdvance.EscParks(escapeDown: false, desiredOn: true));
        Assert.True(TimeAdvance.EscStops(escapeDown: true, skipping: true));
        Assert.False(TimeAdvance.EscStops(escapeDown: true, skipping: false));
    }

    [Fact]
    public void TimeAdvance_Esc_parks_sets_ParkedByUser_so_rearm_never_fights()
    {
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.Equal("interrupted", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0.1f));
        Assert.True(skip.DesiredOn);
        Assert.False(skip.ParkedByUser);

        Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: skip.DesiredOn));
        skip.Stop();
        Assert.True(skip.ParkedByUser);
        Assert.False(skip.DesiredOn);

        var readyAt = 0.1f + SleepSkip.RearmCooldownSec + 1f;
        for (var i = 0; i < SleepSkip.RearmSettleFrames + 2; i++)
        {
            Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: readyAt));
        }

        Assert.True(skip.ParkedByUser);
        Assert.False(skip.DesiredOn);
        Assert.False(skip.Started);
    }

    [Fact]
    public void TimeAdvance_day1_SkipAllowed_holds_until_intro_settled()
    {
        // Missing unit: when intro re-lands, day-1 also waits on introSettled (default true today).
        Assert.False(TimeAdvance.SkipAllowed(
            day: 1, dayReady: true, openingDone: true, settled: true, introSettled: false));
        Assert.True(TimeAdvance.SkipAllowed(
            day: 1, dayReady: true, openingDone: true, settled: true, introSettled: true));
        Assert.True(TimeAdvance.SkipAllowed(
            day: 2, dayReady: true, openingDone: false, settled: false, introSettled: false));
    }

    [Fact]
    public void TimeAdvance_ParkedByUser_clears_on_resume_and_new_save()
    {
        // Missing unit: park is sticky until the player resumes or a new save binds.
        var skip = new SleepSkip();
        var first = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, first, allowed: true, running: false, now: 0f));
        skip.Stop();
        Assert.True(skip.ParkedByUser);
        skip.Resume();
        Assert.False(skip.ParkedByUser);
        Assert.True(skip.DesiredOn);

        Assert.Equal("start", skip.Sync(sceneReady: true, first, allowed: true, running: false, now: 1f));
        skip.Stop();
        Assert.True(skip.ParkedByUser);
        var second = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, second, allowed: true, running: false, now: 2f));
        Assert.False(skip.ParkedByUser);
        Assert.True(skip.DesiredOn);
    }

    [Fact]
    public void Chain_Esc_ParkedByUser_soak_sales()
    {
        // Chain: Esc → ParkedByUser → soak sales
        // Soak keeps DesiredOn parked after Esc; Sync never rearms to fight the player.
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: true, now: 1f));
        Assert.True(skip.DesiredOn);

        Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: skip.DesiredOn));
        skip.Stop();
        Assert.True(skip.ParkedByUser);
        Assert.False(skip.DesiredOn);

        // Frames that would have rearmed after an interrupt stay hold — sales soak is player-parked.
        for (var t = 2f; t < 2f + SleepSkip.RearmCooldownSec + 2f; t += 0.25f)
        {
            Assert.Equal("hold", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: t));
        }

        Assert.True(skip.ParkedByUser);
        Assert.False(skip.Started);
    }

    [Fact]
    public void Chain_interrupt_then_Esc_parks_before_rearm()
    {
        // Missing chain: scene interrupt → EscParks while DesiredOn → ParkedByUser → no start after settle
        var skip = new SleepSkip();
        var save = new object();
        Assert.Equal("start", skip.Sync(sceneReady: true, save, allowed: true, running: false, now: 0f));
        Assert.Equal("interrupted", skip.Sync(sceneReady: false, save, allowed: true, running: false, now: 0.05f));
        Assert.True(skip.DesiredOn);
        Assert.False(TimeAdvance.EscStops(escapeDown: true, skipping: false));
        Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: skip.DesiredOn));
        skip.Stop();
        Assert.True(skip.ParkedByUser);

        var city = TimeAdvance.CityReady(loadFlag: false, screenUp: false);
        var now = SleepSkip.RearmCooldownSec + 1f;
        for (var i = 0; i < SleepSkip.RearmSettleFrames + 2; i++)
        {
            Assert.Equal("hold", skip.Sync(city, save, allowed: true, running: false, now: now));
        }

        Assert.True(skip.ParkedByUser);
        Assert.False(skip.DesiredOn);
        Assert.False(skip.Started);
    }
}
