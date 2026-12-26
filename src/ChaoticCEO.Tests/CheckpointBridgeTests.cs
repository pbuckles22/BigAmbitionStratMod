using System.Globalization;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class CheckpointBridgeTests
{
    [Fact]
    public void CheckpointWrite_names_join_then_save_and_restores_the_manual_slot()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run);
        var api = GameApi.Live();
        var write = CheckpointWrite.Apply(plan, api);

        Assert.True(plan.Write);
        Assert.True(write.Join);
        Assert.True(write.Save);
        Assert.False(write.Pause);
        Assert.Equal("SaveGameManager.JoinSaveGameThreads", write.JoinCall);
        Assert.Equal("SaveGameManager.Save", write.SaveCall);
        Assert.Equal(write.JoinCall, api.Call("checkpoint join"));
        Assert.Equal(write.SaveCall, api.Call("checkpoint save"));
        Assert.Equal("cp_01_gym1_ready", write.Name);
        Assert.True(write.RestoreSaveGameName);
        Assert.Equal("Friday Night", write.OriginalSaveGameName);
        Assert.Equal("write", write.Reason);
    }

    [Fact]
    public void CheckpointWrite_a_hold_plan_does_not_join_or_save()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var held = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: false,
            CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run);
        var write = CheckpointWrite.Apply(held, GameApi.Live());

        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.False(write.Pause);
        Assert.Equal("gate", write.Reason);
        Assert.Equal("", write.JoinCall);
        Assert.Equal("", write.SaveCall);
    }

    [Fact]
    public void CheckpointWrite_save_false_falls_back_to_manual_save_and_pause()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run);
        var write = CheckpointWrite.Apply(plan, GameApi.Live());
        var after = CheckpointWrite.AfterSave(write, saveReturned: false);

        Assert.True(write.Save);
        Assert.False(after.Saved);
        Assert.True(after.Pause);
        Assert.Equal("manual_save_required", after.Reason);
        Assert.True(after.RestoreSaveGameName);
        Assert.Equal("Friday Night", after.OriginalSaveGameName);
        Assert.False(run.AlreadySaved(CheckpointPolicy.Cp01));
    }

    [Fact]
    public void CheckpointWrite_records_saved_ready_skipped_and_paused_lines()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cp-" + Guid.NewGuid().ToString("N")));
        try
        {
            var saved = CheckpointWrite.RecordSaved(dir.FullName, CheckpointPolicy.Cp01, day: 4, cash: 3680.6m, elapsedMs: 120);
            var ready = CheckpointWrite.RecordReady(dir.FullName, CheckpointPolicy.Cp01, day: 4);
            var skipped = CheckpointWrite.RecordSkipped(dir.FullName, CheckpointPolicy.Cp01, "disabled");
            var paused = CheckpointWrite.RecordPaused(dir.FullName, CheckpointPolicy.Cp01);
            var again = CheckpointWrite.RecordSaved(dir.FullName, CheckpointPolicy.Cp01, day: 4, cash: 3680.6m, elapsedMs: 120);

            Assert.Equal(
                "checkpoint.saved version=" + LoadLog.Version
                    + " name=cp_01_gym1_ready day=4 cash=3680.6 elapsedMs=120",
                saved);
            Assert.Equal(
                "checkpoint.ready version=" + LoadLog.Version
                    + " name=cp_01_gym1_ready day=4 action=manual_save_required",
                ready);
            Assert.Equal(
                "checkpoint.skipped version=" + LoadLog.Version
                    + " name=cp_01_gym1_ready reason=disabled",
                skipped);
            Assert.Equal(
                "autopilot.paused version=" + LoadLog.Version
                    + " reason=checkpoint name=cp_01_gym1_ready",
                paused);
            Assert.Equal(saved, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("checkpoint.saved ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void CheckpointCfg_stays_off_until_checkpoints_on_or_pause()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cfg-" + Guid.NewGuid().ToString("N")));
        try
        {
            var missing = CheckpointCfg.Read(dir.FullName);
            Assert.False(missing.CheckpointsOn);
            Assert.False(missing.PauseForManualSave);

            Directory.CreateDirectory(Path.Combine(dir.FullName, LoadLog.ModId));
            LoadLog.WriteAllText(CheckpointCfg.Path(dir.FullName), "checkpoints=on" + Environment.NewLine);
            var on = CheckpointCfg.Read(dir.FullName);
            Assert.True(on.CheckpointsOn);
            Assert.False(on.PauseForManualSave);
            Assert.Equal(CheckpointMode.AutoSave, CheckpointPolicy.ResolveMode(on.CheckpointsOn, soakHarness: false, on.PauseForManualSave));

            LoadLog.WriteAllText(CheckpointCfg.Path(dir.FullName), "checkpoints=pause" + Environment.NewLine);
            var pause = CheckpointCfg.Read(dir.FullName);
            Assert.True(pause.CheckpointsOn);
            Assert.True(pause.PauseForManualSave);
            Assert.Equal(CheckpointMode.PauseForManualSave, CheckpointPolicy.ResolveMode(pause.CheckpointsOn, soakHarness: false, pause.PauseForManualSave));

            LoadLog.WriteAllText(CheckpointCfg.Path(dir.FullName), "checkpoints=off" + Environment.NewLine);
            var off = CheckpointCfg.Read(dir.FullName);
            Assert.False(off.CheckpointsOn);
            Assert.Equal(CheckpointMode.Off, CheckpointPolicy.ResolveMode(off.CheckpointsOn, soakHarness: false, off.PauseForManualSave));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void CheckpointWrite_already_saved_does_not_join_or_save()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        run.MarkSaved(CheckpointPolicy.Cp01);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run);
        var write = CheckpointWrite.Apply(plan, GameApi.Live());

        Assert.False(plan.Write);
        Assert.Equal("already_saved", plan.Reason);
        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.False(write.Pause);
        Assert.Equal("already_saved", write.Reason);
    }

    [Fact]
    public void CheckpointWrite_pause_mode_asks_for_a_manual_save_and_does_not_save()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.PauseForManualSave,
            currentSaveGameName: "Friday Night",
            run);
        var write = CheckpointWrite.Apply(plan, GameApi.Live());

        Assert.False(plan.Write);
        Assert.True(plan.Pause);
        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.True(write.Pause);
        Assert.Equal("manual_save_required", write.Reason);
        Assert.False(run.AlreadySaved(CheckpointPolicy.Cp01));
    }

    [Fact]
    public void Chain_save_plan_thread_join_save_checkpoint_saved()
    {
        // Chain: save plan → thread join → Save → checkpoint.saved
        // Winner when Save returns true: checkpoint.saved. The manual slot stays Friday Night.
        var mode = CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: false);
        Assert.Equal(CheckpointMode.AutoSave, mode);

        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.True(plan.Write);
        Assert.Equal("cp_01_gym1_ready", plan.Name);
        Assert.True(plan.RestoreSaveGameName);
        Assert.Equal("Friday Night", plan.OriginalSaveGameName);

        var api = GameApi.Live();
        var write = CheckpointWrite.Apply(plan, api);
        Assert.True(write.Join);
        Assert.Equal("SaveGameManager.JoinSaveGameThreads", write.JoinCall);
        Assert.True(write.Save);
        Assert.Equal("SaveGameManager.Save", write.SaveCall);

        var after = CheckpointWrite.AfterSave(write, saveReturned: true);
        Assert.True(after.Saved);
        Assert.False(after.Pause);
        Assert.Equal("write", after.Reason);
        Assert.True(after.RestoreSaveGameName);
        Assert.Equal("Friday Night", after.OriginalSaveGameName);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cp-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = CheckpointWrite.RecordSaved(
                dir.FullName,
                after.Name,
                day: 4,
                cash: 3680.6m,
                elapsedMs: 88);
            Assert.Equal(
                "checkpoint.saved version=" + LoadLog.Version
                    + " name=cp_01_gym1_ready day=4 cash="
                    + 3680.6m.ToString(CultureInfo.InvariantCulture)
                    + " elapsedMs=88",
                line);
            run.MarkSaved(after.Name);
            Assert.True(run.AlreadySaved(CheckpointPolicy.Cp01));

            var repeat = CheckpointPolicy.Plan(
                CheckpointPolicy.Cp01,
                gateTrue: true,
                mode,
                currentSaveGameName: "Friday Night",
                run);
            var held = CheckpointWrite.Apply(repeat, api);
            Assert.False(repeat.Write);
            Assert.Equal("already_saved", repeat.Reason);
            Assert.False(held.Save);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_save_plan_save_false_ready_then_autopilot_paused()
    {
        // Chain: save plan → thread join → Save → checkpoint.saved
        // Winner when Save returns false: manual_save_required. The run is not marked saved.
        var mode = CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: false);
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        var api = GameApi.Live();
        var write = CheckpointWrite.Apply(plan, api);
        Assert.True(write.Join);
        Assert.Equal("SaveGameManager.JoinSaveGameThreads", write.JoinCall);
        Assert.True(write.Save);
        Assert.Equal("SaveGameManager.Save", write.SaveCall);

        var after = CheckpointWrite.AfterSave(write, saveReturned: false);
        Assert.False(after.Saved);
        Assert.True(after.Pause);
        Assert.Equal("manual_save_required", after.Reason);
        Assert.True(after.RestoreSaveGameName);
        Assert.Equal("Friday Night", after.OriginalSaveGameName);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cp-false-" + Guid.NewGuid().ToString("N")));
        try
        {
            var ready = CheckpointWrite.RecordReady(dir.FullName, after.Name, day: 4);
            var paused = CheckpointWrite.RecordPaused(dir.FullName, after.Name);
            Assert.Contains("checkpoint.ready ", ready);
            Assert.Contains("action=manual_save_required", ready);
            Assert.Contains("autopilot.paused ", paused);
            Assert.Contains("reason=checkpoint", paused);
            Assert.False(run.AlreadySaved(CheckpointPolicy.Cp01));
            Assert.DoesNotContain("checkpoint.saved ", LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_save_plan_pause_ready_then_autopilot_paused()
    {
        // Chain: save plan → thread join → Save → checkpoint.saved
        // Winner when pause mode is on: manual_save_required. Save is not called.
        var mode = CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: true);
        Assert.Equal(CheckpointMode.PauseForManualSave, mode);

        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        var write = CheckpointWrite.Apply(plan, GameApi.Live());
        Assert.False(write.Save);
        Assert.True(write.Pause);
        Assert.Equal("manual_save_required", write.Reason);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-cp-pause-" + Guid.NewGuid().ToString("N")));
        try
        {
            var ready = CheckpointWrite.RecordReady(dir.FullName, write.Name, day: 4);
            var paused = CheckpointWrite.RecordPaused(dir.FullName, write.Name);
            Assert.Contains("checkpoint.ready ", ready);
            Assert.Contains("action=manual_save_required", ready);
            Assert.Equal(
                "autopilot.paused version=" + LoadLog.Version + " reason=checkpoint name=cp_01_gym1_ready",
                paused);
            Assert.False(run.AlreadySaved(CheckpointPolicy.Cp01));
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName));
            Assert.DoesNotContain("checkpoint.saved ", text);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
