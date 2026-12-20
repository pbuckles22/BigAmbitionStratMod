namespace ChaoticCEO
{
    // Hitch #1: recurring FindObjectsOfType stays off the hot path when a live ref is fresh.
    public static class SceneCache
    {
        // Business Brain runs every 3.0s. TTL must outlive that pulse or every tick rescans.
        public const float DefaultTtlSec = 6.0f;

        public static bool NeedFind(bool hasLiveRef)
        {
            return !hasLiveRef;
        }

        public static bool Fresh(float now, float cachedAt, float ttlSec)
        {
            return cachedAt > 0f && now - cachedAt < ttlSec;
        }

        public static bool ReuseFind(
            string? cachedType,
            string? wantType,
            float now,
            float cachedAt,
            float ttlSec)
        {
            return !string.IsNullOrEmpty(cachedType)
                && cachedType == wantType
                && Fresh(now, cachedAt, ttlSec);
        }

        public static bool KeepFind(string? cachedType, string? wantType)
        {
            return !string.IsNullOrEmpty(cachedType)
                && !string.IsNullOrEmpty(wantType)
                && cachedType != wantType;
        }
    }
}
