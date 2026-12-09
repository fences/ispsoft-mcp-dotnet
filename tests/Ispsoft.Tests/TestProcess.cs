using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Ispsoft.Tests
{
    internal sealed class ProcessResult
    {
        public int ExitCode { get; set; }
        public byte[] StdoutBytes { get; set; }
        public string StdoutText { get; set; }
        public string Stderr { get; set; }
    }

    internal static class TestProcess
    {
        public static string ServerExe()
        {
            var candidate = Path.Combine(AppContext.BaseDirectory, "Ispsoft.Mcp.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                var bin = Path.Combine(directory.FullName, "src", "Ispsoft.Mcp", "bin");
                if (Directory.Exists(bin))
                {
                    foreach (var configuration in new[] { "Debug", "Release" })
                    {
                        var probe = Path.Combine(bin, configuration, "net48", "Ispsoft.Mcp.exe");
                        if (File.Exists(probe))
                        {
                            return probe;
                        }
                    }
                }
                directory = directory.Parent;
            }

            return candidate;
        }

        public static ProcessResult Run(
            string[] args,
            string[] stdinLines = null,
            IDictionary<string, string> environment = null)
        {
            var exe = ServerExe();
            var startInfo = new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = Path.GetDirectoryName(exe),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (args != null)
            {
                foreach (var argument in args)
                {
                    startInfo.Arguments += (startInfo.Arguments.Length == 0 ? string.Empty : " ") + argument;
                }
            }
            if (environment != null)
            {
                foreach (var pair in environment)
                {
                    startInfo.EnvironmentVariables[pair.Key] = pair.Value;
                }
            }

            using (var process = new Process { StartInfo = startInfo })
            {
                if (!process.Start())
                {
                    throw new InvalidOperationException("Failed to start " + exe);
                }

                // Drain both pipes concurrently so neither can fill and so the
                // asynchronous stderr callback race cannot drop a line.
                var stdoutTask = Task.Run(() => ReadAll(process.StandardOutput.BaseStream));
                var stderrTask = Task.Run(() => process.StandardError.ReadToEnd());

                if (stdinLines != null)
                {
                    using (var writer = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)))
                    {
                        writer.NewLine = "\n";
                        foreach (var line in stdinLines)
                        {
                            writer.WriteLine(line);
                        }
                        writer.Flush();
                    }
                }
                else
                {
                    process.StandardInput.Close();
                }

                var bytes = stdoutTask.GetAwaiter().GetResult();
                var stderr = stderrTask.GetAwaiter().GetResult();
                process.WaitForExit(60000);

                return new ProcessResult
                {
                    ExitCode = process.ExitCode,
                    StdoutBytes = bytes,
                    StdoutText = new UTF8Encoding(false).GetString(bytes),
                    Stderr = stderr
                };
            }
        }

        private static byte[] ReadAll(Stream stream)
        {
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }
}
