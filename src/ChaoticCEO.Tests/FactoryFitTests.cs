using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class FactoryFitTests
{
    private const string Pier = "ba:street_pier";

    [Fact]
    public void FactoryFit_picks_electronics_factory_and_rejects_industrial()
    {
        Assert.Equal("ElectronicsFactory", FactoryFit.Design);
        Assert.Equal("ElectronicsFactory", FactoryFit.PickDesign(new[] { "ClothingFactory", "ElectronicsFactory" }));
        Assert.Equal("", FactoryFit.PickDesign(new[] { "Industrial", "ClothingFactory" }));
        Assert.NotEqual("Industrial", FactoryFit.Design);
        Assert.NotEqual("ClothingFactory", FactoryFit.Design);
        Assert.Equal("ba:businesstype_factory", FactoryFit.BusinessType);
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout",
            FactoryFit.LayoutCall);
        Assert.Equal(
            "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            FactoryFit.StampCall);
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            FactoryFit.StampCall);
    }

    [Fact]
    public void FactoryFit_i1_needs_24_pallets_and_one_jewelry_line()
    {
        Assert.Equal(24, FactoryFit.PalletFloor("I1"));
        Assert.Equal(13, FactoryFit.PalletFloor("I2"));
        Assert.Equal(23, FactoryFit.PalletFloor("I3"));
        Assert.Equal(24, FactoryFit.PalletFloor("P1"));
        Assert.Equal(26, FactoryFit.PalletFloor("Q1"));
        Assert.Equal(1, FactoryFit.JewelryFloor("I1"));
        Assert.Equal(1, FactoryFit.JewelryFloor("I2"));
        Assert.Equal(1, FactoryFit.JewelryFloor("I3"));
        Assert.Equal(1, FactoryFit.JewelryFloor("P1"));
        Assert.Equal(1, FactoryFit.JewelryFloor("Q1"));
        Assert.Equal(0, FactoryFit.JewelryFloor("H1"));
        Assert.False(FactoryFit.Fitted("I1", palletCount: 23, jewelryCount: 1, expensiveCount: 1));
        Assert.False(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 0, expensiveCount: 0));
        Assert.False(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 0));
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldFit(factoryOwned: true, size: "I1", palletCount: 0, jewelryCount: 0, expensiveCount: 0));
        Assert.False(FactoryFit.ShouldFit(factoryOwned: false, size: "I1", palletCount: 0, jewelryCount: 0, expensiveCount: 0));
        Assert.False(FactoryFit.ShouldFit(factoryOwned: true, size: "H1", palletCount: 0, jewelryCount: 0, expensiveCount: 0));
    }

    [Fact]
    public void FactoryFit_jewelry_line_plus_pallets_stays_near_strategy_510k()
    {
        Assert.Equal(510_000m, FactoryFit.JewelryLineCost);
        Assert.Equal(2_500m, FactoryFit.PalletPrice);
        Assert.Equal(570_000m, FactoryFit.StampDue("I1"));
        Assert.Equal(542_500m, FactoryFit.StampDue("I2"));
        Assert.Equal(0m, FactoryFit.StampDue("H1"));
        Assert.NotEqual(4_466_560m, FactoryFit.StampDue("I1"));
        Assert.True(FactoryFit.Afford(FactoryFit.StampDue("I1"), cash: 926_313m, reserve: 168_729m));
        Assert.False(FactoryFit.Afford(4_466_560m, cash: 926_313m, reserve: 168_729m));
        Assert.True(FactoryFit.KeepLayoutItem(FactoryFit.Pallet, workstationType: null, jewelryChild: false));
        Assert.True(FactoryFit.KeepLayoutItem(FactoryFit.AssemblyMachine, FactoryFit.JewelryWorkstation, jewelryChild: false));
        Assert.True(FactoryFit.KeepLayoutItem(FactoryFit.LaserCutter, workstationType: null, jewelryChild: true));
        Assert.True(FactoryFit.KeepLayoutItem(FactoryFit.Polisher, workstationType: null, jewelryChild: true));
        Assert.True(FactoryFit.KeepLayoutItem(FactoryFit.DeliverySpot, workstationType: null, jewelryChild: false));
        Assert.False(FactoryFit.KeepLayoutItem(FactoryFit.AssemblyMachine, "ba:factoryworkstationtype_consumerGoodsAssemblyWorkstation", jewelryChild: false));
        Assert.False(FactoryFit.KeepLayoutItem(FactoryFit.Kiln, workstationType: null, jewelryChild: false));
        Assert.False(FactoryFit.KeepLayoutItem("ba:itemname_ceilinglampwarehouse", workstationType: null, jewelryChild: false));
        Assert.Equal(1, FactoryFit.KeepJewelryCount(jewelrySeen: 0, size: "I1"));
        Assert.Equal(0, FactoryFit.KeepJewelryCount(jewelrySeen: 1, size: "I1"));
    }

    [Fact]
    public void FactoryFit_rewrites_cheap_jewelry_to_expensive()
    {
        Assert.Equal("RioodCXVJ0uweKLPcaRqCg==", FactoryFit.ExpensiveRecipe);
        Assert.Equal("HwB9e2WlA0C40se8zQehSw==", FactoryFit.CheapRecipe);
        Assert.Equal("ba:factoryworkstationtype_jewelryworkstation", FactoryFit.JewelryWorkstation);
        Assert.True(FactoryFit.NeedsRecipe(FactoryFit.JewelryWorkstation, FactoryFit.CheapRecipe));
        Assert.True(FactoryFit.NeedsRecipe(FactoryFit.JewelryWorkstation, ""));
        Assert.False(FactoryFit.NeedsRecipe(FactoryFit.JewelryWorkstation, FactoryFit.ExpensiveRecipe));
        Assert.False(FactoryFit.NeedsRecipe("ba:factoryworkstationtype_consumerGoodsAssemblyWorkstation", FactoryFit.CheapRecipe));
        Assert.Equal(FactoryFit.ExpensiveRecipe, FactoryFit.RecipeFor(FactoryFit.JewelryWorkstation, FactoryFit.CheapRecipe));
        Assert.Equal(FactoryFit.ExpensiveRecipe, FactoryFit.RecipeFor(FactoryFit.JewelryWorkstation, FactoryFit.ExpensiveRecipe));
    }

    [Fact]
    public void FactoryFit_holds_the_stamp_when_cash_minus_reserve_is_short()
    {
        Assert.True(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.False(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.False(FactoryFit.ShouldStamp(
            factoryOwned: false,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.Equal(570_000m, FactoryFit.Price(FactoryFit.StampDue("I1"), 0m));
        Assert.True(FactoryFit.Afford(100m, cash: 300m, reserve: 200m));
        Assert.False(FactoryFit.Afford(100m, cash: 250m, reserve: 200m));
    }

    [Fact]
    public void FactoryFit_cash_hold_skips_a_fresh_layout_load()
    {
        Assert.False(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.True(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.False(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 24,
            jewelryCount: 1,
            expensiveCount: 1,
            cash: 5_000_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
    }

    [Fact]
    public void FactoryFit_zero_stamp_due_still_loads_the_layout()
    {
        Assert.True(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            stampDue: 0m,
            sold: 0m));
        Assert.False(FactoryFit.NeedsLayoutLoad(
            factoryOwned: false,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            stampDue: 0m,
            sold: 0m));
    }

    [Fact]
    public void FactoryFit_cash_equal_to_stamp_due_loads_the_layout()
    {
        Assert.True(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 770_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.True(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 80_000m));
    }

    [Fact]
    public void FactoryFit_raw_inputs_are_pier_7_expensive_gems_and_metal_band()
    {
        Assert.Equal(7, FactoryFit.RawPier);
        Assert.Equal("ba:street_pier", FactoryFit.PierStreet);
        Assert.Equal("ba:itemname_uncutgemsexpensive", FactoryFit.UncutGems);
        Assert.Equal("ba:itemname_metalband", FactoryFit.MetalBand);
        Assert.True(FactoryFit.IsRawSku(FactoryFit.UncutGems));
        Assert.True(FactoryFit.IsRawSku(FactoryFit.MetalBand));
        Assert.False(FactoryFit.IsRawSku("ba:itemname_uncutgemscheap"));
        Assert.False(FactoryFit.IsRawSku("ba:itemname_sodacan"));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: false, pier7Bound: false));
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: true));
        Assert.Equal(6, FactoryFit.RawCoverDays);
    }

    [Fact]
    public void FactoryFit_247_weekly_raw_target_is_5040_minus_on_hand()
    {
        Assert.Equal(30, FactoryFit.RecipeBurnPerHour);
        Assert.Equal(168, FactoryFit.ScheduledOpenHoursPerWeek(openDays: 7, openHour: 0, closeHour: 24));
        Assert.Equal(5040, FactoryFit.WeeklyRawTarget(stations: 1, burnPerHour: 30, openHoursPerWeek: 168));
        Assert.NotEqual(2160, FactoryFit.WeeklyRawTarget(stations: 1, burnPerHour: 30, openHoursPerWeek: 168));
        Assert.NotEqual(FactoryFit.RawAmount, FactoryFit.WeeklyRawTarget(stations: 1, burnPerHour: 30, openHoursPerWeek: 168));
        Assert.Equal(5040, FactoryFit.RawBuy(target: 5040, onHand: 0));
        Assert.Equal(4040, FactoryFit.RawBuy(target: 5040, onHand: 1000));
        Assert.Equal(0, FactoryFit.RawBuy(target: 5040, onHand: 5040));
        Assert.Equal(0, FactoryFit.RawBuy(target: 5040, onHand: 6000));
        Assert.Equal(72, FactoryFit.ScheduledOpenHoursPerWeek(openDays: 6, openHour: 8, closeHour: 20));
        Assert.Equal(2160, FactoryFit.WeeklyRawTarget(stations: 1, burnPerHour: 30, openHoursPerWeek: 72));
    }

    [Fact]
    public void FactoryFit_other_pending_imports_shrink_the_affordable_raw_buy()
    {
        var open = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: 136.4331m,
            bandsUnit: 136.4331m,
            cash: 538_070m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        var locked = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: 136.4331m,
            bandsUnit: 136.4331m,
            cash: 538_070m,
            dailyCost: 1_000m,
            otherPending: 200_000m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.True(locked.GemsBuy < open.GemsBuy);
        Assert.True(locked.Invoice <= 538_070m - 200_000m);
        Assert.Equal("cash", locked.Cap);
        Assert.True(locked.GemsBuy > 0);
    }

    [Fact]
    public void FactoryFit_game_api_records_the_weekly_raw_cover()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.6a.4b", note);
        Assert.Contains("5,040", note);
        Assert.Contains("2,160", note);
        Assert.Contains("factory.raw.ordered", note);
        Assert.Contains("CountResourcesInPallets", note);
        Assert.Contains("Money.SpendRoom", note);
        var live = GameApi.Live();
        Assert.Equal(
            "Helpers.BuildingHelper.CountResourcesInPallets+Entities.ImportPartnership.isTarget",
            live.Call("factory raw cover"));
    }

    [Fact]
    public void FactoryFit_monday_cash_cap_keeps_a_payable_raw_buy()
    {
        var gemsUnit = 136.4331m;
        var bandsUnit = 136.4331m;
        var full = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: gemsUnit,
            bandsUnit: bandsUnit,
            cash: 2_000_000m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.Equal(5040, full.Target);
        Assert.Equal(5040, full.GemsBuy);
        Assert.Equal(5040, full.BandsBuy);
        Assert.Equal(5040, full.GemsAmount);
        Assert.Equal(5040, full.BandsAmount);
        Assert.Equal("", full.Cap);
        Assert.True(full.Invoice > 1_300_000m);

        var day92 = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: gemsUnit,
            bandsUnit: bandsUnit,
            cash: 538_070m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.Equal(5040, day92.Target);
        Assert.True(day92.GemsBuy > 0);
        Assert.True(day92.BandsBuy > 0);
        Assert.True(day92.GemsBuy < 5040);
        Assert.True(day92.BandsBuy < 5040);
        Assert.Equal("cash", day92.Cap);
        Assert.True(day92.Invoice <= 538_070m);
        Assert.True(day92.Invoice >= FactoryFit.MinOrderValue);
        Assert.True(day92.GemsAmount > 0);
        Assert.NotEqual(0, day92.GemsBuy);
        Assert.NotEqual(2160, day92.Target);

        var covered = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 5040,
            bandsOnHand: 2000,
            gemsUnit: gemsUnit,
            bandsUnit: bandsUnit,
            cash: 538_070m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.Equal(0, covered.GemsBuy);
        Assert.Equal(3040, covered.BandsBuy);
        Assert.Equal(5040, covered.GemsAmount);
        Assert.Equal(5040, covered.BandsAmount);

        var broke = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: 30,
            openHoursPerWeek: 168,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: gemsUnit,
            bandsUnit: bandsUnit,
            cash: 10m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.Equal(0, broke.GemsBuy);
        Assert.Equal(0, broke.BandsBuy);
        Assert.Equal("cash", broke.Cap);
    }

    [Fact]
    public void FactoryFit_raw_order_line_names_target_on_hand_and_cap()
    {
        var line = FactoryFit.RawOrderLine(
            day: 89,
            street: "ba:street_fourthstreet",
            number: 46,
            target: 5040,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsAmount: 1800,
            bandsAmount: 1800,
            invoice: 491_159m,
            cash: 538_070m,
            cap: "cash");
        Assert.Contains("factory.raw.ordered", line);
        Assert.Contains("target=5040", line);
        Assert.Contains("gemsOnHand=0", line);
        Assert.Contains("bandsOnHand=0", line);
        Assert.Contains("gemsAmount=1800", line);
        Assert.Contains("bandsAmount=1800", line);
        Assert.Contains("cap=cash", line);
        Assert.DoesNotContain("target=2160", line);
    }

    [Fact]
    public void FactoryFit_line_names_the_jewelry_stamp()
    {
        var line = FactoryFit.Line(77, "ba:street_fourthstreet", 46, "I1", 24, 1);
        Assert.Contains("factory.fitted version=" + LoadLog.Version, line);
        Assert.Contains("day=77", line);
        Assert.Contains("street=ba:street_fourthstreet", line);
        Assert.Contains("number=46", line);
        Assert.Contains("size=I1", line);
        Assert.Contains("design=ElectronicsFactory", line);
        Assert.Contains("pallets=24", line);
        Assert.Contains("jewelry=1", line);
        Assert.Contains("recipe=" + FactoryFit.ExpensiveRecipe, line);
        Assert.Contains("call=" + FactoryFit.StampCall, line);
        Assert.DoesNotContain("warehouse.fitted", line);
        Assert.DoesNotContain("Industrial", line);
        Assert.Contains("reason=cash", FactoryFit.MissLine(77, "cash"));
    }

    [Fact]
    public void FactoryFit_already_fitted_factory_does_not_stamp_again()
    {
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.False(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: "I1",
            palletCount: 24,
            jewelryCount: 1,
            expensiveCount: 1));
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: true));
        Assert.True(PurchasingStaff.FactoryRawReady(
            new[] { new PurchasingBind("ba:street_pier", 7, "pa-5") }));
    }

    [Fact]
    public void FactoryFit_game_api_records_the_live_jewelry_stamp()
    {
        var note = LoadLog.ReadAllText(Path.Combine(RepoRoot(), "doc", "requirements", "game-api.md"));
        Assert.Contains("10.6a.3", note);
        Assert.Contains("ElectronicsFactory", note);
        Assert.Contains("GetInteriorDesignLayout", note);
        Assert.Contains("InsertLayoutSet", note);
        Assert.Contains("factory.fitted", note);
        Assert.Contains("RioodCXVJ0uweKLPcaRqCg==", note);
        Assert.Contains("Maritime Freight", note);
        Assert.Contains("Pier 7", note);
        Assert.Contains("jewelry line", note);
        Assert.Contains("factory-stamp", note);
        Assert.DoesNotContain("| factory blueprint stamp | **10.6a.3** |", note);
        var live = GameApi.Live();
        Assert.Equal(
            "InteriorInstallationFirmHelper.GetInteriorDesignLayout+BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            live.Call("factory blueprint"));
        Assert.NotEqual(
            "BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
            live.Call("factory blueprint"));
        Assert.Equal(live.Call("warehouse blueprint"), live.Call("factory blueprint"));
    }

    [Fact]
    public void Chain_factory_lot_stamps_jewelry_blueprint_then_binds_raw_inputs()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs
        // Winner after the I1 factory rent: ElectronicsFactory stamp. Industrial stays the warehouse book. Pier 7 binds both jewelry raws.
        var open = PhaseDWorld();
        Assert.True(CheckpointGate.Open(CheckpointPolicy.Cp04, open));
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.True(FactoryRent.AfterRetailCheckpoint(cp04Saved: true));
        Assert.True(CourseTake.Enroll(SchoolCatalog.FactoryCourseSlug, 68, "", 0).Enroll);
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));

        var pick = FactoryRent.Pick(
            new[]
            {
                Lot("ba:street_firststreet", 4, "ba:neighborhood_industrycity", "H1", 1, 200m, 4_000m),
                Lot("ba:street_fourthstreet", 46, "ba:neighborhood_garmentdistrict", "I1", 2, 700m, 14_000m),
            },
            cash: 661_649.4m,
            reserve: 150_666.61m);
        Assert.True(pick.Chosen);
        Assert.Equal("I1", pick.Size);
        Assert.False(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: true));

        Assert.True(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: pick.Size,
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        Assert.Equal("ElectronicsFactory", FactoryFit.PickDesign(new[] { "Industrial", "ElectronicsFactory", "ClothingFactory" }));
        Assert.NotEqual(WarehouseFit.Design, FactoryFit.Design);

        var placed = JewelryI1Placed();
        Assert.Equal(24, FactoryFit.PalletCount(placed));
        Assert.Equal(1, FactoryFit.JewelryCount(placed));
        Assert.True(FactoryFit.NeedsRecipe(FactoryFit.JewelryWorkstation, FactoryFit.CheapRecipe));
        Assert.Equal(FactoryFit.ExpensiveRecipe, FactoryFit.RecipeFor(FactoryFit.JewelryWorkstation, FactoryFit.CheapRecipe));
        Assert.True(FactoryFit.Fitted(pick.Size, palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.Contains("factory.fitted", FactoryFit.Line(77, pick.Street, pick.Number, pick.Size, 24, 1));
        Assert.Equal(570_000m, FactoryFit.StampDue(pick.Size));
        Assert.True(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: pick.Size,
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 926_313m,
            reserve: 168_729m,
            layoutPrice: FactoryFit.StampDue(pick.Size),
            sold: 0m));

        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        var retailBound = new[]
        {
            new PurchasingBind(Pier, 1, "pa-1"),
            new PurchasingBind(Pier, 2, "pa-2"),
            new PurchasingBind(Pier, 3, "pa-3"),
            new PurchasingBind(Pier, 4, "pa-4"),
        };
        var bind = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            hqAddress: "ba:street_firststreet 48",
            family: "food",
            importers: new[]
            {
                new PurchasingImporter(Pier, 1, false, new[] { "food" }),
                new PurchasingImporter(Pier, 7, true, new[] { "durables" }),
                new PurchasingImporter(Pier, 6, true, new[] { "food" }),
            },
            binds: retailBound,
            person: new PurchasingPerson("pa-5", 40f, candidate: false, seated: true),
            day: 77,
            street: "ba:street_firststreet",
            number: 48,
            factoryFitted: true);
        Assert.Equal(PurchasingStep.Bind, bind.Step);
        Assert.Equal(7, bind.ImportNumber);
        Assert.NotEqual(6, bind.ImportNumber);
        Assert.Contains("importer=ba:street_pier 7", PurchasingStaff.Hired(77, "ba:street_firststreet", 48, "pa-5", 40f, Pier, 7));
        Assert.True(FactoryFit.IsRawSku(FactoryFit.UncutGems));
        Assert.True(FactoryFit.IsRawSku(FactoryFit.MetalBand));
    }

    [Fact]
    public void Chain_unowned_factory_never_reaches_the_jewelry_stamp()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs
        // Winner before the factory lot exists: hold. The stamp does not run on an empty or warehouse lot.
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.False(FactoryFit.ShouldFit(
            factoryOwned: false,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: false, pier7Bound: false));
        var skip = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            hqAddress: "ba:street_firststreet 48",
            family: "",
            importers: new[]
            {
                new PurchasingImporter(Pier, 7, true, new[] { "durables" }),
                new PurchasingImporter(Pier, 2, false, new[] { "food" }),
            },
            binds: System.Array.Empty<PurchasingBind>(),
            person: new PurchasingPerson("pa-1", 22f, candidate: false, seated: true),
            day: 20,
            street: "ba:street_firststreet",
            number: 48,
            factoryFitted: false);
        Assert.Equal(2, skip.ImportNumber);
        Assert.NotEqual(7, skip.ImportNumber);
    }

    [Fact]
    public void Chain_short_cash_holds_the_jewelry_stamp_after_the_factory_rent()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs
        // Winner when cash minus reserve cannot cover ElectronicsFactory: hold. Pier 7 stays unbound.
        Assert.False(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: true));
        Assert.True(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        Assert.False(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.False(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.Contains("reason=cash", FactoryFit.MissLine(77, "cash"));
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: false, pier7Bound: false));
        Assert.True(CapitalQueue.QueueFactoryStamp(factoryOwned: true, fitted: false, stampDue: FactoryFit.StampDue("I1")));
    }

    [Fact]
    public void Chain_cached_stamp_due_then_cash_ready_loads_the_jewelry_layout()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → cached stamp due → cash hold skips layout load → stamp Jewelry blueprint
        // Winner when cash minus reserve covers the cached stamp due: load the layout.
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        Assert.False(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 700_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.True(FactoryFit.NeedsLayoutLoad(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            stampDue: FactoryFit.StampDue("I1"),
            sold: 0m));
        Assert.True(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 5_000_000m,
            reserve: 200_000m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
    }

    [Fact]
    public void Money_decide_stage_two_takes_a_factory_stamp_shortfall_under_loan_cover()
    {
        var stamp = CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"));
        Assert.NotNull(stamp);
        Assert.Equal(CapitalQueue.InFlight, stamp!.Tier);
        Assert.Equal("factory-stamp", stamp.Target);
        Assert.Equal(570_000m, stamp.Cost);
        Assert.True(Money.GrowthEligible(stamp));
        Assert.True(CapitalQueue.HoldActive(available: 443_000m, stamp));

        var pick = Money.Decide(
            stage: 2,
            cash: 450_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 40_000m,
            offers: new[]
            {
                new LoanOffer(127_000m, 900, BankLoan.Jensen),
                new LoanOffer(127_000m, 400, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);

        Assert.Equal(443_000m, Money.Available(cash: 450_000m, dailyCost: 1_000m));
        Assert.Equal(127_000m, stamp.Cost - 443_000m);
        Assert.True(127_000m > 40_000m * Money.SelfFundDays);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(127_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
    }

    [Fact]
    public void Money_decide_does_not_borrow_when_day_76_cash_covers_the_jewelry_stamp()
    {
        var stamp = CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"));
        Assert.True(Money.GrowthEligible(stamp));
        Assert.False(CapitalQueue.HoldActive(available: 757_584m, stamp));
        var pick = Money.Decide(
            stage: 2,
            cash: 926_313m,
            dailyCost: 24_104m,
            projectedDailyProfit: 36_990m,
            offers: new[]
            {
                new LoanOffer(170_000m, 400, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: stamp);
        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Action);
        Assert.True(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 926_313m,
            reserve: 168_729m,
            layoutPrice: FactoryFit.StampDue("I1"),
            sold: 0m));
    }

    [Fact]
    public void Chain_fitted_flagship_still_queues_the_pending_factory_stamp()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → pending factory stamp (Tier 1) → stamp Jewelry blueprint → bind raw inputs
        // Winner after cp_04: M1 stamp is done, so factory-stamp is Top. NeedStampDue stays false and must not hide the factory stamp.
        Assert.False(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 1,
            gymHubReady: true,
            headquartersDiploma: true));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        Assert.True(CapitalQueue.QueueFactoryStamp(
            factoryOwned: true,
            fitted: false,
            stampDue: FactoryFit.StampDue("I1")));
        var top = CapitalQueue.Top(new[]
        {
            CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"))!,
        });
        Assert.Equal("factory-stamp", top!.Target);
        Assert.Equal(CapitalQueue.InFlight, top.Tier);
        Assert.True(Money.GrowthEligible(top));
        Assert.False(CapitalQueue.QueueFactoryStamp(factoryOwned: true, fitted: true, stampDue: FactoryFit.StampDue("I1")));
        Assert.False(CapitalQueue.QueueFactoryStamp(factoryOwned: false, fitted: false, stampDue: FactoryFit.StampDue("I1")));
    }

    [Fact]
    public void Chain_day_76_cash_stamps_the_jewelry_line_without_a_loan()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → pending factory stamp (Tier 1) → stamp Jewelry blueprint → bind raw inputs
        // Winner on the 10.6a.3 soak cash: Day 76 available covers the jewelry line. Money.Decide does not borrow.
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(CapitalQueue.QueueFactoryStamp(
            factoryOwned: true,
            fitted: false,
            stampDue: FactoryFit.StampDue("I1")));
        var top = CapitalQueue.Top(new[]
        {
            CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"))!,
        });
        Assert.Equal("factory-stamp", top!.Target);
        Assert.True(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 926_313m,
            reserve: 168_729m,
            layoutPrice: top.Cost,
            sold: 0m));
        var pick = Money.Decide(
            stage: 2,
            cash: 926_313m,
            dailyCost: 24_104m,
            projectedDailyProfit: 36_990m,
            offers: new[]
            {
                new LoanOffer(127_000m, 400, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top);
        Assert.False(pick.Chosen);
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
    }

    [Fact]
    public void Chain_factory_stamp_shortfall_is_loan_eligible_when_two_days_cannot_cover()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → pending factory stamp (Tier 1) → Tier 1 shortfall → Vantander take
        // Winner: factory-stamp. A $3.7M ElectronicsFactory book is not the queued cost.
        Assert.True(FactoryFit.ShouldFit(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0));
        var stamp = CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"));
        var top = CapitalQueue.Top(new[] { stamp! });
        Assert.Equal("factory-stamp", top!.Target);
        Assert.NotEqual(4_466_560m, top.Cost);
        Assert.True(Money.GrowthEligible(top));
        Assert.False(FactoryFit.ShouldStamp(
            factoryOwned: true,
            size: "I1",
            palletCount: 0,
            jewelryCount: 0,
            expensiveCount: 0,
            cash: 450_000m,
            reserve: 7_000m,
            layoutPrice: top.Cost,
            sold: 0m));
        var pick = Money.Decide(
            stage: 2,
            cash: 450_000m,
            dailyCost: 1_000m,
            projectedDailyProfit: 40_000m,
            offers: new[]
            {
                new LoanOffer(127_000m, 400, BankLoan.Vantander),
            },
            loan: null,
            bestPaybackRate: 0.1m,
            pendingTop: top);
        Assert.True(pick.Chosen);
        Assert.Equal("loan", pick.Action);
        Assert.Equal(127_000m, pick.Amount);
        Assert.Equal(BankLoan.Vantander, pick.Bank);
        Assert.False(FactoryFit.ShouldBindRaw(factoryFitted: false, pier7Bound: false));
    }

    [Fact]
    public void Chain_retail_importer_wins_over_pier_7_until_retail_is_bound()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs
        // Winner when a retail pier is still open: pier 2. Pier 7 waits until retail importers are bound.
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        var pick = PurchasingStaff.Decide(
            warehouseOwned: true,
            hqFitted: true,
            hrReady: true,
            hqAddress: "ba:street_firststreet 48",
            family: "food",
            importers: new[]
            {
                new PurchasingImporter(Pier, 2, false, new[] { "food" }),
                new PurchasingImporter(Pier, 7, true, new[] { "durables" }),
            },
            binds: System.Array.Empty<PurchasingBind>(),
            person: new PurchasingPerson("pa-1", 22f, candidate: false, seated: true),
            day: 77,
            street: "ba:street_firststreet",
            number: 48,
            factoryFitted: true);
        Assert.Equal(PurchasingStep.Bind, pick.Step);
        Assert.Equal(2, pick.ImportNumber);
        Assert.NotEqual(7, pick.ImportNumber);
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
    }

    [Fact]
    public void Chain_industrial_layout_does_not_win_the_factory_stamp()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs
        // Winner when both books are listed: ElectronicsFactory. Warehouse Industrial is not the factory stamp.
        Assert.Equal("ElectronicsFactory", FactoryFit.PickDesign(new[] { "Industrial", "ElectronicsFactory" }));
        Assert.Equal("Industrial", WarehouseFit.PickDesign(new[] { "Industrial", "ElectronicsFactory" }));
        Assert.NotEqual(WarehouseFit.Design, FactoryFit.Design);
        Assert.Equal(42, WarehouseFit.PalletFloor("I1"));
        Assert.Equal(24, FactoryFit.PalletFloor("I1"));
        Assert.NotEqual(WarehouseFit.PalletFloor("I1"), FactoryFit.PalletFloor("I1"));
    }

    [Fact]
    public void Chain_jewelry_units_then_weekly_raw_cover_then_monday_cash_cap()
    {
        // Chain: Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → HR train 100% → units produced → weekly raw cover → Monday cash cap
        // Winner after units land: 24/7 weekly raw cover 5,040 minus on-hand. The stale 2,160 seed loses. A Day-92 cash shortfall caps the buy and still leaves a payable Monday invoice.
        Assert.True(FactoryRent.PhaseDReady(true, true, true));
        Assert.True(FactoryRent.ShouldRent(phaseDReady: true, diplomaDone: true, factoryOwned: false));
        Assert.True(FactoryFit.Fitted("I1", palletCount: 24, jewelryCount: 1, expensiveCount: 1));
        Assert.True(FactoryFit.ShouldBindRaw(factoryFitted: true, pier7Bound: false));
        Assert.True(PurchasingStaff.FactoryRawReady(
            new[] { new PurchasingBind("ba:street_pier", 7, "pa-5") }));
        Assert.True(FactoryStaff.ShouldStaff(factoryFitted: true, rawBound: true));
        Assert.True(FactoryStaff.Covered(workers: 4, shiftHours: 6, weeklyHours: 42, openHour: 0, closeHour: 24));
        Assert.True(FactoryStaff.HrBound(bound: 4, trainingTarget: 100));
        Assert.True(FactoryStaff.Staffed(
            hoursOpen: true,
            workers: 4,
            shiftHours: 6,
            weeklyHours: 42,
            bound: 4,
            trainingTarget: 100));
        Assert.True(FactoryStaff.Produced(units: 30));

        var hours = FactoryFit.ScheduledOpenHoursPerWeek(openDays: 7, openHour: 0, closeHour: 24);
        var target = FactoryFit.WeeklyRawTarget(stations: 1, burnPerHour: FactoryFit.RecipeBurnPerHour, openHoursPerWeek: hours);
        Assert.Equal(5040, target);
        Assert.Equal(5040, FactoryFit.RawBuy(target, onHand: 0));
        Assert.NotEqual(2160, target);

        var pending = Money.DueWithin48Hours(currentDay: 91, nextDeliveryDay: 92, invoice: 587_391m);
        Assert.Equal(587_391m, pending);
        var reserve = Money.Reserve(dailyCost: 1_000m, pendingImports: pending);
        Assert.Equal(7_000m + 587_391m, reserve);
        var lockedRoom = Money.SpendRoom(cash: 538_070m, dailyCost: 1_000m, pendingImports: pending);
        var unlockedRoom = Money.SpendRoom(cash: 538_070m, dailyCost: 1_000m);
        Assert.True(lockedRoom < unlockedRoom);
        Assert.Equal(0m, lockedRoom);

        var sized = FactoryFit.SizeRawOrder(
            stations: 1,
            burnPerHour: FactoryFit.RecipeBurnPerHour,
            openHoursPerWeek: hours,
            gemsOnHand: 0,
            bandsOnHand: 0,
            gemsUnit: 136.4331m,
            bandsUnit: 136.4331m,
            cash: 538_070m,
            dailyCost: 1_000m,
            otherPending: 0m,
            minOrderValue: FactoryFit.MinOrderValue);
        Assert.Equal(5040, sized.Target);
        Assert.True(sized.GemsBuy > 0);
        Assert.True(sized.Invoice <= 538_070m);
        Assert.Equal("cash", sized.Cap);
        Assert.Contains("target=5040", FactoryFit.RawOrderLine(
            92,
            "ba:street_fourthstreet",
            46,
            sized.Target,
            0,
            0,
            sized.GemsAmount,
            sized.BandsAmount,
            sized.Invoice,
            538_070m,
            sized.Cap));
    }

    private static CheckpointWorld PhaseDWorld()
    {
        return new CheckpointWorld(
            gym1Ready: true,
            gym1ReadyOpenDays: 3,
            gymCount: 3,
            allGymsReady: true,
            bareLots: 0,
            hqStaffed: true,
            lawFirmReady: true,
            warehouseReady: true,
            importerBound: true,
            retailFlagshipReady: true,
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
        decimal cost)
    {
        return new WarehouseLot(street, number, neighborhood, size, bays, dailyRent, cost, 20m);
    }

    private static string[] JewelryI1Placed()
    {
        var placed = new List<string>
        {
            "ba:itemname_deliveryspot",
            "ba:itemname_flatbedspawner",
            "ba:itemname_handtruckspawner",
            FactoryFit.JewelryWorkstation,
        };
        for (var i = 0; i < 24; i++)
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
}
