using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class DemandProjectionTests
{
    private const string Street = "ba:street_fifthavenue";
    private const string Place = Street + " 57";
    private const string Hub = "Import Hub 11 23rd Street, Industry City";
    private const string Garment = "ba:itemname_classiccheapmaleclothing";
    private const string Bag = Wholesaler.PaperBag;
    private const decimal Base = 0.75m;

    private static readonly StoreSetup OneShift = new StoreSetup(8, 15, 7, 140, 43);
    private static readonly StoreSetup TwoShifts = new StoreSetup(8, 22, 14, 280, 43);
    private static readonly StoreSetup ThreeSeats = new StoreSetup(8, 22, 21, 420, 43);
    private static readonly StoreSetup FourSeats = new StoreSetup(8, 22, 28, 560, 43);

    [Fact]
    public void DemandProjection_uncensors_stockout_day_and_never_shrinks_below_prior_open_day()
    {
        // Harvest: 1.25.36 day 67 sold 129 bags; day 68 sold 68 in 3h and ran dry.
        var days = new[] { new DemandDay(67, 129, 7, false, OneShift), new DemandDay(68, 68, 3, true, OneShift) };
        var estimate = DemandProjection.ProjectedDaily(days, TwoShifts, Base);

        Assert.Equal(68, estimate.RawBurn);
        Assert.Equal(159, estimate.UncensoredBurn);
        Assert.Equal(318, estimate.ProjectedBurn);
        Assert.Equal("censored,capacity", estimate.ScaleReason);

        var thin = new[] { new DemandDay(67, 129, 7, false, OneShift), new DemandDay(68, 20, 3, true, OneShift) };
        Assert.Equal(258, DemandProjection.ProjectedDaily(thin, TwoShifts, Base).ProjectedBurn);

        var clean = new[] { new DemandDay(67, 129, 7, false, OneShift), new DemandDay(68, 100, 7, false, OneShift) };
        var steady = DemandProjection.ProjectedDaily(clean, OneShift, Base);
        Assert.Equal(100, steady.ProjectedBurn);
        Assert.Equal("", DemandProjection.Evidence(steady));
        Assert.Equal(0, DemandProjection.ProjectedDaily(null, OneShift).ProjectedBurn);
    }

    [Fact]
    public void DemandProjection_scales_for_hours_and_register_expansion()
    {
        var days = new[] { new DemandDay(67, 100, 7, false, OneShift) };
        var estimate = DemandProjection.ProjectedDaily(days, FourSeats, Base);

        Assert.Equal(4m, estimate.CapacityFactor);
        Assert.Equal(400, estimate.ProjectedBurn);
        Assert.Equal(" rawBurn=100 projBurn=400 scaleReason=capacity", DemandProjection.Evidence(estimate));

        // The building cap bounds the ratio, and shrinking never cuts below raw.
        var capped = DemandProjection.SetupOf(
            Registers(),
            Registers().Select(r => new RegisterShift(r.Id, "e" + r.Id, 8, 15)).ToArray(),
            30,
            43);
        Assert.Equal(210, capped.Throughput);
        Assert.Equal(1.5m, DemandProjection.CapacityFactor(OneShift, capped));
        Assert.Equal(1m, DemandProjection.CapacityFactor(FourSeats, OneShift));
    }

    [Fact]
    public void DemandProjection_applies_exact_marketing_promo_lift()
    {
        var days = new[] { new DemandDay(72, 195, 14, false, FourSeats) };
        var active = DemandProjection.ProjectedDaily(days, FourSeats.WithPromo(100), Base);

        Assert.Equal(1.50m / 1.0725m, active.MarketingLift);
        Assert.Equal(273, active.ProjectedBurn);
        Assert.Equal("marketing", active.ScaleReason);

        var memory = new DemandMemory();
        memory.QueuePromo(Place, 100, 79);
        var queued = DemandProjection.ProjectedDaily(days, memory.Planned(Place, FourSeats), Base);
        Assert.Equal(active.ProjectedBurn, queued.ProjectedBurn);
    }

    [Fact]
    public void DemandProjection_counts_days_to_the_tuesday_truck()
    {
        Assert.Equal(4, DemandProjection.RunwayDays(68, 8));
        Assert.Equal(3, DemandProjection.RunwayDays(69, 0));
        Assert.Equal(1, DemandProjection.RunwayDays(71, 0));
        Assert.Equal(8, DemandProjection.RunwayDays(71, 8));
        Assert.Equal(7, DemandProjection.RunwayDays(72, 0));
        Assert.Equal(71, DemandProjection.NextModifiableImportDay(70, 19));
        Assert.Equal(78, DemandProjection.NextModifiableImportDay(70, 20));

        Assert.True(DemandProjection.ImporterOnly(BusinessTypes.ClothingStore, Garment));
        Assert.False(DemandProjection.ImporterOnly(BusinessTypes.ClothingStore, Bag));
        Assert.False(DemandProjection.ImporterOnly(BusinessTypes.Gym, "ba:itemname_sodacan"));
        Assert.False(DemandProjection.ImporterOnly(BusinessTypes.LawFirm, Garment));
    }

    [Fact]
    public void DemandMemory_survives_a_reload()
    {
        var memory = new DemandMemory();
        memory.Observe(Place, 68, ThreeSeats);
        memory.Close(Place, 68, new[] { Bag });
        memory.Observe(Place, 68, OneShift);
        memory.QueueCapacity(Place, FourSeats);
        memory.QueuePromo(Place, 100, 72);

        var loaded = DemandMemory.Parse(memory.Serialize() + "D|broken|x|y|z|w\n");
        Assert.True(loaded.Find(Place, 68)!.Setup.Same(ThreeSeats));
        Assert.Contains(Bag, loaded.Find(Place, 68)!.Dry);
        Assert.Equal(28, loaded.Planned(Place, OneShift).RegisterHours);
        Assert.Equal(100, loaded.Planned(Place, OneShift).Promo);
        Assert.Equal(72, loaded.PromoUntil(Place));
    }

    [Fact]
    public void Chain_cp04_day69_step_change_bridges_bags_and_upsizes_monday_garment_import()
    {
        // Chain: cp_04 load → two-shift cover → stockout day → projected burn → bag bridge → Monday import
        // Harvest: 1.25.36 days 67-69 at 57 5th Ave.
        // Winner on day 69: the projected burn bridges bags where raw 68 did not.
        var memory = new DemandMemory();
        memory.Observe(Place, 67, OneShift);
        var crew = Plan(new[] { new RegisterShift("reg1", "ann", 8, 15) }, new[] { new HourVisit(12, 18) }, null);
        var expanded = DemandProjection.SetupOf(Registers(), crew.Shifts(), 75, 43);
        Assert.Equal(21, expanded.RegisterHours);
        memory.Observe(Place, 68, expanded);
        memory.Close(Place, 68, DemandProjection.DryItems(
            BusinessTypes.ClothingStore, new[] { Bag, Garment }, new Dictionary<string, int> { { Garment, 92 } }));

        var ticks = new List<SaleTick> { new(Bag, 67, 129), new(Garment, 67, 56), new(Bag, 68, 68), new(Garment, 68, 35) };
        var visits = new Dictionary<int, IReadOnlyList<HourVisit>> { { 68, Visits(8, 3) } };
        var sales = Project(memory, ticks, visits, expanded);
        var bags = sales.Single(s => s.Item == Bag);
        Assert.Equal(387, bags.Units);

        var days = DemandProjection.RunwayDays(69, 0);
        Assert.Equal(3, days);
        Assert.False(TypedHub.NeedWholesalerBridge(207, 9, 68, 0));
        Assert.True(TypedHub.NeedWholesalerBridge(207, 9, bags.Units, 0, days));
        Assert.True(TypedHub.NeedWholesalerBridge(0, 9, bags.Units, 207, DemandProjection.RunwayDays(69, 8)));
        Assert.Equal(" rawBurn=68 projBurn=387 scaleReason=censored,capacity", DemandProjection.Evidence(sales, Place, Bag));

        memory.Observe(Place, 69, expanded);
        memory.Close(Place, 69, new[] { Bag });
        ticks.Add(new SaleTick(Bag, 69, 206));
        ticks.Add(new SaleTick(Garment, 69, 104));
        visits[69] = Visits(8, 7);
        sales = Project(memory, ticks, visits, expanded);
        var order = Restock.OpeningCover(Garment, Restock.ClothingOrderDaily(Garment, sales));
        Assert.Equal(3432, order);
        Assert.Contains("scaleReason=censored", DemandProjection.FamilyEvidence(sales, "durables"));
    }

    [Fact]
    public void Chain_cp04_expansion_waits_for_the_presized_import()
    {
        // Chain: cp_04 load → supply_runway hold → pre-sized Monday import → Tuesday expansion
        // Harvest: cp_04 stock and 1.25.33 one-shift sales. Winner on day 68: the hold beats expansion.
        var memory = new DemandMemory();
        memory.Observe(Place, 67, OneShift);
        var ticks = new List<SaleTick> { new(Garment, 67, 56) };
        var posted = new[] { new RegisterShift("reg1", "ann", 8, 15) };
        var busy = new[] { new HourVisit(12, 18) };

        var held = Plan(posted, busy, Runway(memory, ticks, 132, 216, 68, 8));
        Assert.Equal("8-15", held.Cover);
        Assert.Equal(0, held.OpenSeats);
        Assert.Equal(21, held.Queued!.RegisterHours);
        Assert.EndsWith(
            " reason=supply_runway onHand=348 need=672 days=4 lift=3 item=" + Garment + " queuedHours=21",
            FlagshipOpen.CashierLine(68, 8, Street, 57, "d", held));

        memory.QueueCapacity(Place, held.Queued);
        memory.Observe(Place, 69, OneShift);
        ticks.Add(new SaleTick(Garment, 69, 70));
        var order = Restock.OpeningCover(Garment, Restock.ClothingOrderDaily(Garment, Project(memory, ticks, null, OneShift)));
        Assert.Equal(3465, order);

        // Monday 08:00: the import is in the hub but cannot reach the store today.
        var monday = Plan(posted, busy, Runway(memory, ticks, 150, order, 71, 8));
        Assert.Equal("8-15", monday.Cover);

        var tuesday = Plan(posted, busy, Runway(memory, ticks, 60, order, 72, 0));
        Assert.Null(tuesday.Held);
        Assert.Equal("8-22", tuesday.Cover);
        Assert.Equal(2, tuesday.StaffedRegisters);
    }

    [Fact]
    public void ConnectStores_refreshes_route_target_while_hub_is_short()
    {
        var needs = new[] { new GoodsNeed(Place, Garment) };
        var stops = new[] { new DeliveryStop(Hub, Place, Garment, null, "") };
        var holds = new[] { new WarehouseHold(Hub, "ba:street_twentythirdstreet", 11, Garment, 261) };
        var sales = new[] { new DailyUnits(Place, Garment, 72, 195) };
        Assert.Equal("short", Assert.Single(Supply.List(stops, holds, needs, sales).Unsupplied).Reason);
        Assert.Null(TypedHub.SpokeLink(Place, BusinessTypes.ClothingStore, "Clothingstore Hub", Hub, 9, 195, Garment, Hub, 261));

        var current = new[] { new StoreLink(Place, Hub, Garment, "", "", 451) };
        var link = Assert.Single(StoreConnect.Refresh(current, needs, sales));
        Assert.Equal(StoreConnect.SmartTarget(195), link.Target);
        Assert.Equal(Hub, link.Warehouse);
        Assert.Empty(StoreConnect.Refresh(new[] { link }, needs, sales));
        Assert.Empty(StoreConnect.Refresh(current, needs, sales, new[] { link }));
    }

    [Fact]
    public void Marketing_holds_on_supply_runway_when_midweek_stock_cannot_cover_lift_until_post_import_truck()
    {
        // Harvest: 1.25.36 day 73, 195 sold, 426 on the shelf and 261 in Import Hub.
        var dir = Path.Combine(Path.GetTempPath(), "runway-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var memory = new DemandMemory();
            memory.Observe(Place, 72, FourSeats);
            var ticks = new[] { new SaleTick(Garment, 72, 195) };
            var history = DemandProjection.History(memory, Place, Garment, ticks, null, FourSeats);
            var facts = Facts(new SupplyRunway(new[] { new RunwayStock(Garment, 426, 261, history) }, DemandProjection.RunwayDays(73, 0), FourSeats, Base));

            var pick = Marketing.Next(new[] { facts }, false, GameApi.Live());
            Assert.False(pick.Started);
            Assert.Equal("supply_runway", pick.Reason);
            var promo = Marketing.Cheapest(1000, 43, 1m, 1m).Promotion;
            Assert.Contains(" onHand=687 need=", Marketing.RecordHeld(dir, pick, 73));
            Assert.EndsWith(" targetPromo=" + promo, Marketing.RecordHeld(dir, pick, 73));

            memory.TrackPromo(Place, Marketing.QuoteFor(facts), 73, 0);
            Assert.Equal(promo, memory.Planned(Place, FourSeats).Promo);
            Assert.True(Project(memory, ticks, null, FourSeats).Single().Units > 195);

            var skip = MarketingMiss.RunwaySkip("", memory.QueuedPromo(Place), memory.PromoUntil(Place), 73);
            var store = new MarketingMissStore(BusinessTypes.ClothingStore, 43, 30, 75, 75, MarketingPeak.Actual, 40, Street, 57, skip);
            Assert.Equal(0, MarketingMiss.Count(new[] { store }).Floor);
            Assert.EndsWith(" miss=false skip=supply_runway", MarketingMiss.Record("", store, 73));
            Assert.Equal("", MarketingMiss.RunwaySkip("", promo, memory.PromoUntil(Place), 79));

            // Synthetic fixture: enough stock for the whole horizon.
            var stocked = Facts(new SupplyRunway(new[] { new RunwayStock(Garment, 426, 3000, history) }, 6, FourSeats, Base));
            Assert.True(Marketing.Next(new[] { stocked }, false, GameApi.Live()).Started);
            memory.TrackPromo(Place, Marketing.QuoteFor(stocked), 79, 0);
            Assert.Equal(0, memory.QueuedPromo(Place));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static MarketingStoreFacts Facts(SupplyRunway runway)
    {
        return new MarketingStoreFacts(Street, 57, true, true, false, 1000, 43, 1m, 1m, 38, 75, 380, 48000m, Base, MarketingPeak.Actual, 49, 43)
        {
            Runway = runway,
        };
    }

    private static List<DailyUnits> Project(
        DemandMemory memory,
        IReadOnlyList<SaleTick> ticks,
        IReadOnlyDictionary<int, IReadOnlyList<HourVisit>>? visits,
        StoreSetup live)
    {
        var sales = new List<DailyUnits>();
        Supply.FromStore(new List<GoodsNeed>(), sales, BusinessTypes.ClothingStore, Place, null, ticks);
        DemandProjection.ProjectStore(sales, memory, Place, ticks, visits, live, Base);
        return sales;
    }

    private static SupplyRunway Runway(DemandMemory memory, IReadOnlyList<SaleTick> ticks, int shelf, int hub, int day, int hour)
    {
        var history = DemandProjection.History(memory, Place, Garment, ticks, null, OneShift);
        return new SupplyRunway(new[] { new RunwayStock(Garment, shelf, hub, history) }, DemandProjection.RunwayDays(day, hour), OneShift, Base, hour >= 2);
    }

    private static CashierCoverPlan Plan(RegisterShift[] posted, HourVisit[] yesterday, SupplyRunway? runway)
    {
        var registers = Registers().Select(r => new RegisterBagStock(r.Id, 500)).ToArray();
        return FlagshipOpen.PlanCashiers(registers, 20, 75, posted, new[] { "ann", "ben", "cat" }, yesterday, null, runway);
    }

    private static RegisterSeat[] Registers()
    {
        return new[] { "reg1", "reg2", "reg3" }.Select(id => new RegisterSeat(id, 20)).ToArray();
    }

    private static HourVisit[] Visits(int first, int count)
    {
        return Enumerable.Range(first, count).Select(h => new HourVisit(h, 20)).ToArray();
    }
}
