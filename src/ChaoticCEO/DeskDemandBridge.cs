using System.Collections.Generic;
using System.Globalization;
using BigAmbitions.Items;
using Entities;
using Entities.Employee.JobDemands;
using Helpers;

namespace ChaoticCEO
{
    public static class DeskDemandBridge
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
                        if (string.IsNullOrEmpty(demand) || !DeskDemand.IsDesk(demand))
                        {
                            continue;
                        }

                        seen = true;
                        var job = JobDemandHelper.GetByName(demand);
                        if (job != null && job.Fulfilled(employee, null))
                        {
                            continue;
                        }

                        var station = Station(building, employee.id);
                        var desk = WorkStation(building, station);
                        var deskId = desk == null ? "" : desk.id ?? "";
                        DeskDemand.RecordDemand(localAppData, current.Day, employee.id, demand, deskId);
                        var onDesk = OnDesk(building, desk);
                        var street = building.StreetName ?? "";
                        var number = building.StreetNumber;
                        var price = MarketPrice(DeskDemand.ItemFor(demand), building);
                        var pick = DeskDemand.Decide(
                            demand,
                            employee.id,
                            deskId,
                            onDesk,
                            cash,
                            price,
                            street,
                            number,
                            api);
                        if (pick.Reason == "blank")
                        {
                            continue;
                        }

                        if (pick.Reason == "placed")
                        {
                            building.UpdateEmployeesAssignedWorkStationItems();
                            if (job != null && job.Fulfilled(employee, null))
                            {
                                var held = new DeskPick(
                                    true,
                                    demand,
                                    employee.id,
                                    deskId,
                                    DeskDemand.ItemFor(demand),
                                    street,
                                    number,
                                    0,
                                    pick.Call.Length == 0 ? DeskDemand.PlaceCall : pick.Call,
                                    "placed");
                                written = DeskDemand.RecordMet(localAppData, held, current.Day);
                                continue;
                            }

                            waiting = true;
                            var unmet = DeskDemand.RecordMiss(localAppData, current.Day, employee.id, demand, "unmet");
                            if (written.Length == 0)
                            {
                                written = unmet;
                            }

                            continue;
                        }

                        if (!pick.Place)
                        {
                            waiting = true;
                            var miss = pick.Reason.Length == 0 ? "hold" : pick.Reason;
                            var line = DeskDemand.RecordMiss(localAppData, current.Day, employee.id, demand, miss);
                            if (written.Length == 0)
                            {
                                written = line;
                            }

                            continue;
                        }

                        var why = "noseat";
                        if (desk == null || !PayAndAttach(building, desk, pick, out why))
                        {
                            waiting = true;
                            var line = DeskDemand.RecordMiss(localAppData, current.Day, employee.id, demand, why);
                            if (written.Length == 0)
                            {
                                written = line;
                            }

                            continue;
                        }

                        cash -= pick.Price;
                        building.UpdateEmployeesAssignedWorkStationItems();
                        SaveGameManager.MarkChange();
                        written = DeskDemand.Record(localAppData, pick, current.Day);
                        if (job != null && job.Fulfilled(employee, null))
                        {
                            written = DeskDemand.RecordMet(localAppData, pick, current.Day);
                        }
                        else
                        {
                            waiting = true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "DeskDemandBridge.Live.1", "");
                waiting = true;
            }

            return written;
        }

        private static bool PayAndAttach(BuildingRegistration building, ItemInstance desk, DeskPick pick, out string reason)
        {
            reason = "";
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

                placed.position = desk.position;
                placed.yRotation = desk.yRotation;
                building.AddItemInstanceToBuilding(placed);
                placed.parentId = desk.id;
                if (desk.stackedItems == null)
                {
                    desk.stackedItems = new List<AttachableChild>();
                }

                desk.stackedItems.Add(new AttachableChild
                {
                    attachmentIndex = desk.stackedItems.Count,
                    childId = placed.id,
                    childItemName = placed.itemName,
                });
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "DeskDemandBridge.PayAndAttach.1", pick.Item);
                GameManager.ChangeMoneySafe(pick.Price, info);
                reason = "error";
                return false;
            }
        }

        private static ItemInstance? WorkStation(BuildingRegistration building, ItemInstance? station)
        {
            // EmployeeInstance.UpdateAssignedWorkStationItems walks a shift computer up to parentId, then reads that desk's stackedItems.
            if (station == null)
            {
                return null;
            }

            var deskId = DeskDemand.WorkDesk(station.id, station.parentId);
            if (deskId.Length == 0 || deskId == station.id)
            {
                return station;
            }

            if (building.itemInstances != null
                && building.itemInstances.TryGetValue(deskId, out var parent)
                && parent != null)
            {
                return parent;
            }

            return null;
        }

        private static ItemInstance? Station(BuildingRegistration building, string employeeId)
        {
            if (building.scheduleDays == null || building.itemInstances == null || string.IsNullOrEmpty(employeeId))
            {
                return null;
            }

            foreach (var day in building.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null || shift.employeeId != employeeId || string.IsNullOrEmpty(shift.itemInstanceId))
                    {
                        continue;
                    }

                    if (building.itemInstances.TryGetValue(shift.itemInstanceId, out var station) && station != null)
                    {
                        return station;
                    }
                }
            }

            return null;
        }

        private static List<string> OnDesk(BuildingRegistration building, ItemInstance? desk)
        {
            var onDesk = new List<string>();
            if (desk == null)
            {
                return onDesk;
            }

            if (!string.IsNullOrEmpty(desk.itemName))
            {
                onDesk.Add(desk.itemName);
            }

            if (desk.stackedItems != null)
            {
                foreach (var child in desk.stackedItems)
                {
                    if (child != null && !string.IsNullOrEmpty(child.childItemName) && !onDesk.Contains(child.childItemName))
                    {
                        onDesk.Add(child.childItemName);
                    }
                }
            }

            if (building.itemInstances == null || string.IsNullOrEmpty(desk.id))
            {
                return onDesk;
            }

            foreach (var placed in building.itemInstances.Values)
            {
                if (placed != null
                    && placed.parentId == desk.id
                    && !string.IsNullOrEmpty(placed.itemName)
                    && !onDesk.Contains(placed.itemName))
                {
                    onDesk.Add(placed.itemName);
                }
            }

            return onDesk;
        }

        private static decimal MarketPrice(string item, BuildingRegistration building)
        {
            try
            {
                var price = ItemHelper.GetPrice(item, building);
                if (price <= 0f)
                {
                    price = ItemHelper.GetDefaultMarketPrice(item);
                }

                return System.Convert.ToDecimal(price, CultureInfo.InvariantCulture);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "DeskDemandBridge.MarketPrice.1", item);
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
                CrashTrace.Seen(ex, "DeskDemandBridge.Cash.1", "");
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
