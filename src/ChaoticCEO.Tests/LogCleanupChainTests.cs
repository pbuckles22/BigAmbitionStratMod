using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace ChaoticCEO.Tests;

[Collection("StockTrace")]
public class LogCleanupChainTests
{
    private const string Hub = "Import Hub 11 23rd Street, Industry City";
    private const string Store = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";

    [Fact]
    public void Chain_audit_gaps_archive_compact()
    {
        // Chain: cemented 07 → live log audit → audit gaps → archive → compact
        // Winner: of two expired runs, the one loaded from a checkpoint under investigation is kept.
        StockTrace.Reset();
        var dir = Directory.CreateTempSubdirectory("chaotic-logclean").FullName;
        try
        {
            var log = LoadLog.CeoLogPath(dir);
            var root = Path.GetDirectoryName(log)!;
            Directory.CreateDirectory(root);

            LoadLog.Append(log, LoadLog.Line(LoadLog.PinnedBuild));
            LoadLog.Append(log, StockTrace.ManifestLine(LoadLog.Version, false, "cp_04_wh_retail", 68, ""));
            var holds = new[] { new WarehouseHold(Hub, "ba:street_twentythirdstreet", 11, Bags, 500) };
            StockTrace.Write(dir, 69, "open", holds, new[] { new StockRow(Store, Bags, 0) }, null, null, null, hour: 8);
            foreach (var line in SpendMath.Lines(69,
                new[] { new SpendStore("ba:street_fifthavenue", 57, "retail", 20m, 0m, 0m, 0m, 0m, 1m, 4m, 15m) },
                null, null, null, null,
                new[] { new SpendMove("ba:transaction_purchase", "ba:transactioncategory_marketing", "", 0, "player", -10m) },
                100m, 90m))
            {
                LoadLog.Append(log, line);
            }

            LoadLog.Append(log, Restock.HeldLine(69, Hub, "cash"));
            LoadLog.Append(log, Restock.HeldLine(69, Hub, "cash"));
            var first = Keep(dir);

            var second = Keep(dir);

            LoadLog.WriteAllText(log, LoadLog.Line(LoadLog.PinnedBuild) + "\n"
                + StockTrace.ManifestLine(LoadLog.Version, false, "cp_03_hq_office", 68, "") + "\n"
                + Restock.HeldLine(69, Hub, "cash") + "\n" + Restock.HeldLine(69, Hub, "cash") + "\n");
            var guarded = Keep(dir);
            var active = File.ReadAllBytes(log);
            var original = File.ReadAllBytes(first);
            var sha = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();

            Assert.Contains("log.gap name=decision_dedup stage=t1 status=gap owner=unowned count=1", Run("Audit-Logs.py", "--log", log, "--no-save"));

            var compacted = Run("Compact-CeoLog.py", "--log", first, "--apply");
            Assert.Contains("log.compact status=compacted run=1 reason=asked sha256=" + sha, compacted);
            Assert.Contains("suppressed=1 moved=1", compacted);
            var folder = Path.GetDirectoryName(first)!;
            Assert.False(File.Exists(first));
            using (var packed = new GZipStream(File.OpenRead(Path.Combine(folder, "ceo.log.gz")), CompressionMode.Decompress))
            using (var copy = new MemoryStream())
            {
                packed.CopyTo(copy);
                Assert.Equal(original, copy.ToArray());
            }

            var view = File.ReadAllText(Path.Combine(folder, "ceo.compact.log"));
            Assert.Contains(Restock.HeldLine(69, Hub, "cash") + " suppressed=1", view);
            Assert.Contains("item=" + Bags + " amount=0", view);
            Assert.Contains("0,games-1,", File.ReadAllText(Path.Combine(folder, "legacy_store_daily.csv")));
            Assert.Contains("decision_dedup", File.ReadAllText(Path.Combine(root, "games", "archive_index.json")));

            Run("Clean-Logs.py", "--root", root, "--hold", "cp_investigation", "--checkpoint", "cp_03_hq_office");
            var swept = Run("Clean-Logs.py", "--root", root, "--apply", "--verbose");
            Assert.Contains("log.run run=2 action=compacted reason=age", swept);
            Assert.Contains("log.run run=3 action=kept reason=cp_investigation", swept);
            Assert.False(File.Exists(second));
            Assert.True(File.Exists(guarded));
            Assert.Equal(active, File.ReadAllBytes(log));

            // The mod keeps numbering after a cleanup.
            Assert.Equal(GameLog.ArchivePath(dir, 4), GameLog.Keep(dir));
        }
        finally
        {
            StockTrace.Reset();
            LoadLog.CloseUnder(dir);
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string Keep(string dir)
    {
        var path = GameLog.Keep(dir);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-30));
        return path;
    }

    private static string Run(string script, params string[] args)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "script", "game_build.py")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var start = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(root!.FullName, "script", script));
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output + error);
        return output;
    }
}
