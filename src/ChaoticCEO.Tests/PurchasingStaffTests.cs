using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class PurchasingStaffTests
{
    private const string HqStreet = "ba:street_thirdavenue";
    private const int HqNumber = 12;
    private const string HqAddress = "ba:street_thirdavenue 12";
    private const string Pier = "ba:street_pier";

    [Fact]
    public void PurchasingStaff_uses_workforce_skill_and_one_agent_per_importer()
    {
        Assert.Equal("ba:skill_purchasingagent", PurchasingStaff.Skill);
        Assert.True(AgencyHire.HqRole(PurchasingStaff.Skill));
        Assert.True(AgencyHire.UsesWorkforce(PurchasingStaff.Skill));
        Assert.Equal(20f, AgencyHire.SkillFloor(PurchasingStaff.Skill));
        Assert.Equal("Helpers.EmployeeHelper.HireCandidate", PurchasingStaff.HireCall);
        Assert.Equal("Entities.ImportPartnership", PurchasingStaff.BindCall);
        Assert.Equal("ba:street_pier", PurchasingStaff.PierStreet);
        Assert.False(PurchasingStaff.WritesOrder);
        Assert.Equal(
            "UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder",
            GameApi.Live().Call("importer order"));
        Assert.NotEqual(PurchasingStaff.BindCall, GameApi.Live().Call("importer order"));
    }

    [Fact]
    public void Family_reads_the_live_goods_store_and_ignores_gyms_and_offices()
    {
        Assert.Equal("food", PurchasingStaff.Family(new[] { BusinessTypes.Gym, BusinessTypes.FastFoodRestaurant }));
        Assert.Equal("durables", PurchasingStaff.Family(new[] { BusinessTypes.LawFirm, BusinessTypes.ClothingStore }));
        Assert.Equal("specialty", PurchasingStaff.Family(new[] { BusinessTypes.GiftShop }));
        Assert.Equal("", PurchasingStaff.Family(new[] { BusinessTypes.Gym, BusinessTypes.LawFirm }));
        Assert.Equal("food", StoreFamily.For(BusinessTypes.CoffeeShop));
        Assert.Equal("durables", Advisor.CargoFamily("ba:itemname_headphones01"));
        Assert.Equal("food", Advisor.CargoFamily("ba:itemname_sodacan"));
        Assert.Equal("specialty", Advisor.CargoFamily("ba:itemname_cheapgift"));
    }

    [Fact]
    public void HoldSteady_skips_the_catalog_after_retail_importers_are_bound()
    {
        Assert.True(PurchasingStaff.HoldSteady(retailReady: true, unseated: false));
        Assert.False(PurchasingStaff.HoldSteady(retailReady: true, unseated: true));
        Assert.False(PurchasingStaff.HoldSteady(retailReady: false, unseated: false));
        Assert.True(PurchasingStaff.CatalogDue(21, cachedDay: 0));
        Assert.False(PurchasingStaff.CatalogDue(21, cachedDay: 21));
        Assert.True(PurchasingStaff.CatalogDue(22, cachedDay: 21));
    }

    [Fact]
    public void Decide_holds_until_the_warehouse_hq_and_hr_are_ready()
    {
        var person = Candidate();
        var importers = RetailImporters();
        Assert.Equal(PurchasingStep.None, Decide(warehouseOwned: false, person: person, importers: importers).Step);
        Assert.Equal(PurchasingStep.None, Decide(hqFitted: false, person: person, importers: importers).Step);
        Assert.Equal(PurchasingStep.None, Decide(hrReady: false, person: person, importers: importers).Step);
        Assert.Equal(PurchasingStep.Hire, Decide(person: person, importers: importers).Step);
    }

    [Fact]
    public void Decide_orders_then_hires_then_binds_one_importer()
    {
        var importers = RetailImporters();
        var order = Decide(person: null, importers: importers, family: "food");
        Assert.Equal(PurchasingStep.Order, order.Step);
        Assert.Equal(Pier, order.ImportStreet);
        Assert.Equal(1, order.ImportNumber);
        Assert.Equal("", order.EmployeeId);

        var hire = Decide(person: Candidate("pa-1", 22f), importers: importers, family: "food");
        Assert.Equal(PurchasingStep.Hire, hire.Step);
        Assert.Equal("pa-1", hire.EmployeeId);
        Assert.Contains("pa.hired", hire.HiredLine);
        Assert.Contains("employee=pa-1", hire.HiredLine);
        Assert.Contains("skill=22", hire.HiredLine);
        Assert.Contains(PurchasingStaff.HireCall, hire.HiredLine);

        var bind = Decide(
            person: Seated("pa-1", 22f),
            importers: importers,
            family: "food");
        Assert.Equal(PurchasingStep.Bind, bind.Step);
        Assert.Equal("pa-1", bind.EmployeeId);
        Assert.Equal(1, bind.ImportNumber);
        Assert.Contains("importer.bound", bind.BoundLine);
        Assert.Contains("employee=pa-1", bind.BoundLine);
        Assert.Contains("street=" + Pier, bind.BoundLine);
        Assert.Contains("number=1", bind.BoundLine);
        Assert.Contains("hq=" + HqAddress, bind.BoundLine);
        Assert.Contains(PurchasingStaff.BindCall, bind.BoundLine);
        Assert.DoesNotContain("StartOrder", bind.BoundLine);
        Assert.False(bind.WritesOrder);
    }

    [Fact]
    public void Decide_food_family_picks_the_food_importer_over_a_durables_importer()
    {
        // Winner: pier 1 Jet Cargo (food) over pier 4 Bluestone (durables).
        var pick = Decide(
            person: Seated("pa-1"),
            family: "food",
            importers: new[]
            {
                Importer(4, raw: false, "durables", "specialty"),
                Importer(1, raw: false, "food"),
            });
        Assert.Equal(PurchasingStep.Bind, pick.Step);
        Assert.Equal(1, pick.ImportNumber);
        Assert.NotEqual(4, pick.ImportNumber);
    }

    [Fact]
    public void Decide_skips_raw_materials_importers_until_factories()
    {
        var pick = Decide(
            person: Seated("pa-1"),
            family: "",
            importers: new[]
            {
                Importer(7, raw: true, "durables"),
                Importer(2, raw: false, "food", "specialty"),
            });
        Assert.Equal(2, pick.ImportNumber);
        Assert.NotEqual(7, pick.ImportNumber);
    }

    [Fact]
    public void Decide_binds_pier_7_after_the_jewelry_factory_is_fitted()
    {
        var pick = Decide(
            person: Seated("pa-5"),
            family: "food",
            importers: new[]
            {
                Importer(1, raw: false, "food"),
                Importer(7, raw: true, "durables"),
                Importer(6, raw: true, "food"),
            },
            binds: new[] { new PurchasingBind(Pier, 1, "pa-1") },
            factoryFitted: true);
        Assert.Equal(PurchasingStep.Bind, pick.Step);
        Assert.Equal(7, pick.ImportNumber);
        Assert.NotEqual(6, pick.ImportNumber);
        Assert.False(PurchasingStaff.HoldSteady(retailReady: true, unseated: false, factoryRawDue: true));
        Assert.True(PurchasingStaff.HoldSteady(retailReady: true, unseated: false, factoryRawDue: false));
    }

    [Fact]
    public void RetailReady_stays_true_when_only_raw_piers_remain()
    {
        Assert.True(PurchasingStaff.RetailReady(
            new[]
            {
                Importer(1, raw: false, "food"),
                Importer(7, raw: true, "durables"),
            },
            new[] { new PurchasingBind(Pier, 1, "pa-1") }));
        Assert.False(PurchasingStaff.FactoryRawReady(
            new[] { new PurchasingBind(Pier, 1, "pa-1") }));
        Assert.True(PurchasingStaff.FactoryRawReady(
            new[]
            {
                new PurchasingBind(Pier, 1, "pa-1"),
                new PurchasingBind(Pier, 7, "pa-5"),
            }));
    }

    [Fact]
    public void Decide_refuses_a_purchasing_agent_already_bound_to_another_importer()
    {
        var pick = Decide(
            person: Seated("pa-1"),
            family: "food",
            importers: RetailImporters(),
            binds: new[] { new PurchasingBind(Pier, 1, "pa-1") });
        Assert.Equal(PurchasingStep.Order, pick.Step);
        Assert.Equal(2, pick.ImportNumber);
        Assert.Equal("", pick.EmployeeId);
    }

    [Fact]
    public void Decide_fills_an_unassigned_partnership_before_opening_a_new_importer()
    {
        var pick = Decide(
            person: Seated("pa-2"),
            family: "food",
            importers: RetailImporters(),
            binds: new[] { new PurchasingBind(Pier, 1, "") });
        Assert.Equal(PurchasingStep.Bind, pick.Step);
        Assert.Equal("pa-2", pick.EmployeeId);
        Assert.Equal(1, pick.ImportNumber);
    }

    [Fact]
    public void Decide_seats_a_hired_agent_before_binding_the_importer()
    {
        var pick = Decide(
            person: new PurchasingPerson("pa-1", 22f, candidate: false, seated: false),
            family: "food",
            importers: RetailImporters());
        Assert.Equal(PurchasingStep.Hire, pick.Step);
        Assert.Equal("pa-1", pick.EmployeeId);
        Assert.Equal("", pick.BoundLine);
    }

    [Fact]
    public void Bound_is_true_only_when_a_partnership_has_an_agent_and_an_importer()
    {
        Assert.False(PurchasingStaff.ImporterBound(null));
        Assert.False(PurchasingStaff.ImporterBound(new[] { new PurchasingBind(Pier, 1, "") }));
        Assert.False(PurchasingStaff.ImporterBound(new[] { new PurchasingBind("", 0, "pa-1") }));
        Assert.True(PurchasingStaff.ImporterBound(new[] { new PurchasingBind(Pier, 1, "pa-1") }));
    }

    [Fact]
    public void PurchasingStaff_records_hire_seat_and_bind_once()
    {
        using var dir = new TempPa();
        var hired = PurchasingStaff.Hired(20, HqStreet, HqNumber, "pa-1", 22f, Pier, 1);
        var seated = PurchasingStaff.Seated(20, HqStreet, HqNumber, "pa-1", shift: true, "desk-1");
        var bound = PurchasingStaff.Bound(20, HqStreet, HqNumber, "pa-1", Pier, 1, HqAddress);
        Assert.Equal(hired, PurchasingStaff.Record(dir.Path, hired));
        Assert.Equal(hired, PurchasingStaff.Record(dir.Path, hired));
        PurchasingStaff.Record(dir.Path, seated);
        PurchasingStaff.Record(dir.Path, bound);
        var log = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.Path));
        Assert.Single(log, line => line.StartsWith("pa.hired "));
        Assert.Single(log, line => line.StartsWith("pa.seated "));
        Assert.Single(log, line => line.StartsWith("importer.bound "));
        Assert.Contains("shift=1", seated);
        Assert.Contains("item=desk-1", seated);
    }

    [Fact]
    public void PurchasingStaff_game_api_records_hire_seat_and_importer_bind()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.5f.1", note);
        Assert.Contains("ba:skill_purchasingagent", note);
        Assert.Contains("ImportPartnership", note);
        Assert.Contains("GetImportExportBuildingRegistrations", note);
        Assert.Contains("isRawMaterialsImporter", note);
        Assert.Contains("ba:itemname_computer", note);
        Assert.Contains("A bare desk is not a station", note);
        var live = GameApi.Live();
        Assert.Equal("Helpers.EmployeeHelper.HireCandidate", live.Call("hire"));
        Assert.Equal("Entities.ImportPartnership", live.Call("importer bind"));
        Assert.Equal(
            "Helpers.BuildingHelper.GetImportExportBuildingRegistrations",
            live.Call("importer list"));
        Assert.NotEqual(
            "UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder",
            live.Call("importer bind"));
    }

    [Fact]
    public void Chain_warehouse_family_seats_one_purchasing_agent_then_binds_the_importer()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer
        // Winner: food family binds pier 1. StartOrder stays 10.5f.3.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.Equal("gymcap", Where.ScoreLaterStore(
            new[] { OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50) },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym).Reason);
        Assert.Equal("", SchoolCatalog.RequiredBeforeWarehouse());
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.True(WarehouseRent.AfterOfficeCheckpoint(cp03Saved: true));
        Assert.True(WarehouseRent.Ready(cityReady: true, topBarReady: true));

        var pick = WarehouseRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m),
                Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 70m),
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m),
            },
            cash: 80_000m,
            reserve: Money.Reserve(500m));
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);

        Assert.True(WarehouseFit.ShouldFit(warehouseOwned: true, size: pick.Size, palletCount: 0));
        var placed = IndustrialI1Placed();
        Assert.Equal(42, WarehouseFit.PalletCount(placed));
        Assert.True(WarehouseFit.Fitted(pick.Size, WarehouseFit.PalletCount(placed)));

        Assert.True(VehicleTier.ShouldHire(warehouseFitted: true, hiredDrivers: 0, slots: pick.Bays));
        Assert.Equal(VehicleTier.Dash, VehicleTier.Pick(50f));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));
        Assert.True(VehicleTier.MorningDue(day: 21, lastCheckDay: 20));

        var family = PurchasingStaff.Family(new[]
        {
            BusinessTypes.Gym,
            BusinessTypes.LawFirm,
            BusinessTypes.FastFoodRestaurant,
        });
        Assert.Equal("food", family);
        Assert.Equal("food", StoreFamily.For(BusinessTypes.FastFoodRestaurant));

        Assert.True(AgencyHire.HqRole(PurchasingStaff.Skill));
        Assert.True(AgencyHire.UsesWorkforce(PurchasingStaff.Skill));
        var hire = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            Candidate("pa-1", 24f),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Hire, hire.Step);
        Assert.Equal("pa-1", hire.EmployeeId);

        var bind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            Seated("pa-1", 24f),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, bind.Step);
        Assert.Equal(Pier, bind.ImportStreet);
        Assert.Equal(1, bind.ImportNumber);
        Assert.Equal("pa-1", bind.EmployeeId);
        Assert.True(PurchasingStaff.ImporterBound(new[] { new PurchasingBind(bind.ImportStreet, bind.ImportNumber, bind.EmployeeId) }));
        Assert.False(PurchasingStaff.WritesOrder);
        Assert.DoesNotContain("StartOrder", bind.BoundLine);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_empty_family_after_the_office_checkpoint_still_binds_the_first_retail_importer()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer
        // Winner: cp_03 has gyms and a Law Firm, so family is empty and pier 1 still binds.
        WinRun.ClearPending();
        var owned = ThreeGyms();
        Assert.True(WarehouseRent.RetailPathStarted(
            gymCount: Where.GymCount(owned),
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));

        var family = PurchasingStaff.Family(new[] { BusinessTypes.Gym, BusinessTypes.LawFirm });
        Assert.Equal("", family);

        var bind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            Seated("pa-cp03", 20f),
            20,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, bind.Step);
        Assert.Equal(1, bind.ImportNumber);
        Assert.Equal("pa-cp03", bind.EmployeeId);
        Assert.True(PurchasingStaff.ImporterBound(new[]
        {
            new PurchasingBind(bind.ImportStreet, bind.ImportNumber, bind.EmployeeId),
        }));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_third_importer_needs_a_grown_computer_before_the_next_pa_seats()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer
        // Winner: pier 3 stays unbound while the only new HQ item is a bare officedesk1. The grown computer opens the seat.
        WinRun.ClearPending();
        Assert.True(WarehouseFit.Fitted("I1", 42));
        Assert.True(VehicleTier.ShouldSeat(
            vehicleReady: true,
            slotHasDriver: false,
            driverSkill: 50f,
            vehicleType: VehicleTier.Dash));

        var family = PurchasingStaff.Family(new[] { BusinessTypes.Gym, BusinessTypes.LawFirm });
        Assert.Equal("", family);
        var binds = new[]
        {
            new PurchasingBind(Pier, 1, "pa-1"),
            new PurchasingBind(Pier, 2, "pa-2"),
        };
        var next = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            binds,
            Candidate("pa-3", 23f),
            25,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Hire, next.Step);
        Assert.Equal(3, next.ImportNumber);
        Assert.False(PurchasingStaff.RetailReady(RetailImporters(), binds));

        var bare = new[]
        {
            new HrFixture("pa-1", "ba:itemname_computer", "", workstation: true, assignable: true),
            new HrFixture("pa-2", "ba:itemname_computer", "", workstation: true, assignable: true),
            new HrFixture("bare", "ba:itemname_officedesk1", "", workstation: true, assignable: false),
        };
        Assert.Equal("", HrStaff.OpenDesk(HrStaff.Stations(bare), new[] { "pa-1", "pa-2" }));

        var grown = new[]
        {
            bare[0],
            bare[1],
            bare[2],
            new HrFixture("grown", HrStaff.GrowComputer, "", workstation: true, assignable: true),
        };
        Assert.Equal("grown", HrStaff.OpenDesk(HrStaff.Stations(grown), new[] { "pa-1", "pa-2" }));

        var seated = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            binds,
            Seated("pa-3", 23f),
            25,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, seated.Step);
        Assert.Equal(3, seated.ImportNumber);
        Assert.True(PurchasingStaff.RetailReady(
            RetailImporters(),
            new[]
            {
                new PurchasingBind(Pier, 1, "pa-1"),
                new PurchasingBind(Pier, 2, "pa-2"),
                new PurchasingBind(Pier, 3, "pa-3"),
                new PurchasingBind(Pier, 4, "pa-4"),
            }));
        Assert.True(PurchasingStaff.HoldSteady(retailReady: true, unseated: false));
        Assert.False(PurchasingStaff.HoldSteady(retailReady: true, unseated: true));
        Assert.False(PurchasingStaff.CatalogDue(25, cachedDay: 25));
        Assert.Contains("pa.ready", PurchasingStaff.Ready(25, HqStreet, HqNumber, 4));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_durables_family_binds_the_durables_importer_not_the_food_pier()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → seat PA → bind Importer
        // Winner: durables family binds pier 3 (lowest durables pier). Pier 1 stays unused.
        WinRun.ClearPending();
        Assert.True(WarehouseRent.ShouldRent(
            gymCount: 3,
            hqFitted: true,
            officeDiploma: true,
            lawFirmOwned: true,
            lawFirmReady: true,
            warehouseOwned: false));
        Assert.True(WarehouseFit.Fitted("I1", 42));
        var family = PurchasingStaff.Family(new[] { BusinessTypes.ClothingStore });
        Assert.Equal("durables", family);
        Assert.Equal("durables", StoreFamily.For(BusinessTypes.ClothingStore));

        var bind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            HqAddress,
            family,
            RetailImporters(),
            System.Array.Empty<PurchasingBind>(),
            Seated("pa-d", 30f),
            21,
            HqStreet,
            HqNumber);
        Assert.Equal(PurchasingStep.Bind, bind.Step);
        Assert.Equal(3, bind.ImportNumber);
        Assert.NotEqual(1, bind.ImportNumber);
        Assert.Equal("pa-d", bind.EmployeeId);
        WinRun.ClearPending();
    }

    private static PurchasingPick Decide(
        bool warehouseOwned = true,
        bool hqFitted = true,
        bool hrReady = true,
        string family = "food",
        IReadOnlyList<PurchasingImporter>? importers = null,
        IReadOnlyList<PurchasingBind>? binds = null,
        PurchasingPerson? person = null,
        int day = 20,
        bool factoryFitted = false)
    {
        return PurchasingStaff.Decide(
            warehouseOwned,
            hqFitted,
            hrReady,
            HqAddress,
            family,
            importers ?? RetailImporters(),
            binds ?? System.Array.Empty<PurchasingBind>(),
            person,
            day,
            HqStreet,
            HqNumber,
            factoryFitted);
    }

    private static PurchasingPerson Candidate(string id = "pa-1", float skill = 22f)
    {
        return new PurchasingPerson(id, skill, candidate: true, seated: false);
    }

    private static PurchasingPerson Seated(string id = "pa-1", float skill = 22f)
    {
        return new PurchasingPerson(id, skill, candidate: false, seated: true);
    }

    private static PurchasingImporter Importer(int number, bool raw, params string[] families)
    {
        return new PurchasingImporter(Pier, number, raw, families);
    }

    private static PurchasingImporter[] RetailImporters()
    {
        return new[]
        {
            Importer(1, raw: false, "food"),
            Importer(2, raw: false, "food", "specialty"),
            Importer(3, raw: false, "food", "durables"),
            Importer(4, raw: false, "specialty", "durables"),
        };
    }

    private static string[] IndustrialI1Placed()
    {
        var placed = new List<string>
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_flatbedspawner",
            "ba:itemname_handtruckspawner",
        };
        for (var i = 0; i < 42; i++)
        {
            placed.Add("ba:itemname_palletshelf");
        }

        return placed.ToArray();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }

    private static WarehouseLot Lot(
        string street,
        int number,
        string neighborhood,
        string size,
        int bays,
        decimal dailyRent,
        decimal cost,
        decimal traffic = 40m)
    {
        return new WarehouseLot(street, number, neighborhood, size, bays, dailyRent, cost, traffic);
    }

    private static OwnedLot[] ThreeGyms()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
        };
    }

    private static SiteCandidate OfficeLot(
        string street,
        int number,
        string neighborhood,
        int capacity)
    {
        return new SiteCandidate(
            street,
            number,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 40m,
            cost: 8_000m,
            neighborhood: neighborhood,
            businessesInNeighborhood: 0,
            capacity: capacity,
            fullCapexNeed: 8_000m);
    }

    private sealed class TempPa : System.IDisposable
    {
        public TempPa()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-pa").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
