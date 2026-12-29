using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // Nightly empire health. Continuous monitoring decides win or loss after the
    // warehouse path is live: empty slots, dry gym drinks, and a selling store
    // with no campaign and no named hold.
    public static class NightHealth
    {
        public const int HoldDays = 3;

        public static int OpenSlots(int slots, int filled, int pending)
        {
            var open = slots - filled - pending;
            return open < 0 ? 0 : open;
        }

        public static string Status(int emptySlots, int drinkDry, int salesZero, int marketingMiss)
        {
            if (emptySlots > 0 || drinkDry > 0 || salesZero > 0 || marketingMiss > 0)
            {
                return "fail";
            }

            return "pass";
        }

        public static string Reason(int emptySlots, int drinkDry, int salesZero, int marketingMiss)
        {
            if (emptySlots > 0)
            {
                return "empty_slots";
            }

            if (drinkDry > 0)
            {
                return "drink_dry";
            }

            if (salesZero > 0)
            {
                return "sales_zero";
            }

            if (marketingMiss > 0)
            {
                return "marketing_miss";
            }

            return "ok";
        }

        public static string Line(
            int day,
            int emptySlots,
            int drinkDry,
            int salesZero,
            int marketingMiss,
            int mktMissCap = 0)
        {
            var status = Status(emptySlots, drinkDry, salesZero, marketingMiss);
            return "health.check version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " emptySlots=" + emptySlots.ToString(CultureInfo.InvariantCulture)
                + " drinkDry=" + drinkDry.ToString(CultureInfo.InvariantCulture)
                + " salesZero=" + salesZero.ToString(CultureInfo.InvariantCulture)
                + " marketingMiss=" + marketingMiss.ToString(CultureInfo.InvariantCulture)
                + " mktMissFloor=" + marketingMiss.ToString(CultureInfo.InvariantCulture)
                + " mktMissCap=" + mktMissCap.ToString(CultureInfo.InvariantCulture)
                + " status=" + status
                + " reason=" + Reason(emptySlots, drinkDry, salesZero, marketingMiss);
        }

        public static string Record(
            string localAppData,
            int day,
            int emptySlots,
            int drinkDry,
            int salesZero,
            int marketingMiss,
            int mktMissCap = 0)
        {
            var line = Line(day, emptySlots, drinkDry, salesZero, marketingMiss, mktMissCap);
            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
            return line;
        }
    }
}
