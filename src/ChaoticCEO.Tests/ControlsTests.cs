using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class ControlsTests
{
    private sealed class ControlsTempDir : IDisposable
    {
        public ControlsTempDir()
        {
            Path = Directory.CreateTempSubdirectory("ceo-controls").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }

    [Fact]
    public void Controls_execute_names_each_roadmap_step()
    {
        var lines = new[]
        {
            new PanelLine("close", "step", "ba:street_fourthavenue", 28, "Close Fourth Avenue 28."),
            new PanelLine("open", "step", "ba:street_fifthavenue", 36, "Open Fifth Avenue 36."),
            new PanelLine("move", "logistics", "ba:street_side", 9, "Move the store."),
        };

        var buttons = Controls.Execute(lines);
        var close = buttons[0];
        var open = buttons[1];

        Assert.Equal(2, buttons.Count);
        Assert.Equal("Execute", close.Label);
        Assert.Equal("close", close.Kind);
        Assert.Equal("ba:street_fourthavenue", close.Street);
        Assert.Equal(28, close.Number);
        Assert.Equal(
            "action=execute kind=close street=ba:street_fourthavenue number=28",
            Controls.Press(close));
        Assert.Equal("Execute", open.Label);
        Assert.Equal("open", open.Kind);
        Assert.Equal("ba:street_fifthavenue", open.Street);
        Assert.Equal(36, open.Number);
        Assert.DoesNotContain(buttons, button => button.Kind == "move");
    }

    [Fact]
    public void Controls_execute_all_is_the_7_12_button()
    {
        var row = Controls.Row(autopilot: true, dryRun: false);
        var buttons = Controls.Buttons(autopilot: true, dryRun: false);

        Assert.Equal("Execute all", Controls.ExecuteAll);
        Assert.Equal("7.12", Controls.ExecuteAllStory);
        Assert.Equal("Execute all", buttons[2]);
        Assert.Equal(Controls.ResumeSkipLabel, buttons[3]);
        Assert.EndsWith(Controls.ResumeSkipLabel, row);
        Assert.Equal("action=execute-all story=7.12", Controls.PressAll());
    }

    [Fact]
    public void Controls_ResumeSkip_leaves_autopilot_off_and_clears_wait()
    {
        Autopilot.Enabled = false;
        Autopilot.DryRun = false;
        var cleared = false;
        Controls.OnResumeSkip = () => cleared = true;
        try
        {
            using var dir = new ControlsTempDir();
            Assert.True(Controls.ResumeSkip(dir.Path));
            Assert.False(Autopilot.Enabled);
            Assert.True(cleared);
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            Assert.Contains("time.resumed version=", text);
            Assert.Contains("boost=true", text);
            Assert.Contains("action=resume-skip", text);
        }
        finally
        {
            Controls.OnResumeSkip = null;
            Controls.MeasureBoost = null;
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Controls_ResumeSkip_records_a_failed_boost()
    {
        // Harvest: time.resumed boost=true was the constant, while the bar stayed Speed 1.
        Autopilot.Enabled = false;
        Controls.MeasureBoost = () => false;
        try
        {
            using var dir = new ControlsTempDir();
            Assert.True(Controls.ResumeSkip(dir.Path));
            var text = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            Assert.Contains("time.resumed version=" + LoadLog.Version + " boost=false", text);
            Assert.DoesNotContain("boost=true", text);
        }
        finally
        {
            Controls.MeasureBoost = null;
            Autopilot.Enabled = true;
        }
    }

    [Fact]
    public void Controls_toggle_sets_autopilot_and_the_bar_follows()
    {
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        try
        {
            var off = Controls.Toggle();
            var offBar = TopBar.Line(1016, 1m, 2m, 3m, 1, Autopilot.Enabled, 1);
            var offButtons = Controls.Buttons(Autopilot.Enabled, Autopilot.DryRun);
            var on = Controls.Toggle();
            var onBar = TopBar.Line(1016, 1m, 2m, 3m, 1, Autopilot.Enabled, 1);

            Assert.False(off);
            Assert.True(on);
            Assert.True(Autopilot.Enabled);
            Assert.Contains("Autopilot off", offBar);
            Assert.DoesNotContain("Autopilot on", offBar);
            Assert.Equal("Autopilot off", offButtons[0]);
            Assert.Contains("Autopilot on", onBar);
            Assert.DoesNotContain("Autopilot off", onBar);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Controls_dry_run_sets_the_flag_and_names_it()
    {
        Autopilot.Enabled = true;
        Autopilot.DryRun = false;
        try
        {
            var on = Controls.Dry();
            var row = Controls.Row(Autopilot.Enabled, Autopilot.DryRun);
            var buttons = Controls.Buttons(Autopilot.Enabled, Autopilot.DryRun);

            Assert.True(on);
            Assert.True(Autopilot.DryRun);
            Assert.True(Autopilot.Enabled);
            Assert.Contains("Dry run on", row);
            Assert.Contains("Autopilot on", row);
            Assert.Equal("Dry run on", buttons[1]);
            Assert.EndsWith(Controls.ResumeSkipLabel, row);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Controls_f10_stays_off_and_an_empty_roadmap_still_has_execute_all()
    {
        Autopilot.Enabled = false;
        Autopilot.DryRun = true;
        try
        {
            var paused = Controls.Pause();
            var again = Controls.Pause();
            var buttons = Controls.Execute(null);
            var row = Controls.Row(Autopilot.Enabled, dryRun: false);
            var captions = Controls.Buttons(Autopilot.Enabled, dryRun: false);

            Assert.False(paused);
            Assert.False(again);
            Assert.False(Autopilot.Enabled);
            Assert.True(Autopilot.DryRun);
            Assert.Empty(buttons);
            Assert.Equal("Autopilot off", captions[0]);
            Assert.Equal("Execute all", captions[2]);
            Assert.Equal(Controls.ResumeSkipLabel, captions[3]);
            Assert.Equal("Autopilot off  Dry run off  Execute all  Resume skip", row);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Controls_Esc_leaves_autopilot_enabled()
    {
        // Harvest: Esc called Controls.Pause, so looking around left autopilot off.
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        try
        {
            Assert.False(Controls.EscPausesAutopilot());
            Assert.True(Autopilot.Enabled);
            Assert.True(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
            Assert.False(Controls.Pause());
            Assert.False(Autopilot.Enabled);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
        }
    }

    [Fact]
    public void Controls_f6_on_leaves_autopilot_off()
    {
        Autopilot.Enabled = false;
        Autopilot.StallPaused = false;
        try
        {
            var on = Controls.ToggleSkipOnly(desiredOn: false);
            Assert.True(on);
            Assert.False(Autopilot.Enabled);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
        }
    }

    [Fact]
    public void Chain_esc_parks_skip_and_unpause_leaves_autopilot_watching()
    {
        // Chain: skip running → Esc parks skip → unpause keeps skip off → autopilot stays on
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        Autopilot.DryRun = false;
        try
        {
            var save = new object();
            var gate = new SleepSkip();
            Assert.Equal("start", gate.Sync(sceneReady: true, save, allowed: true, running: false, now: 1f));
            Assert.True(gate.DesiredOn);

            Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: gate.DesiredOn));
            Assert.False(Controls.EscPausesAutopilot());
            gate.Stop();
            Assert.False(gate.DesiredOn);
            Assert.True(gate.ParkedByUser);
            Assert.True(Autopilot.Enabled);

            Assert.Equal(
                "hold",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: true, readyToSkip: true),
                    running: false,
                    now: 2f));
            Assert.Equal(
                "hold",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 3f));
            Assert.False(gate.DesiredOn);
            Assert.True(Autopilot.Enabled);
            Assert.True(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Chain_autopilot_off_then_f6_and_esc_leave_autopilot_off()
    {
        // Chain: autopilot off → F6 on starts skip → Esc parks skip → autopilot stays off
        Autopilot.Enabled = false;
        Autopilot.StallPaused = false;
        Autopilot.DryRun = false;
        try
        {
            var save = new object();
            var gate = new SleepSkip();
            gate.Stop();
            Assert.False(gate.DesiredOn);

            var on = Controls.ToggleSkipOnly(gate.DesiredOn);
            Assert.True(on);
            Assert.False(Autopilot.Enabled);
            gate.Resume();
            Assert.Equal(
                "start",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 1f));
            Assert.False(Autopilot.Enabled);

            Assert.True(TimeAdvance.EscParks(escapeDown: true, desiredOn: gate.DesiredOn));
            Assert.False(Controls.EscPausesAutopilot());
            gate.Stop();
            Assert.Equal(
                "hold",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 2f));
            Assert.False(Autopilot.Enabled);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Controls_ToggleSkipOnly_off_leaves_autopilot_enabled_and_Pause_still_disables_it()
    {
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        try
        {
            var on = Controls.ToggleSkipOnly(desiredOn: true);

            Assert.False(on);
            Assert.True(Autopilot.Enabled);
            Assert.False(Controls.Pause());
            Assert.False(Autopilot.Enabled);
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
        }
    }

    [Fact]
    public void Controls_AcceptHotkey_debounces_within_window_and_allows_first_press()
    {
        Assert.True(Controls.AcceptHotkey(now: 0f, lastAt: -1f));
        Assert.False(Controls.AcceptHotkey(now: 10.10f, lastAt: 10.00f));
        Assert.True(Controls.AcceptHotkey(now: 10.25f, lastAt: 10.00f));
    }

    [Fact]
    public void Chain_time_skip_f6_off_keeps_autopilot_enabled_for_run_autopilot_and_hq_gate()
    {
        // Chain: time skip → F6 off → Autopilot.Enabled stays true → RunAutopilot / HqGate.MayAdvance
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        Autopilot.DryRun = false;
        try
        {
            var save = new object();
            var gate = new SleepSkip();
            Assert.Equal("start", gate.Sync(sceneReady: true, save, allowed: true, running: false, now: 1f));
            Assert.True(gate.DesiredOn);

            var on = Controls.ToggleSkipOnly(gate.DesiredOn);
            Assert.False(on);
            gate.Stop();

            Assert.False(gate.DesiredOn);
            Assert.True(gate.ParkedByUser);
            Assert.Equal(
                "hold",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 2f));
            Assert.True(Autopilot.Enabled);
            Assert.True(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
            Autopilot.DryRun = false;
        }
    }

    [Fact]
    public void Chain_time_skip_f6_off_then_f6_on_resumes_skip_and_keeps_autopilot_enabled()
    {
        // Chain: time skip → F6 off → F6 on → SleepSkip.Resume → Sync starts skip
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        Autopilot.DryRun = false;
        try
        {
            var save = new object();
            var gate = new SleepSkip();
            Assert.Equal("start", gate.Sync(sceneReady: true, save, allowed: true, running: false, now: 1f));

            var off = Controls.ToggleSkipOnly(gate.DesiredOn);
            Assert.False(off);
            gate.Stop();
            Assert.Equal(
                "hold",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 2f));

            var on = Controls.ToggleSkipOnly(gate.DesiredOn);
            Assert.True(on);
            gate.Resume();
            Assert.True(gate.DesiredOn);
            Assert.False(gate.ParkedByUser);
            Assert.True(Autopilot.Enabled);
            Assert.Equal(
                "start",
                gate.Sync(
                    sceneReady: true,
                    save,
                    allowed: TimeAdvance.SkipWanted(paused: false, readyToSkip: true),
                    running: false,
                    now: 3f));
        }
        finally
        {
            Autopilot.Enabled = true;
            Autopilot.StallPaused = false;
            Autopilot.DryRun = false;
        }
    }
}
