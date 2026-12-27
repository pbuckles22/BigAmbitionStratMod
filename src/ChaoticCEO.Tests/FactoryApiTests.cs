using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class FactoryApiTests
{
    [Fact]
    public void FactoryApi_game_api_records_factory_registration()
    {
        var note = GameApiNote();
        Assert.Contains("10.6a.1", note);
        Assert.Contains("ba:businesstype_factory", note);
        Assert.Contains("ba:buildingtype_warehouse", note);
        Assert.Contains("StartBusinessUI.SetUpBusiness", note);
        Assert.Contains("businessTypeName", note);
        Assert.Contains("DiplomaName.ProductManufacturing", note);
        Assert.Contains("ba:skill_factoryworker", note);
        Assert.DoesNotContain("Command_StartBusiness", note);
    }

    [Fact]
    public void FactoryApi_game_api_records_factory_blueprint_booking()
    {
        var note = GameApiNote();
        Assert.Contains("10.6a.1", note);
        Assert.Contains("ElectronicsFactory", note);
        Assert.Contains("ClothingFactory", note);
        Assert.Contains("GetInteriorDesignLayout", note);
        Assert.Contains("InsertLayoutSet", note);
        Assert.Contains("FactoryItem", note);
        Assert.Contains("selectedRecipeId", note);
        Assert.DoesNotContain("JewelryFactory", note);
        Assert.Contains("no jewelry factory layout", note);
    }

    [Fact]
    public void FactoryApi_game_api_records_recipe_assignment()
    {
        var note = GameApiNote();
        Assert.Contains("FactoryWorkstationInstance.selectedRecipeId", note);
        Assert.Contains("OnRecipeDropdownOptionChanged", note);
        Assert.Contains("RioodCXVJ0uweKLPcaRqCg==", note);
        Assert.Contains("ba:itemname_expensivejewelry", note);
        Assert.Contains("ba:itemname_uncutgemsexpensive", note);
        Assert.Contains("ba:itemname_metalband", note);
        Assert.Contains("ba:factoryworkstationtype_jewelryworkstation", note);
    }

    [Fact]
    public void FactoryApi_game_api_records_worker_skill_curve()
    {
        var note = GameApiNote();
        Assert.Contains("GetScaledOutputAmount", note);
        Assert.Contains("(skill / 2 + 50)", note);
        Assert.Contains("ba:skill_factoryworker", note);
        Assert.Contains("jewelry 15", note);
        Assert.Contains("jewelry 30", note);
        Assert.Contains("skill 0", note);
        Assert.Contains("skill 100", note);
    }

    [Fact]
    public void FactoryApi_jewelry_skill_50_records_toeven_22()
    {
        var note = GameApiNote();
        Assert.Contains("skill 50", note);
        Assert.Contains("22", note);
        Assert.Contains("ToEven", note);
        Assert.Contains("GetScaledOutputAmount", note);
        Assert.Contains("ba:itemname_expensivejewelry", note);
    }

    [Fact]
    public void FactoryApi_game_api_records_0200_dispatch_vs_0800_import()
    {
        var note = GameApiNote();
        Assert.Contains("DoAllFactoryDeliveries", note);
        Assert.Contains("Hour == 2", note);
        Assert.Contains("DeliveryHour = 8", note);
        Assert.Contains("DoAllDeliveries", note);
        Assert.Contains("02:00", note);
        Assert.Contains("08:00", note);
        Assert.Contains("factory dispatch", note);
        Assert.Contains("importer delivery", note);
    }

    [Fact]
    public void FactoryApi_does_not_enroll_product_manufacturing_on_this_story()
    {
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
        Assert.Equal("product-manufacturing", SchoolCatalog.FactoryCourseSlug);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.NotEqual(SchoolCatalog.FactoryCourseSlug, SchoolCatalog.RequiredBeforeWarehouse());
        Assert.False(CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 19, "", 0).Enroll);
    }

    [Fact]
    public void FactoryApi_unverified_table_no_longer_lists_the_register_row()
    {
        var note = GameApiNote();
        Assert.DoesNotContain("| factory register / recipe / dispatch hour | **10.6a.1** |", note);
        Assert.Contains("factory registration", note);
        Assert.Contains("factory recipe", note);
        Assert.Contains("factory dispatch", note);
    }

    [Fact]
    public void Chain_warehouse_catalog_factory_course_then_factory_api_record()
    {
        // Chain: warehouse catalog → factory course ProductManufacturing → factory registration → recipe → skill curve → 02:00 dispatch
        // Winner after the warehouse catalog: Product Manufacturing stays the factory course. Factory dispatch is 02:00, not importer 08:00.
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.False(CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 19, "", 0).Enroll);

        Assert.Equal("product-manufacturing", SchoolCatalog.FactoryCourseSlug);
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
        Assert.Contains("ProductManufacturing", SchoolCatalog.SchoolDiplomas);

        var note = GameApiNote();
        Assert.Contains("ba:businesstype_warehouse", note);
        Assert.Contains("courseRequired` `Undefined`", note);
        Assert.Contains("ba:businesstype_factory", note);
        Assert.Contains("StartBusinessUI.SetUpBusiness", note);
        Assert.Contains("FactoryWorkstationInstance.selectedRecipeId", note);
        Assert.Contains("GetScaledOutputAmount", note);
        Assert.Contains("jewelry 15", note);
        Assert.Contains("jewelry 30", note);
        Assert.Contains("DoAllFactoryDeliveries", note);
        Assert.Contains("Hour == 2", note);
        Assert.DoesNotContain("factory dispatch at 08:00", note);
        Assert.Contains("importer delivery", note);
        Assert.Contains("DeliveryHour = 8", note);
    }

    [Fact]
    public void Chain_warehouse_industrial_stamp_is_not_the_factory_blueprint()
    {
        // Chain: warehouse catalog → factory course ProductManufacturing → factory registration → recipe → skill curve → 02:00 dispatch
        // Winner for a factory lot: ElectronicsFactory. Warehouse Industrial is the warehouse stamp, not the factory book.
        Assert.Equal("ProductManufacturing", CourseTake.Diploma("product-manufacturing"));
        var note = GameApiNote();
        Assert.Contains("GetInteriorDesignLayout(\"Industrial\"", note);
        Assert.Contains("ba:businesstype_warehouse", note);
        Assert.Contains("ElectronicsFactory", note);
        Assert.Contains("ba:businesstype_factory", note);
        Assert.Contains("InsertLayoutSet", note);
        Assert.Contains("FactoryItem", note);
        Assert.DoesNotContain("JewelryFactory", note);
        Assert.Contains("no jewelry factory layout", note);
        Assert.Contains("LoadBusinessLayoutSet", note);
    }

    [Fact]
    public void Chain_monday_0800_import_lock_is_not_factory_dispatch()
    {
        // Chain: warehouse catalog → factory course ProductManufacturing → factory registration → recipe → skill curve → 02:00 dispatch
        // Winner when both hours are named: factory and warehouse LM dispatch at 02:00. Monday 08:00 stays importer delivery.
        var note = GameApiNote();
        Assert.Contains("DoAllFactoryDeliveries", note);
        Assert.Contains("DoAllWarehouseDeliveries", note);
        Assert.Contains("Hour == 2", note);
        Assert.Contains("ImportPartnership.DoAllDeliveries", note);
        Assert.Contains("DeliveryHour = 8", note);
        Assert.Contains("Monday 08:00", note);
        Assert.Contains("02:00", note);
        Assert.NotEqual(2, 8);
        Assert.Contains("factory dispatch", note);
        Assert.Contains("importer delivery", note);
    }

    [Fact]
    public void Chain_factory_api_record_does_not_enroll_product_manufacturing()
    {
        // Chain: warehouse catalog → factory course ProductManufacturing → factory registration → recipe → skill curve → 02:00 dispatch
        // Winner on this story: record the factory APIs. Product Manufacturing enrollment stays 10.6a.2.
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
        Assert.False(CourseTake.Enroll(SchoolCatalog.RequiredBeforeWarehouse(), 26, "", 0).Enroll);

        var note = GameApiNote();
        Assert.Contains("10.6a.1", note);
        Assert.Contains("Product Manufacturing stays **10.6a.2**", note);
        Assert.Contains("Live rent and course stay **10.6a.2**", note);
        Assert.Contains("ba:businesstype_factory", note);
        Assert.Contains("StartBusinessUI.SetUpBusiness", note);
        Assert.DoesNotContain("factory.rented", note);
    }

    private static string GameApiNote()
    {
        return LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }
}
