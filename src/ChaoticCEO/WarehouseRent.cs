using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class WarehouseLot
    {
        public WarehouseLot(
            string street,
            int number,
            string neighborhood,
            string size,
            int bays,
            decimal dailyRent,
            decimal cost,
            decimal traffic = 0m)
        {
            Street = street ?? "";
            Number = number;
            Neighborhood = neighborhood ?? "";
            Size = size ?? "";
            Bays = bays > 0 ? bays : 0;
            DailyRent = dailyRent;
            Cost = cost;
            Traffic = traffic;
        }

        public string Street { get; }

        public int Number { get; }

        public string Neighborhood { get; }

        public string Size { get; }

        public int Bays { get; }

        public decimal DailyRent { get; }

        public decimal Cost { get; }

        public decimal Traffic { get; }
    }

    public sealed class WarehouseRentPick
    {
        public WarehouseRentPick(
            string street,
            int number,
            string size,
            int bays,
            bool chosen,
            string reason = "")
        {
            Street = street ?? "";
            Number = number;
            Size = size ?? "";
            Bays = bays;
            Chosen = chosen;
            Reason = reason ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public string Size { get; }

        public int Bays { get; }

        public bool Chosen { get; }

        public string Reason { get; }

        public static WarehouseRentPick None(string reason = "")
        {
            return new WarehouseRentPick("", 0, "", 0, false, reason);
        }
    }

    // 10.5e.2. First warehouse rent when the non-gym retail path starts.
    // Live first rent does not call Warehouses.Decide (legacy StageSim family-home).
    public static class WarehouseRent
    {
        public const string RentCall = "Helpers.BuildingHelper.RentBuilding";

        public const int TwoBayFloor = 2;

        public static string SizeCode(string? buildingSize, int buildingVersion)
        {
            var raw = (buildingSize ?? "").Trim();
            var letter = "";
            var cut = raw.LastIndexOf('_');
            if (cut >= 0 && cut < raw.Length - 1)
            {
                letter = raw.Substring(cut + 1);
            }
            else if (raw.Length > 0)
            {
                letter = raw;
            }

            if (letter.Length == 0)
            {
                return "";
            }

            var version = buildingVersion > 0 ? buildingVersion : 1;
            return letter.Substring(0, 1).ToUpperInvariant()
                + version.ToString(CultureInfo.InvariantCulture);
        }

        public static int FallbackBays(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (code.StartsWith("H", StringComparison.Ordinal))
            {
                return 1;
            }

            if (code.StartsWith("I", StringComparison.Ordinal)
                || code.StartsWith("P", StringComparison.Ordinal)
                || code.StartsWith("Q", StringComparison.Ordinal))
            {
                return 2;
            }

            return 0;
        }

        public static bool IsHardReject(string? size, int bays)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (bays < TwoBayFloor)
            {
                return true;
            }

            return code.StartsWith("H", StringComparison.Ordinal);
        }

        public static bool RetailPathStarted(
            int gymCount,
            bool hqFitted,
            bool officeDiploma,
            bool lawFirmOwned,
            bool lawFirmReady)
        {
            return gymCount >= Where.Stage1GymCap
                && hqFitted
                && officeDiploma
                && lawFirmOwned
                && lawFirmReady;
        }

        public static bool ShouldRent(
            int gymCount,
            bool hqFitted,
            bool officeDiploma,
            bool lawFirmOwned,
            bool lawFirmReady,
            bool warehouseOwned)
        {
            return RetailPathStarted(gymCount, hqFitted, officeDiploma, lawFirmOwned, lawFirmReady)
                && !warehouseOwned;
        }

        // cp_03 must mint on a pre-warehouse office. Daytime rent waits until that save exists.
        public static bool AfterOfficeCheckpoint(bool cp03Saved)
        {
            return cp03Saved;
        }

        // After the first warehouse is owned, skip the Law Firm health scan.
        public static bool NeedHealthScan(bool warehouseOwned)
        {
            return !warehouseOwned;
        }

        // GameManager.ChangeMoney writes UIs.topBar.AddMoneyTransaction. Hold until that bar exists.
        public static bool Ready(bool cityReady, bool topBarReady)
        {
            return cityReady && topBarReady;
        }

        public static bool DaytimeDue(int day, int lastDay, bool ready)
        {
            return day > 0 && lastDay != day && ready;
        }

        public static WarehouseRentPick Pick(
            IReadOnlyList<WarehouseLot>? lots,
            decimal cash,
            decimal reserve)
        {
            if (lots == null || lots.Count == 0)
            {
                return WarehouseRentPick.None("no-lot");
            }

            var headroom = cash - reserve;
            WarehouseLot? best = null;
            var sawLot = false;
            var sawReject = false;
            var sawCashHold = false;
            foreach (var lot in lots)
            {
                if (lot == null || lot.Street.Length == 0 || lot.Number <= 0)
                {
                    continue;
                }

                sawLot = true;
                if (IsHardReject(lot.Size, lot.Bays))
                {
                    sawReject = true;
                    continue;
                }

                if (lot.Cost > headroom)
                {
                    sawCashHold = true;
                    continue;
                }

                if (best == null || Better(lot, best))
                {
                    best = lot;
                }
            }

            if (best != null)
            {
                return new WarehouseRentPick(best.Street, best.Number, best.Size, best.Bays, true);
            }

            if (!sawLot)
            {
                return WarehouseRentPick.None("no-lot");
            }

            if (sawCashHold)
            {
                return WarehouseRentPick.None("cash");
            }

            return WarehouseRentPick.None(sawReject ? "h-series" : "no-lot");
        }

        public static string Line(int day, string street, int number, string size, int bays)
        {
            return "warehouse.rented version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " bays=" + bays.ToString(CultureInfo.InvariantCulture)
                + " call=" + RentCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "warehouse.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(string? localAppData, int day, string street, int number, string size, int bays)
        {
            return Append(localAppData, Line(day, street, number, size, bays));
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return Append(localAppData, MissLine(day, reason));
        }

        private static bool Better(WarehouseLot candidate, WarehouseLot best)
        {
            var candidateRank = SizeRank(candidate.Size);
            var bestRank = SizeRank(best.Size);
            if (candidateRank != bestRank)
            {
                return candidateRank < bestRank;
            }

            var candidateDistrict = PreferredDistrict(candidate.Neighborhood) ? 0 : 1;
            var bestDistrict = PreferredDistrict(best.Neighborhood) ? 0 : 1;
            if (candidateDistrict != bestDistrict)
            {
                return candidateDistrict < bestDistrict;
            }

            if (candidate.DailyRent != best.DailyRent)
            {
                return candidate.DailyRent < best.DailyRent;
            }

            var street = string.Compare(candidate.Street, best.Street, StringComparison.Ordinal);
            if (street != 0)
            {
                return street < 0;
            }

            return candidate.Number < best.Number;
        }

        private static int SizeRank(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            if (code == "I1")
            {
                return 0;
            }

            if (code == "I3")
            {
                return 1;
            }

            return 2;
        }

        private static bool PreferredDistrict(string? neighborhood)
        {
            var key = (neighborhood ?? "").Trim().ToLowerInvariant();
            return key == "ba:neighborhood_garmentdistrict"
                || key == "garment district"
                || key == "ba:neighborhood_murrayhill"
                || key == "murray hill"
                || key == "ba:neighborhood_industrycity"
                || key == "industry city";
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
