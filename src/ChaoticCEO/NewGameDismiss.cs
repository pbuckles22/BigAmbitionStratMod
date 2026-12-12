namespace ChaoticCEO
{
    public static class NewGameDismiss
    {
        // Matches UI.MainMenu.NewGamePanel.StoryMode / CustomGameMode statics.
        public const string StoryMode = "StoryMode";
        public const string CustomGameMode = "CustomGameMode";

        // StoryPanel lists Easy → Normal → Hard (index 0). Difficulty enum Easy=1 is not the list index.
        public const int EasyIndex = 0;

        public const string StartCall = "UI.MainMenu.StoryPanel.StartGame";

        public static bool NeedsStory(bool panelPresent, string? currentMode, string storyMode)
        {
            return panelPresent
                && !string.Equals(currentMode, storyMode, System.StringComparison.Ordinal);
        }

        public static bool NeedsEasy(bool storyPresent, bool easySelected)
        {
            return storyPresent && !easySelected;
        }

        public static bool ShouldStart(bool storyPresent, bool easySelected, bool alreadyNewGame)
        {
            return storyPresent && easySelected && !alreadyNewGame;
        }

        public static bool SkipFind(bool done)
        {
            return done;
        }

        // Stop NewGame Finds after this boot logged intro.newgame, or once a continue
        // has a loaded save and those panels are gone. The title screen has no save,
        // so absent panels stay a scan.
        public static bool ShouldSettle(bool alreadyNewGame, bool panelsAbsent = false, bool cityReady = false)
        {
            return alreadyNewGame || (panelsAbsent && cityReady);
        }
    }
}
