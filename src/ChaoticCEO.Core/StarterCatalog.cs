using System.Collections.Generic;

namespace ChaoticCEO
{
    public static class StarterCatalog
    {
        public static IReadOnlyList<StarterOffer> StageOne()
        {
            return new[]
            {
                new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 40m),
                new StarterOffer(BusinessTypes.Florist, "FloristWholesalers", 25m),
                new StarterOffer(BusinessTypes.FastFoodRestaurant, "FastFoodKabob", 30m),
            };
        }

        public static IReadOnlyList<StarterOffer> Catalog()
        {
            return new[]
            {
                new StarterOffer(BusinessTypes.Gym, "GymWholesalers", 80m),
                new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 40m),
                new StarterOffer(BusinessTypes.Florist, "FloristWholesalers", 25m),
                new StarterOffer(BusinessTypes.FastFoodRestaurant, "FastFoodKabob", 30m),
            };
        }
    }
}
