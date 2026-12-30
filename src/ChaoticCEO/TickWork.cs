namespace ChaoticCEO
{
    public static class TickWork
    {
        public static int LogWalks { get; private set; }
        public static int CfgReads { get; private set; }
        public static int SceneFinds { get; private set; }

        public static void Reset()
        {
            LogWalks = 0;
            CfgReads = 0;
            SceneFinds = 0;
        }

        internal static void NoteLogWalk()
        {
            LogWalks++;
        }

        internal static void NoteCfgRead()
        {
            CfgReads++;
        }

        internal static void NoteSceneFind()
        {
            SceneFinds++;
            WorkBudget.NoteSceneScan();
        }
    }
}
