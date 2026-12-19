using System.Collections.Generic;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class HeadhunterStaffTests
    {
        [Fact]
        public void MaxHrPlans_follows_the_game_skill_bands()
        {
            // HeadhunterHelper.CalculateMaxHrPlans: <75 → 0, >=75 → 1, 100 → 2.
            Assert.Equal(0, HeadhunterStaff.MaxHrPlans(0f));
            Assert.Equal(0, HeadhunterStaff.MaxHrPlans(74f));
            Assert.Equal(1, HeadhunterStaff.MaxHrPlans(75f));
            Assert.Equal(1, HeadhunterStaff.MaxHrPlans(99f));
            Assert.Equal(2, HeadhunterStaff.MaxHrPlans(100f));
        }

        [Fact]
        public void Needed_is_one_hunter_per_two_hr_managers()
        {
            Assert.Equal(0, HeadhunterStaff.Needed(0));
            Assert.Equal(0, HeadhunterStaff.Needed(1));
            Assert.Equal(1, HeadhunterStaff.Needed(2));
            Assert.Equal(2, HeadhunterStaff.Needed(3));
            Assert.Equal(2, HeadhunterStaff.Needed(4));
        }

        [Fact]
        public void Accepts_rejects_a_hunter_who_cannot_supervise_an_hr_plan()
        {
            Assert.False(HeadhunterStaff.Accepts(74f));
            Assert.True(HeadhunterStaff.Accepts(75f));
            Assert.True(HeadhunterStaff.Accepts(100f));
        }

        [Fact]
        public void Grow_holds_when_hq_is_not_fitted()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: false,
                hrManagers: 2,
                hunters: null,
                spare: new HuntPerson("hh-a", 100f, candidate: true),
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 18,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.None, pick.Step);
        }

        [Fact]
        public void Grow_holds_until_the_training_pair_is_seated()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 1,
                hunters: null,
                spare: new HuntPerson("hh-a", 100f, candidate: true),
                hrPlanIds: new[] { "plan-a" },
                day: 18,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.None, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Grow_orders_a_headhunter_after_the_hr_pair()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: null,
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 20,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.Order, pick.Step);
        }

        [Fact]
        public void Grow_hires_a_skill_100_hunter_for_the_pair()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: null,
                spare: new HuntPerson("hh-a", 100f, candidate: true),
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 20,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.Hire, pick.Step);
            Assert.Equal("hh-a", pick.HunterId);
            Assert.Equal(2, pick.MaxHrPlans);
            Assert.True(pick.ReplaceResign);
            Assert.True(pick.ReplaceRetire);
            Assert.Empty(pick.DealBreakers);
            Assert.Contains("headhunter.hired", pick.HiredLine);
            Assert.Contains("skill=100", pick.HiredLine);
        }

        [Fact]
        public void Grow_hires_a_campaign_candidate_below_skill_75()
        {
            // Harvest: 1.24.3.47 soak. Workforce rolls Random.Range(20, 50), so a
            // headhunter candidate cannot arrive at the supervise floor of 75.
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: null,
                spare: new HuntPerson("hh-low", 50f, candidate: true),
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 18,
                street: "ba:street_thirdstreet",
                number: 43);

            Assert.Equal(HuntStep.Hire, pick.Step);
            Assert.Equal("hh-low", pick.HunterId);
            Assert.Equal(0, pick.MaxHrPlans);
            Assert.Contains("headhunter.hired", pick.HiredLine);
            Assert.Contains("skill=50", pick.HiredLine);
            Assert.Empty(pick.BindHrPlans);
        }

        [Fact]
        public void Grow_holds_bind_until_the_hired_hunter_reaches_75()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-low", 50f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 19,
                street: "ba:street_thirdstreet",
                number: 43);

            Assert.Equal(HuntStep.None, pick.Step);
            Assert.Equal("", pick.BoundLine);
        }

        [Fact]
        public void Grow_does_not_reorder_while_a_hired_hunter_is_training()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-low", 62f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 25,
                street: "ba:street_thirdstreet",
                number: 43);

            Assert.NotEqual(HuntStep.Order, pick.Step);
            Assert.Equal(HuntStep.None, pick.Step);
        }

        [Fact]
        public void Grow_binds_after_training_reaches_75()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-low", 75f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 32,
                street: "ba:street_thirdstreet",
                number: 43);

            Assert.Equal(HuntStep.Bind, pick.Step);
            Assert.Equal("hh-low", pick.HunterId);
            Assert.Equal(1, pick.MaxHrPlans);
            Assert.Contains("headhunter.bound", pick.BoundLine);
        }

        [Fact]
        public void Grow_binds_both_hr_plans_when_the_hunter_is_skill_100()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-a", 100f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 21,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.Bind, pick.Step);
            Assert.Equal(new[] { "plan-a", "plan-b" }, pick.BindHrPlans);
            Assert.True(pick.ReplaceResign);
            Assert.True(pick.ReplaceRetire);
            Assert.Empty(pick.DealBreakers);
            Assert.Contains("headhunter.bound", pick.BoundLine);
            Assert.Contains("replace=true", pick.BoundLine);
            Assert.Contains("dealbreakers=0", pick.BoundLine);
        }

        [Fact]
        public void Grow_skill_80_covers_one_plan_and_orders_a_second_hunter()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-a", 80f, new[] { "plan-a" }) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 21,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.Order, pick.Step);
            Assert.Equal(1, HeadhunterStaff.MaxHrPlans(80f));
        }

        [Fact]
        public void Grow_four_hr_managers_need_a_second_hunter()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 4,
                hunters: new[] { new HuntDesk("hh-a", 100f, new[] { "plan-a", "plan-b" }) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b", "plan-c", "plan-d" },
                day: 30,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.Order, pick.Step);
            Assert.Equal(2, HeadhunterStaff.Needed(4));
        }

        [Fact]
        public void Grow_does_not_set_weekend_or_hours_dealbreakers()
        {
            var pick = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-a", 100f, new[] { "plan-a", "plan-b" }) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 21,
                street: "ba:street_thirdstreet",
                number: 37);

            Assert.Equal(HuntStep.None, pick.Step);
            Assert.DoesNotContain("ba:headhuntersdealbreaker_noweekends", pick.DealBreakers);
            Assert.DoesNotContain("ba:headhuntersdealbreaker_fulltime", pick.DealBreakers);
            Assert.Empty(pick.DealBreakers);
        }

        [Fact]
        public void Chain_hr_pair_then_headhunter_then_unbound_hr_zero()
        {
            // Chain: hr pair → campaign hire → train to 75 → bind → unboundHr=0
            var first = HrStaff.Decide(
                true,
                true,
                "ba:street_thirdstreet 37",
                "",
                0f,
                new HrPerson("hr-a", 40f, candidate: true),
                Staff("a", 8),
                18,
                "ba:street_thirdstreet",
                37);
            Assert.Equal(HrStep.Hire, first.Step);

            var firstBound = Bound(first.Bind);
            var second = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdstreet 37",
                new[] { new HrDesk(first.ManagerId, first.Skill, first.Bind) },
                new HrPerson("hr-b", 38f, candidate: true),
                Append(firstBound, Store("a08")),
                20,
                "ba:street_thirdstreet",
                37);
            Assert.Equal(HrStep.Hire, second.Step);

            var huntOrder = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: null,
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 20,
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.Equal(HuntStep.Order, huntOrder.Step);

            var huntHire = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: null,
                spare: new HuntPerson("hh-a", 50f, candidate: true),
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 21,
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.Equal(HuntStep.Hire, huntHire.Step);
            Assert.True(huntHire.ReplaceResign);
            Assert.Empty(huntHire.DealBreakers);
            Assert.Empty(huntHire.BindHrPlans);

            var training = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk(huntHire.HunterId, 50f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 22,
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.Equal(HuntStep.None, training.Step);

            var huntBind = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk(huntHire.HunterId, 75f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 34,
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.Equal(HuntStep.Bind, huntBind.Step);
            Assert.Single(huntBind.BindHrPlans);

            var afterHire = Audit.UnboundHr(new[]
            {
                new HrBindMark(huntHire.HunterId, hrManager: false, planId: ""),
                new HrBindMark(first.ManagerId, hrManager: true, planId: ""),
                new HrBindMark(second.ManagerId, hrManager: true, planId: ""),
            });
            Assert.Equal(1, afterHire);

            var afterBind = Audit.UnboundHr(new[]
            {
                new HrBindMark(huntHire.HunterId, hrManager: false, planId: "plan-a"),
                new HrBindMark(first.ManagerId, hrManager: true, planId: ""),
                new HrBindMark(second.ManagerId, hrManager: true, planId: ""),
            });
            Assert.Equal(0, afterBind);
            Assert.Contains(
                "unboundHr=0",
                Audit.Summary(21, new AuditCounts(0, 0, 0, 0, 0, 0, 0, 0, unboundHr: 0), 0));
        }

        [Fact]
        public void Chain_headhunter_bind_then_desk_growth_when_free_desks_fall_under_two()
        {
            // Chain: hr pair → headhunter bind → free desks under 2 → desk growth
            var hunt = HeadhunterStaff.Grow(
                hqFitted: true,
                hrManagers: 2,
                hunters: new[] { new HuntDesk("hh-a", 100f, assignedHrPlans: null) },
                spare: null,
                hrPlanIds: new[] { "plan-a", "plan-b" },
                day: 21,
                street: "ba:street_thirdstreet",
                number: 37);
            Assert.Equal(HuntStep.Bind, hunt.Step);

            var stations = new[] { "desk-1", "desk-2", "desk-3", "desk-4" };
            var taken = new[] { "desk-1", "desk-2", "desk-3" };
            Assert.Equal(1, HrStaff.FreeCount(stations, taken));
            Assert.True(HrStaff.NeedDesk(HrStaff.FreeCount(stations, taken)));
            Assert.False(HrStaff.NeedDesk(2));
        }

        private static HrWorker Store(string id, bool bound = false)
        {
            return new HrWorker(id, store: true, bound: bound);
        }

        private static List<HrWorker> Staff(string prefix, int count)
        {
            var staff = new List<HrWorker>();
            for (var i = 0; i < count; i++)
            {
                staff.Add(Store(prefix + i.ToString("00")));
            }

            return staff;
        }

        private static List<HrWorker> Bound(IReadOnlyList<string> ids)
        {
            var staff = new List<HrWorker>();
            foreach (var id in ids)
            {
                staff.Add(Store(id, bound: true));
            }

            return staff;
        }

        private static List<HrWorker> Append(List<HrWorker> staff, HrWorker extra)
        {
            staff.Add(extra);
            return staff;
        }
    }
}
