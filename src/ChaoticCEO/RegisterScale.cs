using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-rb.2 / 14.9.7. Stage 2+ adds one register and a second cashier
    // when peak customers reach 85% of register throughput and the building
    // still has customer room. Stage 1 does not add it.
    public static class RegisterScale
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Added =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Seeded =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public const decimal Busy = 0.85m;

        public const int SmallCap = 20;

        public const int LargeCap = 30;

        public const string RegisterItem = "ba:itemname_cashregister";

        public const string PlaceCall = "BuildingRegistration.AddItemInstanceToBuilding";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string AssignCall = "Controllers.CashRegisterController.AssignEmployee";

        public static int CapEach(string? itemName)
        {
            var name = itemName ?? "";
            if (name.IndexOf("checkoutcounter", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LargeCap;
            }

            if (name.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return SmallCap;
            }

            return 0;
        }

        public static int Throughput(int registerCount, int capEach)
        {
            if (registerCount <= 0 || capEach <= 0)
            {
                return 0;
            }

            return registerCount * capEach;
        }

        public static int BusyLine(int throughput)
        {
            if (throughput <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling((double)(Busy * throughput));
        }

        public static bool PeakHits(int peakHourly, int throughput)
        {
            return throughput > 0 && peakHourly >= Busy * throughput;
        }

        public static bool HasRoom(int buildingCapacity, int throughput)
        {
            return buildingCapacity > throughput;
        }

        public static bool ShouldAdd(int stage, int peakHourly, int throughput, int buildingCapacity)
        {
            return stage >= Stage.Scale
                && PeakHits(peakHourly, throughput)
                && HasRoom(buildingCapacity, throughput);
        }

        // Doctrine 02 names registers #2 and #3.
        public const int MaxStaffed = 3;

        // 10.6a.4j. Doctrine 02: staff #2/#3 only when yesterday customers(h)
        // > 0.85 x Register1Cap. #3 uses the same share of two registers.
        public static int StaffedRegisters(int customers, int register1Cap, int placed, int buildingCap)
        {
            if (placed <= 0)
            {
                return 0;
            }

            var limit = Math.Min(placed, MaxStaffed);
            var count = 1;
            while (count < limit
                && register1Cap > 0
                && customers > Busy * Throughput(count, register1Cap)
                && (buildingCap <= 0 || HasRoom(buildingCap, Throughput(count, register1Cap))))
            {
                count++;
            }

            return count;
        }

        public static int CashierKeep(int registerCount, bool shouldAdd, int peakHourly)
        {
            if (shouldAdd)
            {
                return 2;
            }

            if (registerCount >= 2 && PeakHits(peakHourly, SmallCap))
            {
                return 2;
            }

            return 1;
        }

        public static string Winner(
            int stage,
            int peakHourly,
            int throughput,
            int buildingCapacity,
            bool priceSqueeze)
        {
            if (ShouldAdd(stage, peakHourly, throughput, buildingCapacity))
            {
                return "register";
            }

            return priceSqueeze ? "price" : "hold";
        }

        public static string AddLine(
            int day,
            string street,
            int number,
            int peak,
            int throughput,
            int registers,
            int cashiers)
        {
            return "register.added version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " peak=" + peak.ToString(CultureInfo.InvariantCulture)
                + " throughput=" + throughput.ToString(CultureInfo.InvariantCulture)
                + " registers=" + registers.ToString(CultureInfo.InvariantCulture)
                + " cashiers=" + cashiers.ToString(CultureInfo.InvariantCulture)
                + " call=" + PlaceCall;
        }

        public static string RecordAdd(
            string localAppData,
            int day,
            string street,
            int number,
            int peak,
            int throughput,
            int registers,
            int cashiers)
        {
            var line = AddLine(day, street, number, peak, throughput, registers, cashiers);
            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var key = path + "\n" + (street ?? "") + "\n" + number.ToString(CultureInfo.InvariantCulture);
            lock (Gate)
            {
                if (Added.TryGetValue(key, out var cached))
                {
                    return cached;
                }

                SeedAdded(path);
                if (Added.TryGetValue(key, out cached))
                {
                    return cached;
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            lock (Gate)
            {
                Added[key] = line;
            }

            return line;
        }

        public static void Reset()
        {
            lock (Gate)
            {
                Added.Clear();
                Seeded.Clear();
            }
        }

        private static void SeedAdded(string path)
        {
            if (!Seeded.Add(path) || !File.Exists(path))
            {
                return;
            }

            foreach (var prior in LoadLog.ReadAllLines(path))
            {
                if (!prior.StartsWith("register.added ", StringComparison.Ordinal))
                {
                    continue;
                }

                var street = Field(prior, "street");
                var number = Field(prior, "number");
                if (street.Length == 0 || number.Length == 0)
                {
                    continue;
                }

                var addedKey = path + "\n" + street + "\n" + number;
                if (!Added.ContainsKey(addedKey))
                {
                    Added[addedKey] = prior;
                }
            }
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var start = line.IndexOf(token, StringComparison.Ordinal);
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
