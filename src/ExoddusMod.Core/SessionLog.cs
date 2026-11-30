using System;
using System.IO;
using System.Text;

namespace ExoddusMod.Core
{
    /// <summary>One log file per game session. Flushes every line and never overwrites an earlier file.</summary>
    public sealed class SessionLog : IDisposable
    {
        private readonly StreamWriter _writer;
        private readonly object _sync = new object();

        public string Path { get; }

        private SessionLog(string path, StreamWriter writer)
        {
            Path = path;
            _writer = writer;
        }

        public static SessionLog Create(string directory, DateTime now)
        {
            Directory.CreateDirectory(directory);
            var stem = $"session-{now:yyyyMMdd-HHmmss}";
            for (var n = 1; ; n++)
            {
                var path = System.IO.Path.Combine(directory, n == 1 ? $"{stem}.log" : $"{stem}-{n}.log");
                if (File.Exists(path)) continue;
                var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Write);
                return new SessionLog(path, new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
            }
        }

        public void WriteLine(string line)
        {
            lock (_sync) _writer.WriteLine(line);
        }

        public void Dispose()
        {
            lock (_sync) _writer.Dispose();
        }
    }
}
