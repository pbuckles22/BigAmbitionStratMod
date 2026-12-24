using System.Collections.Generic;

namespace ChaoticCEO
{
    public static class StoreFamily
    {
        public static string? For(string? businessType)
        {
            if (string.IsNullOrEmpty(businessType))
            {
                return null;
            }

            return Families.TryGetValue(businessType, out var family) ? family : null;
        }

        private static readonly Dictionary<string, string> Families = new Dictionary<string, string>
        {
            { BusinessTypes.FastFoodRestaurant, "food" },
            { BusinessTypes.CoffeeShop, "food" },
            { BusinessTypes.FruitAndVegetableStore, "food" },
            { BusinessTypes.LiquorStore, "food" },
            { BusinessTypes.ClothingStore, "durables" },
            { BusinessTypes.JewelryStore, "durables" },
            { BusinessTypes.ElectronicsStore, "durables" },
            { BusinessTypes.FurnitureStore, "durables" },
            { BusinessTypes.CarDealership, "durables" },
            { BusinessTypes.Florist, "specialty" },
            { BusinessTypes.GiftShop, "specialty" },
            { BusinessTypes.GraphicsDesignAgency, "office" },
            { BusinessTypes.Hairdresser, "service" },
            { BusinessTypes.Gym, "service" },
            { BusinessTypes.Nightclub, "service" },
            { BusinessTypes.TravelAgency, "service" },
            { BusinessTypes.EventPlanningAgency, "service" },
            { BusinessTypes.LawFirm, "office" },
            { BusinessTypes.RecruitmentAgency, "office" },
            { BusinessTypes.WebDevelopmentAgency, "office" },
            { BusinessTypes.WholesaleStore, "warehouse" },
            { BusinessTypes.TruckGarage, "warehouse" },
        };
    }
}
