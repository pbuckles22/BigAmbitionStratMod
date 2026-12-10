using System.Collections.Generic;
using Xunit;

namespace ChaoticCEO.Tests
{
    public class StageAndStandConstantsTests
    {
        [Fact]
        public void Stage_NamedConstants_LockCanonicalNumbers()
        {
            Assert.Equal(1, Stage.Starter);
            Assert.Equal(2, Stage.Scale);
            Assert.Equal(3, Stage.Warehouse);
            Assert.Equal(4, Stage.Endgame);
        }

        [Fact]
        public void Wholesaler_StandConstants_LockCanonicalCounts()
        {
            Assert.Equal(1, Wholesaler.PaperBagStands);
            Assert.Equal(2, Wholesaler.DefaultRetailStands);
            Assert.Equal(1, Wholesaler.SingleStandCount);
        }

        [Fact]
        public void Chain_StageDecide_To_OpenDecide_To_LayoutDecide()
        {
            // Chain: Stage.Decide -> Open.Decide -> Layout.Decide
            var starterStage = Stage.Decide(
                day: 1,
                cash: 15000m,
                goodsStores: 0,
                suppliedStores: 0,
                warehouses: 0,
                emptySlots: 0,
                plans: 0);
            Assert.Equal(Stage.Starter, starterStage);

            var starterCandidate = new OpenCandidate(
                BusinessTypes.GiftShop,
                "goods",
                dailyProfit: 1000m,
                wholesalerSells: true,
                family: "gift",
                ownedOfFamily: 0,
                familyHasWarehouse: false);
            var starterOpen = Open.Decide(starterStage, new[] { starterCandidate }, 0m);
            Assert.Equal(BusinessTypes.GiftShop, starterOpen.Type);

            var owned = new[]
            {
                new OwnedLayout(BusinessTypes.GiftShop, "A1", "GoldenGift", score: 100)
            };
            var starters = new[]
            {
                new StarterOffer(BusinessTypes.GiftShop, "GiftShopWholesalers", 5000m)
            };

            var starterLayout = Layout.Decide(starterStage, starterOpen.Type, "A1", owned, starters);
            Assert.Equal("GiftShopWholesalers", starterLayout.Blueprint);

            var scaleStage = Stage.Decide(
                day: 30,
                cash: Stage.Stage2Cash,
                goodsStores: Stage.Stage2Stores,
                suppliedStores: 0,
                warehouses: 0,
                emptySlots: 0,
                plans: 0);
            Assert.Equal(Stage.Scale, scaleStage);

            var scaleLayout = Layout.Decide(scaleStage, starterOpen.Type, "A1", owned, starters);
            Assert.Equal("GoldenGift", scaleLayout.Blueprint);

            var warehouseStage = Stage.Decide(
                day: 60,
                cash: Stage.Stage2Cash,
                goodsStores: Stage.Stage3Supplied,
                suppliedStores: Stage.Stage3Supplied,
                warehouses: 1,
                emptySlots: 0,
                plans: 1);
            Assert.Equal(Stage.Warehouse, warehouseStage);

            var blockedWithoutWarehouse = new OpenCandidate(
                BusinessTypes.GiftShop,
                "goods",
                dailyProfit: 1000m,
                wholesalerSells: true,
                family: "gift",
                ownedOfFamily: 1,
                familyHasWarehouse: false);
            var blockedOpen = Open.Decide(warehouseStage, new[] { blockedWithoutWarehouse }, 0m);
            Assert.Equal("", blockedOpen.Type);
        }

        [Fact]
        public void Chain_Wholesaler_RetailStands_To_StandFloor()
        {
            // Chain: Wholesaler.RetailStands -> Wholesaler.StandFloor
            var bagStands = Wholesaler.RetailStands(Wholesaler.PaperBag);
            Assert.Equal(Wholesaler.PaperBagStands, bagStands);
            Assert.Equal(0, Wholesaler.StandFloor(bagStands));

            var retailStands = Wholesaler.RetailStands("ba:itemname_cheapgift");
            Assert.Equal(Wholesaler.DefaultRetailStands, retailStands);
            Assert.Equal(Wholesaler.DefaultRetailStands * Wholesaler.StandCap, Wholesaler.StandFloor(retailStands));
        }
    }
}
