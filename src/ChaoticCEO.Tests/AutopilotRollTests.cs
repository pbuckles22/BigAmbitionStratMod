using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(AutopilotState))]
public class AutopilotRollTests
{
    [Fact]
    public void Chain_skipping_roll_runs_where_and_never_asks_for_a_second_skip()
    {
        // Chain: skipping roll → autopilot → where → no second SkipTime
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-Roll-" + Guid.NewGuid().ToString("N"));
        try
        {
            Autopilot.Enabled = true;
            Autopilot.DryRun = false;
            WinRun.ClearPending();
            var api = GameApi.Live();
            var actioned = "";

            var day = WinRun.Day(
                root,
                2,
                netWorth: 20_000m,
                api,
                world: null,
                guard: null,
                heal => HealFate.Done,
                new PlaybookStep("where", "ba:street_seventhavenue 20", true),
                Needs.Hold(),
                TopBar.Line(2, 20_000m, 20_000m, 0m, 1, true, 153),
                Health.Section(null, null),
                timeBridge: TimeAdvanceBridge.Defer,
                actionBridge: (step, call) =>
                {
                    actioned = step.Kind + " " + step.Detail + " " + call;
                    return true;
                });

            Assert.True(day.Loop.Ran);
            Assert.Equal("where ba:street_seventhavenue 20 " + api.Call("rent"), actioned);
            Assert.Contains("kind=where", day.Loop.Action);
            Assert.Equal("", day.Loop.Advanced);

            var log = File.Exists(LoadLog.CeoLogPath(root)) ? LoadLog.ReadAllText(LoadLog.CeoLogPath(root)) : "";
            Assert.Contains("autopilot.day version=" + LoadLog.Version + " day=2 ran=true", log);
            Assert.DoesNotContain("time.advanced ", log);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
