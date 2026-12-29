using System.Diagnostics;

namespace ChaoticCEO.Tests;

[Collection("StockTrace")]
public class LogAuditChainTests
{
    private const string Hub = "Import Hub 11 23rd Street, Industry City";
    private const string Store = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Soda = "ba:itemname_sodacan";

    [Fact]
    public void Chain_cemented_07_live_log_audit_named_gaps()
    {
        // Chain: cemented 07 → live log audit → named gaps
        // Winner: the same missing evidence is a due gap on health.check and deferred on restock.held.
        StockTrace.Reset();
        var dir = Directory.CreateTempSubdirectory("chaotic-logaudit").FullName;
        try
        {
            var log = LoadLog.CeoLogPath(dir);
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            LoadLog.Append(log, StockTrace.ManifestLine(LoadLog.Version, false, "cp_04_wh_retail", 68, ""));
            var holds = new[] { new WarehouseHold(Hub, "ba:street_twentythirdstreet", 11, Bags, 500) };
            StockTrace.Write(dir, 68, "load", holds, new[] { new StockRow(Store, Bags, 90), new StockRow(Store, Soda, 40) }, null, null, null, hour: 3);
            StockTrace.Write(dir, 69, "open", holds, new[] { new StockRow(Store, Bags, 0), new StockRow(Store, Soda, 0) }, null, null, null, hour: 8);
            LoadLog.Append(log, Restock.OrderedLine(69, Hub, "durables", 400, "refresh"));
            LoadLog.Append(log, Restock.HeldLine(69, Hub, "cash"));
            NightHealth.Record(dir, 69, 0, 0, 0, 1, 2);

            var output = Audit(log);

            Assert.Contains("version=" + LoadLog.Version, output);
            Assert.Contains("log.gap name=explicit_zeroes stage=t1 status=gap owner=10.6a.4g count=1 detail=store.stock x1; first store.stock " + Store + " " + Soda, output);
            Assert.Contains("log.gap name=canonical_identity stage=t1 status=gap owner=10.6a.4g count=2", output);
            Assert.Contains("log.gap name=verdict_evidence stage=t1 status=deferred owner=next_touch count=1 detail=restock.held x1", output);
            foreach (var passed in new[] { "run_manifest", "snapshot_grain", "restock_split", "health_gate" })
            {
                Assert.DoesNotContain("name=" + passed + " ", output);
                Assert.Contains("| " + passed + " | pass |", File.ReadAllText(Path.Combine(dir, "ChaoticCEO", "log_audit.md")));
            }
        }
        finally
        {
            StockTrace.Reset();
            LoadLog.CloseUnder(dir);
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string Audit(string log)
    {
        LoadLog.Close(log);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "script", "game_build.py")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var start = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in new[] { Path.Combine(root!.FullName, "script", "Audit-Logs.py"), "--log", log, "--no-save" })
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
        return output;
    }
}
