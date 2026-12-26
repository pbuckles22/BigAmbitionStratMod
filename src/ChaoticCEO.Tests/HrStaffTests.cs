using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class HrStaffTests
    {
        private static StoreHealth ReadyGym(string place = "ba:street_third_54")
        {
            return new StoreHealth(true, true, true, true, true, place, 3);
        }

        private static HrWorker Store(string id, bool bound = false)
        {
            return new HrWorker(id, store: true, bound: bound);
        }

        private static HrWorker Hq(string id, bool bound = false)
        {
            return new HrWorker(id, store: false, bound: bound, hq: true);
        }

        private static List<string> Ids(string prefix, int count)
        {
            var ids = new List<string>();
            for (var i = 0; i < count; i++)
            {
                ids.Add(prefix + i.ToString("00"));
            }

            return ids;
        }

        private static List<HrWorker> StaffBlock(string prefix, int count)
        {
            var staff = new List<HrWorker>();
            foreach (var id in Ids(prefix, count))
            {
                staff.Add(Store(id));
            }

            return staff;
        }

        private static List<HrWorker> BoundStaff(IReadOnlyList<string> ids)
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

        [Fact]
        public void MaxEmployees_follows_the_game_skill_bands()
        {
            // HrManagerHelper.CalculateMaxAssignableEmployees: 10 + floor(skill / 25) * 10.
            Assert.Equal(10, HrStaff.MaxEmployees(0f));
            Assert.Equal(10, HrStaff.MaxEmployees(24f));
            Assert.Equal(20, HrStaff.MaxEmployees(25f));
            Assert.Equal(20, HrStaff.MaxEmployees(49f));
            Assert.Equal(30, HrStaff.MaxEmployees(50f));
            Assert.Equal(50, HrStaff.MaxEmployees(100f));
        }

        [Fact]
        public void Grow_uses_the_live_plan_cap_instead_of_the_skill_mirror()
        {
            // Skill 10 mirrors to 10. The live HrManagerPlan.MaxEmployees is 20.
            // 18 assigned staff is 90% of 40 live seats, not of 20 mirrored seats.
            var first = Ids("a", 10);
            var second = Ids("b", 8);
            var staff = BoundStaff(first);
            staff.AddRange(BoundStaff(second));
            var mirrored = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, first),
                    new HrDesk("hr-b", 10f, second),
                },
                spare: null,
                staff,
                22,
                "ba:street_secondstreet",
                40);
            Assert.Equal(HrStep.Order, mirrored.Step);

            var live = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, first, liveMax: 20),
                    new HrDesk("hr-b", 10f, second, liveMax: 20),
                },
                spare: null,
                staff,
                22,
                "ba:street_secondstreet",
                40);
            Assert.Equal(HrStep.Bind, live.Step);
            Assert.NotEqual(HrStep.Order, live.Step);
        }

        [Fact]
        public void NeedDesk_when_free_desks_fall_under_two()
        {
            Assert.False(HrStaff.NeedDesk(2));
            Assert.True(HrStaff.NeedDesk(1));
            Assert.True(HrStaff.NeedDesk(0));
            Assert.Equal(2, HrStaff.FreeCount(new[] { "a", "b", "c", "d" }, new[] { "a", "b" }));
            Assert.Equal(1, HrStaff.FreeCount(new[] { "a", "b", "c" }, new[] { "a", "b" }));
        }

        [Fact]
        public void Train_adds_two_primary_points_until_the_target()
        {
            Assert.Equal(2, HrStaff.Train(10f));
            Assert.Equal(2, HrStaff.Train(98f));
            Assert.Equal(1, HrStaff.Train(99f));
            Assert.Equal(0, HrStaff.Train(100f));
            Assert.Equal(0, HrStaff.Train(110f));
        }

        [Fact]
        public void Workstation_day11_shift_0_picks_officedesk1_and_an_hr_station()
        {
            // Harvest day 11: hr.seated shift=0. The plan listed the manager, then the
            // HR panel cleared him because he was not on a workstation shift.
            var fixtures = new[]
            {
                new HrFixture("plant", "ba:itemname_deskplant01", "", workstation: false),
                new HrFixture("desk", "ba:itemname_officedesk1", "", workstation: true),
                new HrFixture("screen", "ba:itemname_desktopcomputer", "", workstation: true),
            };

            Assert.Equal("desk", HrStaff.Workstation(fixtures));

            var skilled = new[]
            {
                new HrFixture("desk", "ba:itemname_officedesk1", "", workstation: true),
                new HrFixture("seat", "ba:itemname_customstation", HqPlans.HrSkill, workstation: true),
            };
            Assert.Equal("seat", HrStaff.Workstation(skilled));
            Assert.Equal("", HrStaff.Workstation(new[] { new HrFixture("plant", "ba:itemname_deskplant01", "", false) }));
        }

        [Fact]
        public void Decide_orders_when_the_fitted_hq_has_no_hr_person()
        {
            var pick = HrStaff.Decide(
                stageTwo: true,
                hqFitted: true,
                hqAddress: "ba:street_thirdavenue 12",
                managerId: "",
                managerSkill: 0f,
                person: null,
                staff: new[] { Store("trainer-a") },
                day: 18,
                street: "ba:street_thirdavenue",
                number: 12);

            Assert.Equal(HrStep.Order, pick.Step);
            Assert.Equal("", pick.HiredLine);
            Assert.Equal("", pick.BoundLine);
            Assert.Empty(pick.Bind);
        }

        [Fact]
        public void Decide_holds_until_stage_two_hq_is_fitted()
        {
            var person = new HrPerson("hr-1", 10f, candidate: true);
            var bare = HrStaff.Decide(true, false, "ba:street_thirdavenue 12", "", 0f, person, new[] { Store("trainer-a") }, 18, "ba:street_thirdavenue", 12);
            var early = HrStaff.Decide(false, true, "ba:street_thirdavenue 12", "", 0f, person, new[] { Store("trainer-a") }, 18, "ba:street_thirdavenue", 12);

            Assert.Equal(HrStep.None, bare.Step);
            Assert.Equal(HrStep.None, early.Step);
        }

        [Fact]
        public void Decide_hires_a_candidate_and_binds_store_staff_only()
        {
            var staff = new[]
            {
                Store("trainer-b"),
                new HrWorker("buyer-1", store: false, bound: false),
                Store("trainer-a"),
                new HrWorker("hr-1", store: false, bound: false),
                Store("trainer-a"),
            };

            var pick = HrStaff.Decide(
                true,
                true,
                "ba:street_thirdavenue 12",
                "",
                0f,
                new HrPerson("hr-1", 10f, candidate: true),
                staff,
                18,
                "ba:street_thirdavenue",
                12);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-1", pick.ManagerId);
            Assert.Equal(10, pick.MaxEmployees);
            Assert.True(pick.ReplaceAbsent);
            Assert.Equal(HrStaff.TrainingPerDay, pick.TrainingPerDay);
            Assert.Equal(HrStaff.TrainingTarget, pick.TrainingTarget);
            Assert.Equal(new[] { "trainer-a", "trainer-b" }, pick.Bind);
            Assert.Contains("employee=hr-1", pick.HiredLine);
            Assert.Contains("call=" + HrStaff.HireCall, pick.HiredLine);
            Assert.Contains("staff=trainer-a,trainer-b", pick.BoundLine);
            Assert.Contains("replace=true", pick.BoundLine);
            Assert.Contains("train=2", pick.BoundLine);
            Assert.DoesNotContain("buyer-1", pick.BoundLine);
        }

        [Fact]
        public void Decide_binds_a_warehouse_driver_so_training_can_reach_100()
        {
            var staff = new[]
            {
                Hq("hr-1", bound: true),
                new HrWorker("drv-1", store: false, bound: false, hq: false, warehouse: true),
                new HrWorker("buyer-1", store: false, bound: false),
            };

            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdavenue 12",
                new[]
                {
                    new HrDesk("hr-1", 50f, Array.Empty<string>()),
                    new HrDesk("hr-2", 50f, Array.Empty<string>()),
                },
                spare: null,
                staff,
                20,
                "ba:street_thirdavenue",
                12);

            Assert.Equal(HrStep.Bind, pick.Step);
            Assert.Equal(new[] { "drv-1" }, pick.Bind);
            Assert.Equal(100, pick.TrainingTarget);
            Assert.DoesNotContain("buyer-1", pick.BoundLine);
        }

        [Fact]
        public void Decide_caps_the_bind_at_max_and_keeps_staff_already_on_the_plan()
        {
            var staff = new List<HrWorker> { Store("kept", bound: true) };
            for (var i = 0; i < 9; i++)
            {
                staff.Add(Store("s" + i.ToString("00")));
            }

            var pick = HrStaff.Decide(
                true,
                true,
                "hq",
                "hr-seated",
                10f,
                new HrPerson("hr-spare", 100f, candidate: true),
                staff,
                20,
                "ba:street_thirdavenue",
                12);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-spare", pick.ManagerId);
            Assert.Contains("employee=hr-spare", pick.HiredLine);
            var seated = 0;
            foreach (var link in pick.Links)
            {
                if (!link.Drop && link.ManagerId == "hr-seated" && link.EmployeeId != "hr-spare")
                {
                    seated++;
                }
            }

            Assert.Equal(8, seated);
            var spareStaff = 0;
            foreach (var link in pick.Links)
            {
                if (!link.Drop && link.ManagerId == "hr-spare" && link.EmployeeId != "hr-seated")
                {
                    spareStaff++;
                }
            }

            Assert.Equal(1, spareStaff);
            Assert.DoesNotContain(pick.Links, link => link.EmployeeId == "kept");
        }

        [Fact]
        public void SearchDue_starts_at_90_percent_of_the_combined_cap()
        {
            Assert.Equal(90, HrStaff.SearchPercent);
            Assert.False(HrStaff.SearchDue(staff: 17, cap: 20));
            Assert.True(HrStaff.SearchDue(staff: 18, cap: 20));
            Assert.True(HrStaff.SearchDue(staff: 20, cap: 20));
            Assert.False(HrStaff.SearchDue(staff: 44, cap: 50));
            Assert.True(HrStaff.SearchDue(staff: 45, cap: 50));
            Assert.False(HrStaff.SearchDue(staff: 0, cap: 0));
        }

        [Fact]
        public void Grow_one_full_manager_is_not_the_search_while_the_other_has_room()
        {
            // Combined cap is 20. One plan at 10/10 is not the trigger while the
            // other still has seats. 15/20 is under 90%.
            var first = new List<string>();
            var second = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "a" + i.ToString("00");
                first.Add(id);
                staff.Add(Store(id, bound: true));
            }

            for (var i = 0; i < 5; i++)
            {
                var id = "b" + i.ToString("00");
                second.Add(id);
                staff.Add(Store(id, bound: true));
            }

            Assert.False(HrStaff.SearchDue(staff: 15, cap: 20));
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, first),
                    new HrDesk("hr-b", 10f, second),
                },
                spare: null,
                staff,
                24,
                "ba:street_thirdstreet",
                37);

            Assert.Equal(HrStep.Bind, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Grow_combined_90_percent_across_two_managers_orders_the_next()
        {
            var first = new List<string>();
            var second = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "a" + i.ToString("00");
                first.Add(id);
                staff.Add(Store(id, bound: true));
            }

            for (var i = 0; i < 8; i++)
            {
                var id = "b" + i.ToString("00");
                second.Add(id);
                staff.Add(Store(id, bound: true));
            }

            Assert.True(HrStaff.SearchDue(staff: 18, cap: 20));
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, first),
                    new HrDesk("hr-b", 10f, second),
                },
                spare: null,
                staff,
                24,
                "ba:street_thirdstreet",
                37);

            Assert.Equal(HrStep.Order, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Grow_one_manager_orders_the_training_pair_before_the_cap_is_full()
        {
            var assigned = new List<string> { "s00", "s01" };
            var staff = new List<HrWorker> { Store("s00", bound: true), Store("s01", bound: true) };
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[] { new HrDesk("hr-a", 50f, assigned) },
                new HrPerson("hr-b", 20f, candidate: true),
                staff,
                10,
                "ba:street_secondstreet",
                40);

            Assert.Equal(30, HrStaff.MaxEmployees(50f));
            Assert.Equal(10, HrStaff.MaxEmployees(20f));
            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-b", pick.ManagerId);
            Assert.Contains("employee=hr-b", pick.HiredLine);
        }

        [Fact]
        public void Grow_two_managers_below_90_percent_do_not_hire_a_third()
        {
            var first = new List<string>();
            var second = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "a" + i.ToString("00");
                first.Add(id);
                staff.Add(Store(id, bound: true));
            }

            for (var i = 0; i < 7; i++)
            {
                var id = "b" + i.ToString("00");
                second.Add(id);
                staff.Add(Store(id, bound: true));
            }

            Assert.False(HrStaff.SearchDue(staff: 17, cap: 20));
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 45f, first),
                    new HrDesk("hr-b", 20f, second),
                },
                new HrPerson("hr-c", 20f, candidate: true),
                staff,
                22,
                "ba:street_secondstreet",
                40);

            Assert.Equal(HrStep.Bind, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Chain_two_managers_combined_occupancy_then_hr_search()
        {
            // Chain: hr hire → training pair → 90% combined occupancy → next HR search
            var firstHire = HrStaff.Decide(
                true,
                true,
                "ba:street_thirdstreet 37",
                "",
                0f,
                new HrPerson("hr-a", 10f, candidate: true),
                StaffBlock("a", 10),
                20,
                "ba:street_thirdstreet",
                37);
            Assert.Equal(HrStep.Hire, firstHire.Step);
            Assert.Equal(10, firstHire.MaxEmployees);

            var firstBound = BoundStaff(firstHire.Bind);
            var second = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdstreet 37",
                new[] { new HrDesk(firstHire.ManagerId, firstHire.Skill, firstHire.Bind) },
                new HrPerson("hr-b", 10f, candidate: true),
                Append(firstBound, Store("a10")),
                21,
                "ba:street_thirdstreet",
                37);
            Assert.Equal(HrStep.Hire, second.Step);
            Assert.Equal(10, second.MaxEmployees);

            var cap = firstHire.MaxEmployees + second.MaxEmployees;
            Assert.Equal(20, cap);
            Assert.False(HrStaff.SearchDue(staff: 17, cap: cap));
            Assert.True(HrStaff.SearchDue(staff: 18, cap: cap));

            var first = Ids("a", 10);
            var secondIds = Ids("b", 8);
            var staff = BoundStaff(first);
            staff.AddRange(BoundStaff(secondIds));
            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_thirdstreet 37",
                new[]
                {
                    new HrDesk(firstHire.ManagerId, firstHire.Skill, first),
                    new HrDesk(second.ManagerId, second.Skill, secondIds),
                },
                spare: null,
                staff,
                24,
                "ba:street_thirdstreet",
                37);

            Assert.Equal(HrStep.Order, pick.Step);
        }

        [Fact]
        public void Chain_live_plan_cap_then_ninety_percent_search()
        {
            // Chain: hr pair → live CalculateMaxAssignableEmployees cap → 90% search
            var first = Ids("a", 10);
            var second = Ids("b", 8);
            var staff = BoundStaff(first);
            staff.AddRange(BoundStaff(second));
            Assert.Equal(10, HrStaff.MaxEmployees(10f));
            Assert.True(HrStaff.SearchDue(staff: 18, cap: 20));
            Assert.False(HrStaff.SearchDue(staff: 18, cap: 40));

            var live = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, first, liveMax: 20),
                    new HrDesk("hr-b", 10f, second, liveMax: 20),
                },
                spare: null,
                staff,
                22,
                "ba:street_secondstreet",
                40);
            Assert.Equal(HrStep.Bind, live.Step);
            Assert.NotEqual(HrStep.Order, live.Step);
        }

        [Fact]
        public void Chain_first_manager_then_training_pair()
        {
            // Chain: first HR seated → second HR hired so they train each other
            Assert.Equal(10, HrStaff.MaxEmployees(20f));
            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 19; i++)
            {
                var id = "s" + i.ToString("00");
                assigned.Add(id);
                staff.Add(Store(id, bound: true));
            }

            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_secondstreet 40",
                new[] { new HrDesk("hr-a", 45f, assigned) },
                new HrPerson("hr-b", 10f, candidate: true),
                staff,
                22,
                "ba:street_secondstreet",
                40);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-b", pick.ManagerId);
            Assert.Contains("employee=hr-b", pick.HiredLine);
        }

        [Fact]
        public void Grow_hires_a_second_manager_and_cross_assigns_when_the_plan_is_full()
        {
            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "s" + i.ToString("00");
                assigned.Add(id);
                staff.Add(Store(id, bound: true));
            }

            staff.Add(Store("s10"));
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[] { new HrDesk("hr-a", 10f, assigned) },
                new HrPerson("hr-b", 10f, candidate: true),
                staff,
                21,
                "ba:street_secondstreet",
                31);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-b", pick.ManagerId);
            Assert.Equal(10, pick.MaxEmployees);
            Assert.Equal(new[] { "s09", "s10" }, pick.Bind);
            Assert.Contains(pick.Links, link => link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "s09");
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "hr-b");
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-b" && link.EmployeeId == "hr-a");
            Assert.Contains("employee=hr-b", pick.HiredLine);
        }

        [Fact]
        public void Grow_orders_when_over_capacity_and_no_spare()
        {
            var assigned = new List<string> { "s00" };
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[] { new HrDesk("hr-a", 10f, assigned) },
                spare: null,
                staff: new[] { Store("s00", bound: true), Store("s01"), Store("s02"), Store("s03"), Store("s04"), Store("s05"), Store("s06"), Store("s07"), Store("s08"), Store("s09"), Store("s10") },
                22,
                "ba:street_secondstreet",
                31);

            Assert.Equal(HrStep.Order, pick.Step);
            Assert.Equal("", pick.HiredLine);
        }

        [Fact]
        public void Grow_cross_assigns_two_managers_when_a_peer_slot_is_open()
        {
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[]
                {
                    new HrDesk("hr-a", 10f, new[] { "s00", "s01" }),
                    new HrDesk("hr-b", 10f, new[] { "s02" }),
                },
                new HrPerson("hr-c", 10f, candidate: true),
                new[]
                {
                    Store("s00", bound: true),
                    Store("s01", bound: true),
                    Store("s02", bound: true),
                    Store("s03"),
                },
                23,
                "ba:street_secondstreet",
                31);

            Assert.Equal(HrStep.Bind, pick.Step);
            Assert.Equal("", pick.HiredLine);
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "hr-b");
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-b" && link.EmployeeId == "hr-a");
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "s03");
        }

        [Fact]
        public void Decide_one_manager_hires_the_training_pair()
        {
            var pick = HrStaff.Decide(
                true,
                true,
                "hq",
                "hr-seated",
                10f,
                new HrPerson("hr-spare", 50f, candidate: true),
                new[] { Store("kept", bound: true) },
                20,
                "ba:street_thirdavenue",
                12);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-spare", pick.ManagerId);
            Assert.Contains("employee=hr-spare", pick.HiredLine);
        }

        [Fact]
        public void Grow_binds_an_hq_pricing_manager_when_the_plan_has_room()
        {
            var pick = HrStaff.Grow(
                true,
                true,
                "ba:street_secondstreet 40",
                new[] { new HrDesk("hr-a", 26f, new[] { "t00", "t01" }) },
                spare: null,
                staff: new[]
                {
                    Store("t00", bound: true),
                    Store("t01", bound: true),
                    Hq("pm-1"),
                    new HrWorker("buyer-1", store: false, bound: false),
                },
                19,
                "ba:street_secondstreet",
                40);

            Assert.Equal(HrStep.Order, pick.Step);
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "pm-1");
            Assert.DoesNotContain(pick.Links, link => link.EmployeeId == "buyer-1");
        }

        [Fact]
        public void Audit_counts_hired_employees_with_no_hr_plan()
        {
            var unbound = Audit.UnboundHr(
                new[]
                {
                    new HrBindMark("trainer-a", hrManager: false, planId: "plan-1"),
                    new HrBindMark("pm-1", hrManager: false, planId: ""),
                    new HrBindMark("hr-a", hrManager: true, planId: ""),
                    new HrBindMark("buyer-1", hrManager: false, planId: ""),
                });

            Assert.Equal(2, unbound);
            Assert.Equal(0, Audit.UnboundHr(new[]
            {
                new HrBindMark("trainer-a", hrManager: false, planId: "plan-1"),
                new HrBindMark("hr-a", hrManager: true, planId: ""),
            }));
        }

        [Fact]
        public void Chain_pricing_hire_then_hr_bind_then_audit_unbound()
        {
            // Chain: hr2 → pricing hire → district bind → hr bind → audit unboundHr
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "t" + i.ToString("00");
                assigned.Add(id);
                staff.Add(Store(id, bound: true));
            }

            staff.Add(Store("t10"));
            var second = HrStaff.Grow(
                stage2,
                true,
                "ba:street_secondstreet 40",
                new[] { new HrDesk("hr-a", 23f, assigned) },
                new HrPerson("hr-b", 26f, candidate: true),
                staff,
                18,
                "ba:street_secondstreet",
                40);
            Assert.Equal(HrStep.Hire, second.Step);

            var pricing = PricingStaff.Decide(
                stage2,
                true,
                hrReady: true,
                "ba:street_secondstreet 40",
                new[] { "ba:neighborhood_garmentdistrict" },
                Array.Empty<PricingPlanMark>(),
                new PricingPerson("pm-1", 34f, candidate: true),
                17,
                "ba:street_secondstreet",
                40,
                useNativePricingManager: true);
            Assert.Equal(PricingStep.Hire, pricing.Step);

            var afterHire = new List<HrWorker>();
            foreach (var worker in staff)
            {
                afterHire.Add(worker.Bound ? worker : Store(worker.Id, bound: true));
            }

            afterHire.Add(Hq(pricing.ManagerId));
            var bound = HrStaff.Grow(
                stage2,
                true,
                "ba:street_secondstreet 40",
                new[]
                {
                    new HrDesk("hr-a", 23f, assigned),
                    new HrDesk(second.ManagerId, second.Skill, second.Bind),
                },
                spare: null,
                afterHire,
                19,
                "ba:street_secondstreet",
                40);
            Assert.Equal(HrStep.Bind, bound.Step);
            Assert.Contains(bound.Links, link => !link.Drop && link.EmployeeId == pricing.ManagerId);

            var before = Audit.UnboundHr(new[]
            {
                new HrBindMark(pricing.ManagerId, hrManager: false, planId: ""),
                new HrBindMark("hr-a", hrManager: true, planId: ""),
                new HrBindMark(second.ManagerId, hrManager: true, planId: ""),
            });
            Assert.Equal(1, before);

            var after = Audit.UnboundHr(new[]
            {
                new HrBindMark(pricing.ManagerId, hrManager: false, planId: "plan-b"),
                new HrBindMark("hr-a", hrManager: true, planId: ""),
                new HrBindMark(second.ManagerId, hrManager: true, planId: ""),
            });
            Assert.Equal(0, after);
            Assert.Contains(
                "unboundHr=1",
                Audit.Summary(19, new AuditCounts(0, 0, 0, 0, 0, 0, 0, 0, unboundHr: 1), 0));
        }

        [Fact]
        public void Chain_ReadyToStage2HqThenHrHireAndBind()
        {
            // Chain: ready → stage2 gate → course → hq rent → hq fitout → hr hire → seat order excludes the new manager → hired then seated then bound
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            Assert.True(StoreHealthGate.ExpansionAllowed(health));

            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var course = HqGate.NextAction(stage2, hasHeadquarters: false, hqCourseDone: false, hqFitted: false);
            Assert.Equal(HqAction.TakeCourse, course);
            var enrolled = CourseTake.Enroll("headquarters", day: 16, street: "ba:street_fourthavenue", number: 7);
            Assert.True(enrolled.Enroll);

            var rent = HqGate.NextAction(stage2, hasHeadquarters: false, hqCourseDone: true, hqFitted: false);
            Assert.Equal(HqAction.RentHq, rent);
            var lot = HqGate.PickOfficeLot(
                new List<SiteCandidate>
                {
                    new SiteCandidate("ba:street_thirdavenue", 12, 0, 10m, 300m, 3000m, "lowermanhattan", 0),
                },
                cash: 30000m,
                reserve: 5000m);
            Assert.True(lot.Chosen);

            var fit = HqGate.NextAction(stage2, hasHeadquarters: true, hqCourseDone: true, hqFitted: false);
            Assert.Equal(HqAction.FitOutHq, fit);
            var done = HqGate.NextAction(stage2, hasHeadquarters: true, hqCourseDone: true, hqFitted: true);
            Assert.Equal(HqAction.None, done);

            var address = lot.Street + " " + lot.Number.ToString();
            var pick = HrStaff.Decide(
                stage2,
                hqFitted: true,
                address,
                managerId: "",
                managerSkill: 0f,
                person: new HrPerson("hr-1", 10f, candidate: true),
                staff: new[]
                {
                    Store("trainer-1"),
                    new HrWorker("logistics-1", store: false, bound: false),
                },
                day: 18,
                lot.Street,
                lot.Number);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal(new[] { "trainer-1" }, pick.Bind);
            Assert.Equal(2, HrStaff.Train(10f));
            var seated = HrStaff.Seated(18, lot.Street, lot.Number, pick.ManagerId, pick.MaxEmployees, shift: true);
            Assert.Contains("assign=" + HrStaff.AssignCall, seated);
            Assert.Contains("shift=1", seated);

            var dir = Path.Combine(Path.GetTempPath(), "ChaoticCEO_HrStaff_" + Path.GetRandomFileName());
            try
            {
                var hired = HrStaff.Record(dir, pick.HiredLine);
                var seat = HrStaff.Record(dir, seated);
                var bound = HrStaff.Record(dir, pick.BoundLine);
                var again = HrStaff.Record(dir, pick.HiredLine);
                var log = LoadLog.ReadAllLines(Path.Combine(dir, "ChaoticCEO", "ceo.log"));
                Assert.Equal(hired, log[0]);
                Assert.Equal(seat, log[1]);
                Assert.Equal(bound, log[2]);
                Assert.Equal(3, log.Length);
                Assert.Equal(hired, again);
                Assert.Contains("street=" + lot.Street, hired);
                Assert.Contains("number=" + lot.Number, bound);
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }

            Assert.Empty(HrStaff.SeatOrder(Array.Empty<string>(), new[] { pick.ManagerId }, pick.ManagerId));
            Assert.Equal(
                new[] { "trainer-1" },
                HrStaff.SeatOrder(new[] { "trainer-1" }, new[] { pick.ManagerId }, pick.ManagerId));
            var ordered = HrStaff.HireLogs(true, pick.HiredLine, seated, "", new[] { pick.BoundLine });
            Assert.Equal(3, ordered.Count);
            Assert.Equal(pick.HiredLine, ordered[0]);
            Assert.Equal(seated, ordered[1]);
            Assert.Equal(pick.BoundLine, ordered[2]);
            var missed = HrStaff.HireLogs(
                true,
                pick.HiredLine,
                seated,
                HrStaff.SeatMiss(18, lot.Street, lot.Number, pick.ManagerId, "reason=nodesk"),
                new[] { pick.BoundLine });
            Assert.Equal(4, missed.Count);
            Assert.StartsWith("hr.hired ", missed[0]);
            Assert.StartsWith("hr.seated ", missed[1]);
            Assert.StartsWith("hr.seatmiss ", missed[2]);
            Assert.StartsWith("hr.bound ", missed[3]);
        }

        [Fact]
        public void Chain_HrHireThenOverflowHiresAPeer()
        {
            // Chain: ready → stage2 gate → hr hire → full plan → second hr hire → peer assign
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            var hiredStaff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                hiredStaff.Add(Store("t" + i.ToString("00")));
            }

            var first = HrStaff.Decide(
                stage2,
                hqFitted: true,
                "ba:street_secondstreet 31",
                "",
                0f,
                new HrPerson("hr-a", 10f, candidate: true),
                hiredStaff,
                20,
                "ba:street_secondstreet",
                31);
            Assert.Equal(HrStep.Hire, first.Step);
            Assert.Equal(10, first.Bind.Count);

            var seated = new List<HrWorker>();
            foreach (var id in first.Bind)
            {
                seated.Add(Store(id, bound: true));
            }

            seated.Add(Store("t10"));
            var second = HrStaff.Grow(
                stage2,
                true,
                "ba:street_secondstreet 31",
                new[] { new HrDesk(first.ManagerId, first.Skill, first.Bind) },
                new HrPerson("hr-b", 10f, candidate: true),
                seated,
                21,
                "ba:street_secondstreet",
                31);

            Assert.Equal(HrStep.Hire, second.Step);
            Assert.Equal("hr-b", second.ManagerId);
            Assert.Contains(second.Links, link => !link.Drop && link.ManagerId == first.ManagerId && link.EmployeeId == "hr-b");
            Assert.Contains(second.Links, link => !link.Drop && link.ManagerId == "hr-b" && link.EmployeeId == first.ManagerId);
            var peer = HrStaff.Peer(21, "ba:street_secondstreet", 31, first.ManagerId, "hr-b");
            Assert.Contains("call=" + HrStaff.PeerCall, peer);
        }

        [Fact]
        public void Grow_a_trained_manager_hires_the_pair_and_still_takes_the_overflow()
        {
            var assigned = new List<string>();
            var staff = new List<HrWorker>();
            for (var i = 0; i < 10; i++)
            {
                var id = "s" + i.ToString("00");
                assigned.Add(id);
                staff.Add(Store(id, bound: true));
            }

            staff.Add(Store("s10"));
            var pick = HrStaff.Grow(
                true,
                true,
                "hq",
                new[] { new HrDesk("hr-a", 25f, assigned) },
                new HrPerson("hr-b", 10f, candidate: true),
                staff,
                30,
                "ba:street_secondstreet",
                31);

            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-b", pick.ManagerId);
            Assert.Equal(10, pick.MaxEmployees);
            Assert.Contains(pick.Links, link => !link.Drop && link.ManagerId == "hr-a" && link.EmployeeId == "s10");
            Assert.Contains("employee=hr-b", pick.HiredLine);
        }

        [Fact]
        public void Seat_a_stale_shift_does_not_count_and_the_next_desk_is_free()
        {
            // Day 62: Dorothy was written onto a second computer while her Zanaman shift remained.
            // Stephen's shift was on a desk the schedule does not list, so he still had no row.
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[]
            {
                new HrShiftMark("stephen", "ghost"),
                new HrShiftMark("dorothy", "zanaman"),
                new HrShiftMark("dorothy", "office"),
                new HrShiftMark("cynthia", "clean"),
            };

            Assert.Equal(new[] { "zanaman", "office", "laptop" }, stations);
            Assert.Equal("zanaman", HrStaff.KeptStation("dorothy", stations, shifts));
            Assert.Equal(new[] { "office" }, HrStaff.ExtraStations("dorothy", stations, shifts));
            Assert.Equal("", HrStaff.KeptStation("stephen", stations, shifts));
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { "zanaman" }));
            Assert.Equal("", HrStaff.OpenDesk(stations, stations));
        }

        [Fact]
        public void Seat_a_desk_the_schedule_does_not_list_is_not_a_station()
        {
            // 1.24.3.6 logged hr.bound for Stephen and no hr.seated. His shift was on a
            // desk GetAssignableItems does not put on the schedule, so it still counted.
            var grid = new[] { "zanaman", "office", "laptop" };
            Assert.False(HrStaff.Listed("ghost", grid));
            Assert.True(HrStaff.Listed("office", grid));
            Assert.False(HrStaff.Listed("ghost", null));
        }

        [Fact]
        public void Chain_schedule_grid_then_open_desk()
        {
            // Chain: workstation pick → schedule grid → open desk for the manager off the grid
            var grid = new[] { "zanaman", "office", "clean" };
            var fixtures = new[]
            {
                new HrFixture("ghost", "ba:itemname_officedesk9", "", workstation: true, assignable: HrStaff.Listed("ghost", grid)),
                new HrFixture("zanaman", "ba:itemname_customstation", HqPlans.HrSkill, workstation: true, assignable: HrStaff.Listed("zanaman", grid)),
                new HrFixture("office", "ba:itemname_computer", "", workstation: true, assignable: HrStaff.Listed("office", grid)),
                new HrFixture("clean", "ba:itemname_cleaningstation", "", workstation: true, assignable: HrStaff.Listed("clean", grid)),
            };
            var stations = HrStaff.Stations(fixtures);
            var shifts = new[]
            {
                new HrShiftMark("stephen", "ghost"),
                new HrShiftMark("dorothy", "zanaman"),
            };

            Assert.Equal("zanaman", HrStaff.Workstation(fixtures));
            Assert.Equal(new[] { "zanaman", "office" }, stations);
            Assert.Equal("zanaman", HrStaff.KeptStation("dorothy", stations, shifts));
            Assert.Equal("", HrStaff.KeptStation("stephen", stations, shifts));
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { "zanaman" }));
        }

        [Fact]
        public void Seat_an_empty_row_goes_to_the_manager_with_no_desk()
        {
            // Day 70: Dorothy is on the Zanaman. The computers next to her are empty.
            // Stephen has no schedule row. The first empty row is his.
            var stations = new[] { "zanaman", "computer-a", "computer-b", "laptop" };
            var shifts = new[]
            {
                new HrShiftMark("dorothy", "zanaman"),
                new HrShiftMark("cynthia", "clean"),
            };

            Assert.Equal("zanaman", HrStaff.KeptStation("dorothy", stations, shifts));
            Assert.Equal("", HrStaff.KeptStation("stephen", stations, shifts));
            Assert.Equal("computer-a", HrStaff.OpenDesk(stations, new[] { "zanaman" }));
        }

        [Fact]
        public void Seat_a_closed_day_shift_does_not_count_as_a_desk()
        {
            // Day 62 after 1.24.3.5: Dorothy kept one computer. Stephen's only shift
            // was on a closed day, so the open schedule still showed an empty row.
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[]
            {
                new HrShiftMark("dorothy", "zanaman", open: true),
                new HrShiftMark("stephen", "office", open: false),
            };

            Assert.Equal("", HrStaff.KeptStation("stephen", stations, shifts));
            Assert.False(HrStaff.DeskTaken("office", shifts));
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { "zanaman" }));
        }

        [Fact]
        public void Seat_an_empty_plan_reclaims_the_unassigned_manager()
        {
            // UpdateHQPlans clears assignedEmployeeId when the manager has no open shift.
            // Dorothy stays on her plan. Stephen is the spare HQ HR employee.
            Assert.Equal("stephen", HrStaff.Reclaim("", new[] { "dorothy" }, new[] { "dorothy", "stephen" }));
            Assert.Equal("", HrStaff.Reclaim("dorothy", new[] { "dorothy" }, new[] { "stephen" }));
        }

        [Fact]
        public void Chain_empty_plan_then_open_desk()
        {
            // Chain: reclaim the empty plan → open desk for the unassigned manager
            var id = HrStaff.Reclaim("", new[] { "dorothy" }, new[] { "stephen" });
            Assert.Equal("stephen", id);
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[]
            {
                new HrShiftMark("dorothy", "zanaman"),
                new HrShiftMark("stephen", "office", open: false),
            };
            var taken = new List<string> { HrStaff.KeptStation("dorothy", stations, shifts) };
            Assert.Equal("zanaman", taken[0]);
            Assert.Equal("office", HrStaff.OpenDesk(stations, taken));
        }

        [Fact]
        public void Seat_the_second_manager_on_a_shared_desk_takes_the_next_one()
        {
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[]
            {
                new HrShiftMark("stephen", "zanaman"),
                new HrShiftMark("dorothy", "zanaman"),
            };
            var order = new[] { "stephen", "dorothy" };

            Assert.Equal("zanaman", HrStaff.OwnedDesk("stephen", stations, shifts, order));
            Assert.Equal("", HrStaff.OwnedDesk("dorothy", stations, shifts, order));
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { "zanaman" }));
        }

        [Fact]
        public void Chain_shared_desk_then_the_next_open_one()
        {
            // Chain: workstation list → one owner of the shared desk → next open desk
            var stations = HrStaff.Stations(HqDesks());
            Assert.Equal("zanaman", stations[0]);
            var shifts = new[]
            {
                new HrShiftMark("stephen", stations[0]),
                new HrShiftMark("dorothy", stations[0]),
            };
            var order = new[] { "stephen", "dorothy" };
            var owned = HrStaff.OwnedDesk("stephen", stations, shifts, order);
            Assert.Equal(stations[0], owned);
            Assert.Equal("", HrStaff.OwnedDesk("dorothy", stations, shifts, order));
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { owned }));
        }

        [Fact]
        public void Seat_a_shift_with_no_street_needs_the_headquarters()
        {
            // Cynthia: a cleaning shift on the HQ schedule, and no street on the employee.
            Assert.True(HrStaff.PlaceShifted("", 0, onSchedule: true));
            Assert.True(HrStaff.PlaceShifted("ba:street_secondstreet", 0, onSchedule: true));
            Assert.False(HrStaff.PlaceShifted("ba:street_thirdstreet", 60, onSchedule: true));
            Assert.False(HrStaff.PlaceShifted("", 0, onSchedule: false));
        }

        [Fact]
        public void Chain_hq_shift_then_blank_address()
        {
            // Chain: open HQ shift → blank workplace → place on the headquarters
            var mark = new HrShiftMark("cynthia", "clean", open: true);
            Assert.True(mark.Open);
            Assert.True(HrStaff.PlaceShifted("", 0, mark.Open));
            var line = HrStaff.Placed(72, "ba:street_secondstreet", 31, "cynthia");
            Assert.Contains("employee=cynthia", line);
        }

        [Fact]
        public void Chain_workstation_then_live_owner_then_open_desk()
        {
            // Chain: workstation pick → owned desk → open desk for the unseated manager
            var fixtures = HqDesks();
            var stations = HrStaff.Stations(fixtures);
            var first = stations[0];
            Assert.Equal("zanaman", first);
            var shifts = new[]
            {
                new HrShiftMark("stephen", "ghost"),
                new HrShiftMark("dorothy", first),
                new HrShiftMark("dorothy", "office"),
            };
            var owned = HrStaff.KeptStation("dorothy", stations, shifts);
            Assert.Equal(first, owned);
            Assert.Equal(new[] { "office" }, HrStaff.ExtraStations("dorothy", stations, shifts));
            Assert.Equal("", HrStaff.KeptStation("stephen", stations, shifts));
            var open = HrStaff.OpenDesk(stations, new[] { owned });
            Assert.Equal("office", open);
            Assert.NotEqual(owned, open);
        }

        [Fact]
        public void Seat_a_kept_shift_with_a_blank_workplace_still_needs_hq()
        {
            // Stephen Bradley: task ZanaMan Computer, 40 hours, Current Business Unassigned.
            // The shift is already on the schedule. The building address is the missing write.
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[] { new HrShiftMark("stephen", "zanaman") };
            var kept = HrStaff.KeptStation("stephen", stations, shifts);
            Assert.Equal("zanaman", kept);
            Assert.True(HrStaff.PlaceKept("", 0, kept));
            Assert.True(HrStaff.PlaceKept("ba:street_secondstreet", 0, kept));
            Assert.False(HrStaff.PlaceKept("ba:street_secondstreet", 31, kept));
            Assert.False(HrStaff.PlaceKept("", 0, ""));
            Assert.Contains("hr.placed", HrStaff.Placed(72, "ba:street_secondstreet", 31, "stephen"));
        }

        [Fact]
        public void Chain_kept_shift_then_blank_workplace()
        {
            // Chain: workstation pick → kept station → blank workplace still places the manager at HQ
            var stations = HrStaff.Stations(HqDesks());
            Assert.Equal("zanaman", stations[0]);
            var kept = HrStaff.KeptStation("stephen", stations, new[] { new HrShiftMark("stephen", stations[0]) });
            Assert.Equal(stations[0], kept);
            Assert.True(HrStaff.PlaceKept("", 0, kept));
            var line = HrStaff.Placed(72, "ba:street_secondstreet", 31, "stephen");
            Assert.Contains("employee=stephen", line);
            Assert.Contains("street=ba:street_secondstreet", line);
        }

        [Fact]
        public void Seat_a_blank_workplace_counts_as_unassigned()
        {
            // My Employees shows Unassigned when the address exists but the street is blank
            // or the number is 0. That hire is spare. A candidate and a shop employee are not.
            Assert.True(HrStaff.UnassignedWorkplace(null, 0));
            Assert.True(HrStaff.UnassignedWorkplace("", 0));
            Assert.True(HrStaff.UnassignedWorkplace("ba:street_secondstreet", 0));
            Assert.False(HrStaff.UnassignedWorkplace("ba:street_secondstreet", 31));

            var spare = HrStaff.Spare(
                new HrEmployee?[]
                {
                    new HrEmployee("dorothy", candidate: false, hr: true, "ba:street_secondstreet", 31),
                    new HrEmployee("stephen", candidate: false, hr: true, "", 0),
                    new HrEmployee("blank-number", candidate: false, hr: true, "ba:street_secondstreet", 0),
                    new HrEmployee("applicant", candidate: true, hr: true, "", 0),
                    new HrEmployee("shop", candidate: false, hr: true, "ba:street_fifthavenue", 36),
                    new HrEmployee("cleaner", candidate: false, hr: false, "", 0),
                    null,
                },
                "ba:street_secondstreet",
                31);

            Assert.Equal(new[] { "dorothy", "stephen", "blank-number" }, spare);
        }

        [Fact]
        public void Seat_order_includes_the_hired_manager_who_is_on_no_plan()
        {
            var order = HrStaff.SeatOrder(new[] { "dorothy" }, new[] { "dorothy", "stephen" });
            Assert.Equal(new[] { "dorothy", "stephen" }, order);
            Assert.Equal(new[] { "stephen" }, HrStaff.SeatOrder(Array.Empty<string>(), new[] { "stephen" }));
        }

        [Fact]
        public void Hire_excludes_the_new_manager_and_logs_hired_then_seated_then_bound()
        {
            // Harvest day 10 at 60 1st Street: SeatAll wrote hr.seated, then Apply wrote
            // hr.bound, before Advance wrote hr.hired and a second hr.seated.
            var order = HrStaff.SeatOrder(Array.Empty<string>(), new[] { "hr-one" }, "hr-one");
            Assert.Empty(order);
            Assert.Equal(
                new[] { "hr-two" },
                HrStaff.SeatOrder(new[] { "hr-two" }, new[] { "hr-one", "hr-two" }, "hr-one"));

            var lines = HrStaff.HireLogs(
                claimed: true,
                hiredLine: HrStaff.Hired(10, "ba:street_firststreet", 60, "hr-one", 37f, 20),
                seatedLine: HrStaff.Seated(10, "ba:street_firststreet", 60, "hr-one", 20, shift: true, item: "desk-1"),
                seatMissLine: "",
                laterLines: new[] { HrStaff.Bound(10, "ba:street_firststreet", 60, "hr-one", new[] { "cleaner-1" }) });
            Assert.Equal(3, lines.Count);
            Assert.StartsWith("hr.hired ", lines[0]);
            Assert.StartsWith("hr.seated ", lines[1]);
            Assert.StartsWith("hr.bound ", lines[2]);
        }

        [Fact]
        public void Hire_logs_skip_the_hired_line_when_the_manager_was_already_on_payroll()
        {
            var lines = HrStaff.HireLogs(
                claimed: false,
                hiredLine: HrStaff.Hired(10, "ba:street_firststreet", 60, "hr-one", 37f, 20),
                seatedLine: HrStaff.Seated(10, "ba:street_firststreet", 60, "hr-one", 20, shift: true, item: "desk-1"),
                seatMissLine: "",
                laterLines: new[] { HrStaff.Bound(10, "ba:street_firststreet", 60, "hr-one", new[] { "cleaner-1" }) });
            Assert.Equal(2, lines.Count);
            Assert.StartsWith("hr.seated ", lines[0]);
            Assert.StartsWith("hr.bound ", lines[1]);
        }

        [Fact]
        public void Seat_an_empty_assignable_grid_uses_the_schedule_row()
        {
            // GetAssignableItems can return an empty list without throwing while the player
            // is outside HQ. An empty grid is not a grid, so the schedule row stays a station.
            Assert.False(HrStaff.GridReady(0));
            Assert.True(HrStaff.GridReady(3));
            Assert.True(HrStaff.OnSchedule(gridReady: false, listed: false, scheduleRow: true));
            Assert.False(HrStaff.OnSchedule(gridReady: true, listed: false, scheduleRow: true));
            Assert.True(HrStaff.OnSchedule(gridReady: true, listed: true, scheduleRow: false));
        }

        [Fact]
        public void Seat_notes_clear_when_the_save_changes()
        {
            var first = new object();
            var second = new object();
            try
            {
                HrStaff.Reset();
                HrStaff.ResetIfNewSave(first);
                Assert.True(HrStaff.NoteOnce("18:stephen"));
                Assert.False(HrStaff.NoteOnce("18:stephen"));
                Assert.True(HrStaff.FurnishOnce("ba:street_secondstreet#31"));
                Assert.False(HrStaff.FurnishOnce("ba:street_secondstreet#31"));

                HrStaff.ResetIfNewSave(first);
                Assert.False(HrStaff.NoteOnce("18:stephen"));
                Assert.False(HrStaff.FurnishOnce("ba:street_secondstreet#31"));

                HrStaff.ResetIfNewSave(null);
                Assert.False(HrStaff.NoteOnce("18:stephen"));

                HrStaff.ResetIfNewSave(second);
                Assert.True(HrStaff.NoteOnce("18:stephen"));
                Assert.True(HrStaff.FurnishOnce("ba:street_secondstreet#31"));
            }
            finally
            {
                HrStaff.Reset();
            }
        }

        [Fact]
        public void Chain_blank_workplace_then_reclaim_then_open_desk()
        {
            // Chain: hr capacity → blank workplace → spare managers → reclaim empty plan → seat order → open desk
            var max = HrStaff.MaxEmployees(10f);
            Assert.Equal(10, max);
            Assert.True(HrStaff.UnassignedWorkplace("", 0));
            var spare = HrStaff.Spare(
                new[]
                {
                    new HrEmployee("dorothy", candidate: false, hr: true, "ba:street_secondstreet", 31),
                    new HrEmployee("stephen", candidate: false, hr: true, "", 0),
                },
                "ba:street_secondstreet",
                31);
            Assert.Equal(new[] { "dorothy", "stephen" }, spare);
            var reclaimed = HrStaff.Reclaim("", new[] { "dorothy" }, spare);
            Assert.Equal("stephen", reclaimed);
            var order = HrStaff.SeatOrder(new[] { "dorothy" }, spare);
            Assert.Equal(new[] { "dorothy", reclaimed }, order);
            var stations = HrStaff.Stations(HqDesks());
            var kept = HrStaff.KeptStation(
                "dorothy",
                stations,
                new[] { new HrShiftMark("dorothy", "zanaman") });
            Assert.Equal("zanaman", kept);
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { kept }));
        }

        [Fact]
        public void Chain_empty_assignable_grid_then_open_desk()
        {
            // Chain: workstation pick → empty assignable grid → schedule row → open desk
            var gridReady = HrStaff.GridReady(0);
            Assert.False(gridReady);
            var fixtures = new[]
            {
                new HrFixture(
                    "zanaman",
                    "ba:itemname_customstation",
                    HqPlans.HrSkill,
                    workstation: true,
                    assignable: HrStaff.OnSchedule(gridReady, listed: false, scheduleRow: true)),
                new HrFixture(
                    "office",
                    "ba:itemname_computer",
                    "",
                    workstation: true,
                    assignable: HrStaff.OnSchedule(gridReady, listed: false, scheduleRow: true)),
                new HrFixture(
                    "plant",
                    "ba:itemname_deskplant01",
                    "",
                    workstation: false,
                    assignable: HrStaff.OnSchedule(gridReady, listed: false, scheduleRow: false)),
            };
            Assert.Equal("zanaman", HrStaff.Workstation(fixtures));
            var stations = HrStaff.Stations(fixtures);
            Assert.Equal(new[] { "zanaman", "office" }, stations);
            var kept = HrStaff.KeptStation(
                "dorothy",
                stations,
                new[] { new HrShiftMark("dorothy", "zanaman") });
            Assert.Equal("office", HrStaff.OpenDesk(stations, new[] { kept }));
        }

        [Fact]
        public void Chain_kept_note_then_second_save()
        {
            // Chain: hr.kept → note once per save → second new game notes again
            var day = 18;
            var employee = "stephen";
            var kept = HrStaff.Kept(day, "ba:street_secondstreet", 31, employee, "office");
            Assert.Contains("employee=" + employee, kept);
            var key = day.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + employee;
            var first = new object();
            var second = new object();
            try
            {
                HrStaff.Reset();
                HrStaff.ResetIfNewSave(first);
                Assert.True(HrStaff.NoteOnce(key));
                Assert.False(HrStaff.NoteOnce(key));
                HrStaff.ResetIfNewSave(second);
                Assert.True(HrStaff.NoteOnce(key));
            }
            finally
            {
                HrStaff.Reset();
            }
        }

        [Fact]
        public void Log_day_72_two_kept_on_one_desk_is_a_shared_seat()
        {
            // Harvest: ceo.log day 71 and 72, both managers kept on 3iDwP8hvDkKgb9x0UNnGAg==.
            var lines = Day72SharedDeskLog();
            var latest = HrStaff.LatestSharedDesk(lines);
            Assert.Single(latest);
            Assert.Equal("day=72 item=3iDwP8hvDkKgb9x0UNnGAg== employees=2", latest[0]);
            var all = HrStaff.SharedDesk(lines);
            Assert.Equal(2, all.Count);
            Assert.Equal("day=71 item=3iDwP8hvDkKgb9x0UNnGAg== employees=2", all[0]);
        }

        [Fact]
        public void Chain_kept_lines_then_a_later_seat_clears_the_latest_day()
        {
            // Chain: hr.kept on one desk → later hr.seated on the next desk → latest day is clear
            var lines = new List<string>(Day72SharedDeskLog());
            Assert.Single(HrStaff.LatestSharedDesk(lines));
            lines.Add(HrStaff.Seated(72, "ba:street_secondstreet", 31, "imqKsidc50CerizQKUrZ9Q==", 10, true, "office"));
            Assert.Empty(HrStaff.LatestSharedDesk(lines));
            Assert.Single(HrStaff.SharedDesk(lines));
        }

        [Fact]
        public void Shared_item_names_the_desk_two_managers_both_hold()
        {
            var shifts = new[]
            {
                new HrShiftMark("iLd5WvnGVUGPWjJdf8zrWQ==", "3iDwP8hvDkKgb9x0UNnGAg=="),
                new HrShiftMark("imqKsidc50CerizQKUrZ9Q==", "3iDwP8hvDkKgb9x0UNnGAg=="),
            };
            var order = new[] { "iLd5WvnGVUGPWjJdf8zrWQ==", "imqKsidc50CerizQKUrZ9Q==" };
            Assert.Equal("3iDwP8hvDkKgb9x0UNnGAg==", HrStaff.SharedItem(order, shifts));
            Assert.Equal("", HrStaff.SharedItem(order, new[] { shifts[0] }));
            var line = HrStaff.Shared(72, "ba:street_secondstreet", 31, "3iDwP8hvDkKgb9x0UNnGAg==");
            Assert.StartsWith("hr.shared ", line);
            Assert.Contains("item=3iDwP8hvDkKgb9x0UNnGAg==", line);
        }

        [Fact]
        public void Chain_shared_shifts_then_the_monitor_line()
        {
            // Chain: two open shifts on one desk → shared item → hr.shared
            var stations = HrStaff.Stations(HqDesks());
            var shifts = new[]
            {
                new HrShiftMark("stephen", stations[0]),
                new HrShiftMark("dorothy", stations[0]),
            };
            var order = HrStaff.SeatOrder(new[] { "stephen", "dorothy" }, new[] { "stephen", "dorothy" });
            var item = HrStaff.SharedItem(order, shifts);
            Assert.Equal(stations[0], item);
            Assert.Equal("", HrStaff.OwnedDesk("dorothy", stations, shifts, order));
            var line = HrStaff.Shared(72, "ba:street_secondstreet", 31, item);
            Assert.Contains("day=72", line);
            Assert.Contains("item=" + item, line);
        }

        private static string[] Day72SharedDeskLog()
        {
            return new[]
            {
                "hr.kept version=1.24.3.8 day=71 street=ba:street_secondstreet number=31 employee=iLd5WvnGVUGPWjJdf8zrWQ== item=3iDwP8hvDkKgb9x0UNnGAg==",
                "hr.kept version=1.24.3.8 day=71 street=ba:street_secondstreet number=31 employee=imqKsidc50CerizQKUrZ9Q== item=3iDwP8hvDkKgb9x0UNnGAg==",
                "hr.kept version=1.24.3.8 day=72 street=ba:street_secondstreet number=31 employee=iLd5WvnGVUGPWjJdf8zrWQ== item=3iDwP8hvDkKgb9x0UNnGAg==",
                "hr.kept version=1.24.3.8 day=72 street=ba:street_secondstreet number=31 employee=imqKsidc50CerizQKUrZ9Q== item=3iDwP8hvDkKgb9x0UNnGAg==",
            };
        }

        [Fact]
        public void Grow_places_an_assignable_computer_not_a_bare_desk()
        {
            // Harvest 1.25.13 day 25: hq.desk kept buying ba:itemname_officedesk1
            // while free stayed 0, and the third Purchasing Agent logged shift=0.
            Assert.Equal("ba:itemname_officedesk1", HrStaff.GrowDesk);
            Assert.Equal("ba:itemname_officechair2", HrStaff.GrowChair);
            Assert.Equal("ba:itemname_computer", HrStaff.GrowComputer);
            Assert.NotEqual(HrStaff.GrowDesk, HrStaff.GrowComputer);
            Assert.True(HrStaff.GrowStation(HrStaff.GrowComputer));
            Assert.False(HrStaff.GrowStation(HrStaff.GrowDesk));
            var grown = HrStaff.DeskGrown(25, "ba:street_firststreet", 48, HrStaff.GrowComputer, 1);
            Assert.Contains("item=ba:itemname_computer", grown);
            Assert.DoesNotContain("item=ba:itemname_officedesk1", grown);
        }

        [Fact]
        public void Stations_a_bare_officedesk1_is_not_a_free_seat()
        {
            var fixtures = new[]
            {
                new HrFixture("desk", "ba:itemname_officedesk1", "", workstation: true, assignable: false),
                new HrFixture("taken", "ba:itemname_computer", "", workstation: true, assignable: true),
            };
            var stations = HrStaff.Stations(fixtures);
            Assert.Equal(new[] { "taken" }, stations);
            Assert.Equal("", HrStaff.OpenDesk(stations, new[] { "taken" }));
            Assert.Equal(0, HrStaff.FreeCount(stations, new[] { "taken" }));
            Assert.True(HrStaff.NeedDesk(0));
        }

        [Fact]
        public void Chain_grown_computer_opens_the_next_hq_seat_after_two_pas()
        {
            // Chain: hr pair → campaign hire → train to 75 → bind → unboundHr=0 → grow assignable HQ computer → open desk
            // Winner: the computer is the station. A bare officedesk1 stays off the grid.
            var occupied = new[]
            {
                new HrFixture("hr-a", "ba:itemname_computer", "", workstation: true, assignable: true),
                new HrFixture("hr-b", "ba:itemname_computer", "", workstation: true, assignable: true),
                new HrFixture("pa-1", "ba:itemname_computer", "", workstation: true, assignable: true),
                new HrFixture("pa-2", "ba:itemname_computer", "", workstation: true, assignable: true),
                new HrFixture("bare", "ba:itemname_officedesk1", "", workstation: true, assignable: false),
            };
            var taken = new[] { "hr-a", "hr-b", "pa-1", "pa-2" };
            var before = HrStaff.Stations(occupied);
            Assert.Equal("", HrStaff.OpenDesk(before, taken));
            Assert.Equal(0, HrStaff.FreeCount(before, taken));

            var grown = new[]
            {
                occupied[0],
                occupied[1],
                occupied[2],
                occupied[3],
                occupied[4],
                new HrFixture("grown", HrStaff.GrowComputer, "", workstation: true, assignable: true),
            };
            var after = HrStaff.Stations(grown);
            Assert.Equal("grown", HrStaff.OpenDesk(after, taken));
            Assert.Equal(1, HrStaff.FreeCount(after, taken));
            Assert.True(HrStaff.GrowStation(HrStaff.GrowComputer));
        }

        private static HrFixture[] HqDesks()
        {
            return new[]
            {
                new HrFixture("plant", "ba:itemname_deskplant01", "", workstation: false),
                new HrFixture("ghost", "ba:itemname_officedesk9", "", workstation: true),
                new HrFixture("zanaman", "ba:itemname_customstation", HqPlans.HrSkill, workstation: true, assignable: true),
                new HrFixture("office", "ba:itemname_computer", "", workstation: true, assignable: true),
                new HrFixture("clean", "ba:itemname_cleaningstation", "", workstation: true, assignable: true),
                new HrFixture("laptop", "ba:itemname_officedesk2", "", workstation: true, assignable: true),
            };
        }
    }
}
