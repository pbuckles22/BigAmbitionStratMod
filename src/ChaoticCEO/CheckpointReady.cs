namespace ChaoticCEO
{
    // 10.5-rb.3. CP-04 facts: first warehouse fitted and supplied, flagship fitted and G1–G5 Ready.
    public static class CheckpointReady
    {
        public static bool Warehouse(bool fitted, bool supplied)
        {
            return fitted && supplied;
        }

        public static bool Flagship(bool fitted, bool healthReady)
        {
            return fitted && healthReady;
        }
    }
}
