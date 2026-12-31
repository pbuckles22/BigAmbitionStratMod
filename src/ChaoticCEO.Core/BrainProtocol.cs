using System;
using System.Security.Cryptography;
using System.Text;

namespace ChaoticCEO.Core
{
    public static class BrainProtocol
    {
        public const int Version = 1;
        public const int TokenBytes = 32;
        public const string HandshakePath = "/handshake";
        public const string HandshakeBody = "handshake-ok";
        public const string SnapshotPath = "/snapshot";
        public const string SnapshotBody = "snapshot-ok";
        public const string AnalyticsPath = "/analytics";
        public const string DecidePath = "/decide";
        public const string IntentPath = "/intent";

        public static bool HostAllowed(string? host, int port)
        {
            if (string.IsNullOrEmpty(host) || port <= 0)
            {
                return false;
            }

            return string.Equals(host, "127.0.0.1:" + port, StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "localhost:" + port, StringComparison.OrdinalIgnoreCase);
        }

        public static bool OriginAllowed(string? origin)
        {
            if (string.IsNullOrEmpty(origin))
            {
                return true;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Matches(int expected, int actual)
        {
            return expected == Version && actual == Version;
        }

        public static string NewToken()
        {
            var bytes = new byte[TokenBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var text = new StringBuilder(TokenBytes * 2);
            for (var i = 0; i < bytes.Length; i++)
            {
                text.Append(bytes[i].ToString("x2"));
            }

            return text.ToString();
        }

        public static bool TokenEquals(string? left, string? right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right) || left.Length != right.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }

            return diff == 0;
        }
    }
}
