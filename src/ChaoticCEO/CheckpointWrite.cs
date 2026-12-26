using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class CheckpointWritePlan
    {
        public CheckpointWritePlan(
            string name,
            bool join,
            bool save,
            bool saved,
            bool pause,
            bool restoreSaveGameName,
            string originalSaveGameName,
            string joinCall,
            string saveCall,
            string reason)
        {
            Name = name ?? "";
            Join = join;
            Save = save;
            Saved = saved;
            Pause = pause;
            RestoreSaveGameName = restoreSaveGameName;
            OriginalSaveGameName = originalSaveGameName ?? "";
            JoinCall = joinCall ?? "";
            SaveCall = saveCall ?? "";
            Reason = reason ?? "";
        }

        public string Name { get; }

        public bool Join { get; }

        public bool Save { get; }

        public bool Saved { get; }

        public bool Pause { get; }

        public bool RestoreSaveGameName { get; }

        public string OriginalSaveGameName { get; }

        public string JoinCall { get; }

        public string SaveCall { get; }

        public string Reason { get; }
    }

    public static class CheckpointWrite
    {
        public const string JoinAction = "checkpoint join";

        public const string SaveAction = "checkpoint save";

        public static CheckpointWritePlan Apply(CheckpointSavePlan plan, ApiNote api)
        {
            if (plan == null)
            {
                return Hold("", pause: false, restore: false, original: "", "gate");
            }

            if (!plan.Write)
            {
                return Hold(
                    plan.Name,
                    plan.Pause,
                    plan.RestoreSaveGameName,
                    plan.OriginalSaveGameName,
                    plan.Reason);
            }

            var joinCall = api == null ? "" : api.Call(JoinAction);
            var saveCall = api == null ? "" : api.Call(SaveAction);
            return new CheckpointWritePlan(
                plan.Name,
                join: joinCall.Length > 0,
                save: saveCall.Length > 0,
                saved: false,
                pause: false,
                plan.RestoreSaveGameName,
                plan.OriginalSaveGameName,
                joinCall,
                saveCall,
                plan.Reason);
        }

        public static CheckpointWritePlan AfterSave(CheckpointWritePlan write, bool saveReturned)
        {
            if (write == null)
            {
                return Hold("", pause: false, restore: false, original: "", "gate");
            }

            if (!write.Save)
            {
                return write;
            }

            if (saveReturned)
            {
                return new CheckpointWritePlan(
                    write.Name,
                    write.Join,
                    write.Save,
                    saved: true,
                    pause: false,
                    write.RestoreSaveGameName,
                    write.OriginalSaveGameName,
                    write.JoinCall,
                    write.SaveCall,
                    "write");
            }

            return new CheckpointWritePlan(
                write.Name,
                write.Join,
                write.Save,
                saved: false,
                pause: true,
                write.RestoreSaveGameName,
                write.OriginalSaveGameName,
                write.JoinCall,
                write.SaveCall,
                "manual_save_required");
        }

        public static string RecordSaved(string localAppData, string name, int day, decimal cash, int elapsedMs)
        {
            var line = "checkpoint.saved version=" + LoadLog.Version
                + " name=" + (name ?? "")
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " cash=" + cash.ToString(CultureInfo.InvariantCulture)
                + " elapsedMs=" + elapsedMs.ToString(CultureInfo.InvariantCulture);
            return AppendOnce(localAppData, line);
        }

        public static string RecordReady(string localAppData, string name, int day)
        {
            var line = "checkpoint.ready version=" + LoadLog.Version
                + " name=" + (name ?? "")
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " action=manual_save_required";
            return AppendOnce(localAppData, line);
        }

        public static string RecordSkipped(string localAppData, string name, string reason)
        {
            var line = "checkpoint.skipped version=" + LoadLog.Version
                + " name=" + (name ?? "")
                + " reason=" + (reason ?? "");
            return AppendOnce(localAppData, line);
        }

        public static string RecordPaused(string localAppData, string name)
        {
            var line = "autopilot.paused version=" + LoadLog.Version
                + " reason=checkpoint name=" + (name ?? "");
            return AppendOnce(localAppData, line);
        }

        private static CheckpointWritePlan Hold(
            string name,
            bool pause,
            bool restore,
            string original,
            string reason)
        {
            return new CheckpointWritePlan(
                name,
                join: false,
                save: false,
                saved: false,
                pause,
                restore,
                original,
                joinCall: "",
                saveCall: "",
                reason);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }
    }
}
