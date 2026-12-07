using Character.Customization;
using Intro;
using UI.Monologues;
using UnityEngine;

namespace ChaoticCEO
{
    public static class IntroBridge
    {
        // Per panel appearance — reset when the object is gone so a second new game
        // in the same boot can dismiss again. Log Already is boot-scoped separately.
        private static bool _startedThisPanel;
        private static bool _continuedThisPanel;
        private static bool _closedThisPanel;

        public static string? Live(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            var day = CurrentDay();

            // Character customizer first — StartGame then shows the grey CONTINUE.
            try
            {
                var customizer = Object.FindObjectOfType<IntroCharacterCustomizer>();
                if (customizer == null)
                {
                    _startedThisPanel = false;
                }
                else
                {
                    var alreadyStarted = _startedThisPanel
                        || IntroDismiss.Already(localAppData, "started");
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

                    // Do not hammer StartGame or touch CONTINUE while the customizer is up.
                    return null;
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.4", "");
            }

            try
            {
                var intro = Object.FindObjectOfType<IntroToGameTransition>();
                if (intro == null)
                {
                    _continuedThisPanel = false;
                }
                else
                {
                    var already = _continuedThisPanel
                        || IntroDismiss.Already(localAppData, "continued");
                    if (IntroDismiss.ShouldContinue(true, already))
                    {
                        // One-shot only. Re-calling Continue every tick freezes the button
                        // (manual click dies too). Skip alone speeds text but does not leave.
                        intro.durationBetween = IntroDismiss.InstantGap;
                        intro.Skip();
                        intro.Continue();
                        _continuedThisPanel = true;
                        return IntroDismiss.Record(
                            localAppData,
                            day,
                            "continued",
                            "Intro.IntroToGameTransition.Continue");
                    }
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.2", "");
            }

            try
            {
                var mono = Object.FindObjectOfType<MonologueUI>();
                if (mono == null || !mono.IsUp)
                {
                    _closedThisPanel = false;
                }
                else
                {
                    var alreadyClosed = _closedThisPanel
                        || IntroDismiss.Already(localAppData, "closed");
                    if (IntroDismiss.ShouldCloseMonologue(true, alreadyClosed))
                    {
                        mono.InstantClose();
                        _closedThisPanel = true;
                        return IntroDismiss.Record(
                            localAppData,
                            day,
                            "closed",
                            "UI.Monologues.MonologueUI.InstantClose");
                    }
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.3", "");
            }

            return null;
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
