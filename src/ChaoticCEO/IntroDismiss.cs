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

        private static readonly object Gate = new object();
        private static string _bootPath = "";
        private static readonly System.Collections.Generic.HashSet<string> Seen =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);

        public static void Forget()
        {
            lock (Gate)
            {
                _bootPath = "";
                Seen.Clear();
            }
        }

        public static bool Already(string localAppData, string action)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(action))
            {
                return false;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            lock (Gate)
            {
                Hydrate(path);
                return Seen.Contains(action);
            }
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

            Remember(localAppData, action);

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

        private static void Remember(string localAppData, string action)
        {
            var path = LoadLog.CeoLogPath(localAppData);
            lock (Gate)
            {
                Hydrate(path);
                Seen.Add(action);
            }
        }

        private static void Hydrate(string path)
        {
            if (string.Equals(_bootPath, path, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Seen.Clear();
            _bootPath = path;
            if (!File.Exists(path))
            {
                return;
            }

            // Only the current boot counts. An older intro.continued in ceo.log must
            // not block Skip/Continue (or omit a fresh evidence line) on a new game.
            TickWork.NoteLogWalk();
            var afterLoad = false;
            foreach (var existing in LoadLog.ReadAllLines(path))
            {
                if (existing.StartsWith("mod.loaded ", System.StringComparison.Ordinal))
                {
                    afterLoad = true;
                    Seen.Clear();
                    continue;
                }

                if (!afterLoad || !existing.StartsWith("intro.", System.StringComparison.Ordinal))
                {
                    continue;
                }

                var rest = existing.Substring("intro.".Length);
                var space = rest.IndexOf(' ');
                var seenAction = space < 0 ? rest : rest.Substring(0, space);
                if (seenAction.Length > 0)
                {
                    Seen.Add(seenAction);
                }
            }
        }
    }
}
