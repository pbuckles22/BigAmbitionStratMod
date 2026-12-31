using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ChaoticCEO
{
    public sealed class BrainSession
    {
        public bool Started { get; set; }
        public bool JobAssigned { get; set; }
        public int Port { get; set; }
        public int Pid { get; set; }
        public string Health { get; set; } = "";
        public string Token { get; set; } = "";
        public bool Handshake { get; set; }
        public int Protocol { get; set; }
        internal Process? Process { get; set; }
        internal IntPtr Job { get; set; }
        internal string LocalAppData { get; set; } = "";
    }

    public sealed class BrainStop
    {
        public bool Exited { get; set; }
        public long ElapsedMs { get; set; }
    }

    public static class BrainHost
    {
        private static BrainSession? Current;

        public static BrainSession Start(string brainExe, string localAppData)
        {
            StopCurrent();
            var session = new BrainSession { LocalAppData = localAppData ?? "" };
            if (string.IsNullOrEmpty(brainExe) || !File.Exists(brainExe))
            {
                Note(session, "brain.failed version=" + LoadLog.Version + " reason=missing");
                return session;
            }

            var port = FirstFreePort();
            if (!Packaging.PortAllowed(port))
            {
                Note(session, "brain.failed version=" + LoadLog.Version + " reason=port");
                return session;
            }

            session.Token = ChaoticCEO.Core.BrainProtocol.NewToken();
            session.Protocol = ChaoticCEO.Core.BrainProtocol.Version;
            var start = new ProcessStartInfo
            {
                FileName = brainExe,
                Arguments = "--port " + port
                    + " --token " + session.Token
                    + " --protocol " + session.Protocol,
                WorkingDirectory = Path.GetDirectoryName(brainExe) ?? "",
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            var process = Process.Start(start);
            if (process == null)
            {
                Note(session, "brain.failed version=" + LoadLog.Version + " reason=spawn");
                return session;
            }

            session.Process = process;
            session.Pid = process.Id;
            session.Port = port;
            session.Job = CreateKillJob();
            session.JobAssigned = session.Job != IntPtr.Zero
                && AssignProcessToJobObject(session.Job, process.Handle);
            Current = session;
            Note(
                session,
                "brain.started version=" + LoadLog.Version
                    + " port=" + port
                    + " pid=" + session.Pid
                    + " job=" + (session.JobAssigned ? "true" : "false"));
            Note(
                session,
                "brain.token version=" + LoadLog.Version
                    + " bytes=" + ChaoticCEO.Core.BrainProtocol.TokenBytes);
            session.Handshake = WaitHandshake(session, Packaging.UnloadBudgetMs);
            if (!session.Handshake)
            {
                Note(session, "brain.failed version=" + LoadLog.Version + " reason=handshake");
                return session;
            }

            Note(
                session,
                "brain.handshake version=" + LoadLog.Version
                    + " protocol=" + session.Protocol);
            session.Health = WaitHealth(session, Packaging.UnloadBudgetMs);
            session.Started = session.Health == Packaging.HealthBody;
            if (session.Started)
            {
                Note(
                    session,
                    "brain.health version=" + LoadLog.Version
                        + " port=" + port
                        + " body=" + session.Health);
            }
            else
            {
                Note(session, "brain.failed version=" + LoadLog.Version + " reason=health");
            }

            return session;
        }

        public static string ReadHealth(BrainSession session)
        {
            if (session == null || !Packaging.PortAllowed(session.Port))
            {
                return "";
            }

            return Send("GET", "http://" + Packaging.Loopback + ":" + session.Port + "/health", session.Token, "");
        }

        public static bool PushSnapshot(string snapshot)
        {
            var session = Current;
            if (session == null || !session.Started || !Packaging.PortAllowed(session.Port))
            {
                return false;
            }

            var reply = Send(
                "POST",
                "http://" + Packaging.Loopback + ":" + session.Port + ChaoticCEO.Core.BrainProtocol.SnapshotPath,
                session.Token,
                snapshot ?? "",
                1000);
            return reply == ChaoticCEO.Core.BrainProtocol.SnapshotBody;
        }

        public static string ReadAnalytics()
        {
            var session = Current;
            if (session == null || !session.Started || !Packaging.PortAllowed(session.Port))
            {
                return "";
            }

            return Send(
                "GET",
                "http://" + Packaging.Loopback + ":" + session.Port + ChaoticCEO.Core.BrainProtocol.AnalyticsPath,
                session.Token,
                "",
                1000);
        }

        public static string ReadDecide()
        {
            var session = Current;
            if (session == null || !session.Started || !Packaging.PortAllowed(session.Port))
            {
                return "";
            }

            return Send(
                "GET",
                "http://" + Packaging.Loopback + ":" + session.Port + ChaoticCEO.Core.BrainProtocol.DecidePath,
                session.Token,
                "",
                1000);
        }

        public static string ReadIntent()
        {
            var session = Current;
            if (session == null || !session.Started || !Packaging.PortAllowed(session.Port))
            {
                return "";
            }

            return Send(
                "GET",
                "http://" + Packaging.Loopback + ":" + session.Port + ChaoticCEO.Core.BrainProtocol.IntentPath,
                session.Token,
                "",
                1000);
        }

        public static BrainStop Stop(BrainSession? session)
        {
            var watch = Stopwatch.StartNew();
            var result = new BrainStop();
            if (session == null)
            {
                result.Exited = true;
                return result;
            }

            try
            {
                if (session.Process != null && !session.Process.HasExited && Packaging.PortAllowed(session.Port))
                {
                    Send(
                        "GET",
                        "http://" + Packaging.Loopback + ":" + session.Port + "/shutdown",
                        session.Token,
                        "");
                }
            }
            catch (Exception)
            {
            }

            var remain = Packaging.UnloadBudgetMs - (int)watch.ElapsedMilliseconds;
            if (remain < 0)
            {
                remain = 0;
            }

            if (session.Process != null && !session.Process.HasExited)
            {
                session.Process.WaitForExit(remain);
            }

            if (session.Process != null && !session.Process.HasExited)
            {
                CloseJob(session);
                remain = Packaging.UnloadBudgetMs - (int)watch.ElapsedMilliseconds;
                if (remain < 0)
                {
                    remain = 0;
                }

                session.Process.WaitForExit(remain);
            }

            result.Exited = session.Process == null || session.Process.HasExited;
            watch.Stop();
            result.ElapsedMs = watch.ElapsedMilliseconds;
            Note(
                session,
                "brain.stopped version=" + LoadLog.Version
                    + " ms=" + result.ElapsedMs
                    + " exited=" + (result.Exited ? "true" : "false"));
            CloseJobHandle(session);
            if (Current == session)
            {
                Current = null;
            }

            return result;
        }

        public static void CloseJob(BrainSession session)
        {
            CloseJobHandle(session);
        }

        public static void StopCurrent()
        {
            if (Current != null)
            {
                Stop(Current);
            }
        }

        private static int FirstFreePort()
        {
            for (var port = Packaging.PortMin; port <= Packaging.PortMax; port++)
            {
                TcpListener? listener = null;
                try
                {
                    listener = new TcpListener(IPAddress.Loopback, port);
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

            return -1;
        }

        private static bool WaitHandshake(BrainSession session, int budgetMs)
        {
            var until = DateTime.UtcNow.AddMilliseconds(budgetMs);
            var body = "protocol=" + session.Protocol;
            while (DateTime.UtcNow < until)
            {
                var reply = Send(
                    "POST",
                    "http://" + Packaging.Loopback + ":" + session.Port + ChaoticCEO.Core.BrainProtocol.HandshakePath,
                    session.Token,
                    body);
                if (reply == ChaoticCEO.Core.BrainProtocol.HandshakeBody)
                {
                    return true;
                }

                Thread.Sleep(20);
            }

            return false;
        }

        private static string WaitHealth(BrainSession session, int budgetMs)
        {
            var until = DateTime.UtcNow.AddMilliseconds(budgetMs);
            while (DateTime.UtcNow < until)
            {
                var body = ReadHealth(session);
                if (body == Packaging.HealthBody)
                {
                    return body;
                }

                Thread.Sleep(20);
            }

            return "";
        }

        private static string Send(string method, string url, string token, string body)
        {
            return Send(method, url, token, body, 500);
        }

        private static string Send(string method, string url, string token, string body, int timeoutMs)
        {
            try
            {
                var uri = new Uri(url);
                using var client = new TcpClient();
                var connect = client.ConnectAsync(uri.Host, uri.Port);
                if (!connect.Wait(timeoutMs) || !client.Connected)
                {
                    return "";
                }

                using var stream = client.GetStream();
                stream.ReadTimeout = timeoutMs;
                stream.WriteTimeout = timeoutMs;
                var payload = body ?? "";
                var payloadBytes = Encoding.UTF8.GetBytes(payload);
                var request = method + " " + uri.AbsolutePath + " HTTP/1.1\r\nHost: "
                    + uri.Host + ":" + uri.Port + "\r\nConnection: close\r\n";
                if (!string.IsNullOrEmpty(token))
                {
                    request += "Authorization: Bearer " + token + "\r\n";
                }

                if (payloadBytes.Length > 0)
                {
                    request += "Content-Length: " + payloadBytes.Length + "\r\n";
                }

                request += "\r\n";
                var head = Encoding.ASCII.GetBytes(request);
                stream.Write(head, 0, head.Length);
                if (payloadBytes.Length > 0)
                {
                    stream.Write(payloadBytes, 0, payloadBytes.Length);
                }
                stream.Flush();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var text = reader.ReadToEnd();
                var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                return split < 0 ? "" : text.Substring(split + 4);
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static void Note(BrainSession session, string line)
        {
            if (string.IsNullOrEmpty(session.LocalAppData))
            {
                return;
            }

            LoadLog.Append(LoadLog.CeoLogPath(session.LocalAppData), line);
        }

        private static IntPtr CreateKillJob()
        {
            var job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            var length = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            var pointer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, pointer, false);
                if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, pointer, (uint)length))
                {
                    CloseHandle(job);
                    return IntPtr.Zero;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }

            return job;
        }

        private static void CloseJobHandle(BrainSession session)
        {
            if (session.Job != IntPtr.Zero)
            {
                CloseHandle(session.Job);
                session.Job = IntPtr.Zero;
            }
        }

        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000;
        private const int JobObjectExtendedLimitInformation = 9;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(
            IntPtr hJob,
            int jobObjectInfoClass,
            IntPtr lpJobObjectInfo,
            uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
