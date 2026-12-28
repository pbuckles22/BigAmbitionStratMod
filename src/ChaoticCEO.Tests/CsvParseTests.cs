using System;
using System.IO;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class CsvParseTests
{
    private const string ClothingHub = "Clothingstore Hub 7 12th Street, Lower Manhattan";
    private const string ImportHub = "Import Hub 11 23rd Street, Industry City";
    private const string Flagship = "ba:street_fifthavenue 57";
    private const string Bags = "ba:itemname_paperbag";
    private const string Female = "ba:itemname_classiccheapfemaleclothing";

    [Fact]
    public void RouteDump_quotes_hub_names_that_contain_commas()
    {
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ClothingHub, Flagship, Bags, null, "") },
            new[] { new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Female, 79) });

        var routes = LoadLog.ReadAllText(RouteDump.RoutesPath(dir.Path)).Replace("\r\n", "\n");
        var holds = LoadLog.ReadAllText(RouteDump.WarehousesPath(dir.Path)).Replace("\r\n", "\n");
        Assert.Contains("\"" + ClothingHub + "\"", routes);
        Assert.Contains("\"" + ClothingHub + "\"", holds);
        Assert.DoesNotContain("\n" + ClothingHub + ",", routes);
        Assert.DoesNotContain("\n" + ClothingHub + ",", holds);
    }

    [Fact]
    public void Supply_stock_reads_quoted_comma_hub_hold()
    {
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.WarehousesPath(dir.Path),
            "warehouse,street,number,item,amount\n"
            + "\"" + ClothingHub + "\",ba:street_twelfthstreet,7," + Female + ",79\n");

        var hold = Assert.Single(Supply.Stock(RouteDump.WarehousesPath(dir.Path)));
        Assert.Equal(ClothingHub, hold.Warehouse);
        Assert.Equal("ba:street_twelfthstreet", hold.Street);
        Assert.Equal(7, hold.Number);
        Assert.Equal(Female, hold.Item);
        Assert.Equal(79, hold.Amount);
    }

    [Fact]
    public void Supply_stock_repairs_live_unquoted_clothing_hub_hold()
    {
        // Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1645 warehouses.csv.
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.WarehousesPath(dir.Path),
            "warehouse,street,number,item,amount\n"
            + ClothingHub + ",ba:street_twelfthstreet,7," + Female + ",79\n");

        var hold = Assert.Single(Supply.Stock(RouteDump.WarehousesPath(dir.Path)));
        Assert.Equal(ClothingHub, hold.Warehouse);
        Assert.Equal(79, hold.Amount);
        Assert.Equal(Female, hold.Item);
    }

    [Fact]
    public void Supply_stops_repair_live_unquoted_import_hub_paperbag_route()
    {
        // Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1645 routes.csv.
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.RoutesPath(dir.Path),
            "warehouse,destination,item,day,truck\n"
            + ImportHub + "," + Flagship + "," + Bags + ",,\n");

        var stop = Assert.Single(Supply.Stops(RouteDump.RoutesPath(dir.Path)));
        Assert.Equal(ImportHub, stop.Warehouse);
        Assert.Equal(Flagship, stop.Destination);
        Assert.Equal(Bags, stop.Item);
        Assert.Null(stop.Day);
    }

    [Fact]
    public void Logistics_from_routes_keeps_comma_hub_name()
    {
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.RoutesPath(dir.Path),
            "warehouse,destination,item,day,truck\n"
            + ImportHub + "," + Flagship + "," + Female + ",,\n");
        File.WriteAllText(
            RouteDump.WarehousesPath(dir.Path),
            "warehouse,street,number,item,amount\n"
            + ImportHub + ",ba:street_twentythirdstreet,11," + Female + ",40\n");

        var review = Logistics.FromRoutes(
            Array.Empty<CloseScoreLine>(),
            new ApiNote(
                "3682",
                "Helpers.BusinessHelper.ShutdownBusiness",
                "BizManPresentation.SendBuyBuildingOffer",
                "Buildings.Office.Headquarters.PricingManagerPlan.SetPrice",
                "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination"),
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path));

        var service = Assert.Single(review.Services);
        Assert.Equal(ImportHub, service.Warehouse);
        Assert.Equal(Flagship, service.Destination);
        Assert.Equal(Female, service.Item);
    }

    [Fact]
    public void Advisor_family_mix_keeps_comma_hub_hold()
    {
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.WarehousesPath(dir.Path),
            "warehouse,street,number,item,amount\n"
            + ClothingHub + ",ba:street_twelfthstreet,7," + Female + ",79\n"
            + ClothingHub + ",ba:street_twelfthstreet,7,ba:itemname_sodacan,9\n");

        var mix = Assert.Single(Advisor.WarehouseFamilyMixFile(RouteDump.WarehousesPath(dir.Path)));
        Assert.Equal(ClothingHub, mix.Warehouse);
    }

    [Fact]
    public void Chain_quoted_hub_csv_then_supply_names_clothing_hub_for_paperbag()
    {
        // Chain: RouteDump write → quoted hub row → Supply names the clothing hub.
        // Winner when the hub name contains a comma: Clothingstore Hub, not a blank warehouse.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            Array.Empty<DeliveryStop>(),
            new[] { new WarehouseHold(ClothingHub, "ba:street_twelfthstreet", 7, Bags, 564) });

        var list = Supply.FromDump(
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path),
            new[] { new GoodsNeed(Flagship, Bags) },
            Array.Empty<DailyUnits>());

        var gap = Assert.Single(list.Unsupplied);
        Assert.Equal(Flagship, gap.Store);
        Assert.Equal(Bags, gap.Item);
        Assert.Equal(ClothingHub, gap.Warehouse);
        Assert.Equal("noplan", gap.Reason);
        Assert.NotEqual("", gap.Warehouse);
    }

    [Fact]
    public void CsvParse_harvest_live_1_25_29_clothing_hub_paperbag_forecast_blank_warehouse()
    {
        // Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1645.
        // supply.forecast logged warehouse= for flagship paper bags after
        // store.connected named Clothingstore Hub.
        var forecast = "supply.forecast version=1.25.30 day=71 store=ba:street_fifthavenue 57 warehouse= item=ba:itemname_paperbag reason=noplan buffer=672";
        var connected = "store.connected version=1.25.30 day=69 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=564";
        Assert.Contains("warehouse= item=ba:itemname_paperbag", forecast);
        Assert.Contains(ClothingHub, connected);
        Assert.Contains("reason=noplan", forecast);
    }

    [Fact]
    public void Supply_stops_read_quoted_comma_hub_route()
    {
        using var dir = new TempDump();
        File.WriteAllText(
            RouteDump.RoutesPath(dir.Path),
            "warehouse,destination,item,day,truck\n"
            + "\"" + ImportHub + "\"," + Flagship + "," + Bags + ",,\n");

        var stop = Assert.Single(Supply.Stops(RouteDump.RoutesPath(dir.Path)));
        Assert.Equal(ImportHub, stop.Warehouse);
        Assert.Equal(Flagship, stop.Destination);
        Assert.Equal(Bags, stop.Item);
    }

    [Fact]
    public void Chain_quoted_hub_csv_then_logistics_serves_flagship_from_import_hub()
    {
        // Chain: RouteDump write → quoted hub row → Logistics names the import hub.
        // Winner when the hub name contains a comma: Import Hub, not a shifted street.
        using var dir = new TempDump();
        RouteDump.Write(
            dir.Path,
            new[] { new DeliveryStop(ImportHub, Flagship, Female, null, "") },
            new[] { new WarehouseHold(ImportHub, "ba:street_twentythirdstreet", 11, Female, 40) });

        var review = Logistics.FromRoutes(
            Array.Empty<CloseScoreLine>(),
            new ApiNote(
                "3682",
                "Helpers.BusinessHelper.ShutdownBusiness",
                "BizManPresentation.SendBuyBuildingOffer",
                "Buildings.Office.Headquarters.PricingManagerPlan.SetPrice",
                "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination"),
            RouteDump.RoutesPath(dir.Path),
            RouteDump.WarehousesPath(dir.Path));

        var service = Assert.Single(review.Services);
        Assert.Equal(ImportHub, service.Warehouse);
        Assert.Equal(Flagship, service.Destination);
        Assert.Equal(Female, service.Item);
    }

    private sealed class TempDump : IDisposable
    {
        public TempDump()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-csv").FullName;
            Directory.CreateDirectory(System.IO.Path.Combine(Path, "ChaoticCEO"));
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
