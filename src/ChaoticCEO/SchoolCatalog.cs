namespace ChaoticCEO
{
    // 10.5e.1. Build 3682 DiplomaName has no Warehouse/Import value.
    // Warehouse rent is courseRequired Undefined. 10.6a.2 enrolls Product Manufacturing before Factory rent.
    public static class SchoolCatalog
    {
        public const string WarehouseCourseRequired = "";

        public const string FactoryCourseSlug = "product-manufacturing";

        public static readonly string[] SchoolDiplomas =
        {
            "BasicHr",
            "MarketDemands",
            "Headquarters",
            "OfficeBusinesses",
            "ProductManufacturing",
        };

        public static string RequiredBeforeWarehouse()
        {
            return WarehouseCourseRequired;
        }

        public static bool EnrollsWarehouseImport()
        {
            return CourseTake.Diploma("warehouse-import").Length > 0;
        }
    }
}
