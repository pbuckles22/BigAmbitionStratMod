namespace ChaoticCEO
{
    public static class SceneSettle
    {
        public static bool YieldAfterLoad(bool loadedThisTick)
        {
            return loadedThisTick;
        }

        public static bool YieldAfterRent(bool rentedThisTick)
        {
            return rentedThisTick;
        }

        public static bool LayoutLoadedLine(string? line)
        {
            return !string.IsNullOrEmpty(line)
                && line.StartsWith("layout.loaded ", System.StringComparison.Ordinal);
        }

        public static bool BuildingRentedLine(string? line)
        {
            return !string.IsNullOrEmpty(line)
                && line.StartsWith("building.rented ", System.StringComparison.Ordinal);
        }

        public static bool RestaffReady(bool hasItems, bool priorStaffStep)
        {
            return hasItems && priorStaffStep;
        }
    }
}
