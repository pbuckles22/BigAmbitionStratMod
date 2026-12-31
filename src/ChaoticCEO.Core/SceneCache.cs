namespace ChaoticCEO
{
    // Hitch #1: recurring FindObjectsOfType stays off the hot path when a live ref is held.
    public static class SceneCache
    {
        // Business Brain runs every 3.0s. TTL must outlive that pulse or every tick rescans.
        public const float DefaultTtlSec = 6.0f;

        private static string _heldScene = "";
        private static bool _heldPopulated;
        private static int _generation;

        public static string HeldScene => _heldScene;

        public static bool HeldPopulated => _heldPopulated;

        public static int Generation => _generation;

        public static bool NeedFind(bool hasLiveRef)
        {
            return !hasLiveRef;
        }

        // Remote buildings have no loaded station controllers. A city-wide
        // FindObjectsOfType cannot answer that office and hitches the BizTick.
        public static bool NeedSceneFind(bool playerInside)
        {
            return playerInside;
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

        public static string SceneKey(string? street, int number, bool inside)
        {
            return (street ?? "")
                + " "
                + number.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + (inside ? " in" : " out");
        }

        // A populated find stays until the scene key changes. An empty find
        // stays live so a later stamp can still place the missing station.
        public static bool HoldFind(bool populated, string? cachedScene, string? scene)
        {
            return populated
                && !string.IsNullOrEmpty(cachedScene)
                && cachedScene == scene;
        }

        public static bool ShouldScan(bool populated, string? cachedScene, string? scene)
        {
            return !HoldFind(populated, cachedScene, scene);
        }

        // Headless stand-in for FindObjectsOfType. A live bridge still scans only
        // when this returns true, and the budget counts that scan.
        public static bool TakeSceneScan(bool populated, string? cachedScene, string? scene, bool playerInside)
        {
            if (!NeedSceneFind(playerInside) || !ShouldScan(populated, cachedScene, scene))
            {
                return false;
            }

            TickWork.NoteSceneFind();
            return true;
        }

        public static void Remember(string? scene, bool populated)
        {
            _heldScene = scene ?? "";
            _heldPopulated = populated;
        }

        public static void Forget()
        {
            _heldScene = "";
            _heldPopulated = false;
            _generation++;
        }
    }
}
