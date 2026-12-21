using BigAmbitions.Items;
using Helpers;

namespace ChaoticCEO
{
    public static class PaidSurvivalBridge
    {
        public static bool Care(string localAppData, TimeCarePick? pick, int day)
        {
            if (pick == null || !pick.Due)
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            var cash = (decimal)PlayerHelper.GetPersonalWealth().cash;
            var needs = TimeAdvanceBridge.Read();
            var survival = PaidSurvival.Decide(needs, cash, GameApi.Live());
            if (!survival.Paid)
            {
                return false;
            }

            if (!TimeAdvanceBridge.CarePaid(pick))
            {
                return false;
            }

            var after = PaidSurvival.AfterCare(survival, TimeAdvanceBridge.Read());
            PaidSurvival.Record(localAppData, after, day);
            return true;
        }
    }
}
