using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class NewGameDismissTests
{
    [Fact]
    public void NewGameDismiss_needs_StoryMode_when_panel_shows_other_mode()
    {
        Assert.True(
            NewGameDismiss.NeedsStory(
                panelPresent: true,
                currentMode: NewGameDismiss.CustomGameMode,
                storyMode: NewGameDismiss.StoryMode));
        Assert.False(
            NewGameDismiss.NeedsStory(
                panelPresent: true,
                currentMode: NewGameDismiss.StoryMode,
                storyMode: NewGameDismiss.StoryMode));
        Assert.False(
            NewGameDismiss.NeedsStory(
                panelPresent: false,
                currentMode: NewGameDismiss.CustomGameMode,
                storyMode: NewGameDismiss.StoryMode));
    }

    [Fact]
    public void NewGameDismiss_needs_Easy_until_story_option_selected()
    {
        Assert.Equal(0, NewGameDismiss.EasyIndex);
        Assert.True(NewGameDismiss.NeedsEasy(storyPresent: true, easySelected: false));
        Assert.False(NewGameDismiss.NeedsEasy(storyPresent: true, easySelected: true));
        Assert.False(NewGameDismiss.NeedsEasy(storyPresent: false, easySelected: false));
    }

    [Fact]
    public void NewGameDismiss_starts_only_once_after_Easy()
    {
        Assert.True(
            NewGameDismiss.ShouldStart(
                storyPresent: true,
                easySelected: true,
                alreadyNewGame: false));
        Assert.False(
            NewGameDismiss.ShouldStart(
                storyPresent: true,
                easySelected: true,
                alreadyNewGame: true));
        Assert.False(
            NewGameDismiss.ShouldStart(
                storyPresent: true,
                easySelected: false,
                alreadyNewGame: false));
        Assert.False(
            NewGameDismiss.ShouldStart(
                storyPresent: false,
                easySelected: true,
                alreadyNewGame: false));
    }

    [Fact]
    public void NewGameDismiss_records_newgame_once_per_boot()
    {
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-newgame-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.False(IntroDismiss.Already(root.FullName, "newgame"));
            var line = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            var again = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            Assert.StartsWith("intro.newgame ", line);
            Assert.Contains("call=" + NewGameDismiss.StartCall, line);
            Assert.Equal("", again);
            Assert.True(IntroDismiss.Already(root.FullName, "newgame"));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void NewGameDismiss_title_screen_keeps_scanning_when_no_save_is_loaded()
    {
        // Harvest: 1.24.3.8 new game sat on Easy. The menu has no load screen, so
        // CityReady was true and the scan settled before New Game was clicked.
        Assert.False(IntroScan.SaveReady(savePresent: false, cityReady: true));
        Assert.True(IntroScan.SaveReady(savePresent: true, cityReady: true));
        Assert.False(IntroScan.SaveReady(savePresent: true, cityReady: false));
        var menuReady = IntroScan.SaveReady(savePresent: false, cityReady: true);
        Assert.False(NewGameDismiss.ShouldSettle(
            alreadyNewGame: false,
            panelsAbsent: true,
            cityReady: menuReady));
        Assert.False(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: menuReady,
            greyPresent: false));
    }

    [Fact]
    public void Chain_title_screen_then_Story_Easy_StartGame()
    {
        // Chain: title screen with no save → keep scanning → Story → Easy → StartGame
        var menuReady = IntroScan.SaveReady(savePresent: false, cityReady: true);
        Assert.False(NewGameDismiss.SkipFind(done: false));
        Assert.False(NewGameDismiss.ShouldSettle(
            alreadyNewGame: false,
            panelsAbsent: true,
            cityReady: menuReady));
        Assert.True(NewGameDismiss.NeedsStory(
            panelPresent: true,
            currentMode: NewGameDismiss.CustomGameMode,
            storyMode: NewGameDismiss.StoryMode));
        Assert.True(NewGameDismiss.NeedsEasy(storyPresent: true, easySelected: false));
        Assert.True(NewGameDismiss.ShouldStart(
            storyPresent: true,
            easySelected: true,
            alreadyNewGame: false));
        Assert.Equal("UI.MainMenu.StoryPanel.StartGame", NewGameDismiss.StartCall);
    }

    [Fact]
    public void Chain_continue_save_loaded_then_NewGame_find_settles()
    {
        // Chain: continue save loaded → SaveReady → NewGame find settles
        var cityReady = IntroScan.SaveReady(savePresent: true, cityReady: true);
        Assert.True(cityReady);
        Assert.True(NewGameDismiss.ShouldSettle(
            alreadyNewGame: false,
            panelsAbsent: true,
            cityReady: cityReady));
        Assert.True(IntroScan.ShouldSettle(
            customizerPresent: false,
            startedAlready: false,
            cityReady: cityReady,
            greyPresent: false));
        Assert.True(IntroScan.SkipFind(settled: true));
    }

    [Fact]
    public void NewGameDismiss_settles_find_only_after_newgame_this_boot()
    {
        Assert.False(NewGameDismiss.SkipFind(done: false));
        Assert.True(NewGameDismiss.SkipFind(done: true));
        Assert.True(NewGameDismiss.ShouldSettle(alreadyNewGame: true));
        Assert.False(NewGameDismiss.ShouldSettle(alreadyNewGame: false));
        Assert.True(NewGameDismiss.ShouldSettle(alreadyNewGame: false, panelsAbsent: true, cityReady: true));
        Assert.False(NewGameDismiss.ShouldSettle(alreadyNewGame: false, panelsAbsent: true, cityReady: false));
        Assert.False(NewGameDismiss.ShouldSettle(alreadyNewGame: false, panelsAbsent: false, cityReady: true));
    }

    [Fact]
    public void NewGameDismiss_ignores_newgame_from_prior_boot()
    {
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-newgame-boot-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            IntroDismiss.Record(root.FullName, 0, "newgame", NewGameDismiss.StartCall);
            Assert.True(IntroDismiss.Already(root.FullName, "newgame"));

            LoadLog.RecordPinned(root.FullName);
            Assert.False(IntroDismiss.Already(root.FullName, "newgame"));
            Assert.True(
                NewGameDismiss.ShouldStart(
                    storyPresent: true,
                    easySelected: true,
                    alreadyNewGame: false));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_main_menu_Story_Easy_StartGame_once()
    {
        // Chain: main menu → Story → Easy → StartGame
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-newgame-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            var mode = NewGameDismiss.CustomGameMode;
            Assert.True(
                NewGameDismiss.NeedsStory(true, mode, NewGameDismiss.StoryMode));
            mode = NewGameDismiss.StoryMode;
            Assert.False(
                NewGameDismiss.NeedsStory(true, mode, NewGameDismiss.StoryMode));

            var easySelected = false;
            Assert.True(NewGameDismiss.NeedsEasy(true, easySelected));
            easySelected = true;
            Assert.False(NewGameDismiss.NeedsEasy(true, easySelected));

            Assert.True(
                NewGameDismiss.ShouldStart(true, easySelected, alreadyNewGame: false));
            var line = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            Assert.False(
                NewGameDismiss.ShouldStart(
                    true,
                    easySelected,
                    IntroDismiss.Already(root.FullName, "newgame")));
            Assert.StartsWith("intro.newgame ", line);
            Assert.Contains("call=UI.MainMenu.StoryPanel.StartGame", line);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_newgame_then_customizer_StartGame()
    {
        // Chain: main menu → Story → Easy → StartGame → customizer StartGame
        var root = Directory.CreateDirectory(
            Path.Combine(
                Path.GetTempPath(),
                "ceo-newgame-intro-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.True(
                NewGameDismiss.ShouldStart(
                    storyPresent: true,
                    easySelected: true,
                    alreadyNewGame: false));
            var newgame = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            Assert.True(IntroDismiss.NeedsRandomName(true, hasName: false));
            Assert.True(IntroDismiss.ShouldStart(true, hasName: true, alreadyStarted: false));
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            Assert.StartsWith("intro.newgame ", newgame);
            Assert.StartsWith("intro.started ", started);
            Assert.True(IntroDismiss.Already(root.FullName, "newgame"));
            Assert.True(IntroDismiss.Already(root.FullName, "started"));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }
}
