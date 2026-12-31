using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChaoticCEO
{
    public sealed class PlannerFacts
    {
        public PlannerFacts(
            int day,
            int stage,
            IReadOnlyList<OpenCandidate>? opens,
            string? pendingOpen,
            IReadOnlyList<SiteCandidate>? sites,
            decimal cash,
            decimal reserve,
            MoneyPick? money,
            RunPick? run,
            IReadOnlyList<StoreHealth>? ownedHealth = null,
            TaxPaymentPick? tax = null,
            decimal truckLoadFraction = 0m,
            string? requiredCourse = null,
            IReadOnlyList<UnitRoiStore>? roiStores = null,
            bool hard = false,
            IReadOnlyList<OwnedLot>? ownedLots = null,
            decimal loanRoom = 0m,
            bool officeLeap = false)
        {
            Day = day;
            Stage = stage;
            Opens = opens ?? Array.Empty<OpenCandidate>();
            PendingOpen = pendingOpen ?? "";
            Sites = sites ?? Array.Empty<SiteCandidate>();
            Cash = cash;
            Reserve = reserve;
            Money = money ?? MoneyPick.None();
            Run = run ?? RunPick.None();
            OwnedHealth = ownedHealth;
            Tax = tax;
            TruckLoadFraction = truckLoadFraction;
            RequiredCourse = requiredCourse ?? "";
            RoiStores = roiStores;
            Hard = hard;
            OwnedLots = ownedLots;
            LoanRoom = loanRoom;
            OfficeLeap = officeLeap;
        }

        public int Day { get; }
        public int Stage { get; }
        public IReadOnlyList<OpenCandidate> Opens { get; }
        public string PendingOpen { get; }
        public IReadOnlyList<SiteCandidate> Sites { get; }
        public decimal Cash { get; }
        public decimal Reserve { get; }
        public MoneyPick Money { get; }
        public RunPick Run { get; }
        public IReadOnlyList<StoreHealth>? OwnedHealth { get; }
        public TaxPaymentPick? Tax { get; }
        public decimal TruckLoadFraction { get; }
        public string RequiredCourse { get; }
        public IReadOnlyList<UnitRoiStore>? RoiStores { get; }
        public bool Hard { get; }
        public IReadOnlyList<OwnedLot>? OwnedLots { get; }
        public decimal LoanRoom { get; }
        public bool OfficeLeap { get; }

        public static PlannerFacts NewSave(int day)
        {
            return new PlannerFacts(
                day,
                1,
                Open.StageOneCandidates(StarterCatalog.Catalog(), new Dictionary<string, int>(), ""),
                "",
                new[]
                {
                    new SiteCandidate(
                        "ba:street_seventhavenue",
                        30,
                        familyOnStreet: 0,
                        traffic: 20m,
                        dailyRent: 10m,
                        cost: 5_000m),
                },
                20_000m,
                100m,
                MoneyPick.None(),
                RunPick.None());
        }

        public static string Format(PlannerFacts? facts)
        {
            if (facts == null)
            {
                return "";
            }

            var text = new StringBuilder();
            text.Append("plan day=").Append(N(facts.Day))
                .Append(" stage=").Append(N(facts.Stage))
                .Append(" cash=").Append(D(facts.Cash))
                .Append(" reserve=").Append(D(facts.Reserve))
                .Append(" pending=").Append(facts.PendingOpen)
                .Append(" truck=").Append(D(facts.TruckLoadFraction))
                .Append(" course=").Append(facts.RequiredCourse)
                .Append(" hard=").Append(facts.Hard ? "true" : "false")
                .Append(" office=").Append(facts.OfficeLeap ? "true" : "false")
                .Append(" loanRoom=").Append(D(facts.LoanRoom))
                .Append('\n');
            foreach (var open in facts.Opens)
            {
                if (open == null)
                {
                    continue;
                }

                text.Append("plan.open type=").Append(open.Type)
                    .Append(" kind=").Append(open.Kind)
                    .Append(" profit=").Append(D(open.DailyProfit))
                    .Append(" wholesaler=").Append(open.WholesalerSells ? "true" : "false")
                    .Append(" family=").Append(open.Family)
                    .Append(" owned=").Append(N(open.OwnedOfFamily))
                    .Append(" warehouse=").Append(open.FamilyHasWarehouse ? "true" : "false")
                    .Append('\n');
            }

            foreach (var site in facts.Sites)
            {
                if (site == null)
                {
                    continue;
                }

                text.Append("plan.site street=").Append(site.Street)
                    .Append(" number=").Append(N(site.Number))
                    .Append(" family=").Append(N(site.FamilyOnStreet))
                    .Append(" traffic=").Append(D(site.Traffic))
                    .Append(" rent=").Append(D(site.DailyRent))
                    .Append(" cost=").Append(D(site.Cost))
                    .Append(" hood=").Append(site.Neighborhood)
                    .Append(" biz=").Append(N(site.BusinessesInNeighborhood))
                    .Append(" cap=").Append(N(site.Capacity))
                    .Append(" capex=").Append(D(site.FullCapexNeed))
                    .Append('\n');
            }

            var money = facts.Money ?? MoneyPick.None();
            text.Append("plan.money action=").Append(money.Action)
                .Append(" amount=").Append(D(money.Amount))
                .Append(" daily=").Append(N(money.DailyPayment))
                .Append(" chosen=").Append(money.Chosen ? "true" : "false")
                .Append(" bank=").Append(money.Bank)
                .Append('\n');
            var run = facts.Run ?? RunPick.None();
            text.Append("plan.run action=").Append(run.Action)
                .Append(" chosen=").Append(run.Chosen ? "true" : "false")
                .Append('\n');
            var tax = facts.Tax ?? TaxPaymentPick.None();
            text.Append("plan.tax kind=").Append(tax.Kind)
                .Append(" amount=").Append(D(tax.Amount))
                .Append(" chosen=").Append(tax.Chosen ? "true" : "false")
                .Append('\n');
            if (facts.OwnedHealth != null)
            {
                foreach (var row in facts.OwnedHealth)
                {
                    if (row == null)
                    {
                        continue;
                    }

                    text.Append("plan.health place=").Append(row.Place.Replace(" ", "_"))
                        .Append(" open=").Append(row.Open ? "true" : "false")
                        .Append(" stocked=").Append(row.Stocked ? "true" : "false")
                        .Append(" staffed=").Append(row.Staffed ? "true" : "false")
                        .Append(" selling=").Append(row.Selling ? "true" : "false")
                        .Append(" profitable=").Append(row.Profitable ? "true" : "false")
                        .Append(" customers=").Append(N(row.Customers))
                        .Append(" revenue=").Append(D(row.Revenue))
                        .Append(" profits=").Append(JoinProfits(row.RecentOpenDayProfits))
                        .Append(" untyped=").Append(row.Untyped ? "true" : "false")
                        .Append(" held=").Append(row.HeldClosed ? "true" : "false")
                        .Append(" scheduled=").Append(row.ScheduledOpen ? "true" : "false")
                        .Append('\n');
                }
            }

            if (facts.RoiStores != null)
            {
                foreach (var store in facts.RoiStores)
                {
                    if (store == null || store.Health == null)
                    {
                        continue;
                    }

                    text.Append("plan.roi place=").Append(store.Health.Place.Replace(" ", "_"))
                        .Append(" hours=").Append(N(store.WeeklyHours))
                        .Append(" cover=").Append(D(store.Cover))
                        .Append(" market=").Append(D(store.Market))
                        .Append(" check=").Append(store.CheckPrice ? "true" : "false")
                        .Append('\n');
                }
            }

            if (facts.OwnedLots != null)
            {
                foreach (var lot in facts.OwnedLots)
                {
                    if (lot == null)
                    {
                        continue;
                    }

                    text.Append("plan.lot street=").Append(lot.Street)
                        .Append(" number=").Append(N(lot.Number))
                        .Append(" hood=").Append(lot.Neighborhood)
                        .Append(" type=").Append(lot.BusinessType)
                        .Append(" trading=").Append(lot.Trading ? "true" : "false")
                        .Append(" cap=").Append(N(lot.Capacity))
                        .Append('\n');
                }
            }

            return text.ToString();
        }

        public static PlannerFacts Parse(string? text)
        {
            var day = 0;
            var stage = 1;
            var cash = 0m;
            var reserve = 0m;
            var pending = "";
            var truck = 0m;
            var course = "";
            var hard = false;
            var office = false;
            var loanRoom = 0m;
            var opens = new List<OpenCandidate>();
            var sites = new List<SiteCandidate>();
            var money = MoneyPick.None();
            var run = RunPick.None();
            TaxPaymentPick? tax = null;
            var health = new List<StoreHealth>();
            var roi = new List<UnitRoiStore>();
            var lots = new List<OwnedLot>();
            var healthByPlace = new Dictionary<string, StoreHealth>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(text))
            {
                foreach (var raw in text.Split('\n'))
                {
                    var line = raw.Trim().TrimEnd('\r');
                    if (line.StartsWith("plan day=", StringComparison.Ordinal) || line.StartsWith("plan ", StringComparison.Ordinal) && line.IndexOf(" day=", StringComparison.Ordinal) >= 0 && !line.StartsWith("plan.", StringComparison.Ordinal))
                    {
                        day = I(line, "day");
                        stage = I(line, "stage");
                        cash = M(line, "cash");
                        reserve = M(line, "reserve");
                        pending = T(line, "pending");
                        truck = M(line, "truck");
                        course = T(line, "course");
                        hard = T(line, "hard") == "true";
                        office = T(line, "office") == "true";
                        loanRoom = M(line, "loanRoom");
                    }
                    else if (line.StartsWith("plan.open ", StringComparison.Ordinal))
                    {
                        opens.Add(new OpenCandidate(
                            T(line, "type"),
                            T(line, "kind"),
                            M(line, "profit"),
                            T(line, "wholesaler") == "true",
                            T(line, "family"),
                            I(line, "owned"),
                            T(line, "warehouse") == "true"));
                    }
                    else if (line.StartsWith("plan.site ", StringComparison.Ordinal))
                    {
                        sites.Add(new SiteCandidate(
                            T(line, "street"),
                            I(line, "number"),
                            I(line, "family"),
                            M(line, "traffic"),
                            M(line, "rent"),
                            M(line, "cost"),
                            T(line, "hood"),
                            I(line, "biz"),
                            I(line, "cap"),
                            M(line, "capex")));
                    }
                    else if (line.StartsWith("plan.money ", StringComparison.Ordinal))
                    {
                        money = new MoneyPick(
                            T(line, "action"),
                            M(line, "amount"),
                            I(line, "daily"),
                            T(line, "chosen") == "true",
                            T(line, "bank"));
                    }
                    else if (line.StartsWith("plan.run ", StringComparison.Ordinal))
                    {
                        run = new RunPick(T(line, "action"), T(line, "chosen") == "true");
                    }
                    else if (line.StartsWith("plan.tax ", StringComparison.Ordinal))
                    {
                        tax = new TaxPaymentPick(T(line, "kind"), M(line, "amount"), T(line, "chosen") == "true");
                    }
                    else if (line.StartsWith("plan.health ", StringComparison.Ordinal))
                    {
                        var place = T(line, "place").Replace("_", " ");
                        var row = new StoreHealth(
                            T(line, "open") == "true",
                            T(line, "stocked") == "true",
                            T(line, "staffed") == "true",
                            T(line, "selling") == "true",
                            T(line, "profitable") == "true",
                            place,
                            I(line, "customers"),
                            M(line, "revenue"),
                            SplitProfits(T(line, "profits")),
                            T(line, "untyped") == "true",
                            T(line, "held") == "true",
                            T(line, "scheduled") != "false");
                        health.Add(row);
                        healthByPlace[place] = row;
                    }
                    else if (line.StartsWith("plan.roi ", StringComparison.Ordinal))
                    {
                        var place = T(line, "place").Replace("_", " ");
                        healthByPlace.TryGetValue(place, out var row);
                        roi.Add(new UnitRoiStore(
                            row,
                            I(line, "hours"),
                            M(line, "cover"),
                            M(line, "market"),
                            T(line, "check") != "false"));
                    }
                    else if (line.StartsWith("plan.lot ", StringComparison.Ordinal))
                    {
                        lots.Add(new OwnedLot(
                            T(line, "street"),
                            I(line, "number"),
                            T(line, "hood"),
                            T(line, "type"),
                            T(line, "trading") == "true",
                            I(line, "cap")));
                    }
                }
            }

            return new PlannerFacts(
                day,
                stage,
                opens,
                pending,
                sites,
                cash,
                reserve,
                money,
                run,
                health.Count > 0 ? health : null,
                tax,
                truck,
                course,
                roi.Count > 0 ? roi : null,
                hard,
                lots.Count > 0 ? lots : null,
                loanRoom,
                office);
        }

        public static PlannerFacts FromSnapshot(string? snapshot)
        {
            return Parse(snapshot);
        }

        private static string JoinProfits(IReadOnlyList<decimal>? profits)
        {
            if (profits == null || profits.Count == 0)
            {
                return "";
            }

            var text = new StringBuilder();
            for (var i = 0; i < profits.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }

                text.Append(D(profits[i]));
            }

            return text.ToString();
        }

        private static decimal[] SplitProfits(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Array.Empty<decimal>();
            }

            var parts = text.Split(',');
            var rows = new decimal[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                decimal.TryParse(parts[i], NumberStyles.Number, CultureInfo.InvariantCulture, out rows[i]);
            }

            return rows;
        }

        private static string T(string line, string key)
        {
            var token = key + "=";
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return "";
            }

            var start = at + token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }

        private static int I(string line, string key)
        {
            int.TryParse(T(line, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value);
            return value;
        }

        private static decimal M(string line, string key)
        {
            decimal.TryParse(T(line, key), NumberStyles.Number, CultureInfo.InvariantCulture, out var value);
            return value;
        }

        private static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string D(decimal value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    public static class PlannerCapture
    {
        public static PlannerFacts? Last { get; set; }
    }
}
