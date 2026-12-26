using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class CheckpointPolicyTests
{
    [Fact]
    public void CheckpointPolicy_names_the_six_reserved_checkpoint_ids()
    {
        Assert.Equal(
            new[]
            {
                "cp_01_gym1_ready",
                "cp_02_stage1_cap",
                "cp_03_hq_office",
                "cp_04_wh_retail",
                "cp_05_warchest",
                "cp_06_pre_huang",
            },
            CheckpointPolicy.Names);
        Assert.True(CheckpointPolicy.IsSafeName("cp_01_gym1_ready"));
        Assert.True(CheckpointPolicy.IsSafeName("cp_06_pre_huang"));
        Assert.False(CheckpointPolicy.IsSafeName("My Manual Save"));
        Assert.False(CheckpointPolicy.IsSafeName("cp_01"));
        Assert.False(CheckpointPolicy.IsSafeName("Recover Midnight"));
        Assert.True(CheckpointPolicy.IsRecoverName("Recover Midnight"));
        Assert.True(CheckpointPolicy.IsRecoverName("Recover #0"));
        Assert.True(CheckpointPolicy.IsRecoverName("Recover #1"));
        Assert.False(CheckpointPolicy.IsRecoverName("cp_03_hq_office"));
        Assert.False(CheckpointPolicy.IsRecoverName("Friday Night"));
    }

    [Fact]
    public void CheckpointPolicy_game_api_records_save_join_and_the_name_mutation()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("SaveGameManager.Save(SaveType saveType, string saveGameName = null, string characterFolder = null)", note);
        Assert.Contains("JoinSaveGameThreads()", note);
        Assert.Contains("assigns** `SaveGameManager.Current.SaveGameName`", note);
        Assert.Contains("TimeMachine.isRunning", note);
        Assert.Contains("CheckpointBridge", note);
        Assert.DoesNotContain("The mod still does not save.", note);
        Assert.DoesNotContain("| checkpoint save | **10.5-cp.1** |", note);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }

    [Fact]
    public void CheckpointPolicy_stays_off_until_config_or_the_soak_harness_arms_it()
    {
        Assert.Equal(CheckpointMode.Off, CheckpointPolicy.ResolveMode(checkpointsOn: false, soakHarness: false, pauseForManualSave: false));
        Assert.Equal(CheckpointMode.AutoSave, CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: false));
        Assert.Equal(CheckpointMode.AutoSave, CheckpointPolicy.ResolveMode(checkpointsOn: false, soakHarness: true, pauseForManualSave: false));
        Assert.Equal(CheckpointMode.PauseForManualSave, CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: true));
        Assert.Equal(CheckpointMode.PauseForManualSave, CheckpointPolicy.ResolveMode(checkpointsOn: false, soakHarness: true, pauseForManualSave: true));
        Assert.Equal(CheckpointMode.Off, CheckpointPolicy.ResolveMode(checkpointsOn: false, soakHarness: false, pauseForManualSave: true));
    }

    [Fact]
    public void CheckpointPolicy_writes_once_per_character_run_and_restores_a_manual_save_name()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var first = CheckpointPolicy.Plan(
            checkpointName: CheckpointPolicy.Cp01,
            gateTrue: true,
            mode: CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run: run);

        Assert.True(first.Write);
        Assert.False(first.Pause);
        Assert.Equal("cp_01_gym1_ready", first.Name);
        Assert.Equal("write", first.Reason);
        Assert.True(first.RestoreSaveGameName);
        Assert.Equal("Friday Night", first.OriginalSaveGameName);

        run.MarkSaved(first.Name);
        var again = CheckpointPolicy.Plan(
            checkpointName: CheckpointPolicy.Cp01,
            gateTrue: true,
            mode: CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run: run);

        Assert.False(again.Write);
        Assert.Equal("already_saved", again.Reason);
    }

    [Fact]
    public void CheckpointPolicy_refuses_an_unsafe_name_and_a_closed_gate()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var unsafeName = CheckpointPolicy.Plan(
            checkpointName: "Friday Night",
            gateTrue: true,
            mode: CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run: run);
        var closed = CheckpointPolicy.Plan(
            checkpointName: CheckpointPolicy.Cp02,
            gateTrue: false,
            mode: CheckpointMode.AutoSave,
            currentSaveGameName: "Friday Night",
            run: run);
        var off = CheckpointPolicy.Plan(
            checkpointName: CheckpointPolicy.Cp02,
            gateTrue: true,
            mode: CheckpointMode.Off,
            currentSaveGameName: "Friday Night",
            run: run);

        Assert.False(unsafeName.Write);
        Assert.Equal("unsafe_name", unsafeName.Reason);
        Assert.False(closed.Write);
        Assert.Equal("gate", closed.Reason);
        Assert.False(off.Write);
        Assert.Equal("disabled", off.Reason);
    }

    [Fact]
    public void CheckpointPolicy_pause_mode_asks_for_a_manual_save_and_does_not_write()
    {
        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            checkpointName: CheckpointPolicy.Cp03,
            gateTrue: true,
            mode: CheckpointMode.PauseForManualSave,
            currentSaveGameName: "Friday Night",
            run: run);

        Assert.False(plan.Write);
        Assert.True(plan.Pause);
        Assert.Equal("manual_save_required", plan.Reason);
        Assert.Equal("cp_03_hq_office", plan.Name);
    }

    [Fact]
    public void CheckpointPolicy_a_new_character_or_run_start_can_mint_the_same_id()
    {
        var firstRun = new CheckpointRun("char-a", runStartDay: 1);
        firstRun.MarkSaved(CheckpointPolicy.Cp01);

        var otherCharacter = new CheckpointRun("char-b", runStartDay: 1);
        var otherStart = new CheckpointRun("char-a", runStartDay: 8);

        var characterPlan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.AutoSave,
            "Friday Night",
            otherCharacter);
        var startPlan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            CheckpointMode.AutoSave,
            "Friday Night",
            otherStart);

        Assert.True(characterPlan.Write);
        Assert.True(startPlan.Write);
        Assert.Equal("char-b", otherCharacter.CharacterId);
        Assert.Equal(8, otherStart.RunStartDay);
    }

    [Fact]
    public void Chain_milestone_gate_policy_save_plan_once()
    {
        // Chain: milestone gate → policy → save plan (once)
        // Winner when the gate is true and the id was already saved: already_saved.
        var mode = CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: false, pauseForManualSave: false);
        Assert.Equal(CheckpointMode.AutoSave, mode);

        var run = new CheckpointRun("char-a", runStartDay: 1);
        var held = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: false,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.False(held.Write);
        Assert.Equal("gate", held.Reason);

        var first = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.True(first.Write);
        Assert.Equal("cp_01_gym1_ready", first.Name);
        Assert.True(first.RestoreSaveGameName);
        Assert.Equal("Friday Night", first.OriginalSaveGameName);
        run.MarkSaved(first.Name);

        var secondGate = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp02,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.True(secondGate.Write);
        Assert.Equal("cp_02_stage1_cap", secondGate.Name);
        run.MarkSaved(secondGate.Name);

        var repeat = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp01,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.False(repeat.Write);
        Assert.Equal("already_saved", repeat.Reason);
        Assert.Equal(new HashSet<string> { "cp_01_gym1_ready", "cp_02_stage1_cap" }, run.SavedNames);
    }

    [Fact]
    public void Chain_milestone_gate_policy_pause_plan_does_not_write()
    {
        // Chain: milestone gate → policy → save plan (once)
        // Winner when pause mode and the gate are both true: manual_save_required.
        var mode = CheckpointPolicy.ResolveMode(checkpointsOn: true, soakHarness: true, pauseForManualSave: true);
        Assert.Equal(CheckpointMode.PauseForManualSave, mode);

        var run = new CheckpointRun("char-a", runStartDay: 1);
        var plan = CheckpointPolicy.Plan(
            CheckpointPolicy.Cp03,
            gateTrue: true,
            mode,
            currentSaveGameName: "Friday Night",
            run);
        Assert.False(plan.Write);
        Assert.True(plan.Pause);
        Assert.Equal("manual_save_required", plan.Reason);
        Assert.False(run.AlreadySaved(CheckpointPolicy.Cp03));
    }
}
