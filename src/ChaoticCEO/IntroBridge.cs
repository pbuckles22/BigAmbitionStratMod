using Character.Customization;
using Intro;
using UnityEngine;

namespace ChaoticCEO
{
    public static class IntroBridge
    {
        // Per panel appearance — reset when the object is gone so a second new game
        // in the same boot can dismiss again. Log Already is boot-scoped separately.
        private static bool _startedThisPanel;

        // Hitch #1: after StartGame and the customizer is gone, never Find again this boot.
        private static bool _settled;

        public static void Reset()
        {
            _startedThisPanel = false;
            _settled = false;
        }

        public static string? Live(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            if (IntroScan.SkipFind(_settled))
            {
                return null;
            }

            var day = CurrentDay();

            // 18.2b.4a.1: name + StartGame only. Grey Continue / InstantClose parked
            // (black screen / stutter after auto-dismiss).
            try
            {
                using (PerfProbe.Measure(TimingPhase.IntroLive))
                {
                    IntroCharacterCustomizer? customizer;
                    using (PerfProbe.Measure(TimingPhase.SceneScan))
                    {
                        customizer = Object.FindObjectOfType<IntroCharacterCustomizer>();
                    }

                    var alreadyStarted = _startedThisPanel
                        || IntroDismiss.Already(localAppData, "started");
                    if (IntroScan.ShouldSettle(customizer != null, alreadyStarted))
                    {
                        _settled = true;
                        _startedThisPanel = false;
                        return null;
                    }

                    if (customizer == null)
                    {
                        _startedThisPanel = false;
                        return null;
                    }

                    var picker = customizer.characterNamePicker;
                    var hasName = picker != null && picker.HasANameSet;
                    if (IntroDismiss.NeedsRandomName(true, hasName))
                    {
                        picker!.SetRandomName();
                        picker.UpdateName();
                        hasName = picker.HasANameSet;
                    }

                    if (IntroDismiss.ShouldStart(true, hasName, alreadyStarted))
                    {
                        customizer.StartGame();
                        _startedThisPanel = true;
                        return IntroDismiss.Record(
                            localAppData,
                            day,
                            "started",
                            "Intro.IntroCharacterCustomizer.StartGame");
                    }

                    // Do not hammer StartGame while the customizer is up.
                    return null;
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.4", "");
                return null;
            }
        }

        private static int CurrentDay()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? 0 : current.Day;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.1", "");
                return 0;
            }
        }
    }
}
