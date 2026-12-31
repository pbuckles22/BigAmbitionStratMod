namespace ChaoticCEO
{
    /// <summary>
    /// Which lots a business can rent. This is the game's own "for rent" rule, copied from
    /// CityMapFilters.ApplyFilters (Voodoo Maps): AvailableForRent, not rented by the player,
    /// and the building type the filter shows. The live caller gets the wanted building type from
    /// the game: Helpers.BusinessTypeHelper.GetSuitableBuildingType(businessTypeName).
    /// Pure: no game types, so headless tests can call it.
    /// </summary>
    public static class StoreLot
    {
        public static bool IsRentable(
            bool availableForRent,
            bool rentedByPlayer,
            string? lotBuildingType,
            string? wantedBuildingType)
        {
            if (!availableForRent || rentedByPlayer)
            {
                return false;
            }

            if (string.IsNullOrEmpty(lotBuildingType) || string.IsNullOrEmpty(wantedBuildingType))
            {
                return false;
            }

            return lotBuildingType == wantedBuildingType;
        }
    }
}
