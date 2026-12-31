using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChaoticCEO
{
    public static class LoadLog
    {
        public const string Version = "1.27.2";
        public const string PinnedBuild = "3682";
        public const string ModId = "ChaoticCEO";
        public const int HistoryLimit = 200;

        private static readonly object NoteGate = new object();
        private static readonly Dictionary<string, HashSet<string>> Notes =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly object WriteGate = new object();
        private static readonly Dictionary<string, StreamWriter> Writers =
            new Dictionary<string, StreamWriter>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> Texts =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, StringBuilder> Builders =
            new Dictionary<string, StringBuilder>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string[]> Lines =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        public static string Line(string build)
        {
            return "mod.loaded version=" + Version + " build=" + build;
        }

        public static string Record(string path)
        {
            return Record(path, PinnedBuild);
        }

        public static string Record(string path, string build)
        {
            var line = Line(build);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            IntroDismiss.Forget();
            SceneCache.Forget();
            Append(path, line);
            return line;
        }

        public static void Append(string? path, string? line)
        {
            if (string.IsNullOrEmpty(path) || line == null)
            {
                return;
            }

            AppendRaw(path, line + Environment.NewLine);
        }

        public static void AppendRaw(string? path, string? text)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(text))
            {
                return;
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            lock (WriteGate)
            {
                var writer = Writer(path);
                writer.Write(text);
                writer.Flush();
                HistoryWork.NoteLogAppend();
                WorkBudget.NoteFileWrite();
                if (CachePath(path))
                {
                    RememberText(path, text, append: true);
                }
            }

            LogRouter.Observe(path, text);
        }

        public static void WriteAllText(string path, string contents)
        {
            Close(path);
            File.WriteAllText(path, contents);
            WorkBudget.NoteFileWrite();
            if (CachePath(path))
            {
                lock (WriteGate)
                {
                    RememberText(path, contents ?? "", append: false);
                }
            }

            Telemetry.Forget(path);
            Win.Forget(path);
        }

        public static void Close(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            lock (WriteGate)
            {
                CloseUnlocked(path);
            }
        }

        public static string ReadAllText(string path)
        {
            var key = TextKey(path);
            if (CachePath(path))
            {
                lock (WriteGate)
                {
                    if (Texts.TryGetValue(key, out var cached) && cached != null)
                    {
                        return cached;
                    }

                    if (Builders.TryGetValue(key, out var builder) && builder != null)
                    {
                        var snapshot = builder.ToString();
                        Texts[key] = snapshot;
                        return snapshot;
                    }

                    var loaded = File.Exists(path) ? ReadDisk(path) : "";
                    Builders[key] = new StringBuilder(loaded);
                    Texts[key] = loaded;
                    return loaded;
                }
            }

            return File.Exists(path) ? ReadDisk(path) : "";
        }

        private static string ReadDisk(string path)
        {
            WorkBudget.NoteFullFileRead();
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            return reader.ReadToEnd();
        }

        public static string[] ReadAllLines(string path)
        {
            var key = TextKey(path);
            if (CachePath(path))
            {
                lock (WriteGate)
                {
                    if (Lines.TryGetValue(key, out var held) && held != null)
                    {
                        WorkBudget.NoteHistoryRows(held.Length);
                        return held;
                    }
                }
            }

            var text = ReadAllText(path);
            if (text.Length == 0)
            {
                var empty = Array.Empty<string>();
                if (CachePath(path))
                {
                    lock (WriteGate)
                    {
                        Lines[key] = empty;
                    }
                }

                return empty;
            }

            var lines = new List<string>();
            var start = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n')
                {
                    continue;
                }

                var end = i;
                if (end > start && text[end - 1] == '\r')
                {
                    end--;
                }

                lines.Add(text.Substring(start, end - start));
                start = i + 1;
            }

            if (start < text.Length)
            {
                lines.Add(text.Substring(start));
            }
            else if (text.EndsWith("\n", StringComparison.Ordinal) && lines.Count > 0)
            {
                // File.ReadAllLines drops the trailing empty line after a final newline.
            }

            var split = lines.ToArray();
            WorkBudget.NoteHistoryRows(split.Length);
            if (CachePath(path))
            {
                lock (WriteGate)
                {
                    Lines[key] = split;
                }
            }

            return split;
        }

        public static void CloseUnder(string? root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            var prefix = Path.GetFullPath(root);
            lock (WriteGate)
            {
                var stale = new List<string>();
                foreach (var pair in Writers)
                {
                    var full = Path.GetFullPath(pair.Key);
                    if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        stale.Add(pair.Key);
                    }
                }

                foreach (var path in stale)
                {
                    CloseUnlocked(path);
                }
            }
        }

        public static string CeoLogPath(string localAppData)
        {
            return Path.Combine(localAppData, ModId, "ceo.log");
        }

        public static string HistoryPath(string localAppData)
        {
            return Path.Combine(localAppData, ModId, "history.log");
        }

        public static string RecordPinned(string localAppData)
        {
            return Record(CeoLogPath(localAppData));
        }

        public static string StartSession(string localAppData)
        {
            var current = CeoLogPath(localAppData);
            RememberFile(current, HistoryPath(localAppData));
            GameLog.Keep(localAppData);
            GameLog.Release(localAppData);
            var line = Line(PinnedBuild);
            var directory = Path.GetDirectoryName(current);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Close(current);
            File.WriteAllText(current, line + Environment.NewLine);
            WorkBudget.NoteFileWrite();
            if (CachePath(current))
            {
                lock (WriteGate)
                {
                    RememberText(current, line + Environment.NewLine, append: false);
                }
            }

            NamedBlock.Forget(current);
            ForgetNotes(current);
            PurchasingStaffBridge.ForgetCatalog();
            CeoLedger.Clear();
            DeliveryPad.Forget(current);
            PaidSurvival.Reset();
            FlagshipOpen.Reset();
            RetailSecurity.Reset();
            FactoryRawCap.Reset();
            Win.Forget(current);
            Telemetry.Forget(current);
            WarehouseFill.Reset();
            VehicleTier.Reset();
            RegisterScale.Reset();
            CapacityBridge.Reset();
            IntroDismiss.Forget();
            SceneCache.Forget();
            return line;
        }

        public static bool HasLine(string? path, string? line)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(line))
            {
                return false;
            }

            lock (NoteGate)
            {
                if (!Notes.TryGetValue(path, out var seen))
                {
                    seen = ReadNoteSet(path);
                    Notes[path] = seen;
                }

                return seen.Contains(line);
            }
        }

        public static bool NoteOnce(string? path, string? line)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(line))
            {
                return false;
            }

            lock (NoteGate)
            {
                if (!Notes.TryGetValue(path, out var seen))
                {
                    seen = ReadNoteSet(path);
                    Notes[path] = seen;
                }

                if (!seen.Add(line))
                {
                    return false;
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Append(path, line);
            return true;
        }

        public static void ForgetNotes(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            lock (NoteGate)
            {
                Notes.Remove(path);
            }
        }

        private static HashSet<string> ReadNoteSet(string path)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (!File.Exists(path))
            {
                return seen;
            }

            foreach (var existing in LoadLog.ReadAllLines(path))
            {
                if (existing.Length > 0)
                {
                    seen.Add(existing);
                }
            }

            return seen;
        }

        public static string Remember(string localAppData, string shown)
        {
            if (shown.Length == 0 || shown.IndexOf(" steps=", StringComparison.Ordinal) < 0)
            {
                return "";
            }

            var history = HistoryPath(localAppData);
            var kept = ReadLines(history);
            if (SameRoadmap(LastRoadmap(kept), shown))
            {
                return "";
            }

            var changed = "roadmap.changed" + shown.Substring("roadmap.shown".Length);
            kept.Add(changed);
            WriteTrimmed(history, kept);
            return changed;
        }

        public static void RememberFile(string currentPath, string historyPath)
        {
            var kept = ReadLines(historyPath);
            foreach (var raw in ReadLines(currentPath))
            {
                if (raw.StartsWith("store.closed ", StringComparison.Ordinal)
                    || raw.StartsWith("logistics.redone ", StringComparison.Ordinal)
                    || raw.StartsWith("price.applied ", StringComparison.Ordinal)
                    || raw.StartsWith("staff.applied ", StringComparison.Ordinal)
                    || raw.StartsWith("building.offered ", StringComparison.Ordinal)
                    || raw.StartsWith("building.rented ", StringComparison.Ordinal)
                    || raw.StartsWith("layout.stamped ", StringComparison.Ordinal)
                    || raw.StartsWith("layout.loaded ", StringComparison.Ordinal)
                    || raw.StartsWith("layout.cloned ", StringComparison.Ordinal)
                    || raw.StartsWith("ops.assigned ", StringComparison.Ordinal)
                    || raw.StartsWith("capacity.matched ", StringComparison.Ordinal)
                    || raw.StartsWith("contract.signed ", StringComparison.Ordinal))
                {
                    kept.Add(raw);
                    continue;
                }

                if (!raw.StartsWith("roadmap.shown ", StringComparison.Ordinal)
                    && !raw.StartsWith("roadmap.changed ", StringComparison.Ordinal))
                {
                    continue;
                }

                if (SameRoadmap(LastRoadmap(kept), raw))
                {
                    continue;
                }

                kept.Add(raw.StartsWith("roadmap.shown ", StringComparison.Ordinal)
                    ? "roadmap.changed" + raw.Substring("roadmap.shown".Length)
                    : raw);
            }

            if (kept.Count == 0 && !File.Exists(historyPath))
            {
                return;
            }

            WriteTrimmed(historyPath, kept);
        }

        private static List<string> ReadLines(string path)
        {
            var lines = new List<string>();
            if (!File.Exists(path))
            {
                return lines;
            }

            foreach (var raw in LoadLog.ReadAllLines(path))
            {
                if (raw.Length > 0)
                {
                    lines.Add(raw);
                }
            }

            return lines;
        }

        private static void WriteTrimmed(string path, List<string> lines)
        {
            if (lines.Count > HistoryLimit)
            {
                lines.RemoveRange(0, lines.Count - HistoryLimit);
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine);
            WorkBudget.NoteFileWrite();
        }

        private static string LastRoadmap(List<string> lines)
        {
            for (var index = lines.Count - 1; index >= 0; index--)
            {
                var line = lines[index];
                if (line.StartsWith("roadmap.changed ", StringComparison.Ordinal)
                    || line.StartsWith("roadmap.shown ", StringComparison.Ordinal))
                {
                    return line;
                }
            }

            return "";
        }

        private static bool SameRoadmap(string earlier, string later)
        {
            var left = RoadmapKey(earlier);
            var right = RoadmapKey(later);
            return left.Length > 0 && left == right;
        }

        private static string RoadmapKey(string line)
        {
            var steps = line.IndexOf(" steps=", StringComparison.Ordinal);
            if (steps < 0)
            {
                return "";
            }

            return line.Substring(steps);
        }

        public static string InstallDll(string modsLocalRoot)
        {
            return Path.Combine(modsLocalRoot, ModId, Packaging.RootDll);
        }

        private static string TextKey(string path)
        {
            return Path.GetFullPath(path);
        }

        private static bool CachePath(string path)
        {
            return !string.IsNullOrEmpty(path)
                && path.EndsWith("ceo.log", StringComparison.OrdinalIgnoreCase);
        }

        private static void RememberText(string path, string text, bool append)
        {
            var key = TextKey(path);
            Lines.Remove(key);
            Texts.Remove(key);
            if (append)
            {
                if (!Builders.TryGetValue(key, out var builder) || builder == null)
                {
                    var loaded = File.Exists(path) ? ReadDisk(path) : (text ?? "");
                    Builders[key] = new StringBuilder(loaded);
                    HistoryWork.NoteCacheAppend();
                    return;
                }

                builder.Append(text ?? "");
                HistoryWork.NoteCacheAppend();
                return;
            }

            var replaced = text ?? "";
            Builders[key] = new StringBuilder(replaced);
            Texts[key] = replaced;
        }

        private static StreamWriter Writer(string path)
        {
            if (Writers.TryGetValue(path, out var held) && held != null)
            {
                return held;
            }

            var stream = new FileStream(
                path,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete);
            var writer = new StreamWriter(stream, new UTF8Encoding(false))
            {
                AutoFlush = true,
            };
            Writers[path] = writer;
            return writer;
        }

        private static void CloseUnlocked(string path)
        {
            if (!Writers.TryGetValue(path, out var writer) || writer == null)
            {
                return;
            }

            Writers.Remove(path);
            writer.Flush();
            writer.Dispose();
        }
    }
}
