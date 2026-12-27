using System.Collections.Generic;
using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class GameIdsTests
    {
        [Fact]
        public void GameIds_canonical_values_match_vanilla_strings_and_numbers()
        {
            Assert.Equal("ba:businesstype_warehouse", GameIds.BusinessWarehouse);
            Assert.Equal("ba:businesstype_factory", GameIds.BusinessFactory);
            Assert.Equal("ba:businesstype_headquarters", GameIds.BusinessHeadquarters);
            Assert.Equal("ba:gameevent_itemcargochanged", GameIds.EventItemCargoChanged);
            Assert.Equal("ba:skill_cleaning", GameIds.SkillCleaning);
            Assert.Equal("ba:street_seventhavenue", GameIds.HamptonStreet);
            Assert.Equal(13, GameIds.HamptonNumber);
            Assert.Equal(1200, GameIds.StorageFurniturePrice);
        }

        [Fact]
        public void Storage_price_and_hampton_address_copies_match_GameIds()
        {
            Assert.Equal(GameIds.StorageFurniturePrice, StorageShelf.Price);
            Assert.Equal(GameIds.StorageFurniturePrice, StorageRack.Price);
            Assert.Equal(GameIds.StorageFurniturePrice, GoodsReconcile.FurniturePrice);

            Assert.Equal(GameIds.HamptonStreet, StorageShelf.HamptonStreet);
            Assert.Equal(GameIds.HamptonNumber, StorageShelf.HamptonNumber);
            Assert.Equal(GameIds.HamptonStreet, StorageRack.HamptonStreet);
            Assert.Equal(GameIds.HamptonNumber, StorageRack.HamptonNumber);
        }

        [Fact]
        public void Cleaner_skill_copies_match_GameIds()
        {
            Assert.Equal(GameIds.SkillCleaning, StoreOps.CleanerSkill);
            Assert.Equal(GameIds.SkillCleaning, Cleaner.Skill);
        }

        [Fact]
        public void Chain_GameIds_feeds_storage_rack_order_and_close_decision()
        {
            // Chain: GameIds -> StorageRack.Order -> Close.Decide
            var api = new ApiNote(
                "",
                "",
                "",
                "",
                "",
                "",
                new Dictionary<string, string> { { "storage rack", "Test.Order" } });
            var pick = StorageRack.Order(
                street: "ba:street_seventhavenue",
                number: 22,
                target: 400,
                fixtureCap: 100,
                spendRoom: 5000m,
                pending: false,
                floorRoom: true,
                api: api);

            Assert.NotNull(pick);
            Assert.Equal(GameIds.HamptonStreet, pick.FromStreet);
            Assert.Equal(GameIds.HamptonNumber, pick.FromNumber);
            Assert.Equal(GameIds.StorageFurniturePrice, pick.Price);

            var whClose = Close.Decide(GameIds.BusinessWarehouse, 10, 10, 0, true, true);
            var hqClose = Close.Decide(GameIds.BusinessHeadquarters, 10, 10, 0, true, true);
            Assert.Equal(ClosePick.None().Action, whClose.Action);
            Assert.Equal(ClosePick.None().Action, hqClose.Action);
        }
    }
}
