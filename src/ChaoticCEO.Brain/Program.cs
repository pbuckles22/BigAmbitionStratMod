using System;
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

            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            var stop = false;
            while (!stop)
            {
                using var client = listener.AcceptTcpClient();
                using var stream = client.GetStream();
                var path = ReadPath(stream);
                if (string.Equals(path, "/health", StringComparison.OrdinalIgnoreCase))
                {
                    Write(stream, 200, HealthBody);
                    continue;
                }

                if (string.Equals(path, "/shutdown", StringComparison.OrdinalIgnoreCase))
                {
                    Write(stream, 200, "bye");
                    stop = true;
                    break;
                }

                Write(stream, 404, "no");
            }

            listener.Stop();
            return 0;
        }

        private static int ReadPort(string[] args)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--port", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(args[i + 1], out var port))
                {
                    return port;
                }
            }

            return PortMin;
        }

        private static string ReadPath(NetworkStream stream)
        {
            var buffer = new byte[1024];
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                return "";
            }

            var text = Encoding.ASCII.GetString(buffer, 0, read);
            var first = text.Split('\n')[0].Trim();
            var parts = first.Split(' ');
            return parts.Length >= 2 ? parts[1] : "";
        }

        private static void Write(NetworkStream stream, int status, string body)
        {
            var payload = Encoding.UTF8.GetBytes(body);
            var reason = status == 200 ? "OK" : "Not Found";
            var header = "HTTP/1.1 " + status + " " + reason
                + "\r\nContent-Type: text/plain\r\nContent-Length: " + payload.Length
                + "\r\nConnection: close\r\n\r\n";
            var head = Encoding.ASCII.GetBytes(header);
            stream.Write(head, 0, head.Length);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }
    }
}
