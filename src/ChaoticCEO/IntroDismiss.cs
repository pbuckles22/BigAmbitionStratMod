using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public static class IntroDismiss
    {
        public const float InstantGap = 0f;

        public static bool ShouldContinue(bool introPresent, bool alreadyContinued)
        {
            return introPresent && !alreadyContinued;
        }

        public static bool ShouldCloseMonologue(bool monologueUp, bool alreadyClosed)
        {
            return monologueUp && !alreadyClosed;
        }

        public static bool ShouldStart(bool customizerPresent, bool hasName, bool alreadyStarted)
        {
            return customizerPresent && hasName && !alreadyStarted;
        }

        public static bool NeedsRandomName(bool customizerPresent, bool hasName)
        {
            return customizerPresent && !hasName;
        }

        public static bool Already(string localAppData, string action)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(action))
            {
                return false;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (!File.Exists(path))
            {
                return false;
            }

            // Only the current boot counts. An older intro.continued in ceo.log must
            // not block Skip/Continue (or omit a fresh evidence line) on a new game.
            var prefix = "intro." + action + " ";
            var seenThisBoot = false;
            var afterLoad = false;
            foreach (var existing in LoadLog.ReadAllLines(path))
            {
                if (existing.StartsWith("mod.loaded ", System.StringComparison.Ordinal))
                {
                    afterLoad = true;
                    seenThisBoot = false;
                    continue;
                }

                if (afterLoad
                    && existing.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    seenThisBoot = true;
                }
            }

            return seenThisBoot;
        }

        public static string Record(
            string localAppData,
            int day,
            string action,
            string call)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(action))
            {
                return "";
            }

            if (Already(localAppData, action))
            {
                return "";
            }

            var line = "intro." + action
                + " version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " call=" + (call ?? "");
            var path = LoadLog.CeoLogPath(localAppData);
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
