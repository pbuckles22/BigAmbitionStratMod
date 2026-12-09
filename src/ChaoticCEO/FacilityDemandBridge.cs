using System.Collections.Generic;
using System.Globalization;
using BigAmbitions.Items;
using Blueprints;
using Buildings.Indoors;
using Entities;
using Entities.Employee.JobDemands;
using Extensions;
using Helpers;
using UnityEngine;

namespace ChaoticCEO
{
    public static class FacilityDemandBridge
    {
        public static string Live(string? localAppData, GameInstance? current, out bool waiting, out bool seen)
        {
            waiting = false;
            seen = false;
            if (current == null || string.IsNullOrEmpty(localAppData))
            {
                return "";
            }

            var written = "";
            try
            {
                var cash = Cash();
                var api = GameApi.Live();
                foreach (var employee in EmployeeHelper.GetEmployeeInstances())
                {
                    if (employee?.demands == null || string.IsNullOrEmpty(employee.id) || employee.assignedAddress == null)
                    {
                        continue;
                    }

                    var building = BuildingFor(
                        current,
                        employee.assignedAddress.streetName,
                        employee.assignedAddress.streetNumber);
                    if (building == null || (!building.RentedByPlayer && !building.BuildingOwnedByPlayer))
                    {
                        continue;
                    }

                    foreach (var demand in employee.demands)
                    {
                        if (string.IsNullOrEmpty(demand))
                        {
                            continue;
                        }

                        var job = JobDemandHelper.GetByName(demand);
                        var item = ItemName(demand);
                        if (item.Length == 0)
                        {
                            continue;
                        }

                        if (PullInside(localAppData, current.Day, building, item, ref written))
                        {
                            seen = true;
                        }

                        if (job != null && job.Fulfilled(employee, null))
                        {
                            seen = true;
                            continue;
                        }

                        seen = true;

                        var street = building.StreetName ?? "";
                        var number = building.StreetNumber;
                        var placed = HasItem(building, item);
                        var price = placed ? 0m : MarketPrice(item);
                        var pick = FacilityDemand.Decide(
                            demand,
                            employee.id,
                            item,
                            placed,
                            cash,
                            price,
                            street,
                            number,
                            api);
                        if (pick.Reason == "placed" || pick.Reason == "blank")
                        {
                            continue;
                        }

                        if (!pick.Place)
                        {
                            waiting = true;
                            var miss = pick.Reason.Length == 0 ? "hold" : pick.Reason;
                            var line = FacilityDemand.RecordMiss(localAppData, current.Day, employee.id, demand, miss);
                            if (written.Length == 0)
                            {
                                written = line;
                            }

                            continue;
                        }

                        if (!PayAndPlace(building, pick, out var why))
                        {
                            waiting = true;
                            var line = FacilityDemand.RecordMiss(localAppData, current.Day, employee.id, demand, why);
                            if (written.Length == 0)
                            {
                                written = line;
                            }

                            continue;
                        }

                        cash -= pick.Price;
                        SaveGameManager.MarkChange();
                        written = FacilityDemand.Record(localAppData, pick, current.Day);
                    }
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.Live.1", "");
                waiting = true;
            }

            return written;
        }

        private static string ItemName(string demand)
        {
            return FacilityDemand.ItemFor(demand);
        }

        private static bool PayAndPlace(BuildingRegistration building, FacilityPick pick, out string reason)
        {
            reason = "";
            if (!Choose(building, pick.Item, out var x, out var y, out var z))
            {
                reason = "noseat";
                return false;
            }

            var info = new TransactionInfo(
                "ba:transaction_itempurchase",
                new Dictionary<string, string> { { "itemSoldInfo", pick.Item } },
                isTaxDeductible: false);
            if (!GameManager.ChangeMoneySafe(-(float)pick.Price, info, null, null, force: false, showNotification: true))
            {
                reason = "unpaid";
                return false;
            }

            try
            {
                var placed = ItemHelper.InitializeNewInstance(pick.Item);
                if (placed == null)
                {
                    GameManager.ChangeMoneySafe(pick.Price, info);
                    reason = "noitem";
                    return false;
                }

                placed.position = new SerializableVector3(x, y, z);
                placed.yRotation = 0f;
                building.AddItemInstanceToBuilding(placed);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.PayAndPlace.1", "");
                GameManager.ChangeMoneySafe(pick.Price, info);
                reason = "error";
                return false;
            }
        }

        private static bool HasItem(BuildingRegistration building, string item)
        {
            if (building.itemInstances == null)
            {
                return false;
            }

            foreach (var placed in building.itemInstances.Values)
            {
                if (placed != null && placed.itemName == item && string.IsNullOrEmpty(placed.parentId))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool PullInside(
            string? localAppData,
            int day,
            BuildingRegistration building,
            string item,
            ref string written)
        {
            var cooler = Find(building, item);
            if (cooler == null)
            {
                return false;
            }

            var others = Centers(building, item);
            if (FacilityDemand.Within(cooler.position.x, cooler.position.z, others))
            {
                return false;
            }

            if (!Choose(building, item, out var x, out var y, out var z))
            {
                return false;
            }

            var fromX = cooler.position.x;
            var fromZ = cooler.position.z;
            cooler.position = new SerializableVector3(x, y, z);
            Nudge(building, cooler);
            SaveGameManager.MarkChange();
            if (!string.IsNullOrEmpty(localAppData))
            {
                var line = FacilityDemand.RecordReseat(
                    localAppData,
                    day,
                    building.StreetName,
                    building.StreetNumber,
                    fromX,
                    fromZ,
                    x,
                    z);
                if (written.Length == 0)
                {
                    written = line;
                }
            }

            return true;
        }

        private static bool Choose(BuildingRegistration building, string item, out float x, out float y, out float z)
        {
            x = 0f;
            y = 0f;
            z = 0f;
            var others = Centers(building, item);
            var spot = FacilityDemand.Inside(others);
            var walked = Walkable(building, others);
            if (walked.Found)
            {
                spot = walked;
            }

            if (!spot.Found)
            {
                return false;
            }

            x = spot.X;
            z = spot.Z;
            y = Height(building);
            return true;
        }

        private static FacilitySpot Walkable(BuildingRegistration building, IReadOnlyList<(float X, float Z)> others)
        {
            var best = FacilitySpot.None();
            var bestRoom = -1f;
            try
            {
                var manager = InstanceBehavior<BuildingManager>.Instance;
                var structure = manager?.BuildingSizeResolver?.GetInstantiatedBuilding(new BuildingSizeInfo(building));
                var grid = structure == null ? null : structure.GetComponent<GridGenerator>();
                if (structure == null || grid?.gridMatrices == null)
                {
                    return best;
                }

                foreach (var matrix in grid.gridMatrices)
                {
                    if (matrix?.gridArrays == null)
                    {
                        continue;
                    }

                    for (var row = 0; row < matrix.rowsGround && row < matrix.gridArrays.Count; row++)
                    {
                        var cells = matrix.gridArrays[row]?.gridCells;
                        if (cells == null)
                        {
                            continue;
                        }

                        foreach (var cell in cells)
                        {
                            if (cell == null || cell.isOccupied || cell.isWall)
                            {
                                continue;
                            }

                            var world = structure.transform.TransformPoint(cell.position);
                            if (!FacilityDemand.Within(world.x, world.z, others))
                            {
                                continue;
                            }

                            var room = Clearance(world.x, world.z, others);
                            if (room > bestRoom)
                            {
                                bestRoom = room;
                                best = new FacilitySpot(true, world.x, world.z);
                            }
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.Walkable.1", "");
            }

            return best;
        }

        private static float Clearance(float x, float z, IReadOnlyList<(float X, float Z)> points)
        {
            var best = float.MaxValue;
            foreach (var point in points)
            {
                var dx = x - point.X;
                var dz = z - point.Z;
                var dist = Mathf.Sqrt((dx * dx) + (dz * dz));
                if (dist < best)
                {
                    best = dist;
                }
            }

            return best == float.MaxValue ? 0f : best;
        }

        private static List<(float X, float Z)> Centers(BuildingRegistration building, string exclude)
        {
            var centers = new List<(float X, float Z)>();
            if (building.itemInstances == null)
            {
                return centers;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item == null || !string.IsNullOrEmpty(item.parentId) || item.itemName == exclude)
                {
                    continue;
                }

                centers.Add((item.position.x, item.position.z));
            }

            return centers;
        }

        private static ItemInstance? Find(BuildingRegistration building, string item)
        {
            if (building.itemInstances == null)
            {
                return null;
            }

            foreach (var placed in building.itemInstances.Values)
            {
                if (placed != null && placed.itemName == item && string.IsNullOrEmpty(placed.parentId))
                {
                    return placed;
                }
            }

            return null;
        }

        private static float Height(BuildingRegistration building)
        {
            if (building.itemInstances == null)
            {
                return 0f;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && string.IsNullOrEmpty(item.parentId))
                {
                    return item.position.y;
                }
            }

            return 0f;
        }

        private static void Nudge(BuildingRegistration building, ItemInstance placed)
        {
            try
            {
                var manager = InstanceBehavior<BuildingManager>.Instance;
                if (!BuildingManager.IsInsideBuilding || manager == null || manager.buildingRegistration != building)
                {
                    return;
                }

                var all = manager.allItemControllers;
                if (all == null)
                {
                    return;
                }

                for (var i = 0; i < all.Count; i++)
                {
                    var controller = all[i];
                    if (controller == null || controller.ItemInstance != placed)
                    {
                        continue;
                    }

                    controller.transform.position = new Vector3(placed.position.x, placed.position.y, placed.position.z);
                    controller.OnItemPositionUpdated();
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.Nudge.1", "");
            }
        }

        private static decimal MarketPrice(string item)
        {
            try
            {
                var price = ItemHelper.GetDefaultMarketPrice(item);
                return System.Convert.ToDecimal(price, CultureInfo.InvariantCulture);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.MarketPrice.1", "");
                return 0m;
            }
        }

        private static decimal Cash()
        {
            try
            {
                var wealth = PlayerHelper.GetPersonalWealth();
                return System.Convert.ToDecimal(wealth.cash, CultureInfo.InvariantCulture);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "FacilityDemandBridge.Cash.1", "");
                return 0m;
            }
        }

        private static BuildingRegistration? BuildingFor(GameInstance current, string? street, int number)
        {
            if (current.BuildingRegistrations == null || string.IsNullOrEmpty(street) || number <= 0)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building != null && building.StreetName == street && building.StreetNumber == number)
                {
                    return building;
                }
            }

            return null;
        }
    }
}
