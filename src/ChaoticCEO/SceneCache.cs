namespace ChaoticCEO
{
    // Hitch #1: recurring FindObjectsOfType stays off the hot path when a live ref is fresh.
    public static class SceneCache
    {
        public const float DefaultTtlSec = 3.0f;

        public static bool NeedFind(bool hasLiveRef)
        {
            return !hasLiveRef;
        }

        public static bool Fresh(float now, float cachedAt, float ttlSec)
        {
            return cachedAt > 0f && now - cachedAt < ttlSec;
        }
    }
}
