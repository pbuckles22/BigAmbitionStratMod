namespace ChaoticCEO
{
    /// <summary>
    /// One LoadBusinessLayoutSet per settled enter. Hold while mid-fade or not inside.
    /// </summary>
    public static class SceneEnter
    {
        public static string Pulse(
            bool insideReady,
            bool typed,
            bool hasItems,
            bool attempted)
        {
            if (hasItems)
            {
                return "done";
            }

            if (!insideReady)
            {
                return "hold";
            }

            if (!typed || attempted)
            {
                return "idle";
            }

            return "load";
        }

        public static bool MayLoad(string pulse)
        {
            return pulse == "load";
        }
    }

    public sealed class SceneEnterWatch
    {
        private bool _attempted;

        public string Next(bool insideReady, bool typed, bool hasItems)
        {
            var pulse = SceneEnter.Pulse(insideReady, typed, hasItems, _attempted);
            if (pulse == "hold")
            {
                _attempted = false;
                return pulse;
            }

            if (pulse == "load")
            {
                _attempted = true;
                return pulse;
            }

            if (pulse == "done")
            {
                _attempted = false;
                return pulse;
            }

            return pulse;
        }

        public void Clear()
        {
            _attempted = false;
        }
    }
}
