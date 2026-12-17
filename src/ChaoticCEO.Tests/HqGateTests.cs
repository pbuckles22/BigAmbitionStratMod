using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests
{
    public sealed class HqGateTests
    {
        private static StoreHealth ReadyGym(string place = "ba:street_third_54")
        {
            return new StoreHealth(true, true, true, true, true, place, 3);
        }

        private static StoreHealth UnreadyGym(string place = "ba:street_third_54")
        {
            return new StoreHealth(true, true, false, false, false, place, 0);
        }

        [Fact]
        public void BlueprintFitted_follows_layout_furniture_after_insert()
        {
            // Chain: rent → InsertLayoutSet → HasItems → BlueprintFitted → NextAction
            Assert.False(HqGate.BlueprintFitted(false));
            Assert.Equal(
                HqAction.FitOutHq,
                HqGate.NextAction(true, true, true, HqGate.BlueprintFitted(false)));
            Assert.True(HqGate.BlueprintFitted(true));
            Assert.Equal(
                HqAction.None,
                HqGate.NextAction(true, true, true, HqGate.BlueprintFitted(true)));
        }

        [Fact]
        public void StageTwoReady_RequiresBasicHr()
        {
            var health = new List<StoreHealth> { ReadyGym() };
            Assert.False(HqGate.StageTwoReady(health, basicHrDone: false, cash: 50000m, reserve: 5000m));
        }

        [Fact]
        public void StageTwoReady_RequiresReadyStores()
        {
            var empty = new List<StoreHealth>();
            Assert.False(HqGate.StageTwoReady(empty, basicHrDone: true, cash: 50000m, reserve: 5000m));

            var unready = new List<StoreHealth> { UnreadyGym() };
            Assert.False(HqGate.StageTwoReady(unready, basicHrDone: true, cash: 50000m, reserve: 5000m));
        }

        [Fact]
        public void StageTwoReady_PassesWhenAtLeastOneStoreReadyDespiteBareStore3()
        {
            // Harvest 1.24.2.18 soak: Stores #1-#2 Ready, Store #3 rented as empty retail (ready=false),
            // cash $23.5K. Stage 2 HQ must not be blocked by a later bare-lease store.
            var health = new List<StoreHealth>
            {
                ReadyGym("ba:street_thirdstreet 47"),
                ReadyGym("ba:street_seventhavenue 26"),
                UnreadyGym("ba:street_tenthavenue 9")
            };
            Assert.True(HqGate.StageTwoReady(health, basicHrDone: true, cash: 23500m, reserve: 1500m));
        }

        [Fact]
        public void StageTwoReady_WaitsForTheSecondReadyStore()
        {
            // Harvest: 1.24.3.29 live. Starter 3rd Street 52 was ready on day 3.
            // Headquarters was taken on day 5. Store #2 was not ready until day 7.
            var one = new List<StoreHealth> { ReadyGym("ba:street_thirdstreet 52") };
            var early = HqGate.StageTwoReady(one, basicHrDone: true, cash: 50000m, reserve: 5000m);
            Assert.False(early);
            Assert.Equal(HqAction.None, HqGate.NextAction(early, hasHeadquarters: false, hqCourseDone: false, hqFitted: false));

            var two = new List<StoreHealth>
            {
                ReadyGym("ba:street_thirdstreet 52"),
                ReadyGym("ba:street_tenthavenue 11")
            };
            var stage2 = HqGate.StageTwoReady(two, basicHrDone: true, cash: 50000m, reserve: 5000m);
            Assert.True(stage2);
            Assert.Equal(HqAction.TakeCourse, HqGate.NextAction(stage2, hasHeadquarters: false, hqCourseDone: false, hqFitted: false));
        }

        [Fact]
        public void StageTwoReady_RequiresCashReserveHeadroom()
        {
            var one = new List<StoreHealth> { ReadyGym() };
            Assert.False(HqGate.StageTwoReady(one, basicHrDone: true, cash: 25000m, reserve: 5000m));

            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            Assert.False(HqGate.StageTwoReady(health, basicHrDone: true, cash: 18000m, reserve: 5000m));
            Assert.True(HqGate.StageTwoReady(health, basicHrDone: true, cash: 25000m, reserve: 5000m));
        }

        [Fact]
        public void NextAction_FollowsCourseRentFitOutDoneSequence()
        {
            Assert.Equal(HqAction.None, HqGate.NextAction(false, false, false, false));
            Assert.Equal(HqAction.TakeCourse, HqGate.NextAction(true, false, false, false));
            Assert.Equal(HqAction.RentHq, HqGate.NextAction(true, false, true, false));
            Assert.Equal(HqAction.FitOutHq, HqGate.NextAction(true, true, true, false));
            Assert.Equal(HqAction.None, HqGate.NextAction(true, true, true, true));
        }

        [Fact]
        public void PickOfficeLot_SelectsCheapestAffordableLot()
        {
            var sites = new List<SiteCandidate>
            {
                new SiteCandidate("ba:street_fifthavenue", 10, 0, 10m, 500m, 5000m, "midtown", 0),
                new SiteCandidate("ba:street_secondavenue", 4, 0, 10m, 250m, 2500m, "lowermanhattan", 0),
                new SiteCandidate("ba:street_sixthavenue", 8, 0, 10m, 250m, 2500m, "garmentdistrict", 0)
            };

            var pick = HqGate.PickOfficeLot(sites, cash: 20000m, reserve: 5000m);
            Assert.True(pick.Chosen);
            Assert.Equal("ba:street_secondavenue", pick.Street);
            Assert.Equal(4, pick.Number);

            var unaffordable = HqGate.PickOfficeLot(sites, cash: 5100m, reserve: 5000m);
            Assert.False(unaffordable.Chosen);
        }

        [Fact]
        public void HeadquartersLot_AcceptsAnOfficeWithoutAStarterLayout()
        {
            // Harvest of the failed 1.24.3.30 soak: course taken day 9, both stores ready, cash about $61k,
            // and no hq.rented by day 22. Starter.Catalog has no office layout.
            var calls = 0;
            var store = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_office",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: () =>
                {
                    calls++;
                    return false;
                });
            Assert.Equal(1, calls);
            Assert.False(store.Accepted);

            var asked = 0;
            var office = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_office",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: () =>
                {
                    asked++;
                    return false;
                },
                requireStarterOffer: false);
            Assert.Equal(0, asked);
            Assert.False(office.AskedOffer);
            Assert.True(office.Accepted);

            var retail = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_retail",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: null,
                requireStarterOffer: false);
            Assert.False(retail.Rentable);
            Assert.False(retail.Accepted);

            var noDlc = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_office",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: false,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: null,
                requireStarterOffer: false);
            Assert.False(noDlc.Accepted);
        }

        [Fact]
        public void Chain_ReadyToStage2CourseHqRentAndFitOut()
        {
            // Chain: store 1 ready → store 2 ready → headquarters course → office lot without starter layout → hq rent
            var health = new List<StoreHealth> { ReadyGym(), ReadyGym("ba:street_seventhavenue 26") };
            Assert.True(StoreHealthGate.ExpansionAllowed(health));

            var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
            Assert.True(stage2);

            // Step 1: Take Headquarters course
            var step1 = HqGate.NextAction(stage2, hasHeadquarters: false, hqCourseDone: false, hqFitted: false);
            Assert.Equal(HqAction.TakeCourse, step1);
            var enrolled = CourseTake.Enroll("headquarters", day: 5, street: "ba:street_fourthavenue", number: 7);
            Assert.True(enrolled.Enroll);
            Assert.Equal("Headquarters", CourseTake.Diploma(enrolled.Course));

            // Step 2: Rent HQ office lot
            var step2 = HqGate.NextAction(stage2, hasHeadquarters: false, hqCourseDone: true, hqFitted: false);
            Assert.Equal(HqAction.RentHq, step2);
            Assert.True(StoreLot.IsRentable(true, false, "ba:buildingtype_office", "ba:buildingtype_office"));
            var blocked = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_office",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: () => false);
            Assert.False(blocked.Accepted);
            var office = Rent.ScreenLot(
                availableForRent: true,
                rentedByPlayer: false,
                lotBuildingType: "ba:buildingtype_office",
                wantedBuildingType: "ba:buildingtype_office",
                dlcOwned: true,
                buildingOwnedByPlayer: false,
                rivalsFeatureEnabled: false,
                ownerIsActiveSpecialRival: false,
                starterOffer: () => false,
                requireStarterOffer: false);
            Assert.True(office.Accepted);
            var lot = HqGate.PickOfficeLot(
                new List<SiteCandidate>
                {
                    new SiteCandidate("ba:street_thirdavenue", 12, 0, 10m, 300m, 3000m, "lowermanhattan", 0)
                },
                cash: 30000m,
                reserve: 5000m);
            Assert.True(lot.Chosen);
            Assert.Equal("ba:street_thirdavenue", lot.Street);
            Assert.Equal(12, lot.Number);

            // Step 3: Fit out HQ remotely and record evidence
            var step3 = HqGate.NextAction(stage2, hasHeadquarters: true, hqCourseDone: true, hqFitted: false);
            Assert.Equal(HqAction.FitOutHq, step3);

            var dir = Path.Combine(Path.GetTempPath(), "ChaoticCEO_HqGate_" + Path.GetRandomFileName());
            try
            {
                var line = HqGate.Record(dir, "hq.fitted", day: 5, street: "ba:street_thirdavenue", number: 12);
                Assert.Contains("hq.fitted ", line);
                var missed = HqGate.Miss(dir, day: 22, reason: "no-lot");
                Assert.Contains("hq.missed ", missed);
                Assert.Contains("reason=no-lot", missed);
                Assert.Contains("day=5", line);
                Assert.Contains("street=ba:street_thirdavenue", line);
                Assert.Contains("number=12", line);
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }

            // Step 4: Done
            var step4 = HqGate.NextAction(stage2, hasHeadquarters: true, hqCourseDone: true, hqFitted: true);
            Assert.Equal(HqAction.None, step4);
        }

        [Fact]
        public void MultiDayCourse_CompletesAcrossConsecutiveSchoolDays()
        {
            // Headquarters requires > 14h (e.g. 1200 min = 20h). Day 1 studies 14h (840 min), Day 2 completes remaining 6h (360 min).
            var day1 = CourseRun.Decide(
                autopilot: true,
                course: "headquarters",
                cash: 25000m,
                hour: 6,
                pricePerHour: 100,
                requiredMinutes: 1200,
                day: 12,
                street: "",
                number: 0,
                studiedMinutes: 0);
            Assert.False(day1.Take);
            Assert.Equal("studied", day1.Reason);
            Assert.Equal(840, day1.SessionMinutes);
            Assert.Contains("course.studied ", day1.Line);
            Assert.Contains("done=840/1200", day1.Line);

            var day2 = CourseRun.Decide(
                autopilot: true,
                course: "headquarters",
                cash: 25000m,
                hour: 6,
                pricePerHour: 100,
                requiredMinutes: 1200,
                day: 13,
                street: "",
                number: 0,
                studiedMinutes: 840);
            Assert.True(day2.Take);
            Assert.Equal("taken", day2.Reason);
            Assert.Equal(360, day2.SessionMinutes);
            Assert.Contains("course.taken ", day2.Line);
        }

        [Fact]
        public void GhostCleaner_CanAssignToBuildingRejectsEmployeeFromAnotherStore()
        {
            // Harvest 1.24.2.18 soak: stealing Store #1's cleaner for Store #2 overwrote assignedAddress
            // and left orphaned WorkShifts on Store #1 -> BizMan rendered "New Text / {hours} h".
            Assert.True(StoreOps.CanAssignToBuilding(null, "ba:street_thirdstreet 41"));
            Assert.True(StoreOps.CanAssignToBuilding("", "ba:street_thirdstreet 41"));
            Assert.True(StoreOps.CanAssignToBuilding("ba:street_thirdstreet 41", "ba:street_thirdstreet 41"));
            Assert.False(StoreOps.CanAssignToBuilding("ba:street_thirdstreet 41", "ba:street_seventhavenue 30"));
            Assert.False(StoreOps.CanAssignToBuilding("ba:street_thirdstreet 41", ""));
        }
    }
}
