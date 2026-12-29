using System.Collections.Generic;
using Helpers;

namespace ChaoticCEO
{
    public static class CapacityBridge
    {
        private static readonly HashSet<string> Matched =
            new HashSet<string>(System.StringComparer.Ordinal);
        private static readonly HashSet<string> Seeded =
            new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        public static bool Live(BuildingRegistration? registration, CapacityPick? pick)
        {
            if (registration == null || pick == null || !pick.Matched)
            {
                return false;
            }

            try
            {
                BusinessHelper.UpdateCustomerCapacity(registration);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CapacityBridge.Live.1", "");
                return false;
            }
        }

        public static void Reset()
        {
            Matched.Clear();
            Seeded.Clear();
        }

        public static void Remember(string localAppData, string street, int number)
        {
            if (string.IsNullOrEmpty(street) || number <= 0)
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData ?? "");
            Matched.Add(path + "\n" + street + "\n" + number.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        public static bool AlreadyMatched(string localAppData, string street, int number)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (street.Length == 0 || number <= 0)
            {
                return false;
            }

            var key = path + "\n" + street + "\n" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (Matched.Contains(key))
            {
                return true;
            }

            SeedMatched(path);
            return Matched.Contains(key);
        }

        private static void SeedMatched(string path)
        {
            if (!Seeded.Add(path) || !System.IO.File.Exists(path))
            {
                return;
            }

            foreach (var line in LoadLog.ReadAllLines(path))
            {
                if (!line.StartsWith("capacity.matched ", System.StringComparison.Ordinal))
                {
                    continue;
                }

                var street = Field(line, "street");
                var number = Field(line, "number");
                if (street.Length == 0 || number.Length == 0)
                {
                    continue;
                }

                Matched.Add(path + "\n" + street + "\n" + number);
            }
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var start = line.IndexOf(token, System.StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }

            start += token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }
    }
}
