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

        // Hitch #1: after StartGame and the customizer is gone, never Find again this boot.
        private static bool _settled;

        // 18.2b.3: stop NewGamePanel / StoryPanel Finds after Story→Easy→StartGame.
        private static bool _newGameDone;
        private static bool _easySelected;
        private static MethodInfo? _selectOption;
        private static MethodInfo? _startStory;

        public static void Reset()
        {
            _startedThisPanel = false;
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
                    if (NewGameDismiss.ShouldSettle(already))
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
