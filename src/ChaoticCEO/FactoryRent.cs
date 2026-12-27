using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class FactoryRentPick
    {
        public FactoryRentPick(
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

        public static FactoryRentPick None(string reason = "")
        {
            return new FactoryRentPick("", 0, "", 0, false, reason);
        }
    }

    // 10.6a.2. After the Phase D gate, take Product Manufacturing, then rent
    // an I1–I3 or P1–Q3 warehouse lot and register it as Factory.
    // Jewelry stamp stays 10.6a.3. Live rent reuses Helpers.BuildingHelper.RentBuilding.
    public static class FactoryRent
    {
        public const string RentCall = "Helpers.BuildingHelper.RentBuilding";

        public const string BusinessType = BusinessTypes.Factory;

        public const int TwoBayFloor = 2;

        public static bool PhaseDReady(
            bool warehouseReady,
            bool importerBound,
            bool retailFlagshipReady)
        {
            return warehouseReady && importerBound && retailFlagshipReady;
        }

        public static bool AfterRetailCheckpoint(bool cp04Saved)
        {
            return cp04Saved;
        }

        public static bool NeedsDiploma(bool phaseDReady, bool diplomaDone)
        {
            return phaseDReady && !diplomaDone;
        }

        public static bool ShouldRent(bool phaseDReady, bool diplomaDone, bool factoryOwned)
        {
            return phaseDReady && diplomaDone && !factoryOwned;
        }

        public static bool Ready(bool cityReady, bool topBarReady)
        {
            return cityReady && topBarReady;
        }

        public static bool DaytimeDue(int day, int lastDay, bool ready)
        {
            return day > 0 && lastDay != day && ready;
        }

        public static bool IsAllowedSize(string? size, int bays)
        {
            if (bays < TwoBayFloor)
            {
                return false;
            }

            var code = (size ?? "").Trim().ToUpperInvariant();
            return code.StartsWith("I", StringComparison.Ordinal)
                || code.StartsWith("P", StringComparison.Ordinal)
                || code.StartsWith("Q", StringComparison.Ordinal);
        }

        public static bool IsHardReject(string? size, int bays)
        {
            return !IsAllowedSize(size, bays);
        }

        public static FactoryRentPick Pick(
            IReadOnlyList<WarehouseLot>? lots,
            decimal cash,
            decimal reserve)
        {
            if (lots == null || lots.Count == 0)
            {
                return FactoryRentPick.None("no-lot");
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
                return new FactoryRentPick(best.Street, best.Number, best.Size, best.Bays, true);
            }

            if (!sawLot)
            {
                return FactoryRentPick.None("no-lot");
            }

            if (sawCashHold)
            {
                return FactoryRentPick.None("cash");
            }

            return FactoryRentPick.None(sawReject ? "h-series" : "no-lot");
        }

        public static string Line(int day, string street, int number, string size, int bays)
        {
            return "factory.rented version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " bays=" + bays.ToString(CultureInfo.InvariantCulture)
                + " type=" + BusinessType
                + " call=" + RentCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "factory.missed version=" + LoadLog.Version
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

            if (code == "I2")
            {
                return 2;
            }

            if (code.StartsWith("P", StringComparison.Ordinal))
            {
                return 3;
            }

            if (code.StartsWith("Q", StringComparison.Ordinal))
            {
                return 4;
            }

            return 5;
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
