using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class HqStallResumeTests
{
    private static void ResetAutopilot()
    {
        Autopilot.Enabled = true;
        Autopilot.StallPaused = false;
        Autopilot.DryRun = false;
    }

    [Fact]
    public void HqGate_user_pause_stops_the_hq_path()
    {
        Assert.False(HqGate.MayAdvance(autopilotEnabled: false, stallPaused: false, dryRun: false));
    }

    [Fact]
    public void HqGate_stall_pause_keeps_the_hq_path_running()
    {
        Assert.True(HqGate.MayAdvance(autopilotEnabled: false, stallPaused: true, dryRun: false));
    }

    [Fact]
    public void HqGate_dry_run_stops_the_hq_path_even_when_enabled_or_stalled()
    {
        Assert.False(HqGate.MayAdvance(autopilotEnabled: true, stallPaused: false, dryRun: true));
        Assert.False(HqGate.MayAdvance(autopilotEnabled: false, stallPaused: true, dryRun: true));
    }

    [Fact]
    public void HqGate_enabled_autopilot_runs_the_hq_path()
    {
        Assert.True(HqGate.MayAdvance(autopilotEnabled: true, stallPaused: false, dryRun: false));
    }

    [Fact]
    public void Chain_stuck_store_pause_still_takes_the_hq_course()
    {
        // Chain: stuck store → Controls.StallPause → HqGate.MayAdvance → HqGate.NextAction takes the HQ course
        ResetAutopilot();
        try
        {
            Controls.StallPause();

            Assert.False(Autopilot.Enabled);
            Assert.True(Autopilot.StallPaused);
            Assert.True(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
            Assert.Equal(
                HqAction.TakeCourse,
                HqGate.NextAction(stageTwoReady: true, hasHeadquarters: false, hqCourseDone: false, hqFitted: false));

            // Finish remaining 240/1080 minutes of Headquarters course while stall-paused.
            var mayAdvance = HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun);
            var pick = CourseRun.Decide(
                autopilot: mayAdvance,
                course: "headquarters",
                cash: 25000m,
                hour: 6,
                pricePerHour: 160,
                requiredMinutes: 1080,
                day: 14,
                street: "",
                number: 0,
                studiedMinutes: 840);

            Assert.True(pick.Take);
            Assert.Equal(240, pick.SessionMinutes);
            Assert.StartsWith("course.taken ", pick.Line);
        }
        finally
        {
            ResetAutopilot();
        }
    }

    [Fact]
    public void Chain_user_pause_after_a_stall_pause_stops_the_hq_course()
    {
        // Chain: stuck store → Controls.StallPause → user Controls.Pause → HqGate.MayAdvance is false
        ResetAutopilot();
        try
        {
            Controls.StallPause();
            Controls.Pause();

            Assert.False(Autopilot.Enabled);
            Assert.False(Autopilot.StallPaused);
            Assert.False(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }
        finally
        {
            ResetAutopilot();
        }
    }

    [Fact]
    public void Chain_user_toggle_after_a_stall_pause_clears_the_stall_and_resumes()
    {
        // Chain: stuck store → Controls.StallPause → user Controls.Toggle resumes everything
        ResetAutopilot();
        try
        {
            Controls.StallPause();
            var enabled = Controls.Toggle();

            Assert.True(enabled);
            Assert.False(Autopilot.StallPaused);
            Assert.True(HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }
        finally
        {
            ResetAutopilot();
        }
    }
}
