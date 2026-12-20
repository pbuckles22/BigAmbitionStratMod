using System.Collections.Generic;

namespace ChaoticCEO
{
    // 10.5d-office-leap. After Stage1GymCap and a fitted HQ, take Office Businesses
    // and open one Law Firm. Doctrine: strategy/00_northstar.md course lock 2.
    public static class OfficeLeap
    {
        public const string DiplomaSlug = "office-businesses";

        public const string DiplomaCourse = "Office Businesses";

        public const string LawyerSkill = "ba:skill_lawyer";

        public const int CapacityFloor = 50;

        public const decimal FlagshipProfit = 180m;

        public const string Why = "office_leap";

        public static bool Ready(int gymCount, bool hqFitted)
        {
            return gymCount >= Where.Stage1GymCap && hqFitted;
        }

        public static bool NeedsDiploma(int gymCount, bool hqFitted, bool diplomaDone)
        {
            return Ready(gymCount, hqFitted) && !diplomaDone;
        }

        public static string NextType(int gymCount, bool hqFitted, bool diplomaDone, bool lawFirmOwned)
        {
            if (gymCount < Where.Stage1GymCap)
            {
                return BusinessTypes.Gym;
            }

            if (!hqFitted || !diplomaDone || lawFirmOwned)
            {
                return "";
            }

            return BusinessTypes.LawFirm;
        }

        public static bool ShouldOpen(int gymCount, bool hqFitted, bool diplomaDone, bool lawFirmOwned)
        {
            return NextType(gymCount, hqFitted, diplomaDone, lawFirmOwned) == BusinessTypes.LawFirm;
        }

        public static IReadOnlyList<OpenCandidate> Candidates()
        {
            return new[]
            {
                new OpenCandidate(
                    BusinessTypes.LawFirm,
                    "office",
                    FlagshipProfit,
                    wholesalerSells: false,
                    "office",
                    ownedOfFamily: 0,
                    familyHasWarehouse: false),
            };
        }

        public static decimal SeedStock(string? businessType)
        {
            return (businessType ?? "") == BusinessTypes.LawFirm ? 0m : GymDrinks.CashBuffer;
        }

        public static bool IsLawFirm(string? businessType)
        {
            return (businessType ?? "") == BusinessTypes.LawFirm;
        }

        // Doctrine: strategy/02_hours_shifts_and_hr.md weekday office, 1 FT per station.
        public static int LawyerSeats(int computers)
        {
            return computers > 0 ? computers : 0;
        }

        public static string NextLawyerSeat(
            IReadOnlyList<string>? computers,
            IReadOnlyList<string>? covered)
        {
            if (computers == null || computers.Count == 0)
            {
                return "";
            }

            foreach (var computer in computers)
            {
                if (string.IsNullOrEmpty(computer) || ContainsId(covered, computer))
                {
                    continue;
                }

                return computer;
            }

            return "";
        }

        public static int LawFirmCount(IReadOnlyList<OwnedLot>? owned)
        {
            if (owned == null)
            {
                return 0;
            }

            var count = 0;
            foreach (var lot in owned)
            {
                if (lot != null && IsLawFirm(lot.BusinessType))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool ContainsId(IReadOnlyList<string>? ids, string want)
        {
            if (ids == null)
            {
                return false;
            }

            foreach (var id in ids)
            {
                if (id == want)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
