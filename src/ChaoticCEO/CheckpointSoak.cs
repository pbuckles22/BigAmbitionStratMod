using System.IO;

namespace ChaoticCEO
{
    public static class CheckpointSoak
    {
        public const string FileName = "soak.harness";

        public static string Path(string localAppData)
        {
            return System.IO.Path.Combine(localAppData ?? "", LoadLog.ModId, FileName);
        }

        public static bool Armed(string localAppData)
        {
            var path = Path(localAppData);
            return path.Length > 0 && File.Exists(path);
        }
    }
}
