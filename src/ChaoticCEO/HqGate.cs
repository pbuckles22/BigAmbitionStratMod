using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public enum HqAction
    {
        None = 0,
        TakeCourse = 1,
        RentHq = 2,
        FitOutHq = 3
    }

    /// <summary>
    /// Pure Stage 1 -> Stage 2 promotion gate and HQ rent/fit-out decision (Story 10.5a).
    /// Unity-free so Tier 1 headless tests can lock every branch without the game runtime.
    /// </summary>
    public static class HqGate
    {
        /// <summary>
        /// The HQ path may run when autopilot is on, or when only a stuck-store pause is active.
        /// A user pause or dry run stops it.
        /// </summary>
        public static bool MayAdvance(bool autopilotEnabled, bool stallPaused, bool dryRun)
        {
            return !dryRun && (autopilotEnabled || stallPaused);
        }

        public const decimal DefaultHqSetupBudget = 15000m;

        public const decimal DefaultHqCourseCost = 500m;

        public static bool StageTwoReady(
            IReadOnlyList<StoreHealth>? ownedHealth,
            bool basicHrDone,
            decimal cash,
            decimal reserve,
            decimal hqCourseCost = DefaultHqCourseCost,
            decimal hqSetupBudget = DefaultHqSetupBudget)
        {
            if (!basicHrDone)
            {
                return false;
            }

            if (ownedHealth == null || ownedHealth.Count == 0)
            {
                return false;
            }

            var ready = 0;
            foreach (var store in ownedHealth)
            {
                if (store != null && store.Ready)
                {
                    ready++;
                }
            }

            if (ready < 2)
            {
                return false;
            }

            var needed = Math.Max(0m, hqCourseCost) + Math.Max(0m, hqSetupBudget);
            return cash - reserve >= needed;
        }

        public static HqAction NextAction(
            bool stageTwoReady,
            bool hasHeadquarters,
            bool hqCourseDone,
            bool hqFitted)
        {
            if (!stageTwoReady)
            {
                return HqAction.None;
            }

            if (!hasHeadquarters)
            {
                return hqCourseDone ? HqAction.RentHq : HqAction.TakeCourse;
            }

            return hqFitted ? HqAction.None : HqAction.FitOutHq;
        }

        /// <summary>
        /// Blueprint finish, same as the store path after InsertLayoutSet:
        /// layout furniture is in the building. A stray item in the rented shell is not finished.
        /// </summary>
        public static bool BlueprintFitted(bool layoutFurniture)
        {
            return layoutFurniture;
        }

        public static SitePick PickOfficeLot(
            IReadOnlyList<SiteCandidate>? sites,
            decimal cash,
            decimal reserve)
        {
            if (sites == null || sites.Count == 0)
            {
                return SitePick.None();
            }

            var headroom = cash - reserve;
            SiteCandidate? best = null;
            foreach (var site in sites)
            {
                if (site == null || site.Street.Length == 0 || site.DailyRent < 0m)
                {
                    continue;
                }

                if (site.Cost > headroom)
                {
                    continue;
                }

                if (best == null
                    || site.DailyRent < best.DailyRent
                    || (site.DailyRent == best.DailyRent
                        && (string.Compare(site.Street, best.Street, StringComparison.Ordinal) < 0
                            || (site.Street == best.Street && site.Number < best.Number))))
                {
                    best = site;
                }
            }

            return best == null ? SitePick.None() : new SitePick(best.Street, best.Number, true);
        }

        public static string Line(string eventName, int day, string street, int number)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return "";
            }

            return eventName
                + " version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture);
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            var line = "hq.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
            return Append(localAppData, line);
        }

        public static string Record(string? localAppData, string eventName, int day, string street, int number)
        {
            return Append(localAppData, Line(eventName, day, street, number));
        }

        private static string Append(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }
    }
}
