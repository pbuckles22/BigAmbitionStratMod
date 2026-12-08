namespace ChaoticCEO
{
    // Hitch #1: IntroBridge must not FindObjectOfType every fast tick after intro settles.
    public static class IntroScan
    {
        public static bool SkipFind(bool settled)
        {
            return settled;
        }

        public static bool ShouldSettle(bool customizerPresent, bool startedAlready)
        {
            return !customizerPresent && startedAlready;
        }
    }
}
