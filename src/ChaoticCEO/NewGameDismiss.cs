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

        // Only stop NewGame Finds after this boot already logged intro.newgame.
        // Absent panels are normal on the title screen — keep scanning.
        public static bool ShouldSettle(bool alreadyNewGame)
        {
            return alreadyNewGame;
        }
    }
}
