using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class OpenCandidate
    {
        public OpenCandidate(
            string type,
            string kind,
            decimal dailyProfit,
            bool wholesalerSells,
            string family,
            int ownedOfFamily,
            bool familyHasWarehouse)
        {
            Type = type ?? "";
            Kind = kind ?? "";
            DailyProfit = dailyProfit;
            WholesalerSells = wholesalerSells;
            Family = family ?? "";
            OwnedOfFamily = ownedOfFamily;
            FamilyHasWarehouse = familyHasWarehouse;
        }

        public string Type { get; }

        public string Kind { get; }

        public decimal DailyProfit { get; }

        public bool WholesalerSells { get; }

        public string Family { get; }

        public int OwnedOfFamily { get; }

        public bool FamilyHasWarehouse { get; }
    }

    public sealed class OpenPick
    {
        public OpenPick(string type, bool chosen)
        {
            Type = type ?? "";
            Chosen = chosen;
        }

        public string Type { get; }

        public bool Chosen { get; }

        public static OpenPick None()
        {
            return new OpenPick("", false);
        }
    }

    public static class Open
    {
        public const decimal TruckBusy = 0.85m;

        public static bool StageOneType(string? type)
        {
            return BusinessTypes.IsStarter(type);
        }

        public static OpenPick Decide(
            int stage,
            IReadOnlyList<OpenCandidate>? candidates,
            decimal truckLoadFraction,
            IReadOnlyList<StoreHealth>? ownedHealth = null,
            bool factoryPipeline = false,
            IReadOnlyList<UnitRoiStore>? roiStores = null,
            bool hard = false,
            bool officeLeap = false)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return OpenPick.None();
            }

            // 10.5-cash.18. Store N+1 opens on unit ROI G1–G4, not G5 Ready.
            if (!UnitRoiAllows(ownedHealth, roiStores, hard))
            {
                return OpenPick.None();
            }

            var busy = truckLoadFraction > TruckBusy;
            OpenCandidate? winner = null;
            foreach (var candidate in candidates)
            {
                if (!Eligible(stage, candidate, busy, factoryPipeline, officeLeap))
                {
                    continue;
                }

                if (winner == null || candidate.DailyProfit >= winner.DailyProfit)
                {
                    winner = candidate;
                }
            }

            return winner == null ? OpenPick.None() : new OpenPick(winner.Type, true);
        }

        public static IReadOnlyList<OpenCandidate> StageOneCandidates(
            IReadOnlyList<StarterOffer>? offers,
            IReadOnlyDictionary<string, int>? ownedByFamily,
            string? pendingOpen)
        {
            if (!string.IsNullOrEmpty(pendingOpen))
            {
                return Array.Empty<OpenCandidate>();
            }

            if (offers == null || offers.Count == 0)
            {
                return Array.Empty<OpenCandidate>();
            }

            var rows = new List<OpenCandidate>();
            foreach (var offer in offers)
            {
                if (offer == null || offer.BusinessType.Length == 0)
                {
                    continue;
                }

                var family = StoreFamily.For(offer.BusinessType) ?? "";
                var owned = 0;
                if (ownedByFamily != null && family.Length > 0)
                {
                    ownedByFamily.TryGetValue(family, out owned);
                }

                var signs = Modes.SignsContract(offer.BusinessType);
                rows.Add(
                    new OpenCandidate(
                        offer.BusinessType,
                        signs ? "goods" : "service",
                        offer.DailyProfit,
                        wholesalerSells: signs,
                        family,
                        owned,
                        familyHasWarehouse: false));
            }

            return rows;
        }

        private static bool UnitRoiAllows(
            IReadOnlyList<StoreHealth>? ownedHealth,
            IReadOnlyList<UnitRoiStore>? roiStores,
            bool hard)
        {
            if ((ownedHealth == null || ownedHealth.Count == 0)
                && (roiStores == null || roiStores.Count == 0))
            {
                return true;
            }

            var pick = roiStores != null && roiStores.Count > 0
                ? UnitRoi.ForStores(roiStores, hard)
                : UnitRoi.ForHealth(ownedHealth, hard);
            return pick.Unlock;
        }

        private static bool Eligible(
            int stage,
            OpenCandidate? candidate,
            bool busy,
            bool factoryPipeline,
            bool officeLeap)
        {
            if (candidate == null
                || candidate.Type.Length == 0
                || candidate.Kind.Length == 0
                || candidate.DailyProfit < 0m
                || !SkuScope.IsBusinessAllowed(candidate.Type, factoryPipeline))
            {
                return false;
            }

            if (stage <= Stage.Starter)
            {
                if (officeLeap && OfficeLeap.IsLawFirm(candidate.Type))
                {
                    return true;
                }

                if (!StageOneType(candidate.Type))
                {
                    return false;
                }

                return !Modes.SignsContract(candidate.Type) || candidate.WholesalerSells;
            }

            if (busy)
            {
                return candidate.Kind == "service" || candidate.Kind == "office";
            }

            if (stage >= Stage.Warehouse
                && candidate.Kind == "goods"
                && candidate.OwnedOfFamily >= 1
                && !candidate.FamilyHasWarehouse)
            {
                return false;
            }

            return true;
        }

        public static string RecordDecided(
            string localAppData,
            int day,
            string? type,
            string? where,
            string? why)
        {
            if (string.IsNullOrWhiteSpace(localAppData) || string.IsNullOrWhiteSpace(where))
            {
                return "";
            }

            var line = "open.decided version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " type=" + (type ?? "")
                + " where=" + where.Replace(" ", "_")
                + " why=" + (string.IsNullOrWhiteSpace(why) ? "stage1_gym" : why.Replace(" ", "_"));
            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        CeoLedger.Ingest(line);
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
