using System;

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

        public static Action? SceneScan;

        public static void NoteLogWalk()
        {
            LogWalks++;
        }

        public static void NoteCfgRead()
        {
            CfgReads++;
        }

        public static void NoteSceneFind()
        {
            SceneFinds++;
            SceneScan?.Invoke();
        }
    }
}
