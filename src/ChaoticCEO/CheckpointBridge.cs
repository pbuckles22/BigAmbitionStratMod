using System;
using System.Diagnostics;

namespace ChaoticCEO
{
    public static class CheckpointBridge
    {
        private static CheckpointRun? _run;

        public static void Reset()
        {
            _run = null;
        }

        public static void TryHotkey(string localAppData)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var cfg = CheckpointCfg.Read(localAppData);
            var mode = CheckpointPolicy.ResolveMode(cfg.CheckpointsOn, soakHarness: false, cfg.PauseForManualSave);
            var run = RunFor(current);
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

        private static CheckpointRun RunFor(GameInstance current)
        {
            var characterId = current.characterId ?? "";
            if (_run == null
                || !string.Equals(_run.CharacterId, characterId, StringComparison.Ordinal))
            {
                _run = new CheckpointRun(characterId, current.Day);
            }

            return _run;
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
