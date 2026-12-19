namespace ChaoticCEO
{
    /// <summary>
    /// Production Brain profiles leave this off. Needs, staff, and sick holds
    /// run only when a harness turns it on.
    /// </summary>
    public static class DevTestHarness
    {
        public static bool Enabled = false;

        public static bool HoldsAllowed => Enabled;
    }

    public static class ProductionHolds
    {
        public static PlayerNeeds? TickNeeds(
            NeedsWatch watch,
            string localAppData,
            object? save,
            int day,
            PlayerNeeds now)
        {
            if (!DevTestHarness.HoldsAllowed || watch == null)
            {
                return null;
            }

            return watch.Tick(localAppData, save, day, now);
        }

        public static string TickStaff(
            StaffHoldWatch watch,
            string? localAppData,
            int day,
            int hour,
            int employees,
            int raised,
            int aged,
            int complaints,
            int poach,
            int sick)
        {
            if (!DevTestHarness.HoldsAllowed || watch == null)
            {
                return "";
            }

            return watch.Tick(localAppData, day, hour, employees, raised, aged, complaints, poach, sick);
        }
    }
}
