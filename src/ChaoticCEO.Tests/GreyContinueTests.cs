using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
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

    [Fact]
    public void GreyCrawl_zeros_leftover_duration_once_and_does_not_skip_again()
    {
        Assert.True(GreyContinue.ShouldSkipFade(
            panelPresent: true,
            textShown: false,
            alreadyContinued: false,
            fadeAlreadySkipped: false));
        Assert.False(GreyContinue.ShouldSkipFade(
            panelPresent: true,
            textShown: false,
            alreadyContinued: false,
            fadeAlreadySkipped: true));
        Assert.True(GreyContinue.ShouldZeroDuration(
            fadeDone: true,
            durationBetween: 0.05f,
            alreadySkipped: false));
        Assert.False(GreyContinue.ShouldZeroDuration(
            fadeDone: true,
            durationBetween: 0.05f,
            alreadySkipped: true));
        Assert.False(GreyContinue.ShouldZeroDuration(
            fadeDone: false,
            durationBetween: 0.05f,
            alreadySkipped: false));
        Assert.False(GreyContinue.ShouldInstantClose());
        Assert.False(GreyContinue.TouchDuration());
        Assert.Equal("Intro.IntroToGameTransition.durationBetween", GreyContinue.DurationCall);
        Assert.Equal("Intro.IntroToGameTransition.Continue", GreyContinue.ContinueCall);

        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-crawl-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            var skipped = IntroDismiss.Record(
                root.FullName,
                1,
                "skipped",
                GreyContinue.DurationCall);
            var again = IntroDismiss.Record(
                root.FullName,
                1,
                "skipped",
                GreyContinue.DurationCall);
            Assert.StartsWith("intro.skipped ", skipped);
            Assert.Contains("call=" + GreyContinue.DurationCall, skipped);
            Assert.DoesNotContain("InstantClose", skipped);
            Assert.DoesNotContain("Continue", skipped);
            Assert.Equal("", again);
            Assert.True(IntroDismiss.Already(root.FullName, "skipped"));
            Assert.False(GreyContinue.ShouldZeroDuration(
                fadeDone: true,
                durationBetween: 0.05f,
                alreadySkipped: IntroDismiss.Already(root.FullName, "skipped")));
            Assert.False(IntroDismiss.Already(root.FullName, "closed"));
            Assert.False(IntroDismiss.Already(root.FullName, "continued"));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void GreyCrawl_already_zero_duration_does_not_log_skipped()
    {
        Assert.False(GreyContinue.ShouldZeroDuration(
            fadeDone: true,
            durationBetween: 0f,
            alreadySkipped: false));
        Assert.False(GreyContinue.ShouldSkipFade(
            panelPresent: true,
            textShown: true,
            alreadyContinued: false,
            fadeAlreadySkipped: false));

        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-crawl-zero-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.False(IntroDismiss.Already(root.FullName, "skipped"));
            Assert.False(GreyContinue.ShouldInstantClose());
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_grey_panel_fade_done_then_Continue_once()
    {
        // Chain: main menu Story → Easy → StartGame → customizer StartGame → grey panel → fade done → duration zero → Continue once
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-crawl-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            var storyOn = NewGameDismiss.NeedsStory(
                panelPresent: true,
                currentMode: NewGameDismiss.CustomGameMode,
                storyMode: NewGameDismiss.StoryMode);
            var easyOn = storyOn && NewGameDismiss.NeedsEasy(storyPresent: true, easySelected: false);
            var startStory = easyOn && NewGameDismiss.ShouldStart(
                storyPresent: true,
                easySelected: true,
                alreadyNewGame: false);
            var newgame = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            var named = newgame.StartsWith("intro.newgame ", System.StringComparison.Ordinal)
                && IntroDismiss.NeedsRandomName(customizerPresent: true, hasName: false);
            var startCustomizer = named && IntroDismiss.ShouldStart(
                customizerPresent: true,
                hasName: true,
                alreadyStarted: false);
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            var startedAlready = startCustomizer
                && started.StartsWith("intro.started ", System.StringComparison.Ordinal);
            var skipFade = GreyContinue.ShouldSkipFade(
                panelPresent: startedAlready,
                textShown: false,
                alreadyContinued: false,
                fadeAlreadySkipped: false);
            var fadeDone = skipFade;
            var secondSkip = GreyContinue.ShouldSkipFade(
                panelPresent: startedAlready,
                textShown: false,
                alreadyContinued: false,
                fadeAlreadySkipped: fadeDone);
            var zero = GreyContinue.ShouldZeroDuration(
                fadeDone,
                durationBetween: 0.05f,
                alreadySkipped: false);
            var skipped = IntroDismiss.Record(
                root.FullName,
                1,
                "skipped",
                GreyContinue.DurationCall);
            var skippedAlready = zero
                && skipped.StartsWith("intro.skipped ", System.StringComparison.Ordinal);
            var continueNow = GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: fadeDone,
                alreadyContinued: false);
            var continued = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                GreyContinue.ContinueCall);
            var continuedAlready = continueNow
                && continued.StartsWith("intro.continued ", System.StringComparison.Ordinal);
            Assert.False(secondSkip);
            Assert.False(GreyContinue.ShouldSkipFade(
                panelPresent: true,
                textShown: false,
                alreadyContinued: continuedAlready,
                fadeAlreadySkipped: fadeDone));
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: true,
                alreadyContinued: continuedAlready));
            Assert.False(GreyContinue.ShouldZeroDuration(
                fadeDone,
                durationBetween: 0.05f,
                alreadySkipped: skippedAlready));
            Assert.False(GreyContinue.ShouldInstantClose());
            Assert.Contains("call=" + GreyContinue.DurationCall, skipped);
            Assert.Contains("call=" + GreyContinue.ContinueCall, continued);
            Assert.DoesNotContain("InstantClose", skipped);
            Assert.DoesNotContain("InstantClose", continued);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_grey_panel_already_zero_still_Continues_once()
    {
        // Chain: main menu Story → Easy → StartGame → customizer StartGame → grey panel → fade done → Continue once
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-grey-crawl-zero-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            var newgame = IntroDismiss.Record(
                root.FullName,
                0,
                "newgame",
                NewGameDismiss.StartCall);
            var started = newgame.StartsWith("intro.newgame ", System.StringComparison.Ordinal)
                ? IntroDismiss.Record(
                    root.FullName,
                    1,
                    "started",
                    "Intro.IntroCharacterCustomizer.StartGame")
                : "";
            var startedAlready = started.StartsWith("intro.started ", System.StringComparison.Ordinal);
            var fadeDone = GreyContinue.ShouldSkipFade(
                panelPresent: startedAlready,
                textShown: false,
                alreadyContinued: false,
                fadeAlreadySkipped: false);
            var zero = GreyContinue.ShouldZeroDuration(
                fadeDone,
                durationBetween: 0f,
                alreadySkipped: false);
            var continued = fadeDone && !zero
                ? IntroDismiss.Record(
                    root.FullName,
                    1,
                    "continued",
                    GreyContinue.ContinueCall)
                : "";
            Assert.False(zero);
            Assert.False(IntroDismiss.Already(root.FullName, "skipped"));
            Assert.StartsWith("intro.continued ", continued);
            Assert.Contains("call=" + GreyContinue.ContinueCall, continued);
            Assert.False(GreyContinue.ShouldContinue(
                startedAlready,
                panelPresent: true,
                textShown: true,
                alreadyContinued: continued.StartsWith("intro.continued ", System.StringComparison.Ordinal)));
            Assert.False(GreyContinue.ShouldInstantClose());
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }
}
