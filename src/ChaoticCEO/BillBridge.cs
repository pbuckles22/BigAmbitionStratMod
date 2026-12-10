using System.Collections.Generic;

namespace ChaoticCEO
{
    public static class BillBridge
    {
        public static bool Live(BuildingRegistration registration, PricePick quote)
        {
            if (registration == null || quote == null || !quote.Chosen || quote.Item.Length == 0 || quote.Price <= 0m)
            {
                return false;
            }

            try
            {
                if (registration.retailPrices == null)
                {
                    registration.retailPrices = new List<RetailPrice>();
                }

                if (registration.storedRetailPrices == null)
                {
                    registration.storedRetailPrices = new List<RetailPrice>();
                }

                // Mirrors PricingManagerPlan.SetPrice: write both retailPrices and storedRetailPrices.
                var applied = Prices.ApplyRetailAndStored(
                    registration.retailPrices,
                    registration.storedRetailPrices,
                    quote,
                    row => row.itemName,
                    (row, value) => row.price = value,
                    (name, value) => new RetailPrice { itemName = name, price = value });
                if (!applied)
                {
                    return false;
                }

                SaveGameManager.MarkChange();
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "BillBridge.Live.1", "");
                return false;
            }
        }
    }
}
