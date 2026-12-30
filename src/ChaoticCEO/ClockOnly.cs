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

        private static string _cachedPath = "";
        private static DateTime _cachedWrite;
        private static bool _cachedEnabled;
        private static bool _cachedPresent;
        private static bool _cachedReady;
        private static long _cachedLength;

        public static bool Enabled(string localAppData)
        {
            var path = Path(localAppData);
            var present = File.Exists(path);
            var written = present ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            var length = present ? new FileInfo(path).Length : 0L;
            if (_cachedReady
                && _cachedPresent == present
                && string.Equals(_cachedPath, path, StringComparison.OrdinalIgnoreCase)
                && _cachedWrite == written
                && _cachedLength == length)
            {
                return _cachedEnabled;
            }

            TickWork.NoteCfgRead();
            _cachedPath = path;
            _cachedPresent = present;
            _cachedWrite = written;
            _cachedLength = length;
            _cachedEnabled = present && ReadsOnly(path);
            _cachedReady = true;
            return _cachedEnabled;
        }

        private static bool ReadsOnly(string path)
        {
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
