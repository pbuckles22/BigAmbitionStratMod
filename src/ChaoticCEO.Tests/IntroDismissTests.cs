using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class IntroDismissTests
{
    [Fact]
    public void IntroDismiss_continues_only_once_while_panel_present()
    {
        Assert.True(IntroDismiss.ShouldContinue(introPresent: true, alreadyContinued: false));
        Assert.False(IntroDismiss.ShouldContinue(introPresent: true, alreadyContinued: true));
        Assert.False(IntroDismiss.ShouldContinue(introPresent: false, alreadyContinued: false));
        Assert.Equal(0f, IntroDismiss.InstantGap);
    }

    [Fact]
    public void IntroDismiss_starts_customizer_only_once_after_name()
    {
        Assert.True(IntroDismiss.NeedsRandomName(customizerPresent: true, hasName: false));
        Assert.True(IntroDismiss.ShouldStart(true, hasName: true, alreadyStarted: false));
        Assert.False(IntroDismiss.ShouldStart(true, hasName: true, alreadyStarted: true));
        Assert.False(IntroDismiss.ShouldStart(true, hasName: false, alreadyStarted: false));
    }

    [Fact]
    public void IntroDismiss_records_continued_and_started_separately_once_each()
    {
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-intro-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.False(IntroDismiss.Already(root.FullName, "started"));
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            Assert.True(IntroDismiss.Already(root.FullName, "started"));
            var continued = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                "Intro.IntroToGameTransition.Continue");
            var again = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                "Intro.IntroToGameTransition.Continue");
            Assert.StartsWith("intro.started ", started);
            Assert.StartsWith("intro.continued ", continued);
            Assert.Equal("", again);
            Assert.False(IntroDismiss.ShouldContinue(true, IntroDismiss.Already(root.FullName, "continued")));
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void IntroDismiss_ignores_intro_lines_from_prior_boot()
    {
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-intro-boot-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                "Intro.IntroToGameTransition.Continue");
            Assert.True(IntroDismiss.Already(root.FullName, "continued"));

            LoadLog.RecordPinned(root.FullName);
            Assert.False(IntroDismiss.Already(root.FullName, "continued"));
            var again = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                "Intro.IntroToGameTransition.Continue");
            Assert.StartsWith("intro.continued ", again);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }

    [Fact]
    public void Chain_customizer_start_then_one_shot_continue()
    {
        // Chain: customizer → StartGame → grey Continue once (no re-click)
        var root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-intro-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            LoadLog.RecordPinned(root.FullName);
            Assert.True(IntroDismiss.ShouldStart(true, true, alreadyStarted: false));
            var started = IntroDismiss.Record(
                root.FullName,
                1,
                "started",
                "Intro.IntroCharacterCustomizer.StartGame");
            Assert.True(IntroDismiss.ShouldContinue(true, alreadyContinued: false));
            var continued = IntroDismiss.Record(
                root.FullName,
                1,
                "continued",
                "Intro.IntroToGameTransition.Continue");
            Assert.False(
                IntroDismiss.ShouldContinue(
                    true,
                    IntroDismiss.Already(root.FullName, "continued")));
            Assert.StartsWith("intro.started ", started);
            Assert.StartsWith("intro.continued ", continued);
        }
        finally
        {
            Directory.Delete(root.FullName, true);
        }
    }
}
