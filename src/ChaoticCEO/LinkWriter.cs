using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace ChaoticCEO
{
    // 21.1.2. Doctrine 07: Link is the sole AppData writer. Steady-state flushes
    // drain on a background thread. day.rolled, crash.caught, and unload wait.
    public static class LinkWriter
    {
        public const int DrainBudgetMs = 1000;

        private static readonly ConcurrentQueue<Job> Queue = new ConcurrentQueue<Job>();
        private static readonly AutoResetEvent Pulse = new AutoResetEvent(false);
        private static readonly ManualResetEventSlim Idle = new ManualResetEventSlim(true);
        private static readonly ManualResetEventSlim Hold = new ManualResetEventSlim(true);
        private static readonly object StartGate = new object();
        private static readonly object WriteGate = new object();
        private static readonly Dictionary<string, StreamWriter> Writers =
            new Dictionary<string, StreamWriter>(StringComparer.OrdinalIgnoreCase);
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private static Thread? _thread;
        private static volatile bool _running;
        private static volatile bool _stop;
        private static int _pending;

        public static bool Running => _running;

        public static bool IsBackground => _thread != null && _thread.IsBackground;

        public static int LastWriteThreadId { get; private set; }

        public static void Start()
        {
            lock (StartGate)
            {
                if (_running)
                {
                    return;
                }

                _stop = false;
                Hold.Set();
                Idle.Set();
                _pending = 0;
                while (Queue.TryDequeue(out _))
                {
                }

                _thread = new Thread(Loop)
                {
                    IsBackground = true,
                    Name = "ChaoticCEO.LinkWriter",
                };
                _running = true;
                _thread.Start();
            }
        }

        public static bool Flush(int timeoutMs = DrainBudgetMs)
        {
            if (!_running)
            {
                return true;
            }

            Hold.Set();
            Pulse.Set();
            return Idle.Wait(timeoutMs < 0 ? DrainBudgetMs : timeoutMs);
        }

        public static void Stop()
        {
            Thread? thread;
            lock (StartGate)
            {
                if (!_running)
                {
                    CloseAll();
                    return;
                }

                Hold.Set();
                Flush(DrainBudgetMs);
                _stop = true;
                Pulse.Set();
                thread = _thread;
            }

            if (thread != null)
            {
                thread.Join(DrainBudgetMs);
            }

            lock (StartGate)
            {
                _running = false;
                _thread = null;
                CloseAll();
                Idle.Set();
            }
        }

        internal static void Pause()
        {
            Hold.Reset();
        }

        internal static void Resume()
        {
            Hold.Set();
            Pulse.Set();
        }

        public static void Append(string path, string text)
        {
            Submit(Job.ForAppend(path, text));
        }

        public static void WriteAllText(string path, string contents)
        {
            WriteAllText(path, contents, Utf8);
        }

        public static void WriteAllText(string path, string contents, Encoding encoding)
        {
            Submit(Job.ForReplace(path, contents ?? "", encoding ?? Utf8));
        }

        public static void WriteAllLines(string path, IEnumerable<string> lines)
        {
            var text = string.Join(Environment.NewLine, lines ?? Array.Empty<string>());
            if (text.Length > 0)
            {
                text += Environment.NewLine;
            }

            WriteAllText(path, text);
        }

        public static void Copy(string source, string destination, bool overwrite)
        {
            Submit(Job.ForCopy(source, destination, overwrite));
        }

        public static void Delete(string path)
        {
            Submit(Job.ForDelete(path));
        }

        public static void Move(string source, string destination)
        {
            Submit(Job.ForMove(source, destination));
        }

        public static void Close(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Submit(Job.ForClose(path));
            if (_running)
            {
                Flush();
            }
        }

        public static void CloseUnder(string? root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            Submit(Job.ForCloseUnder(root));
            if (_running)
            {
                Flush();
            }
        }

        public static void Ready()
        {
            if (_running)
            {
                Flush();
            }
        }

        private static void Submit(Job job)
        {
            if (!_running)
            {
                Run(job);
                return;
            }

            Idle.Reset();
            Interlocked.Increment(ref _pending);
            Queue.Enqueue(job);
            Pulse.Set();
        }

        private static void Loop()
        {
            while (true)
            {
                Hold.Wait();
                if (Queue.TryDequeue(out var job))
                {
                    try
                    {
                        Run(job);
                    }
                    catch (Exception)
                    {
                    }

                    if (Interlocked.Decrement(ref _pending) == 0)
                    {
                        Idle.Set();
                    }

                    continue;
                }

                if (_pending == 0)
                {
                    Idle.Set();
                }

                if (_stop && Queue.IsEmpty)
                {
                    break;
                }

                Pulse.WaitOne(50);
            }

            CloseAll();
        }

        private static void Run(Job job)
        {
            LastWriteThreadId = Environment.CurrentManagedThreadId;
            switch (job.Kind)
            {
                case JobKind.Append:
                    AppendUnlocked(job.Path, job.Text);
                    break;
                case JobKind.Replace:
                    CloseUnlocked(job.Path);
                    EnsureDirectory(job.Path);
                    File.WriteAllText(job.Path, job.Text, job.Encoding ?? Utf8);
                    break;
                case JobKind.Copy:
                    EnsureDirectory(job.Other);
                    File.Copy(job.Path, job.Other, job.Overwrite);
                    break;
                case JobKind.Delete:
                    CloseUnlocked(job.Path);
                    if (File.Exists(job.Path))
                    {
                        File.Delete(job.Path);
                    }

                    break;
                case JobKind.Move:
                    CloseUnlocked(job.Path);
                    EnsureDirectory(job.Other);
                    if (File.Exists(job.Other))
                    {
                        File.Delete(job.Other);
                    }

                    File.Move(job.Path, job.Other);
                    break;
                case JobKind.Close:
                    CloseUnlocked(job.Path);
                    break;
                case JobKind.CloseUnder:
                    CloseUnderUnlocked(job.Path);
                    break;
            }
        }

        private static void AppendUnlocked(string path, string text)
        {
            EnsureDirectory(path);
            lock (WriteGate)
            {
                var writer = Writer(path);
                writer.Write(text);
                writer.Flush();
            }
        }

        private static StreamWriter Writer(string path)
        {
            if (Writers.TryGetValue(path, out var held) && held != null)
            {
                return held;
            }

            var stream = new FileStream(
                path,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete);
            var writer = new StreamWriter(stream, Utf8)
            {
                AutoFlush = true,
            };
            Writers[path] = writer;
            return writer;
        }

        private static void CloseUnlocked(string path)
        {
            lock (WriteGate)
            {
                if (!Writers.TryGetValue(path, out var writer) || writer == null)
                {
                    return;
                }

                Writers.Remove(path);
                writer.Flush();
                writer.Dispose();
            }
        }

        private static void CloseUnderUnlocked(string root)
        {
            var prefix = Path.GetFullPath(root);
            List<string> stale;
            lock (WriteGate)
            {
                stale = new List<string>();
                foreach (var pair in Writers)
                {
                    var full = Path.GetFullPath(pair.Key);
                    if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        stale.Add(pair.Key);
                    }
                }
            }

            foreach (var path in stale)
            {
                CloseUnlocked(path);
            }
        }

        private static void CloseAll()
        {
            List<string> paths;
            lock (WriteGate)
            {
                paths = new List<string>(Writers.Keys);
            }

            foreach (var path in paths)
            {
                CloseUnlocked(path);
            }
        }

        private static void EnsureDirectory(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private enum JobKind
        {
            Append,
            Replace,
            Copy,
            Delete,
            Move,
            Close,
            CloseUnder,
        }

        private sealed class Job
        {
            public JobKind Kind;
            public string Path = "";
            public string Other = "";
            public string Text = "";
            public Encoding? Encoding;
            public bool Overwrite;

            public static Job ForAppend(string path, string text)
            {
                return new Job { Kind = JobKind.Append, Path = path, Text = text ?? "" };
            }

            public static Job ForReplace(string path, string text, Encoding encoding)
            {
                return new Job { Kind = JobKind.Replace, Path = path, Text = text, Encoding = encoding };
            }

            public static Job ForCopy(string source, string destination, bool overwrite)
            {
                return new Job { Kind = JobKind.Copy, Path = source, Other = destination, Overwrite = overwrite };
            }

            public static Job ForDelete(string path)
            {
                return new Job { Kind = JobKind.Delete, Path = path };
            }

            public static Job ForMove(string source, string destination)
            {
                return new Job { Kind = JobKind.Move, Path = source, Other = destination };
            }

            public static Job ForClose(string path)
            {
                return new Job { Kind = JobKind.Close, Path = path };
            }

            public static Job ForCloseUnder(string root)
            {
                return new Job { Kind = JobKind.CloseUnder, Path = root };
            }
        }
    }
}
