using System;
using System.Globalization;

namespace ChaoticCEO
{
    // Live district market for a SKU. Vanilla ItemHelper.CalculateMarketAveragePriceByNeighborhood
    // (.decompiled/BigAmbitions/ItemHelper.cs:654-726) averages selling stores in that neighborhood
    // and falls back to CalculateOptimalPriceByNeighborhood (DefaultMarketPrice × neighborhood index)
    // when nobody is selling yet.
    public static class MarketPriceBridge
    {
        public static decimal District(string? itemName, string? neighborhood)
        {
            if (string.IsNullOrEmpty(itemName) || string.IsNullOrEmpty(neighborhood))
            {
                return 0m;
            }

            try
            {
                var price = ItemHelper.CalculateMarketAveragePriceByNeighborhood(itemName, neighborhood);
                return Convert.ToDecimal(price, CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketPriceBridge.District.1", itemName + " " + neighborhood);
                return 0m;
            }
        }

        public static bool PricingOwns(string? neighborhood)
        {
            if (string.IsNullOrEmpty(neighborhood))
            {
                return false;
            }

            try
            {
                return Buildings.Office.Headquarters.PricingManagerHelper.IsNeighborhoodSupervised(neighborhood, "");
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketPriceBridge.PricingOwns.1", neighborhood);
                return false;
            }
        }

        // Live acceptable ceiling dollars. Vanilla PricingManagerHelper.GetHighestAcceptableCents
        // (.decompiled/.../PricingManagerHelper.cs:23-30) → ItemHelper.CalculateMaxAcceptablePriceByNeighborhood.
        public static decimal HighestAcceptable(string? itemName, string? neighborhood)
        {
            if (string.IsNullOrEmpty(itemName) || string.IsNullOrEmpty(neighborhood))
            {
                return 0m;
            }

            try
            {
                var cents = Buildings.Office.Headquarters.PricingManagerHelper.GetHighestAcceptableCents(
                    itemName,
                    neighborhood);
                if (cents <= 0)
                {
                    return 0m;
                }

                return Convert.ToDecimal(cents, CultureInfo.InvariantCulture) / 100m;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "MarketPriceBridge.HighestAcceptable.1", itemName + " " + neighborhood);
                return 0m;
            }
        }
    }
}
