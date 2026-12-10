using System.Collections.Generic;
using Buildings;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class RentBridge
    {
        // Mirrors vanilla BizManPresentation.RentBuilding (minus UI and EnterBuilding):
        // charges deposit + default layout price, then calls BuildingHelper.RentBuilding with real market rent and deposit.
        public static bool Live(BuildingRent? rent)
        {
            if (rent == null || !rent.Rented || rent.Street.Length == 0 || rent.Number <= 0)
            {
                return false;
            }

            try
            {
                var current = SaveGameManager.Current;
                if (current == null)
                {
                    return false;
                }

                var address = new Address(rent.Street, rent.Number);
                var building = BuildingHelper.GetBuilding(address);
                var registration = building?.GetRegistration();
                if (building == null || registration == null)
                {
                    return false;
                }

                var marketRent = building.GetBuildingDailyMarketRent();
                var deposit = BuildingHelper.CalculateDeposit(registration, marketRent);
                var defaultLayoutPrice = BuildingHelper.CalculateDefaultLayoutPrice(building.Address);
                if (!Rent.CanAfford((decimal)current.Money, deposit, defaultLayoutPrice, marketRent))
                {
                    return false;
                }

                var formattedAddress = registration.Address.ToFormattedString();
                var data = new Dictionary<string, string> { { "address", formattedAddress } };
                var taxDeductible = BusinessHelper.IsTaxDeductibleBusinessBuilding(registration);

                var depositTx = new TransactionInfo("ba:transaction_deposit", data);
                if (taxDeductible)
                {
                    depositTx.SetTaxDeductibleName(formattedAddress);
                }

                float upfrontCharge = -(deposit + defaultLayoutPrice);
                if (upfrontCharge < 0f
                    && !GameManager.ChangeMoneySafe(
                        upfrontCharge,
                        depositTx,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: false))
                {
                    return false;
                }

                if (!registration.BuildingOwnedByPlayer && registration.RentPerDay > 0f)
                {
                    var rentTx = new TransactionInfo("ba:transaction_rent", "ba:transactioncategory_rent", data);
                    if (taxDeductible)
                    {
                        rentTx.SetTaxDeductibleName(formattedAddress);
                    }

                    GameManager.ChangeMoneySafe(
                        0f - registration.RentPerDay,
                        rentTx,
                        null,
                        registration.Address,
                        force: false,
                        showNotification: false);
                }

                BuildingHelper.RentBuilding(building, marketRent, deposit);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "RentBridge.Live.1", "");
                return false;
            }
        }
    }
}
