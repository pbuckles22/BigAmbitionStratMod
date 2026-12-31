using System;

namespace ChaoticCEO
{
    public static class ShadowPlanner
    {
        public static PlaybookStep Decide(string? snapshot)
        {
            return WinDecide.Next(PlannerFacts.FromSnapshot(snapshot));
        }

        public static PlaybookStep Parse(string? line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return PlaybookStep.None();
            }

            var kind = Field(line, "kind");
            var detail = Detail(line);
            var chosen = Field(line, "chosen") == "true";
            if (kind.Length == 0)
            {
                return PlaybookStep.None();
            }

            return new PlaybookStep(kind, detail, chosen);
        }

        public static string Line(int day, PlaybookStep? step)
        {
            var pick = step ?? PlaybookStep.None();
            return "brain.decide version=" + CeoNote.Version
                + " day=" + day
                + " kind=" + pick.Kind
                + " detail=" + pick.Detail
                + " chosen=" + (pick.Chosen ? "true" : "false");
        }

        private static string Detail(string line)
        {
            const string token = " detail=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            var start = at + token.Length;
            var chosen = line.IndexOf(" chosen=", start, StringComparison.Ordinal);
            var text = chosen < 0 ? line.Substring(start) : line.Substring(start, chosen - start);
            return text.Trim();
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                if (line.StartsWith(key + "=", StringComparison.Ordinal))
                {
                    at = -1;
                }
                else
                {
                    return "";
                }
            }

            var start = at < 0 ? key.Length + 1 : at + token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }
    }
}
