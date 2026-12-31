namespace ChaoticCEO
{
    // 21.1.4. Brain decides in shadow. Link still executes the Link pick.
    public static class PlannerShadow
    {
        public static string Run(string localAppData, int day, PlannerFacts? facts)
        {
            if (string.IsNullOrEmpty(localAppData) || facts == null)
            {
                return "";
            }

            var snapshot = EmpireSnapshot.Build(
                day,
                "",
                "",
                "",
                System.Array.Empty<string>(),
                facts);
            if (!BrainHost.PushSnapshot(snapshot))
            {
                return "";
            }

            var decided = BrainHost.ReadDecide();
            if (string.IsNullOrEmpty(decided) || decided.IndexOf("brain.decide ", System.StringComparison.Ordinal) < 0)
            {
                return "";
            }

            var brain = ShadowPlanner.Parse(decided);
            var link = WinRun.Next(
                facts.Stage,
                facts.Opens,
                facts.PendingOpen,
                facts.Sites,
                facts.Cash,
                facts.Reserve,
                facts.Money,
                facts.Run,
                facts.OwnedHealth,
                facts.Tax,
                facts.TruckLoadFraction,
                facts.RequiredCourse,
                facts.RoiStores,
                facts.Hard,
                facts.OwnedLots,
                facts.LoanRoom,
                facts.OfficeLeap);
            var line = PlannerParity.Line(day, link, brain);
            LoadLog.Append(LoadLog.CeoLogPath(localAppData), line);
            return line;
        }
    }
}
