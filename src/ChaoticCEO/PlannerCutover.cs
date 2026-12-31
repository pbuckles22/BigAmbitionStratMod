namespace ChaoticCEO
{
    // 21.1.5. Link executes the Brain intent. Clock, survival, hotkeys, and checkpoints stay on Link.
    public static class PlannerCutover
    {
        public static CutoverPick Pick(string localAppData, int day, PlannerFacts? facts)
        {
            if (facts == null)
            {
                return new CutoverPick(PlaybookStep.None(), "failsafe", false, "");
            }

            var snapshot = EmpireSnapshot.Build(
                day,
                "",
                "",
                "",
                System.Array.Empty<string>(),
                facts);
            var brainReady = false;
            IntentPick? intent = null;
            if (!string.IsNullOrEmpty(localAppData) && BrainHost.PushSnapshot(snapshot))
            {
                var raw = BrainHost.ReadIntent();
                if (!string.IsNullOrEmpty(raw) && raw.IndexOf("brain.intent ", System.StringComparison.Ordinal) >= 0)
                {
                    intent = PlannerIntent.Parse(raw);
                    brainReady = intent.Step.Kind.Length > 0 && PlannerIntent.IsBrainKind(intent.Step.Kind);
                }
            }

            CutoverPick pick;
            if (brainReady && intent != null)
            {
                if (intent.ClearPending)
                {
                    WinRun.ClearPending();
                }

                pick = PlannerIntent.Choose(intent.Step, PlaybookStep.None(), brainReady: true);
            }
            else
            {
                var local = WinRun.Next(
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
                pick = PlannerIntent.Choose(PlaybookStep.None(), local, brainReady: false);
                if (!string.IsNullOrEmpty(localAppData))
                {
                    LoadLog.Append(LoadLog.CeoLogPath(localAppData), PlannerIntent.FailsafeLine(day, "timeout"));
                }
            }

            var line = PlannerIntent.CutoverLine(day, pick);
            if (!string.IsNullOrEmpty(localAppData))
            {
                LoadLog.Append(LoadLog.CeoLogPath(localAppData), line);
            }

            return new CutoverPick(pick.Step, pick.Source, pick.Thin, line);
        }
    }
}
