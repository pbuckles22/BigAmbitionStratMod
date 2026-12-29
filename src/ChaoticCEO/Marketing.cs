using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class MarketingStartPick
    {
        public MarketingStartPick(
            bool started,
            string street,
            int number,
            string type,
            decimal dailyCost,
            string call,
            string reason,
            int peak = 0,
            int floor90 = 0,
            string peakSrc = "",
            int spawnPeak = 0,
            int promo = 0,
            int fitted = 0,
            decimal heldCost = 0m,
            decimal heldGain = 0m,
            RunwayVerdict? runway = null)
        {
            Runway = runway;
            HeldCost = heldCost;
            HeldGain = heldGain;
            Started = started;
            Street = street ?? "";
            Number = number;
            Type = type ?? "";
            DailyCost = dailyCost;
            Call = call ?? "";
            Reason = reason ?? "";
            Peak = peak;
            Floor90 = floor90;
            PeakSrc = peakSrc ?? "";
            SpawnPeak = spawnPeak;
            Promo = promo;
            Fitted = fitted;
        }

        public bool Started { get; }

        public string Street { get; }

        public int Number { get; }

        public string Type { get; }

        public decimal DailyCost { get; }

        public string Call { get; }

        public string Reason { get; }

        public int Peak { get; }

        public int Floor90 { get; }

        public string PeakSrc { get; }

        public int SpawnPeak { get; }

        public int Promo { get; }

        public int Fitted { get; }

        // Evidence for a cover hold. DailyCost stays 0 because nothing is spent.
        public decimal HeldCost { get; }

        public decimal HeldGain { get; }

        public RunwayVerdict? Runway { get; }
    }

    public sealed class MarketingQuote
    {
        public MarketingQuote(
            string reason,
            decimal cost,
            decimal gain,
            string type = "",
            decimal heldCost = 0m,
            decimal heldGain = 0m,
            RunwayVerdict? runway = null)
        {
            Runway = runway;
            HeldCost = heldCost;
            HeldGain = heldGain;
            Reason = reason ?? "";
            Cost = cost;
            Gain = gain;
            Type = type ?? "";
        }

        public string Reason { get; }

        public decimal Cost { get; }

        public decimal Gain { get; }

        public string Type { get; }

        // Evidence for a cover hold. Cost and Gain stay 0 so a refused quote is never spent.
        public decimal HeldCost { get; }

        public decimal HeldGain { get; }

        public RunwayVerdict? Runway { get; }
    }

    public sealed class MarketingMix
    {
        public MarketingMix(bool chosen, string types, decimal dailyCost, int promotion, string reason)
        {
            Chosen = chosen;
            Types = types ?? "";
            DailyCost = dailyCost;
            Promotion = promotion;
            Reason = reason ?? "";
        }

        public bool Chosen { get; }

        public string Types { get; }

        public decimal DailyCost { get; }

        public int Promotion { get; }

        public string Reason { get; }
    }

    public sealed class MarketingStoreFacts
    {
        public MarketingStoreFacts(
            string street,
            int number,
            bool open,
            bool staffed,
            bool alreadyActive,
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength,
            int peak,
            int usableCap,
            int customers,
            decimal revenue,
            decimal promotionBase = Marketing.PromotionBase,
            string peakSrc = "",
            int spawnPeak = 0,
            int promo = 0)
        {
            Street = street ?? "";
            Number = number;
            Open = open;
            Staffed = staffed;
            AlreadyActive = alreadyActive;
            SquareMeters = squareMeters;
            Traffic = traffic;
            ReachMultiplier = reachMultiplier;
            Strength = strength;
            Peak = peak;
            UsableCap = usableCap;
            Customers = customers;
            Revenue = revenue;
            PromotionBase = promotionBase;
            PeakSrc = peakSrc ?? "";
            SpawnPeak = spawnPeak;
            Promo = promo;
        }

        public string Street { get; }

        public int Number { get; }

        public bool Open { get; }

        public bool Staffed { get; }

        public bool AlreadyActive { get; }

        public int SquareMeters { get; }

        public int Traffic { get; }

        public decimal ReachMultiplier { get; }

        public decimal Strength { get; }

        public int Peak { get; }

        public int UsableCap { get; }

        public int Customers { get; }

        public decimal Revenue { get; }

        public decimal PromotionBase { get; }

        public string PeakSrc { get; }

        public int SpawnPeak { get; }

        public int Promo { get; }

        public SupplyRunway? Runway { get; set; }

        public string Place
        {
            get
            {
                return Street + " " + Number.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    public sealed class MarketingStopPick
    {
        public MarketingStopPick(bool stopped, string street, int number, string call)
        {
            Stopped = stopped;
            Street = street ?? "";
            Number = number;
            Call = call ?? "";
        }

        public bool Stopped { get; }

        public string Street { get; }

        public int Number { get; }

        public string Call { get; }
    }

    public static class Marketing
    {
        public const decimal MarketingCover = 0.5m;

        public const string StarterType = "SmallInternet";

        public const decimal StarterCost = 100m;

        public const decimal StarterGain = 250m;

        public const string Allowed = "allowed";

        public const int Cliff = 97;

        public const decimal PeakHeadroom = 0.90m;

        public const decimal PromotionBase = 0.5m;

        public const decimal PromotionLift = 0.75m;

        public static bool DoorOpen(bool open, bool scheduledOpen)
        {
            return open && scheduledOpen;
        }

        public static string Gate(bool open, bool staffed)
        {
            // 10.5-cash.6. Doctrine 01: G1 then G3. A closed door wins over an empty shift.
            if (!open)
            {
                return "g1";
            }

            if (!staffed)
            {
                return "g3";
            }

            return Allowed;
        }

        public static MarketingQuote Quote(bool open, bool staffed, bool alreadyActive)
        {
            var gate = Gate(open, staffed);
            if (gate != Allowed || alreadyActive)
            {
                return new MarketingQuote(alreadyActive && gate == Allowed ? "" : gate, 0m, 0m);
            }

            return new MarketingQuote(Allowed, StarterCost, StarterGain);
        }

        public static MarketingStartPick Consider(
            bool hasLoan,
            decimal dailyCost,
            decimal gain,
            bool alreadyActive,
            string? street,
            int number,
            string? type,
            ApiNote? api,
            bool open,
            bool staffed)
        {
            // A missing loan does not skip the gate. G1 then G3 still decide.
            _ = hasLoan;
            return Start(dailyCost, gain, alreadyActive, street, number, type, api, open, staffed);
        }

        public static MarketingStartPick Start(
            decimal dailyCost,
            decimal gain,
            bool alreadyActive,
            string? street,
            int number,
            string? type,
            ApiNote? api,
            bool open,
            bool staffed)
        {
            var call = api == null ? "" : api.Call("marketing start");
            var place = street ?? "";
            var kind = type ?? "";
            var gate = Gate(open, staffed);
            if (gate != Allowed)
            {
                return new MarketingStartPick(false, place, number, kind, 0m, "", gate);
            }

            if (alreadyActive
                || place.Length == 0
                || number <= 0
                || kind.Length == 0
                || dailyCost <= 0m
                || gain <= 0m
                || call.Length == 0
                || dailyCost >= gain * MarketingCover)
            {
                return NoneStart();
            }

            return new MarketingStartPick(true, place, number, kind, dailyCost, call, Allowed);
        }

        public static MarketingStopPick Stop(
            bool alreadyActive,
            string? street,
            int number,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("marketing stop");
            var place = street ?? "";
            if (!alreadyActive || place.Length == 0 || number <= 0 || call.Length == 0)
            {
                return NoneStop();
            }

            return new MarketingStopPick(true, place, number, call);
        }

        public static string RecordStart(string localAppData, MarketingStartPick? pick, int day)
        {
            if (pick == null || !pick.Started)
            {
                return "";
            }

            var line = "marketing.started version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + pick.Type
                + " dailyCost=" + pick.DailyCost.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call
                + Evidence(pick);
            return AppendOnce(localAppData, line);
        }

        public static string RecordStop(string localAppData, MarketingStopPick? pick, int day)
        {
            if (pick == null || !pick.Stopped)
            {
                return "";
            }

            var line = "marketing.stopped version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordHeld(string localAppData, MarketingStartPick? pick, int day)
        {
            if (pick == null || pick.Started || pick.Reason.Length == 0 || pick.Reason == Allowed)
            {
                return "";
            }

            var line = "marketing.held version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " reason=" + pick.Reason
                + Evidence(pick)
                + CoverEvidence(pick);
            return AppendOnce(localAppData, line);
        }

        private static string CoverEvidence(MarketingStartPick pick)
        {
            if (pick.Reason == DemandProjection.SupplyRunwayReason && pick.Runway != null)
            {
                return pick.Runway.Evidence
                    + " targetPromo=" + pick.Runway.TargetPromo.ToString(CultureInfo.InvariantCulture);
            }

            if (pick.Reason != "cover")
            {
                return "";
            }

            return " dailyCost=" + pick.HeldCost.ToString(CultureInfo.InvariantCulture)
                + " gain=" + pick.HeldGain.ToString(CultureInfo.InvariantCulture);
        }

        private static string Evidence(MarketingStartPick pick)
        {
            var src = pick.PeakSrc.Length == 0 ? MarketingPeak.Actual : pick.PeakSrc;
            return " peak=" + pick.Peak.ToString(CultureInfo.InvariantCulture)
                + " floor90=" + pick.Floor90.ToString(CultureInfo.InvariantCulture)
                + " peakSrc=" + src
                + " spawnPeak=" + pick.SpawnPeak.ToString(CultureInfo.InvariantCulture)
                + " promo=" + pick.Promo.ToString(CultureInfo.InvariantCulture)
                + " fitted=" + pick.Fitted.ToString(CultureInfo.InvariantCulture);
        }

        // Reach and daily price match Entities.MarketingTypeSettings.
        // Promotion matches BuildingRegistration.GetMarketingEfficiency plus
        // BusinessHelper.UpdatePromotion: traffic + rounded marketing percent
        // times neighborhood marketingStrength, capped at 100.
        private static readonly (string Type, int Reach, decimal Cost)[] Campaigns =
        {
            ("SmallInternet", 20, 100m),
            ("MediumInternet", 40, 250m),
            ("LargeInternet", 60, 500m),
            ("SmallBillboard", 100, 500m),
            ("MediumBillboard", 250, 2500m),
            ("LargeBillboard", 600, 6000m),
        };

        public static int PromotionTotal(
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength,
            int reach)
        {
            if (traffic < 0)
            {
                traffic = 0;
            }

            if (reach < 0)
            {
                reach = 0;
            }

            if (reachMultiplier < 0m)
            {
                reachMultiplier = 0m;
            }

            var efficiency = 0m;
            if (squareMeters > 0)
            {
                var ratio = (decimal)reach * reachMultiplier / squareMeters;
                if (ratio > 1m)
                {
                    ratio = 1m;
                }

                efficiency = ratio * 100m;
            }

            var marketing = Away(efficiency);
            var total = Away(traffic + (marketing * strength));
            if (total < 0)
            {
                return 0;
            }

            if (total > 100)
            {
                return 100;
            }

            return total;
        }

        public static MarketingMix Cheapest(
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength)
        {
            MarketingMix? best = null;
            var masks = 1 << Campaigns.Length;
            for (var mask = 1; mask < masks; mask++)
            {
                var reach = 0;
                var cost = 0m;
                var names = new List<string>();
                for (var i = 0; i < Campaigns.Length; i++)
                {
                    if ((mask & (1 << i)) == 0)
                    {
                        continue;
                    }

                    reach += Campaigns[i].Reach;
                    cost += Campaigns[i].Cost;
                    names.Add(Campaigns[i].Type);
                }

                var promotion = PromotionTotal(squareMeters, traffic, reachMultiplier, strength, reach);
                if (promotion < Cliff)
                {
                    continue;
                }

                var types = string.Join("+", names);
                if (best != null
                    && (cost > best.DailyCost
                        || (cost == best.DailyCost && promotion < best.Promotion)
                        || (cost == best.DailyCost && promotion == best.Promotion && string.CompareOrdinal(types, best.Types) >= 0)))
                {
                    continue;
                }

                best = new MarketingMix(true, types, cost, promotion, Allowed);
            }

            return best ?? new MarketingMix(false, "", 0m, 0, "cliff");
        }

        // CustomerEntriesCalculator.GetPromotionMultiplier is
        // baseCustomerPromotionMultiplier + 0.75 * promotion/100.
        // Hourly customers scale with that multiplier, so the lift on
        // observed revenue is revenue * (newM / oldM - 1). With no campaign
        // the stored promotion total is the traffic index.
        public static decimal ProjectGain(
            int customers,
            decimal revenue,
            int currentPromotion,
            int nextPromotion,
            decimal promotionBase)
        {
            if (customers <= 0 || revenue <= 0m || nextPromotion <= currentPromotion)
            {
                return 0m;
            }

            var oldM = promotionBase + (PromotionLift * (currentPromotion / 100m));
            var newM = promotionBase + (PromotionLift * (nextPromotion / 100m));
            if (oldM <= 0m || newM <= oldM)
            {
                return 0m;
            }

            return System.Math.Round(revenue * ((newM / oldM) - 1m), 2, System.MidpointRounding.AwayFromZero);
        }

        public static MarketingQuote QuoteSite(
            bool open,
            bool staffed,
            bool alreadyActive,
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength,
            int peak,
            int usableCap,
            int customers,
            decimal revenue,
            decimal promotionBase,
            SupplyRunway? runway = null)
        {
            var gate = Gate(open, staffed);
            if (gate != Allowed)
            {
                return new MarketingQuote(gate, 0m, 0m);
            }

            if (alreadyActive)
            {
                return new MarketingQuote("", 0m, 0m);
            }

            var mix = Cheapest(squareMeters, traffic, reachMultiplier, strength);
            if (!mix.Chosen)
            {
                return new MarketingQuote("cliff", 0m, 0m);
            }

            if (usableCap <= 0 || peak >= MarketingPeak.Floor90(usableCap))
            {
                return new MarketingQuote("capacity", 0m, 0m, mix.Types);
            }

            var gain = ProjectGain(customers, revenue, traffic, mix.Promotion, promotionBase);
            if (mix.DailyCost <= 0m || gain <= 0m || mix.DailyCost >= gain * MarketingCover)
            {
                return new MarketingQuote("cover", 0m, 0m, mix.Types, mix.DailyCost, gain);
            }

            // Doctrine 01 gate 5: importer-only stock must last to the post-import truck.
            var verdict = runway?.ForPromo(mix.Promotion);
            if (verdict != null && !verdict.Covered)
            {
                return new MarketingQuote(DemandProjection.SupplyRunwayReason, 0m, 0m, mix.Types, runway: verdict);
            }

            return new MarketingQuote(Allowed, mix.DailyCost, gain, mix.Types);
        }

        public static MarketingQuote QuoteFor(MarketingStoreFacts store)
        {
            return QuoteSite(
                store.Open,
                store.Staffed,
                store.AlreadyActive,
                store.SquareMeters,
                store.Traffic,
                store.ReachMultiplier,
                store.Strength,
                store.Peak,
                store.UsableCap,
                store.Customers,
                store.Revenue,
                store.PromotionBase,
                store.Runway);
        }

        public static MarketingQuote QuoteKeep(
            bool open,
            bool staffed,
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength,
            int customers,
            decimal revenue,
            decimal promotionBase)
        {
            // Capacity is a start gate. A live campaign raises peak, so the 90% line is not a stop.
            var gate = Gate(open, staffed);
            if (gate != Allowed)
            {
                return new MarketingQuote(gate, 0m, 0m);
            }

            var mix = Cheapest(squareMeters, traffic, reachMultiplier, strength);
            if (!mix.Chosen)
            {
                return new MarketingQuote("cliff", 0m, 0m);
            }

            var gain = ProjectGain(customers, revenue, traffic, mix.Promotion, promotionBase);
            if (mix.DailyCost <= 0m || gain <= 0m || mix.DailyCost >= gain * MarketingCover)
            {
                return new MarketingQuote("cover", 0m, 0m, mix.Types, mix.DailyCost, gain);
            }

            return new MarketingQuote(Allowed, mix.DailyCost, gain, mix.Types);
        }

        public static MarketingStartPick Choose(
            bool hasLoan,
            bool alreadyActive,
            string? street,
            int number,
            ApiNote? api,
            bool open,
            bool staffed,
            int squareMeters,
            int traffic,
            decimal reachMultiplier,
            decimal strength,
            int peak,
            int usableCap,
            int customers,
            decimal revenue,
            decimal promotionBase,
            string peakSrc = "",
            int spawnPeak = 0,
            int promo = 0,
            SupplyRunway? runway = null)
        {
            // A missing loan does not skip the gate. G1 then G3 still decide.
            _ = hasLoan;
            var quote = QuoteSite(
                open,
                staffed,
                alreadyActive,
                squareMeters,
                traffic,
                reachMultiplier,
                strength,
                peak,
                usableCap,
                customers,
                revenue,
                promotionBase,
                runway);
            var place = street ?? "";
            var floor90 = MarketingPeak.Floor90(usableCap);
            var src = peakSrc ?? "";
            if (quote.Reason != Allowed)
            {
                if (quote.Reason.Length == 0)
                {
                    return NoneStart();
                }

                return new MarketingStartPick(
                    false,
                    place,
                    number,
                    quote.Type,
                    0m,
                    "",
                    quote.Reason,
                    peak,
                    floor90,
                    src,
                    spawnPeak,
                    promo,
                    usableCap,
                    quote.HeldCost,
                    quote.HeldGain,
                    quote.Runway);
            }

            var call = api == null ? "" : api.Call("marketing start");
            if (place.Length == 0 || number <= 0 || call.Length == 0)
            {
                return NoneStart();
            }

            return new MarketingStartPick(
                true,
                place,
                number,
                quote.Type,
                quote.Cost,
                call,
                Allowed,
                peak,
                floor90,
                src,
                spawnPeak,
                promo,
                usableCap);
        }

        public static MarketingStartPick Next(
            IReadOnlyList<MarketingStoreFacts>? owned,
            bool hasLoan,
            ApiNote? api)
        {
            // 10.5-cash.16. Doctrine 01: every eligible owned store, not LastRent once per save.
            MarketingStartPick? hold = null;
            if (owned == null)
            {
                return NoneStart();
            }

            foreach (var store in owned)
            {
                if (store == null || store.AlreadyActive)
                {
                    continue;
                }

                var pick = Choose(
                    hasLoan,
                    store.AlreadyActive,
                    store.Street,
                    store.Number,
                    api,
                    store.Open,
                    store.Staffed,
                    store.SquareMeters,
                    store.Traffic,
                    store.ReachMultiplier,
                    store.Strength,
                    store.Peak,
                    store.UsableCap,
                    store.Customers,
                    store.Revenue,
                    store.PromotionBase,
                    store.PeakSrc,
                    store.SpawnPeak,
                    store.Promo,
                    store.Runway);
                if (pick.Started)
                {
                    return pick;
                }

                if (hold == null && pick.Reason.Length > 0)
                {
                    hold = pick;
                }
            }

            return hold ?? NoneStart();
        }

        public static MarketingStartPick NextUnheld(
            IReadOnlyList<MarketingStoreFacts>? owned,
            bool hasLoan,
            ApiNote? api,
            Func<string, string, bool>? holdDue)
        {
            // Live 1.25.2: an already-recorded hold on store N must not hide store N+1.
            if (owned == null)
            {
                return NoneStart();
            }

            var remaining = new List<MarketingStoreFacts>();
            foreach (var store in owned)
            {
                if (store != null)
                {
                    remaining.Add(store);
                }
            }

            while (remaining.Count > 0)
            {
                var pick = Next(remaining, hasLoan, api);
                if (pick.Started || pick.Reason.Length == 0)
                {
                    return pick;
                }

                var place = pick.Street + " " + pick.Number.ToString(CultureInfo.InvariantCulture);
                if (holdDue == null || holdDue(place, pick.Reason))
                {
                    return pick;
                }

                remaining.RemoveAll(store =>
                    store.Street == pick.Street && store.Number == pick.Number);
            }

            return NoneStart();
        }

        public static MarketingStopPick NextStop(
            IReadOnlyList<MarketingStoreFacts>? owned,
            ApiNote? api)
        {
            // 10.5-cash.17. Doctrine 01: keep a campaign only while that store still clears the gates.
            if (owned == null)
            {
                return NoneStop();
            }

            foreach (var store in owned)
            {
                if (store == null || !store.AlreadyActive)
                {
                    continue;
                }

                var quote = QuoteKeep(
                    store.Open,
                    store.Staffed,
                    store.SquareMeters,
                    store.Traffic,
                    store.ReachMultiplier,
                    store.Strength,
                    store.Customers,
                    store.Revenue,
                    store.PromotionBase);
                if (quote.Reason == Allowed)
                {
                    continue;
                }

                return Stop(true, store.Street, store.Number, api);
            }

            return NoneStop();
        }

        private static int Away(decimal value)
        {
            return (int)System.Math.Round(value, 0, System.MidpointRounding.AwayFromZero);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            LoadLog.NoteOnce(path, line);
            return line;
        }

        private static MarketingStartPick NoneStart()
        {
            return new MarketingStartPick(false, "", 0, "", 0m, "", "");
        }

        private static MarketingStopPick NoneStop()
        {
            return new MarketingStopPick(false, "", 0, "");
        }
    }

    public sealed class MarketingWatch
    {
        private readonly HashSet<string> _heldKeys = new HashSet<string>();
        private readonly HashSet<string> _startedPlaces = new HashSet<string>();
        private readonly HashSet<string> _stoppedPlaces = new HashSet<string>();
        private object? _started;
        private object? _startedSave;
        private object? _stopped;
        private object? _heldSave;

        public bool StartDue(object? save)
        {
            return save != null && !ReferenceEquals(_started, save);
        }

        public bool StartDue(object? save, string place)
        {
            if (save == null || string.IsNullOrEmpty(place))
            {
                return false;
            }

            if (!ReferenceEquals(_startedSave, save))
            {
                return true;
            }

            return !_startedPlaces.Contains(place);
        }

        public bool StopDue(object? save, bool ready)
        {
            return ready
                && save != null
                && ReferenceEquals(_started, save)
                && !ReferenceEquals(_stopped, save);
        }

        public void MarkStarted(object? save)
        {
            _started = save;
        }

        public void MarkStarted(object? save, string place)
        {
            if (save == null || string.IsNullOrEmpty(place))
            {
                return;
            }

            if (!ReferenceEquals(_startedSave, save))
            {
                _startedPlaces.Clear();
                _stoppedPlaces.Clear();
                _startedSave = save;
            }

            _startedPlaces.Add(place);
            _stoppedPlaces.Remove(place);
            _started = save;
        }

        public void MarkStopped(object? save)
        {
            _stopped = save;
        }

        public void MarkStopped(object? save, string place)
        {
            if (save == null || string.IsNullOrEmpty(place))
            {
                return;
            }

            if (!ReferenceEquals(_startedSave, save))
            {
                _stoppedPlaces.Clear();
            }

            _stoppedPlaces.Add(place);
            _startedPlaces.Remove(place);
            _stopped = save;
        }

        public bool HoldDue(object? save, string place, string reason)
        {
            if (save == null)
            {
                return false;
            }

            if (!ReferenceEquals(_heldSave, save))
            {
                return true;
            }

            return !_heldKeys.Contains(HoldKey(place, reason));
        }

        public void MarkHeld(object? save, string place, string reason)
        {
            if (!ReferenceEquals(_heldSave, save))
            {
                _heldKeys.Clear();
                _heldSave = save;
            }

            var heldPlace = place ?? "";
            var prefix = heldPlace + "|";
            _heldKeys.RemoveWhere(key => key.StartsWith(prefix, StringComparison.Ordinal));
            _heldKeys.Add(HoldKey(heldPlace, reason));
        }

        private static string HoldKey(string place, string reason)
        {
            return (place ?? "") + "|" + (reason ?? "");
        }

        public bool Active(object? save)
        {
            if (save == null || !ReferenceEquals(_started, save))
            {
                return false;
            }

            foreach (var place in _startedPlaces)
            {
                if (!_stoppedPlaces.Contains(place))
                {
                    return true;
                }
            }

            return _startedPlaces.Count == 0 && !ReferenceEquals(_stopped, save);
        }
    }
}
