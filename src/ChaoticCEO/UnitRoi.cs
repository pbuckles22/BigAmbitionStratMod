using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-cash.8. Store N+1 waits on proven unit ROI.
    // Doctrine: strategy/01_cash_first_and_finance.md. A billboard is not a gate.
    public sealed class UnitRoiPick
    {
        public UnitRoiPick(bool unlock, string reason, string place = "")
        {
            Unlock = unlock;
            Reason = reason ?? "";
            Place = place ?? "";
        }

        public bool Unlock { get; }

        public string Reason { get; }

        public string Place { get; }

        public static UnitRoiPick Proven(string place = "")
        {
            return new UnitRoiPick(true, UnitRoi.ReasonRoi, place);
        }
    }

    public sealed class UnitRoiStore
    {
        public UnitRoiStore(
            StoreHealth? health,
            int weeklyHours,
            decimal cover,
            decimal market,
            bool checkPrice = true)
        {
            Health = health;
            WeeklyHours = weeklyHours;
            Cover = cover;
            Market = market;
            CheckPrice = checkPrice;
        }

        public StoreHealth? Health { get; }

        public int WeeklyHours { get; }

        public decimal Cover { get; }

        public decimal Market { get; }

        public bool CheckPrice { get; }
    }

    public readonly struct ShiftHours
    {
        public ShiftHours(string employee, int hours)
        {
            Employee = employee ?? "";
            Hours = hours;
        }

        public string Employee { get; }

        public int Hours { get; }
    }

    public static class UnitRoi
    {
        public const int ProofDays = 2;

        public const int HardProofDays = 3;

        public const string ReasonRoi = "roi";

        public const string ReasonDays = "days";

        public const string ReasonHours = "hours";

        public const string ReasonPrice = "price";

        private static string _lastKey = "";

        public static int BusiestWeek(IReadOnlyList<ShiftHours>? spans)
        {
            if (spans == null || spans.Count == 0)
            {
                return 0;
            }

            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var span in spans)
            {
                if (span.Employee.Length == 0 || span.Hours <= 0)
                {
                    continue;
                }

                totals.TryGetValue(span.Employee, out var soFar);
                totals[span.Employee] = soFar + span.Hours;
            }

            var busiest = 0;
            foreach (var pair in totals)
            {
                if (pair.Value > busiest)
                {
                    busiest = pair.Value;
                }
            }

            return busiest;
        }

        public static UnitRoiPick Decide(
            bool open,
            bool stocked,
            bool staffed,
            bool selling,
            int weeklyHours,
            decimal cover,
            decimal market,
            IReadOnlyList<decimal>? openDayProfits,
            bool hard,
            bool checkPrice = true)
        {
            // G1 then G2 then G3 then G4. Hours, then the live price, then the profitable days.
            if (!open)
            {
                return Hold("g1");
            }

            if (!stocked)
            {
                return Hold("g2");
            }

            if (!staffed)
            {
                return Hold("g3");
            }

            if (!selling)
            {
                return Hold("g4");
            }

            if (weeklyHours < 0 || weeklyHours > SchedulePolicy.FtHireMax)
            {
                return Hold(ReasonHours);
            }

            if (checkPrice && !NearMarket(cover, market))
            {
                return Hold(ReasonPrice);
            }

            var need = hard ? HardProofDays : ProofDays;
            if (!Consecutive(openDayProfits, need))
            {
                return Hold(ReasonDays);
            }

            return UnitRoiPick.Proven();
        }

        public static UnitRoiPick ForStores(IReadOnlyList<UnitRoiStore>? stores, bool hard)
        {
            if (stores == null || stores.Count == 0)
            {
                return UnitRoiPick.Proven();
            }

            UnitRoiPick? last = null;
            foreach (var store in stores)
            {
                if (store?.Health == null)
                {
                    return Hold("g1");
                }

                var pick = Decide(
                    store.Health.Open,
                    store.Health.Stocked,
                    store.Health.Staffed,
                    store.Health.Selling,
                    store.WeeklyHours,
                    store.Cover,
                    store.Market,
                    store.Health.RecentOpenDayProfits,
                    hard,
                    store.CheckPrice);
                var placed = new UnitRoiPick(pick.Unlock, pick.Reason, store.Health.Place);
                if (!placed.Unlock)
                {
                    return placed;
                }

                last = placed;
            }

            return last ?? Hold("g1");
        }

        public static UnitRoiPick ForHealth(IReadOnlyList<StoreHealth>? owned, bool hard)
        {
            if (owned == null || owned.Count == 0)
            {
                return UnitRoiPick.Proven();
            }

            var stores = new List<UnitRoiStore>(owned.Count);
            foreach (var row in owned)
            {
                stores.Add(new UnitRoiStore(row, SchedulePolicy.FtHireMax, 0m, 0m, checkPrice: false));
            }

            return ForStores(stores, hard);
        }

        public static bool NearMarket(decimal cover, decimal market)
        {
            if (market <= 0m || cover <= 0m)
            {
                return false;
            }

            var rounded = decimal.Round(cover, 2, MidpointRounding.AwayFromZero);
            if (rounded == GymCover.LaborEight)
            {
                return false;
            }

            var seed = decimal.Round(market * GymCover.SeedFactor, 2, MidpointRounding.AwayFromZero);
            return rounded >= seed;
        }

        public static bool Consecutive(IReadOnlyList<decimal>? profits, int need)
        {
            if (profits == null || need <= 0)
            {
                return false;
            }

            var streak = 0;
            for (var index = profits.Count - 1; index >= 0; index--)
            {
                if (profits[index] <= 0m)
                {
                    break;
                }

                streak++;
                if (streak >= need)
                {
                    return true;
                }
            }

            return false;
        }

        public static string Record(string localAppData, UnitRoiPick? pick, int day, string? street, int number)
        {
            if (pick == null
                || string.IsNullOrWhiteSpace(localAppData)
                || string.IsNullOrWhiteSpace(street)
                || number <= 0
                || pick.Reason.Length == 0)
            {
                return "";
            }

            var line = (pick.Unlock ? "roi.unlocked version=" : "roi.held version=")
                + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture);
            if (!pick.Unlock)
            {
                line += " reason=" + pick.Reason;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var key = path + "\n" + line;
            if (_lastKey == key)
            {
                return line;
            }

            _lastKey = key;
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

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static UnitRoiPick Hold(string reason)
        {
            return new UnitRoiPick(false, reason);
        }
    }
}
