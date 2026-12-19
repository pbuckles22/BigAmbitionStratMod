using System.Collections.Generic;
using Buildings.Office.Headquarters;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class InsuranceBridge
    {
        public static void Advance(string localAppData, GameInstance current)
        {
            if (current == null || string.IsNullOrEmpty(localAppData) || current.hrManagerPlans == null)
            {
                return;
            }

            var api = GameApi.Live();
            var stageTwo = false;
            var liveCap = 0;
            var assigned = 0;
            var skill = 0f;
            var seated = false;
            HrManagerPlan? open = null;
            foreach (var plan in current.hrManagerPlans)
            {
                if (plan == null || string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    continue;
                }

                seated = true;
                stageTwo = true;
                assigned += plan.NumberOfAssignedEmployees;
                if (plan.MaxEmployees > liveCap)
                {
                    liveCap = plan.MaxEmployees;
                }

                if (plan.HrManagerSkillValue > skill)
                {
                    skill = plan.HrManagerSkillValue;
                }

                if (open == null)
                {
                    open = plan;
                }
            }

            if (open == null)
            {
                return;
            }

            var currentTier = TierOf(open);
            var pending = Pending(current, open.id);
            var ready = pending != null && current.Day >= pending.dayToSendOffer;
            if (ready && pending != null && pending.initialOfferPrice <= 0f)
            {
                pending.SendOffer();
            }

            ready = pending != null && pending.initialOfferPrice > 0f && !pending.negotiationFinished;
            var pick = HrPolicy.Decide(
                seated,
                stageTwo,
                assigned,
                DistrictStores(current),
                currentTier,
                skill,
                liveCap,
                pending != null && !pending.negotiationFinished,
                ready,
                api);
            if (!pick.Act)
            {
                if (currentTier != InsuranceTier.None)
                {
                    HrPolicy.RecordOn(
                        localAppData,
                        currentTier,
                        pick.BackupCashiers,
                        liveCap,
                        api.Call("insurance accept"),
                        current.Day);
                }

                return;
            }

            if (pick.Action == "contact")
            {
                if (current.healthInsurancePlanOffers == null)
                {
                    current.healthInsurancePlanOffers = new List<HealthInsurancePlanOffer>();
                }

                var want = pick.Wanted == InsuranceTier.None ? HealthInsurancePlanType.Bronze : ToGame(pick.Wanted);
                if (skill < MinSkill(want))
                {
                    want = HealthInsurancePlanType.Bronze;
                }

                current.healthInsurancePlanOffers.Add(new HealthInsurancePlanOffer(open.id, want));
                HrPolicy.Record(localAppData, pick, current.Day);
                SaveGameManager.MarkChange();
                return;
            }

            if (pick.Action == "accept" && pending != null)
            {
                pending.AcceptOffer(pending.initialOfferPrice);
                HrPolicy.RecordOn(
                    localAppData,
                    HrPolicy.Parse(open.healthInsurancePlan == null ? "" : open.healthInsurancePlan.planType.ToString()),
                    pick.BackupCashiers,
                    liveCap,
                    pick.Call,
                    current.Day);
                SaveGameManager.MarkChange();
                return;
            }

            if (pick.Action == "upgrade" && open.CanUpgradeHealthInsurancePlan())
            {
                open.UpgradeHealthInsurancePlan();
                HrPolicy.RecordOn(
                    localAppData,
                    HrPolicy.Parse(open.healthInsurancePlan == null ? "" : open.healthInsurancePlan.planType.ToString()),
                    pick.BackupCashiers,
                    liveCap,
                    pick.Call,
                    current.Day);
                SaveGameManager.MarkChange();
            }
        }

        public static bool Seated(GameInstance? current)
        {
            if (current?.hrManagerPlans == null)
            {
                return false;
            }

            foreach (var plan in current.hrManagerPlans)
            {
                if (plan != null && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                {
                    return true;
                }
            }

            return false;
        }

        private static InsuranceTier TierOf(HrManagerPlan plan)
        {
            if (plan.healthInsurancePlan == null)
            {
                return InsuranceTier.None;
            }

            return HrPolicy.Parse(plan.healthInsurancePlan.planType.ToString());
        }

        private static HealthInsurancePlanOffer? Pending(GameInstance current, string planId)
        {
            if (current.healthInsurancePlanOffers == null)
            {
                return null;
            }

            foreach (var offer in current.healthInsurancePlanOffers)
            {
                if (offer != null && offer.hrManagerPlanId == planId && !offer.negotiationFinished)
                {
                    return offer;
                }
            }

            return null;
        }

        private static int DistrictStores(GameInstance current)
        {
            var counts = new Dictionary<string, int>();
            var best = 0;
            if (current.BuildingRegistrations == null)
            {
                return 0;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || !building.RentedByPlayer)
                {
                    continue;
                }

                var hood = building.Neighborhood ?? "";
                if (hood.Length == 0)
                {
                    continue;
                }

                counts.TryGetValue(hood, out var n);
                n++;
                counts[hood] = n;
                if (n > best)
                {
                    best = n;
                }
            }

            return best;
        }

        private static HealthInsurancePlanType ToGame(InsuranceTier tier)
        {
            if (tier == InsuranceTier.Gold)
            {
                return HealthInsurancePlanType.Gold;
            }

            if (tier == InsuranceTier.Silver)
            {
                return HealthInsurancePlanType.Silver;
            }

            return HealthInsurancePlanType.Bronze;
        }

        private static float MinSkill(HealthInsurancePlanType type)
        {
            return HealthInsuranceHelper.GetMinSkillForPlan(type);
        }
    }
}
