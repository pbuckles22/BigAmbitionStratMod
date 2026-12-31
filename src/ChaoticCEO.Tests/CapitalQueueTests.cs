using System.Collections.Generic;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class CapitalQueueTests
{
    [Fact]
    public void CapitalQueue_pending_stamp_earmarks_cash_from_a_truck_upgrade()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m);
        var top = CapitalQueue.Top(new[] { stamp });
        Assert.NotNull(top);
        Assert.Equal(CapitalQueue.InFlight, top!.Tier);
        Assert.Equal("m1-stamp", top.Target);

        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        Assert.Equal(VehicleTier.Courier, VehicleTier.Pick(76f));
        var upgradeDue = WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m);
        Assert.True(WarehouseFill.Afford(upgradeDue, cash: 180_000m, reserve: 40_000m));
        Assert.False(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            top,
            CapitalQueue.Upgrade));
        Assert.True(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: 121_540m,
            top,
            CapitalQueue.InFlight));
    }

    [Fact]
    public void CapitalQueue_empty_slot_fill_stays_open_while_the_stamp_is_held()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m);
        var top = CapitalQueue.Top(new[] { stamp });
        Assert.True(CapitalQueue.HoldActive(available: 90_000m, top));
        Assert.True(CapitalQueue.CanSpend(
            cash: 130_000m,
            reserve: 40_000m,
            cost: VehicleTier.DashPrice,
            top,
            CapitalQueue.Survival));
        Assert.False(CapitalQueue.CanSpend(
            cash: 130_000m,
            reserve: 40_000m,
            cost: VehicleTier.CourierPrice,
            top,
            CapitalQueue.Upgrade));
    }

    [Fact]
    public void CapitalQueue_typed_hub_waits_when_the_stamp_cannot_be_paid()
    {
        var stamp = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m);
        var hub = new CapitalItem(CapitalQueue.Bottleneck, "clothing-hub", 40_000m);
        var top = CapitalQueue.Top(new[] { hub, stamp });
        Assert.Equal("m1-stamp", top!.Target);
        Assert.False(CapitalQueue.CanSpend(
            cash: 150_000m,
            reserve: 40_000m,
            cost: 40_000m,
            top,
            CapitalQueue.Bottleneck));
        Assert.Equal("self_fund", CapitalQueue.HoldReason(shortfall: 11_540m, dailyProfit: 12_000m));
        Assert.Equal("loan_denied", CapitalQueue.HoldReason(shortfall: 50_000m, dailyProfit: 12_000m));
        Assert.Equal(
            "capex.held version=" + LoadLog.Version
            + " day=37 target=m1-stamp tier=1 shortfall=31540 reason=self_fund",
            CapitalQueue.HoldLine(37, "m1-stamp", 1, 31_540m, "self_fund"));
    }

    [Fact]
    public void CapitalQueue_pending_factory_stamp_earmarks_cash_from_a_truck_upgrade()
    {
        var stamp = CapitalQueue.FactoryStamp(FactoryFit.StampDue("I1"));
        var top = CapitalQueue.Top(new[] { stamp! });
        Assert.NotNull(top);
        Assert.Equal(CapitalQueue.InFlight, top!.Tier);
        Assert.Equal("factory-stamp", top.Target);
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        var upgradeDue = WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m);
        Assert.True(WarehouseFill.Afford(upgradeDue, cash: 620_000m, reserve: 40_000m));
        Assert.False(CapitalQueue.CanSpend(
            cash: 620_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            top,
            CapitalQueue.Upgrade));
        Assert.True(CapitalQueue.CanSpend(
            cash: 620_000m,
            reserve: 40_000m,
            cost: FactoryFit.StampDue("I1"),
            top,
            CapitalQueue.InFlight));
    }

    [Fact]
    public void CapitalQueue_same_tier_keeps_the_larger_pending_cost()
    {
        var cheap = new CapitalItem(CapitalQueue.InFlight, "hub-stamp", 40_000m);
        var dear = new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m);
        var top = CapitalQueue.Top(new[] { cheap, dear });
        Assert.Equal("m1-stamp", top!.Target);
        Assert.Equal(121_540m, top.Cost);
    }

    [Fact]
    public void Chain_pending_m1_stamp_holds_typed_hub_rent()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp (Tier 1) → earmark cash → typed hub (Tier 2) held
        // Winner while the rented M1 still needs Competitive: stamp. A later typed hub stays held.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0));
        var top = CapitalQueue.Top(new[]
        {
            new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m),
            new CapitalItem(CapitalQueue.Bottleneck, "clothing-hub", 40_000m),
        });
        Assert.Equal("m1-stamp", top!.Target);
        Assert.True(TypedHub.ShouldSpawnTyped(
            warehouseSupplied: true,
            BusinessTypes.ClothingStore,
            typeHasHub: false,
            stopsUsed: 1,
            maxStops: 4));
        Assert.False(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: 40_000m,
            top,
            CapitalQueue.Bottleneck));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_pending_m1_stamp_holds_truck_upgrade_until_stamp_lands()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → pending M1 stamp (Tier 1) → earmark cash → truck upgrade (Tier 4) held → stamp lands → upgrade resumes
        // Winner while the rented M1 still needs Competitive: stamp. Dash→Courier stays held.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.ShouldFit(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0));
        var pending = new List<CapitalItem>
        {
            new CapitalItem(CapitalQueue.InFlight, "m1-stamp", 121_540m),
        };
        var top = CapitalQueue.Top(pending);
        Assert.Equal(CapitalQueue.InFlight, top!.Tier);

        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        var upgradeDue = WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m);
        Assert.False(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            top,
            CapitalQueue.Upgrade));
        Assert.True(RetailFlagship.ShouldStamp(
            owned: true,
            size: "M1",
            storageCount: 0,
            interior: 0,
            cash: 180_000m,
            reserve: 40_000m,
            layoutPrice: 121_540m,
            sold: 0m));

        pending.Clear();
        top = CapitalQueue.Top(pending);
        Assert.Null(top);
        Assert.True(CapitalQueue.CanSpend(
            cash: 120_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            top,
            CapitalQueue.Upgrade));
        WinRun.ClearPending();
    }

    [Fact]
    public void IntMemo_reuses_the_score_until_the_item_count_changes()
    {
        var memo = new IntMemo();
        var loads = 0;
        int Load()
        {
            loads++;
            return 100;
        }

        Assert.Equal(100, memo.Read("5th Avenue 57", 40, Load));
        Assert.Equal(100, memo.Read("5th Avenue 57", 40, Load));
        Assert.Equal(1, loads);
        Assert.Equal(100, memo.Read("5th Avenue 57", 52, Load));
        Assert.Equal(2, loads);
        Assert.Equal(2, memo.Loads);
    }

    [Fact]
    public void IntMemo_two_stores_keep_separate_scores()
    {
        var memo = new IntMemo();
        Assert.Equal(100, memo.Read("5th Avenue 57", 40, () => 100));
        Assert.Equal(83, memo.Read("Broadway 21", 40, () => 83));
        Assert.Equal(100, memo.Read("5th Avenue 57", 40, () => 0));
        Assert.Equal(83, memo.Read("Broadway 21", 40, () => 0));
        Assert.Equal(2, memo.Loads);
        memo.Reset();
        Assert.Equal(91, memo.Read("5th Avenue 57", 40, () => 91));
        Assert.Equal(1, memo.Loads);
    }

    [Fact]
    public void Chain_flagship_item_count_holds_then_rescored_interior()
    {
        // Chain: hub typed → M1 flagship stamp → interior 100 → same item count reuses the score
        // Winner when the item count is unchanged: cached interior. A new shelf count loads again.
        var memo = new IntMemo();
        var loads = 0;
        int Load()
        {
            loads++;
            return loads == 1 ? 83 : 100;
        }

        Assert.True(RetailFlagship.NeedsFinish(83));
        Assert.Equal(83, memo.Read("5th Avenue 57", 40, Load));
        Assert.Equal(83, memo.Read("5th Avenue 57", 40, Load));
        Assert.Equal(1, loads);
        Assert.Equal(100, memo.Read("5th Avenue 57", 41, Load));
        Assert.False(RetailFlagship.NeedsFinish(100));
        Assert.Equal(2, loads);
    }

    [Fact]
    public void PriceMemo_second_read_reuses_the_first_live_price()
    {
        var memo = new PriceMemo();
        var loads = 0;
        decimal Load()
        {
            loads++;
            return 121_540m;
        }

        Assert.Equal(121_540m, memo.Read(Load));
        Assert.Equal(121_540m, memo.Read(Load));
        Assert.Equal(1, loads);
        Assert.Equal(1, memo.Loads);
    }

    [Fact]
    public void PriceMemo_zero_live_price_retries_on_the_next_read()
    {
        var memo = new PriceMemo();
        var loads = 0;
        decimal Load()
        {
            loads++;
            return loads == 1 ? 0m : 121_540m;
        }

        Assert.Equal(0m, memo.Read(Load));
        Assert.Equal(121_540m, memo.Read(Load));
        Assert.Equal(2, loads);
    }

    [Fact]
    public void PriceMemoMap_loads_once_per_business_type_and_resets()
    {
        var memos = new PriceMemoMap();
        var clothingLoads = 0;
        var jewelryLoads = 0;
        decimal LoadClothing()
        {
            clothingLoads++;
            return 121_540m;
        }

        decimal LoadJewelry()
        {
            jewelryLoads++;
            return 252_870m;
        }

        Assert.Equal(121_540m, memos.Read(RetailFlagship.Type, LoadClothing));
        Assert.Equal(121_540m, memos.Read(RetailFlagship.Type, LoadClothing));
        Assert.Equal(252_870m, memos.Read(JewelryFlagship.Type, LoadJewelry));
        Assert.Equal(252_870m, memos.Read(JewelryFlagship.Type, LoadJewelry));
        Assert.Equal(1, clothingLoads);
        Assert.Equal(1, jewelryLoads);
        memos.Reset();
        Assert.Equal(121_540m, memos.Read(RetailFlagship.Type, LoadClothing));
        Assert.Equal(252_870m, memos.Read(JewelryFlagship.Type, LoadJewelry));
        Assert.Equal(2, clothingLoads);
        Assert.Equal(2, jewelryLoads);
    }

    [Fact]
    public void PriceMemo_reset_loads_the_live_price_again()
    {
        var memo = new PriceMemo();
        var loads = 0;
        decimal Load()
        {
            loads++;
            return 121_540m;
        }

        Assert.Equal(121_540m, memo.Read(Load));
        memo.Reset();
        Assert.Equal(121_540m, memo.Read(Load));
        Assert.Equal(2, loads);
        Assert.Equal(1, memo.Loads);
    }

    [Fact]
    public void CapitalQueue_pending_stamp_due_only_when_unfitted_or_rent_due()
    {
        Assert.True(CapitalQueue.NeedStampDue(
            unfitted: true,
            flagships: 1,
            gymHubReady: true,
            headquartersDiploma: true));
        Assert.True(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 0,
            gymHubReady: true,
            headquartersDiploma: true));
        Assert.False(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 1,
            gymHubReady: true,
            headquartersDiploma: true));
        Assert.False(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 0,
            gymHubReady: false,
            headquartersDiploma: true));
    }

    [Fact]
    public void Chain_driver_skill_75_fillslots_allow_reuses_cached_stamp_due()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → driver skill 75 → FillSlots upgrade Allow → cached M1 stamp due → truck upgrade (Tier 4) held
        // Winner: cached stamp due. A second FillSlots Allow does not reload the Competitive layout.
        WinRun.ClearPending();
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        Assert.True(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 0,
            gymHubReady: true,
            headquartersDiploma: true));

        var memo = new PriceMemo();
        var loads = 0;
        decimal LoadStampDue()
        {
            loads++;
            return 121_540m;
        }

        var stampDue = memo.Read(LoadStampDue);
        var top = CapitalQueue.Top(new[]
        {
            new CapitalItem(CapitalQueue.Growth, "m1-flagship", stampDue),
        });
        var upgradeDue = WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m);
        Assert.True(WarehouseFill.Afford(upgradeDue, cash: 180_000m, reserve: 40_000m));
        Assert.False(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            top,
            CapitalQueue.Upgrade));

        var again = memo.Read(LoadStampDue);
        Assert.Equal(stampDue, again);
        Assert.Equal(1, loads);
        Assert.False(CapitalQueue.CanSpend(
            cash: 180_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            CapitalQueue.Top(new[]
            {
                new CapitalItem(CapitalQueue.Growth, "m1-flagship", again),
            }),
            CapitalQueue.Upgrade));
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_fillslots_allow_skips_jewelry_quote_until_hub_then_reuses_cached_jewelry_stamp()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → driver skill 75 → FillSlots upgrade Allow → clothing stamp memo → jewelry hub missing skips jewelry quote → jewelry hub owned → cached jewelry stamp due
        // Winner: no jewelry layout load before Jewelrystore Hub. After the hub, a second FillSlots Allow reuses the jewelry Competitive price.
        WinRun.ClearPending();
        Assert.False(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: false,
            flagshipCount: 0,
            unfitted: false));
        Assert.True(JewelryFlagship.NeedsQueueQuote(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false));

        var memos = new PriceMemoMap();
        var jewelryLoads = 0;
        decimal LoadJewelryStamp()
        {
            jewelryLoads++;
            return 252_870m;
        }

        Assert.True(JewelryFlagship.TryQueue(
            jewelryHubOwned: true,
            flagshipCount: 0,
            unfitted: false,
            lotCost: 0m,
            stampDue: memos.Read(JewelryFlagship.Type, LoadJewelryStamp),
            finishDue: 0m,
            out var tier,
            out var target,
            out var cost));
        var top = CapitalQueue.Top(new[] { new CapitalItem(tier, target, cost) });
        Assert.Equal("jewelry-m1", top!.Target);
        var again = memos.Read(JewelryFlagship.Type, LoadJewelryStamp);
        Assert.Equal(252_870m, again);
        Assert.Equal(1, jewelryLoads);
        WinRun.ClearPending();
    }

    [Fact]
    public void Chain_fitted_flagship_skips_stamp_due_so_upgrade_can_spend()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → pick M1 75-cap → rent clothing flagship → stamp Competitive → fitted flagship skips stamp due → truck upgrade resumes
        // Winner: no pending stamp. Courier upgrade may spend leftover cash.
        WinRun.ClearPending();
        Assert.True(RetailFlagship.Fitted("M1", storageCount: 12, interior: 100));
        Assert.False(CapitalQueue.NeedStampDue(
            unfitted: false,
            flagships: 1,
            gymHubReady: true,
            headquartersDiploma: true));
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        var upgradeDue = WarehouseFill.Cost(VehicleTier.CourierPrice, deliveryFee: 0m);
        Assert.True(CapitalQueue.CanSpend(
            cash: 120_000m,
            reserve: 40_000m,
            cost: upgradeDue,
            CapitalQueue.Top(null),
            CapitalQueue.Upgrade));
        WinRun.ClearPending();
    }
}
