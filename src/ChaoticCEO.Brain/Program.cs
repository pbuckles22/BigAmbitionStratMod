using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ChaoticCEO.Core;

namespace ChaoticCEO.Brain
{
    public static class Program
    {
        public const string HealthBody = "brain-ok";
        public const string Loopback = "127.0.0.1";
        public const int PortMin = 8340;
        public const int PortMax = 8349;

        public static int Main(string[] args)
        {
            var port = ReadPort(args);
            if (port < PortMin || port > PortMax)
            {
                return 2;
            }

            if (!string.Equals(CoreStamp.Token, "core-ok", StringComparison.Ordinal))
            {
                return 3;
            }

            var token = ReadArg(args, "--token");
            var protocol = ReadProtocol(args);
            if (string.IsNullOrEmpty(token) || !BrainProtocol.Matches(BrainProtocol.Version, protocol))
            {
                return 4;
            }

            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            var ready = false;
            var stop = false;
            var analytics = "";
            var snapshot = "";
            while (!stop)
            {
                using var client = listener.AcceptTcpClient();
                using var stream = client.GetStream();
                stream.ReadTimeout = 1000;
                stream.WriteTimeout = 1000;
                try
                {
                    var request = ReadRequest(stream);
                    if (!BrainProtocol.HostAllowed(request.Host, port) || !BrainProtocol.OriginAllowed(request.Origin))
                    {
                        Write(stream, 403, "denied");
                        continue;
                    }

                    if (!BrainProtocol.TokenEquals(token, request.Bearer))
                    {
                        Write(stream, 401, "denied");
                        continue;
                    }

                    if (string.Equals(request.Path, BrainProtocol.HandshakePath, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
                    {
                        var offered = ReadProtocolBody(request.Body);
                        if (!BrainProtocol.Matches(protocol, offered))
                        {
                            Write(stream, 409, "protocol");
                            continue;
                        }

                        ready = true;
                        Write(stream, 200, BrainProtocol.HandshakeBody);
                        continue;
                    }

                    if (string.Equals(request.Path, "/health", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ready)
                        {
                            Write(stream, 401, "denied");
                            continue;
                        }

                        Write(stream, 200, HealthBody);
                        continue;
                    }

                    if (string.Equals(request.Path, BrainProtocol.SnapshotPath, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ready)
                        {
                            Write(stream, 401, "denied");
                            continue;
                        }

                        if (!ChaoticCEO.EmpireSnapshot.IsReadOnly(request.Body))
                        {
                            Write(stream, 400, "snapshot");
                            continue;
                        }

                        snapshot = request.Body;
                        analytics = ChaoticCEO.BrainAnalytics.Compute(request.Body);
                        Write(stream, 200, BrainProtocol.SnapshotBody);
                        continue;
                    }

                    if (string.Equals(request.Path, BrainProtocol.AnalyticsPath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ready)
                        {
                            Write(stream, 401, "denied");
                            continue;
                        }

                        if (string.IsNullOrEmpty(analytics))
                        {
                            Write(stream, 409, "snapshot");
                            continue;
                        }

                        Write(stream, 200, analytics);
                        continue;
                    }

                    if (string.Equals(request.Path, BrainProtocol.DecidePath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ready)
                        {
                            Write(stream, 401, "denied");
                            continue;
                        }

                        if (string.IsNullOrEmpty(snapshot))
                        {
                            Write(stream, 409, "snapshot");
                            continue;
                        }

                        var pick = ChaoticCEO.ShadowPlanner.Decide(snapshot);
                        Write(stream, 200, ChaoticCEO.ShadowPlanner.Line(ReadDay(snapshot), pick));
                        continue;
                    }

                    if (string.Equals(request.Path, BrainProtocol.IntentPath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ready)
                        {
                            Write(stream, 401, "denied");
                            continue;
                        }

                        if (string.IsNullOrEmpty(snapshot))
                        {
                            Write(stream, 409, "snapshot");
                            continue;
                        }

                        var intent = ChaoticCEO.PlannerIntent.Decide(ChaoticCEO.PlannerFacts.FromSnapshot(snapshot));
                        Write(stream, 200, ChaoticCEO.PlannerIntent.Line(ReadDay(snapshot), intent.Step, intent.ClearPending));
                        continue;
                    }

                    if (string.Equals(request.Path, "/shutdown", StringComparison.OrdinalIgnoreCase))
                    {
                        Write(stream, 200, "bye");
                        stop = true;
                        break;
                    }

                    Write(stream, 404, "no");
                }
                catch (Exception)
                {
                }
            }

            listener.Stop();
            return 0;
        }

        private static int ReadPort(string[] args)
        {
            var text = ReadArg(args, "--port");
            if (int.TryParse(text, out var port))
            {
                return port;
            }

            return PortMin;
        }

        private static int ReadProtocol(string[] args)
        {
            var text = ReadArg(args, "--protocol");
            if (int.TryParse(text, out var protocol))
            {
                return protocol;
            }

            return 0;
        }

        private static string ReadArg(string[] args, string name)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return "";
        }

        private static int ReadDay(string snapshot)
        {
            const string token = " day=";
            var at = snapshot.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return 0;
            }

            var start = at + token.Length;
            var end = snapshot.IndexOf('\n', start);
            var text = end < 0 ? snapshot.Substring(start) : snapshot.Substring(start, end - start);
            int.TryParse(text.Trim(), out var day);
            return day;
        }

        private static int ReadProtocolBody(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return 0;
            }

            const string prefix = "protocol=";
            var text = body.Trim();
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(text.Substring(prefix.Length), out var protocol))
            {
                return protocol;
            }

            return 0;
        }

        private static Request ReadRequest(NetworkStream stream)
        {
            var buffer = new MemoryStream();
            var chunk = new byte[1024];
            var headerEnd = -1;
            while (headerEnd < 0 && buffer.Length < 16384)
            {
                var read = stream.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    break;
                }

                buffer.Write(chunk, 0, read);
                headerEnd = IndexOfHeaderEnd(buffer.GetBuffer(), (int)buffer.Length);
            }

            var bytes = buffer.ToArray();
            if (headerEnd < 0)
            {
                return new Request();
            }

            var headerText = Encoding.ASCII.GetString(bytes, 0, headerEnd);
            var lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var request = new Request();
            if (lines.Length > 0)
            {
                var parts = lines[0].Split(' ');
                if (parts.Length >= 2)
                {
                    request.Method = parts[0];
                    request.Path = parts[1];
                }
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 1; i < lines.Length; i++)
            {
                var split = lines[i].IndexOf(':');
                if (split <= 0)
                {
                    continue;
                }

                headers[lines[i].Substring(0, split).Trim()] = lines[i].Substring(split + 1).Trim();
            }

            headers.TryGetValue("Host", out var host);
            headers.TryGetValue("Origin", out var origin);
            headers.TryGetValue("Authorization", out var authorization);
            headers.TryGetValue("Content-Length", out var lengthText);
            request.Host = host ?? "";
            request.Origin = origin ?? "";
            request.Bearer = ReadBearer(authorization);

            var have = bytes.Length - (headerEnd + 4);
            var need = 0;
            int.TryParse(lengthText, out need);
            var body = new MemoryStream();
            if (have > 0)
            {
                body.Write(bytes, headerEnd + 4, have);
            }

            while (body.Length < need)
            {
                var read = stream.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    break;
                }

                body.Write(chunk, 0, read);
            }

            request.Body = Encoding.UTF8.GetString(body.ToArray(), 0, (int)Math.Min(body.Length, need > 0 ? need : body.Length));
            return request;
        }

        private static string ReadBearer(string? authorization)
        {
            if (string.IsNullOrEmpty(authorization))
            {
                return "";
            }

            const string prefix = "Bearer ";
            if (authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return authorization.Substring(prefix.Length).Trim();
            }

            return "";
        }

        private static int IndexOfHeaderEnd(byte[] bytes, int length)
        {
            for (var i = 0; i + 3 < length; i++)
            {
                if (bytes[i] == 13 && bytes[i + 1] == 10 && bytes[i + 2] == 13 && bytes[i + 3] == 10)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void Write(NetworkStream stream, int status, string body)
        {
            var payload = Encoding.UTF8.GetBytes(body);
            var reason = status == 200 ? "OK"
                : status == 401 ? "Unauthorized"
                : status == 403 ? "Forbidden"
                : status == 400 ? "Bad Request"
                : status == 409 ? "Conflict"
                : "Not Found";
            var header = "HTTP/1.1 " + status + " " + reason
                + "\r\nContent-Type: text/plain\r\nContent-Length: " + payload.Length
                + "\r\nConnection: close\r\n\r\n";
            var head = Encoding.ASCII.GetBytes(header);
            stream.Write(head, 0, head.Length);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        private sealed class Request
        {
            public string Method { get; set; } = "";
            public string Path { get; set; } = "";
            public string Host { get; set; } = "";
            public string Origin { get; set; } = "";
            public string Bearer { get; set; } = "";
            public string Body { get; set; } = "";
        }
    }
}
