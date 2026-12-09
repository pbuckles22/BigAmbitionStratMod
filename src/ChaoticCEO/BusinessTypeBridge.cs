using Helpers;

namespace ChaoticCEO
{
    // 19.3.1 pilot. The building type the game assigns to a business type.
    // Vanilla: Helpers.BusinessTypeHelper.GetSuitableBuildingType (.decompiled/BigAmbitions/Helpers/BusinessTypeHelper.cs).
    // Unknown names fall back to the game's own "ba:buildingtype_special".
    public static class BusinessTypeBridge
    {
        public static string SuitableBuildingType(string? businessTypeName)
        {
            return BusinessTypeHelper.GetSuitableBuildingType(businessTypeName ?? "");
        }
    }
}
