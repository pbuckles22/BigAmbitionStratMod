using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChaoticCEO
{
    // 21.1.3. Read-only facts for Brain. Never a /save or .hsg payload.
    public static class EmpireSnapshot
    {
        public static string Build(
            int day,
            string? bar,
            string? health,
            string? controls,
            IReadOnlyList<string>? lines)
        {
            return Build(day, bar, health, controls, lines, null);
        }

        public static string Build(
            int day,
            string? bar,
            string? health,
            string? controls,
            IReadOnlyList<string>? lines,
            PlannerFacts? facts)
        {
            var text = new StringBuilder();
            text.Append("snapshot version=").Append(LoadVersion())
                .Append(" day=").Append(day.ToString(CultureInfo.InvariantCulture))
                .Append('\n');
            text.Append("hud ").Append(bar ?? "").Append('\n');
            text.Append("health ").Append(health ?? "").Append('\n');
            text.Append("controls ").Append(controls ?? "").Append('\n');
            if (lines != null)
            {
                foreach (var line in lines)
                {
                    if (string.IsNullOrEmpty(line) || !Keep(line))
                    {
                        continue;
                    }

                    text.Append("log ").Append(line.Trim()).Append('\n');
                }
            }

            if (facts != null)
            {
                text.Append(PlannerFacts.Format(facts));
            }

            return text.ToString();
        }

        public static bool IsReadOnly(string? body)
        {
            if (string.IsNullOrEmpty(body) || !body.StartsWith("snapshot ", StringComparison.Ordinal))
            {
                return false;
            }

            return body.IndexOf(".hsg", StringComparison.OrdinalIgnoreCase) < 0
                && body.IndexOf("/save", StringComparison.OrdinalIgnoreCase) < 0
                && body.IndexOf("GameInstance", StringComparison.Ordinal) < 0;
        }

        public static bool Keep(string line)
        {
            return Starts(line, "audit.summary ")
                || Starts(line, "audit.healed ")
                || Starts(line, "spend.store ")
                || Starts(line, "spend.blocked ")
                || Starts(line, "spend.cash ")
                || Starts(line, "block.named ")
                || Starts(line, "SILENT_NOOP ")
                || Starts(line, "PARTIAL_MUTATION ")
                || Starts(line, "crash.caught ")
                || Starts(line, "breaker.tripped ")
                || Starts(line, "factory.raw.capped ")
                || Starts(line, "loan.skipped ")
                || Starts(line, "loan.taken ")
                || Starts(line, "loan.repaid ")
                || Starts(line, "capex.held ")
                || Starts(line, "restock.held ")
                || Starts(line, "marketing.held ")
                || Starts(line, "marketing.started ")
                || Starts(line, "marketing.stopped ")
                || Starts(line, "marketing.usable ")
                || Starts(line, "health.check ")
                || line.IndexOf("mutation=rolled_back", StringComparison.Ordinal) >= 0
                || line.IndexOf("mutation=dirty", StringComparison.Ordinal) >= 0;
        }

        private static bool Starts(string line, string prefix)
        {
            return line.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static string LoadVersion()
        {
            return "1.28.5.2";
        }
    }
}
