using System;
using System.IO;

namespace ChaoticCEO
{
    public sealed class CheckpointCfgState
    {
        public CheckpointCfgState(bool checkpointsOn, bool pauseForManualSave)
        {
            CheckpointsOn = checkpointsOn;
            PauseForManualSave = pauseForManualSave;
        }

        public bool CheckpointsOn { get; }

        public bool PauseForManualSave { get; }
    }

    public static class CheckpointCfg
    {
        public const string FileName = "ceo.cfg";

        public static string Path(string localAppData)
        {
            return System.IO.Path.Combine(localAppData ?? "", LoadLog.ModId, FileName);
        }

        public static CheckpointCfgState Read(string localAppData)
        {
            var path = Path(localAppData);
            if (!File.Exists(path))
            {
                return new CheckpointCfgState(false, false);
            }

            var on = false;
            var pause = false;
            foreach (var raw in LoadLog.ReadAllLines(path))
            {
                var line = (raw ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(line, "checkpoints=on", StringComparison.OrdinalIgnoreCase))
                {
                    on = true;
                    pause = false;
                }
                else if (string.Equals(line, "checkpoints=pause", StringComparison.OrdinalIgnoreCase))
                {
                    on = true;
                    pause = true;
                }
                else if (string.Equals(line, "checkpoints=off", StringComparison.OrdinalIgnoreCase))
                {
                    on = false;
                    pause = false;
                }
            }

            return new CheckpointCfgState(on, pause);
        }
    }
}
