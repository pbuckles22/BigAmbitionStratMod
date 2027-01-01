using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChaoticCEO
{
    // 21.1.3. Brain telemetry, store_daily, and DREAM rows from a read-only snapshot.
    public static class BrainAnalytics
    {
        public const string TelemetryHeader = "day,cash,netWorth,profit,stage,unconnected,emptySlots,dry,mixed,unstaffed,missingPlans,cashBelowReserve,pinMismatch,healed,actions,spendBlocked,namedBlocks,repeatedBlocks,silentNoops,partialMutations,crashes,breakerTrips,rollbackPaths,cashGapAlerts,forensicAnomalies";
        public const string DailyHeader = "schema,run_id,ts_utc,version,day,node_id,kind,sales,goods,wages,rent,marketing,theft,license,ongoing,profit,promo,peak,floor90,fitted,mktMiss,mktMissCap,health,drySkus,debt,dailyInterest,reserve";

        private static readonly Dictionary<string, (string Domain, string Action)> Decided =
            new Dictionary<string, (string, string)>(StringComparer.Ordinal)
            {
                ["factory.raw.capped"] = ("factory", "raw_capped"),
                ["loan.skipped"] = ("loan", "loan_skipped"),
                ["loan.taken"] = ("loan", "loan_taken"),
                ["loan.repaid"] = ("loan", "loan_repaid"),
                ["capex.held"] = ("capex", "capex_held"),
                ["restock.held"] = ("supply", "restock_held"),
                ["marketing.held"] = ("marketing", "marketing_held"),
                ["marketing.started"] = ("marketing", "marketing_started"),
                ["marketing.stopped"] = ("marketing", "marketing_stopped"),
            };

        public static string Compute(string? snapshot)
        {
            var parsed = Parse(snapshot);
            var text = new StringBuilder();
            var telemetry = TelemetryRow(parsed);
            var daily = DailyRows(parsed);
            var decisions = DecisionRows(parsed);
            text.Append("brain.analytics day=").Append(parsed.Day.ToString(CultureInfo.InvariantCulture))
                .Append(" telemetry=1 daily=").Append(daily.Count.ToString(CultureInfo.InvariantCulture))
                .Append(" decisions=").Append(decisions.Count.ToString(CultureInfo.InvariantCulture))
                .Append('\n');
            text.Append("telemetry.header ").Append(TelemetryHeader).Append('\n');
            text.Append("telemetry.row ").Append(telemetry).Append('\n');
            text.Append("daily.header ").Append(DailyHeader).Append('\n');
            foreach (var row in daily)
            {
                text.Append("daily.row ").Append(row).Append('\n');
            }

            foreach (var row in decisions)
            {
                text.Append("decision.row ").Append(row).Append('\n');
            }

            return text.ToString();
        }

        public static string TelemetryCsv(string analytics)
        {
            var header = FieldLine(analytics, "telemetry.header ");
            var row = FieldLine(analytics, "telemetry.row ");
            if (header.Length == 0 || row.Length == 0)
            {
                return "";
            }

            return header + "\n" + row + "\n";
        }

        public static string DailyCsv(string analytics)
        {
            var header = FieldLine(analytics, "daily.header ");
            if (header.Length == 0)
            {
                return "";
            }

            var text = new StringBuilder();
            text.Append(header).Append('\n');
            foreach (var row in FieldLines(analytics, "daily.row "))
            {
                text.Append(row).Append('\n');
            }

            return text.ToString();
        }

        public static string DecisionsJsonl(string analytics)
        {
            var text = new StringBuilder();
            foreach (var row in FieldLines(analytics, "decision.row "))
            {
                text.Append(row).Append('\n');
            }

            return text.ToString();
        }

        private static Parsed Parse(string? snapshot)
        {
            var parsed = new Parsed();
            if (string.IsNullOrEmpty(snapshot))
            {
                return parsed;
            }

            foreach (var raw in snapshot.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.StartsWith("snapshot ", StringComparison.Ordinal))
                {
                    parsed.Day = IntField(line, "day");
                    parsed.Version = TextField(line, "version");
                }
                else if (line.StartsWith("hud ", StringComparison.Ordinal))
                {
                    parsed.Bar = line.Substring(4);
                }
                else if (line.StartsWith("health ", StringComparison.Ordinal))
                {
                    parsed.Health = line.Substring(7);
                }
                else if (line.StartsWith("controls ", StringComparison.Ordinal))
                {
                    parsed.Controls = line.Substring(9);
                }
                else if (line.StartsWith("log ", StringComparison.Ordinal))
                {
                    parsed.Lines.Add(line.Substring(4));
                }
            }

            if (parsed.Day <= 0)
            {
                parsed.Day = IntAfter(parsed.Bar, "Day ");
            }

            return parsed;
        }

        private static string TelemetryRow(Parsed parsed)
        {
            var summary = "";
            var actions = new List<string>();
            foreach (var line in parsed.Lines)
            {
                if (line.StartsWith("audit.summary ", StringComparison.Ordinal))
                {
                    summary = line;
                }

                if (!line.StartsWith("audit.healed ", StringComparison.Ordinal))
                {
                    continue;
                }

                var action = TextField(line, "action");
                if (action.Length > 0)
                {
                    actions.Add(action);
                }
            }

            var spendBlocked = CountPrefix(parsed.Lines, "spend.blocked ");
            var namedBlocks = CountPrefix(parsed.Lines, "block.named ");
            var repeated = Repeated(parsed.Lines, "block.named ");
            var silent = CountPrefix(parsed.Lines, "SILENT_NOOP ");
            var partial = CountPrefix(parsed.Lines, "PARTIAL_MUTATION ");
            var crashes = CountPrefix(parsed.Lines, "crash.caught ");
            var breakers = CountPrefix(parsed.Lines, "breaker.tripped ");
            var rollback = Rollback(parsed.Lines);
            var cashGaps = CashGaps(parsed.Lines);
            var forensic = spendBlocked + namedBlocks + repeated + silent + partial + crashes + breakers + rollback + cashGaps;
            return string.Join(
                ",",
                parsed.Day.ToString(CultureInfo.InvariantCulture),
                After(parsed.Bar, "Cash "),
                Net(After(parsed.Bar, "Net worth ")),
                After(parsed.Bar, "Profit "),
                After(parsed.Bar, "Stage "),
                Count(parsed.Health, "unconnected"),
                Count(parsed.Health, "emptySlots"),
                Count(summary, "dry"),
                Count(summary, "mixed"),
                Count(summary, "unstaffed"),
                Count(parsed.Health, "missingPlans"),
                Count(summary, "cashBelowReserve"),
                Count(summary, "pinMismatch"),
                Count(parsed.Health, "healed"),
                string.Join("|", actions),
                spendBlocked.ToString(CultureInfo.InvariantCulture),
                namedBlocks.ToString(CultureInfo.InvariantCulture),
                repeated.ToString(CultureInfo.InvariantCulture),
                silent.ToString(CultureInfo.InvariantCulture),
                partial.ToString(CultureInfo.InvariantCulture),
                crashes.ToString(CultureInfo.InvariantCulture),
                breakers.ToString(CultureInfo.InvariantCulture),
                rollback.ToString(CultureInfo.InvariantCulture),
                cashGaps.ToString(CultureInfo.InvariantCulture),
                forensic.ToString(CultureInfo.InvariantCulture));
        }

        private static List<string> DailyRows(Parsed parsed)
        {
            var rows = new List<string>();
            var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            foreach (var line in parsed.Lines)
            {
                if (!line.StartsWith("spend.store ", StringComparison.Ordinal))
                {
                    continue;
                }

                var day = TextField(line, "day");
                var node = TextField(line, "street") + " " + TextField(line, "number");
                var kind = Or(TextField(line, "kind"), "na");
                rows.Add(string.Join(
                    ",",
                    "1",
                    "brain",
                    stamp,
                    parsed.Version.Length > 0 ? parsed.Version : "1.28.5.3",
                    day,
                    node.Trim(),
                    kind,
                    Or(TextField(line, "sales"), "na"),
                    Or(TextField(line, "goods"), "na"),
                    Or(TextField(line, "wages"), "na"),
                    Or(TextField(line, "rent"), "na"),
                    Or(TextField(line, "marketing"), "na"),
                    Or(TextField(line, "theft"), "na"),
                    Or(TextField(line, "license"), "na"),
                    Or(TextField(line, "ongoing"), "na"),
                    Or(TextField(line, "profit"), "na"),
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na",
                    "na"));
            }

            return rows;
        }

        private static List<string> DecisionRows(Parsed parsed)
        {
            var rows = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            foreach (var line in parsed.Lines)
            {
                var space = line.IndexOf(' ');
                if (space <= 0)
                {
                    continue;
                }

                var name = line.Substring(0, space);
                if (!Decided.TryGetValue(name, out var decided))
                {
                    continue;
                }

                var node = TextField(line, "street");
                var number = TextField(line, "number");
                if (node.Length > 0 && number.Length > 0)
                {
                    node = node + " " + number;
                }
                else if (TextField(line, "warehouse").Length > 0)
                {
                    node = TextField(line, "warehouse");
                }
                else
                {
                    node = "empire";
                }

                var reason = TextField(line, "reason");
                if (reason.Length == 0)
                {
                    reason = Or(TextField(line, "rawCapBy"), "none");
                }

                var key = string.Join("\n", name, node, TextField(line, "item"), TextField(line, "target"), TextField(line, "due"), reason);
                if (!seen.Add(key))
                {
                    continue;
                }

                var day = IntField(line, "day");
                if (day <= 0)
                {
                    day = parsed.Day;
                }

                var json = new StringBuilder();
                json.Append("{\"schema\":1,\"run_id\":\"brain\",\"ts_utc\":\"").Append(stamp)
                    .Append("\",\"version\":\"").Append(parsed.Version.Length > 0 ? parsed.Version : "1.28.5.3")
                    .Append("\",\"day\":").Append(day.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"domain\":\"").Append(decided.Domain)
                    .Append("\",\"action\":\"").Append(decided.Action)
                    .Append("\",\"reason\":\"").Append(reason)
                    .Append("\",\"node_id\":\"").Append(node)
                    .Append("\",\"item_id\":\"").Append(TextField(line, "item"))
                    .Append("\",\"target\":\"").Append(TextField(line, "target"))
                    .Append("\",\"state\":{");
                var avail = TextField(line, "avail");
                if (avail.Length > 0)
                {
                    json.Append("\"avail\":").Append(avail);
                }

                json.Append("}}");
                rows.Add(json.ToString());
            }

            return rows;
        }

        private static string FieldLine(string text, string prefix)
        {
            foreach (var row in FieldLines(text, prefix))
            {
                return row;
            }

            return "";
        }

        private static List<string> FieldLines(string text, string prefix)
        {
            var rows = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return rows;
            }

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    rows.Add(line.Substring(prefix.Length));
                }
            }

            return rows;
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

        private static int Rollback(List<string> lines)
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

        private static int CashGaps(List<string> lines)
        {
            var total = 0;
            foreach (var line in lines)
            {
                if (!line.StartsWith("spend.cash ", StringComparison.Ordinal))
                {
                    continue;
                }

                var gap = TextField(line, "gap");
                if (gap.Length == 0 || gap == "0" || gap == "0.0" || gap == "0.00" || gap == "missing")
                {
                    continue;
                }

                total++;
            }

            return total;
        }

        private static int IntAfter(string? text, string label)
        {
            var value = After(text, label);
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        }

        private static int IntField(string line, string name)
        {
            return int.TryParse(TextField(line, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        }

        private static string TextField(string line, string name)
        {
            var token = name + "=";
            var at = 0;
            while (at < line.Length)
            {
                var found = line.IndexOf(token, at, StringComparison.Ordinal);
                if (found < 0)
                {
                    return "";
                }

                if (found > 0 && line[found - 1] != ' ')
                {
                    at = found + token.Length;
                    continue;
                }

                var start = found + token.Length;
                var end = line.IndexOf(' ', start);
                return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
            }

            return "";
        }

        private static string Or(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private sealed class Parsed
        {
            public int Day;
            public string Version = "";
            public string Bar = "";
            public string Health = "";
            public string Controls = "";
            public List<string> Lines { get; } = new List<string>();
        }
    }
}
