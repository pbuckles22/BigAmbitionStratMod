using System;

namespace ChaoticCEO
{
    public sealed class IntentPick
    {
        public IntentPick(PlaybookStep? step, bool clearPending)
        {
            Step = step ?? PlaybookStep.None();
            ClearPending = clearPending;
        }

        public PlaybookStep Step { get; }
        public bool ClearPending { get; }
    }

    public sealed class CutoverPick
    {
        public CutoverPick(PlaybookStep? step, string? source, bool thin, string? line)
        {
            Step = step ?? PlaybookStep.None();
            Source = source ?? "";
            Thin = thin;
            Line = line ?? "";
        }

        public PlaybookStep Step { get; }
        public string Source { get; }
        public bool Thin { get; }
        public string Line { get; }
    }

    public static class PlannerIntent
    {
        public static IntentPick Decide(PlannerFacts? facts)
        {
            var clear = false;
            var step = WinDecide.Next(facts ?? PlannerFacts.NewSave(0), ref clear);
            return new IntentPick(step, clear);
        }

        public static IntentPick FromDecide(string? line, bool clearPending)
        {
            return new IntentPick(ShadowPlanner.Parse(line), clearPending);
        }

        public static IntentPick Parse(string? line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf("brain.intent ", StringComparison.Ordinal) < 0)
            {
                return new IntentPick(PlaybookStep.None(), false);
            }

            var clear = Field(line, "clearPending") == "true";
            return new IntentPick(ShadowPlanner.Parse(line), clear);
        }

        public static CutoverPick Choose(PlaybookStep? brain, PlaybookStep? local, bool brainReady)
        {
            if (brainReady && brain != null && brain.Kind.Length > 0 && IsBrainKind(brain.Kind))
            {
                return new CutoverPick(brain, "brain", true, "");
            }

            return new CutoverPick(local ?? PlaybookStep.None(), "failsafe", false, "");
        }

        public static bool IsBrainKind(string? kind)
        {
            if (string.IsNullOrEmpty(kind))
            {
                return false;
            }

            switch (kind)
            {
                case "open":
                case "where":
                case "run":
                case "money":
                case "tax":
                case "close":
                case "layout":
                case "prices":
                case "supply":
                case "trucks":
                case "warehouses":
                case "managers":
                case "realestate":
                    return true;
                default:
                    return false;
            }
        }

        public static string Line(int day, PlaybookStep? step, bool clearPending)
        {
            var pick = step ?? PlaybookStep.None();
            return "brain.intent version=" + CeoNote.Version
                + " day=" + day
                + " kind=" + pick.Kind
                + " detail=" + pick.Detail
                + " chosen=" + (pick.Chosen ? "true" : "false")
                + " clearPending=" + (clearPending ? "true" : "false");
        }

        public static string CutoverLine(int day, CutoverPick pick)
        {
            var step = pick.Step ?? PlaybookStep.None();
            return "brain.intent version=" + CeoNote.Version
                + " day=" + day
                + " kind=" + step.Kind
                + " detail=" + step.Detail
                + " chosen=" + (step.Chosen ? "true" : "false")
                + " source=" + pick.Source
                + " thin=" + (pick.Thin ? "true" : "false");
        }

        public static string FailsafeLine(int day, string reason)
        {
            return "brain.failsafe version=" + CeoNote.Version
                + " day=" + day
                + " reason=" + (reason ?? "timeout");
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            var start = at + token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }
    }
}
