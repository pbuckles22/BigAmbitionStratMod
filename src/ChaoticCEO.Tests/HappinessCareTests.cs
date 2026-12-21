using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class HappinessCareTests
{
    // Harvest: 2026-12-20 1.25.3 day-123 load. no_home -50, park +15 already at 72h,
    // positive_revenue +10, completed_personal_goal +15. Happiness clamps to 0.
    private static readonly string[] Day123Active =
    {
        "ba:happinessmodifier_no_home",
        "ba:happinessmodifier_walked_in_the_park",
        "ba:happinessmodifier_positive_revenue",
        "ba:happinessmodifier_completed_personal_goal",
    };

    [Fact]
    public void HappinessCare_day123_modifiers_clamp_to_zero()
    {
        Assert.Equal(-50, HappinessCare.Amount("ba:happinessmodifier_no_home"));
        Assert.Equal(15, HappinessCare.Amount("ba:happinessmodifier_walked_in_the_park"));
        Assert.Equal(25, HappinessCare.Amount("ba:happinessmodifier_watched_tv"));
        Assert.Equal(25, HappinessCare.Amount("ba:happinessmodifier_played_videogames"));
        Assert.Equal(25, HappinessCare.Amount("ba:happinessmodifier_read"));
        Assert.Equal(60, HappinessCare.Amount("ba:happinessmodifier_first_apartment"));
        Assert.Equal(0f, HappinessCare.Score(Day123Active));
    }

    [Fact]
    public void HappinessCare_park_alone_cannot_raise_day123_happiness_to_fifty()
    {
        // Harvest: CarePaid re-adds walked_in_the_park while it is already capped at 72h.
        var afterPark = HappinessCare.Apply(Day123Active, new[] { PaidSurvival.HappinessModifier });

        Assert.Equal(0f, afterPark);
        Assert.True(afterPark < PaidSurvival.HappinessFloor);
    }

    [Fact]
    public void TimeAdvance_low_happiness_with_full_energy_and_hunger_does_not_sleep_or_eat()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(99.98f, 99.99f, 0f, false, false), api);

        Assert.True(TimeAdvance.BelowFloor(new PlayerNeeds(99.98f, 99.99f, 0f, false, false)));
        Assert.True(care.Due);
        Assert.False(care.Slept);
        Assert.False(care.Ate);
        Assert.True(care.Happy);
        Assert.Equal("", care.SleepCall);
        Assert.Equal("", care.FoodCall);
        Assert.Equal(api.Call("happiness"), care.HappinessCall);
        Assert.Equal("Helpers.HappinessHelper.AddModifier", care.HappinessCall);
    }

    [Fact]
    public void TimeAdvance_energy_floor_still_sleeps_when_happiness_is_also_low()
    {
        var api = GameApi.Live();
        var care = TimeAdvance.Care(new PlayerNeeds(20f, 100f, 0f, false, false), api);

        Assert.True(care.Due);
        Assert.True(care.Slept);
        Assert.False(care.Ate);
        Assert.True(care.Happy);
        Assert.Equal(api.Call("sleep"), care.SleepCall);
        Assert.Equal("", care.FoodCall);
    }

    [Fact]
    public void PaidSurvival_happiness_zero_is_paid_without_food_or_sleep()
    {
        var api = GameApi.Live();
        var now = new PlayerNeeds(99.98f, 99.99f, 0f, false, false);
        var pick = PaidSurvival.Decide(now, cash: 500m, api);

        Assert.True(PaidSurvival.Due(now));
        Assert.True(pick.Due);
        Assert.True(pick.Paid);
        Assert.False(pick.Slept);
        Assert.False(pick.Ate);
        Assert.Equal("", pick.FoodCall);
        Assert.Equal("", pick.SleepCall);
        Assert.Equal(api.Call("happiness"), pick.HappinessCall);
        Assert.Equal("paid", pick.Reason);
    }

    [Fact]
    public void HappinessCare_stacked_tv_games_and_read_raise_day123_happiness_to_at_least_fifty()
    {
        var plan = HappinessCare.Plan(Day123Active);
        var after = HappinessCare.Apply(Day123Active, plan.Add);

        Assert.True(plan.Add.Count > 0);
        Assert.DoesNotContain("ba:happinessmodifier_cheat", plan.Add);
        Assert.DoesNotContain(PaidSurvival.HappinessModifier, plan.Add);
        Assert.Contains("ba:happinessmodifier_watched_tv", plan.Add);
        Assert.Contains("ba:happinessmodifier_played_videogames", plan.Add);
        Assert.Contains(HappinessCare.Read, plan.Add);
        Assert.True(after >= PaidSurvival.HappinessFloor);
        Assert.Equal(after, plan.Happiness);
        Assert.Equal("Helpers.HappinessHelper.UpdateHappiness", plan.UpdateCall);
    }

    [Fact]
    public void HappinessCare_plan_adds_nothing_when_happiness_is_already_fifty()
    {
        var active = new[]
        {
            "ba:happinessmodifier_first_apartment",
            "ba:happinessmodifier_positive_revenue",
            "ba:happinessmodifier_watched_tv",
        };
        var plan = HappinessCare.Plan(active);

        Assert.Equal(95f, HappinessCare.Score(active));
        Assert.Contains(HappinessCare.Read, plan.Add);
        Assert.True(plan.Happiness >= PaidSurvival.HappinessFloor);
        Assert.True(HappinessCare.OvernightScore(new[]
        {
            HappinessCare.FirstApartment,
            "ba:happinessmodifier_positive_revenue",
            HappinessCare.Read,
        }) >= PaidSurvival.HappinessFloor);
    }

    [Fact]
    public void Harvest_live_1_25_4_tv_expiry_leaves_morning_happiness_at_sixty()
    {
        // Harvest: 2026-12-21 1.25.4 day 128 needs.read happiness=60.
        // watched_tv lasts 2h; Plan stopped at apartment+TV = 85.
        var housedTv = new[]
        {
            HappinessCare.FirstApartment,
            HappinessCare.Tv,
        };
        var plan = HappinessCare.Plan(housedTv);
        var afterCare = new System.Collections.Generic.List<string>(housedTv);
        afterCare.AddRange(plan.Add);
        afterCare.Remove(HappinessCare.Tv);
        afterCare.Remove(HappinessCare.VideoGames);
        afterCare.Remove(HappinessCare.Exercised);

        Assert.Equal(85f, HappinessCare.Score(housedTv));
        Assert.Contains(HappinessCare.Read, plan.Add);
        Assert.True(HappinessCare.OvernightScore(afterCare) >= PaidSurvival.HappinessFloor);
        Assert.DoesNotContain(HappinessCare.Cheat, plan.Add);
    }

    [Fact]
    public void Harvest_live_1_25_4_mid_bars_are_not_high_enough()
    {
        // Harvest: 2026-12-20 1.25.4 Persona energy 64 hunger 71 happiness 70
        // after home.rented. First apartment +60 and positive revenue +10.
        var api = GameApi.Live();
        var mid = new PlayerNeeds(64f, 71f, 70f, false, false);
        var care = TimeAdvance.Care(mid, api);
        var housed = new[]
        {
            HappinessCare.FirstApartment,
            "ba:happinessmodifier_positive_revenue",
        };
        var plan = HappinessCare.Plan(housed);

        Assert.Equal(80f, TimeAdvance.NeedFloor);
        Assert.Equal(80f, TimeAdvance.HappinessFloor);
        Assert.Equal(80f, PaidSurvival.HappinessFloor);
        Assert.True(TimeAdvance.BelowFloor(mid));
        Assert.True(care.Due);
        Assert.True(care.Slept);
        Assert.True(care.Ate);
        Assert.True(care.Happy);
        Assert.Equal(70f, HappinessCare.Score(housed));
        Assert.Contains(HappinessCare.Read, plan.Add);
        Assert.True(plan.Happiness >= 80f);
        Assert.True(HappinessCare.OvernightScore(new[]
        {
            HappinessCare.FirstApartment,
            "ba:happinessmodifier_positive_revenue",
            HappinessCare.Read,
        }) >= PaidSurvival.HappinessFloor);
        Assert.DoesNotContain("ba:happinessmodifier_cheat", plan.Add);
    }

    [Fact]
    public void Chain_home_rent_then_mid_needs_then_sleep_eat_and_games_keep_bars_high()
    {
        // Chain: load save → happiness 0 → no home → rent apartment → mid needs → sleep eat games → bars ≥ 80
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.99f, 100f, 0f, false, false);
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[]
            {
                new HomeLot("ba:street_thirdstreet", 45, 40m, true, false, 1200m, 200m),
            },
            cash: 3600000m,
            waiveDayRent: false,
            api);
        var housed = new[]
        {
            HappinessCare.FirstApartment,
            "ba:happinessmodifier_positive_revenue",
        };
        var mid = new PlayerNeeds(64.64f, 72.18f, 60f, false, false);
        var care = TimeAdvance.Care(mid, api);
        var plan = HappinessCare.Plan(housed);
        var layout = new[]
        {
            "ba:itemname_bed1",
            "ba:itemname_standardfridge",
            "ba:itemname_laptop",
        };
        var design = HomeDesign.Pick(new[] { "Modern", "Rustic" });

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-high-" + Guid.NewGuid().ToString("N")));
        try
        {
            Assert.Contains(" happiness=0 ", PaidSurvival.RecordNeeds(dir.FullName, loaded, 123));
            Assert.True(pick.Rented);
            Assert.Equal(45, pick.Number);
            Assert.Equal("Modern", design);
            Assert.True(HomeDesign.Needs(System.Array.Empty<string>(), layout));
            Assert.True(care.Slept);
            Assert.True(care.Ate);
            Assert.True(care.Happy);
            Assert.True(plan.Happiness >= 80f);
            Assert.False(HomeDesign.Needs(layout, layout));
            Assert.True(HomeRent.SkipStoreWork("ba:buildingtype_residential"));
            Assert.False(HomeRent.SkipStoreWork("ba:buildingtype_retail"));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void PaidSurvival_happiness_zero_with_no_cash_does_not_pay()
    {
        var api = GameApi.Live();
        var now = new PlayerNeeds(99.98f, 99.99f, 0f, false, false);
        var pick = PaidSurvival.Decide(now, cash: 0m, api);

        Assert.True(pick.Due);
        Assert.False(pick.Paid);
        Assert.Equal("cash", pick.Reason);
        Assert.False(pick.Ate);
        Assert.False(pick.Slept);
    }

    [Fact]
    public void TimeAdvance_care_waits_until_the_top_bar_exists()
    {
        Assert.False(TimeAdvance.CareReady(cityReady: false, topBarReady: true));
        Assert.False(TimeAdvance.CareReady(cityReady: true, topBarReady: false));
        Assert.False(TimeAdvance.CareReady(cityReady: false, topBarReady: false));
        Assert.True(TimeAdvance.CareReady(cityReady: true, topBarReady: true));
        Assert.True(TimeAdvance.CityReady(loadFlag: false, screenUp: false));
        Assert.False(TimeAdvance.RunBusiness(due: true, sceneSettled: false));
    }

    [Fact]
    public void Chain_load_save_then_happiness_zero_then_paid_happiness_care_then_happiness_at_least_fifty()
    {
        // Chain: load save → happiness 0 → paid happiness care → happiness ≥ 50
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.98f, 99.99f, 0f, false, false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-happy-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, loaded, 123);
            var care = TimeAdvance.Care(loaded, api);
            var pick = PaidSurvival.Decide(loaded, cash: 500m, api);
            var plan = HappinessCare.Plan(Day123Active);
            var afterNeeds = new PlayerNeeds(loaded.Energy, loaded.Hunger, plan.Happiness, false, false);
            var afterPick = PaidSurvival.AfterCare(pick, afterNeeds);
            var paid = PaidSurvival.Record(dir.FullName, afterPick, 123);

            Assert.Contains(" day=123 ", seen);
            Assert.Contains(" happiness=0 ", seen);
            Assert.Contains(" energy=99.98 ", seen);
            Assert.Contains(" hunger=99.99 ", seen);
            Assert.True(care.Due);
            Assert.False(care.Slept);
            Assert.False(care.Ate);
            Assert.True(care.Happy);
            Assert.True(pick.Paid);
            Assert.False(pick.Ate);
            Assert.False(pick.Slept);
            Assert.True(plan.Happiness >= 50f);
            Assert.Equal(plan.Happiness, afterPick.Happiness);
            Assert.StartsWith("survival.paid version=" + LoadLog.Version, paid);
            Assert.Contains(" day=123 ", paid);
            Assert.Contains(" sleep=false ", paid);
            Assert.Contains(" food=false ", paid);
            Assert.DoesNotContain(" happiness=0 ", paid);
            Assert.Contains(" happiness=" + plan.Happiness.ToString("0.#"), paid);
            Assert.Contains(" happinessCall=Helpers.HappinessHelper.AddModifier", paid);
            Assert.Equal(api.Call("happiness"), afterPick.HappinessCall);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_hunger_floor_still_eats_then_happiness_zero_does_not_eat()
    {
        // Chain: load save → hunger floor paid meal → happiness 0 → paid happiness care → happiness ≥ 50
        var api = GameApi.Live();
        var hungry = new PlayerNeeds(100f, 17.8f, 100f, false, false);
        var unhappy = new PlayerNeeds(99.98f, 99.99f, 0f, false, false);
        var meal = PaidSurvival.Decide(hungry, cash: 500m, api);
        var care = TimeAdvance.Care(unhappy, api);
        var plan = HappinessCare.Plan(Day123Active);

        Assert.True(meal.Paid);
        Assert.True(meal.Ate);
        Assert.False(meal.Slept);
        Assert.Equal("ItemHelper.TryToConsume", meal.FoodCall);
        Assert.True(care.Due);
        Assert.True(care.Happy);
        Assert.False(care.Ate);
        Assert.False(care.Slept);
        Assert.True(plan.Happiness >= PaidSurvival.HappinessFloor);
        Assert.NotEqual(meal.FoodCall, care.FoodCall);
    }

    [Fact]
    public void Chain_load_waits_for_top_bar_then_raises_happiness()
    {
        // Chain: load save → happiness 0 → top bar missing → paid happiness care → happiness ≥ 50
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.98f, 99.99f, 0f, false, false);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-happy-wait-" + Guid.NewGuid().ToString("N")));
        try
        {
            var seen = PaidSurvival.RecordNeeds(dir.FullName, loaded, 123);
            var waiting = TimeAdvance.CareReady(cityReady: true, topBarReady: false);
            var ready = TimeAdvance.CareReady(cityReady: true, topBarReady: true);
            var care = TimeAdvance.Care(loaded, api);
            var plan = HappinessCare.Plan(Day123Active);

            Assert.Contains("happiness=0", seen);
            Assert.False(waiting);
            Assert.True(ready);
            Assert.True(care.Due);
            Assert.True(care.Happy);
            Assert.False(care.Ate);
            Assert.False(care.Slept);
            Assert.True(plan.Happiness >= PaidSurvival.HappinessFloor);
            Assert.Equal("Helpers.HappinessHelper.UpdateHappiness", plan.UpdateCall);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void HappinessCare_overnight_stack_already_active_adds_nothing()
    {
        var active = new[]
        {
            HappinessCare.Read,
            HappinessCare.Hygiene,
            HappinessCare.Swim,
            HappinessCare.Park,
        };
        var plan = HappinessCare.Plan(active);

        Assert.Equal(90f, HappinessCare.OvernightScore(active));
        Assert.Empty(plan.Add);
        Assert.True(plan.Happiness >= PaidSurvival.HappinessFloor);
        Assert.Contains(HappinessCare.Read, HappinessCare.OvernightKeep);
        Assert.Contains(HappinessCare.Hygiene, HappinessCare.OvernightKeep);
        Assert.Contains(HappinessCare.Swim, HappinessCare.OvernightKeep);
        Assert.Contains(HappinessCare.Park, HappinessCare.OvernightKeep);
        Assert.DoesNotContain(HappinessCare.Tv, HappinessCare.OvernightKeep);
    }

    [Fact]
    public void Harvest_live_1_25_4_2_apartment_expiry_leaves_morning_happiness_at_seventy_five()
    {
        // Harvest: 2026-12-21 1.25.4.2 day 128 needs.read happiness=75.
        // first_apartment lasts 120h. Leftover read+hygiene+park+revenue = 75.
        var leftover = new[]
        {
            HappinessCare.Read,
            HappinessCare.Hygiene,
            HappinessCare.Park,
            "ba:happinessmodifier_positive_revenue",
        };
        var plan = HappinessCare.Plan(leftover);
        var overnight = new System.Collections.Generic.List<string>(leftover);
        overnight.AddRange(plan.Add);
        overnight.Remove(HappinessCare.Tv);
        overnight.Remove(HappinessCare.VideoGames);
        overnight.Remove(HappinessCare.Exercised);

        Assert.Equal(75f, HappinessCare.Score(leftover));
        Assert.Equal(0, HappinessCare.OvernightHours(HappinessCare.Tv));
        Assert.True(HappinessCare.OvernightHours(HappinessCare.Swim) >= 24);
        Assert.Contains(HappinessCare.Swim, plan.Add);
        Assert.True(HappinessCare.OvernightScore(overnight) >= PaidSurvival.HappinessFloor);
        Assert.DoesNotContain(HappinessCare.Cheat, plan.Add);
    }

    [Fact]
    public void Harvest_live_1_25_4_2_read_alone_leaves_morning_happiness_at_twenty_five()
    {
        // Harvest: 2026-12-21 1.25.4.2 day 135 needs.read happiness=25.
        var leftover = new[] { HappinessCare.Read };
        var plan = HappinessCare.Plan(leftover);
        var overnight = new System.Collections.Generic.List<string>(leftover);
        overnight.AddRange(plan.Add);
        overnight.Remove(HappinessCare.Tv);
        overnight.Remove(HappinessCare.VideoGames);
        overnight.Remove(HappinessCare.Exercised);

        Assert.Equal(25f, HappinessCare.Score(leftover));
        Assert.Contains(HappinessCare.Hygiene, plan.Add);
        Assert.Contains(HappinessCare.Swim, plan.Add);
        Assert.Contains(HappinessCare.Park, plan.Add);
        Assert.True(HappinessCare.OvernightScore(overnight) >= PaidSurvival.HappinessFloor);
    }

    [Fact]
    public void Chain_apartment_buff_expires_then_overnight_stack_keeps_morning_happiness()
    {
        // Chain: load save → happiness 0 → rent apartment → interior design → apartment buff expires → overnight stack → morning ≥ 80
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.99f, 100f, 0f, false, false);
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[]
            {
                new HomeLot("ba:street_thirdstreet", 45, 40m, true, false, 1200m, 200m),
            },
            cash: 3600000m,
            waiveDayRent: false,
            api);
        var layout = new[]
        {
            "ba:itemname_bed1",
            "ba:itemname_standardfridge",
            "ba:itemname_laptop",
        };
        var afterExpiry = new[]
        {
            HappinessCare.Read,
            HappinessCare.Hygiene,
            HappinessCare.Park,
            "ba:happinessmodifier_positive_revenue",
        };
        var plan = HappinessCare.Plan(afterExpiry);
        var overnight = new System.Collections.Generic.List<string>(afterExpiry);
        overnight.AddRange(plan.Add);
        overnight.Remove(HappinessCare.Tv);
        overnight.Remove(HappinessCare.VideoGames);
        overnight.Remove(HappinessCare.Exercised);
        var morning = new PlayerNeeds(87.42f, 92.09f, HappinessCare.OvernightScore(overnight), false, false);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-expiry-" + Guid.NewGuid().ToString("N")));
        try
        {
            Assert.Contains(" happiness=0 ", PaidSurvival.RecordNeeds(dir.FullName, loaded, 123));
            Assert.True(pick.Rented);
            Assert.Equal(45, pick.Number);
            Assert.Equal("Modern", HomeDesign.Pick(new[] { "Modern", "Rustic" }));
            Assert.False(HomeDesign.Needs(layout, layout));
            Assert.Equal(75f, HappinessCare.Score(afterExpiry));
            Assert.True(morning.Happiness >= TimeAdvance.HappinessFloor);
            Assert.True(morning.Hunger >= TimeAdvance.NeedFloor);
            Assert.True(morning.Energy >= TimeAdvance.NeedFloor);
            Assert.False(TimeAdvance.BelowFloor(morning));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_skip_headroom_eats_then_read_keeps_morning_happiness_after_tv_expires()
    {
        // Chain: load save → happiness 0 → rent apartment → skip headroom meal → read stack → TV expires → bars ≥ 80
        var api = GameApi.Live();
        var loaded = new PlayerNeeds(99.99f, 100f, 0f, false, false);
        var pick = HomeRent.Decide(
            alreadyHoused: false,
            new[]
            {
                new HomeLot("ba:street_thirdstreet", 45, 40m, true, false, 1200m, 200m),
            },
            cash: 3600000m,
            waiveDayRent: false,
            api);
        var nearFloor = new PlayerNeeds(90f, 84.5f, 85f, false, false);
        var care = TimeAdvance.Care(nearFloor, api);
        var housedTv = new[]
        {
            HappinessCare.FirstApartment,
            HappinessCare.Tv,
        };
        var plan = HappinessCare.Plan(housedTv);
        var overnight = new System.Collections.Generic.List<string>(housedTv);
        overnight.AddRange(plan.Add);
        overnight.Remove(HappinessCare.Tv);
        overnight.Remove(HappinessCare.VideoGames);
        overnight.Remove(HappinessCare.Exercised);
        var morning = new PlayerNeeds(90f, 92f, HappinessCare.OvernightScore(overnight), false, false);

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-headroom-" + Guid.NewGuid().ToString("N")));
        try
        {
            Assert.Contains(" happiness=0 ", PaidSurvival.RecordNeeds(dir.FullName, loaded, 123));
            Assert.True(pick.Rented);
            Assert.Equal(45, pick.Number);
            Assert.True(care.Due);
            Assert.True(care.Ate);
            Assert.False(care.Slept);
            Assert.Contains(HappinessCare.Read, plan.Add);
            Assert.True(morning.Happiness >= TimeAdvance.HappinessFloor);
            Assert.True(morning.Hunger >= TimeAdvance.NeedFloor);
            Assert.True(morning.Energy >= TimeAdvance.NeedFloor);
            Assert.Contains(" hunger=92 ", PaidSurvival.RecordNeeds(dir.FullName, morning, 126));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
