namespace ChaoticCEO
{
    /// <summary>
    /// Canonical business-type IDs centralized from duplicate literals across the mod.
    /// Pure (no Unity or BigAmbitions references) so Tier 1 headless tests can lock every copy.
    /// </summary>
    public static class BusinessTypes
    {
        public const string Empty = "ba:businesstype_empty";
        public const string Warehouse = "ba:businesstype_warehouse";
        public const string Factory = "ba:businesstype_factory";
        public const string Headquarters = "ba:businesstype_headquarters";

        public const string GiftShop = "ba:businesstype_giftshop";
        public const string Florist = "ba:businesstype_florist";
        public const string FastFoodRestaurant = "ba:businesstype_fastfoodrestaurant";
        public const string Gym = "ba:businesstype_gym";

        public const string Hairdresser = "ba:businesstype_hairdresser";
        public const string LawFirm = "ba:businesstype_lawfirm";
        public const string WebDevelopmentAgency = "ba:businesstype_webdevelopmentagency";
        public const string GraphicsDesignAgency = "ba:businesstype_graphicdesigner";
        public const string TravelAgency = "ba:businesstype_travelagency";
        public const string RecruitmentAgency = "ba:businesstype_recruitmentagency";
        public const string Nightclub = "ba:businesstype_nightclub";

        public const string CoffeeShop = "ba:businesstype_coffeeshop";
        public const string FruitAndVegetableStore = "ba:businesstype_fruitandvegetablestore";
        public const string LiquorStore = "ba:businesstype_liquorstore";
        public const string ClothingStore = "ba:businesstype_clothingstore";
        public const string JewelryStore = "ba:businesstype_jewelrystore";
        public const string ElectronicsStore = "ba:businesstype_electronicsstore";
        public const string FurnitureStore = "ba:businesstype_furniturestore";
        public const string CarDealership = "ba:businesstype_cardealership";
        public const string EventPlanningAgency = "ba:businesstype_eventplanningagency";
        public const string WholesaleStore = "ba:businesstype_wholesalestore";
        public const string TruckGarage = "ba:businesstype_truckgarage";

        /// <summary>
        /// True when <paramref name="type"/> is one of the four supported starter store types.
        /// </summary>
        public static bool IsStarter(string? type)
        {
            return type == GiftShop
                || type == Florist
                || type == FastFoodRestaurant
                || type == Gym;
        }
    }
}
