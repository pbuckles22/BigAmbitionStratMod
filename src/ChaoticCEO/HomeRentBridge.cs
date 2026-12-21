using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using Buildings;
using BusinessLayoutSets;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class HomeRentBridge
    {
        public static string? Live(string localAppData, int day)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return null;
            }

            var already = Housed(current);
            var lots = Lots(current);
            var waive = WaiveDayRent();
            var cash = (decimal)Helpers.PlayerHelper.GetPersonalWealth().cash;
            var pick = HomeRent.Decide(already, lots, cash, waive, GameApi.Live());
            if (!pick.Rented)
            {
                if (already)
                {
                    DesignHoused(localAppData, day);
                }

                return null;
            }

            if (!PayAndRent(pick, waive))
            {
                return null;
            }

            var line = HomeRent.Record(localAppData, pick, day);
            Design(localAppData, pick.Street, pick.Number, day);
            return line;
        }

        private static bool Housed(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.GetBuildingType() == "ba:buildingtype_residential")
                {
                    return true;
                }
            }

            return false;
        }

        private static List<HomeLot> Lots(GameInstance current)
        {
            var lots = new List<HomeLot>();
            if (current.BuildingRegistrations == null)
            {
                return lots;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || registration.GetBuildingType() != "ba:buildingtype_residential")
                {
                    continue;
                }

                var found = BuildingHelper.GetBuilding(registration.Address);
                if (found == null || found.IsHamptonsHouse())
                {
                    continue;
                }

                var market = found.GetBuildingDailyMarketRent();
                var deposit = BuildingHelper.CalculateDeposit(registration, market);
                var layout = BuildingHelper.CalculateDefaultLayoutPrice(found.Address);
                lots.Add(new HomeLot(
                    registration.Address.streetName,
                    registration.Address.streetNumber,
                    (decimal)market,
                    registration.AvailableForRent && !registration.RentedByPlayer,
                    hamptons: false,
                    (decimal)deposit,
                    (decimal)layout));
            }

            return lots;
        }

        private static bool WaiveDayRent()
        {
            try
            {
                return !TutorialHelper.HasCompletedObjective("tutorial_quest_get_some_sleep_objective_4");
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HomeRentBridge.Waive.1", "");
                return false;
            }
        }

        private static bool PayAndRent(HomeRentPick pick, bool waive)
        {
            try
            {
                var address = new Address(pick.Street, pick.Number);
                var building = BuildingHelper.GetBuilding(address);
                var registration = building?.GetRegistration();
                if (building == null || registration == null)
                {
                    return false;
                }

                var marketRent = building.GetBuildingDailyMarketRent();
                var deposit = BuildingHelper.CalculateDeposit(registration, marketRent);
                var layout = BuildingHelper.CalculateDefaultLayoutPrice(building.Address);
                var formatted = registration.Address.ToFormattedString();
                var data = new Dictionary<string, string> { { "address", formatted } };
                var depositTx = new TransactionInfo("ba:transaction_deposit", data);
                var upfront = deposit + layout;
                if (upfront > 0f
                    && !GameManager.ChangeMoneySafe(
                        -upfront,
                        depositTx,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: false))
                {
                    return false;
                }

                if (!waive)
                {
                    var rentTx = new TransactionInfo("ba:transaction_rent", "ba:transactioncategory_rent", data);
                    if (!GameManager.ChangeMoneySafe(
                        -marketRent,
                        rentTx,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: false))
                    {
                        GameManager.ChangeMoneySafe(upfront, depositTx, null, registration.Address, force: false, showNotification: false);
                        return false;
                    }
                }

                BuildingHelper.RentBuilding(building, marketRent, deposit);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HomeRentBridge.Pay.1", "");
                return false;
            }
        }

        private static void DesignHoused(string localAppData, int day)
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.GetBuildingType() != "ba:buildingtype_residential")
                {
                    continue;
                }

                Design(localAppData, registration.Address.streetName, registration.Address.streetNumber, day);
                return;
            }
        }

        private static void Design(string localAppData, string street, int number, int day)
        {
            try
            {
                var current = SaveGameManager.Current;
                var address = new Address(street, number);
                var registration = BuildingHelper.GetBuildingRegistration(address);
                if (current == null || registration == null || registration.BuildingCached == null)
                {
                    return;
                }

                if (current.CurrentStreetName == street && current.CurrentStreetNumber == number)
                {
                    return;
                }

                var size = new BuildingSizeInfo(registration);
                var buildingType = registration.BuildingCached.BuildingType ?? HomeRent.Residential;
                var names = InteriorInstallationFirmHelper.GetInteriorDesignsNamesForBuilding(
                    buildingType,
                    size,
                    "ba:businesstype_empty");
                var design = HomeDesign.Pick(names);
                if (design.Length == 0)
                {
                    return;
                }

                var set = InteriorInstallationFirmHelper.GetInteriorDesignLayout(
                    design,
                    buildingType,
                    size,
                    "ba:businesstype_empty");
                if (set?.Items == null)
                {
                    return;
                }

                var layout = new List<string>();
                foreach (var item in set.Items)
                {
                    if (item != null && !string.IsNullOrEmpty(item.itemName))
                    {
                        layout.Add(item.itemName);
                    }
                }

                var placed = Placed(registration);
                if (!HomeDesign.Needs(placed, layout))
                {
                    return;
                }

                var sold = Sold(registration);
                var fee = (decimal)InteriorInstallationFirmHelper.GetInstallationFee(address);
                var layoutPrice = (decimal)set.GetValuation();
                var price = HomeDesign.Price(fee, layoutPrice, sold);
                var cash = (decimal)Helpers.PlayerHelper.GetPersonalWealth().cash;
                if (!HomeDesign.Afford(price, cash))
                {
                    return;
                }

                if (price > 0m)
                {
                    var data = new Dictionary<string, string>
                    {
                        { "address", registration.Address.ToFormattedString() },
                    };
                    var pay = new TransactionInfo("ba:transaction_interiorinstallation", data);
                    if (!GameManager.ChangeMoneySafe(
                        -(float)price,
                        pay,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: false))
                    {
                        return;
                    }
                }

                Clear(registration);
                BusinessLayoutSetHelper.InsertLayoutSet(address, set);
                HomeDesign.Record(localAppData, street, number, design, price, day);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "HomeRentBridge.Design.1", "");
            }
        }

        private static List<string> Placed(BuildingRegistration home)
        {
            var placed = new List<string>();
            if (home.itemInstances == null)
            {
                return placed;
            }

            foreach (var item in home.itemInstances.Values)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemName))
                {
                    placed.Add(item.itemName);
                }
            }

            return placed;
        }

        private static decimal Sold(BuildingRegistration home)
        {
            var sold = 0m;
            if (home.itemInstances == null)
            {
                return sold;
            }

            foreach (var item in home.itemInstances.Values)
            {
                if (item != null)
                {
                    sold += (decimal)item.GetSellingPrice();
                }
            }

            return sold;
        }

        private static void Clear(BuildingRegistration home)
        {
            if (home.itemInstances == null)
            {
                return;
            }

            var items = new List<ItemInstance>(home.itemInstances.Values);
            foreach (var item in items)
            {
                if (item != null)
                {
                    home.RemoveItemInstanceFromBuilding(item);
                }
            }
        }
    }
}
