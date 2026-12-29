using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class NightHealthTests
{
    [Fact]
    public void NightHealth_fails_empty_slots_before_drink_dry()
    {
        Assert.Equal("fail", NightHealth.Status(emptySlots: 2, drinkDry: 1, salesZero: 0, marketingMiss: 0));
        Assert.Equal("empty_slots", NightHealth.Reason(emptySlots: 2, drinkDry: 1, salesZero: 0, marketingMiss: 0));
        Assert.Equal("drink_dry", NightHealth.Reason(emptySlots: 0, drinkDry: 1, salesZero: 0, marketingMiss: 0));
        Assert.Equal("sales_zero", NightHealth.Reason(emptySlots: 0, drinkDry: 0, salesZero: 1, marketingMiss: 1));
        Assert.Equal("marketing_miss", NightHealth.Reason(emptySlots: 0, drinkDry: 0, salesZero: 0, marketingMiss: 1));
        Assert.Equal("pass", NightHealth.Status(0, 0, 0, 0));
        Assert.Equal("ok", NightHealth.Reason(0, 0, 0, 0));
        Assert.Equal(3, NightHealth.HoldDays);
    }

    [Fact]
    public void NightHealth_pending_upgrade_delivery_is_not_an_empty_slot()
    {
        // Harvest: 1.25.21 cp_03 day 37. Import Hub slot 1 sold the Dash, then
        // health.check emptySlots=1 before the Courier delivery landed.
        Assert.Equal(1, NightHealth.OpenSlots(slots: 2, filled: 1, pending: 0));
        Assert.Equal(0, NightHealth.OpenSlots(slots: 2, filled: 1, pending: 1));
        Assert.Equal(0, NightHealth.OpenSlots(slots: 1, filled: 0, pending: 1));
        Assert.Equal(1, NightHealth.OpenSlots(slots: 1, filled: 0, pending: 0));
        Assert.Equal("pass", NightHealth.Status(
            NightHealth.OpenSlots(slots: 2, filled: 1, pending: 1),
            drinkDry: 0,
            salesZero: 0,
            marketingMiss: 0));
    }

    [Fact]
    public void NightHealth_writes_health_check_once_per_day_line()
    {
        var root = Path.Combine(Path.GetTempPath(), "ChaoticCEO-NightHealth-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = NightHealth.Record(root, 33, 2, 1, 0, 0);
            var second = NightHealth.Record(root, 33, 2, 1, 0, 0);
            Assert.Contains("health.check version=" + LoadLog.Version, first);
            Assert.Contains("day=33 emptySlots=2 drinkDry=1 salesZero=0 marketingMiss=0 mktMissFloor=0 mktMissCap=0 status=fail reason=empty_slots", first);
            Assert.Equal(first, second);
            Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(root)));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_upgrade_refill_then_night_health_passes_when_slots_and_drinks_hold()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → empty slot refill from seated driver → nightly health.check
        Assert.True(VehicleTier.ShouldUpgrade(VehicleTier.Dash, 76f));
        var refill = VehicleTier.OrderSkill(0f, 76f);
        Assert.True(VehicleTier.ShouldOrder(true, false, false, 237_010.4m, 3_500m, refill));
        Assert.Equal("pass", NightHealth.Status(emptySlots: 0, drinkDry: 0, salesZero: 0, marketingMiss: 0));
        Assert.Equal("fail", NightHealth.Status(emptySlots: 2, drinkDry: 0, salesZero: 0, marketingMiss: 0));
        var pending = NightHealth.OpenSlots(slots: 2, filled: 1, pending: 1);
        Assert.Equal(0, pending);
        Assert.Equal("pass", NightHealth.Status(pending, 0, 0, 0));
        var line = NightHealth.Line(36, 0, 0, 0, 0);
        Assert.Contains("status=pass reason=ok", line);
    }
}
