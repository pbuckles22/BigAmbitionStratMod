using System.Collections.Generic;

namespace ChaoticCEO
{
    // Pure playbook decide. Link still executes; Brain shadows this same pick.
    public static class WinDecide
    {
        public static PlaybookStep Next(PlannerFacts facts)
        {
            var clear = false;
            return Next(facts, ref clear);
        }

        public static PlaybookStep Next(PlannerFacts facts, ref bool clearPending)
        {
            clearPending = false;
            if (facts == null)
            {
                return PlaybookStep.None();
            }

            var pending = facts.PendingOpen ?? "";
            var ownedHealth = facts.OwnedHealth;
            var roiStores = facts.RoiStores;
            var hard = facts.Hard;
            var roi = ownedHealth != null && ownedHealth.Count > 0
                ? (roiStores != null ? UnitRoi.ForStores(roiStores, hard) : UnitRoi.ForHealth(ownedHealth, hard))
                : UnitRoiPick.Proven();
            OpenPick open;
            SitePick where;
            if (pending.Length > 0)
            {
                if (ownedHealth != null && ownedHealth.Count > 0)
                {
                    var lots = facts.OwnedLots ?? Where.LotsFromHealth(ownedHealth);
                    where = Where.ScoreLaterStore(
                        facts.Sites,
                        lots,
                        facts.Cash,
                        facts.Reserve,
                        pending,
                        facts.LoanRoom);
                }
                else
                {
                    where = facts.Stage <= 1
                        ? Where.DecideStageOne(facts.Sites, facts.Cash, facts.Reserve)
                        : Where.Decide(facts.Sites, facts.Cash, facts.Reserve);
                }

                if (!where.Chosen)
                {
                    clearPending = true;
                }
                else if (!roi.Unlock)
                {
                    where = SitePick.None();
                }
                else if (ownedHealth != null
                    && ownedHealth.Count > 0
                    && HoldsLaterRent(facts.Sites, where, facts.Cash, facts.Reserve, facts.Money))
                {
                    where = SitePick.None();
                }

                open = OpenPick.None();
            }
            else
            {
                open = Open.Decide(
                    facts.Stage,
                    facts.Opens,
                    facts.TruckLoadFraction,
                    ownedHealth,
                    roiStores: roiStores,
                    hard: hard,
                    officeLeap: facts.OfficeLeap);
                if (open.Chosen && !roi.Unlock)
                {
                    open = OpenPick.None();
                }

                where = SitePick.None();
            }

            if (CourseGate.Slug(facts.RequiredCourse).Length > 0)
            {
                open = OpenPick.None();
                where = SitePick.None();
            }

            return Playbook.Decide(
                open,
                where,
                LayoutPick.None(),
                PricePick.None(),
                SupplyPick.None(),
                TruckPick.None(),
                WarehousePick.None(),
                ManagerPick.None(),
                facts.Money ?? MoneyPick.None(),
                EstatePick.None(),
                ClosePick.None(),
                facts.Run ?? RunPick.None(),
                facts.Tax);
        }

        private static bool HoldsLaterRent(
            IReadOnlyList<SiteCandidate>? sites,
            SitePick where,
            decimal cash,
            decimal reserve,
            MoneyPick? money)
        {
            if (money != null && money.Chosen && money.Action == "loan")
            {
                return false;
            }

            var need = 0m;
            if (sites != null)
            {
                foreach (var site in sites)
                {
                    if (site != null && site.Street == where.Street && site.Number == where.Number)
                    {
                        need = site.FullCapexNeed;
                        break;
                    }
                }
            }

            return need > 0m && cash - reserve < need;
        }
    }
}
