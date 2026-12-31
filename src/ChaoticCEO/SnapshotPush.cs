using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace ChaoticCEO
{
    // 21.1.3. Link builds a read-only snapshot, Brain computes analytics, Link writes.
    public static class SnapshotPush
    {
        public static string Run(string localAppData, int day, string? bar, string? health, string? controls)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return "";
            }

            var lines = ReadLines(localAppData);
            var facts = PlannerCapture.Last ?? PlannerFacts.NewSave(day);
            var snapshot = EmpireSnapshot.Build(day, bar, health, controls, lines, facts);
            if (!EmpireSnapshot.IsReadOnly(snapshot))
            {
                return "";
            }

            var watch = Stopwatch.StartNew();
            if (!BrainHost.PushSnapshot(snapshot))
            {
                return "";
            }

            var analytics = BrainHost.ReadAnalytics();
            watch.Stop();
            if (string.IsNullOrEmpty(analytics) || analytics.IndexOf("telemetry.row ", StringComparison.Ordinal) < 0)
            {
                return "";
            }

            var bytes = Encoding.UTF8.GetByteCount(snapshot);
            var line = "brain.snapshot version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " bytes=" + bytes.ToString(CultureInfo.InvariantCulture)
                + " ms=" + watch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture);
            LoadLog.Append(LoadLog.CeoLogPath(localAppData), line);
            Persist(localAppData, analytics);
            LoadLog.Append(
                LoadLog.CeoLogPath(localAppData),
                "brain.analytics version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " telemetry=1");
            return line;
        }

        private static void Persist(string localAppData, string analytics)
        {
            LinkWriter.Ready();
            var utf8 = new UTF8Encoding(false);
            var telemetry = BrainAnalytics.TelemetryCsv(analytics);
            var telemetryPath = Telemetry.CsvPath(localAppData);
            if (telemetry.Length > 0 && !File.Exists(telemetryPath))
            {
                var directory = Path.GetDirectoryName(telemetryPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                LinkWriter.WriteAllText(telemetryPath, telemetry, utf8);
            }

            var root = Path.Combine(localAppData, LoadLog.ModId, "analytics");
            var dailyPath = Path.Combine(root, "store_daily.csv");
            var decisionsPath = Path.Combine(root, "dream_decisions.jsonl");
            if (!File.Exists(dailyPath) || !File.Exists(decisionsPath))
            {
                Directory.CreateDirectory(root);
            }

            var daily = BrainAnalytics.DailyCsv(analytics);
            if (daily.Length > 0 && !File.Exists(dailyPath))
            {
                LinkWriter.WriteAllText(dailyPath, daily, utf8);
            }

            var decisions = BrainAnalytics.DecisionsJsonl(analytics);
            if (!File.Exists(decisionsPath))
            {
                LinkWriter.WriteAllText(decisionsPath, decisions, utf8);
            }
        }

        private static List<string> ReadLines(string localAppData)
        {
            var path = LoadLog.CeoLogPath(localAppData);
            var text = LoadLog.ReadAllText(path);
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().TrimEnd('\r');
                if (line.Length > 0)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }
    }
}
