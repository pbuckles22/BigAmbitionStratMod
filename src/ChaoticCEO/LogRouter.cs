using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ChaoticCEO
{
    // 10.6d.3. Doctrine 07: atomic stock rows go to 7-day trace/, compact summaries to
    // analytics/, and decision lines stay on ceo.log. Sidecars are write-only here.
    // A path with no open run keeps the older single-log behavior.
    public static class LogRouter
    {
        public const int Schema = 1;
        public const string Empire = "empire";
        private const string Na = "na";
        private const string TraceDir = "trace";
        private const string AnalyticsDir = "analytics";

        private static readonly string[] SpendColumns = { "sales", "goods", "wages", "rent", "marketing", "theft", "license", "ongoing", "profit" };
        private static readonly string[] MarketColumns = { "promo", "peak", "floor90", "fitted" };

        public static readonly string DailyHeader = "schema,run_id,ts_utc,version,day,node_id,kind," + string.Join(",", SpendColumns)
            + "," + string.Join(",", MarketColumns) + ",mktMiss,mktMissCap,health,drySkus,debt,dailyInterest,reserve";

        private static readonly HashSet<string> Traced = new HashSet<string>(StringComparer.Ordinal)
        {
            "hub.stock", "store.stock", "store.register", "route.plan", "import.sku",
            "factory.stock", "truck.stock", "store.sold", "stock.delta", "money.eval",
        };

        private static readonly Dictionary<string, (string Domain, string Action)> Decided =
            new Dictionary<string, (string, string)>(StringComparer.Ordinal)
            {
                ["factory.raw.capped"] = ("factory", "raw_capped"),
                ["loan.skipped"] = ("loan", "loan_skipped"),
                ["loan.taken"] = ("loan", "loan_taken"),
                ["loan.repaid"] = ("loan", "loan_repaid"),
                ["capex.held"] = ("capex", "capex_held"),
                ["restock.held"] = ("supply", "restock_held"),
                ["marketing.held"] = ("marketing", "marketing_held"),
                ["marketing.started"] = ("marketing", "marketing_started"),
                ["marketing.stopped"] = ("marketing", "marketing_stopped"),
            };

        private static readonly HashSet<string> Alarms = new HashSet<string>(StringComparer.Ordinal)
        {
            "crash.caught", "breaker.tripped", "autopilot.halted", "SILENT_NOOP", "PARTIAL_MUTATION",
        };

        private static readonly HashSet<string> NotState = new HashSet<string>(StringComparer.Ordinal)
        {
            "version", "day", "street", "number", "item", "reason", "target", "warehouse", "call",
        };

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Run> Runs = new Dictionary<string, Run>(StringComparer.OrdinalIgnoreCase);
        private static volatile bool _armed;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private sealed class DayFacts
        {
            public readonly Dictionary<string, LogFields> Market = new Dictionary<string, LogFields>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> Miss = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, HashSet<string>> Dry = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
            public LogFields? Health;
            public MoneyEval? Money;
            public string RawCapBy = FactoryRawCap.NoCap;
            public int Decisions;
            public int Capped;
            public int Skipped;
        }

        private sealed class Pile
        {
            public string Event = "";
            public string Place = "";
            public string Item = "";
        }

        private sealed class Run
        {
            public string Id = "";
            public string Log = "";
            public string Root = "";
            public int Day;
            public int Snap;
            public readonly Dictionary<int, DayFacts> Days = new Dictionary<int, DayFacts>();
            public readonly HashSet<int> Pins = new HashSet<int>();
            public readonly HashSet<string> Failed = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> Ids = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, Pile> Homes = new Dictionary<string, Pile>(StringComparer.Ordinal);
            public readonly List<Pile> Piles = new List<Pile>();
            public readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal);
            public int PreparedDay;
            public IReadOnlyList<string>? PreparedSpend;
            public MoneyEval? PreparedMoney;

            public string Trace => Path.Combine(Root, TraceDir);
            public string Pinned => Path.Combine(Trace, "pinned");
            public string Daily => Path.Combine(Root, AnalyticsDir, "store_daily.csv");
            public string Decisions => Path.Combine(Root, AnalyticsDir, "dream_decisions.jsonl");

            public DayFacts Facts(int day)
            {
                if (!Days.TryGetValue(day, out var facts))
                {
                    facts = new DayFacts();
                    Days[day] = facts;
                }

                return facts;
            }

            public string IdOf(string place) => Ids.TryGetValue(place, out var id) ? id : place;
        }

        public static string Route(string? name)
        {
            return name != null && Traced.Contains(name) ? "trace" : "log";
        }

        public static string Open(string? localAppData, int day)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return "";
            }

            var log = LoadLog.CeoLogPath(localAppData!);
            var run = new Run
            {
                Id = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Log = log,
                Root = Path.GetDirectoryName(log)!,
                Day = day,
            };
            try
            {
                lock (Gate)
                {
                    // Leftovers belong to a run whose log was never archived. Keep them apart.
                    Stash(run.Root, Path.Combine(run.Root, "orphan-sidecars", run.Id));
                    Directory.CreateDirectory(run.Trace);
                    Directory.CreateDirectory(Path.Combine(run.Root, AnalyticsDir));
                    LinkWriter.WriteAllText(run.Daily, DailyHeader + "\n", Utf8);
                    WorkBudget.NoteFileWrite();
                    LinkWriter.WriteAllText(run.Decisions, "", Utf8);
                    WorkBudget.NoteFileWrite();
                    LinkWriter.Ready();
                    Runs[log] = run;
                    _armed = true;
                }
            }
            catch (Exception ex)
            {
                Fail(run, day, "open", ex);
                return "";
            }

            Say(run, "opened", day, " run_id=" + run.Id + " schema=" + N(Schema)
                + " keepDays=" + N(TraceRetention.KeepDays) + " maxPinned=" + N(TraceRetention.MaxPinned));
            return run.Id;
        }

        public static void Close(string? localAppData)
        {
            if (!_armed || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            lock (Gate)
            {
                Runs.Remove(LoadLog.CeoLogPath(localAppData!));
                _armed = Runs.Count > 0;
            }
        }

        public static bool IsOpen(string? localAppData)
        {
            return Find(localAppData) != null;
        }

        // Nest the finished run's sidecars beside its archived log.
        internal static void Archive(string? localAppData, string? folder)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(folder))
            {
                return;
            }

            Close(localAppData);
            var log = LoadLog.CeoLogPath(localAppData!);
            var root = Path.GetDirectoryName(log)!;
            try
            {
                lock (Gate)
                {
                    Stash(root, folder!);
                }
            }
            catch (Exception ex)
            {
                Fail(new Run { Log = log, Root = root }, 0, "archive", ex);
            }
        }

        private static void Stash(string root, string folder)
        {
            foreach (var name in new[] { TraceDir, AnalyticsDir })
            {
                var from = Path.Combine(root, name);
                if (Directory.Exists(from))
                {
                    Directory.CreateDirectory(folder);
                    LinkWriter.Ready();
                    LinkWriter.CloseUnder(from);
                    Directory.Move(from, Path.Combine(folder, name));
                }
            }
        }

        private static Run? Find(string? localAppData)
        {
            return !_armed || string.IsNullOrEmpty(localAppData) ? null : FindLog(LoadLog.CeoLogPath(localAppData!));
        }

        private static Run? FindLog(string log)
        {
            lock (Gate)
            {
                return Runs.TryGetValue(log, out var run) ? run : null;
            }
        }

        // ------------------------------------------------------------ T2 snapshots

        // Returns the ceo.log marker for this snapshot, or null when the caller must log the rows itself.
        internal static string? Snapshot(
            string localAppData,
            int day,
            int hour,
            string phase,
            IReadOnlyList<WarehouseHold>? holds,
            IReadOnlyList<StockRow>? stores,
            IReadOnlyList<RegisterRow>? registers,
            IReadOnlyList<RouteRow>? routes,
            IReadOnlyList<ImportRow>? imports,
            IReadOnlyList<StockRow>? factories,
            IReadOnlyList<TruckRow>? trucks,
            IReadOnlyList<StockRow>? sold,
            IReadOnlyList<string> deltas,
            HubMap? map)
        {
            var run = Find(localAppData);
            if (run == null)
            {
                return null;
            }

            try
            {
                lock (Gate)
                {
                    run.Day = Math.Max(run.Day, day);
                    Learn(run, holds, map);
                    var snap = ++run.Snap;
                    var stamp = Now();
                    var text = new StringBuilder();
                    int rows = 0, zeroes = 0;

                    SidecarJson Row(string name, string place, string? item, string? to = null)
                    {
                        rows++;
                        var row = Head(text, run, stamp).Text("event", name).Int("day", day).Int("hour", hour).Text("phase", phase)
                            .Int("snap", snap).Text("node_id", run.IdOf(place));
                        if (to != null)
                        {
                            row.Text("to_id", run.IdOf(to));
                        }

                        return item == null ? row : row.Text("item_id", item);
                    }

                    var now = new Dictionary<string, int>(StringComparer.Ordinal);
                    var order = new List<Pile>();

                    void Hold(string name, string place, string item, int amount)
                    {
                        if (item.Length == 0 || place.Length == 0)
                        {
                            return;
                        }

                        var key = Remember(run, name, place, item);
                        if (!now.TryGetValue(key, out var prior))
                        {
                            order.Add(new Pile { Event = name, Place = place, Item = item });
                        }

                        now[key] = prior + Math.Max(0, amount);
                    }

                    foreach (var h in holds ?? Array.Empty<WarehouseHold>())
                    {
                        if (h != null)
                        {
                            Hold("hub.stock", h.Warehouse, h.Item, h.Amount);
                        }
                    }

                    foreach (var s in stores ?? Array.Empty<StockRow>())
                    {
                        if (s != null)
                        {
                            Hold("store.stock", s.Place, s.Item, s.Amount);
                        }
                    }

                    foreach (var f in factories ?? Array.Empty<StockRow>())
                    {
                        if (f != null)
                        {
                            Hold("factory.stock", f.Place, f.Item, f.Amount);
                        }
                    }

                    foreach (var r in routes ?? Array.Empty<RouteRow>())
                    {
                        if (r != null && r.Item.Length > 0 && r.Destination.Length > 0)
                        {
                            var home = run.Homes.TryGetValue(run.IdOf(r.Destination), out var known)
                                ? known
                                : new Pile { Event = "store.stock", Place = r.Destination };
                            Remember(run, home.Event, home.Place, r.Item);
                        }
                    }

                    // Law 5: every pile that took part in this run is reported, at 0 when gone.
                    foreach (var pile in run.Piles)
                    {
                        if (!now.ContainsKey(PileKey(pile.Event, pile.Place, pile.Item)))
                        {
                            order.Add(pile);
                        }
                    }

                    var facts = run.Facts(day);
                    foreach (var pile in order)
                    {
                        now.TryGetValue(PileKey(pile.Event, pile.Place, pile.Item), out var amount);
                        var field = pile.Event == "hub.stock" ? "warehouse" : pile.Event == "factory.stock" ? "factory" : "store";
                        Row(pile.Event, pile.Place, pile.Item).Text(field, pile.Place).Text("item", pile.Item).Int("amount", amount).EndLine();
                        var node = run.IdOf(pile.Place);
                        if (!facts.Dry.TryGetValue(node, out var dry))
                        {
                            dry = new HashSet<string>(StringComparer.Ordinal);
                            facts.Dry[node] = dry;
                        }

                        if (amount == 0)
                        {
                            zeroes++;
                            dry.Add(pile.Item);
                        }
                    }

                    foreach (var r in registers ?? Array.Empty<RegisterRow>())
                    {
                        if (r != null)
                        {
                            Row("store.register", r.Store, null).Text("store", r.Store).Text("register", r.Register).Int("bags", r.Bags).EndLine();
                        }
                    }

                    foreach (var r in routes ?? Array.Empty<RouteRow>())
                    {
                        if (r != null && r.Item.Length > 0)
                        {
                            Row("route.plan", r.Warehouse, r.Item, r.Destination).Text("warehouse", r.Warehouse)
                                .Text("destination", r.Destination).Text("item", r.Item).Int("target", r.Target).EndLine();
                        }
                    }

                    foreach (var r in imports ?? Array.Empty<ImportRow>())
                    {
                        if (r != null && StockTrace.Keep(r.Item, r.Amount))
                        {
                            Row("import.sku", r.Warehouse, r.Item).Text("warehouse", r.Warehouse).Text("family", r.Family)
                                .Text("item", r.Item).Int("amount", r.Amount).Int("next", r.Next).Text("assigned", r.Assigned).EndLine();
                        }
                    }

                    foreach (var r in trucks ?? Array.Empty<TruckRow>())
                    {
                        if (r != null && r.Amount > 0 && r.Item.Length > 0)
                        {
                            Row("truck.stock", r.Truck, r.Item).Text("truck", r.Truck).Text("item", r.Item).Int("amount", r.Amount).EndLine();
                        }
                    }

                    foreach (var r in sold ?? Array.Empty<StockRow>())
                    {
                        if (r != null && r.Amount > 0 && r.Item.Length > 0)
                        {
                            Row("store.sold", r.Place, r.Item).Text("store", r.Place).Text("item", r.Item).Int("amount", r.Amount).EndLine();
                        }
                    }

                    foreach (var line in deltas)
                    {
                        var d = new LogFields(line);
                        Row("stock.delta", d["place"], d["item"]).Text("place", d["place"]).Text("item", d["item"])
                            .Int("before", d.Int("before")).Int("after", d.Int("after")).Int("delta", d.Int("delta")).EndLine();
                    }

                    Append(DayFile(run.Trace, day), text.ToString());
                    return Line("snapshot", day, StockTrace.Grain(hour, phase) + " snap=" + N(snap) + " rows=" + N(rows) + " zeroes=" + N(zeroes));
                }
            }
            catch (Exception ex)
            {
                Fail(run, day, "snapshot", ex);
                return null;
            }
        }

        private static void Learn(Run run, IReadOnlyList<WarehouseHold>? holds, HubMap? map)
        {
            void Home(string name, string place, string id)
            {
                if (place.Length == 0 || id.Trim().Length == 0)
                {
                    return;
                }

                run.Ids[place] = id;
                run.Homes[id] = new Pile { Event = name, Place = place };
            }

            if (map != null)
            {
                foreach (var hub in map.Hubs)
                {
                    Home("hub.stock", hub.Key, hub.Value);
                }

                foreach (var alias in map.Aliases)
                {
                    Home("factory.stock", alias.Key, alias.Value);
                }
            }

            foreach (var h in holds ?? Array.Empty<WarehouseHold>())
            {
                if (h != null && h.Street.Length > 0)
                {
                    Home("hub.stock", h.Warehouse, HubMonitor.NodeId(h.Street, h.Number));
                }
            }
        }

        private static string PileKey(string name, string place, string item) => name + "\n" + place + "\n" + item;

        private static string Remember(Run run, string name, string place, string item)
        {
            var key = PileKey(name, place, item);
            if (run.Known.Add(key))
            {
                run.Piles.Add(new Pile { Event = name, Place = place, Item = item });
            }

            return key;
        }

        // ------------------------------------------------------------ observed T1 lines

        internal static void Observe(string path, string text)
        {
            if (!_armed)
            {
                return;
            }

            var run = FindLog(path);
            if (run == null)
            {
                return;
            }

            var at = 0;
            while (at < text.Length)
            {
                var end = text.IndexOf('\n', at);
                if (end < 0)
                {
                    end = text.Length;
                }

                var space = text.IndexOf(' ', at, Math.Min(end - at, 40));
                if (space > at)
                {
                    var name = text.Substring(at, space - at);
                    if (Watched(name))
                    {
                        try
                        {
                            string? note;
                            lock (Gate)
                            {
                                note = Take(run, name, new LogFields(text.Substring(at, end - at).TrimEnd('\r')));
                            }

                            if (note != null)
                            {
                                LoadLog.Append(run.Log, note);
                            }
                        }
                        catch (Exception ex)
                        {
                            Fail(run, run.Day, "observe", ex);
                        }
                    }
                }

                at = end + 1;
            }
        }

        private static bool Watched(string name)
        {
            return Decided.ContainsKey(name) || Alarms.Contains(name)
                || name == "health.check" || name == "marketing.usable" || name == "autopilot.paused";
        }

        private static string? Take(Run run, string name, LogFields f)
        {
            var day = f.Int("day");
            if (day <= 0)
            {
                day = run.Day;
            }

            if (Alarms.Contains(name))
            {
                return Pin(run, day, name);
            }

            if (name == "autopilot.paused")
            {
                return f["reason"] == "stuck" || f["reason"] == "failures" ? Pin(run, day, "autopilot_" + f["reason"]) : null;
            }

            if (day <= 0)
            {
                return null;
            }

            var facts = run.Facts(day);
            if (name == "health.check")
            {
                facts.Health = f;
                if (f.Int("mktMissFloor") > 0)
                {
                    return Pin(run, day, "mkt_miss_floor");
                }

                return f["status"] == "fail" ? Pin(run, day, "health_" + f["reason"]) : null;
            }

            var node = f.Node;
            if (node.Length > 0 && f["promo"].Length > 0)
            {
                facts.Market[node] = f;
            }

            if (name == "marketing.usable")
            {
                facts.Miss[node] = f["miss"];
                return null;
            }

            Decide(run, facts, name, day, f);
            return null;
        }

        private static string? Pin(Run run, int day, string reason)
        {
            return day > 0 && run.Pins.Add(day) ? Line("pinned", day, " reason=" + reason) : null;
        }

        private static void Decide(Run run, DayFacts facts, string name, int day, LogFields f)
        {
            var (domain, action) = Decided[name];
            var node = f.Node.Length > 0 ? f.Node : f["warehouse"].Length > 0 ? run.IdOf(f["warehouse"]) : Empire;
            var reason = f.Or("reason", f.Or("rawCapBy", "none"));
            if (!facts.Seen.Add(string.Join("\n", name, node, f["item"], f["target"], f["due"], reason)))
            {
                return;
            }

            var stamp = Now();
            var text = new StringBuilder();
            var row = Head(text, run, stamp).Int("day", day).Text("domain", domain).Text("action", action).Text("reason", reason)
                .Text("node_id", node).Text("item_id", f["item"]).Text("target", f["target"]);
            State(row.Child("state"), f).End();
            row.EndLine();
            Append(run.Decisions, text.ToString());
            facts.Decisions++;

            if (action == "raw_capped")
            {
                facts.Capped++;
                // cash_reserve outranks any other clip on the same day.
                if (facts.RawCapBy != FactoryRawCap.CashReserve)
                {
                    facts.RawCapBy = reason;
                }
            }
            else if (action == "loan_skipped")
            {
                facts.Skipped++;
            }
            else
            {
                return;
            }

            var eval = new StringBuilder();
            State(Head(eval, run, stamp).Text("event", "money.eval").Int("day", day)
                .Text("bucket", action == "raw_capped" ? "factory_raw" : "loan")
                .Text("node_id", node).Text("verdict", action).Text("reason", reason), f).EndLine();
            Append(DayFile(run.Trace, day), eval.ToString());
        }

        private static SidecarJson State(SidecarJson json, LogFields f)
        {
            foreach (var pair in f.Pairs)
            {
                if (!NotState.Contains(pair.Key))
                {
                    json.Auto(pair.Key, pair.Value);
                }
            }

            return json;
        }

        // ------------------------------------------------------------ loans

        // Money.Decide, plus one loan.skipped line per day and reason when a wanted loan is refused.
        public static string LoanDecision(
            string? localAppData,
            int day,
            int stage,
            decimal cash,
            decimal dailyCost,
            decimal profit,
            IReadOnlyList<LoanOffer>? offers,
            LoanBalance? loan,
            decimal bestPaybackRate,
            decimal fullCapexNeed,
            int ownedStores,
            decimal pendingImports,
            bool higherRoiQueued,
            CapitalItem? pendingTop,
            decimal existingDailyPayments,
            out MoneyPick pick,
            decimal continuitySpend = 0m)
        {
            pick = Money.Decide(stage, cash, dailyCost, profit, offers, loan, bestPaybackRate, fullCapexNeed,
                ownedStores, pendingImports, higherRoiQueued, pendingTop, existingDailyPayments, continuitySpend);
            var run = Find(localAppData);
            if (run == null || pick.Chosen)
            {
                return "";
            }

            try
            {
                var reason = Money.LoanRefusal(stage, cash, dailyCost, profit, offers, loan, fullCapexNeed, ownedStores, pendingImports, pendingTop, existingDailyPayments, continuitySpend);
                if (reason.Length == 0)
                {
                    return "";
                }

                var target = Money.GrowthEligible(pendingTop) ? pendingTop!.Target : ownedStores >= 1 && fullCapexNeed > 0m ? "capex" : "stage1";
                lock (Gate)
                {
                    if (!run.Facts(day).Seen.Add("loan-skip\n" + reason + "\n" + target))
                    {
                        return "";
                    }
                }

                var need = Money.LoanTarget(pendingTop, fullCapexNeed, ownedStores);
                var avail = Money.LoanAvailable(cash, dailyCost, pendingImports, continuitySpend);
                var existing = Money.ExistingDailyPayments(loan, existingDailyPayments);
                var line = "loan.skipped version=" + LoadLog.Version + " day=" + N(day) + " reason=" + reason
                    + " target=" + target.Replace(' ', '_')
                    + " avail=" + M(avail) + " need=" + M(need) + " shortfall=" + M(need - avail)
                    + " reserve=" + M(Money.Reserve(dailyCost, pendingImports)) + " profit=" + M(profit)
                    + " loanPayDay=" + M(existing) + " cover=" + M(profit * Money.LoanCover - existing);
                LoadLog.Append(run.Log, line);
                return line;
            }
            catch (Exception ex)
            {
                Fail(run, day, "loan", ex);
                return "";
            }
        }

        // ------------------------------------------------------------ day roll

        public static void Prepare(string? localAppData, int day, IReadOnlyList<string>? spend, MoneyEval? money)
        {
            var run = Find(localAppData);
            if (run == null)
            {
                return;
            }

            lock (Gate)
            {
                run.PreparedDay = day;
                run.PreparedSpend = spend;
                run.PreparedMoney = money;
            }
        }

        internal static void Roll(string localAppData, int day)
        {
            var run = Find(localAppData);
            if (run == null)
            {
                return;
            }

            string line;
            try
            {
                lock (Gate)
                {
                    var ready = run.PreparedDay == day;
                    var spend = ready ? run.PreparedSpend : null;
                    var money = ready ? run.PreparedMoney : null;
                    run.PreparedSpend = null;
                    run.PreparedMoney = null;
                    run.Day = Math.Max(run.Day, day);

                    var done = run.Facts(day - 1);
                    run.Facts(day).Money = money;
                    var stamp = Now();
                    if (money != null)
                    {
                        var eval = new StringBuilder();
                        Head(eval, run, stamp).Text("event", "money.eval").Int("day", day).Text("bucket", "day_roll").Text("node_id", Empire)
                            .Num("cash", money.Cash).Num("dailyCost", money.DailyCost).Num("pending", money.Pending)
                            .Num("reserve", money.Reserve).Num("avail", money.Available).Num("spendRoom", money.SpendRoom)
                            .Num("debt", money.Debt).Num("dailyInterest", money.DailyInterest).Num("loanPayDay", money.LoanPayDay)
                            .Text("rawCapBy", done.RawCapBy).EndLine();
                        Append(DayFile(run.Trace, day), eval.ToString());
                    }

                    // The check written just before this roll judges the day that closed.
                    var stores = WriteDaily(run, stamp, done, run.Facts(day).Health ?? done.Health, spend, money);
                    var (kept, purged, pinned) = Prune(run, day);
                    line = Line("rolled", day, " kept=" + N(kept) + " purged=" + N(purged) + " pinned=" + N(pinned)
                        + " stores=" + N(stores) + " decisions=" + N(done.Decisions)
                        + " debt=" + M(money?.Debt) + " dailyInterest=" + M(money?.DailyInterest) + " loanPayDay=" + M(money?.LoanPayDay)
                        + " reserve=" + M(money?.Reserve) + " avail=" + M(money?.Available) + " rawCapBy=" + done.RawCapBy);
                    foreach (var old in run.Days.Keys.Where(d => d < day - TraceRetention.KeepDays).ToList())
                    {
                        run.Days.Remove(old);
                    }
                }
            }
            catch (Exception ex)
            {
                Fail(run, day, "roll", ex);
                return;
            }

            LoadLog.Append(run.Log, line);
        }

        private static int WriteDaily(Run run, string stamp, DayFacts done, LogFields? health, IReadOnlyList<string>? spend, MoneyEval? money)
        {
            var text = new StringBuilder();
            var count = 0;
            foreach (var line in spend ?? Array.Empty<string>())
            {
                if (line == null || !line.StartsWith("spend.store ", StringComparison.Ordinal))
                {
                    continue;
                }

                var f = new LogFields(line);
                var node = f.Node;
                done.Market.TryGetValue(node, out var market);
                var cells = new List<string> { N(Schema), run.Id, stamp, LoadLog.Version, f["day"], node, f["kind"] };
                cells.AddRange(SpendColumns.Select(c => f.Or(c, Na)));
                cells.AddRange(MarketColumns.Select(c => market == null ? Na : market.Or(c, Na)));
                cells.Add(done.Miss.TryGetValue(node, out var miss) && miss.Length > 0 ? miss : Na);
                cells.Add(health == null ? Na : health.Or("mktMissCap", Na));
                cells.Add(health == null ? Na : health.Or("status", Na));
                cells.Add(done.Dry.TryGetValue(node, out var dry) ? N(dry.Count) : Na);
                cells.Add(M(money?.Debt));
                cells.Add(M(money?.DailyInterest));
                cells.Add(M(money?.Reserve));
                text.Append(string.Join(",", cells.Select(Cell))).Append('\n');
                count++;
            }

            Append(run.Daily, text.ToString());
            return count;
        }

        private static (int Kept, int Purged, int Pinned) Prune(Run run, int day)
        {
            var live = DaysIn(run.Trace);
            var keep = new HashSet<int>(TraceRetention.KeepPins(run.Pins));
            run.Pins.IntersectWith(keep);
            foreach (var old in DaysIn(run.Pinned).Where(d => !keep.Contains(d)))
            {
                LinkWriter.Close(DayFile(run.Pinned, old));
                LinkWriter.Delete(DayFile(run.Pinned, old));
            }

            var purged = 0;
            foreach (var old in TraceRetention.Expired(live, day))
            {
                live.Remove(old);
                if (keep.Contains(old))
                {
                    Directory.CreateDirectory(run.Pinned);
                    LinkWriter.Close(DayFile(run.Trace, old));
                    LinkWriter.Move(DayFile(run.Trace, old), DayFile(run.Pinned, old));
                }
                else
                {
                    LinkWriter.Close(DayFile(run.Trace, old));
                    LinkWriter.Delete(DayFile(run.Trace, old));
                    purged++;
                }
            }

            LinkWriter.Ready();
            return (live.Count(d => d < day), purged, DaysIn(run.Pinned).Count);
        }

        private static List<int> DaysIn(string folder)
        {
            var days = new List<int>();
            if (!Directory.Exists(folder))
            {
                return days;
            }

            foreach (var file in Directory.GetFiles(folder, "day-*.jsonl"))
            {
                if (int.TryParse(Path.GetFileNameWithoutExtension(file).Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out var d))
                {
                    days.Add(d);
                }
            }

            return days;
        }

        // ------------------------------------------------------------ telemetry

        // Extra telemetry.csv cells for `day`, or null when this run knows nothing about it.
        internal static string[]? TelemetryCells(string localAppData, int day)
        {
            var run = Find(localAppData);
            if (run == null)
            {
                return null;
            }

            lock (Gate)
            {
                if (!run.Days.TryGetValue(day, out var f))
                {
                    return null;
                }

                var m = f.Money;
                return new[]
                {
                    M(m?.Debt), M(m?.DailyInterest), M(m?.LoanPayDay), M(m?.Reserve), M(m?.Pending), M(m?.Available),
                    f.RawCapBy, N(f.Capped), N(f.Skipped),
                };
            }
        }

        // ------------------------------------------------------------ plumbing

        private static SidecarJson Head(StringBuilder text, Run run, string stamp)
        {
            return new SidecarJson(text).Int("schema", Schema).Text("run_id", run.Id).Text("ts_utc", stamp).Text("version", LoadLog.Version);
        }

        private static string DayFile(string folder, int day)
        {
            return Path.Combine(folder, "day-" + day.ToString("0000", CultureInfo.InvariantCulture) + ".jsonl");
        }

        private static void Append(string path, string text)
        {
            if (text.Length == 0)
            {
                return;
            }

            LinkWriter.Append(path, text);
            WorkBudget.NoteFileWrite();
        }

        private static string Cell(string value)
        {
            return value.IndexOfAny(new[] { ',', '"', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Line(string name, int day, string rest)
        {
            return "sidecar." + name + " version=" + LoadLog.Version + " day=" + N(day) + rest;
        }

        private static void Say(Run run, string name, int day, string rest)
        {
            LoadLog.Append(run.Log, Line(name, day, rest));
        }

        // Logging must never crash the simulation.
        private static void Fail(Run run, int day, string where, Exception ex)
        {
            try
            {
                lock (Gate)
                {
                    if (!run.Failed.Add(where + N(day)))
                    {
                        return;
                    }
                }

                Say(run, "failed", day, " where=" + where + " type=" + ex.GetType().Name);
            }
            catch (Exception)
            {
            }
        }

        private static string Now() => DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string M(decimal? value) => value.HasValue ? SidecarJson.Format(value.Value) : Na;
    }
}
