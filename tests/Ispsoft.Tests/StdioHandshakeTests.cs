using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Launch the built server, send a real JSON-RPC
    /// initialize + ping over stdio, and verify two valid responses with a
    /// BOM-free stdout stream.
    /// </summary>
    public sealed class StdioHandshakeTests
    {
        [Fact]
        public void InitializeAndPingHandshakeOverStdio()
        {
            var exePath = LocateServerExecutable();
            Assert.True(File.Exists(exePath), "Server executable not found at " + exePath);

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (var process = new Process { StartInfo = startInfo })
            {
                var stderr = new StringBuilder();
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (stderr)
                        {
                            stderr.AppendLine(e.Data);
                        }
                    }
                };

                Assert.True(process.Start(), "Failed to start the server process.");
                process.BeginErrorReadLine();

                var initialize = new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 1,
                    ["method"] = "initialize",
                    ["params"] = new JObject
                    {
                        ["protocolVersion"] = "2025-06-18",
                        ["capabilities"] = new JObject(),
                        ["clientInfo"] = new JObject
                        {
                            ["name"] = "xunit-handshake",
                            ["version"] = "1.2.0"
                        }
                    }
                };

                var ping = new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 2,
                    ["method"] = "ping"
                };

                // StandardInputEncoding is not in the net48 reference assemblies,
                // so write UTF-8 bytes directly and close the pipe to signal EOF.
                using (var stdin = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)))
                {
                    stdin.NewLine = "\n";
                    stdin.WriteLine(initialize.ToString(Formatting.None));
                    stdin.WriteLine(ping.ToString(Formatting.None));
                    stdin.Flush();
                }

                byte[] stdoutBytes = ReadToEnd(process.StandardOutput.BaseStream);

                Assert.True(process.WaitForExit(30000), "Server did not exit after stdin closed.");
                Assert.Equal(0, process.ExitCode);

                Assert.True(stdoutBytes.Length > 0, "No stdout received. stderr: " + stderr);
                Assert.Equal((byte)'{', stdoutBytes[0]);

                string text = new UTF8Encoding(false).GetString(stdoutBytes);
                string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal(2, lines.Length);

                var firstResponse = JObject.Parse(lines[0]);
                var firstResult = firstResponse["result"] as JObject;

                Assert.Equal("2.0", (string)firstResponse["jsonrpc"]);
                Assert.Equal(1, (int)firstResponse["id"]);
                Assert.NotNull(firstResult);
                Assert.Equal("2025-06-18", (string)firstResult["protocolVersion"]);
                Assert.NotNull(firstResult["capabilities"]);
                Assert.Equal("ispsoft-mcp", (string)firstResult["serverInfo"]["name"]);
                Assert.Equal("1.2.0", (string)firstResult["serverInfo"]["version"]);
                Assert.False(string.IsNullOrEmpty((string)firstResult["instructions"]));

                var secondResponse = JObject.Parse(lines[1]);

                Assert.Equal("2.0", (string)secondResponse["jsonrpc"]);
                Assert.Equal(2, (int)secondResponse["id"]);
                Assert.IsType<JObject>(secondResponse["result"]);
                Assert.Null(secondResponse["error"]);
            }
        }

        private static byte[] ReadToEnd(Stream stream)
        {
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }

        private static string LocateServerExecutable()
        {
            var candidate = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ispsoft.Mcp.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            // Fallback for environments where the referenced exe is not copied
            // into the test output: probe the Mcp build folder relative to the
            // test output directory.
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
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
    }
}
