using System.Collections.Generic;

namespace ChaoticCEO
{
    /// <summary>
    /// One morning after the remote shelf, then the first inside tick.
    /// Does not keep the player home for twenty days.
    /// </summary>
    public static class StoreWalkBridge
    {
        private static string _shelf = "";

        private static string _key = "";

        private static int _staffBefore;

        private static int _insideTick;

        private static bool _readyLogged;

        private static bool _checked;

        public static void Reset()
        {
            _shelf = "";
            _key = "";
            _staffBefore = 0;
            _insideTick = 0;
            _readyLogged = false;
            _checked = false;
        }

        public static void NoteShelf(string? line)
        {
            if (StoreWalk.Notes(line))
            {
                _shelf = line ?? "";
            }
        }

        public static void Live(string? localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || _shelf.Length == 0)
            {
                return;
            }

            var stores = OpenStores();
            if (stores.Count != 1)
            {
                return;
            }

            var building = stores[0];
            var key = (building.StreetName ?? "") + ":" + building.StreetNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (key != _key)
            {
                _key = key;
                _staffBefore = 0;
                _insideTick = 0;
                _readyLogged = false;
                _checked = false;
            }

            if (!_readyLogged)
            {
                var morning = StoreWalk.Morning(_shelf, stores.Count, mornings: 1);
                if (!morning.Ready || morning.Line.IndexOf("street=" + (building.StreetName ?? ""), System.StringComparison.Ordinal) < 0)
                {
                    return;
                }

                StoreWalk.Append(localAppData, morning.Line);
                _readyLogged = true;
            }

            if (_checked)
            {
                return;
            }

            if (!Inside(building))
            {
                _staffBefore = Assigned(building);
                _insideTick = 0;
                return;
            }

            _insideTick++;
            if (_insideTick != 1)
            {
                return;
            }

            var before = _staffBefore > 0 ? _staffBefore : Assigned(building);
            var after = CashierBridge.StationBody(building) + StoreOpsBridge.StationBody(building);
            var morningReady = StoreWalk.Morning(_shelf, 1, 1);
            var spot = StoreWalk.Spot(
                morningReady,
                frame: 1,
                before,
                after,
                StorageShelfBridge.AislesClear(building));
            StoreWalk.Append(localAppData, spot.Line);
            _checked = true;
        }

        private static int Assigned(BuildingRegistration building)
        {
            return building.aiEmployees == null ? 0 : building.aiEmployees.Count;
        }

        private static bool Inside(BuildingRegistration building)
        {
            return StarterBridge.Inside(new BuildingRent(building.StreetName ?? "", building.StreetNumber, true, ""));
        }

        private static List<BuildingRegistration> OpenStores()
        {
            var stores = new List<BuildingRegistration>();
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return stores;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && !string.IsNullOrEmpty(registration.BusinessName))
                {
                    stores.Add(registration);
                }
            }

            return stores;
        }
    }
}
