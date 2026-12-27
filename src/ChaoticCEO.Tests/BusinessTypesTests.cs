using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class BusinessTypesTests
    {
        [Fact]
        public void BusinessTypes_constants_match_vanilla_and_current_mod_ids()
        {
            Assert.Equal("ba:businesstype_empty", BusinessTypes.Empty);
            Assert.Equal("ba:businesstype_warehouse", BusinessTypes.Warehouse);
            Assert.Equal("ba:businesstype_factory", BusinessTypes.Factory);
            Assert.Equal("ba:businesstype_headquarters", BusinessTypes.Headquarters);
            Assert.Equal("ba:businesstype_giftshop", BusinessTypes.GiftShop);
            Assert.Equal("ba:businesstype_florist", BusinessTypes.Florist);
            Assert.Equal("ba:businesstype_fastfoodrestaurant", BusinessTypes.FastFoodRestaurant);
            Assert.Equal("ba:businesstype_gym", BusinessTypes.Gym);
            Assert.Equal("ba:businesstype_hairdresser", BusinessTypes.Hairdresser);
            Assert.Equal("ba:businesstype_lawfirm", BusinessTypes.LawFirm);
            Assert.Equal("ba:businesstype_webdevelopmentagency", BusinessTypes.WebDevelopmentAgency);
            Assert.Equal("ba:businesstype_graphicdesigner", BusinessTypes.GraphicsDesignAgency);
            Assert.Equal("ba:businesstype_travelagency", BusinessTypes.TravelAgency);
            Assert.Equal("ba:businesstype_recruitmentagency", BusinessTypes.RecruitmentAgency);
            Assert.Equal("ba:businesstype_nightclub", BusinessTypes.Nightclub);
            Assert.Equal("ba:businesstype_coffeeshop", BusinessTypes.CoffeeShop);
            Assert.Equal("ba:businesstype_fruitandvegetablestore", BusinessTypes.FruitAndVegetableStore);
            Assert.Equal("ba:businesstype_liquorstore", BusinessTypes.LiquorStore);
            Assert.Equal("ba:businesstype_clothingstore", BusinessTypes.ClothingStore);
            Assert.Equal("ba:businesstype_electronicsstore", BusinessTypes.ElectronicsStore);
            Assert.Equal("ba:businesstype_furniturestore", BusinessTypes.FurnitureStore);
            Assert.Equal("ba:businesstype_cardealership", BusinessTypes.CarDealership);
            Assert.Equal("ba:businesstype_eventplanningagency", BusinessTypes.EventPlanningAgency);
            Assert.Equal("ba:businesstype_wholesalestore", BusinessTypes.WholesaleStore);
            Assert.Equal("ba:businesstype_truckgarage", BusinessTypes.TruckGarage);
        }

        [Fact]
        public void Shared_aliases_match_BusinessTypes()
        {
            Assert.Equal(BusinessTypes.Warehouse, GameIds.BusinessWarehouse);
            Assert.Equal(BusinessTypes.Headquarters, GameIds.BusinessHeadquarters);
            Assert.Equal(BusinessTypes.Empty, BareLease.EmptyType);
        }

        [Fact]
        public void IsStarter_matches_the_four_supported_starter_types()
        {
            Assert.True(BusinessTypes.IsStarter(BusinessTypes.GiftShop));
            Assert.True(BusinessTypes.IsStarter(BusinessTypes.Florist));
            Assert.True(BusinessTypes.IsStarter(BusinessTypes.FastFoodRestaurant));
            Assert.True(BusinessTypes.IsStarter(BusinessTypes.Gym));
            Assert.False(BusinessTypes.IsStarter(BusinessTypes.Hairdresser));
            Assert.False(BusinessTypes.IsStarter(BusinessTypes.LawFirm));
            Assert.False(BusinessTypes.IsStarter(BusinessTypes.Empty));
            Assert.False(BusinessTypes.IsStarter(null));
        }

        [Fact]
        public void Graphic_designer_id_matches_vanilla_and_feeds_office_modes()
        {
            // Chain: vanilla graphicdesigner → BusinessTypes → Modes.Of → StoreFamily.For
            Assert.Equal("ba:businesstype_graphicdesigner", BusinessTypes.GraphicsDesignAgency);
            Assert.NotEqual("ba:businesstype_graphicsdesignagency", BusinessTypes.GraphicsDesignAgency);
            var mode = Modes.Of(BusinessTypes.GraphicsDesignAgency);
            Assert.Equal(BusinessMode.Workstation, mode);
            Assert.Equal("office", StoreFamily.For(BusinessTypes.GraphicsDesignAgency));
            Assert.Equal("GraphicDesigner", Modes.FitOut(BusinessTypes.GraphicsDesignAgency));
            var quote = Modes.Standard(BusinessTypes.GraphicsDesignAgency);
            Assert.Equal("ba:itemname_hourlygraphicdesignerfee", quote.Item);
        }

        [Fact]
        public void Chain_BusinessTypes_feeds_Starter_Modes_StoreFamily_and_Open()
        {
            // Chain: BusinessTypes -> Starter.Catalog -> Modes.Of -> StoreFamily.For -> Open.StageOneType
            var catalog = Starter.Catalog();
            Assert.Contains(catalog, o => o.BusinessType == BusinessTypes.Gym);
            Assert.Contains(catalog, o => o.BusinessType == BusinessTypes.GiftShop);
            Assert.Contains(catalog, o => o.BusinessType == BusinessTypes.Florist);
            Assert.Contains(catalog, o => o.BusinessType == BusinessTypes.FastFoodRestaurant);

            foreach (var offer in catalog)
            {
                Assert.True(BusinessTypes.IsStarter(offer.BusinessType));
                Assert.True(Open.StageOneType(offer.BusinessType));
                var mode = Modes.Of(offer.BusinessType);
                var family = StoreFamily.For(offer.BusinessType);

                Assert.NotNull(family);
                if (offer.BusinessType == BusinessTypes.Gym)
                {
                    Assert.Equal(BusinessMode.Workstation, mode);
                    Assert.Equal("service", family);
                }
                else
                {
                    Assert.Equal(BusinessMode.Retail, mode);
                }
            }
        }
    }
}
