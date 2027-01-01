using System;
using System.Collections.Generic;
using System.IO;

namespace ChaoticCEO
{
    // Core Record methods write through this facade. Link binds it to LoadLog.
    public static class CeoNote
    {
        public static string Version = "1.28.5.3";

        public static Func<string, string> PathFor = DefaultPath;

        public static Func<string?, string?, bool> Once = DefaultOnce;

        public static Action<string?, string?> Raw = DefaultRaw;

        public static Func<string, string[]> Lines = DefaultLines;

        public static Action ReadyFlush = DefaultReady;

        public static string CeoLogPath(string localAppData)
        {
            return PathFor(localAppData ?? "");
        }

        public static bool NoteOnce(string? path, string? line)
        {
            return Once(path, line);
        }

        public static void AppendRaw(string? path, string? text)
        {
            Raw(path, text);
        }

        public static string[] ReadAllLines(string path)
        {
            return Lines(path ?? "");
        }

        public static void Ready()
        {
            ReadyFlush();
        }

        public static void Bind(
            string version,
            Func<string, string> pathFor,
            Func<string?, string?, bool> once,
            Action<string?, string?> raw,
            Func<string, string[]> lines,
            Action? ready = null)
        {
            Version = version ?? Version;
            PathFor = pathFor ?? DefaultPath;
            Once = once ?? DefaultOnce;
            Raw = raw ?? DefaultRaw;
            Lines = lines ?? DefaultLines;
            ReadyFlush = ready ?? DefaultReady;
        }

        private static void DefaultReady()
        {
        }

        private static string DefaultPath(string localAppData)
        {
            return Path.Combine(localAppData ?? "", "ChaoticCEO", "ceo.log");
        }

        private static bool DefaultOnce(string? path, string? line)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(line))
            {
                return false;
            }

            if (File.Exists(path))
            {
                foreach (var existing in File.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return false;
                    }
                }
            }

            DefaultRaw(path, line + Environment.NewLine);
            return true;
        }

        private static void DefaultRaw(string? path, string? text)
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

            File.AppendAllText(path, text);
        }

        private static string[] DefaultLines(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return Array.Empty<string>();
            }

            return File.ReadAllLines(path);
        }
    }
}
