using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace ChaoticCEO
{
    public static class CheckpointBridge
    {
        private static CheckpointRun? _run;

        public static void Reset()
        {
            _run = null;
            CheckpointStreak.Reset();
        }

        public static void NoteSaved(string name)
        {
            if (_run != null)
            {
                _run.MarkSaved(name);
            }
        }

        public static bool AlreadySaved(string name)
        {
            return _run != null && _run.AlreadySaved(name);
        }

        public static bool OfficeCheckpointReady(string? currentSaveGameName)
        {
            if (string.Equals(currentSaveGameName, CheckpointPolicy.Cp03, StringComparison.Ordinal))
            {
                return true;
            }

            return AlreadySaved(CheckpointPolicy.Cp03);
        }

        public static bool RetailCheckpointReady(string? currentSaveGameName)
        {
            if (string.Equals(currentSaveGameName, CheckpointPolicy.Cp04, StringComparison.Ordinal))
            {
                return true;
            }

            return AlreadySaved(CheckpointPolicy.Cp04);
        }

        public static IReadOnlyList<CheckpointSavePlan> TryDayEnd(
            string localAppData,
            int day,
            CheckpointWorld? world)
        {
            var plans = new List<CheckpointSavePlan>();
            if (world == null || string.IsNullOrEmpty(localAppData) || day <= 0)
            {
                return plans;
            }

            var cfg = CheckpointCfg.Read(localAppData);
            var soakHarness = CheckpointSoak.Armed(localAppData);
            var mode = CheckpointPolicy.ResolveMode(cfg.CheckpointsOn, soakHarness, cfg.PauseForManualSave);
            var run = RunFor(world.CharacterId, world.RunStartDay);
            SeedLoaded(run, world);
            foreach (var name in CheckpointGate.Due(world))
            {
                var plan = CheckpointPolicy.Plan(
                    name,
                    gateTrue: true,
                    mode,
                    world.CurrentSaveGameName,
                    run);
                plans.Add(plan);
                if (!plan.Write)
                {
                    if (plan.Pause)
                    {
                        PauseForManual(localAppData, day, plan.Name);
                    }
                    else
                    {
                        CheckpointWrite.RecordSkipped(localAppData, plan.Name, plan.Reason);
                    }
                }
            }

            return plans;
        }

        public static void ExecuteDue(string localAppData, IReadOnlyList<CheckpointSavePlan>? plans)
        {
            if (plans == null || plans.Count == 0 || _run == null)
            {
                return;
            }

            GameInstance? current = null;
            try
            {
                current = SaveGameManager.Current;
            }
            catch (Exception)
            {
                current = null;
            }

            if (current == null)
            {
                return;
            }

            foreach (var plan in plans)
            {
                if (plan == null)
                {
                    continue;
                }

                if (!plan.Write)
                {
                    if (plan.Pause)
                    {
                        break;
                    }

                    continue;
                }

                Execute(localAppData, current, plan, _run);
                if (!_run.AlreadySaved(plan.Name))
                {
                    break;
                }
            }
        }

        public static void TryHotkey(string localAppData)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var cfg = CheckpointCfg.Read(localAppData);
            var mode = CheckpointPolicy.ResolveMode(
                cfg.CheckpointsOn,
                CheckpointSoak.Armed(localAppData),
                cfg.PauseForManualSave);
            var run = RunFor(current.characterId ?? "", current.Day);
            var plan = CheckpointPolicy.Plan(
                CheckpointPolicy.Cp01,
                gateTrue: true,
                mode,
                current.SaveGameName,
                run);
            Execute(localAppData, current, plan, run);
        }

        public static void Execute(string localAppData, GameInstance current, CheckpointSavePlan plan, CheckpointRun run)
        {
            if (current == null || plan == null)
            {
                return;
            }

            var write = CheckpointWrite.Apply(plan, GameApi.Live());
            if (!plan.Write)
            {
                if (plan.Pause)
                {
                    PauseForManual(localAppData, current.Day, plan.Name);
                    return;
                }

                CheckpointWrite.RecordSkipped(localAppData, plan.Name, plan.Reason);
                return;
            }

            if (FileAlreadyOnDisk(current, plan.Name))
            {
                CheckpointWrite.RecordSkipped(localAppData, plan.Name, "already_saved");
                if (run != null)
                {
                    run.MarkSaved(plan.Name);
                }

                return;
            }

            var original = current.SaveGameName;
            var started = Stopwatch.StartNew();
            var saveReturned = false;
            try
            {
                SaveGameManager.JoinSaveGameThreads();
                saveReturned = SaveGameManager.Save(SaveGameManager.SaveType.Default, plan.Name);
                SaveGameManager.JoinSaveGameThreads();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "checkpoint-save", plan.Name);
                saveReturned = false;
            }
            finally
            {
                if (plan.RestoreSaveGameName)
                {
                    current.SaveGameName = original ?? "";
                }
            }

            started.Stop();
            var after = CheckpointWrite.AfterSave(write, saveReturned);
            if (after.Saved)
            {
                CheckpointWrite.RecordSaved(
                    localAppData,
                    after.Name,
                    current.Day,
                    (decimal)current.Money,
                    (int)started.ElapsedMilliseconds);
                if (run != null)
                {
                    run.MarkSaved(after.Name);
                }

                return;
            }

            PauseForManual(localAppData, current.Day, after.Name);
        }

        private static void SeedLoaded(CheckpointRun run, CheckpointWorld world)
        {
            if (run == null || world == null)
            {
                return;
            }

            var current = world.CurrentSaveGameName;
            if (CheckpointPolicy.IsSafeName(current))
            {
                run.MarkSaved(current);
            }

            var existing = world.ExistingCheckpoints;
            if (existing == null)
            {
                return;
            }

            for (var i = 0; i < existing.Count; i++)
            {
                run.MarkSaved(existing[i]);
            }
        }

        private static CheckpointRun RunFor(string characterId, int runStartDay)
        {
            var id = characterId ?? "";
            if (_run == null
                || !string.Equals(_run.CharacterId, id, StringComparison.Ordinal))
            {
                _run = new CheckpointRun(id, runStartDay);
            }

            return _run;
        }

        private static bool FileAlreadyOnDisk(GameInstance current, string name)
        {
            if (current == null || string.IsNullOrEmpty(current.characterId))
            {
                return false;
            }

            try
            {
                return CheckpointFiles.Exists(
                    SaveGamePathHelper.GetCharacterFolderPath(current.characterId),
                    name);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void PauseForManual(string localAppData, int day, string name)
        {
            CheckpointWrite.RecordReady(localAppData, name, day);
            Controls.Pause();
            TimeAdvanceBridge.Stop();
            CheckpointWrite.RecordPaused(localAppData, name);
        }
    }
}
