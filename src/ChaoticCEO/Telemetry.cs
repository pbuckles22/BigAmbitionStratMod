using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ChaoticCEO
{
    public static class Telemetry
    {
        public const string Header = "day,cash,netWorth,profit,stage,unconnected,emptySlots,dry,mixed,unstaffed,missingPlans,cashBelowReserve,pinMismatch,healed,actions,spendBlocked,namedBlocks,repeatedBlocks,silentNoops,partialMutations,crashes,breakerTrips,rollbackPaths,cashGapAlerts,forensicAnomalies";

        // 10.6d.3 money columns, added once a routed run writes the file.
        public const string ExtendedHeader = Header + ",debt,dailyInterest,loanPayDay,reserve,pending,avail,rawCapBy,rawCapped,loanSkipped";
        private const int BaseWidth = 25;
        private static readonly string UnknownCells = "," + string.Join(",", Enumerable.Repeat("na", 9));

        private static readonly Dictionary<string, string> Logs =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> LogDays =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string CsvPath(string localAppData)
        {
            return Path.Combine(localAppData ?? "", LoadLog.ModId, "telemetry.csv");
        }

        public static void Reset()
        {
            Logs.Clear();
            LogDays.Clear();
        }

        public static void Forget(string? logPath)
        {
            if (string.IsNullOrEmpty(logPath))
            {
                return;
            }

            Logs.Remove(logPath);
            LogDays.Remove(logPath);
        }

        private static string ReadLog(string logPath, string day)
        {
            if (Logs.TryGetValue(logPath, out var cached)
                && LogDays.TryGetValue(logPath, out var heldDay)
                && heldDay == day)
            {
                return cached;
            }

            var text = File.Exists(logPath) ? LoadLog.ReadAllText(logPath) : "";
            Logs[logPath] = text;
            LogDays[logPath] = day ?? "";
            return text;
        }

        public static string Record(string localAppData, string? bar, string? health, string? controls)
        {
            var day = After(bar, "Day ");
            var logPath = LoadLog.CeoLogPath(localAppData ?? "");
            var log = ReadLog(logPath, day);
            var summary = LastSummary(log, day);
            var actions = Actions(log, day);
            var forensic = Forensics(log, day);
            var row = string.Join(
                ",",
                day,
                After(bar, "Cash "),
                Net(After(bar, "Net worth ")),
                After(bar, "Profit "),
                After(bar, "Stage "),
                Count(health, "unconnected"),
                Count(health, "emptySlots"),
                Count(summary, "dry"),
                Count(summary, "mixed"),
                Count(summary, "unstaffed"),
                Count(health, "missingPlans"),
                Count(summary, "cashBelowReserve"),
                Count(summary, "pinMismatch"),
                Count(health, "healed"),
                actions,
                forensic.SpendBlocked.ToString(CultureInfo.InvariantCulture),
                forensic.NamedBlocks.ToString(CultureInfo.InvariantCulture),
                forensic.RepeatedBlocks.ToString(CultureInfo.InvariantCulture),
                forensic.SilentNoops.ToString(CultureInfo.InvariantCulture),
                forensic.PartialMutations.ToString(CultureInfo.InvariantCulture),
                forensic.Crashes.ToString(CultureInfo.InvariantCulture),
                forensic.BreakerTrips.ToString(CultureInfo.InvariantCulture),
                forensic.RollbackPaths.ToString(CultureInfo.InvariantCulture),
                forensic.CashGapAlerts.ToString(CultureInfo.InvariantCulture),
                forensic.Total.ToString(CultureInfo.InvariantCulture));
            var path = CsvPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var lines = new List<string>();
            if (File.Exists(path))
            {
                lines.AddRange(LoadLog.ReadAllLines(path));
            }

            lines = Normalize(lines, localAppData ?? "");
            var extra = Extra(lines, localAppData ?? "", day);

            var replaced = false;
            for (var index = 1; index < lines.Count; index++)
            {
                var cells = lines[index].Split(',');
                if (cells.Length > 0 && cells[0] == day)
                {
                    lines[index] = row + (extra ?? Kept(cells));
                    replaced = true;
                    break;
                }
            }

            if (!replaced)
            {
                lines.Add(row + (extra ?? Blank(lines)));
            }

            Sort(lines);

            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            if (replaced)
            {
                return "";
            }

            var written = "telemetry.written version=" + LoadLog.Version
                + " day=" + day
                + " rows=" + (lines.Count - 1).ToString(CultureInfo.InvariantCulture)
                + " autopilot=" + (Contains(controls, "Autopilot on") ? "on" : "off")
                + " dry=" + (Contains(controls, "Dry run on") ? "on" : "off")
                + " actions=" + actions;
            LoadLog.AppendRaw(logPath, written + Environment.NewLine);
            return written;
        }

        public static void Seal(string localAppData, int day)
        {
            if (string.IsNullOrEmpty(localAppData) || day <= 0)
            {
                return;
            }

            var logPath = LoadLog.CeoLogPath(localAppData);
            var log = ReadLog(logPath, day.ToString(CultureInfo.InvariantCulture));
            var forensic = Forensics(log, day.ToString(CultureInfo.InvariantCulture));
            var tail = new[]
            {
                forensic.SpendBlocked.ToString(CultureInfo.InvariantCulture),
                forensic.NamedBlocks.ToString(CultureInfo.InvariantCulture),
                forensic.RepeatedBlocks.ToString(CultureInfo.InvariantCulture),
                forensic.SilentNoops.ToString(CultureInfo.InvariantCulture),
                forensic.PartialMutations.ToString(CultureInfo.InvariantCulture),
                forensic.Crashes.ToString(CultureInfo.InvariantCulture),
                forensic.BreakerTrips.ToString(CultureInfo.InvariantCulture),
                forensic.RollbackPaths.ToString(CultureInfo.InvariantCulture),
                forensic.CashGapAlerts.ToString(CultureInfo.InvariantCulture),
                forensic.Total.ToString(CultureInfo.InvariantCulture),
            };
            var path = CsvPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var lines = new List<string>();
            if (File.Exists(path))
            {
                lines.AddRange(LoadLog.ReadAllLines(path));
            }

            lines = Normalize(lines, localAppData);
            var key = day.ToString(CultureInfo.InvariantCulture);
            var extra = Extra(lines, localAppData, key);
            var replaced = false;
            for (var index = 1; index < lines.Count; index++)
            {
                var cells = lines[index].Split(',').ToList();
                if (cells.Count == 0 || cells[0] != key)
                {
                    continue;
                }

                var kept = extra ?? Kept(cells);
                while (cells.Count < 15)
                {
                    cells.Add("");
                }

                if (cells.Count > 15)
                {
                    cells.RemoveRange(15, cells.Count - 15);
                }

                cells.AddRange(tail);
                lines[index] = string.Join(",", cells) + kept;
                replaced = true;
                break;
            }

            if (!replaced)
            {
                var cells = new List<string> { key };
                while (cells.Count < 15)
                {
                    cells.Add("");
                }

                cells.AddRange(tail);
                lines.Add(string.Join(",", cells) + (extra ?? Blank(lines)));
            }

            Sort(lines);
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private static string After(string? text, string label)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            var at = text.IndexOf(label, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            var rest = text.Substring(at + label.Length);
            var stop = rest.IndexOf("  ", StringComparison.Ordinal);
            return (stop < 0 ? rest : rest.Substring(0, stop)).Trim();
        }

        private static string Net(string worth)
        {
            var slash = worth.IndexOf(" / ", StringComparison.Ordinal);
            return slash < 0 ? worth : worth.Substring(0, slash);
        }

        private static string Count(string? line, string name)
        {
            if (string.IsNullOrEmpty(line))
            {
                return "0";
            }

            var token = name + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "0";
            }

            var rest = line.Substring(at + token.Length);
            var end = 0;
            while (end < rest.Length && char.IsDigit(rest[end]))
            {
                end++;
            }

            return end == 0 ? "0" : rest.Substring(0, end);
        }

        private static string? LastSummary(string log, string day)
        {
            string? found = null;
            var lines = log.Split('\n');
            foreach (var raw in lines)
            {
                var line = raw.Trim().TrimEnd('\r');
                if (line.StartsWith("audit.summary ", StringComparison.Ordinal) && HasDay(line, day))
                {
                    found = line;
                }
            }

            return found;
        }

        private static string Actions(string log, string day)
        {
            var names = new List<string>();
            var lines = log.Split('\n');
            foreach (var raw in lines)
            {
                var line = raw.Trim().TrimEnd('\r');
                if (!line.StartsWith("audit.healed ", StringComparison.Ordinal) || !HasDay(line, day))
                {
                    continue;
                }

                var at = line.IndexOf("action=", StringComparison.Ordinal);
                if (at < 0)
                {
                    continue;
                }

                var rest = line.Substring(at + "action=".Length);
                var end = rest.IndexOf(' ');
                names.Add(end < 0 ? rest : rest.Substring(0, end));
            }

            return string.Join("|", names);
        }

        private static bool HasDay(string line, string day)
        {
            var token = "day=" + day;
            var at = 0;
            while (at < line.Length)
            {
                var found = line.IndexOf(token, at, StringComparison.Ordinal);
                if (found < 0)
                {
                    return false;
                }

                var after = found + token.Length;
                if (after >= line.Length || !char.IsDigit(line[after]))
                {
                    return true;
                }

                at = after;
            }

            return false;
        }

        private static bool Contains(string? text, string token)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(token, StringComparison.Ordinal) >= 0;
        }

        private static string? Extra(List<string> lines, string localAppData, string day)
        {
            if (lines[0] != ExtendedHeader
                || !int.TryParse(day, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                return null;
            }

            var cells = LogRouter.TelemetryCells(localAppData, number);
            return cells == null ? null : "," + string.Join(",", cells);
        }

        private static string Blank(List<string> lines)
        {
            return lines[0] == ExtendedHeader ? UnknownCells : "";
        }

        private static string Kept(IReadOnlyList<string> cells)
        {
            return cells.Count > BaseWidth ? "," + string.Join(",", cells.Skip(BaseWidth)) : "";
        }

        private static List<string> Normalize(List<string> lines, string localAppData)
        {
            var extended = lines.Count > 0 && TrimBom(lines[0]) == ExtendedHeader;
            lines = Normalize(lines);
            if (!extended && !LogRouter.IsOpen(localAppData))
            {
                return lines;
            }

            lines[0] = ExtendedHeader;
            for (var index = 1; index < lines.Count; index++)
            {
                var cells = lines[index].Split(',').ToList();
                if (cells.Count >= BaseWidth + 9)
                {
                    continue;
                }

                while (cells.Count < BaseWidth)
                {
                    cells.Add("0");
                }

                while (cells.Count < BaseWidth + 9)
                {
                    cells.Add("na");
                }

                lines[index] = string.Join(",", cells);
            }

            return lines;
        }

        private static List<string> Normalize(List<string> lines)
        {
            if (lines.Count == 0)
            {
                return new List<string> { Header };
            }

            var header = TrimBom(lines[0]);
            if (header == Header)
            {
                lines[0] = Header;
                return lines;
            }

            var width = Header.Split(',').Length;
            var migrated = new List<string> { Header };
            for (var index = 1; index < lines.Count; index++)
            {
                var line = lines[index].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }

                var cells = line.Split(',').ToList();
                while (cells.Count < width)
                {
                    cells.Add("0");
                }

                migrated.Add(string.Join(",", cells));
            }

            return migrated;
        }

        private static void Sort(List<string> lines)
        {
            if (lines.Count <= 2)
            {
                return;
            }

            var rows = new List<string>(lines.Count - 1);
            for (var index = 1; index < lines.Count; index++)
            {
                rows.Add(lines[index]);
            }

            rows.Sort((left, right) => DayCell(left).CompareTo(DayCell(right)));
            lines.RemoveRange(1, lines.Count - 1);
            lines.AddRange(rows);
        }

        private static int DayCell(string row)
        {
            var cells = row.Split(',');
            if (cells.Length == 0)
            {
                return 0;
            }

            return int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var day) ? day : 0;
        }

        private static string TrimBom(string value)
        {
            return string.IsNullOrEmpty(value) ? "" : value.TrimStart('\ufeff').TrimEnd('\r');
        }

        private static ForensicCounts Forensics(string log, string day)
        {
            var lines = DayLines(log, day);
            return new ForensicCounts(
                CountPrefix(lines, "spend.blocked "),
                CountPrefix(lines, "block.named "),
                Repeated(lines, "block.named "),
                CountPrefix(lines, "SILENT_NOOP "),
                CountPrefix(lines, "PARTIAL_MUTATION "),
                CountPrefix(lines, "crash.caught "),
                CountPrefix(lines, "breaker.tripped "),
                RollbackPaths(lines),
                CashGapAlerts(lines));
        }

        private static List<string> DayLines(string log, string day)
        {
            var lines = new List<string>();
            foreach (var raw in log.Split('\n'))
            {
                var line = raw.Trim().TrimEnd('\r');
                if (line.Length == 0 || !HasDay(line, day))
                {
                    continue;
                }

                lines.Add(line);
            }

            return lines;
        }

        private static int CountPrefix(List<string> lines, string prefix)
        {
            var total = 0;
            foreach (var line in lines)
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    total++;
                }
            }

            return total;
        }

        private static int Repeated(List<string> lines, string prefix)
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var line in lines)
            {
                if (!line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                seen.TryGetValue(line, out var count);
                seen[line] = count + 1;
            }

            var repeated = 0;
            foreach (var pair in seen)
            {
                if (pair.Value > 1)
                {
                    repeated += pair.Value - 1;
                }
            }

            return repeated;
        }

        private static int RollbackPaths(List<string> lines)
        {
            var total = 0;
            foreach (var line in lines)
            {
                if (line.IndexOf("mutation=rolled_back", StringComparison.Ordinal) >= 0
                    || line.IndexOf("mutation=dirty", StringComparison.Ordinal) >= 0)
                {
                    total++;
                }
            }

            return total;
        }

        private static int CashGapAlerts(List<string> lines)
        {
            var total = 0;
            foreach (var line in lines)
            {
                if (!line.StartsWith("spend.cash ", StringComparison.Ordinal))
                {
                    continue;
                }

                var gap = Field(line, "gap");
                if (gap.Length == 0 || gap == "0" || gap == "0.0" || gap == "0.00" || gap == "missing")
                {
                    continue;
                }

                total++;
            }

            return total;
        }

        private static string Field(string line, string name)
        {
            var token = name + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            var rest = line.Substring(at + token.Length);
            var end = rest.IndexOf(' ');
            return end < 0 ? rest : rest.Substring(0, end);
        }

        private readonly struct ForensicCounts
        {
            public ForensicCounts(
                int spendBlocked,
                int namedBlocks,
                int repeatedBlocks,
                int silentNoops,
                int partialMutations,
                int crashes,
                int breakerTrips,
                int rollbackPaths,
                int cashGapAlerts)
            {
                SpendBlocked = spendBlocked;
                NamedBlocks = namedBlocks;
                RepeatedBlocks = repeatedBlocks;
                SilentNoops = silentNoops;
                PartialMutations = partialMutations;
                Crashes = crashes;
                BreakerTrips = breakerTrips;
                RollbackPaths = rollbackPaths;
                CashGapAlerts = cashGapAlerts;
            }

            public int SpendBlocked { get; }

            public int NamedBlocks { get; }

            public int RepeatedBlocks { get; }

            public int SilentNoops { get; }

            public int PartialMutations { get; }

            public int Crashes { get; }

            public int BreakerTrips { get; }

            public int RollbackPaths { get; }

            public int CashGapAlerts { get; }

            public int Total =>
                SpendBlocked
                + NamedBlocks
                + RepeatedBlocks
                + SilentNoops
                + PartialMutations
                + Crashes
                + BreakerTrips
                + RollbackPaths
                + CashGapAlerts;
        }
    }
}
