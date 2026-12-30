using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace ChaoticCEO.Tests;

[Collection("StockTrace")]
public class LogRouterTests
{
    private const string Hub = "Import Hub 11 23rd Street, Industry City";
    private const string HubId = "ba:street_twentythirdstreet 11";
    private const string Store = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Soda = "ba:itemname_sodacan";
    private const string Factory = "Factory 46 4th Street, Garment District";
    private const string FactoryId = "ba:street_fourthstreet 46";

    [Fact]
    public void LogRouter_sends_stock_rows_to_trace_with_zeroes()
    {
        WithRun(dir =>
        {
            var run = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", soda: 40, hubSoda: 100);
            Snap(dir, 69, "open", soda: null, hubSoda: null);

            var log = Log(dir);
            Assert.DoesNotContain("store.stock ", log);
            Assert.DoesNotContain("hub.stock ", log);
            Assert.DoesNotContain("stock.delta ", log);
            Assert.Contains("hub.node ", log);
            Assert.Contains("sidecar.opened version=" + LoadLog.Version + " day=68 run_id=" + run + " schema=1 keepDays=7 maxPinned=10", log);
            Assert.Contains("sidecar.snapshot version=" + LoadLog.Version + " day=69 hour=8 phase=open snap=2 rows=6 zeroes=3", log);

            var rows = Trace(dir, 69);
            var soda = rows.Single(r => S(r, "event") == "store.stock" && S(r, "item_id") == Soda);
            Assert.Equal(0, soda.GetProperty("amount").GetInt32());
            Assert.Equal(Store, S(soda, "node_id"));
            Assert.Equal((69, 8, "open", 2), (soda.GetProperty("day").GetInt32(), soda.GetProperty("hour").GetInt32(), S(soda, "phase"), soda.GetProperty("snap").GetInt32()));
            Assert.Equal(1, soda.GetProperty("schema").GetInt32());
            Assert.Equal(run, S(soda, "run_id"));
            Assert.EndsWith("Z", S(soda, "ts_utc"));
            var hub = rows.Single(r => S(r, "event") == "hub.stock" && S(r, "item_id") == Soda);
            Assert.Equal((HubId, Hub, 0), (S(hub, "node_id"), S(hub, "warehouse"), hub.GetProperty("amount").GetInt32()));
            Assert.Equal(2, rows.Count(r => S(r, "event") == "stock.delta"));
            Assert.True(File.Exists(Path.Combine(Root(dir), "trace", "day-0069.jsonl")));
        });
    }

    [Theory]
    [InlineData("hub.stock", "trace")]
    [InlineData("store.stock", "trace")]
    [InlineData("store.register", "trace")]
    [InlineData("route.plan", "trace")]
    [InlineData("import.sku", "trace")]
    [InlineData("factory.stock", "trace")]
    [InlineData("truck.stock", "trace")]
    [InlineData("store.sold", "trace")]
    [InlineData("stock.delta", "trace")]
    [InlineData("money.eval", "trace")]
    [InlineData("hub.foreign", "log")]
    [InlineData("factory.raw.capped", "log")]
    [InlineData("import.sku.delivered", "log")]
    public void LogRouter_routes_each_family(string name, string sink)
    {
        Assert.Equal(sink, LogRouter.Route(name));
    }

    [Fact]
    public void LogRouter_unopened_path_keeps_rows_on_the_log()
    {
        WithRun(dir =>
        {
            Snap(dir, 68, "load", 40, 100);
            Assert.Contains("store.stock ", Log(dir));
            Assert.False(Directory.Exists(Path.Combine(Root(dir), "trace")));
        });
    }

    [Fact]
    public void LogRouter_every_snapshot_family_carries_canonical_ids()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            var map = new HubMap();
            map.AddHub(Hub, HubId);
            map.AddStore(FactoryId, GameIds.BusinessFactory);
            map.AddAlias(Factory, FactoryId);
            StockTrace.Write(dir, 68, "load",
                new[] { Hold(Bags, 500) },
                new[] { new StockRow(Store, Bags, 9) },
                new[] { new RegisterRow(Store, "QEjlYyMwXk+H14mLmd1s6A==", 70) },
                new[] { new RouteRow(Hub, Store, Soda, 80), new RouteRow(Hub, FactoryId, Bags, 50) },
                new[] { new ImportRow(Hub, "durables", Bags, 200, 71, Hub) },
                new[] { new StockRow(Factory, "ba:itemname_metalband", 190) },
                new[] { new TruckRow("van-1", Bags, 5) },
                new[] { new StockRow(Store, Bags, 3) },
                3, map);

            var rows = Trace(dir, 68);
            JsonElement One(string e, string item) => rows.Single(r => S(r, "event") == e && S(r, "item_id") == item);
            Assert.Equal("QEjlYyMwXk+H14mLmd1s6A==", S(rows.Single(r => S(r, "event") == "store.register"), "register"));
            Assert.Equal((HubId, Store), (S(One("route.plan", Soda), "node_id"), S(One("route.plan", Soda), "to_id")));
            Assert.Equal((HubId, 71), (S(One("import.sku", Bags), "node_id"), One("import.sku", Bags).GetProperty("next").GetInt32()));
            Assert.Equal(FactoryId, S(One("factory.stock", "ba:itemname_metalband"), "node_id"));
            Assert.Equal("van-1", S(One("truck.stock", Bags), "node_id"));
            Assert.Equal(Store, S(One("store.sold", Bags), "node_id"));
            // Routed but absent stock is an explicit zero on the right family.
            Assert.Equal(0, One("store.stock", Soda).GetProperty("amount").GetInt32());
            Assert.Equal((Factory, FactoryId, 0), (S(One("factory.stock", Bags), "factory"), S(One("factory.stock", Bags), "node_id"), One("factory.stock", Bags).GetProperty("amount").GetInt32()));
        });
    }

    [Fact]
    public void LogRouter_escapes_json_text()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 5);
            var odd = "Bob \"B\" \\ Hub\tÉ";
            StockTrace.Write(dir, 5, "open", new[] { new WarehouseHold(odd, "ba:street_x", 1, Bags, 2) }, null, null, null, null, hour: 8);
            Assert.Equal(odd, S(Trace(dir, 5).Single(), "warehouse"));
        });
    }

    [Fact]
    public void TraceRetention_keeps_seven_completed_days()
    {
        var days = Enumerable.Range(60, 17).ToArray();
        Assert.Equal(new[] { 60, 61, 62, 63, 64, 65, 66, 67, 68 }, TraceRetention.Expired(days, 76));
        Assert.Empty(TraceRetention.Expired(new[] { 68, 69 }, 75));
    }

    [Fact]
    public void TraceRetention_pins_first_three_and_last_seven()
    {
        Assert.Equal(new[] { 1, 2, 3, 8, 9, 10, 11, 12, 13, 14 }, TraceRetention.KeepPins(Enumerable.Range(1, 14).Reverse()));
        Assert.Equal(new[] { 4, 9 }, TraceRetention.KeepPins(new[] { 9, 4, 4 }));
    }

    [Fact]
    public void LogRouter_day_roll_purges_and_moves_pinned_days()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 60);
            for (var day = 60; day <= 72; day++)
            {
                if (day > 60)
                {
                    Roll(dir, day);
                }

                Snap(dir, day, "open", 5, 5);
                if (day == 61)
                {
                    NightHealth.Record(dir, day, 0, 0, 0, 1);
                }

                if (day == 62)
                {
                    LoadLog.Append(LoadLog.CeoLogPath(dir), "breaker.tripped version=x day=62 slug=s street=ba:street_x number=1");
                }

                if (day == 63)
                {
                    LoadLog.Append(LoadLog.CeoLogPath(dir), "autopilot.paused version=x reason=f10");
                }
            }

            var trace = Path.Combine(Root(dir), "trace");
            Assert.Equal(Enumerable.Range(65, 8).Select(d => $"day-{d:0000}.jsonl"), Directory.GetFiles(trace).Select(Path.GetFileName).OrderBy(n => n));
            Assert.Equal(new[] { "day-0061.jsonl", "day-0062.jsonl" }, Directory.GetFiles(Path.Combine(trace, "pinned")).Select(Path.GetFileName).OrderBy(n => n));
            var log = Log(dir);
            Assert.Contains("sidecar.pinned version=" + LoadLog.Version + " day=61 reason=mkt_miss_floor", log);
            Assert.Contains("sidecar.pinned version=" + LoadLog.Version + " day=62 reason=breaker.tripped", log);
            Assert.Contains("sidecar.rolled version=" + LoadLog.Version + " day=72 kept=7 purged=1 pinned=2", log);
        });
    }

    [Fact]
    public void LogRouter_pin_overflow_drops_the_middle_day()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 10);
            for (var day = 10; day <= 30; day++)
            {
                if (day > 10)
                {
                    Roll(dir, day);
                }

                Snap(dir, day, "open", 5, 5);
                if (day < 22)
                {
                    NightHealth.Record(dir, day, 1, 0, 0, 0);
                }
            }

            var pinned = Directory.GetFiles(Path.Combine(Root(dir), "trace", "pinned")).Select(n => Path.GetFileName(n)).OrderBy(n => n).ToArray();
            Assert.Equal(new[] { 10, 11, 12, 15, 16, 17, 18, 19, 20, 21 }.Select(d => $"day-{d:0000}.jsonl"), pinned);
        });
    }

    [Fact]
    public void LogRouter_failed_trace_write_falls_back_to_the_log()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            var trace = Path.Combine(Root(dir), "trace");
            Directory.Delete(trace, true);
            File.WriteAllText(trace, "blocked");
            Snap(dir, 68, "load", 40, 100);
            var log = Log(dir);
            Assert.Contains("sidecar.failed version=" + LoadLog.Version + " day=68 where=snapshot", log);
            Assert.Contains("store.stock ", log);
            Assert.DoesNotContain("sidecar.snapshot ", log);
        });
    }

    [Fact]
    public void LogRouter_store_daily_row_per_store_with_na_for_unknowns()
    {
        WithRun(dir =>
        {
            var run = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 40, 100);
            Snap(dir, 68, "open", null, 100);
            Marketing.RecordHeld(dir, Held(), 68);
            NightHealth.Record(dir, 68, 0, 0, 0, 0, 2);
            Roll(dir, 69, profit: 900m, loans: new[] { new LoanBalance(10_000m, 25, 0.0025m, 200) });

            var rows = Daily(dir);
            Assert.Equal(2, rows.Count);
            var store = rows.Single(r => r["node_id"] == Store);
            var columns = "schema run_id day kind profit promo peak floor90 fitted mktMiss mktMissCap health drySkus debt dailyInterest reserve".Split(' ');
            Assert.Equal($"1 {run} 68 retail 900 43 30 27 30 na 2 pass 2 10000 25 7000", string.Join(" ", columns.Select(c => store[c])));
            var other = rows.Single(r => r["node_id"] == "ba:street_broadwaystreet 21");
            Assert.Equal(("na", "na"), (other["promo"], other["drySkus"]));
        });
    }

    [Fact]
    public void LogRouter_raw_clip_writes_decision_and_money_eval()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 90);
            var input = Clip(92);
            var plan = FactoryRawCap.Plan(input);
            FactoryRawCap.Record(dir, input, plan);
            FactoryRawCap.Record(dir, input, plan);

            var decisions = Decisions(dir);
            Assert.Equal(2, decisions.Count);
            var d = decisions[0];
            Assert.Equal(("raw_capped", "factory", "cash_reserve", FactoryId, FactoryFit.UncutGems), (S(d, "action"), S(d, "domain"), S(d, "reason"), S(d, "node_id"), S(d, "item_id")));
            Assert.Equal(300_000m, d.GetProperty("state").GetProperty("avail").GetDecimal());
            var eval = Trace(dir, 92).First(r => S(r, "event") == "money.eval");
            Assert.Equal(("factory_raw", "cash_reserve", 7000m), (S(eval, "bucket"), S(eval, "rawCapBy"), eval.GetProperty("reserve").GetDecimal()));
            Assert.Contains("factory.raw.capped ", Log(dir));
        });
    }

    [Fact]
    public void LogRouter_records_marketing_and_capex_decisions_once()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            Marketing.RecordHeld(dir, Held(), 68);
            var item = new CapitalItem(CapitalQueue.InFlight, "factory-stamp", 50_000m);
            CapitalQueue.RecordHold(dir, 68, item, 10_000m, 100m);
            CapitalQueue.RecordHold(dir, 68, item, 11_000m, 100m);
            BankLoan.RecordTake(dir, new LoanTakePick(true, 20_000m, 300, "call"), 68);

            var rows = Decisions(dir);
            Assert.Equal(new[] { "marketing_held", "capex_held", "loan_taken" }, rows.Select(r => S(r, "action")));
            Assert.Equal((Store, "capacity"), (S(rows[0], "node_id"), S(rows[0], "reason")));
            Assert.Equal(("empire", "factory-stamp", "loan_denied"), (S(rows[1], "node_id"), S(rows[1], "target"), S(rows[1], "reason")));
        });
    }

    [Theory]
    [InlineData(0, 1000, 0, "no_profit")]
    [InlineData(1000, 0, 0, "no_offer")]
    [InlineData(5000, 1000, 0, "self_fund")]
    [InlineData(1000, 1000, 600, "loan_cover")]
    [InlineData(1000, 1000, 0, "no_offer_fits")]
    public void LoanSkip_names_the_refusing_branch(int profit, int offer, int existing, string reason)
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            var offers = offer == 0 ? Array.Empty<LoanOffer>() : new[] { new LoanOffer(offer, 100) };
            var item = new CapitalItem(CapitalQueue.Growth, "store-3", 20_000m);
            var line = LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, profit, offers, null, 0m, 0m, 2, 0m, false, item, existing, out var pick);
            Assert.False(pick.Chosen);
            Assert.StartsWith("loan.skipped version=" + LoadLog.Version + " day=70 reason=" + reason + " target=store-3 avail=10000 need=20000 shortfall=10000 reserve=7000 profit=" + profit + " loanPayDay=" + existing + " cover=", line);
            Assert.Equal("", LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, profit, offers, null, 0m, 0m, 2, 0m, false, item, existing, out _));
            var d = Decisions(dir).Single();
            Assert.Equal(("loan_skipped", reason, "empire"), (S(d, "action"), S(d, "reason"), S(d, "node_id")));
        });
    }

    [Fact]
    public void LoanSkip_is_silent_when_no_loan_is_in_play_or_one_is_taken()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            var offers = new[] { new LoanOffer(10_000m, 100) };
            var item = new CapitalItem(CapitalQueue.Growth, "store-3", 20_000m);
            Assert.Equal("", LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, 1000m, offers, null, 0m, 0m, 2, 0m, false, null, 0m, out _));
            Assert.Equal("", LogRouter.LoanDecision(dir, 70, 2, 90_000m, 1_000m, 1000m, offers, null, 0m, 0m, 2, 0m, false, item, 0m, out _));
            Assert.Equal("", LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, 1000m, offers, null, 0m, 0m, 2, 0m, false, item, 0m, out var pick));
            Assert.Equal(("loan", 10_000m), (pick.Action, pick.Amount));
            Assert.DoesNotContain("loan.skipped", Log(dir));
        });
    }

    [Fact]
    public void LoanSkip_blames_cover_when_live_banks_filtered_every_offer()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            var line = LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, 1000m, Array.Empty<LoanOffer>(), null, 0m, 0m, 2, 0m, false,
                new CapitalItem(CapitalQueue.Growth, "store 3", 20_000m), 600m, out _);
            Assert.Contains("reason=loan_cover target=store_3 ", line);
            var eval = Trace(dir, 70).Single();
            Assert.Equal(("loan", "loan_skipped", 600m - 1000m * Money.LoanCover), (S(eval, "bucket"), S(eval, "verdict"), -eval.GetProperty("cover").GetDecimal()));
        });
    }

    [Fact]
    public void LogRouter_store_daily_prefers_the_check_that_closed_the_day()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            NightHealth.Record(dir, 68, 0, 0, 0, 0, 2);
            NightHealth.Record(dir, 69, 0, 1, 0, 0, 3);
            Roll(dir, 69);
            var store = Daily(dir)[0];
            Assert.Equal(("68", "fail", "3"), (store["day"], store["health"], store["mktMissCap"]));
        });
    }

    [Fact]
    public void LogRouter_sets_aside_sidecars_left_by_an_unarchived_run()
    {
        WithRun(dir =>
        {
            var first = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 4, 4);
            var second = LogRouter.Open(dir, 68);
            var kept = Jsonl(Path.Combine(Root(dir), "orphan-sidecars", second, "trace", "day-0068.jsonl"));
            Assert.Equal(first, S(kept[0], "run_id"));
            Assert.Empty(Directory.GetFiles(Path.Combine(Root(dir), "trace")));
        });
    }

    [Fact]
    public void Telemetry_adds_money_columns_and_keeps_them_through_seal()
    {
        WithRun(dir =>
        {
            var csv = Telemetry.CsvPath(dir);
            File.WriteAllText(csv, Telemetry.Header + "\n10,1000,20,7,1,0,0,0,0,0,0,0,0,0,,0,0,0,0,0,0,0,0,0,0\n");
            LogRouter.Open(dir, 91);
            var loans = new[] { new LoanBalance(10_000m, 25, 0.0025m, 200) };
            Roll(dir, 92, loans: loans, pending: 500m);
            var bar = TopBar.Line(92, 50_000m, 20m, 7m, 1, true, 1);
            Telemetry.Record(dir, bar, "", "");
            Telemetry.Record(dir, bar, "", "");

            Assert.Equal(Telemetry.Header + ",debt,dailyInterest,loanPayDay,reserve,pending,avail,rawCapBy,rawCapped,loanSkipped", File.ReadAllLines(csv)[0]);
            var rows = Csv(csv);
            Assert.Equal(("na", "na"), (rows[0]["debt"], rows[0]["rawCapBy"]));
            Assert.Equal("10000,25,225,7500,500,42500,none,0,0", string.Join(",", File.ReadAllLines(csv)[2].Split(',').Skip(25)));

            var input = Clip(92);
            FactoryRawCap.Record(dir, input, FactoryRawCap.Plan(input));
            Roll(dir, 93, loans: loans);
            Telemetry.Seal(dir, 92);
            rows = Csv(csv);
            Assert.Equal(("10000", "7500", "cash_reserve", "2"), (rows[1]["debt"], rows[1]["reserve"], rows[1]["rawCapBy"], rows[1]["rawCapped"]));
            Assert.Equal(Telemetry.Header + ",debt,dailyInterest,loanPayDay,reserve,pending,avail,rawCapBy,rawCapped,loanSkipped", File.ReadAllLines(csv)[0]);

            // A later unrouted write keeps the extended columns.
            LogRouter.Close(dir);
            Telemetry.Record(dir, TopBar.Line(93, 1m, 1m, 1m, 1, true, 1), "", "");
            Assert.Equal("cash_reserve", Csv(csv)[1]["rawCapBy"]);
        });
    }

    [Fact]
    public void LogRouter_roll_without_money_says_na()
    {
        WithRun(dir =>
        {
            LogRouter.Open(dir, 68);
            DayRoll.Apply(dir, 68, 69, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
            Assert.Contains("stores=0 decisions=0 debt=na dailyInterest=na loanPayDay=na reserve=na avail=na rawCapBy=none", Log(dir));
        });
    }

    [Fact]
    public void GameLog_keep_nests_sidecars_beside_the_archived_run()
    {
        WithRun(dir =>
        {
            var first = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 4, 4);
            var folder = Path.GetDirectoryName(GameLog.Keep(dir))!;
            Assert.True(File.Exists(Path.Combine(folder, "trace", "day-0068.jsonl")));
            Assert.True(File.Exists(Path.Combine(folder, "analytics", "store_daily.csv")));
            Assert.False(Directory.Exists(Path.Combine(Root(dir), "trace")));
            var second = LogRouter.Open(dir, 68);
            Assert.NotEqual(first, second);
            Assert.Empty(Directory.GetFiles(Path.Combine(Root(dir), "trace")));
        });
    }

    [Fact]
    public void Chain_cleanup_sidecar_writer_stocktrace_move_dream_lookback()
    {
        // Chain: cemented 07 → live log audit → cleanup → sidecar writer → StockTrace move → DREAM look-back
        // Winner: a clip on a factory that has its own store row is scored on that factory, ahead of the empire total.
        WithRun(dir =>
        {
            var log = LoadLog.CeoLogPath(dir);
            LoadLog.Append(log, StockTrace.ManifestLine(LoadLog.Version, false, "cp_04_wh_retail", 68, ""));
            Snap(dir, 68, "load", 40, 100);
            foreach (var line in Spend(68, 500m, 0m))
            {
                LoadLog.Append(log, line);
            }

            var old = GameLog.Keep(dir);
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-30));
            LoadLog.WriteAllText(log, LoadLog.Line(LoadLog.PinnedBuild) + "\n");
            StockTrace.Reset();
            Run("Audit-Logs.py", "--log", old, "--out", Path.Combine(Root(dir), "log_audit.md"), "--no-save");
            Assert.Contains("log.run run=1 action=compacted reason=age", Run("Clean-Logs.py", "--root", Root(dir), "--apply", "--verbose"));

            LoadLog.Append(log, StockTrace.ManifestLine(LoadLog.Version, false, "cp_04_wh_retail", 68, ""));
            var run = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 40, 100);
            var loans = new[] { new LoanBalance(10_000m, 25, 0.0025m, 200) };
            for (var day = 69; day <= 78; day++)
            {
                Roll(dir, day, profit: 1000m, factory: day - 1 == 70 ? -100m : 300m + day - 1, loans: loans);
                foreach (var (phase, hour) in new[] { ("restock", 0), ("truck", 2), ("open", 8), ("close", 22) })
                {
                    Snap(dir, day, phase, null, 100, hour);
                }

                if (day == 70)
                {
                    var input = Clip(70);
                    FactoryRawCap.Record(dir, input, FactoryRawCap.Plan(input));
                    LogRouter.LoanDecision(dir, 70, 2, 17_000m, 1_000m, 1000m, Array.Empty<LoanOffer>(), null, 0m, 0m, 2, 0m, false,
                        new CapitalItem(CapitalQueue.Growth, "store-3", 20_000m), 0m, out _);
                }
            }

            LoadLog.Append(log, "autopilot.day version=" + LoadLog.Version + " day=78 ran=true");
            Telemetry.Record(dir, TopBar.Line(78, 50_000m, 20m, 7m, 1, true, 1), "", "");
            Assert.DoesNotContain("store.stock ", Log(dir));

            Run("Audit-Logs.py", "--log", log, "--no-save");
            var audit = File.ReadAllText(Path.Combine(Root(dir), "log_audit.md"));
            foreach (var passed in new[] { "t3_store_daily", "t3_dream_decisions", "t3_telemetry_columns", "t2_trace", "t2_money_eval", "t2_retention", "snapshot_grain", "snapshot_phases", "canonical_identity", "explicit_zeroes", "loan_skipped" })
            {
                Assert.Contains("| " + passed + " | pass |", audit);
            }

            Assert.Contains("soak.judge status=pass reason=sales day=68", Run("Judge-Soak.py", "--log", log, "--from-checkpoint", "cp_04_wh_retail"));
            Assert.Contains("soak.walk status=pass reason=sidecar day=76", Run("Walk-Soak.py", "--log", log, "--from-checkpoint", "cp_04_wh_retail", "--until-reason", "sidecar"));

            var dream = Run("Report-Dream.py", "--root", Root(dir));
            Assert.Contains("dream.lookback status=scored runs=2 decisions=3 scored=3", dream);
            Assert.Contains($"run_id={run} day=70 action=raw_capped reason=cash_reserve scope={FactoryId} margin=-100 d1=371 d1_delta=471 d7=377 d7_delta=477 interest=25", dream);
            Assert.Contains($"run_id={run} day=70 action=loan_skipped reason=no_offer scope=empire margin=900 d1=1371 d1_delta=471", dream);
        });
    }

    [Fact]
    public void Chain_pinned_run_archived_compressed_then_dream_lookback()
    {
        // Chain: cemented 07 → live log audit → sidecar writer → StockTrace move → pin → archive → cleanup → DREAM look-back
        // Winner: the archived run's own analytics are counted once, ahead of the legacy copy cleanup writes beside them.
        WithRun(dir =>
        {
            var log = LoadLog.CeoLogPath(dir);
            LoadLog.Append(log, StockTrace.ManifestLine(LoadLog.Version, false, "cp_04_wh_retail", 68, ""));
            var run = LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 40, 100);
            NightHealth.Record(dir, 68, 0, 0, 0, 1);
            Marketing.RecordHeld(dir, Held(), 68);
            for (var day = 69; day <= 78; day++)
            {
                Roll(dir, day, profit: 1000m + day);
                Snap(dir, day, "open", 30, 100);
            }

            LoadLog.Append(log, "autopilot.day version=" + LoadLog.Version + " day=78 ran=true");
            Assert.Contains("sidecar.rolled version=" + LoadLog.Version + " day=76 kept=7 purged=0 pinned=1", Log(dir));
            Assert.Contains("soak.walk status=pass reason=sidecar day=76", Run("Walk-Soak.py", "--log", log, "--from-checkpoint", "cp_04_wh_retail", "--until-reason", "sidecar"));
            Run("Audit-Logs.py", "--log", log, "--no-save");
            Assert.Contains("| t2_retention | pass |", File.ReadAllText(Path.Combine(Root(dir), "log_audit.md")));

            var old = GameLog.Keep(dir);
            LoadLog.WriteAllText(log, LoadLog.Line(LoadLog.PinnedBuild) + "\n");
            StockTrace.Reset();
            LogRouter.Open(dir, 68);
            Snap(dir, 68, "load", 1, 1);
            Assert.Contains("soak.evidence status=pass reason=evidence", Run("Judge-Soak.py", "--log", old, "--from-checkpoint", "cp_04_wh_retail"));

            var folder = Path.GetDirectoryName(old)!;
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-30));
            }

            Assert.Contains("log.run run=1 action=compacted reason=age", Run("Clean-Logs.py", "--root", Root(dir), "--apply", "--verbose"));
            Assert.True(File.Exists(Path.Combine(folder, "analytics", "store_daily.csv.gz")));
            Assert.True(File.Exists(Path.Combine(folder, "legacy_store_daily.csv")));
            var dream = Run("Report-Dream.py", "--root", Root(dir));
            Assert.Contains("runs=1 decisions=1 scored=1 pending=0 store_days=20", dream);
            Assert.Contains($"run_id={run} day=68 action=marketing_held reason=capacity scope={Store} margin=1069 d1=1070 d1_delta=1 d7=1076 d7_delta=7", dream);
        });
    }

    // ------------------------------------------------------------------ helpers

    private static WarehouseHold Hold(string item, int amount) => new(Hub, "ba:street_twentythirdstreet", 11, item, amount);

    private static void Snap(string dir, int day, string phase, int? soda, int? hubSoda, int hour = 8)
    {
        var holds = new List<WarehouseHold> { Hold(Bags, 500) };
        var stores = new List<StockRow> { new(Store, Bags, 0) };
        if (hubSoda.HasValue)
        {
            holds.Add(Hold(Soda, hubSoda.Value));
        }

        if (soda.HasValue)
        {
            stores.Add(new StockRow(Store, Soda, soda.Value));
        }

        StockTrace.Write(dir, day, phase, holds, stores, null, null, null, hour: hour);
    }

    private static IReadOnlyList<string> Spend(int day, decimal profit, decimal? factory)
    {
        var stores = new List<SpendStore> { new("ba:street_fifthavenue", 57, "retail", 5000m, 0m, 0m, 0m, 0m, 0m, 0m, profit) };
        stores.Add(factory.HasValue
            ? new SpendStore("ba:street_fourthstreet", 46, "other", 0m, 0m, 0m, 0m, 0m, 0m, 0m, factory.Value)
            : new SpendStore("ba:street_broadwaystreet", 21, "cost", 0m, 0m, 0m, 0m, 0m, 0m, 0m, -50m));
        return SpendMath.Lines(day, stores, null, null, null, null, null, 100m, 100m);
    }

    private static void Roll(string dir, int day, decimal profit = 900m, decimal? factory = null, LoanBalance[]? loans = null, decimal pending = 0m)
    {
        var spend = Spend(day - 1, profit, factory);
        foreach (var line in spend)
        {
            DailyCost.Record(dir, line);
        }

        LogRouter.Prepare(dir, day, spend, new MoneyEval(50_000m, 1_000m, pending, loans ?? Array.Empty<LoanBalance>()));
        DayRoll.Apply(dir, day - 1, day, Array.Empty<FinancialDay>(), Array.Empty<DeliveryStop>(), Array.Empty<WarehouseHold>());
    }

    private static MarketingStartPick Held() =>
        new(false, "ba:street_fifthavenue", 57, "", 0m, "", "capacity", 30, 27, MarketingPeak.Actual, 30, 43, 30);

    private static RawCapInput Clip(int day) => new()
    {
        Today = day,
        Hour = 8,
        DueDay = day + 2,
        ContractId = "own",
        Street = "ba:street_fourthstreet",
        Number = 46,
        Stations = 1,
        OpenHoursPerWeek = 168,
        GemsUnit = 200m,
        BandsUnit = 100m,
        Cash = 307_000m,
        Days = new[] { new FinancialDay(day - 1, new[] { new StatementRow("ba:street_broadwaystreet", 21, 0f, 0f, 1000f, 0f, 0f, 0f, 0f) }) },
        Loans = Array.Empty<LoanBalance>(),
    };

    private static string Root(string dir) => Path.Combine(dir, "ChaoticCEO");

    private static string Log(string dir) => LoadLog.ReadAllText(LoadLog.CeoLogPath(dir));

    private static string S(JsonElement row, string key) => row.GetProperty(key).GetString()!;

    private static List<JsonElement> Jsonl(string path) =>
        LoadLog.ReadAllLines(path).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();

    private static List<JsonElement> Trace(string dir, int day) =>
        Jsonl(Path.Combine(Root(dir), "trace", "day-" + day.ToString("0000", CultureInfo.InvariantCulture) + ".jsonl"));

    private static List<JsonElement> Decisions(string dir) => Jsonl(Path.Combine(Root(dir), "analytics", "dream_decisions.jsonl"));

    private static List<Dictionary<string, string>> Daily(string dir) => Csv(Path.Combine(Root(dir), "analytics", "store_daily.csv"));

    private static List<Dictionary<string, string>> Csv(string path)
    {
        var lines = LoadLog.ReadAllLines(path);
        var head = lines[0].Split(',');
        return lines.Skip(1).Select(l => head.Zip(l.Split(',')).ToDictionary(p => p.First, p => p.Second)).ToList();
    }

    private static void WithRun(Action<string> body)
    {
        StockTrace.Reset();
        var dir = Directory.CreateTempSubdirectory("chaotic-router").FullName;
        LoadLog.Append(LoadLog.CeoLogPath(dir), LoadLog.Line(LoadLog.PinnedBuild));
        try
        {
            body(dir);
        }
        finally
        {
            StockTrace.Reset();
            LoadLog.CloseUnder(dir);
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string Run(string script, params string[] args)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "script", "game_build.py")))
        {
            root = root.Parent;
        }

        var start = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(root!.FullName, "script", script));
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output + error.Result);
        return output;
    }
}
