using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public readonly struct HourVisit
    {
        public HourVisit(int hour, int customers)
        {
            Hour = hour;
            Customers = customers;
        }

        public int Hour { get; }

        public int Customers { get; }
    }

    public sealed class MarketingPeakRead
    {
        public MarketingPeakRead(int peak, int peakHour, string peakSrc, int spawnPeak, bool hasCompletedHistory)
        {
            Peak = peak;
            PeakHour = peakHour;
            PeakSrc = peakSrc ?? "";
            SpawnPeak = spawnPeak;
            HasCompletedHistory = hasCompletedHistory;
        }

        public int Peak { get; }

        public int PeakHour { get; }

        public string PeakSrc { get; }

        public int SpawnPeak { get; }

        public bool HasCompletedHistory { get; }
    }

    // 10.6a.4i. Yesterday completed visits live on OrderHistoryEntry.hourReports
    // (BusinessHelper.CreateDailyOrderHistory). Closed hours are omitted.
    // Spawn demand is legal only when that completed day is missing.
    public static class MarketingPeak
    {
        public const string Actual = "actual_hourReports";

        public const string SpawnFallback = "spawn_fallback";

        public static MarketingPeakRead Read(
            bool hasCompletedDay,
            IReadOnlyList<HourVisit>? hourReports,
            int spawnPeak)
        {
            if (spawnPeak < 0)
            {
                spawnPeak = 0;
            }

            if (!hasCompletedDay)
            {
                return new MarketingPeakRead(spawnPeak, 0, SpawnFallback, spawnPeak, false);
            }

            var peak = 0;
            var peakHour = 0;
            if (hourReports != null)
            {
                foreach (var hour in hourReports)
                {
                    if (hour.Customers > peak)
                    {
                        peak = hour.Customers;
                        peakHour = hour.Hour;
                    }
                }
            }

            return new MarketingPeakRead(peak, peakHour, Actual, spawnPeak, true);
        }

        public static int Floor90(int usableCap)
        {
            if (usableCap <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling(usableCap * Marketing.PeakHeadroom);
        }
    }
}
