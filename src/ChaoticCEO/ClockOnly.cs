using System;
using System.IO;

namespace ChaoticCEO
{
    // Opt-in baseline: skip and timing stay on, the brain stays off.
    public static class ClockOnly
    {
        public const string FileName = "ceo.cfg";

        public static string Path(string localAppData)
        {
            return System.IO.Path.Combine(localAppData ?? "", LoadLog.ModId, FileName);
        }

        public static bool Enabled(string localAppData)
        {
            var path = Path(localAppData);
            if (!File.Exists(path))
            {
                return false;
            }

            foreach (var raw in LoadLog.ReadAllLines(path))
            {
                var line = (raw ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(line, "clock=only", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool RunsSkip(bool clockOnly)
        {
            return true;
        }

        public static bool RunsTiming(bool clockOnly)
        {
            return true;
        }

        public static bool RunsBrain(bool clockOnly)
        {
            return !clockOnly;
        }
    }
}
