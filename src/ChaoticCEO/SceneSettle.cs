namespace ChaoticCEO
{
    public static class SceneSettle
    {
        public static bool YieldAfterLoad(bool loadedThisTick)
        {
            return loadedThisTick;
        }

        public static bool LayoutLoadedLine(string? line)
        {
            return !string.IsNullOrEmpty(line)
                && line.StartsWith("layout.loaded ", System.StringComparison.Ordinal);
        }

        public static bool RestaffReady(bool hasItems, bool priorStaffStep)
        {
            return hasItems && priorStaffStep;
        }
    }
}
