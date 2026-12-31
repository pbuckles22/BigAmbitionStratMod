using System;
using System.IO;

namespace ChaoticCEO
{
    public static class Packaging
    {
        public const string RootDll = "ChaoticCEO.Link.dll";
        public const string CoreDll = "ChaoticCEO.Core.dll";
        public const string BrainExe = "ChaoticCEO.Brain.exe";
        public const string Loopback = "127.0.0.1";
        public const int PortMin = 8340;
        public const int PortMax = 8349;
        public const int UnloadBudgetMs = 1000;
        public const string HealthBody = "brain-ok";

        public static bool PortAllowed(int port)
        {
            return port >= PortMin && port <= PortMax;
        }

        public static string CorePath(string modsLocalRoot)
        {
            return Path.Combine(modsLocalRoot, LoadLog.ModId, "Dependencies", CoreDll);
        }

        public static string BrainPath(string modsLocalRoot)
        {
            return Path.Combine(modsLocalRoot, LoadLog.ModId, "Brain", BrainExe);
        }

        public static string CoreToken()
        {
            return "core-ok";
        }

        public static bool IsFrameworkDependent(string brainExe)
        {
            if (string.IsNullOrEmpty(brainExe) || !File.Exists(brainExe))
            {
                return false;
            }

            var config = Path.Combine(
                Path.GetDirectoryName(brainExe) ?? "",
                "ChaoticCEO.Brain.runtimeconfig.json");
            if (!File.Exists(config))
            {
                return false;
            }

            var text = File.ReadAllText(config);
            return text.IndexOf("includedFrameworks", StringComparison.Ordinal) < 0
                && new FileInfo(brainExe).Length < 20_000_000;
        }
    }
}
