using BigAmbitions.Items;
using Entities;

namespace ChaoticCEO
{
    /// <summary>
    /// Classifies placed furniture using vanilla <see cref="ItemType"/> flags on <see cref="ItemInstance.ItemCached"/>,
    /// falling back to pure <see cref="Wholesaler"/> substring rules only when <see cref="ItemInstance.ItemCached"/> is null.
    /// Mirrors <c>LogisticsManagerPlanDestination</c>, <c>BuildingHelper</c>, and <c>ItemHelper</c>.
    /// </summary>
    internal static class ItemTypeBridge
    {
        public static bool IsStorage(ItemInstance? placed)
        {
            var cached = placed?.ItemCached;
            bool? flag = cached == null ? (bool?)null : (cached.type & ItemType.StorageShelf) != 0;
            return Wholesaler.IsStorageFixture(placed?.itemName, flag);
        }

        public static bool IsPointOfSale(ItemInstance? placed)
        {
            var cached = placed?.ItemCached;
            bool? flag = cached == null ? (bool?)null : (cached.type & ItemType.PointOfSale) != 0;
            return Wholesaler.IsPointOfSaleFixture(placed?.itemName, flag);
        }

        public static bool IsSelling(ItemInstance? placed)
        {
            var cached = placed?.ItemCached;
            if (cached == null)
            {
                return Wholesaler.IsSellingFixture(placed?.itemName);
            }

            return Wholesaler.IsSellingFixture(
                placed?.itemName,
                isStorageFlag: (cached.type & ItemType.StorageShelf) != 0,
                isShowcaseFlag: (cached.type & ItemType.ShowcaseShelf) != 0,
                isPointOfSaleFlag: (cached.type & ItemType.PointOfSale) != 0);
        }
    }
}
