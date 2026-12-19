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

            PaidSurvival.Record(localAppData, survival, day);
            return true;
        }
    }
}
