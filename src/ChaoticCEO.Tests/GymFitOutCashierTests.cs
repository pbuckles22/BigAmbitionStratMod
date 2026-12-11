using ChaoticCEO;

namespace ChaoticCEO.Tests;

// 10.5a.2: a Gym signs no wholesaler contract, so Cashier.Hire (which needs a signed contract) never
// succeeds for it. The fit-out cashier step then stayed open forever and, because TryFitOut targets the
// first incomplete rented store, every later store (Store 3 at 9th Avenue) was starved of layout and ops.
public class GymFitOutCashierTests
{
    [Fact]
    public void Cashier_is_needed_only_for_stores_that_sign_a_wholesaler_contract()
    {
        Assert.False(FitOut.CashierNeeded(BusinessTypes.Gym));
        Assert.True(FitOut.CashierNeeded(BusinessTypes.GiftShop));

        var gymRow = FitOut.Progress(BusinessTypes.Gym, true, true, true, true, cashierHired: false);
        Assert.True(gymRow.CashierHired);

        var giftRow = FitOut.Progress(BusinessTypes.GiftShop, true, true, true, true, cashierHired: false);
        Assert.False(giftRow.CashierHired);

        var giftHired = FitOut.Progress(BusinessTypes.GiftShop, true, true, true, true, cashierHired: true);
        Assert.True(giftHired.CashierHired);
    }

    [Fact]
    public void Chain_gym_store_three_reaches_fit_out_done_without_a_cashier_hire()
    {
        // Chain: Store 1 Ready → Store 2 gym layout/ops/capacity → Store 3 gym contract/cashier gate → fit-out done
        var api = GameApi.Live();
        var prior = new[] { StoreHealth.Healthy("ba:street_thirdstreet 54") };
        var place = "ba:street_ninthavenue 32";
        var rent = new BuildingRent("ba:street_ninthavenue", 32, true, api.Call("rent"));
        var layout = Starter.Choose(Starter.Catalog(), alreadyOpen: false, api);
        var signed = Wholesaler.Sign(rent, layout, Wholesaler.StageOne(), alreadySigned: false, api);
        var hired = Cashier.Hire(rent, layout, signed, alreadyHired: false, api);

        // The live cause: no contract is ever signed for a gym, so no cashier can be hired.
        Assert.False(signed.Signed);
        Assert.False(hired.Hired);
        Assert.Equal(BusinessTypes.Gym, layout.BusinessType);

        var progress = FitOut.Progress(
            layout.BusinessType,
            layout: true,
            ops: true,
            capacity: true,
            contract: !Modes.SignsContract(layout.BusinessType) || signed.Signed,
            cashierHired: false);
        var pick = FitOut.Decide(prior, place, progress, requiredCourse: "");

        Assert.False(pick.Chosen);
        Assert.Equal("", pick.Gate);
        Assert.Equal("", pick.Step);
    }

    [Fact]
    public void Chain_gift_shop_still_waits_on_cashier_until_hired()
    {
        // Control: retail that signs a contract keeps the cashier step.
        var prior = new[] { StoreHealth.Healthy("ba:street_thirdstreet 54") };
        var place = "ba:street_seventhavenue 26";
        var progress = FitOut.Progress(BusinessTypes.GiftShop, true, true, true, true, cashierHired: false);

        var pick = FitOut.Decide(prior, place, progress, requiredCourse: "");

        Assert.True(pick.Chosen);
        Assert.Equal("cashier", pick.Step);
    }
}
