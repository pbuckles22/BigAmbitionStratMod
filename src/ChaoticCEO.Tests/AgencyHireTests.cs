using System.Collections.Generic;
using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class AgencyHireTests
{
    [Fact]
    public void AgencyHire_rush_wins_when_cash_covers_both_speeds()
    {
        var api = GameApi.Live();
        var rush = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 500m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.True(rush.Order);
        Assert.Equal(1, rush.Days);
        Assert.Equal(500, rush.Price);
        Assert.Equal(2, rush.DueDay);
        Assert.Equal(8, rush.DueHour);
        Assert.Equal("anderson", rush.Agency);
        Assert.Equal("GameManager.ChangeMoneySafe", rush.Call);
        Assert.Equal("GameManager.ChangeMoneySafe", api.Call("agency pay"));
        Assert.Equal("ba:transaction_recruitmentcampaign", rush.Transaction);
        Assert.Contains("agency.ordered version=" + LoadLog.Version, rush.Line);
        Assert.Contains("price=500", rush.Line);
        Assert.Contains("days=1", rush.Line);
        Assert.Contains("candidates=1", rush.Line);
        Assert.Contains("due=2", rush.Line);
        Assert.Equal(1000, AgencyHire.Price(1, 2));
        Assert.DoesNotContain("HireCandidate", rush.Line);
        Assert.False(AgencyHire.Due(rush.DueDay, rush.DueHour, day: 1, hour: 8));
        Assert.True(AgencyHire.Due(rush.DueDay, rush.DueHour, day: 2, hour: 8));
        Assert.Equal(500, AgencyHire.Price(1, 1));
        Assert.Equal(2000, AgencyHire.Price(1, 4));
        Assert.Equal(50, AgencyHire.Price(10, 1));
    }

    [Fact]
    public void AgencyHire_slow_search_when_cash_covers_only_the_ten_day_fee()
    {
        var slow = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 499m,
            day: 1,
            hour: 16,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.True(slow.Order);
        Assert.Equal(10, slow.Days);
        Assert.Equal(50, slow.Price);
        Assert.Equal(11, slow.DueDay);
        Assert.Contains("price=50", slow.Line);
        Assert.Contains("days=10", slow.Line);
    }

    [Fact]
    public void AgencyHire_holds_when_cash_cannot_cover_the_slow_fee()
    {
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 49m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.False(held.Order);
        Assert.Equal("cash", held.Reason);
        Assert.Equal(0, held.Price);
        Assert.Contains("agency.missed version=" + LoadLog.Version, held.Line);
        Assert.Contains("reason=cash", held.Line);
        Assert.DoesNotContain("ChangeMoneySafe", held.Line);
    }

    [Fact]
    public void AgencyHire_holds_outside_weekday_agency_hours()
    {
        var early = Quote(day: 1, hour: 7, cash: 500m);
        var closed = Quote(day: 1, hour: 17, cash: 500m);
        var saturday = Quote(day: 6, hour: 8, cash: 500m);
        var sunday = Quote(day: 7, hour: 10, cash: 500m);
        var open = Quote(day: 8, hour: 8, cash: 500m);

        Assert.False(early.Order);
        Assert.Equal("hours", early.Reason);
        Assert.False(closed.Order);
        Assert.Equal("hours", closed.Reason);
        Assert.False(saturday.Order);
        Assert.Equal("hours", saturday.Reason);
        Assert.False(sunday.Order);
        Assert.Equal("hours", sunday.Reason);
        Assert.True(open.Order);
        Assert.Equal(9, open.DueDay);
    }

    [Fact]
    public void AgencyHire_advisor_attends_and_does_not_order()
    {
        var attend = AgencyHire.Decide(
            autopilot: false,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.False(attend.Order);
        Assert.Equal("attend", attend.Reason);
        var campaign = AgencyHire.Decide(
            autopilot: false,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: true,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);
        Assert.Equal("attend", campaign.Reason);
        Assert.False(campaign.Order);
        Assert.Contains("agency.attend version=" + LoadLog.Version, attend.Line);
        Assert.DoesNotContain("reason=", attend.Line);
        Assert.DoesNotContain("agency.ordered", attend.Line);
    }

    [Fact]
    public void AgencyHire_holds_until_basic_hr_is_done()
    {
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: false,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.False(held.Order);
        Assert.Equal("course", held.Reason);
        Assert.Contains("reason=course", held.Line);
    }

    [Fact]
    public void AgencyHire_holds_a_second_order_while_the_agency_campaign_is_open()
    {
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: true,
            skill: "ba:skill_cleaning",
            seat: "mop@14-22",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.False(held.Order);
        Assert.Equal("campaign", held.Reason);
        Assert.Equal(0, held.Price);
    }

    [Fact]
    public void AgencyHire_headhunter_campaign_floors_skill_at_the_roll_cap()
    {
        // RecruitmentCampaign rolls Random.Range(percentage, 50). Floor 50 so
        // HR training only has to climb 50 → 75 before the hunter can supervise.
        Assert.Equal(50f, AgencyHire.SkillFloor("ba:skill_headhunter"));
        Assert.Equal(20f, AgencyHire.SkillFloor("ba:skill_hrmanager"));
        Assert.Equal(20f, AgencyHire.SkillFloor("ba:skill_cleaning"));
        Assert.Equal(50f, AgencyHire.SkillFloor("ba:skill_deliverydriver"));
        Assert.Equal(50f, AgencyHire.SkillFloor("ba:skill_securityguard"));
    }

    [Fact]
    public void AgencyHire_security_guard_campaign_floors_skill_at_the_roll_cap()
    {
        // RecruitmentCampaign rolls Random.Range(percentage, 50). Floor 50 so
        // HR training only has to climb 50 → 100 before retail.guarded.
        Assert.Equal(50f, AgencyHire.SkillFloor(RetailSecurity.Skill));
        Assert.Equal(50f, AgencyHire.SkillFloor("ba:skill_securityguard"));
        Assert.Equal(20f, AgencyHire.SkillFloor("ba:skill_cleaning"));
        Assert.Equal(100, RetailSecurity.TrainingTarget);
        Assert.Equal(2, HrStaff.TrainingPerDay);
    }

    [Fact]
    public void AgencyHire_hq_role_needs_the_headquarters_course_and_an_office()
    {
        var course = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: true,
            hqCourse: false,
            hqOffice: true,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_headhunter",
            seat: "desk",
            street: "ba:street_fourthavenue",
            number: 41);
        var office = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: true,
            hqCourse: true,
            hqOffice: false,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_headhunter",
            seat: "desk",
            street: "ba:street_fourthavenue",
            number: 41);
        var hired = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: true,
            hqCourse: true,
            hqOffice: true,
            cash: 5000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_headhunter",
            seat: "desk",
            street: "ba:street_fourthavenue",
            number: 41);

        Assert.Equal("hq", course.Reason);
        Assert.Equal("office", office.Reason);
        Assert.True(hired.Order);
        Assert.Equal("workforce", hired.Agency);
        Assert.Equal(500, hired.Price);
    }

    [Fact]
    public void AgencyHire_pending_order_closes_when_the_hire_line_lands()
    {
        var ordered = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 500m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);
        var hired = AgencyHire.Hired(ordered, day: 2);
        var open = new[] { ordered.Line };
        var done = new[] { ordered.Line, hired };

        Assert.Contains("call=Helpers.EmployeeHelper.HireCandidate", hired);
        Assert.True(AgencyHire.Pending(open, "ba:street_seventhavenue", 15, "ba:skill_gymtrainer", "", out var due, out var hour, out var price, out var agency));
        Assert.Equal(2, due);
        Assert.Equal(8, hour);
        Assert.Equal(500, price);
        Assert.Equal("anderson", agency);
        Assert.True(AgencyHire.AgencyBusy(open, "anderson"));
        Assert.False(AgencyHire.Pending(done, "ba:street_seventhavenue", 15, "ba:skill_gymtrainer", "", out _, out _, out _, out _));
        Assert.False(AgencyHire.AgencyBusy(done, "anderson"));
    }

    [Fact]
    public void AgencyHire_rejects_part_time_when_the_seat_needs_full_time()
    {
        Assert.True(AgencyHire.FullTimeOnly("ba:skill_gymtrainer"));
        Assert.True(AgencyHire.AcceptsSchedule(new[] { AgencyHire.FullTimeDemand }, fullTimeOnly: true));
        Assert.True(AgencyHire.AcceptsSchedule(Array.Empty<string>(), fullTimeOnly: true));
        Assert.False(AgencyHire.AcceptsSchedule(new[] { AgencyHire.PartTimeDemand }, fullTimeOnly: true));
        Assert.True(AgencyHire.AcceptsSchedule(new[] { AgencyHire.PartTimeDemand }, fullTimeOnly: false));
    }

    [Fact]
    public void AgencyHire_orders_a_batch_for_two_seats_of_the_same_skill()
    {
        var batch = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5_000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "batch",
            street: "ba:street_seventhavenue",
            number: 15,
            candidates: 2);

        Assert.True(batch.Order);
        Assert.Equal(2, batch.Candidates);
        Assert.Equal(1_000, batch.Price);
        Assert.Contains("candidates=2", batch.Line);
        Assert.Contains("price=1000", batch.Line);
        var first = AgencyHire.Hired(batch, day: 2, seat: "mop@6-14");
        var second = AgencyHire.Hired(batch, day: 2, seat: "mop@14-22");
        var open = new[] { batch.Line, first };
        Assert.True(AgencyHire.Pending(open, "ba:street_seventhavenue", 15, "ba:skill_cleaning", "", out _, out _, out _, out _));
        Assert.False(AgencyHire.Pending(new[] { batch.Line, first, second }, "ba:street_seventhavenue", 15, "ba:skill_cleaning", "", out _, out _, out _, out _));
    }

    [Fact]
    public void AgencyHire_two_same_seat_hires_the_same_day_write_two_lines()
    {
        // Live 1.25.13 day 20: two Anderson drivers hired to seat=wh-driver.
        // The second agency.hired line matched the first and ceo.log kept one.
        var batch = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5_000m,
            day: 19,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_deliverydriver",
            seat: "batch",
            street: "ba:street_twentythirdstreet",
            number: 11,
            candidates: 2);
        var first = AgencyHire.Hired(batch, day: 20, seat: "wh-driver", employee: "HslLVcfqEkKG43bxvJpWQA==");
        var second = AgencyHire.Hired(batch, day: 20, seat: "wh-driver", employee: "DK56z4QeFk2gADGWfjZV0A==");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-agency-" + Guid.NewGuid().ToString("N")));
        try
        {
            AgencyHire.Record(dir.FullName, first);
            AgencyHire.Record(dir.FullName, second);
            var lines = LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName));
            Assert.NotEqual(first, second);
            Assert.Contains("employee=HslLVcfqEkKG43bxvJpWQA==", first);
            Assert.Contains("employee=DK56z4QeFk2gADGWfjZV0A==", second);
            Assert.Equal(2, lines.Count(line => line.StartsWith("agency.hired ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_two_warehouse_driver_hires_close_the_two_candidate_campaign()
    {
        // Chain: gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair
        // Winner after two same-day wh-driver hires: campaign closed. One dropped hired line leaves the order pending.
        var batch = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5_000m,
            day: 19,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_deliverydriver",
            seat: "batch",
            street: "ba:street_twentythirdstreet",
            number: 11,
            candidates: 2);
        var first = AgencyHire.Hired(batch, day: 20, seat: "wh-driver", employee: "HslLVcfqEkKG43bxvJpWQA==");
        var second = AgencyHire.Hired(batch, day: 20, seat: "wh-driver", employee: "DK56z4QeFk2gADGWfjZV0A==");

        Assert.True(batch.Order);
        Assert.Equal(2, batch.Candidates);
        Assert.True(AgencyHire.Pending(new[] { batch.Line, first }, "ba:street_twentythirdstreet", 11, "ba:skill_deliverydriver", "", out _, out _, out _, out _));
        Assert.False(AgencyHire.Pending(new[] { batch.Line, first, second }, "ba:street_twentythirdstreet", 11, "ba:skill_deliverydriver", "", out _, out _, out _, out _));
        Assert.Empty(AgencyHire.OpenOrders(new[] { batch.Line, first, second }));
    }

    [Fact]
    public void AgencyHire_records_a_miss_once()
    {
        var held = Quote(day: 6, hour: 8, cash: 500m);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-agency-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = AgencyHire.Record(dir.FullName, held.Line);
            var again = AgencyHire.Record(dir.FullName, held.Line);
            Assert.Equal(first, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("agency.missed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_course_paid_agency_fee_hire()
    {
        // Chain: course.needed → enroll → course.paid → agency fee → hire
        var lot = new BareLeaseFact(true, BareLease.EmptyType, "ba:street_ninthavenue", 19);
        Assert.True(BareLease.IsBare(lot));
        var place = lot.Street + " " + lot.Number.ToString();
        var priors = new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") };
        var needed = FitOut.Decide(priors, place, FitOutProgress.Bare(), "Market Demands");
        var enrolled = CourseTake.Enroll(needed.Gate, 1, "ba:street_fourthavenue", 7);
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 8,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 1,
            street: "ba:street_fourthavenue",
            number: 7);
        var agency = AgencyHire.Decide(
            autopilot: true,
            basicHr: paid.Take,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m - paid.Price,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);
        var hired = AgencyHire.Hired(agency, day: agency.DueDay);

        Assert.Equal("market-demands", needed.Gate);
        Assert.Equal("market-demands", enrolled.Course);
        Assert.True(paid.Take);
        Assert.Equal(300, paid.Price);
        Assert.Contains("course.taken", paid.Line);
        Assert.True(agency.Order);
        Assert.Equal(500, agency.Price);
        Assert.Equal(1, agency.Candidates);
        Assert.Equal(4200m, 5000m - paid.Price - agency.Price);
        Assert.Contains("ba:transaction_recruitmentcampaign", agency.Line);
        Assert.Contains("candidates=1", agency.Line);
        Assert.Contains("call=GameManager.ChangeMoneySafe", agency.Line);
        Assert.False(AgencyHire.Due(agency.DueDay, agency.DueHour, day: 1, hour: 8));
        Assert.True(AgencyHire.Due(agency.DueDay, agency.DueHour, day: 2, hour: 8));
        Assert.Contains("agency.hired", hired);
        Assert.Contains("call=Helpers.EmployeeHelper.HireCandidate", hired);
    }

    [Fact]
    public void Chain_short_cash_after_tuition_does_not_hire()
    {
        // Chain: course.needed → enroll → course.paid → agency fee → hire held
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 300m,
            hour: 8,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 1,
            street: "ba:street_fourthavenue",
            number: 7);
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: paid.Take,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 300m - paid.Price,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.True(paid.Take);
        Assert.Equal(0m, 300m - paid.Price);
        Assert.False(held.Order);
        Assert.Equal("cash", held.Reason);
        Assert.Contains("agency.missed", held.Line);
        Assert.Equal("", AgencyHire.Hired(held, day: 2));
    }

    [Fact]
    public void Chain_saturday_after_a_paid_course_keeps_the_hire_held()
    {
        // Chain: course.paid → agency hours → hire held
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 8,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 6,
            street: "ba:street_fourthavenue",
            number: 7);
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: paid.Take,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m - paid.Price,
            day: 6,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@6-14",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.True(paid.Take);
        Assert.False(held.Order);
        Assert.Equal("hours", held.Reason);
        Assert.Contains("agency.missed", held.Line);
        Assert.Equal("", AgencyHire.Hired(held, day: 7));
    }

    [Fact]
    public void Claim_of_a_waiting_store_hire_counts_as_looking_to_hire()
    {
        // Live 1.24.3.8 day 23: agency.hired via Claim. Ready never ran, so the
        // next HR search never started even though the plan was at 20/20.
        try
        {
            AgencyHire.ResetSearch();
            Assert.False(AgencyHire.LookingToHire);

            AgencyHire.NoteClaim("ba:skill_gymtrainer");
            Assert.True(AgencyHire.LookingToHire);

            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_customerservice");
            Assert.True(AgencyHire.LookingToHire);

            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_cleaning");
            Assert.True(AgencyHire.LookingToHire);
        }
        finally
        {
            AgencyHire.ResetSearch();
        }
    }

    [Fact]
    public void ResetSearch_clears_the_looking_flag_after_the_hr_tick()
    {
        try
        {
            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_gymtrainer");
            Assert.True(AgencyHire.LookingToHire);
            AgencyHire.ResetSearch();
            Assert.False(AgencyHire.LookingToHire);
        }
        finally
        {
            AgencyHire.ResetSearch();
        }
    }

    [Fact]
    public void Claim_of_an_hr_manager_does_not_count_as_looking_to_hire()
    {
        try
        {
            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_hrmanager");
            Assert.False(AgencyHire.LookingToHire);

            AgencyHire.NoteClaim("ba:skill_headhunter");
            Assert.False(AgencyHire.LookingToHire);

            AgencyHire.NoteClaim("");
            Assert.False(AgencyHire.LookingToHire);
        }
        finally
        {
            AgencyHire.ResetSearch();
        }
    }

    [Fact]
        public void Chain_one_manager_orders_the_training_pair_then_the_agency()
    {
        // Chain: first HR seated → pair order → agency orders the HR campaign
        try
        {
            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_gymtrainer");
            Assert.True(AgencyHire.LookingToHire);

            Assert.Equal(20, HrStaff.MaxEmployees(33f));
            Assert.True(HrStaff.SearchDue(staff: 18, cap: 20));

            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 19; i++)
            {
                var id = "s" + i.ToString("00");
                assigned.Add(id);
                staff.Add(new HrWorker(id, store: true, bound: true));
            }

            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdstreet 37",
                new[] { new HrDesk("hr-a", 33f, assigned) },
                spare: null,
                staff,
                23,
                "ba:street_thirdstreet",
                37);

            Assert.Equal(HrStep.Order, pick.Step);
            Assert.Equal("", pick.HiredLine);

            var order = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: AgencyHire.HqRole("ba:skill_hrmanager"),
                hqCourse: true,
                hqOffice: true,
                cash: 5000m,
                day: 23,
                hour: 8,
                campaignOpen: false,
                skill: "ba:skill_hrmanager",
                seat: "hq-hr",
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.True(order.Order);
            Assert.StartsWith("agency.ordered ", order.Line);
            Assert.Contains("skill=ba:skill_hrmanager", order.Line);
            Assert.Contains("agency=workforce", order.Line);
        }
        finally
        {
            AgencyHire.ResetSearch();
        }
    }

    [Fact]
        public void Chain_hr_claim_leaves_the_looking_flag_clear_and_the_pair_still_orders()
    {
        // Chain: HR claim → looking flag stays clear → one manager still orders the pair
        try
        {
            AgencyHire.ResetSearch();
            AgencyHire.NoteClaim("ba:skill_hrmanager");
            Assert.False(AgencyHire.LookingToHire);
            Assert.True(HrStaff.SearchDue(staff: 18, cap: 20));

            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 19; i++)
            {
                var id = "s" + i.ToString("00");
                assigned.Add(id);
                staff.Add(new HrWorker(id, store: true, bound: true));
            }

            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdstreet 37",
                new[] { new HrDesk("hr-a", 33f, assigned) },
                spare: null,
                staff,
                23,
                "ba:street_thirdstreet",
                37);

            Assert.Equal(HrStep.Order, pick.Step);

            var held = AgencyHire.Decide(
                autopilot: true,
                basicHr: true,
                hqRole: true,
                hqCourse: true,
                hqOffice: true,
                cash: 5000m,
                day: 23,
                hour: 8,
                campaignOpen: false,
                skill: "",
                seat: "hq-hr",
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.False(held.Order);
            Assert.DoesNotContain("agency.ordered", held.Line);
        }
        finally
        {
            AgencyHire.ResetSearch();
        }
    }

    [Fact]
    public void Chain_headquarters_course_without_an_office_does_not_hire()
    {
        // Chain: course.paid → agency office → hire held
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "headquarters",
            cash: 5000m,
            hour: 8,
            pricePerHour: 40,
            requiredMinutes: 480,
            day: 3,
            street: "ba:street_fourthavenue",
            number: 7);
        var held = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: AgencyHire.HqRole("ba:skill_headhunter"),
            hqCourse: paid.Take,
            hqOffice: false,
            cash: 5000m - paid.Price,
            day: 3,
            hour: 9,
            campaignOpen: false,
            skill: "ba:skill_headhunter",
            seat: "desk",
            street: "ba:street_fourthavenue",
            number: 41);

        Assert.True(paid.Take);
        Assert.True(AgencyHire.HqRole("ba:skill_headhunter"));
        Assert.False(AgencyHire.HqRole("ba:skill_gymtrainer"));
        Assert.False(held.Order);
        Assert.Equal("office", held.Reason);
        Assert.Equal("", AgencyHire.Hired(held, day: 4));
    }

    [Fact]
    public void Chain_second_skill_after_a_paid_course_orders_its_own_campaign()
    {
        // Chain: course.paid → agency campaign (cleaning) → agency campaign (gym trainer)
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 8,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 1,
            street: "ba:street_fourthavenue",
            number: 7);
        var first = AgencyHire.Decide(
            autopilot: true,
            basicHr: paid.Take,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m - paid.Price,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@6-14",
            street: "ba:street_seventhavenue",
            number: 15);
        var second = AgencyHire.Decide(
            autopilot: true,
            basicHr: paid.Take,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m - paid.Price - first.Price,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@14-22",
            street: "ba:street_seventhavenue",
            number: 15);

        Assert.True(paid.Take);
        Assert.True(first.Order);
        Assert.Equal(500, first.Price);
        Assert.True(second.Order);
        Assert.Equal(500, second.Price);
        Assert.Equal(2, second.DueDay);
        Assert.True(AgencyHire.AgencyBusy(new[] { first.Line }, "anderson"));
    }

    [Fact]
    public void AgencyHire_different_skills_at_one_agency_order_in_parallel()
    {
        // Chain: course.paid → agency campaign (cleaning) → agency campaign (gym trainer)
        var trainer = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5_000m,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15,
            candidates: 2);
        var cleaner = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5_000m - trainer.Price,
            day: 1,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@6-14",
            street: "ba:street_seventhavenue",
            number: 15,
            candidates: 2);

        Assert.True(trainer.Order);
        Assert.True(cleaner.Order);
        Assert.Equal("anderson", cleaner.Agency);
        Assert.Equal("ba:skill_cleaning", cleaner.Skill);
        Assert.True(AgencyHire.AgencyBusy(new[] { trainer.Line }, "anderson"));
    }

    [Fact]
    public void SampleHour_uses_the_weekday_window_and_does_not_latch_a_miss()
    {
        Assert.Equal(AgencyHire.OpenHour, AgencyHire.SampleHour(8, 22));
        Assert.Equal(AgencyHire.OpenHour, AgencyHire.SampleHour(1, 7));
        Assert.Equal(10, AgencyHire.SampleHour(1, 10));
        Assert.Equal(12, AgencyHire.SampleHour(6, 12));

        var missed = Quote(day: 8, hour: 22, cash: 500m);
        Assert.Equal("hours", missed.Reason);
        Assert.Equal(AgencyHire.OpenHour, AgencyHire.SampleHour(8, 22));
        var ordered = Quote(day: 8, hour: AgencyHire.SampleHour(8, 22), cash: 500m);
        Assert.True(ordered.Order);
        var weekend = Quote(day: 6, hour: AgencyHire.SampleHour(6, 12), cash: 500m);
        Assert.Equal("hours", weekend.Reason);
    }

    [Fact]
    public void OpenOrders_consumes_each_hire_against_that_order_only()
    {
        var first = CleanerOrder(day: 2);
        var hired = AgencyHire.Hired(first, 3);
        var second = CleanerOrder(day: 8);
        var open = AgencyHire.OpenOrders(new[] { first.Line, hired, second.Line });

        Assert.Single(open);
        Assert.Equal(second.DueDay, open[0].DueDay);
        Assert.Equal(1, open[0].Candidates);
    }

    [Fact]
    public void OpenOrders_leaves_the_unfilled_seats_on_a_larger_order()
    {
        var order = CleanerOrder(day: 2, candidates: 2);
        var hired = AgencyHire.Hired(order, 3);
        var open = AgencyHire.OpenOrders(new[] { order.Line, hired });

        Assert.Single(open);
        Assert.Equal(1, open[0].Candidates);
    }

    [Fact]
    public void Chain_store2_rent_samples_weekday_hours_and_keeps_the_new_cleaner_order()
    {
        // Chain: store2 rented → weekday sample → cleaner ordered → prior hire does not close it
        var seventh = new SiteCandidate(
            "ba:street_seventhavenue",
            22,
            familyOnStreet: 0,
            traffic: 40m,
            dailyRent: 30m,
            cost: 2000m);
        var rented = Where.DecideLaterStore(
            new[] { seventh },
            new[] { true },
            cash: 20000m,
            reserve: 0m);
        Assert.True(rented.Chosen);
        Assert.Equal(22, rented.Number);

        var hour = AgencyHire.SampleHour(day: 8, hour: 22);
        var order = AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 500m,
            day: 8,
            hour: hour,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@10-16",
            street: rented.Street,
            number: rented.Number);
        Assert.True(order.Order);
        Assert.Contains("street=" + rented.Street, order.Line);

        var earlier = CleanerOrder(day: 2);
        var hired = AgencyHire.Hired(earlier, 3);
        var open = AgencyHire.OpenOrders(new[] { earlier.Line, hired, order.Line });
        Assert.Single(open);
        Assert.Equal(order.DueDay, open[0].DueDay);
        Assert.Equal(rented.Number, open[0].Number);
    }

    private static AgencyPick CleanerOrder(int day, int candidates = 1)
    {
        return AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: 5000m,
            day: day,
            hour: 8,
            campaignOpen: false,
            skill: "ba:skill_cleaning",
            seat: "mop@10-16",
            street: "ba:street_seventhavenue",
            number: 22,
            candidates: candidates);
    }

    private static AgencyPick Quote(int day, int hour, decimal cash)
    {
        return AgencyHire.Decide(
            autopilot: true,
            basicHr: true,
            hqRole: false,
            hqCourse: false,
            hqOffice: false,
            cash: cash,
            day: day,
            hour: hour,
            campaignOpen: false,
            skill: "ba:skill_gymtrainer",
            seat: "board@6-14",
            street: "ba:street_seventhavenue",
            number: 15);
    }
}
