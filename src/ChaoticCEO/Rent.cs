using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class RentLot
    {
        public RentLot(string street, int number, decimal dailyRent, bool available = true)
        {
            Street = street ?? "";
            Number = number;
            DailyRent = dailyRent;
            Available = available;
        }

        public string Street { get; }

        public int Number { get; }

        public decimal DailyRent { get; }

        public bool Available { get; }
    }

    public sealed class BuildingRent
    {
        public BuildingRent(string street, int number, bool rented, string call)
        {
            Street = street ?? "";
            Number = number;
            Rented = rented;
            Call = call ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public bool Rented { get; }

        public string Call { get; }
    }

    public static class Rent
    {
        // Mirrors vanilla BizManPresentation.RentBuilding (DLC ownership + active Special Rival gates)
        // plus starter-layout compatibility when screening initial starter lots.
        public static bool IsLotRentable(
            bool availableForRent,
            bool rentedByPlayer,
            bool dlcOwned,
            bool buildingOwnedByPlayer,
            bool rivalsFeatureEnabled,
            bool ownerIsActiveSpecialRival,
            bool hasStarterOffer = true)
        {
            if (!availableForRent || rentedByPlayer)
            {
                return false;
            }

            if (!dlcOwned)
            {
                return false;
            }

            if (rivalsFeatureEnabled && !buildingOwnedByPlayer && ownerIsActiveSpecialRival)
            {
                return false;
            }

            if (!hasStarterOffer)
            {
                return false;
            }

            return true;
        }

        // Mirrors vanilla BizManPresentation.RentBuilding affordability gate (deposit + layout + day-1 rent).
        public static bool CanAfford(decimal cash, decimal deposit, decimal defaultLayoutPrice, decimal dailyMarketRent)
        {
            if (dailyMarketRent <= 0m)
            {
                return false;
            }

            return cash >= Where.UpfrontRentCost(deposit, defaultLayoutPrice, dailyMarketRent);
        }

        public static BuildingRent Choose(
            IReadOnlyList<RentLot>? lots,
            decimal cash,
            bool anyRented,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("rent");
            if (anyRented || lots == null || call.Length == 0)
            {
                return None();
            }

            RentLot? winner = null;
            foreach (var lot in lots)
            {
                if (lot == null
                    || !lot.Available
                    || lot.Street.Length == 0
                    || lot.Number <= 0
                    || lot.DailyRent <= 0m
                    || lot.DailyRent > cash)
                {
                    continue;
                }

                if (winner == null || lot.DailyRent <= winner.DailyRent)
                {
                    winner = lot;
                }
            }

            if (winner == null)
            {
                return None();
            }

            return new BuildingRent(winner.Street, winner.Number, true, call);
        }

        public static string Record(string localAppData, BuildingRent? rent, int day)
        {
            if (rent == null || !rent.Rented)
            {
                return "";
            }

            var line = "building.rented version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " call=" + rent.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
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

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }

        public static string Miss(string localAppData, BuildingRent rent, int day)
        {
            var line = "building.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " call=" + rent.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }

        public static LotScreen ScreenLot(
            bool availableForRent,
            bool rentedByPlayer,
            string? lotBuildingType,
            string? wantedBuildingType,
            bool dlcOwned,
            bool buildingOwnedByPlayer,
            bool rivalsFeatureEnabled,
            bool ownerIsActiveSpecialRival,
            Func<bool>? starterOffer,
            bool requireStarterOffer = true)
        {
            var rentable = StoreLot.IsRentable(
                availableForRent,
                rentedByPlayer,
                lotBuildingType,
                wantedBuildingType);
            if (!rentable)
            {
                return new LotScreen(false, false, false);
            }

            // Headquarters is an office lease. Starter.Catalog has no office layout,
            // so the gym offer gate must not reject it. CityMapFilters still requires
            // the suitable building type via StoreLot.IsRentable above.
            if (!requireStarterOffer)
            {
                var office = IsLotRentable(
                    availableForRent,
                    rentedByPlayer,
                    dlcOwned,
                    buildingOwnedByPlayer,
                    rivalsFeatureEnabled,
                    ownerIsActiveSpecialRival,
                    hasStarterOffer: true);
                return new LotScreen(true, false, office);
            }

            var hasOffer = starterOffer != null && starterOffer();
            var accepted = Where.OffersLayout(hasOffer)
                && IsLotRentable(
                    availableForRent,
                    rentedByPlayer,
                    dlcOwned,
                    buildingOwnedByPlayer,
                    rivalsFeatureEnabled,
                    ownerIsActiveSpecialRival,
                    hasStarterOffer: hasOffer);
            return new LotScreen(true, starterOffer != null, accepted);
        }

        private static BuildingRent None()
        {
            return new BuildingRent("", 0, false, "");
        }
    }

    public readonly struct LotScreen
    {
        public LotScreen(bool rentable, bool askedOffer, bool accepted)
        {
            Rentable = rentable;
            AskedOffer = askedOffer;
            Accepted = accepted;
        }

        public bool Rentable { get; }

        public bool AskedOffer { get; }

        public bool Accepted { get; }
    }

    public sealed class RentWatch
    {
        private object? _seen;

        public bool Due(object? save)
        {
            return save != null && !ReferenceEquals(_seen, save);
        }

        public void Mark(object? save)
        {
            _seen = save;
        }
    }
}
