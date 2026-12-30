using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class WorkSample
    {
        public WorkSample(int fileWrites, int fullFileReads, int historyRows, int sceneScans)
        {
            FileWrites = fileWrites;
            FullFileReads = fullFileReads;
            HistoryRows = historyRows;
            SceneScans = sceneScans;
        }

        public int FileWrites { get; }

        public int FullFileReads { get; }

        public int HistoryRows { get; }

        public int SceneScans { get; }
    }

    public sealed class WorkLimit
    {
        public WorkLimit(int fileWrites, int fullFileReads, int historyRows, int sceneScans)
        {
            FileWrites = fileWrites;
            FullFileReads = fullFileReads;
            HistoryRows = historyRows;
            SceneScans = sceneScans;
        }

        public int FileWrites { get; }

        public int FullFileReads { get; }

        public int HistoryRows { get; }

        public int SceneScans { get; }
    }

    public sealed class WorkVerdict
    {
        public WorkVerdict(bool pass, string over, WorkSample sample, WorkLimit limit)
        {
            Pass = pass;
            Over = over ?? "";
            Sample = sample;
            Limit = limit;
        }

        public bool Pass { get; }

        public string Over { get; }

        public WorkSample Sample { get; }

        public WorkLimit Limit { get; }
    }

    // 10.6e.4. Headless counts only. A later runtime story fails merge-ready when a
    // simulated day writes, rereads, walks, or scans more than these locked limits.
    public static class WorkBudget
    {
        public static readonly WorkLimit LimitShortSmall = new WorkLimit(12, 3, 12, 1);
        public static readonly WorkLimit LimitShortLarge = new WorkLimit(12, 3, 49, 1);
        public static readonly WorkLimit LimitLongSmall = new WorkLimit(12, 3, 12, 1);
        public static readonly WorkLimit LimitLongLarge = new WorkLimit(12, 3, 49, 1);

        public static int FileWrites { get; private set; }

        public static int FullFileReads { get; private set; }

        public static int HistoryRows { get; private set; }

        public static int SceneScans { get; private set; }

        public static void Reset()
        {
            FileWrites = 0;
            FullFileReads = 0;
            HistoryRows = 0;
            SceneScans = 0;
        }

        public static WorkSample Snapshot()
        {
            return new WorkSample(FileWrites, FullFileReads, HistoryRows, SceneScans);
        }

        public static WorkVerdict Judge(WorkSample sample, WorkLimit limit)
        {
            if (sample == null)
            {
                throw new ArgumentNullException(nameof(sample));
            }

            if (limit == null)
            {
                throw new ArgumentNullException(nameof(limit));
            }

            if (sample.FileWrites > limit.FileWrites)
            {
                return new WorkVerdict(false, "fileWrites", sample, limit);
            }

            if (sample.FullFileReads > limit.FullFileReads)
            {
                return new WorkVerdict(false, "fullFileReads", sample, limit);
            }

            if (sample.HistoryRows > limit.HistoryRows)
            {
                return new WorkVerdict(false, "historyRows", sample, limit);
            }

            if (sample.SceneScans > limit.SceneScans)
            {
                return new WorkVerdict(false, "sceneScans", sample, limit);
            }

            return new WorkVerdict(true, "", sample, limit);
        }

        public static WorkSample RunDay(
            string localAppData,
            DayWatch watch,
            int day,
            int buildings,
            int pulses,
            bool playerInside)
        {
            if (watch == null)
            {
                throw new ArgumentNullException(nameof(watch));
            }

            Reset();
            HistoryWork.Reset();
            TickWork.Reset();
            SceneCache.Forget();

            var scene = SceneCache.SceneKey("ba:street_budget", 1, playerInside);
            var populated = false;
            var cached = "";
            for (var i = 0; i < pulses; i++)
            {
                if (SceneCache.TakeSceneScan(populated, cached, scene, playerInside))
                {
                    populated = true;
                    cached = scene;
                    SceneCache.Remember(scene, populated: true);
                }
            }

            DailyCost.RecordMany(localAppData, SpendBlock(day, buildings));
            LoadLog.AppendRaw(
                LoadLog.CeoLogPath(localAppData),
                "audit.summary version=x day=" + day
                    + " unconnected=0 emptySlots=0 dry=2 mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 bareLeases=0 healed=0\n");
            Telemetry.Record(
                localAppData,
                TopBar.Line(day, 1100m, 21m, 8m, 1, true, 1),
                "Stores supplied unconnected=0  Slots filled emptySlots=0  Plans present missingPlans=0  Last heal healed=0 none",
                Controls.Row(autopilot: true, dryRun: false));
            watch.Tick(localAppData, day, Days(day - 1, buildings), Routes(buildings), Holds(buildings));
            Telemetry.Seal(localAppData, day);
            return Snapshot();
        }

        internal static void NoteFileWrite()
        {
            FileWrites++;
        }

        internal static void NoteFullFileRead()
        {
            FullFileReads++;
        }

        internal static void NoteHistoryRows(int rows)
        {
            if (rows > 0)
            {
                HistoryRows += rows;
            }
        }

        internal static void NoteSceneScan()
        {
            SceneScans++;
        }

        private static string[] SpendBlock(int day, int buildings)
        {
            var lines = new List<string>();
            for (var i = 0; i < buildings; i++)
            {
                lines.Add(
                    "spend.store version=" + LoadLog.Version
                    + " day=" + day
                    + " street=ba:street_budget number=" + (i + 1)
                    + " kind=retail sales=10 goods=1 wages=1 rent=1 marketing=0 theft=0 license=0 ongoing=3 profit=9");
            }

            return lines.ToArray();
        }

        private static FinancialDay[] Days(int day, int buildings)
        {
            var rows = new StatementRow[buildings];
            for (var i = 0; i < buildings; i++)
            {
                rows[i] = new StatementRow("ba:street_budget", i + 1, 10f, 1f, 1f, 1f, 0f, 0f, 9f);
            }

            return new[] { new FinancialDay(day, rows) };
        }

        private static DeliveryStop[] Routes(int buildings)
        {
            var routes = new DeliveryStop[buildings];
            for (var i = 0; i < buildings; i++)
            {
                routes[i] = new DeliveryStop(
                    "ba:street_fourthstreet 46",
                    "ba:street_budget " + (i + 1),
                    "ba:itemname_sodacan",
                    100 + i,
                    "");
            }

            return routes;
        }

        private static WarehouseHold[] Holds(int buildings)
        {
            var holds = new WarehouseHold[buildings];
            for (var i = 0; i < buildings; i++)
            {
                holds[i] = new WarehouseHold("W1", "ba:street_fourthstreet", 46, "ba:itemname_sodacan", 45 + i);
            }

            return holds;
        }
    }
}
