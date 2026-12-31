using System;

namespace ChaoticCEO
{
    public static class PlannerParity
    {
        public static int Diffs(PlaybookStep? link, PlaybookStep? brain)
        {
            var left = link ?? PlaybookStep.None();
            var right = brain ?? PlaybookStep.None();
            if (left.Kind == right.Kind && left.Detail == right.Detail && left.Chosen == right.Chosen)
            {
                return 0;
            }

            return 1;
        }

        public static string Line(int day, PlaybookStep? link, PlaybookStep? brain)
        {
            var left = link ?? PlaybookStep.None();
            var right = brain ?? PlaybookStep.None();
            return "brain.parity version=" + CeoNote.Version
                + " day=" + day
                + " diffs=" + Diffs(left, right)
                + " link=" + left.Kind + ":" + left.Detail
                + " brain=" + right.Kind + ":" + right.Detail;
        }
    }
}
