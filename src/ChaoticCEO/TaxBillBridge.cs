using Helpers;

namespace ChaoticCEO
{
    public static class TaxBillBridge
    {
        public static (decimal current, decimal back) Due()
        {
            try
            {
                var current = TaxHelper.HasCurrentTaxesToPay()
                    ? (decimal)TaxHelper.GetCurrentTaxesToPay()
                    : 0m;
                var back = TaxHelper.HasBackTaxesToPay()
                    ? (decimal)TaxHelper.GetBackTaxesToPay()
                    : 0m;
                return (current, back);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TaxBillBridge.Due.1", "");
                return (0m, 0m);
            }
        }

        public static decimal Rate()
        {
            try
            {
                var vars = SaveGameManager.Current?.gameVariables;
                return TaxPolicy.RateFromPercent(vars != null ? vars.taxPercentage : 0);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TaxBillBridge.Rate.1", "");
                return TaxPolicy.EstimatedTaxRate;
            }
        }

        public static int DaysUntilDue(int currentDay)
        {
            try
            {
                return TaxPolicy.DaysUntilDue(currentDay, TaxHelper.GetCurrentTaxesDueDay());
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TaxBillBridge.DaysUntilDue.1", "");
                return 0;
            }
        }

        public static decimal? CurrentPeriodTax()
        {
            try
            {
                var current = SaveGameManager.Current;
                var vars = current?.gameVariables;
                if (current == null || vars == null || vars.daysPerYear <= 0 || current.Day <= 0)
                {
                    return null;
                }

                var daysPerYear = vars.daysPerYear;
                var periodStartDay = ((current.Day - 1) / daysPerYear) * daysPerYear + 1;
                var result = TaxCalculationHelper.CalculateCurrentPeriod(
                    periodStartDay,
                    current.Day,
                    daysPerYear,
                    vars.taxPercentage);
                return result.TotalTax;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TaxBillBridge.CurrentPeriodTax.1", "");
                return null;
            }
        }

        public static bool Live(TaxPick? pick)
        {
            if (pick == null || !pick.Paid)
            {
                return false;
            }

            try
            {
                var ok = true;
                if (pick.Current > 0m)
                {
                    ok = TaxHelper.PayCurrentTaxes((float)pick.Current) && ok;
                }

                if (pick.Back > 0m)
                {
                    ok = TaxHelper.PayBackTaxes((float)pick.Back) && ok;
                }

                return ok;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TaxBillBridge.Live.1", "");
                return false;
            }
        }
    }
}
