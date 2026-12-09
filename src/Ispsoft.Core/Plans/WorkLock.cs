using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Ispsoft.Core.Config;

namespace Ispsoft.Core.Plans
{
    public sealed class WorkLockException : Exception
    {
        public WorkLockException(string message) : base(message)
        {
            Code = "work-locked";
        }

        public string Code { get; }
    }

    /// <summary>
    /// Cross-process lock at &lt;work&gt;/.mcp-work.lock.
    /// A lock file older than five minutes is treated as stale.
    /// </summary>
    public static class WorkLock
    {
        private const long StaleMs = 5 * 60 * 1000;
        private const int RetryMs = 100;

        public static string LockFilePath(McpConfig config)
        {
            return Path.Combine(config.WorkRoot, ".mcp-work.lock");
        }

        public static T WithLock<T>(McpConfig config, Func<T> body)
        {
            var file = LockFilePath(config);
            Directory.CreateDirectory(config.WorkRoot);
            var deadline = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + config.LockTimeoutMs;

            while (true)
            {
                try
                {
                    using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var payload = "{\"pid\":" + Process.GetCurrentProcess().Id + ",\"time\":" +
                                      DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + "}\n";
                        var bytes = Encoding.UTF8.GetBytes(payload);
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                    break;
                }
                catch (IOException)
                {
                    if (IsStale(file))
                    {
                        TryDelete(file);
                        continue;
                    }
                    if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= deadline)
                    {
                        throw new WorkLockException(
                            "Another process holds the work-root lock (" + file +
                            "). Stop it or wait for it to finish.");
                    }
                    Thread.Sleep(RetryMs);
                }
            }

            try
            {
                return body();
            }
            finally
            {
                TryDelete(file);
            }
        }

        private static bool IsStale(string file)
        {
            try
            {
                var mtime = File.GetLastWriteTimeUtc(file);
                var age = DateTime.UtcNow - mtime;
                return age.TotalMilliseconds > StaleMs;
            }
            catch
            {
                return false;
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // best effort
            }
        }
    }
}
