namespace ChaoticCEO
{
    /// <summary>
    /// One grey CONTINUE after the intro text is on screen.
    /// Skip only finishes the fade. InstantClose and durationBetween stay out.
    /// Continue() is LoadScene.LoadGame; calling it while the fade is hidden
    /// sets isLoading and the button then does nothing.
    /// </summary>
    public static class GreyContinue
    {
        public const string ContinueCall = "Intro.IntroToGameTransition.Continue";

        public const float ShownAlpha = 0.99f;

        public static bool TextShown(float minAlpha)
        {
            return minAlpha >= ShownAlpha;
        }

        public static bool ShouldFinishText(bool panelPresent, bool textShown, bool alreadyContinued)
        {
            return panelPresent && !textShown && !alreadyContinued;
        }

        public static bool ShouldContinue(
            bool startedAlready,
            bool panelPresent,
            bool textShown,
            bool alreadyContinued)
        {
            return startedAlready && panelPresent && textShown && !alreadyContinued;
        }

        public static bool ShouldInstantClose()
        {
            return false;
        }

        public static bool TouchDuration()
        {
            return false;
        }

        /// <summary>
        /// After StartGame, keep Find until Continue lands.
        /// A city that is already up, with no grey panel, latches the scan.
        /// The customizer still owns the tick while it is on screen.
        /// </summary>
        public static bool HoldFind(
            bool startedAlready,
            bool customizerPresent,
            bool panelPresent,
            bool alreadyContinued,
            bool cityReady)
        {
            if (!startedAlready || customizerPresent || alreadyContinued)
            {
                return false;
            }

            if (panelPresent)
            {
                return true;
            }

            return !cityReady;
        }
    }
}
