namespace ChaoticCEO
{
    // Hitch #1: IntroBridge must not FindObjectOfType every fast tick after intro settles.
    public static class IntroScan
    {
        public static bool SkipFind(bool settled)
        {
            return settled;
        }

        // The main menu has no load screen, so CityReady alone is true there.
        // A save must be loaded before a missing intro panel means the city is up.
        public static bool SaveReady(bool savePresent, bool cityReady)
        {
            return savePresent && cityReady;
        }

        public static bool ShouldSettle(
            bool customizerPresent,
            bool startedAlready,
            bool cityReady = false,
            bool greyPresent = false)
        {
            if (customizerPresent)
            {
                return false;
            }

            if (startedAlready)
            {
                return true;
            }

            // A continue loads the city without intro.started. Keep scanning on the
            // title screen, where no save is loaded. Once the city is up and the
            // grey panel is gone, stop.
            return cityReady && !greyPresent;
        }
    }
}
