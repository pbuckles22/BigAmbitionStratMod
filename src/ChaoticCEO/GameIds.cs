namespace ChaoticCEO
{
    /// <summary>
    /// Canonical game IDs and shared constants centralized from duplicate literals across the mod.
    /// Pure (no Unity or BigAmbitions references) so Tier 1 headless tests can lock every copy.
    /// </summary>
    public static class GameIds
    {
        public const string BusinessWarehouse = BusinessTypes.Warehouse;

        public const string BusinessFactory = BusinessTypes.Factory;

        public const string BusinessHeadquarters = BusinessTypes.Headquarters;

        public const string EventItemCargoChanged = "ba:gameevent_itemcargochanged";

        public const string EventNewDeliveryContract = "ba:gameevent_newdeliverycontract";

        public const string EventNewLoan = "ba:gameevent_newloan";

        public const string EventNewMarketing = "ba:gameevent_newmarketing";

        public const string SkillCleaning = "ba:skill_cleaning";

        public const string SkillLawyer = OfficeLeap.LawyerSkill;

        public const string HamptonStreet = "ba:street_seventhavenue";

        public const int HamptonNumber = 13;

        public const int StorageFurniturePrice = 1200;
    }
}
