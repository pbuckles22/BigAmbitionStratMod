using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class PricingStaffTests
    {
        private const string HqStreet = "ba:street_thirdavenue";
        private const int HqNumber = 12;
        private const string HqAddress = "ba:street_thirdavenue 12";
        private const string Garment = "ba:neighborhood_garmentdistrict";
        private const string Hells = "ba:neighborhood_hellskitchen";
        private const string Murray = "ba:neighborhood_murrayhill";
        private const string Midtown = "ba:neighborhood_midtown";
        private const string Lower = "ba:neighborhood_lowermanhattan";
        private const string Industry = "ba:neighborhood_industrycity";
        private const string Hamptons = "ba:neighborhood_thehamptons";

        private static StoreHealth ReadyGym(string place = "ba:street_third_54")
        {
            return new StoreHealth(true, true, true, true, true, place, 3);
        }

        private static PricingPerson Candidate(string id = "pm-1", float skill = 12f)
        {
            return new PricingPerson(id, skill, candidate: true);
        }

        private static PricingPlanMark Bound(string neighborhood, string managerId)
        {
            return new PricingPlanMark(neighborhood, managerId);
        }

        private static PricingPick Decide(
            bool stageTwo = true,
            bool hqFitted = true,
            bool hrReady = true,
            IReadOnlyList<string>? districts = null,
            IReadOnlyList<PricingPlanMark>? plans = null,
            PricingPerson? person = null,
            int day = 18,
            bool useNativePricingManager = true)
        {
            return PricingStaff.Decide(
                stageTwo,
                hqFitted,
                hrReady,
                HqAddress,
                districts ?? new[] { Garment },
                plans ?? System.Array.Empty<PricingPlanMark>(),
                person,
                day,
                HqStreet,
                HqNumber,
                useNativePricingManager);
        }

        [Fact]
        public void UseNativePricingManager_is_false_by_default()
        {
            Assert.False(PricingStaff.UseNativePricingManager);
        }

        [Fact]
        public void Decide_skips_order_hire_and_bind_when_native_pricing_manager_is_off()
        {
            var hire = Decide(person: Candidate(), useNativePricingManager: false);
            var order = Decide(person: null, useNativePricingManager: false);
            var bind = Decide(
                plans: new[] { new PricingPlanMark("", "pm-kept") },
                person: Candidate("pm-spare"),
                useNativePricingManager: false);

            Assert.Equal(PricingStep.None, hire.Step);
            Assert.Equal("", hire.HiredLine);
            Assert.Equal("", hire.BoundLine);
            Assert.Equal(PricingStep.None, order.Step);
            Assert.Equal(PricingStep.None, bind.Step);
        }

        [Fact]
        public void Decide_hires_one_pricing_manager_for_an_open_district()
        {
            var pick = Decide(person: Candidate());

            Assert.Equal(PricingStep.Hire, pick.Step);
            Assert.Equal("pm-1", pick.ManagerId);
            Assert.Equal(Garment, pick.Neighborhood);
            Assert.Contains("employee=pm-1", pick.HiredLine);
            Assert.Contains("neighborhood=" + Garment, pick.HiredLine);
            Assert.Contains("call=" + PricingStaff.HireCall, pick.HiredLine);
            Assert.Contains("create=" + PricingStaff.CreateCall, pick.BoundLine);
            Assert.Contains("assign=" + PricingStaff.AssignCall, pick.BoundLine);
            Assert.Contains("bind=" + PricingStaff.BindCall, pick.BoundLine);
            Assert.Contains("neighborhood=" + Garment, pick.BoundLine);
            Assert.Contains("manual=keep", pick.BoundLine);
            Assert.Contains("hour=" + PricingStaff.UpdateHour, pick.BoundLine);
            Assert.DoesNotContain("SetPrice", pick.BoundLine);
            Assert.Equal("", pick.PriceCall);
        }

        [Fact]
        public void Decide_orders_when_the_open_district_has_no_pricing_person()
        {
            var pick = Decide(person: null);

            Assert.Equal(PricingStep.Order, pick.Step);
            Assert.Equal(Garment, pick.Neighborhood);
            Assert.Equal("", pick.HiredLine);
            Assert.Equal("", pick.BoundLine);
        }

        [Fact]
        public void Decide_holds_until_hq_is_fitted_and_hr_is_hired()
        {
            var person = Candidate();
            var bare = Decide(hqFitted: false, person: person);
            var early = Decide(stageTwo: false, person: person);
            var noHr = Decide(hrReady: false, person: person);

            Assert.Equal(PricingStep.None, bare.Step);
            Assert.Equal(PricingStep.None, early.Step);
            Assert.Equal(PricingStep.None, noHr.Step);
        }

        [Fact]
        public void Decide_does_not_hire_a_second_manager_for_a_bound_district()
        {
            var pick = Decide(
                districts: new[] { Garment },
                plans: new[] { Bound(Garment, "pm-kept") },
                person: Candidate("pm-spare"));

            Assert.Equal(PricingStep.None, pick.Step);
            Assert.Equal("", pick.Neighborhood);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Decide_skips_a_duplicate_district_plan_and_binds_the_open_district()
        {
            var pick = Decide(
                districts: new[] { Garment, Hells },
                plans: new[]
                {
                    Bound(Garment, "pm-a"),
                    Bound(Garment, "pm-dup"),
                },
                person: Candidate("pm-b"));

            Assert.Equal(PricingStep.Hire, pick.Step);
            Assert.Equal(Hells, pick.Neighborhood);
            Assert.Equal("pm-b", pick.ManagerId);
            Assert.DoesNotContain(Garment, pick.BoundLine);
        }

        [Fact]
        public void Decide_caps_citywide_managers_at_seven()
        {
            var plans = new[]
            {
                Bound(Garment, "pm-1"),
                Bound(Hells, "pm-2"),
                Bound(Murray, "pm-3"),
                Bound(Midtown, "pm-4"),
                Bound(Lower, "pm-5"),
                Bound(Industry, "pm-6"),
                Bound(Hamptons, "pm-7"),
            };
            var pick = Decide(
                districts: new[] { Garment, Hells, Murray, Midtown, Lower, Industry, Hamptons, "ba:neighborhood_eighth" },
                plans: plans,
                person: Candidate("pm-8"));

            Assert.Equal(7, PricingStaff.CityCap);
            Assert.Equal(PricingStep.None, pick.Step);
        }

        [Fact]
        public void Decide_hires_the_next_open_district_after_the_first_is_bound()
        {
            var pick = Decide(
                districts: new[] { Garment, Lower },
                plans: new[] { Bound(Garment, "pm-1") },
                person: Candidate("pm-2"));

            Assert.Equal(PricingStep.Hire, pick.Step);
            Assert.Equal(Lower, pick.Neighborhood);
            Assert.Equal("pm-2", pick.ManagerId);
        }

        [Fact]
        public void Decide_binds_an_unbound_plan_without_a_second_hire()
        {
            var pick = Decide(
                districts: new[] { Garment },
                plans: new[] { new PricingPlanMark("", "pm-kept") },
                person: Candidate("pm-spare"));

            Assert.Equal(PricingStep.Bind, pick.Step);
            Assert.Equal("pm-kept", pick.ManagerId);
            Assert.Equal(Garment, pick.Neighborhood);
            Assert.Equal("", pick.HiredLine);
            Assert.Contains("bind=" + PricingStaff.BindCall, pick.BoundLine);
            Assert.Contains("manual=keep", pick.BoundLine);
        }

        [Fact]
        public void Decide_peacetime_leaves_manual_overrides_and_does_not_write_a_price()
        {
            var pick = Decide(person: Candidate());

            Assert.Equal(8, PricingStaff.UpdateHour);
            Assert.False(pick.WritesPrice);
            Assert.Equal("", pick.PriceCall);
            Assert.Contains("manual=keep", pick.BoundLine);
            Assert.DoesNotContain(PricingStaff.PriceCall, pick.BoundLine);
        }

        [Fact]
        public void Decide_holds_when_no_player_district_is_open()
        {
            var pick = Decide(districts: System.Array.Empty<string>(), person: Candidate());

            Assert.Equal(PricingStep.None, pick.Step);
            Assert.Equal("", pick.Neighborhood);
        }

        [Fact]
        public void Decide_hires_a_spare_already_seated_at_hq()
        {
            var pick = Decide(person: new PricingPerson("pm-spare", 18f, candidate: false));

            Assert.Equal(PricingStep.Hire, pick.Step);
            Assert.Equal("pm-spare", pick.ManagerId);
            Assert.Equal(Garment, pick.Neighborhood);
        }

        [Fact]
        public void Workstation_prefers_a_pricing_station_then_an_open_desk()
        {
            var fixtures = new[]
            {
                new HrFixture("plant", "ba:itemname_deskplant01", "", workstation: false),
                new HrFixture("desk", "ba:itemname_officedesk1", "", workstation: true),
                new HrFixture("seat", "ba:itemname_customstation", PricingStaff.Skill, workstation: true),
            };

            Assert.Equal("seat", PricingStaff.Workstation(fixtures));
            Assert.Equal("desk", PricingStaff.Workstation(new[]
            {
                new HrFixture("plant", "ba:itemname_deskplant01", "", false),
                new HrFixture("desk", "ba:itemname_officedesk1", "", true),
            }));
            Assert.Equal("", PricingStaff.Workstation(new[] { new HrFixture("plant", "ba:itemname_deskplant01", "", false) }));
        }

        [Fact]
        public void Chain_hq_fitted_hr_hire_then_no_pricing_hired_when_native_off()
        {
            // Chain: hq fitted → hr hire → no pricing.hired
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var fit = HqGate.NextAction(stage2, hasHeadquarters: true, hqCourseDone: true, hqFitted: true);
            Assert.Equal(HqAction.None, fit);

            var hiredStaff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                hiredStaff.Add(new HrWorker("t" + i.ToString("00"), store: true, bound: false));
            }

            var hr = HrStaff.Decide(
                stage2,
                hqFitted: true,
                HqAddress,
                "",
                0f,
                new HrPerson("hr-a", 10f, candidate: true),
                hiredStaff,
                20,
                HqStreet,
                HqNumber);
            Assert.Equal(HrStep.Hire, hr.Step);
            Assert.Contains("hr.hired", hr.HiredLine);

            Assert.False(PricingStaff.UseNativePricingManager);
            var pricing = PricingStaff.Decide(
                stage2,
                hqFitted: true,
                hrReady: true,
                HqAddress,
                new[] { Garment },
                System.Array.Empty<PricingPlanMark>(),
                Candidate("pm-1", 12f),
                26,
                HqStreet,
                HqNumber);
            Assert.Equal(PricingStep.None, pricing.Step);
            Assert.Equal("", pricing.HiredLine);
            Assert.DoesNotContain("pricing.hired", pricing.HiredLine);
        }

        [Fact]
        public void Chain_Hr2ThenPricingHireThenDistrictBind()
        {
            // Chain: hr2 → pricing hire → district bind
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var hiredStaff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                hiredStaff.Add(new HrWorker("t" + i.ToString("00"), store: true, bound: false));
            }

            var first = HrStaff.Decide(
                stage2,
                hqFitted: true,
                HqAddress,
                "",
                0f,
                new HrPerson("hr-a", 10f, candidate: true),
                hiredStaff,
                20,
                HqStreet,
                HqNumber);
            Assert.Equal(HrStep.Hire, first.Step);

            var seated = new List<HrWorker>();
            foreach (var id in first.Bind)
            {
                seated.Add(new HrWorker(id, store: true, bound: true));
            }

            seated.Add(new HrWorker("t10", store: true, bound: false));
            var second = HrStaff.Grow(
                stage2,
                true,
                HqAddress,
                new[] { new HrDesk(first.ManagerId, first.Skill, first.Bind) },
                new HrPerson("hr-b", 10f, candidate: true),
                seated,
                25,
                HqStreet,
                HqNumber);
            Assert.Equal(HrStep.Hire, second.Step);
            Assert.Equal("hr-b", second.ManagerId);

            var hrReady = second.Step == HrStep.Hire && second.ManagerId.Length > 0;
            var pick = PricingStaff.Decide(
                stage2,
                hqFitted: true,
                hrReady,
                HqAddress,
                new[] { Garment },
                System.Array.Empty<PricingPlanMark>(),
                Candidate("pm-1", 12f),
                26,
                HqStreet,
                HqNumber,
                useNativePricingManager: true);

            Assert.Equal(PricingStep.Hire, pick.Step);
            Assert.Equal(Garment, pick.Neighborhood);
            Assert.Contains("create=" + PricingStaff.CreateCall, pick.BoundLine);
            Assert.Contains("assign=" + PricingStaff.AssignCall, pick.BoundLine);
            Assert.Contains("bind=" + PricingStaff.BindCall, pick.BoundLine);

            var dir = Path.Combine(Path.GetTempPath(), "ChaoticCEO_Pricing_" + Path.GetRandomFileName());
            try
            {
                var hired = PricingStaff.Record(dir, pick.HiredLine);
                var bound = PricingStaff.Record(dir, pick.BoundLine);
                var again = PricingStaff.Record(dir, pick.HiredLine);
                var log = LoadLog.ReadAllLines(Path.Combine(dir, "ChaoticCEO", "ceo.log"));
                Assert.Equal(hired, log[0]);
                Assert.Equal(bound, log[1]);
                Assert.Equal(2, log.Length);
                Assert.Equal(hired, again);
                Assert.Contains("street=" + HqStreet, hired);
                Assert.Contains("neighborhood=" + Garment, bound);
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }

        [Fact]
        public void Chain_first_district_bind_then_second_district_hire()
        {
            // Chain: hr2 → pricing hire → district bind → next open district
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            var secondHr = HrStaff.Grow(
                stage2,
                true,
                HqAddress,
                new[] { new HrDesk("hr-a", 10f, new[] { "t00", "t01", "t02", "t03", "t04", "t05", "t06", "t07", "t08", "t09" }) },
                new HrPerson("hr-b", 10f, candidate: true),
                new[]
                {
                    new HrWorker("t00", true, true),
                    new HrWorker("t01", true, true),
                    new HrWorker("t02", true, true),
                    new HrWorker("t03", true, true),
                    new HrWorker("t04", true, true),
                    new HrWorker("t05", true, true),
                    new HrWorker("t06", true, true),
                    new HrWorker("t07", true, true),
                    new HrWorker("t08", true, true),
                    new HrWorker("t09", true, true),
                    new HrWorker("t10", true, false),
                },
                25,
                HqStreet,
                HqNumber);
            Assert.Equal(HrStep.Hire, secondHr.Step);

            var first = PricingStaff.Decide(
                stage2,
                true,
                hrReady: true,
                HqAddress,
                new[] { Garment, Lower },
                System.Array.Empty<PricingPlanMark>(),
                Candidate("pm-1"),
                26,
                HqStreet,
                HqNumber,
                useNativePricingManager: true);
            Assert.Equal(PricingStep.Hire, first.Step);
            Assert.Equal(Garment, first.Neighborhood);

            var next = PricingStaff.Decide(
                stage2,
                true,
                hrReady: true,
                HqAddress,
                new[] { Garment, Lower },
                new[] { Bound(first.Neighborhood, first.ManagerId) },
                Candidate("pm-2"),
                27,
                HqStreet,
                HqNumber,
                useNativePricingManager: true);
            Assert.Equal(PricingStep.Hire, next.Step);
            Assert.Equal(Lower, next.Neighborhood);
            Assert.Equal("pm-2", next.ManagerId);
            Assert.DoesNotContain("employee=pm-1", next.HiredLine);
        }

        [Fact]
        public void Chain_bound_district_does_not_open_a_duplicate_plan()
        {
            // Chain: hr2 → pricing hire → district bind → same district stays one plan
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var first = PricingStaff.Decide(
                stage2,
                true,
                true,
                HqAddress,
                new[] { Garment },
                System.Array.Empty<PricingPlanMark>(),
                Candidate("pm-1"),
                26,
                HqStreet,
                HqNumber,
                useNativePricingManager: true);
            Assert.Equal(PricingStep.Hire, first.Step);

            var again = PricingStaff.Decide(
                stage2,
                true,
                true,
                HqAddress,
                new[] { Garment },
                new[] { Bound(first.Neighborhood, first.ManagerId) },
                Candidate("pm-spare"),
                27,
                HqStreet,
                HqNumber,
                useNativePricingManager: true);
            Assert.Equal(PricingStep.None, again.Step);
            Assert.Equal("", again.HiredLine);
            Assert.Equal("", again.BoundLine);
        }

        [Fact]
        public void Chain_hr2_without_stage_two_does_not_hire_pricing()
        {
            // Chain: hr2 → stage2 gate closed → no pricing hire
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: false, cash: 30000m, reserve: 5000m);
            Assert.False(stage2);

            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "t" + i.ToString("00");
                assigned.Add(id);
                staff.Add(new HrWorker(id, true, true));
            }

            staff.Add(new HrWorker("t10", true, false));
            var second = HrStaff.Grow(
                true,
                true,
                HqAddress,
                new[] { new HrDesk("hr-a", 10f, assigned) },
                new HrPerson("hr-b", 10f, candidate: true),
                staff,
                25,
                HqStreet,
                HqNumber);
            Assert.Equal(HrStep.Hire, second.Step);

            var pick = PricingStaff.Decide(
                stage2,
                hqFitted: true,
                hrReady: second.ManagerId.Length > 0,
                HqAddress,
                new[] { Garment },
                System.Array.Empty<PricingPlanMark>(),
                Candidate("pm-1"),
                26,
                HqStreet,
                HqNumber);
            Assert.Equal(PricingStep.None, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }
    }
}
