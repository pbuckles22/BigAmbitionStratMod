using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class GreyContinueTests
{
    [Fact]
    public void GreyContinue_once_logs_intro_continued_without_skip()
    {
        Assert.False(GreyContinue.ShouldContinue(
            startedAlready: true,
            panelPresent: true,
            textShown: false,
            alreadyContinued: false));
        Assert.True(GreyContinue.ShouldFinishText(
            panelPresent: true,
            textShown: false,
            alreadyContinued: false));
        Assert.False(GreyContinue.ShouldFinishText(
            panelPresent: true,
            textShown: true,
            alreadyContinued: false));
        Assert.True(GreyContinue.TextShown(1f));
        Assert.False(GreyContinue.TextShown(0f));
        Assert.Equal(0.99f, GreyContinue.ShownAlpha);
        Assert.True(GreyContinue.ShouldContinue(
            startedAlready: true,
            panelPresent: true,
            textShown: true,
            alreadyContinued: false));
        Assert.False(GreyContinue.ShouldContinue(
            startedAlready: true,
            panelPresent: true,
            textShown: true,
            alreadyContinued: true));
        Assert.False(GreyContinue.ShouldContinue(
            startedAlready: true,
            panelPresent: false,
            textShown: true,
            alreadyContinued: false));
        Assert.False(GreyContinue.ShouldContinue(
            startedAlready: false,
            panelPresent: true,
            textShown: true,
            alreadyContinued: false));
        Assert.False(GreyContinue.ShouldInstantClose());
        Assert.False(GreyContinue.TouchDuration());
        Assert.Equal("Intro.IntroToGameTransition.Continue", GreyContinue.ContinueCall);

        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-continue-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            var line = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                GreyContinue.ContinueCall);
            var again = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                GreyContinue.ContinueCall);
            Assert.StartsWith("intro.continued ", line);
            Assert.Contains("call=Intro.IntroToGameTransition.Continue", line);
            Assert.DoesNotContain("Skip", line);
            Assert.DoesNotContain("InstantClose", line);
            Assert.DoesNotContain("durationBetween", line);
            Assert.Equal("", again);
            Assert.False(IntroDismiss.Already(root.FullName, "skipped"));
            Assert.False(IntroDismiss.Already(root.FullName, "closed"));
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready: true,
                panelPresent: true,
                textShown: true,
                alreadyContinued: IntroDismiss.Already(root.FullName, "continued")));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_customizer_StartGame_then_Continue_once()
    {
        // Chain: customizer StartGame → Continue once
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-continue-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.True(IntroDismiss.NeedsRandomName(customizerPresent: true, hasName: false));
            Assert.True(IntroDismiss.ShouldStart(
                customizerPresent: true,
                hasName: true,
                alreadyStarted: false));
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            var startedAlready = IntroDismiss.Already(root.FullName, "started");
            Assert.True(GreyContinue.ShouldFinishText(
                panelPresent: true,
                textShown: false,
                alreadyContinued: false));
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: false,
                alreadyContinued: false));
            Assert.True(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: true,
                alreadyContinued: false));
            Assert.False(GreyContinue.ShouldInstantClose());
            Assert.False(GreyContinue.TouchDuration());
            var continued = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                GreyContinue.ContinueCall);
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: true,
                alreadyContinued: IntroDismiss.Already(root.FullName, "continued")));
            Assert.StartsWith("intro.started ", started);
            Assert.Contains("call=Intro.IntroCharacterCustomizer.StartGame", started);
            Assert.StartsWith("intro.continued ", continued);
            Assert.Contains("call=" + GreyContinue.ContinueCall, continued);
            Assert.DoesNotContain("Skip", continued);
            Assert.DoesNotContain("InstantClose", continued);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void GreyContinue_holds_find_until_continued_or_city_without_panel()
    {
        Assert.False(GreyContinue.HoldFind(
            startedAlready: false,
            customizerPresent: false,
            panelPresent: true,
            alreadyContinued: false,
            cityReady: false));
        Assert.False(GreyContinue.HoldFind(
            startedAlready: true,
            customizerPresent: true,
            panelPresent: false,
            alreadyContinued: false,
            cityReady: false));
        Assert.True(GreyContinue.HoldFind(
            startedAlready: true,
            customizerPresent: false,
            panelPresent: false,
            alreadyContinued: false,
            cityReady: false));
        Assert.True(GreyContinue.HoldFind(
            startedAlready: true,
            customizerPresent: false,
            panelPresent: true,
            alreadyContinued: false,
            cityReady: true));
        Assert.False(GreyContinue.HoldFind(
            startedAlready: true,
            customizerPresent: false,
            panelPresent: false,
            alreadyContinued: false,
            cityReady: true));
        Assert.False(GreyContinue.HoldFind(
            startedAlready: true,
            customizerPresent: false,
            panelPresent: true,
            alreadyContinued: true,
            cityReady: false));
    }

    [Fact]
    public void Chain_newgame_StartGame_Continue_once_then_scan_settles()
    {
        // Chain: main menu Story → Easy → StartGame → customizer StartGame → Continue once → scan settles
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-continue-prefix-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.True(NewGameDismiss.NeedsStory(
                panelPresent: true,
                currentMode: NewGameDismiss.CustomGameMode,
                storyMode: NewGameDismiss.StoryMode));
            Assert.True(NewGameDismiss.NeedsEasy(storyPresent: true, easySelected: false));
            Assert.True(NewGameDismiss.ShouldStart(
                storyPresent: true,
                easySelected: true,
                alreadyNewGame: false));
            var newgame = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            Assert.True(IntroDismiss.NeedsRandomName(customizerPresent: true, hasName: false));
            Assert.True(IntroDismiss.ShouldStart(
                customizerPresent: true,
                hasName: true,
                alreadyStarted: false));
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            var startedAlready = started.StartsWith("intro.started ", System.StringComparison.Ordinal);
            Assert.True(GreyContinue.ShouldFinishText(
                panelPresent: true,
                textShown: false,
                alreadyContinued: false));
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: false,
                alreadyContinued: false));
            Assert.True(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: true,
                alreadyContinued: false));
            Assert.False(GreyContinue.ShouldInstantClose());
            Assert.False(GreyContinue.TouchDuration());
            var continued = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                GreyContinue.ContinueCall);
            var continuedAlready = continued.StartsWith("intro.continued ", System.StringComparison.Ordinal);
            Assert.False(GreyContinue.HoldFind(
                startedAlready,
                customizerPresent: false,
                panelPresent: true,
                alreadyContinued: continuedAlready,
                cityReady: false));
            Assert.True(IntroScan.ShouldSettle(customizerPresent: false, startedAlready: startedAlready));
            Assert.True(IntroScan.SkipFind(settled: true));
            Assert.True(TimeAdvance.SkipAllowed(
                day: 1,
                dayReady: true,
                openingDone: true,
                settled: true,
                introSettled: continuedAlready));
            Assert.StartsWith("intro.newgame ", newgame);
            Assert.Contains("call=" + NewGameDismiss.StartCall, newgame);
            Assert.Contains("call=" + GreyContinue.ContinueCall, continued);
            Assert.DoesNotContain("Skip", continued);
            Assert.DoesNotContain("InstantClose", continued);
            Assert.DoesNotContain("reason=esc", continued);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }
}
