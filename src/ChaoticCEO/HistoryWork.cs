namespace ChaoticCEO
{
    public static class HistoryWork
    {
        public static int CacheRebuilds { get; private set; }
        public static int CacheAppends { get; private set; }
        public static int LogAppends { get; private set; }
        public static int FullLogSplits { get; private set; }
        public static int CsvRewrites { get; private set; }
        public static int CsvAppends { get; private set; }

        public static void Reset()
        {
            CacheRebuilds = 0;
            CacheAppends = 0;
            LogAppends = 0;
            FullLogSplits = 0;
            CsvRewrites = 0;
            CsvAppends = 0;
        }

        internal static void NoteCacheRebuild()
        {
            CacheRebuilds++;
        }

        internal static void NoteCacheAppend()
        {
            CacheAppends++;
        }

        internal static void NoteLogAppend()
        {
            LogAppends++;
        }

        internal static void NoteFullLogSplit()
        {
            FullLogSplits++;
        }

        internal static void NoteCsvRewrite()
        {
            CsvRewrites++;
        }

        internal static void NoteCsvAppend()
        {
            CsvAppends++;
        }
    }
}
