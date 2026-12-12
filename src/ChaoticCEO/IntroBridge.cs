using System.Reflection;
using Character.Customization;
using Intro;
using UI.MainMenu;
using UnityEngine;

namespace ChaoticCEO
{
    public static class IntroBridge
    {
        // Per panel appearance — reset when the object is gone so a second new game
        // in the same boot can dismiss again. Log Already is boot-scoped separately.
        private static bool _startedThisPanel;
        private static bool _continuedThisPanel;
        private static bool _fadeSkippedThisPanel;
        private static FieldInfo? _durationBetween;

        // Hitch #1: after Continue (or the city is up with no grey panel), never Find again.
        private static bool _settled;

        // 18.2b.3: stop NewGamePanel / StoryPanel Finds after Story→Easy→StartGame.
        private static bool _newGameDone;
        private static bool _easySelected;
        private static MethodInfo? _selectOption;
        private static MethodInfo? _startStory;

        public static void Reset()
        {
            _startedThisPanel = false;
            _continuedThisPanel = false;
            _fadeSkippedThisPanel = false;
            _settled = false;
            _newGameDone = false;
            _easySelected = false;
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

            var newGameLine = TryNewGame(localAppData, day);
            if (!string.IsNullOrEmpty(newGameLine))
            {
                return newGameLine;
            }

            // 18.2b.5: one Continue after StartGame. One Skip finishes the fade.
            // 18.2b.6: durationBetween=0 only when that fade still crawls. No InstantClose.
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
                    var alreadyContinued = _continuedThisPanel
                        || IntroDismiss.Already(localAppData, "continued");
                    IntroToGameTransition? grey = null;
                    var textShown = false;
                    if (customizer == null && alreadyStarted && !alreadyContinued)
                    {
                        using (PerfProbe.Measure(TimingPhase.SceneScan))
                        {
                            grey = Object.FindObjectOfType<IntroToGameTransition>();
                        }

                        if (grey != null)
                        {
                            textShown = GreyContinue.TextShown(MinTextAlpha(grey));
                            if (GreyContinue.ShouldSkipFade(
                                    true,
                                    textShown,
                                    alreadyContinued,
                                    _fadeSkippedThisPanel)
                                && !GreyContinue.ShouldInstantClose()
                                && !GreyContinue.TouchDuration())
                            {
                                grey.Skip();
                                _fadeSkippedThisPanel = true;
                            }

                            if (_fadeSkippedThisPanel)
                            {
                                textShown = true;
                            }

                            if (GreyContinue.ShouldZeroDuration(
                                    _fadeSkippedThisPanel || textShown,
                                    DurationBetween(grey),
                                    IntroDismiss.Already(localAppData, "skipped"))
                                && !GreyContinue.ShouldInstantClose())
                            {
                                ZeroDuration(grey);
                                return IntroDismiss.Record(
                                    localAppData,
                                    day,
                                    "skipped",
                                    GreyContinue.DurationCall);
                            }
                        }
                    }

                    if (IntroScan.ShouldSettle(customizer != null, alreadyStarted, CityReadyNow(), grey != null)
                        && !GreyContinue.HoldFind(
                            alreadyStarted,
                            customizer != null,
                            grey != null,
                            alreadyContinued,
                            CityReadyNow()))
                    {
                        _settled = true;
                        _startedThisPanel = false;
                        _continuedThisPanel = false;
                        _fadeSkippedThisPanel = false;
                        return null;
                    }

                    if (customizer == null)
                    {
                        _startedThisPanel = false;
                        if (GreyContinue.ShouldContinue(
                                alreadyStarted,
                                grey != null,
                                textShown,
                                alreadyContinued)
                            && !GreyContinue.ShouldInstantClose()
                            && !GreyContinue.TouchDuration())
                        {
                            grey!.Continue();
                            _continuedThisPanel = true;
                            return IntroDismiss.Record(
                                localAppData,
                                day,
                                "continued",
                                GreyContinue.ContinueCall);
                        }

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

        private static string? TryNewGame(string localAppData, int day)
        {
            if (NewGameDismiss.SkipFind(_newGameDone))
            {
                return null;
            }

            try
            {
                using (PerfProbe.Measure(TimingPhase.IntroLive))
                {
                    NewGamePanel? panel;
                    StoryPanel? story;
                    using (PerfProbe.Measure(TimingPhase.SceneScan))
                    {
                        panel = Object.FindObjectOfType<NewGamePanel>();
                        story = Object.FindObjectOfType<StoryPanel>();
                    }

                    var already = IntroDismiss.Already(localAppData, "newgame");
                    if (NewGameDismiss.ShouldSettle(already, panel == null && story == null, CityReadyNow()))
                    {
                        _newGameDone = true;
                        return null;
                    }

                    if (panel == null && story == null)
                    {
                        _easySelected = false;
                        return null;
                    }

                    if (NewGameDismiss.NeedsStory(
                            panel != null,
                            NewGamePanel.GameMode,
                            NewGameDismiss.StoryMode))
                    {
                        panel!.ShowPanel(NewGameDismiss.StoryMode);
                        return null;
                    }

                    if (NewGameDismiss.NeedsEasy(story != null, _easySelected))
                    {
                        SelectEasy(story!);
                        _easySelected = true;
                        return null;
                    }

                    if (NewGameDismiss.ShouldStart(story != null, _easySelected, already))
                    {
                        StartStory(story!);
                        _newGameDone = true;
                        return IntroDismiss.Record(
                            localAppData,
                            day,
                            "newgame",
                            NewGameDismiss.StartCall);
                    }

                    return null;
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.5", "");
                return null;
            }
        }

        private static void SelectEasy(StoryPanel story)
        {
            _selectOption ??= typeof(StoryPanel).GetMethod(
                "SelectOption",
                BindingFlags.Instance | BindingFlags.NonPublic);
            _selectOption?.Invoke(story, new object[] { NewGameDismiss.EasyIndex });
        }

        private static void StartStory(StoryPanel story)
        {
            _startStory ??= typeof(StoryPanel).GetMethod(
                "StartGame",
                BindingFlags.Instance | BindingFlags.NonPublic);
            _startStory?.Invoke(story, null);
        }

        private static float DurationBetween(IntroToGameTransition grey)
        {
            _durationBetween ??= typeof(IntroToGameTransition).GetField(
                "durationBetween",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (_durationBetween == null)
            {
                return 0f;
            }

            var value = _durationBetween.GetValue(grey);
            return value is float seconds ? seconds : 0f;
        }

        private static void ZeroDuration(IntroToGameTransition grey)
        {
            _durationBetween?.SetValue(grey, 0f);
        }

        private static float MinTextAlpha(IntroToGameTransition grey)
        {
            var min = 1f;
            var any = false;
            foreach (Transform child in grey.transform)
            {
                var group = child.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    continue;
                }

                any = true;
                if (group.alpha < min)
                {
                    min = group.alpha;
                }
            }

            return any ? min : 0f;
        }

        private static bool CityReadyNow()
        {
            try
            {
                var screenUp = InstanceBehavior<UI.Load.LoadingScreen>.Instance != null;
                return IntroScan.SaveReady(
                    SaveGameManager.Current != null,
                    TimeAdvance.CityReady(UI.Load.LoadScene.isLoading, screenUp));
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "IntroBridge.Live.6", "");
                return false;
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
