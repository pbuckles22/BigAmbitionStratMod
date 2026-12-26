using System;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public sealed class SupplySpikeRead
    {
        public SupplySpikeRead(bool shortage, bool backorder)
        {
            Shortage = shortage;
            Backorder = backorder;
        }

        public bool Shortage { get; }

        public bool Backorder { get; }
    }

    // Live importer/wholesaler shortage and backorder. Vanilla
    // Helpers.ProductMarketHelper.IsProductInMarketEvent matches itemName and
    // neighbourhood exactly. Importer events store neighbourhood null; a store
    // lookup also checks that city-wide row.
    public static class SupplySpikeBridge
    {
        public static SupplySpikeRead Read(string? item, string? neighborhood)
        {
            if (string.IsNullOrEmpty(item))
            {
                return new SupplySpikeRead(false, false);
            }

            try
            {
                var shortage = Event(item, MarketEventType.ProductShortage, neighborhood)
                    || Event(item, MarketEventType.ProductShortage, null);
                var backorder = Event(item, MarketEventType.ProductBackorder, neighborhood)
                    || Event(item, MarketEventType.ProductBackorder, null);
                return new SupplySpikeRead(shortage, backorder);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "SupplySpikeBridge.Read.1", item + " " + (neighborhood ?? ""));
                return new SupplySpikeRead(false, false);
            }
        }

        private static bool Event(string item, MarketEventType type, string? neighborhood)
        {
            return ProductMarketHelper.IsProductInMarketEvent(item, type, neighborhood);
        }
    }
}
