using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class PriceMemo
    {
        private decimal _value;

        private bool _have;

        public int Loads { get; private set; }

        public decimal Read(System.Func<decimal> load)
        {
            if (_have && _value > 0m)
            {
                return _value;
            }

            Loads++;
            var live = load == null ? 0m : load();
            if (live > 0m)
            {
                _value = live;
                _have = true;
            }

            return live;
        }

        public void Reset()
        {
            _value = 0m;
            _have = false;
            Loads = 0;
        }
    }

    public sealed class IntMemo
    {
        private readonly Dictionary<string, int> _keys =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, int> _values =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public int Loads { get; private set; }

        public int Read(string? key, int itemCount, System.Func<int> load)
        {
            var id = key ?? "";
            if (_keys.TryGetValue(id, out var held) && held == itemCount
                && _values.TryGetValue(id, out var cached))
            {
                return cached;
            }

            Loads++;
            var live = load == null ? 0 : load();
            _keys[id] = itemCount;
            _values[id] = live;
            return live;
        }

        public void Reset()
        {
            _keys.Clear();
            _values.Clear();
            Loads = 0;
        }
    }

    public sealed class PriceMemoMap
    {
        private readonly Dictionary<string, PriceMemo> _memos =
            new Dictionary<string, PriceMemo>(StringComparer.OrdinalIgnoreCase);

        public decimal Read(string? type, Func<decimal> load)
        {
            var key = type ?? "";
            if (!_memos.TryGetValue(key, out var memo))
            {
                memo = new PriceMemo();
                _memos[key] = memo;
            }

            return memo.Read(load);
        }

        public void Reset()
        {
            foreach (var memo in _memos.Values)
            {
                memo.Reset();
            }

            _memos.Clear();
        }
    }

    // 10.5-rb.1. One 75-cap M1 clothing flagship per district after typed hubs.
    // Remote Competitive stamp, 12 backroom storage shelves, interior 100.
    public static class RetailFlagship
    {
        public const int Capacity = 75;

        public const string Size = "M1";

        public const string Type = BusinessTypes.ClothingStore;

        public const string Design = "Competitive";

        public const string Storage = "ba:itemname_storageshelf";

        public const int StorageFloorM1 = 12;

        public const int InteriorFloor = 100;

        public const string BuildingType = "ba:buildingtype_retail";

        public const string RentCall = "Helpers.BuildingHelper.RentBuilding";

        public const string LayoutCall = "InteriorInstallationFirmHelper.GetInteriorDesignLayout";

        public const string StampCall = "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet";

        public static bool Ready(bool hubTyped)
        {
            return hubTyped;
        }

        public static bool ShouldRent(bool hubTyped, bool headquartersDiploma, int flagshipCount)
        {
            return Ready(hubTyped) && headquartersDiploma && flagshipCount >= 0;
        }

        public static bool IsFlagshipLot(string? size, int capacity)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return code == Size && capacity >= Capacity;
        }

        public static int StorageFloor(string? size)
        {
            var code = (size ?? "").Trim().ToUpperInvariant();
            return code == Size ? StorageFloorM1 : 0;
        }

        public static bool Fitted(string? size, int storageCount, int interior)
        {
            var floor = StorageFloor(size);
            return floor > 0 && storageCount >= floor && interior >= InteriorFloor;
        }

        public static bool NeedsFinish(int interior)
        {
            return interior < InteriorFloor;
        }

        public static bool ShouldFit(bool owned, string? size, int storageCount, int interior)
        {
            return owned && StorageFloor(size) > 0 && !Fitted(size, storageCount, interior);
        }

        public static bool MayClear(int showcase, int totalBags, int interior)
        {
            // An operating fitted store keeps its stock. First stamp of an
            // unfinished lot may still Clear even if a few units are present.
            if (interior >= InteriorFloor && (showcase > 0 || totalBags > 0))
            {
                return false;
            }

            return true;
        }

        public static bool MayRestamp(
            bool owned,
            string? size,
            int storageCount,
            int interior,
            int showcase,
            int totalBags)
        {
            return ShouldFit(owned, size, storageCount, interior)
                && MayClear(showcase, totalBags, interior);
        }

        public static bool SkipStarterFitOut(string? type, string? size, int capacity)
        {
            return string.Equals(type, Type, StringComparison.OrdinalIgnoreCase)
                && IsFlagshipLot(size, capacity);
        }

        public static bool HoldClosed(string? type, string? size, int capacity, bool temporarilyClosed)
        {
            return temporarilyClosed && SkipStarterFitOut(type, size, capacity);
        }

        public static bool HoldClosed(string? type, bool temporarilyClosed)
        {
            return temporarilyClosed
                && string.Equals(type, Type, StringComparison.OrdinalIgnoreCase);
        }

        public static string PickDesign(IReadOnlyList<string>? names)
        {
            if (names == null || names.Count == 0)
            {
                return "";
            }

            foreach (var name in names)
            {
                if (string.Equals(name, Design, StringComparison.OrdinalIgnoreCase))
                {
                    return Design;
                }
            }

            return "";
        }

        public static int StorageCount(IEnumerable<string>? placed)
        {
            var count = 0;
            if (placed == null)
            {
                return count;
            }

            foreach (var item in placed)
            {
                if (item == Storage)
                {
                    count++;
                }
            }

            return count;
        }

        public static decimal Price(decimal layout, decimal sold)
        {
            var due = layout - sold;
            return due < 0m ? 0m : due;
        }

        public static bool Afford(decimal price, decimal cash, decimal reserve)
        {
            if (price <= 0m)
            {
                return true;
            }

            return cash - reserve >= price;
        }

        public static bool ShouldStamp(
            bool owned,
            string? size,
            int storageCount,
            int interior,
            decimal cash,
            decimal reserve,
            decimal layoutPrice,
            decimal sold,
            int showcase = 0,
            int totalBags = 0)
        {
            return MayRestamp(owned, size, storageCount, interior, showcase, totalBags)
                && Afford(Price(layoutPrice, sold), cash, reserve);
        }

        public static bool BlocksSkipTime()
        {
            return false;
        }

        public static bool UsesRetailShelfExpansion()
        {
            return false;
        }

        public static RetailPick Pick(
            IReadOnlyList<RetailLot>? lots,
            IReadOnlyList<OwnedLot>? owned,
            decimal cash,
            decimal reserve,
            decimal stampDue,
            decimal finishDue)
        {
            if (lots == null || lots.Count == 0)
            {
                return RetailPick.None("no-lot");
            }

            if (stampDue <= 0m)
            {
                return RetailPick.None("no-layout");
            }

            var fitDue = stampDue + (finishDue > 0m ? finishDue : 0m);

            var headroom = cash - reserve;
            RetailLot? best = null;
            var sawLot = false;
            var sawPeace = false;
            var sawDuplicate = false;
            var sawCashHold = false;
            foreach (var lot in lots)
            {
                if (lot == null || lot.Street.Length == 0 || lot.Number <= 0)
                {
                    continue;
                }

                if (!IsFlagshipLot(lot.Size, lot.Capacity))
                {
                    continue;
                }

                sawLot = true;
                if (!Where.DistrictAllowed(lot.Neighborhood, lot.TradingInDistrict))
                {
                    sawPeace = true;
                    continue;
                }

                if (HasTypeInDistrict(owned, lot.Neighborhood, Type))
                {
                    sawDuplicate = true;
                    continue;
                }

                if (lot.Cost + fitDue > headroom)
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
                return new RetailPick(best.Street, best.Number, best.Size, best.Neighborhood, true);
            }

            if (!sawLot)
            {
                return RetailPick.None("no-lot");
            }

            if (sawCashHold)
            {
                return RetailPick.None("cash");
            }

            if (sawDuplicate)
            {
                return RetailPick.None("duplicate");
            }

            return RetailPick.None(sawPeace ? "peace" : "no-lot");
        }

        public static string RentLine(
            int day,
            string street,
            int number,
            string size,
            string neighborhood,
            string type)
        {
            return "retail.rented version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " neighborhood=" + (neighborhood ?? "")
                + " type=" + (type ?? "")
                + " call=" + RentCall;
        }

        public static string FitLine(
            int day,
            string street,
            int number,
            string size,
            string design,
            int storage,
            int interior)
        {
            return "retail.fitted version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " size=" + (size ?? "")
                + " design=" + (design ?? "")
                + " storage=" + storage.ToString(CultureInfo.InvariantCulture)
                + " interior=" + interior.ToString(CultureInfo.InvariantCulture)
                + " call=" + StampCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "retail.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string RecordRent(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            string neighborhood,
            string type)
        {
            return Append(localAppData, RentLine(day, street, number, size, neighborhood, type));
        }

        public static string RecordFit(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            string design,
            int storage,
            int interior)
        {
            return Append(localAppData, FitLine(day, street, number, size, design, storage, interior));
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return Append(localAppData, MissLine(day, reason));
        }

        public static string MissEvidence(
            string? localAppData,
            int day,
            string reason,
            decimal need,
            decimal stamp,
            decimal avail)
        {
            return Append(localAppData, JewelryFlagship.MissLine(day, reason, need, stamp, avail));
        }

        private static bool HasTypeInDistrict(
            IReadOnlyList<OwnedLot>? owned,
            string neighborhood,
            string type)
        {
            if (owned == null)
            {
                return false;
            }

            foreach (var lot in owned)
            {
                if (lot == null)
                {
                    continue;
                }

                if (string.Equals(lot.Neighborhood, neighborhood, StringComparison.OrdinalIgnoreCase)
                    && lot.BusinessType == type)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Better(RetailLot candidate, RetailLot incumbent)
        {
            var candidateSafe = Where.IsSafeDistrict(candidate.Neighborhood);
            var incumbentSafe = Where.IsSafeDistrict(incumbent.Neighborhood);
            if (candidateSafe != incumbentSafe)
            {
                return candidateSafe;
            }

            if (candidate.Traffic != incumbent.Traffic)
            {
                return candidate.Traffic > incumbent.Traffic;
            }

            if (candidate.Cost != incumbent.Cost)
            {
                return candidate.Cost < incumbent.Cost;
            }

            var street = string.Compare(candidate.Street, incumbent.Street, StringComparison.OrdinalIgnoreCase);
            if (street != 0)
            {
                return street < 0;
            }

            return candidate.Number < incumbent.Number;
        }

        private static string Append(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            LoadLog.NoteOnce(path, line);
            return line;
        }
    }
}
