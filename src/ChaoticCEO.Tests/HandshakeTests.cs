using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using ChaoticCEO;
using ChaoticCEO.Core;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class HandshakeTests
{
    [Fact]
    public void Protocol_version_is_one()
    {
        Assert.Equal(1, BrainProtocol.Version);
        Assert.Equal(32, BrainProtocol.TokenBytes);
        Assert.Equal("/handshake", BrainProtocol.HandshakePath);
        Assert.Equal("handshake-ok", BrainProtocol.HandshakeBody);
    }

    [Fact]
    public void Host_allowlist_accepts_loopback_with_port()
    {
        Assert.True(BrainProtocol.HostAllowed("127.0.0.1:8340", 8340));
        Assert.True(BrainProtocol.HostAllowed("localhost:8340", 8340));
        Assert.False(BrainProtocol.HostAllowed("127.0.0.1", 8340));
        Assert.False(BrainProtocol.HostAllowed("127.0.0.1:8341", 8340));
        Assert.False(BrainProtocol.HostAllowed("example.com:8340", 8340));
        Assert.False(BrainProtocol.HostAllowed("8322", 8340));
    }

    [Fact]
    public void Origin_allowlist_accepts_missing_or_loopback_origin()
    {
        Assert.True(BrainProtocol.OriginAllowed(null));
        Assert.True(BrainProtocol.OriginAllowed(""));
        Assert.True(BrainProtocol.OriginAllowed("http://127.0.0.1:8340"));
        Assert.True(BrainProtocol.OriginAllowed("http://localhost:8340"));
        Assert.False(BrainProtocol.OriginAllowed("https://bigcopilot.com"));
        Assert.False(BrainProtocol.OriginAllowed("http://example.com"));
    }

    [Fact]
    public void Protocol_match_requires_the_same_version()
    {
        Assert.True(BrainProtocol.Matches(1, 1));
        Assert.False(BrainProtocol.Matches(1, 2));
        Assert.False(BrainProtocol.Matches(BrainProtocol.Version, 0));
    }

    [Fact]
    public void New_token_is_32_bytes_of_hex()
    {
        var token = BrainProtocol.NewToken();
        var other = BrainProtocol.NewToken();

        Assert.Equal(64, token.Length);
        Assert.Matches("^[0-9a-f]{64}$", token);
        Assert.NotEqual(token, other);
        Assert.True(BrainProtocol.TokenEquals(token, token));
        Assert.False(BrainProtocol.TokenEquals(token, other));
        Assert.False(BrainProtocol.TokenEquals(token, ""));
    }

    [Fact]
    public void Link_boot_issues_a_per_boot_token()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var first = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string firstToken;
        try
        {
            Assert.True(first.Started);
            firstToken = first.Token;
            Assert.Equal(64, firstToken.Length);
            Assert.Matches("^[0-9a-f]{64}$", firstToken);
        }
        finally
        {
            BrainHost.Stop(first);
        }

        var second = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(second.Started);
            Assert.Equal(64, second.Token.Length);
            Assert.NotEqual(firstToken, second.Token);
        }
        finally
        {
            BrainHost.Stop(second);
        }
    }

    [Fact]
    public void Ceo_log_records_token_issue_without_the_secret()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
            Assert.Contains("brain.token ", log);
            Assert.Contains(" bytes=32", log);
            Assert.DoesNotContain(session.Token, log);
            Assert.DoesNotMatch(new Regex("[0-9a-f]{64}"), log);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Unauthenticated_health_is_rejected_after_boot()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            var raw = RawRequest(session.Port, "GET", "/health", host: Host(session.Port), token: null, origin: null);
            Assert.Equal(401, raw.Status);
            Assert.NotEqual(Packaging.HealthBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Wrong_bearer_cannot_read_health()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "GET",
                "/health",
                host: Host(session.Port),
                token: new string('a', 64),
                origin: null);
            Assert.Equal(401, raw.Status);
            Assert.NotEqual(Packaging.HealthBody, raw.Body);
            Assert.Equal(Packaging.HealthBody, BrainHost.ReadHealth(session));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Health_before_handshake_is_rejected_even_with_the_boot_token()
    {
        var port = FirstFreePort();
        var token = BrainProtocol.NewToken();
        using var brain = StartBrain(port, token, BrainProtocol.Version);
        try
        {
            WaitPort(port);
            var raw = RawRequest(port, "GET", "/health", host: Host(port), token: token, origin: null);
            Assert.Equal(401, raw.Status);
            Assert.NotEqual(Packaging.HealthBody, raw.Body);

            var handshake = RawRequest(
                port,
                "POST",
                BrainProtocol.HandshakePath,
                host: Host(port),
                token: token,
                origin: null,
                body: "protocol=" + BrainProtocol.Version);
            Assert.Equal(200, handshake.Status);
            Assert.Equal(BrainProtocol.HandshakeBody, handshake.Body);

            var health = RawRequest(port, "GET", "/health", host: Host(port), token: token, origin: null);
            Assert.Equal(200, health.Status);
            Assert.Equal(Packaging.HealthBody, health.Body);
        }
        finally
        {
            StopBrain(brain, port, token);
        }
    }

    [Fact]
    public void Brain_without_a_boot_token_does_not_listen()
    {
        var port = FirstFreePort();
        var start = new ProcessStartInfo
        {
            FileName = Packaging.BrainPath(ModsLocalRoot()),
            Arguments = "--port " + port + " --protocol " + BrainProtocol.Version,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var brain = Process.Start(start) ?? throw new InvalidOperationException("Brain did not start");
        Assert.True(brain.WaitForExit(Packaging.UnloadBudgetMs));
        Assert.Equal(4, brain.ExitCode);
        Assert.ThrowsAny<Exception>(() =>
        {
            using var client = new TcpClient();
            client.Connect(Packaging.Loopback, port);
        });
    }

    [Fact]
    public void Loopback_origin_is_served_when_host_matches()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "GET",
                "/health",
                host: Host(session.Port),
                token: session.Token,
                origin: "http://127.0.0.1:" + session.Port);
            Assert.Equal(200, raw.Status);
            Assert.Equal(Packaging.HealthBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Protocol_mismatch_blocks_handshake_and_health()
    {
        // Chain: Link boot → token → Brain handshake → /health
        var port = FirstFreePort();
        var token = BrainProtocol.NewToken();
        using var brain = StartBrain(port, token, BrainProtocol.Version);
        try
        {
            WaitPort(port);
            var handshake = RawRequest(
                port,
                "POST",
                BrainProtocol.HandshakePath,
                host: Host(port),
                token: token,
                origin: null,
                body: "protocol=99");
            Assert.Equal(409, handshake.Status);
            Assert.NotEqual(BrainProtocol.HandshakeBody, handshake.Body);

            var health = RawRequest(port, "GET", "/health", host: Host(port), token: token, origin: null);
            Assert.Equal(401, health.Status);
            Assert.NotEqual(Packaging.HealthBody, health.Body);
        }
        finally
        {
            StopBrain(brain, port, token);
        }
    }

    [Fact]
    public void Foreign_host_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "GET",
                "/health",
                host: "example.com:" + session.Port,
                token: session.Token,
                origin: null);
            Assert.Equal(403, raw.Status);
            Assert.NotEqual(Packaging.HealthBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Foreign_origin_is_rejected()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "GET",
                "/health",
                host: Host(session.Port),
                token: session.Token,
                origin: "https://bigcopilot.com");
            Assert.Equal(403, raw.Status);
            Assert.NotEqual(Packaging.HealthBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Missing_origin_is_served_when_host_matches()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(
                session.Port,
                "GET",
                "/health",
                host: Host(session.Port),
                token: session.Token,
                origin: null);
            Assert.Equal(200, raw.Status);
            Assert.Equal(Packaging.HealthBody, raw.Body);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Unauthenticated_shutdown_does_not_stop_brain()
    {
        using var dir = new TempLog();
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var raw = RawRequest(session.Port, "GET", "/shutdown", host: Host(session.Port), token: null, origin: null);
            Assert.Equal(401, raw.Status);
            Assert.False(Process.GetProcessById(session.Pid).HasExited);
            Assert.Equal(Packaging.HealthBody, BrainHost.ReadHealth(session));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Handshake_keeps_brain_off_appdata()
    {
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var before = SnapshotAppDataExceptCeoLog(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            Assert.True(session.Started);
            Assert.Equal(before, SnapshotAppDataExceptCeoLog(dir.Path));
            Assert.False(Directory.Exists(Path.Combine(dir.Path, "ChaoticCEO", "Brain")));
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    [Fact]
    public void Link_boot_token_handshake_health()
    {
        // Chain: Link boot → token → Brain handshake → /health
        using var dir = new TempLog();
        var loaded = LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        string health;
        try
        {
            health = BrainHost.ReadHealth(session);
        }
        finally
        {
            var stopped = BrainHost.Stop(session);
            Assert.True(stopped.Exited);
            Assert.True(stopped.ElapsedMs <= Packaging.UnloadBudgetMs);
        }

        var log = LoadLog.ReadAllText(LoadLog.CeoLogPath(dir.Path));
        var tokenAt = log.IndexOf("brain.token ", StringComparison.Ordinal);
        var handshakeAt = log.IndexOf("brain.handshake ", StringComparison.Ordinal);
        var healthAt = log.IndexOf("brain.health ", StringComparison.Ordinal);

        Assert.StartsWith(loaded, log);
        Assert.True(session.Started);
        Assert.Equal(64, session.Token.Length);
        Assert.True(session.Handshake);
        Assert.Equal(BrainProtocol.Version, session.Protocol);
        Assert.Contains("brain.started ", log);
        Assert.True(tokenAt >= 0);
        Assert.True(handshakeAt > tokenAt);
        Assert.Contains(" protocol=" + BrainProtocol.Version, log);
        Assert.True(healthAt > handshakeAt);
        Assert.Equal(Packaging.HealthBody, health);
        Assert.DoesNotContain(session.Token, log);
        Assert.DoesNotContain("8322", log);
    }

    [Fact]
    public void Chain_unauthenticated_health_loses_to_the_handshake()
    {
        // Chain: Link boot → token → Brain handshake → /health
        using var dir = new TempLog();
        LoadLog.StartSession(dir.Path);
        var session = BrainHost.Start(Packaging.BrainPath(ModsLocalRoot()), dir.Path);
        try
        {
            var denied = RawRequest(session.Port, "GET", "/health", host: Host(session.Port), token: null, origin: null);
            var allowed = BrainHost.ReadHealth(session);

            Assert.True(session.Handshake);
            Assert.Equal(401, denied.Status);
            Assert.NotEqual(Packaging.HealthBody, denied.Body);
            Assert.Equal(Packaging.HealthBody, allowed);
        }
        finally
        {
            BrainHost.Stop(session);
        }
    }

    private static string Host(int port)
    {
        return Packaging.Loopback + ":" + port;
    }

    private static string ModsLocalRoot()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(
            local.Replace(@"\Local", @"\LocalLow"),
            "Hovgaard Games",
            "Big Ambitions",
            "ModsLocal");
    }

    private static string SnapshotAppDataExceptCeoLog(string localAppData)
    {
        var root = Path.Combine(localAppData, LoadLog.ModId);
        if (!Directory.Exists(root))
        {
            return "";
        }

        var rows = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("ceo.log", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => path + "=" + new FileInfo(path).Length);
        return string.Join("|", rows);
    }

    private static int FirstFreePort()
    {
        for (var port = Packaging.PortMin; port <= Packaging.PortMax; port++)
        {
            TcpListener? listener = null;
            try
            {
                listener = new TcpListener(System.Net.IPAddress.Loopback, port);
                listener.Start();
                return port;
            }
            catch (SocketException)
            {
            }
            finally
            {
                listener?.Stop();
            }
        }

        throw new InvalidOperationException("no loopback port");
    }

    private static Process StartBrain(int port, string token, int protocol)
    {
        var start = new ProcessStartInfo
        {
            FileName = Packaging.BrainPath(ModsLocalRoot()),
            Arguments = "--port " + port + " --token " + token + " --protocol " + protocol,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        return Process.Start(start) ?? throw new InvalidOperationException("Brain did not start");
    }

        private static void WaitPort(int port)
        {
            var until = DateTime.UtcNow.AddMilliseconds(Packaging.UnloadBudgetMs);
            while (DateTime.UtcNow < until)
            {
                try
                {
                    var raw = RawRequest(port, "GET", "/health", host: Host(port), token: null, origin: null);
                    if (raw.Status > 0)
                    {
                        return;
                    }
                }
                catch (Exception)
                {
                }

                Thread.Sleep(20);
            }
        }

        private static void StopBrain(Process brain, int port, string token)
    {
        try
        {
            RawRequest(port, "GET", "/shutdown", host: Host(port), token: token, origin: null);
        }
        catch (Exception)
        {
        }

        if (!brain.WaitForExit(Packaging.UnloadBudgetMs))
        {
            brain.Kill(entireProcessTree: true);
            brain.WaitForExit(Packaging.UnloadBudgetMs);
        }
    }

    private static RawResponse RawRequest(
        int port,
        string method,
        string path,
        string host,
        string? token,
        string? origin,
        string? body = null)
    {
        using var client = new TcpClient();
        client.Connect(Packaging.Loopback, port);
        using var stream = client.GetStream();
        stream.ReadTimeout = 1000;
        stream.WriteTimeout = 1000;
        var payload = body ?? "";
        var request = method + " " + path + " HTTP/1.1\r\nHost: " + host + "\r\nConnection: close\r\n";
        if (!string.IsNullOrEmpty(token))
        {
            request += "Authorization: Bearer " + token + "\r\n";
        }

        if (!string.IsNullOrEmpty(origin))
        {
            request += "Origin: " + origin + "\r\n";
        }

        if (payload.Length > 0)
        {
            request += "Content-Length: " + payload.Length + "\r\n";
        }

        request += "\r\n" + payload;
        var bytes = Encoding.ASCII.GetBytes(request);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd();
        var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var head = split < 0 ? text : text.Substring(0, split);
        var responseBody = split < 0 ? "" : text.Substring(split + 4);
        var status = 0;
        var first = head.Split('\n')[0].Trim();
        var parts = first.Split(' ');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[1], out status);
        }

        return new RawResponse(status, responseBody);
    }

    private sealed class RawResponse
    {
        public RawResponse(int status, string body)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; }
        public string Body { get; }
    }

    private sealed class TempLog : IDisposable
    {
        public TempLog()
        {
            Path = Directory.CreateTempSubdirectory("chaotic-ceo").FullName;
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
