using System;
using System.Collections.Generic;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class CheckpointDayTests
{
    [Fact]
    public void CheckpointGate_cp01_true_when_gym1_ready_three_open_days()
    {
        var world = World(gym1Ready: true, gym1ReadyOpenDays: 3);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp01, world));
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp01, World(gym1Ready: true, gym1ReadyOpenDays: 2)));
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp01, World(gym1Ready: false, gym1ReadyOpenDays: 3)));
    }

    [Fact]
    public void CheckpointGate_cp02_true_when_stage1_cap_healthy_and_no_bare_lots()
    {
        var ready = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp02, ready));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp02,
            World(gymCount: 3, allGymsReady: true, bareLots: 1)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp02,
            World(gymCount: 2, allGymsReady: true, bareLots: 0)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp02,
            World(gymCount: 3, allGymsReady: false, bareLots: 0)));
    }

    [Fact]
    public void CheckpointGate_cp03_true_when_hq_staffed_and_law_firm_ready()
    {
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp03,
            World(hqStaffed: true, lawFirmReady: true)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp03,
            World(hqStaffed: false, lawFirmReady: true)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp03,
            World(hqStaffed: true, lawFirmReady: false)));
    }

    [Fact]
    public void CheckpointGate_cp04_cp05_cp06_follow_their_phase_facts()
    {
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp04, World()));
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp04,
            World(warehouseReady: true, importerBound: true, retailFlagshipReady: true)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp04,
            World(warehouseReady: true, importerBound: true, retailFlagshipReady: false)));

        Assert.True(CheckpointReady.Warehouse(fitted: true, supplied: true));
        Assert.False(CheckpointReady.Warehouse(fitted: true, supplied: false));
        Assert.False(CheckpointReady.Warehouse(fitted: false, supplied: true));
        Assert.True(CheckpointReady.Flagship(fitted: true, healthReady: true));
        Assert.False(CheckpointReady.Flagship(fitted: true, healthReady: false));
        Assert.False(CheckpointReady.Flagship(fitted: false, healthReady: true));

        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp05, World()));
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp05,
            World(factoriesRunning: true, goldInsurance: true, warChestReady: true)));

        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp06, World()));
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp06,
            World(rivalsDefeated: 3, midtownStores: 2)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp06,
            World(rivalsDefeated: 3, midtownStores: 3)));
        Assert.False(CheckpointGate.Open(
            CheckpointPolicy.Cp06,
            World(rivalsDefeated: 2, midtownStores: 1)));
    }

    [Fact]
    public void CheckpointDay_stays_off_without_config_or_the_soak_harness()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        var plans = CheckpointBridge.TryDayEnd(
            dir.Path,
            day: 8,
            World(gym1Ready: true, gym1ReadyOpenDays: 3));

        Assert.Single(plans);
        Assert.False(plans[0].Write);
        Assert.Equal("disabled", plans[0].Reason);
        Assert.Equal(CheckpointPolicy.Cp01, plans[0].Name);
        var log = ReadLog(dir.Path);
        Assert.Contains("checkpoint.skipped ", log);
        Assert.Contains("reason=disabled", log);
        Assert.DoesNotContain("checkpoint.saved ", log);
    }

    [Fact]
    public void CheckpointDay_soak_harness_arms_without_checkpoints_on()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        Directory.CreateDirectory(Path.Combine(dir.Path, LoadLog.ModId));
        LoadLog.WriteAllText(CheckpointSoak.Path(dir.Path), "soak" + Environment.NewLine);

        Assert.True(CheckpointSoak.Armed(dir.Path));
        var plans = CheckpointBridge.TryDayEnd(
            dir.Path,
            day: 8,
            World(gym1Ready: true, gym1ReadyOpenDays: 3));

        Assert.Single(plans);
        Assert.True(plans[0].Write);
        Assert.Equal(CheckpointPolicy.Cp01, plans[0].Name);
        Assert.Equal("write", plans[0].Reason);
        Assert.Equal("Friday Night", plans[0].OriginalSaveGameName);
    }

    [Fact]
    public void CheckpointFiles_lists_existing_safe_hsg_names()
    {
        using var dir = new TempLog();
        LoadLog.WriteAllText(Path.Combine(dir.Path, "cp_03_hq_office.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(dir.Path, "cp_01_gym1_ready.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(dir.Path, "Friday Night.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(dir.Path, "cp_99_unknown.hsg"), "save");

        var names = CheckpointFiles.NamesIn(dir.Path);
        Assert.Equal(
            new[] { CheckpointPolicy.Cp01, CheckpointPolicy.Cp03 },
            names);
        Assert.True(CheckpointFiles.Exists(dir.Path, CheckpointPolicy.Cp03));
        Assert.False(CheckpointFiles.Exists(dir.Path, CheckpointPolicy.Cp02));
        Assert.False(CheckpointFiles.Exists(dir.Path, "Friday Night"));
    }

    [Fact]
    public void CheckpointDay_load_of_existing_cp03_skips_rewrite()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            currentSaveGameName: CheckpointPolicy.Cp03,
            existingCheckpoints: new[]
            {
                CheckpointPolicy.Cp01,
                CheckpointPolicy.Cp02,
                CheckpointPolicy.Cp03,
            });

        var plans = CheckpointBridge.TryDayEnd(dir.Path, day: 1130, world);
        Assert.Equal(3, plans.Count);
        Assert.All(plans, plan => Assert.False(plan.Write));
        Assert.All(plans, plan => Assert.Equal("already_saved", plan.Reason));
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
    }

    [Fact]
    public void CheckpointDay_loaded_cp03_name_skips_rewrite_without_listed_files()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            currentSaveGameName: CheckpointPolicy.Cp03);

        var plans = CheckpointBridge.TryDayEnd(dir.Path, day: 1130, world);
        Assert.Equal(3, plans.Count);
        Assert.True(plans[0].Write);
        Assert.True(plans[1].Write);
        Assert.False(plans[2].Write);
        Assert.Equal("already_saved", plans[2].Reason);
    }

    [Fact]
    public void CheckpointDay_existing_cp_file_is_never_rewritten_in_place()
    {
        // Live dirtying: a later Continue/new-game day-end must not replace an existing cp_*.hsg.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            currentSaveGameName: "Friday Night",
            existingCheckpoints: new[] { CheckpointPolicy.Cp01 });

        var plans = CheckpointBridge.TryDayEnd(dir.Path, day: 8, world);
        Assert.Single(plans);
        Assert.False(plans[0].Write);
        Assert.Equal("already_saved", plans[0].Reason);
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
    }

    [Fact]
    public void CheckpointDay_new_game_writes_when_no_cp_file_exists()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            currentSaveGameName: "Friday Night");

        var plans = CheckpointBridge.TryDayEnd(dir.Path, day: 8, world);
        Assert.Single(plans);
        Assert.True(plans[0].Write);
        Assert.Equal("write", plans[0].Reason);
    }

    [Fact]
    public void CheckpointDay_recover_midnight_skips_rewrite_when_cp_files_exist()
    {
        // Live 1.25.15: Jeri Lacy cp_02 and cp_03 rewritten to day 39 after a Recover load.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            currentSaveGameName: "Recover Midnight",
            existingCheckpoints: new[]
            {
                CheckpointPolicy.Cp01,
                CheckpointPolicy.Cp02,
                CheckpointPolicy.Cp03,
            });

        var plans = CheckpointBridge.TryDayEnd(dir.Path, day: 39, world);
        Assert.Equal(3, plans.Count);
        Assert.All(plans, plan => Assert.False(plan.Write));
        Assert.All(plans, plan => Assert.Equal("already_saved", plan.Reason));
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
    }

    [Fact]
    public void Chain_checkpoint_load_existing_files_then_already_saved()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge → checkpoint load → existing cp_*.hsg → already_saved
        // Winner when the loaded save is cp_03_hq_office and those files already exist: already_saved.
        using var saves = new TempLog();
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_01_gym1_ready.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_02_stage1_cap.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_03_hq_office.hsg"), "save");
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var existing = CheckpointFiles.NamesIn(saves.Path);
        Assert.Equal(
            new[] { CheckpointPolicy.Cp01, CheckpointPolicy.Cp02, CheckpointPolicy.Cp03 },
            existing);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            cash: 3680.6m,
            currentSaveGameName: CheckpointPolicy.Cp03,
            existingCheckpoints: existing);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp03, world));

        var day = WinRun.Day(
            dir.Path,
            1130,
            netWorth: 40_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(1130, 40_000m, 40_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Equal(3, day.Checkpoints.Count);
        Assert.All(day.Checkpoints, plan => Assert.False(plan.Write));
        Assert.All(day.Checkpoints, plan => Assert.Equal("already_saved", plan.Reason));
        var write = CheckpointWrite.Apply(day.Checkpoints[2], GameApi.Live());
        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
        Assert.True(CheckpointBridge.OfficeCheckpointReady(CheckpointPolicy.Cp03));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(
            CheckpointBridge.OfficeCheckpointReady(CheckpointPolicy.Cp03)));
    }

    [Fact]
    public void Chain_recover_midnight_existing_files_then_already_saved()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge → Recover Midnight load → existing cp_*.hsg → already_saved
        // Winner when the loaded save is Recover Midnight and those files already exist: already_saved.
        using var saves = new TempLog();
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_01_gym1_ready.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_02_stage1_cap.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_03_hq_office.hsg"), "save");
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var existing = CheckpointFiles.NamesIn(saves.Path);
        Assert.Equal(
            new[] { CheckpointPolicy.Cp01, CheckpointPolicy.Cp02, CheckpointPolicy.Cp03 },
            existing);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            cash: 3680.6m,
            currentSaveGameName: "Recover Midnight",
            existingCheckpoints: existing);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp03, world));

        var day = WinRun.Day(
            dir.Path,
            39,
            netWorth: 40_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(39, 40_000m, 40_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Equal(3, day.Checkpoints.Count);
        Assert.All(day.Checkpoints, plan => Assert.False(plan.Write));
        Assert.All(day.Checkpoints, plan => Assert.Equal("already_saved", plan.Reason));
        var write = CheckpointWrite.Apply(day.Checkpoints[2], GameApi.Live());
        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
    }

    [Fact]
    public void Chain_manual_continue_existing_files_then_already_saved()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge → Friday Night continue → existing cp_*.hsg → already_saved
        // Winner when the loaded save is a manual name and those files already exist: already_saved.
        using var saves = new TempLog();
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_01_gym1_ready.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_02_stage1_cap.hsg"), "save");
        LoadLog.WriteAllText(Path.Combine(saves.Path, "cp_03_hq_office.hsg"), "save");
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var existing = CheckpointFiles.NamesIn(saves.Path);
        Assert.Equal(
            new[] { CheckpointPolicy.Cp01, CheckpointPolicy.Cp02, CheckpointPolicy.Cp03 },
            existing);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            cash: 3680.6m,
            currentSaveGameName: "Friday Night",
            existingCheckpoints: existing);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp03, world));

        var day = WinRun.Day(
            dir.Path,
            39,
            netWorth: 40_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(39, 40_000m, 40_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Equal(3, day.Checkpoints.Count);
        Assert.All(day.Checkpoints, plan => Assert.False(plan.Write));
        Assert.All(day.Checkpoints, plan => Assert.Equal("already_saved", plan.Reason));
        var write = CheckpointWrite.Apply(day.Checkpoints[2], GameApi.Live());
        Assert.False(write.Join);
        Assert.False(write.Save);
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
    }

    [Fact]
    public void Chain_new_game_holds_warehouse_until_cp03_office_checkpoint()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → warehouse rent
        // Winner before cp_03 exists: hold. A Friday Night run must not daytime-rent first.
        CheckpointBridge.Reset();
        Assert.False(CheckpointBridge.OfficeCheckpointReady("Friday Night"));
        Assert.False(WarehouseRent.AfterOfficeCheckpoint(
            CheckpointBridge.OfficeCheckpointReady("Friday Night")));
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.True(CheckpointBridge.OfficeCheckpointReady(CheckpointPolicy.Cp03));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(
            CheckpointBridge.OfficeCheckpointReady(CheckpointPolicy.Cp03)));
    }

    [Fact]
    public void CheckpointDay_mints_once_then_skips_already_saved()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var world = World(gym1Ready: true, gym1ReadyOpenDays: 3);
        var first = CheckpointBridge.TryDayEnd(dir.Path, day: 8, world);
        Assert.True(first[0].Write);

        CheckpointBridge.NoteSaved(CheckpointPolicy.Cp01);
        var again = CheckpointBridge.TryDayEnd(dir.Path, day: 9, world);
        Assert.False(again[0].Write);
        Assert.Equal("already_saved", again[0].Reason);
        Assert.Contains("reason=already_saved", ReadLog(dir.Path));
    }

    [Fact]
    public void CheckpointDay_closed_gate_returns_no_plan()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        var plans = CheckpointBridge.TryDayEnd(
            dir.Path,
            day: 4,
            World(gym1Ready: true, gym1ReadyOpenDays: 2));

        Assert.Empty(plans);
        Assert.DoesNotContain("checkpoint.saved ", ReadLog(dir.Path));
        Assert.DoesNotContain("checkpoint.skipped ", ReadLog(dir.Path));
    }

    [Fact]
    public void WinRun_day_end_asks_checkpoint_bridge_when_the_milestone_is_true()
    {
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var day = WinRun.Day(
            dir.Path,
            8,
            netWorth: 20_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(8, 20_000m, 20_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: World(gym1Ready: true, gym1ReadyOpenDays: 3, cash: 3680.6m));

        Assert.True(day.Loop.Ran);
        Assert.Single(day.Checkpoints);
        Assert.Equal(CheckpointPolicy.Cp01, day.Checkpoints[0].Name);
        Assert.True(day.Checkpoints[0].Write);
        Assert.Equal("write", day.Checkpoints[0].Reason);
    }

    [Fact]
    public void Chain_winrun_day_end_milestone_true_checkpoint_bridge()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge
        // Winner when gym1 is Ready for 3 open days and checkpoints=on: write cp_01_gym1_ready.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        WriteCheckpointsOn(dir.Path);
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var world = World(gym1Ready: true, gym1ReadyOpenDays: 3, cash: 3680.6m);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp01, world));
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp02, world));

        var day = WinRun.Day(
            dir.Path,
            8,
            netWorth: 20_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(8, 20_000m, 20_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Single(day.Checkpoints);
        var plan = day.Checkpoints[0];
        Assert.Equal("cp_01_gym1_ready", plan.Name);
        Assert.True(plan.Write);
        Assert.True(plan.RestoreSaveGameName);
        Assert.Equal("Friday Night", plan.OriginalSaveGameName);

        var write = CheckpointWrite.Apply(plan, GameApi.Live());
        Assert.True(write.Join);
        Assert.Equal("SaveGameManager.JoinSaveGameThreads", write.JoinCall);
        Assert.True(write.Save);
        Assert.Equal("SaveGameManager.Save", write.SaveCall);

        var after = CheckpointWrite.AfterSave(write, saveReturned: true);
        Assert.True(after.Saved);
        var line = CheckpointWrite.RecordSaved(dir.Path, after.Name, day: 8, cash: 3680.6m, elapsedMs: 40);
        Assert.Equal(
            "checkpoint.saved version=" + LoadLog.Version
                + " name=cp_01_gym1_ready day=8 cash=3680.6 elapsedMs=40",
            line);
        CheckpointBridge.NoteSaved(after.Name);

        var repeat = WinRun.Day(
            dir.Path,
            9,
            netWorth: 21_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(9, 21_000m, 21_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);
        Assert.Single(repeat.Checkpoints);
        Assert.False(repeat.Checkpoints[0].Write);
        Assert.Equal("already_saved", repeat.Checkpoints[0].Reason);
    }

    [Fact]
    public void Chain_winrun_day_end_soak_harness_mints_cp03_when_office_ready()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge
        // Winner when the soak harness is armed and HQ plus the Law Firm are ready: write cp_03_hq_office.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        Directory.CreateDirectory(Path.Combine(dir.Path, LoadLog.ModId));
        LoadLog.WriteAllText(CheckpointSoak.Path(dir.Path), "soak" + Environment.NewLine);
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            cash: 3680.6m);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp01, world));
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp02, world));
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp03, world));
        Assert.True(CheckpointSoak.Armed(dir.Path));

        var day = WinRun.Day(
            dir.Path,
            23,
            netWorth: 40_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(23, 40_000m, 40_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Equal(3, day.Checkpoints.Count);
        Assert.Equal(CheckpointPolicy.Cp01, day.Checkpoints[0].Name);
        Assert.Equal(CheckpointPolicy.Cp02, day.Checkpoints[1].Name);
        Assert.Equal(CheckpointPolicy.Cp03, day.Checkpoints[2].Name);
        Assert.All(day.Checkpoints, plan => Assert.True(plan.Write));

        var office = day.Checkpoints[2];
        var write = CheckpointWrite.Apply(office, GameApi.Live());
        Assert.True(write.Save);
        Assert.Equal("cp_03_hq_office", write.Name);
        var after = CheckpointWrite.AfterSave(write, saveReturned: true);
        Assert.True(after.Saved);
        Assert.Equal("Friday Night", after.OriginalSaveGameName);
    }

    [Fact]
    public void Chain_warehouse_importer_flagship_ready_then_cp04_wh_retail()
    {
        // Chain: warehouse fitted → warehouse supplied → importer bound → flagship fitted → flagship G1–G5 → CheckpointGate cp_04 → WinRun day end → CheckpointBridge
        // Winner when warehouse, importer, and the blueprinted flagship are ready: write cp_04_wh_retail.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        Directory.CreateDirectory(Path.Combine(dir.Path, LoadLog.ModId));
        LoadLog.WriteAllText(CheckpointSoak.Path(dir.Path), "soak" + Environment.NewLine);
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var warehouseReady = CheckpointReady.Warehouse(fitted: true, supplied: true);
        var flagshipReady = CheckpointReady.Flagship(fitted: true, healthReady: true);
        var world = World(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            warehouseReady: warehouseReady,
            importerBound: true,
            retailFlagshipReady: flagshipReady,
            cash: 12549.7m);
        Assert.True(warehouseReady);
        Assert.True(flagshipReady);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp04, world));
        Assert.True(CheckpointSoak.Armed(dir.Path));

        var day = WinRun.Day(
            dir.Path,
            66,
            netWorth: 80_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(66, 80_000m, 80_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Contains(day.Checkpoints, plan => plan.Name == CheckpointPolicy.Cp04 && plan.Write);
        var mint = day.Checkpoints.First(plan => plan.Name == CheckpointPolicy.Cp04);
        var write = CheckpointWrite.Apply(mint, GameApi.Live());
        Assert.True(write.Save);
        Assert.Equal("cp_04_wh_retail", write.Name);
        var after = CheckpointWrite.AfterSave(write, saveReturned: true);
        Assert.True(after.Saved);
    }

    [Fact]
    public void Chain_fitted_flagship_without_g5_holds_cp04()
    {
        // Chain: warehouse fitted → warehouse supplied → importer bound → flagship fitted → flagship G1–G5 → CheckpointGate cp_04
        // Winner when the flagship is fitted but not G1–G5 Ready: hold cp_04_wh_retail.
        var warehouseReady = CheckpointReady.Warehouse(fitted: true, supplied: true);
        var flagshipReady = CheckpointReady.Flagship(fitted: true, healthReady: false);
        var world = World(
            warehouseReady: warehouseReady,
            importerBound: true,
            retailFlagshipReady: flagshipReady);

        Assert.True(warehouseReady);
        Assert.False(flagshipReady);
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp04, world));
        Assert.DoesNotContain(CheckpointPolicy.Cp04, CheckpointGate.Due(world));
    }

    [Fact]
    public void Chain_fitted_warehouse_without_supply_holds_cp04()
    {
        // Chain: warehouse fitted → warehouse supplied → importer bound → flagship fitted → flagship G1–G5 → CheckpointGate cp_04
        // Winner when the warehouse is fitted but stores are not supplied: hold cp_04_wh_retail.
        var warehouseReady = CheckpointReady.Warehouse(fitted: true, supplied: false);
        var flagshipReady = CheckpointReady.Flagship(fitted: true, healthReady: true);
        var world = World(
            warehouseReady: warehouseReady,
            importerBound: true,
            retailFlagshipReady: flagshipReady);

        Assert.False(warehouseReady);
        Assert.True(flagshipReady);
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp04, world));
        Assert.DoesNotContain(CheckpointPolicy.Cp04, CheckpointGate.Due(world));
    }

    [Fact]
    public void Chain_winrun_day_end_disabled_skips_checkpoint_bridge_write()
    {
        // Chain: WinRun day end → milestone true → CheckpointBridge
        // Winner when checkpoints stay off and the soak harness is absent: disabled.
        using var dir = new TempLog();
        CheckpointBridge.Reset();
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        Win.ClearApproved();

        var world = World(gym1Ready: true, gym1ReadyOpenDays: 3, cash: 3680.6m);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp01, world));
        Assert.False(CheckpointSoak.Armed(dir.Path));

        var day = WinRun.Day(
            dir.Path,
            8,
            netWorth: 20_000m,
            GameApi.Live(),
            ClearWorld(),
            LiveGuard(),
            heal => HealFate.Done,
            PlaybookStep.None(),
            Needs.Hold(),
            TopBar.Line(8, 20_000m, 20_000m, 0m, 1, true, 1),
            Health.Section(null, null),
            checkpoints: world);

        Assert.True(day.Loop.Ran);
        Assert.Single(day.Checkpoints);
        Assert.False(day.Checkpoints[0].Write);
        Assert.Equal("disabled", day.Checkpoints[0].Reason);
        var write = CheckpointWrite.Apply(day.Checkpoints[0], GameApi.Live());
        Assert.False(write.Join);
        Assert.False(write.Save);
        var log = ReadLog(dir.Path);
        Assert.Contains("checkpoint.skipped ", log);
        Assert.Contains("reason=disabled", log);
        Assert.DoesNotContain("checkpoint.saved ", log);
    }

    private static CheckpointWorld World(
        bool gym1Ready = false,
        int gym1ReadyOpenDays = 0,
        int gymCount = 1,
        bool allGymsReady = false,
        int bareLots = 0,
        bool hqStaffed = false,
        bool lawFirmReady = false,
        bool warehouseReady = false,
        bool importerBound = false,
        bool retailFlagshipReady = false,
        bool factoriesRunning = false,
        bool goldInsurance = false,
        bool warChestReady = false,
        int rivalsDefeated = 0,
        int midtownStores = 0,
        decimal cash = 3680.6m,
        string currentSaveGameName = "Friday Night",
        IReadOnlyList<string>? existingCheckpoints = null)
    {
        return new CheckpointWorld(
            gym1Ready,
            gym1ReadyOpenDays,
            gymCount,
            allGymsReady,
            bareLots,
            hqStaffed,
            lawFirmReady,
            warehouseReady,
            importerBound,
            retailFlagshipReady,
            factoriesRunning,
            goldInsurance,
            warChestReady,
            rivalsDefeated,
            midtownStores,
            currentSaveGameName,
            characterId: "char-a",
            runStartDay: 1,
            cash,
            existingCheckpoints);
    }

    private static void WriteCheckpointsOn(string localAppData)
    {
        Directory.CreateDirectory(Path.Combine(localAppData, LoadLog.ModId));
        LoadLog.WriteAllText(CheckpointCfg.Path(localAppData), "checkpoints=on" + Environment.NewLine);
    }

    private static string ReadLog(string localAppData)
    {
        var path = LoadLog.CeoLogPath(localAppData);
        return File.Exists(path) ? LoadLog.ReadAllText(path) : "";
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

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "ceo-cp-day-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
            }
        }
    }
}
