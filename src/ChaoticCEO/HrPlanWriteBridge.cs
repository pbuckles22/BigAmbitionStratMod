using System.Collections.Generic;
using Buildings.Office.Headquarters;
using Entities;

namespace ChaoticCEO
{
    public static class HrPlanWriteBridge
    {
        public static void Apply(string localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var api = GameApi.Live();
            if (current.hrManagerPlans != null)
            {
                foreach (var plan in current.hrManagerPlans)
                {
                    if (plan == null || plan.headquartersAddress != hq.Address)
                    {
                        continue;
                    }

                    var seated = !string.IsNullOrEmpty(plan.assignedEmployeeId);
                    var pick = HrPlanWrite.WriteHr(seated, plan.id, plan.trainingTarget, plan.replaceAbsentEmployees, api);
                    if (!pick.Write)
                    {
                        continue;
                    }

                    plan.trainingTarget = pick.TrainingTarget;
                    plan.replaceAbsentEmployees = pick.ReplaceAbsent;
                    HrPlanWrite.Record(localAppData, pick, current.Day);
                }
            }

            if (current.headhunterPlans == null)
            {
                return;
            }

            foreach (var plan in current.headhunterPlans)
            {
                if (plan == null || plan.headquartersAddress != hq.Address)
                {
                    continue;
                }

                var bound = !string.IsNullOrEmpty(plan.assignedEmployeeId);
                var pick = HrPlanWrite.WriteHunt(
                    bound,
                    plan.id,
                    plan.automaticallyReplaceOnResign && plan.automaticallyReplaceOnRetire,
                    plan.dealBreakerTypes == null ? 0 : plan.dealBreakerTypes.Count,
                    (int)plan.skillValueTarget,
                    api);
                if (!pick.Write)
                {
                    continue;
                }

                plan.automaticallyReplaceOnResign = true;
                plan.automaticallyReplaceOnRetire = true;
                plan.skillValueTarget = pick.SkillTarget;
                if (plan.dealBreakerTypes == null)
                {
                    plan.dealBreakerTypes = new List<string>();
                }
                else
                {
                    plan.dealBreakerTypes.Clear();
                }

                if (!plan.isRecruiting)
                {
                    plan.StartRecruiting();
                }

                HrPlanWrite.Record(localAppData, pick, current.Day);
            }

            SaveGameManager.MarkChange();
        }
    }
}
