using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class FactoryRentTests
{
    [Fact]
    public void FactoryRent_phase_d_gate_needs_warehouse_importer_and_flagship()
    {
        Assert.False(FactoryRent.PhaseDReady(
            warehouseReady: false,
            importerBound: true,
            retailFlagshipReady: true));
        Assert.False(FactoryRent.PhaseDReady(
            warehouseReady: true,
            importerBound: false,
            retailFlagshipReady: true));
        Assert.False(FactoryRent.PhaseDReady(
            warehouseReady: true,
            importerBound: true,
            retailFlagshipReady: false));
        Assert.True(FactoryRent.PhaseDReady(
            warehouseReady: true,
            importerBound: true,
            retailFlagshipReady: true));
        Assert.False(FactoryRent.AfterRetailCheckpoint(cp04Saved: false));
        Assert.True(FactoryRent.AfterRetailCheckpoint(cp04Saved: true));
    }

    [Fact]
    public void FactoryRent_needs_product_manufacturing_before_the_lot()
    {
        Assert.True(FactoryRent.NeedsDiploma(phaseDReady: true, diplomaDone: false));
        Assert.False(FactoryRent.NeedsDiploma(phaseDReady: false, diplomaDone: false));
        Assert.False(FactoryRent.NeedsDiploma(phaseDReady: true, diplomaDone: true));
        Assert.Equal("product-manufacturing", SchoolCatalog.FactoryCourseSlug);
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(SchoolCatalog.FactoryCourseSlug));
        Assert.True(CourseTake.Enroll(SchoolCatalog.FactoryCourseSlug, 68, "", 0).Enroll);
        Assert.False(FactoryRent.ShouldRent(
            phaseDReady: true,
            diplomaDone: false,
            factoryOwned: false));
        Assert.True(FactoryRent.ShouldRent(
            phaseDReady: true,
            diplomaDone: true,
            factoryOwned: false));
        Assert.False(FactoryRent.ShouldRent(
            phaseDReady: true,
            diplomaDone: true,
            factoryOwned: true));
        Assert.False(FactoryRent.ShouldRent(
            phaseDReady: false,
            diplomaDone: true,
            factoryOwned: false));
    }

    [Fact]
    public void FactoryRent_accepts_i_p_q_lots_and_hard_rejects_h_series()
    {
        Assert.True(FactoryRent.IsAllowedSize("I1", bays: 2));
        Assert.True(FactoryRent.IsAllowedSize("I2", bays: 2));
        Assert.True(FactoryRent.IsAllowedSize("I3", bays: 2));
        Assert.True(FactoryRent.IsAllowedSize("P1", bays: 2));
        Assert.True(FactoryRent.IsAllowedSize("Q3", bays: 2));
        Assert.False(FactoryRent.IsAllowedSize("H1", bays: 1));
        Assert.False(FactoryRent.IsAllowedSize("H3", bays: 1));
        Assert.False(FactoryRent.IsAllowedSize("M1", bays: 0));
        Assert.True(FactoryRent.IsHardReject("H1", bays: 1));
        Assert.True(FactoryRent.IsHardReject("I1", bays: 1));
        Assert.False(FactoryRent.IsHardReject("I1", bays: 2));
        Assert.False(FactoryRent.IsHardReject("P1", bays: 2));
        Assert.False(FactoryRent.IsHardReject("Q1", bays: 2));
    }

    [Fact]
    public void FactoryRent_prefers_i1_then_i3_then_p_or_q()
    {
        var h1 = Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 90m);
        var p1 = Lot("ba:street_fifthstreet", 8, "ba:neighborhood_industrycity", "P1", 2, 900m, 18_000m, traffic: 10m);
        var i3 = Lot("ba:street_fifthavenue", 10, "ba:neighborhood_hellskitchen", "I3", 2, 400m, 8_000m, traffic: 70m);
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m);
        var pick = FactoryRent.Pick(new[] { h1, p1, i3, i1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.Equal(2, pick.Bays);

        var i3Only = FactoryRent.Pick(new[] { h1, p1, i3 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(i3Only.Chosen);
        Assert.Equal("I3", i3Only.Size);

        var pOnly = FactoryRent.Pick(new[] { h1, p1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(pOnly.Chosen);
        Assert.Equal("P1", pOnly.Size);
        Assert.Equal("ba:street_fifthstreet", pOnly.Street);

        var i2 = Lot("ba:street_secondstreet", 6, "ba:neighborhood_murrayhill", "I2", 2, 300m, 6_000m);
        var i3OverI2 = FactoryRent.Pick(new[] { i2, i3 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(i3OverI2.Chosen);
        Assert.Equal("I3", i3OverI2.Size);

        var q1 = Lot("ba:street_twelfthstreet", 3, "ba:neighborhood_industrycity", "Q1", 2, 1_100m, 22_000m);
        var qOnly = FactoryRent.Pick(new[] { h1, q1 }, cash: 80_000m, reserve: 3_500m);
        Assert.True(qOnly.Chosen);
        Assert.Equal("Q1", qOnly.Size);
        Assert.Equal("ba:street_twelfthstreet", qOnly.Street);
    }

    [Fact]
    public void FactoryRent_holds_when_cash_minus_reserve_cannot_cover_the_lot()
    {
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m);
        var pick = FactoryRent.Pick(new[] { i1 }, cash: 10_000m, reserve: 3_500m);
        Assert.False(pick.Chosen);
        Assert.Equal("cash", pick.Reason);
    }

    [Fact]
    public void FactoryRent_h_series_only_lots_do_not_rent()
    {
        var pick = FactoryRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_garmentdistrict", "H1", 1, 200m, 4_000m),
                Lot("ba:street_secondstreet", 8, "ba:neighborhood_garmentdistrict", "H3", 1, 180m, 3_600m),
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.False(pick.Chosen);
        Assert.Equal("h-series", pick.Reason);
    }

    [Fact]
    public void FactoryRent_registers_as_factory_and_does_not_count_toward_rival_war()
    {
        Assert.Equal("ba:businesstype_factory", BusinessTypes.Factory);
        Assert.Equal("ba:businesstype_factory", FactoryRent.BusinessType);
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", FactoryRent.RentCall);
        Assert.Null(StoreFamily.For(BusinessTypes.Factory));
        Assert.Null(StoreFamily.For(BusinessTypes.Warehouse));
        Assert.Null(StoreFamily.For(BusinessTypes.Headquarters));
        Assert.Equal("durables", StoreFamily.For(BusinessTypes.ClothingStore));
        var name = Starter.BusinessName(
            BusinessTypes.Factory,
            "ba:neighborhood_garmentdistrict",
            "ba:street_sixthavenue",
            12);
        Assert.Equal("Factory 12 6th Avenue, Garment District", name);
        Assert.True(Starter.NeedsRename("", name));
    }

    [Fact]
    public void FactoryRent_line_names_the_factory_register()
    {
        var line = FactoryRent.Line(68, "ba:street_sixthavenue", 12, "I1", 2);
        Assert.Contains("factory.rented version=" + LoadLog.Version, line);
        Assert.Contains("day=68", line);
        Assert.Contains("street=ba:street_sixthavenue", line);
        Assert.Contains("number=12", line);
        Assert.Contains("size=I1", line);
        Assert.Contains("bays=2", line);
        Assert.Contains("type=" + BusinessTypes.Factory, line);
        Assert.Contains("call=Helpers.BuildingHelper.RentBuilding", line);
        Assert.DoesNotContain("warehouse.rented", line);
    }

    [Fact]
    public void FactoryRent_game_api_records_live_course_and_rent()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.6a.2", note);
        Assert.Contains("ProductManufacturing", note);
        Assert.Contains("factory.rented", note);
        Assert.Contains("ba:businesstype_factory", note);
        Assert.Contains("Helpers.BuildingHelper.RentBuilding", note);
        Assert.Contains("Live Jewelry stamp stays **10.6a.3**", note);
    }

    [Fact]
    public void Chain_phase_d_gate_factory_diploma_then_rent_factory()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory
        // Winner after cp_04 facts: Product Manufacturing, then an I1 factory lot. H1 stays rejected.
        var closed = PhaseDWorld(warehouseReady: false, importerBound: true, flagshipReady: true);
        Assert.False(CheckpointGate.Open(CheckpointPolicy.Cp04, closed));
        Assert.False(FactoryRent.PhaseDReady(
            closed.WarehouseReady,
            closed.ImporterBound,
            closed.RetailFlagshipReady));
        Assert.False(FactoryRent.NeedsDiploma(
            FactoryRent.PhaseDReady(closed.WarehouseReady, closed.ImporterBound, closed.RetailFlagshipReady),
            diplomaDone: false));

        var open = PhaseDWorld(warehouseReady: true, importerBound: true, flagshipReady: true);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp04, open));
        Assert.True(FactoryRent.PhaseDReady(
            open.WarehouseReady,
            open.ImporterBound,
            open.RetailFlagshipReady));
        Assert.True(FactoryRent.AfterRetailCheckpoint(cp04Saved: true));
        Assert.True(FactoryRent.NeedsDiploma(phaseDReady: true, diplomaDone: false));

        var enrolled = CourseTake.Enroll(SchoolCatalog.FactoryCourseSlug, 68, "", 0);
        Assert.True(enrolled.Enroll);
        Assert.Equal("product-manufacturing", enrolled.Course);
        Assert.Equal("ProductManufacturing", CourseTake.Diploma(enrolled.Course));
        Assert.Contains("course=product-manufacturing", enrolled.Line);
        Assert.Contains("call=EducationHelper.Command_CompleteCourse", enrolled.Line);

        Assert.False(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: false, factoryOwned: false));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));

        var h1 = Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m, traffic: 80m);
        var i1 = Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m, traffic: 20m);
        var pick = FactoryRent.Pick(new[] { h1, i1 }, cash: 661_649.4m, reserve: 150_666.61m);
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.Equal(2, pick.Bays);
        Assert.Equal("ba:street_sixthavenue", pick.Street);
        Assert.Equal(12, pick.Number);
        Assert.Equal(BusinessTypes.Factory, FactoryRent.BusinessType);
        Assert.Null(StoreFamily.For(FactoryRent.BusinessType));
        Assert.Equal("Helpers.BuildingHelper.RentBuilding", FactoryRent.RentCall);
        Assert.Contains("type=" + BusinessTypes.Factory, FactoryRent.Line(68, pick.Street, pick.Number, pick.Size, pick.Bays));
    }

    [Fact]
    public void Chain_factory_rent_waits_for_cp04_then_the_diploma()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory
        // Winner before cp_04 exists: hold. Daytime factory rent must not dirty the retail checkpoint.
        var open = PhaseDWorld(warehouseReady: true, importerBound: true, flagshipReady: true);
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp04, open));
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.False(FactoryRent.AfterRetailCheckpoint(cp04Saved: false));
        Assert.True(FactoryRent.NeedsDiploma(phaseDReady: true, diplomaDone: false));
        Assert.False(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: false, factoryOwned: false));

        Assert.True(FactoryRent.AfterRetailCheckpoint(cp04Saved: true));
        Assert.True(CourseTake.Enroll(SchoolCatalog.FactoryCourseSlug, 68, "", 0).Enroll);
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryRent.Ready(cityReady: true, topBarReady: true));
        Assert.False(FactoryRent.Ready(cityReady: true, topBarReady: false));
        Assert.True(FactoryRent.DaytimeDue(day: 68, lastDay: 67, ready: true));
        Assert.False(FactoryRent.DaytimeDue(day: 68, lastDay: 68, ready: true));
    }

    [Fact]
    public void Chain_owned_factory_does_not_rent_again_or_count_as_a_trading_store()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory
        // Winner after the factory is owned: skip a second rent. Factory stays off the contested trading count.
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp04,
            PhaseDWorld(warehouseReady: true, importerBound: true, flagshipReady: true)));
        Assert.False(FactoryRent.NeedsDiploma(phaseDReady: true, diplomaDone: true));
        Assert.False(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: true));
        Assert.Null(StoreFamily.For(BusinessTypes.Factory));
        Assert.Equal("Factory 12 6th Avenue, Garment District", Starter.BusinessName(
            BusinessTypes.Factory,
            "ba:neighborhood_garmentdistrict",
            "ba:street_sixthavenue",
            12));
        Assert.DoesNotContain("Jewelry", FactoryRent.Line(68, "ba:street_sixthavenue", 12, "I1", 2));
    }

    [Fact]
    public void Chain_p1_wins_when_no_i_series_lot_is_open_after_the_diploma()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory
        // Winner when I-series is gone: P1. H1 still loses.
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        var pick = FactoryRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m),
                Lot("ba:street_fifthstreet", 8, "ba:neighborhood_industrycity", "P1", 2, 900m, 18_000m),
                Lot("ba:street_twelfthstreet", 3, "ba:neighborhood_industrycity", "Q1", 2, 1_100m, 22_000m),
            },
            cash: 80_000m,
            reserve: 3_500m);
        Assert.True(pick.Chosen);
        Assert.Equal("P1", pick.Size);
        Assert.Equal("ba:street_fifthstreet", pick.Street);
        Assert.Equal(8, pick.Number);
        Assert.Equal(BusinessTypes.Factory, FactoryRent.BusinessType);
    }

    [Fact]
    public void Chain_diploma_then_cash_hold_does_not_rent_the_factory_lot()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory
        // Winner when cash − reserve cannot cover the lot: hold. The diploma does not skip the cash gate.
        Assert.True(CheckpointGate.Open(
            CheckpointPolicy.Cp04,
            PhaseDWorld(warehouseReady: true, importerBound: true, flagshipReady: true)));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        var enrolled = CourseTake.Enroll(SchoolCatalog.FactoryCourseSlug, 68, "", 0);
        Assert.True(enrolled.Enroll);
        var pick = FactoryRent.Pick(
            new[]
            {
                Lot("ba:street_sixthavenue", 12, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m),
            },
            cash: 10_000m,
            reserve: 3_500m);
        Assert.False(pick.Chosen);
        Assert.Equal("cash", pick.Reason);
        Assert.Equal("factory.missed version=" + LoadLog.Version + " day=68 reason=cash", FactoryRent.MissLine(68, "cash"));
    }

    private static CheckpointWorld PhaseDWorld(bool warehouseReady, bool importerBound, bool flagshipReady)
    {
        return new CheckpointWorld(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            warehouseReady: warehouseReady,
            importerBound: importerBound,
            retailFlagshipReady: flagshipReady,
            factoriesRunning: false,
            goldInsurance: false,
            warChestReady: false,
            rivalsDefeated: 0,
            midtownStores: 0,
            currentSaveGameName: CheckpointPolicy.Cp04,
            characterId: "wanda",
            runStartDay: 1,
            cash: 661_649.4m);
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

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PM_PLAN.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? "";
    }
}
