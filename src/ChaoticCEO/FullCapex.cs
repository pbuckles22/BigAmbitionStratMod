namespace ChaoticCEO
{
    // 10.5-cash.19. Full-CAPEX Need = Deposit + FitOut + SeedStock + 3d wages.
    // Doctrine: strategy/01_cash_first_and_finance.md.
    public static class FullCapex
    {
        public const int WageDays = 3;

        public static decimal Need(decimal deposit, decimal fitOut, decimal seedStock, decimal dailyWages)
        {
            var dep = deposit > 0m ? deposit : 0m;
            var fit = fitOut > 0m ? fitOut : 0m;
            var seed = seedStock > 0m ? seedStock : 0m;
            var wages = dailyWages > 0m ? dailyWages * WageDays : 0m;
            return dep + fit + seed + wages;
        }

        public static decimal ForSite(
            decimal upfrontCost,
            decimal deposit,
            decimal fitOut,
            decimal seedStock,
            decimal dailyWages)
        {
            var need = Need(deposit, fitOut, seedStock, dailyWages);
            var rent = upfrontCost > 0m ? upfrontCost : 0m;
            return need > rent ? need : rent;
        }

        public static decimal WagesForNextStore(decimal empireWages, int ownedStores)
        {
            if (empireWages <= 0m)
            {
                return 0m;
            }

            return ownedStores > 1 ? empireWages / ownedStores : empireWages;
        }

        public static bool FreshSpend(bool hasLoan, bool laterGymNeedsSetup)
        {
            return hasLoan && laterGymNeedsSetup;
        }
    }
}
