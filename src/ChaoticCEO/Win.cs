using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public static class Win
    {
        private static decimal? _approved;
        private static readonly HashSet<string> Logged =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static decimal Milestone => _approved ?? TopBar.WinNetWorth;

        public static void Approve(decimal target)
        {
            _approved = target > 0m ? target : null;
        }

        public static void ClearApproved()
        {
            _approved = null;
        }

        public static bool Crossed(decimal netWorth)
        {
            return netWorth >= Milestone;
        }

        public static void Reset()
        {
            Logged.Clear();
        }

        public static void Forget(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            Logged.Remove(path);
        }

        public static bool AlreadyLogged(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            if (Logged.Contains(path))
            {
                return true;
            }

            if (!File.Exists(path))
            {
                return false;
            }

            if (LoadLog.ReadAllText(path).IndexOf("win.reached ", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            Logged.Add(path);
            return true;
        }

        public static string Line(int day, decimal netWorth)
        {
            return "win.reached version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " netWorth=" + netWorth.ToString(CultureInfo.InvariantCulture);
        }

        public static string Record(string? path, int day, decimal netWorth)
        {
            if (string.IsNullOrWhiteSpace(path) || day <= 0)
            {
                return "";
            }

            if (AlreadyLogged(path) || !Crossed(netWorth))
            {
                return "";
            }

            var line = Line(day, netWorth);
            var trail = CrashTrace.WinLine(day, netWorth);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine + trail + Environment.NewLine);
            Logged.Add(path);
            return line;
        }
    }
}
