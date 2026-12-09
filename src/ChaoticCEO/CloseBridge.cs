using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    // Game calls for the store-close press (Story 19.3.2). Moved out of ClosePress.cs so that file stays game-free.
    public static class CloseBridge
    {
        public static bool HasSave()
        {
            return SaveGameManager.Current != null;
        }

        public static void NoteMiss(string localAppData, StoreShutdown shut)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var line = "store.missed version=" + LoadLog.Version
                + " street=" + shut.Street
                + " number=" + shut.Number.ToString(CultureInfo.InvariantCulture);
            File.AppendAllText(path, line + Environment.NewLine);
        }

        public static bool Live(StoreShutdown? shut)
        {
            if (shut == null || !shut.Closed)
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current == null || current.BuildingRegistrations == null)
            {
                return false;
            }

            var matches = new List<BuildingRegistration>();
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || building.StreetName != shut.Street
                    || building.StreetNumber != shut.Number)
                {
                    continue;
                }

                matches.Add(building);
            }

            if (matches.Count == 0)
            {
                return false;
            }

            var named = false;
            foreach (var building in matches)
            {
                if (string.IsNullOrEmpty(building.BusinessName))
                {
                    continue;
                }

                named = true;
                Shut(building);
            }

            if (!named)
            {
                Shut(matches[0]);
            }

            return true;
        }

        private static void Shut(BuildingRegistration building)
        {
            BusinessHelper.ShutdownBusiness(building);
            building.AvailableForRent = true;
            try
            {
                var city = InstanceBehavior<CityManager>.Instance;
                if (city == null)
                {
                    return;
                }

                var controller = city.FindCityBuildingController(
                    new Address(building.StreetName, building.StreetNumber));
                controller?.UpdateSign();
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "CloseBridge.Shut.1", "");
                // The business is already shut down. A missing sign refresh still leaves the data closed.
            }
        }
    }
}
