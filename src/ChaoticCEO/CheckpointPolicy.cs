using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public enum CheckpointMode
    {
        Off,
        AutoSave,
        PauseForManualSave,
    }

    public sealed class CheckpointSavePlan
    {
        public CheckpointSavePlan(
            string name,
            CheckpointMode mode,
            bool write,
            bool pause,
            bool restoreSaveGameName,
            string originalSaveGameName,
            string reason)
        {
            Name = name ?? "";
            Mode = mode;
            Write = write;
            Pause = pause;
            RestoreSaveGameName = restoreSaveGameName;
            OriginalSaveGameName = originalSaveGameName ?? "";
            Reason = reason ?? "";
        }

        public string Name { get; }

        public CheckpointMode Mode { get; }

        public bool Write { get; }

        public bool Pause { get; }

        public bool RestoreSaveGameName { get; }

        public string OriginalSaveGameName { get; }

        public string Reason { get; }
    }

    public sealed class CheckpointRun
    {
        private readonly HashSet<string> _saved = new HashSet<string>(StringComparer.Ordinal);

        public CheckpointRun(string characterId, int runStartDay)
        {
            CharacterId = characterId ?? "";
            RunStartDay = runStartDay;
        }

        public string CharacterId { get; }

        public int RunStartDay { get; }

        public HashSet<string> SavedNames => _saved;

        public bool AlreadySaved(string name)
        {
            return !string.IsNullOrEmpty(name) && _saved.Contains(name);
        }

        public void MarkSaved(string name)
        {
            if (CheckpointPolicy.IsSafeName(name))
            {
                _saved.Add(name);
            }
        }
    }

    public static class CheckpointPolicy
    {
        public const string Cp01 = "cp_01_gym1_ready";

        public const string Cp02 = "cp_02_stage1_cap";

        public const string Cp03 = "cp_03_hq_office";

        public const string Cp04 = "cp_04_wh_retail";

        public const string Cp05 = "cp_05_warchest";

        public const string Cp06 = "cp_06_pre_huang";

        public static readonly string[] Names =
        {
            Cp01,
            Cp02,
            Cp03,
            Cp04,
            Cp05,
            Cp06,
        };

        public static bool IsSafeName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            for (var i = 0; i < Names.Length; i++)
            {
                if (string.Equals(Names[i], name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsRecoverName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.StartsWith("Recover", StringComparison.Ordinal);
        }

        public static CheckpointMode ResolveMode(bool checkpointsOn, bool soakHarness, bool pauseForManualSave)
        {
            if (!checkpointsOn && !soakHarness)
            {
                return CheckpointMode.Off;
            }

            return pauseForManualSave ? CheckpointMode.PauseForManualSave : CheckpointMode.AutoSave;
        }

        public static CheckpointSavePlan Plan(
            string checkpointName,
            bool gateTrue,
            CheckpointMode mode,
            string currentSaveGameName,
            CheckpointRun run)
        {
            var original = currentSaveGameName ?? "";
            if (!IsSafeName(checkpointName))
            {
                return Hold(checkpointName, mode, original, "unsafe_name");
            }

            if (mode == CheckpointMode.Off)
            {
                return Hold(checkpointName, mode, original, "disabled");
            }

            if (!gateTrue)
            {
                return Hold(checkpointName, mode, original, "gate");
            }

            if (run != null && run.AlreadySaved(checkpointName))
            {
                return Hold(checkpointName, mode, original, "already_saved");
            }

            if (mode == CheckpointMode.PauseForManualSave)
            {
                return new CheckpointSavePlan(
                    checkpointName,
                    mode,
                    write: false,
                    pause: true,
                    restoreSaveGameName: false,
                    original,
                    "manual_save_required");
            }

            return new CheckpointSavePlan(
                checkpointName,
                mode,
                write: true,
                pause: false,
                restoreSaveGameName: true,
                original,
                "write");
        }

        private static CheckpointSavePlan Hold(
            string checkpointName,
            CheckpointMode mode,
            string original,
            string reason)
        {
            return new CheckpointSavePlan(
                checkpointName ?? "",
                mode,
                write: false,
                pause: false,
                restoreSaveGameName: false,
                original,
                reason);
        }
    }
}
