using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class StoreHealthTests
{
    private static readonly string[] GiftStock = Wholesaler.GiftShopWholesalersStock().ToArray();

    [Fact]
    public void StoreHealth_assess_locks_each_G1_to_G5_from_fixture_facts()
    {
        // Harvest: day-14 Temporarily Closed + empty panels + flat customers while Alerts proxy lied green.
        var closed = StoreHealth.Assess(Facts(temporarilyClosed: true));
        var emptyBags = StoreHealth.Assess(
            Facts(
                cargo: Cargo(
                    ("ba:itemname_cheapgift", 10),
                    ("ba:itemname_cheapflower", 10),
                    ("ba:itemname_sodacan", 10),
                    ("ba:itemname_umbrella", 10),
                    ("ba:itemname_paperbag", 0))));
        var unstaffed = StoreHealth.Assess(Facts(registerStaffed: false, cleanerStaffed: true));
        var lowSat = StoreHealth.Assess(Facts(satisfaction: 49f));
        var noSales = StoreHealth.Assess(Facts(scheduledOpen: true, customers: 0, revenue: 0m));
        var lostMoney = StoreHealth.Assess(Facts(openDayProfits: new[] { 80m, 90m, -6m }));
        var shortProof = StoreHealth.Assess(Facts(openDayProfits: new[] { 10m, -20m, 5m }));
        var ready = StoreHealth.Assess(Facts());

        Assert.False(closed.Open);
        Assert.False(closed.Ready);
        Assert.False(emptyBags.Stocked);
        Assert.False(emptyBags.Ready);
        Assert.False(unstaffed.Staffed);
        Assert.False(lowSat.Staffed);
        Assert.False(noSales.Selling);
        Assert.False(lostMoney.Profitable);
        Assert.False(shortProof.Profitable);
        Assert.True(ready.Ready);
        Assert.Equal("ba:street_seventhavenue 30", ready.Place);
        Assert.True(StoreHealth.Assess(Facts(scheduledOpen: false, customers: 0, revenue: 0m)).Selling);
        Assert.Equal(StoreHealthGate.SatisfactionFloor, 50f);
        Assert.Equal(3, StoreHealthGate.ProfitProofDays);
    }

    [Fact]
    public void StoreHealth_fixture_cargo_proof_fails_when_any_layout_item_or_paperbag_is_missing()
    {
        // Harvest: umbrella / paperbag reds while gifts still on the panel.
        var missingUmbrella = StoreHealth.FixtureCargoProof(
            GiftStock,
            Cargo(
                ("ba:itemname_cheapgift", 5),
                ("ba:itemname_cheapflower", 5),
                ("ba:itemname_sodacan", 5),
                ("ba:itemname_paperbag", 5)));
        var overnight = StoreHealth.FixtureCargoProof(
            GiftStock,
            Cargo(
                ("ba:itemname_cheapgift", 5),
                ("ba:itemname_cheapflower", 5),
                ("ba:itemname_sodacan", 5),
                ("ba:itemname_paperbag", 5),
                ("ba:itemname_umbrella", 5)));

        Assert.False(missingUmbrella);
        Assert.True(overnight);
        Assert.False(StoreHealth.FixtureCargoProof(GiftStock, null));
        Assert.False(StoreHealth.FixtureCargoProof(null, Cargo(("ba:itemname_paperbag", 1))));
    }

    [Fact]
    public void StoreHeal_decide_picks_the_first_failed_gate_before_expansion()
    {
        Assert.Equal("reopen", StoreHeal.Decide(StoreHealth.Assess(Facts(temporarilyClosed: true))).Action);
        Assert.Equal(
            "restock",
            StoreHeal.Decide(
                StoreHealth.Assess(
                    Facts(
                        cargo: Cargo(
                            ("ba:itemname_cheapgift", 1),
                            ("ba:itemname_cheapflower", 1),
                            ("ba:itemname_sodacan", 1),
                            ("ba:itemname_umbrella", 1),
                            ("ba:itemname_paperbag", 0))))).Action);
        Assert.Equal("restaff", StoreHeal.Decide(StoreHealth.Assess(Facts(registerStaffed: false))).Action);
        Assert.Equal(
            "prices",
            StoreHeal.Decide(StoreHealth.Assess(Facts(scheduledOpen: true, customers: 0, revenue: 0m))).Action);
        Assert.Equal(
            "hold",
            StoreHeal.Decide(StoreHealth.Assess(Facts(openDayProfits: new[] { 40m, 40m, -1m }))).Action);
        Assert.False(StoreHeal.Decide(StoreHealth.Assess(Facts())).Chosen);
        Assert.False(StoreHeal.Decide(null).Chosen);
    }

    [Fact]
    public void StoreHealth_completed_day_sales_keep_prior_proof_when_morning_zeros()
    {
        // Harvest: day-roll morning customers=0 revenue=0 wiped g4 while yesterday sold.
        var morning = StoreHealth.CompletedDaySales(
            todayCustomers: 0,
            todayRevenue: 0m,
            priorCustomers: 14,
            priorRevenue: 420m);
        var live = StoreHealth.CompletedDaySales(9, 300m, 14, 420m);
        var cold = StoreHealth.CompletedDaySales(0, 0m, 0, 0m);

        Assert.Equal(14, morning.Customers);
        Assert.Equal(420m, morning.Revenue);
        Assert.Equal(9, live.Customers);
        Assert.Equal(300m, live.Revenue);
        Assert.Equal(0, cold.Customers);
        Assert.Equal(0m, cold.Revenue);
    }

    [Fact]
    public void StoreHealth_order_history_and_statements_prove_g4_g5_when_dailyIncomes_empty()
    {
        // Harvest: 1.17.1 soak had customers from units but revenue=0 profits= empty (dailyIncomes unused).
        var order = StoreHealth.OrderDaySales(totalCustomers: 141, totalRevenue: 1128m);
        Assert.Equal(141, order.Customers);
        Assert.Equal(1128m, order.Revenue);
        var profits = StoreHealth.StatementProfits(
            new[]
            {
                new FinancialDay(
                    2,
                    new[]
                    {
                        new StatementRow("ba:street_seventhavenue", 15, 400f, 100f, 50f, 20f, 0f, 0f, 80f),
                    }),
                new FinancialDay(
                    3,
                    new[]
                    {
                        new StatementRow("ba:street_seventhavenue", 15, 420f, 100f, 50f, 20f, 0f, 0f, 90f),
                    }),
                new FinancialDay(
                    4,
                    new[]
                    {
                        new StatementRow("ba:street_seventhavenue", 15, 450f, 100f, 50f, 20f, 0f, 0f, 100f),
                    }),
                new FinancialDay(
                    5,
                    new[]
                    {
                        new StatementRow("ba:street_seventhavenue", 15, 0f, 0f, 0f, 0f, 0f, 0f, 0f),
                    }),
            },
            "ba:street_seventhavenue",
            15,
            currentDay: 5);
        var completed = StoreHealth.DropIncompleteTail(profits, todayUnits: 0);
        Assert.Equal(new[] { 80m, 90m, 100m }, completed);
        var sales = StoreHealth.CompletedDaySales(0, 0m, order.Customers, order.Revenue);
        var health = StoreHealth.Assess(
            Facts(customers: sales.Customers, revenue: sales.Revenue, openDayProfits: completed));
        Assert.True(health.Selling);
        Assert.True(health.Profitable);
        Assert.True(health.Ready);
    }

    [Fact]
    public void StoreHealth_drop_incomplete_tail_clears_day_roll_zero_before_g5()
    {
        // Harvest: dailyIncomes ended with a fresh 0 at day.roll while ProfitProofDays already green.
        var kept = StoreHealth.DropIncompleteTail(new[] { 80m, 90m, 100m, 0m }, todayUnits: 0);
        var realZero = StoreHealth.DropIncompleteTail(new[] { 80m, 90m, 0m, 0m }, todayUnits: 0);
        var midDay = StoreHealth.DropIncompleteTail(new[] { 80m, 90m, 100m }, todayUnits: 5);

        Assert.Equal(new[] { 80m, 90m, 100m }, kept);
        Assert.Equal(new[] { 80m, 90m, 0m }, realZero);
        Assert.Equal(new[] { 80m, 90m, 100m }, midDay);
        Assert.True(StoreHealth.Assess(Facts(customers: 14, revenue: 420m, openDayProfits: kept)).Ready);
        Assert.False(StoreHealth.Assess(Facts(openDayProfits: new[] { 80m, 90m, 100m, 0m })).Profitable);
    }

    [Fact]
    public void Stall_decide_waits_StuckDays_then_remedies_then_pauses()
    {
        Assert.Equal(3, Stall.StuckDays);
        var unprofitable = StoreHealth.Assess(Facts(openDayProfits: new[] { 40m, 40m, -1m }));
        Assert.Equal("g5", Stall.FailedGate(unprofitable));
        Assert.False(Stall.Decide(unprofitable, falseDays: 2, tried: null).Chosen);
        var first = Stall.Decide(unprofitable, falseDays: Stall.StuckDays, tried: null);
        Assert.True(first.Chosen);
        Assert.False(first.Pause);
        Assert.Equal("g5", first.Gate);
        Assert.Equal("restock", first.Action);
        var second = Stall.Decide(unprofitable, falseDays: Stall.StuckDays, tried: new[] { "restock" });
        Assert.Equal("prices", second.Action);
        var stuck = Stall.Decide(
            unprofitable,
            falseDays: Stall.StuckDays,
            tried: new[] { "restock", "prices" });
        Assert.True(stuck.Pause);
        Assert.Equal("g5", stuck.Gate);
        Assert.Equal("", stuck.Action);
        Assert.False(Stall.Decide(StoreHealth.Assess(Facts()), Stall.StuckDays, null).Chosen);
    }

    [Fact]
    public void Chain_completed_day_ready_unlocks_expansion_and_stall_pauses_when_exhausted()
    {
        // Chain: morning zeros → completed-day sales → DropIncompleteTail → Ready → ExpansionAllowed
        //      → stuck g5 remedies → autopilot.paused reason=stuck
        var sales = StoreHealth.CompletedDaySales(0, 0m, 12, 400m);
        var profits = StoreHealth.DropIncompleteTail(new[] { 80m, 90m, 100m, 0m }, todayUnits: 0);
        var health = StoreHealth.Assess(
            Facts(customers: sales.Customers, revenue: sales.Revenue, openDayProfits: profits));
        var candidates = new[]
        {
            new OpenCandidate(
                "ba:businesstype_giftshop",
                "goods",
                40m,
                wholesalerSells: true,
                "specialty",
                ownedOfFamily: 1,
                familyHasWarehouse: false),
        };

        Assert.True(health.Ready);
        Assert.True(StoreHealthGate.ExpansionAllowed(new[] { health }));
        Assert.True(Open.Decide(1, candidates, 0m, new[] { health }).Chosen);

        var losing = StoreHealth.Assess(Facts(openDayProfits: new[] { 10m, 10m, -5m }));
        Assert.False(StoreHealthGate.ExpansionAllowed(new[] { losing }));
        Assert.False(Open.Decide(1, candidates, 0m, new[] { losing }).Chosen);
        var stuck = Stall.Decide(losing, Stall.StuckDays, new[] { "restock", "prices" });
        Assert.True(stuck.Pause);
        var line = Stall.PauseLine(losing.Place, stuck.Gate);
        Assert.Contains("autopilot.paused", line);
        Assert.Contains("reason=stuck", line);
        Assert.Contains("gate=g5", line);
        Assert.Contains("place=" + losing.Place, line);
    }

    [Fact]
    public void Stall_record_pause_writes_stuck_line()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-stall-pause-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = Stall.RecordPause(dir.FullName, "ba:street_seventhavenue 30", "g5");
            Assert.Contains("reason=stuck", written);
            Assert.Contains("gate=g5", written);
            Assert.Contains(written, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, recursive: true);
        }
    }

    [Fact]
    public void Delivery_mid_week_survival_sizes_contract_for_open_days_until_next_drop()
    {
        // Harvest: amount=70 sold out in ~1 open day; nextDeliveryDay jumped 2→8→15→22→29.
        Assert.Equal(2, Wholesaler.CoverOpenDays);
        Assert.Equal(70, Wholesaler.StageOneDailyBurn);
        Assert.Equal(140, Wholesaler.ContractAmount(Wholesaler.StageOneDailyBurn));
        Assert.Equal(50, Wholesaler.ContractAmount(dailyBurn: 0));
        Assert.Equal(50, Wholesaler.ContractAmount(dailyBurn: 5));
        Assert.Equal(280, Wholesaler.ItemAmount("ba:itemname_paperbag", Wholesaler.StageOneDailyBurn));
        Assert.Equal(140, Wholesaler.ItemAmount("ba:itemname_cheapgift", Wholesaler.StageOneDailyBurn));
        Assert.False(Wholesaler.MidWeekSurvives(onHand: 70, dailyBurn: 70, openDaysUntilNext: 6));
        Assert.True(Wholesaler.MidWeekSurvives(onHand: 140, dailyBurn: 70, openDaysUntilNext: 1));
        Assert.True(Wholesaler.MidWeekSurvives(onHand: 1, dailyBurn: 0, openDaysUntilNext: 6));
    }

    [Fact]
    public void Wholesaler_reschedule_trips_weekly_nextDeliveryDay_back_to_tomorrow()
    {
        // Harvest: day-24 routes still showed nextDeliveryDay=29 while paper bags were empty.
        Assert.True(Wholesaler.NeedsReschedule(currentDay: 24, nextDeliveryDay: 29));
        Assert.True(Wholesaler.NeedsReschedule(currentDay: 3, nextDeliveryDay: 8));
        Assert.False(Wholesaler.NeedsReschedule(currentDay: 24, nextDeliveryDay: 25));
        Assert.False(Wholesaler.NeedsReschedule(currentDay: 24, nextDeliveryDay: 24));
        Assert.Equal(25, Wholesaler.RescheduleDay(24));
        Assert.Equal(4, Wholesaler.RescheduleDay(3));
    }

    [Fact]
    public void StoreHealth_zero_amount_paperbag_cargo_fails_G2_while_other_items_remain()
    {
        // Harvest: day-24 alert "Cash Register is out of Paper Bag" while prior store.health kept g2=true.
        var counts = StoreHealth.CountCargoAmounts(
            new[]
            {
                new CargoAmount("ba:itemname_cheapgift", 40),
                new CargoAmount("ba:itemname_cheapflower", 40),
                new CargoAmount("ba:itemname_sodacan", 40),
                new CargoAmount("ba:itemname_umbrella", 40),
                new CargoAmount("ba:itemname_paperbag", 0),
            });
        var health = StoreHealth.Assess(Facts(cargo: counts));

        Assert.False(StoreHealth.FixtureCargoProof(GiftStock, counts));
        Assert.False(health.Stocked);
        Assert.Equal("restock", StoreHeal.Decide(health).Action);
    }

    [Fact]
    public void StoreHealth_clothing_store_with_empty_shelves_or_empty_needed_items_is_g2_false()
    {
        // Harvest: 1.25.23 Fifth Avenue 57 stayed g2=true with empty racks because clothing Catalog was empty.
        var catalog = Wholesaler.Catalog(BusinessTypes.ClothingStore);
        var emptyNeeded = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_fifthavenue 57",
                temporarilyClosed: false,
                Array.Empty<string>(),
                new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { -453m, -682m, -686m },
                businessType: BusinessTypes.ClothingStore));
        var emptyRacks = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_fifthavenue 57",
                temporarilyClosed: false,
                catalog,
                new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { -453m, -682m, -686m },
                businessType: BusinessTypes.ClothingStore));
        var gymEmpty = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_thirdstreet 60",
                temporarilyClosed: false,
                Array.Empty<string>(),
                new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 12,
                dailyRevenue: 400m,
                recentOpenDayProfits: new[] { 80m, 90m, 100m },
                businessType: BusinessTypes.Gym,
                completeWorkstations: 1));

        Assert.False(emptyNeeded.Stocked);
        Assert.Equal("g2", Stall.FailedGate(emptyNeeded));
        Assert.False(emptyRacks.Stocked);
        Assert.Equal("g2", Stall.FailedGate(emptyRacks));
        Assert.True(gymEmpty.Stocked);
    }

    [Fact]
    public void StoreHealth_clothing_g2_stays_false_when_paperbag_is_missing()
    {
        var catalog = Wholesaler.Catalog(BusinessTypes.ClothingStore);
        var cargo = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in catalog)
        {
            cargo[item] = item == "ba:itemname_paperbag" ? 0 : 8;
        }

        var health = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_fifthavenue 57",
                temporarilyClosed: false,
                catalog,
                cargo,
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: Array.Empty<decimal>(),
                businessType: BusinessTypes.ClothingStore));

        Assert.False(health.Stocked);
        Assert.Equal("g2", Stall.FailedGate(health));
    }

    [Fact]
    public void StoreHealth_jewelry_g2_stays_false_when_cheapjewelry_is_missing()
    {
        // Harvest: 1.28.5.2 8th Street 9 held expensive jewelry and paper bags
        // while cheapjewelry never landed. g2 stayed false and day 95 paused stuck.
        var catalog = Wholesaler.Catalog(BusinessTypes.JewelryStore);
        var cargo = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["ba:itemname_expensivejewelry"] = 355,
            ["ba:itemname_paperbag"] = 392,
            ["ba:itemname_cheapjewelry"] = 0,
        };

        var health = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                catalog,
                cargo,
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 43,
                dailyRevenue: 86843.68m,
                recentOpenDayProfits: new[] { 92196.76m, 90144.04m, 80191.85m },
                businessType: BusinessTypes.JewelryStore));

        Assert.False(health.Stocked);
        Assert.Equal("g2", Stall.FailedGate(health));
    }

    [Fact]
    public void StoreHealth_jewelry_g2_passes_when_cheap_expensive_and_bags_are_on_hand()
    {
        var catalog = Wholesaler.Catalog(BusinessTypes.JewelryStore);
        var cargo = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["ba:itemname_cheapjewelry"] = 25,
            ["ba:itemname_expensivejewelry"] = 355,
            ["ba:itemname_paperbag"] = 392,
        };

        var health = StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                catalog,
                cargo,
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 43,
                dailyRevenue: 86843.68m,
                recentOpenDayProfits: new[] { 92196.76m, 90144.04m, 80191.85m },
                businessType: BusinessTypes.JewelryStore));

        Assert.True(health.Stocked);
        Assert.NotEqual("g2", Stall.FailedGate(health));
    }

    [Fact]
    public void StoreHealth_line_names_each_gate_for_the_evidence_sink()
    {
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-store-health-" + Guid.NewGuid().ToString("N")));
        try
        {
            var health = StoreHealth.Assess(
                Facts(
                    cargo: Cargo(
                        ("ba:itemname_cheapgift", 1),
                        ("ba:itemname_cheapflower", 1),
                        ("ba:itemname_sodacan", 1),
                        ("ba:itemname_umbrella", 1),
                        ("ba:itemname_paperbag", 0))));
            var line = StoreHealth.Line(health);
            var written = StoreHealth.Record(dir.FullName, health);

            Assert.Equal(
                "store.health version=" + LoadLog.Version
                    + " place=ba:street_seventhavenue 30 g1=true g2=false g3=true g4=true g5=true ready=false"
                    + " customers=12 revenue=400 profits=80|90|100",
                line);
            Assert.Equal(line, written);
            Assert.Contains(line, LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.FullName)));
        }
        finally
        {
            Directory.Delete(dir.FullName, recursive: true);
        }
    }

    [Fact]
    public void Chain_store_health_assess_heal_blocks_open_until_ready()
    {
        // Chain: fixture cargo → G2 assess → Layer-1 heal → open blocked
        var facts = Facts(
            cargo: Cargo(
                ("ba:itemname_cheapgift", 8),
                ("ba:itemname_cheapflower", 8),
                ("ba:itemname_sodacan", 8),
                ("ba:itemname_umbrella", 0),
                ("ba:itemname_paperbag", 8)));
        var health = StoreHealth.Assess(facts);
        var heal = StoreHeal.Decide(health);
        var owned = new[] { health };
        var candidates = new[]
        {
            new OpenCandidate(
                "ba:businesstype_giftshop",
                "goods",
                40m,
                wholesalerSells: true,
                "specialty",
                ownedOfFamily: 1,
                familyHasWarehouse: false),
        };

        Assert.False(StoreHealth.FixtureCargoProof(GiftStock, facts.CargoOnHand));
        Assert.False(health.Stocked);
        Assert.False(health.Ready);
        Assert.Equal("restock", heal.Action);
        Assert.True(heal.Chosen);
        Assert.False(StoreHealthGate.ExpansionAllowed(owned));
        Assert.False(Open.Decide(1, candidates, 0m, owned).Chosen);

        var healthyFacts = Facts();
        var healthy = StoreHealth.Assess(healthyFacts);
        Assert.True(StoreHealth.FixtureCargoProof(GiftStock, healthyFacts.CargoOnHand));
        Assert.True(healthy.Ready);
        Assert.False(StoreHeal.Decide(healthy).Chosen);
        Assert.True(StoreHealthGate.ExpansionAllowed(new[] { healthy }));
        Assert.True(Open.Decide(1, candidates, 0m, new[] { healthy }).Chosen);
    }

    [Fact]
    public void Chain_delivery_amount_covers_mid_week_burn_before_open_gate()
    {
        // Chain: weekly next → reschedule tomorrow → amount from burn → G2 cargo → open allowed
        Assert.True(Wholesaler.NeedsReschedule(8, 15));
        var next = Wholesaler.RescheduleDay(8);
        Assert.Equal(9, next);
        var burn = Wholesaler.StageOneDailyBurn;
        var giftAmount = Wholesaler.ItemAmount("ba:itemname_cheapgift", burn);
        var bagAmount = Wholesaler.ItemAmount("ba:itemname_paperbag", burn);
        Assert.True(Wholesaler.MidWeekSurvives(giftAmount, burn, openDaysUntilNext: 1));
        Assert.True(Wholesaler.MidWeekSurvives(bagAmount, burn, openDaysUntilNext: 1));
        var cargo = Cargo(
            ("ba:itemname_cheapgift", giftAmount),
            ("ba:itemname_cheapflower", giftAmount),
            ("ba:itemname_sodacan", giftAmount),
            ("ba:itemname_paperbag", bagAmount),
            ("ba:itemname_umbrella", giftAmount));
        var health = StoreHealth.Assess(Facts(cargo: cargo, openDayProfits: new[] { 80m, 90m, 100m }));
        Assert.True(health.Ready);
        Assert.False(StoreHeal.Decide(health).Chosen);
        Assert.True(
            Open.Decide(
                1,
                new[]
                {
                    new OpenCandidate(
                        "ba:businesstype_giftshop",
                        "goods",
                        40m,
                        true,
                        "specialty",
                        1,
                        false),
                },
                0m,
                new[] { health }).Chosen);
    }

    [Fact]
    public void StoreHealth_a_selling_day_with_an_unseen_register_stays_unstaffed()
    {
        // Harvest: day 1497 served 82 customers after cashier.replaced and g3 stayed false.
        var health = StoreHealth.Assess(Facts(
            registerStaffed: false,
            cleanerStaffed: true,
            customers: 82,
            revenue: 2441m));
        Assert.False(health.Staffed);
        Assert.True(health.Selling);
        Assert.Equal(82, health.Customers);
    }

    [Fact]
    public void StoreHealth_scheduled_open_reads_todays_store_schedule_not_the_rented_flag()
    {
        // Harvest 19.4.3 (core-first audit finding 1): LiveDump passed scheduledOpen: !bare,
        // so a non-bare store on a scheduled closed day was treated as open.
        Assert.True(StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: true));
        Assert.False(StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: false));
        Assert.False(StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: null));
        // A bare lot never counts as open, even if its schedule says open.
        Assert.False(StoreHealth.ScheduledOpenToday(bare: true, todayIsOpen: true));
        Assert.False(StoreHealth.ScheduledOpenToday(bare: true, todayIsOpen: null));
    }

    [Fact]
    public void StoreHealth_closed_scheduled_day_with_no_sales_does_not_fail_selling_or_heal_prices()
    {
        // Harvest 19.4.3: a scheduled closed day with zero sales must not fire the prices heal.
        var closedToday = StoreHealth.Assess(Facts(scheduledOpen: false, customers: 0, revenue: 0m));

        Assert.True(closedToday.Selling);
        Assert.False(StoreHeal.Decide(closedToday).Chosen);
    }

    [Fact]
    public void StoreHealth_line_marks_g1_false_when_todays_schedule_is_closed()
    {
        // Harvest: 1.25.20 cp_03 day 27. Law Firm Saturday health stayed g1=true
        // while marketing.held reason=g1, and Walk-Soak failed alarm_selling_no_mkt.
        var closedToday = StoreHealth.Assess(Facts(scheduledOpen: false, customers: 45, revenue: 6165m));
        var line = StoreHealth.Line(closedToday);

        Assert.True(closedToday.Open);
        Assert.False(closedToday.ScheduledOpen);
        Assert.Contains("g1=false", line);
        Assert.Contains("g3=true", line);
    }

    [Fact]
    public void StoreHealth_dump_is_due_once_on_each_new_day()
    {
        // Harvest: 1.25.20 cp_03 day 27. Saturday marketing.held landed before
        // that morning's store.health, so Walk-Soak used Friday g1=true.
        Assert.True(StoreHealth.DumpDue(day: 27, lastDumpDay: 26));
        Assert.False(StoreHealth.DumpDue(day: 27, lastDumpDay: 27));
        Assert.False(StoreHealth.DumpDue(day: 0, lastDumpDay: 0));
    }

    [Fact]
    public void StoreHealth_open_dump_waits_for_post_truck_open_hour_and_skips_when_stocked()
    {
        // Harvest: 1.28.5.3 8th Street 9. Midnight cargo was 0; hour 2 landed
        // cheap jewelry. Rule 4 scores g2 at store open, after the truck.
        Assert.Equal(8, StoreHealth.OpenDumpHour);
        Assert.False(StoreHealth.OpenDumpDue(day: 95, hour: 0, lastOpenDumpDay: 94, anyUnstocked: true));
        Assert.False(StoreHealth.OpenDumpDue(day: 95, hour: 7, lastOpenDumpDay: 94, anyUnstocked: true));
        Assert.True(StoreHealth.OpenDumpDue(day: 95, hour: 8, lastOpenDumpDay: 94, anyUnstocked: true));
        Assert.False(StoreHealth.OpenDumpDue(day: 95, hour: 9, lastOpenDumpDay: 95, anyUnstocked: true));
        Assert.False(StoreHealth.OpenDumpDue(day: 95, hour: 8, lastOpenDumpDay: 94, anyUnstocked: false));
        Assert.False(StoreHealth.OpenDumpDue(day: 0, hour: 8, lastOpenDumpDay: 0, anyUnstocked: true));
    }

    [Fact]
    public void StoreHealth_any_unstocked_clears_after_post_truck_record_many()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ceo-open-health-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            Stall.Clear();
            var empty = JewelryHealth(cheap: 0);
            Assert.False(empty.Stocked);
            StoreHealth.RecordMany(tempDir, new[] { empty });
            Assert.NotNull(StoreHealth.Latest("ba:street_eighthstreet 9"));
            Assert.True(StoreHealth.AnyUnstocked());
            Assert.False(StoreHealth.Latest("ba:street_eighthstreet 9")!.Stocked);

            var filled = JewelryHealth(cheap: 73);
            var fresh = StoreHealth.RecordMany(tempDir, new[] { filled });
            Assert.Contains(fresh, line => line.Contains("g2=true"));
            Assert.False(StoreHealth.AnyUnstocked());
            Assert.True(StoreHealth.Latest("ba:street_eighthstreet 9")!.Stocked);
        }
        finally
        {
            StoreHealth.Reset();
            Stall.Clear();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Stall_track_holds_g2_until_open_hour_then_resets_when_stocked()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ceo-open-stall-" + Guid.NewGuid().ToString("N"));
        try
        {
            Stall.Clear();
            var empty = JewelryHealth(cheap: 0);
            var midnight93 = Stall.Track(tempDir, empty, day: 93, hour: 0);
            var midnight94 = Stall.Track(tempDir, empty, day: 94, hour: 0);
            var midnight95 = Stall.Track(tempDir, empty, day: 95, hour: 0);
            Assert.False(midnight93.Pause);
            Assert.False(midnight94.Pause);
            Assert.False(midnight95.Pause);
            Assert.False(midnight93.Chosen);
            Assert.False(midnight94.Chosen);
            Assert.False(midnight95.Chosen);

            var filled = JewelryHealth(cheap: 73);
            Assert.False(Stall.Track(tempDir, filled, day: 95, hour: 8).Pause);
            Assert.NotEqual("g2", Stall.FailedGate(filled));
        }
        finally
        {
            Stall.Clear();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void StoreHealth_open_scheduled_day_with_no_sales_still_fails_selling()
    {
        // Lock: the schedule relief only applies on a closed day. An open day with no sales still fails g4.
        var openToday = StoreHealth.Assess(Facts(scheduledOpen: true, customers: 0, revenue: 0m));

        Assert.False(openToday.Selling);
        Assert.Equal("prices", StoreHeal.Decide(openToday).Action);
    }

    [Fact]
    public void Chain_store_schedule_open_flag_drives_selling_heal_and_expansion()
    {
        // Chain: store schedule isOpen → ScheduledOpenToday → StoreFacts → Assess → StoreHeal.Decide → ExpansionAllowed
        var closedDay = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: false);
        var closedHealth = StoreHealth.Assess(Facts(scheduledOpen: closedDay, customers: 0, revenue: 0m));
        Assert.True(closedHealth.Selling);
        Assert.False(StoreHeal.Decide(closedHealth).Chosen);
        Assert.True(StoreHealthGate.ExpansionAllowed(new[] { closedHealth }));
        Assert.Contains("g1=false", StoreHealth.Line(closedHealth));

        var openDay = StoreHealth.ScheduledOpenToday(bare: false, todayIsOpen: true);
        var openHealth = StoreHealth.Assess(Facts(scheduledOpen: openDay, customers: 0, revenue: 0m));
        Assert.Equal("prices", StoreHeal.Decide(openHealth).Action);
        Assert.False(StoreHealthGate.ExpansionAllowed(new[] { openHealth }));

        var bareLot = StoreHealth.ScheduledOpenToday(bare: true, todayIsOpen: true);
        var bareHealth = StoreHealth.Assess(Facts(scheduledOpen: bareLot, customers: 0, revenue: 0m));
        Assert.True(bareHealth.Selling);
        Assert.False(StoreHeal.Decide(bareHealth).Chosen);
    }

    [Fact]
    public void StoreHealth_Reset_clears_dedupe_so_same_health_logs_again()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "chaotic-ceo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            var health = StoreHealth.Assess(Facts());
            StoreHealth.Record(tempDir, health);
            StoreHealth.Record(tempDir, health);

            var logPath = LoadLog.CeoLogPath(tempDir);
            Assert.Single(LoadLog.ReadAllLines(logPath));

            StoreHealth.Reset();
            StoreHealth.Record(tempDir, health);
            Assert.Equal(2, LoadLog.ReadAllLines(logPath).Length);
        }
        finally
        {
            StoreHealth.Reset();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void StoreHealth_ResetIfNewSave_clears_dedupe_only_when_save_instance_changes()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "chaotic-ceo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            var save1 = new object();
            var save2 = new object();
            var health = StoreHealth.Assess(Facts());

            StoreHealth.ResetIfNewSave(save1);
            StoreHealth.Record(tempDir, health);

            // Same save keeps dedupe active.
            StoreHealth.ResetIfNewSave(save1);
            StoreHealth.Record(tempDir, health);
            var logPath = LoadLog.CeoLogPath(tempDir);
            Assert.Single(LoadLog.ReadAllLines(logPath));

            // Null save does not clear dedupe.
            StoreHealth.ResetIfNewSave(null);
            StoreHealth.Record(tempDir, health);
            Assert.Single(LoadLog.ReadAllLines(logPath));

            // New save clears dedupe so the second new game logs its health line.
            StoreHealth.ResetIfNewSave(save2);
            StoreHealth.Record(tempDir, health);
            Assert.Equal(2, LoadLog.ReadAllLines(logPath).Length);
        }
        finally
        {
            StoreHealth.Reset();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Chain_second_new_game_in_one_boot_records_store_health_again()
    {
        // Chain: StoreFacts → StoreHealth.Assess → StoreHealth.ResetIfNewSave → StoreHealth.Record
        var tempDir = Path.Combine(Path.GetTempPath(), "chaotic-ceo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            StoreHealth.Reset();
            var firstGame = new object();
            var secondGame = new object();

            StoreHealth.ResetIfNewSave(firstGame);
            var firstHealth = StoreHealth.Assess(Facts(customers: 5, revenue: 120m));
            var firstLine = StoreHealth.Record(tempDir, firstHealth);
            StoreHealth.Record(tempDir, firstHealth);

            StoreHealth.ResetIfNewSave(secondGame);
            var secondHealth = StoreHealth.Assess(Facts(customers: 5, revenue: 120m));
            var secondLine = StoreHealth.Record(tempDir, secondHealth);

            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(tempDir));
            Assert.Equal(2, lines.Length);
            Assert.Equal(firstLine, lines[0]);
            Assert.Equal(secondLine, lines[1]);
        }
        finally
        {
            StoreHealth.Reset();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static StoreFacts Facts(
        bool temporarilyClosed = false,
        IReadOnlyDictionary<string, int>? cargo = null,
        bool registerStaffed = true,
        bool cleanerStaffed = true,
        float satisfaction = 80f,
        bool scheduledOpen = true,
        int customers = 12,
        decimal revenue = 400m,
        IReadOnlyList<decimal>? openDayProfits = null)
    {
        return new StoreFacts(
            "ba:street_seventhavenue 30",
            temporarilyClosed,
            GiftStock,
            cargo ?? FullCargo(),
            registerStaffed,
            cleanerStaffed,
            satisfaction,
            scheduledOpen,
            customers,
            revenue,
            openDayProfits ?? new[] { 80m, 90m, 100m });
    }

    private static StoreHealth JewelryHealth(int cheap)
    {
        return StoreHealth.Assess(
            new StoreFacts(
                "ba:street_eighthstreet 9",
                temporarilyClosed: false,
                Wholesaler.Catalog(BusinessTypes.JewelryStore),
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["ba:itemname_cheapjewelry"] = cheap,
                    ["ba:itemname_expensivejewelry"] = 355,
                    ["ba:itemname_paperbag"] = 392,
                },
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 80f,
                scheduledOpen: true,
                dailyCustomers: 53,
                dailyRevenue: 100493m,
                recentOpenDayProfits: new[] { 14472.42m, 98117.14m, 93364.61m },
                businessType: BusinessTypes.JewelryStore));
    }

    private static IReadOnlyDictionary<string, int> FullCargo()
    {
        return Cargo(
            ("ba:itemname_cheapgift", 50),
            ("ba:itemname_cheapflower", 50),
            ("ba:itemname_sodacan", 50),
            ("ba:itemname_paperbag", 50),
            ("ba:itemname_umbrella", 50));
    }

    private static IReadOnlyDictionary<string, int> Cargo(params (string Item, int Count)[] rows)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            map[row.Item] = row.Count;
        }

        return map;
    }
}
