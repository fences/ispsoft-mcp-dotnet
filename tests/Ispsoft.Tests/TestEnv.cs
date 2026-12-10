using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Ispsoft.Core.Config;

namespace Ispsoft.Tests
{
    internal static class TestEnv
    {
        public static string ToolkitRoot()
        {
            var candidates = new List<string>
            {
                Path.Combine(AppContext.BaseDirectory, "content", "toolkit")
            };

            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                candidates.Add(Path.Combine(directory.FullName, "content", "toolkit"));
                candidates.Add(Path.Combine(directory.FullName, "src", "Ispsoft.Mcp", "bin", "Debug", "net48",
                    "content", "toolkit"));
                candidates.Add(Path.Combine(directory.FullName, "src", "Ispsoft.Mcp", "bin", "Release", "net48",
                    "content", "toolkit"));
                directory = directory.Parent;
            }

            foreach (var candidate in candidates)
            {
                if (File.Exists(Path.Combine(candidate, "catalog", "ispsoft-3.22.json")))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            throw new InvalidOperationException("Toolkit snapshot not found for tests.");
        }

        public static string NewTempDir()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ispsoft-mcp-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string DefinitionsDir()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                var candidate = Path.Combine(directory.FullName, "tests", "Ispsoft.Tests", "Fixtures", "definitions");
                if (Directory.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
                directory = directory.Parent;
            }
            throw new InvalidOperationException("Definition fixture folder not found for tests.");
        }

        public static McpConfig CreateConfig(
            string toolkitRoot = null,
            string workRoot = null,
            string outputDir = null,
            string targetCpu = "auto")
        {
            var temp = NewTempDir();
            var work = workRoot ?? Path.Combine(temp, "work");
            var output = outputDir ?? Path.Combine(temp, "output");
            var toolkit = toolkitRoot ?? ToolkitRoot();

            return new McpConfig
            {
                PackageRoot = AppContext.BaseDirectory,
                ConfigFile = null,
                ToolkitRoot = toolkit,
                WorkRoot = work,
                OutputDir = output,
                StagingRoot = Path.Combine(work, "mcp-staging"),
                PlansRoot = Path.Combine(work, "mcp-plans"),
                ApprovalsRoot = Path.Combine(work, "mcp-approvals"),
                DecodedDir = Path.Combine(temp, "decoded"),
                CalibrationRoot = null,
                Mode = McpMode.Readonly,
                ApprovalMode = ApprovalMode.Client,
                TargetCpu = targetCpu,
                TargetFirmware = "",
                DefaultTemplate = "calibration/SampleFbGuide.FBU",
                DefaultProgramTemplate = "calibration/SampleProgram.MPU",
                RequestTimeoutMs = 240000,
                MaxAttachmentKB = 2000,
                MaxDefinitionBytes = 524288,
                MaxIspUncompressedBytes = Ispsoft.Core.Ispsoft.IspProjectDecoder.DefaultMaxUncompressedBytes,
                PlanTtlMs = 1800000,
                ApprovalTtlMs = 1800000,
                LockTimeoutMs = 15000,
                AllowOutsideReads = false,
                ServerName = "ispsoft-mcp",
                ServerVersion = "1.2.1",
                WorkspaceRoots = new List<string> { work, output, temp }
            };
        }
    }

    /// <summary>Clears and restores all ISPSOFT_* environment variables around a test.</summary>
    internal sealed class EnvScope : IDisposable
    {
        private readonly Dictionary<string, string> _saved =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public EnvScope(IDictionary<string, string> set = null)
        {
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                var key = (string)entry.Key;
                if (!key.StartsWith("ISPSOFT_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                _saved[key] = (string)entry.Value;
                Environment.SetEnvironmentVariable(key, null);
            }

            if (set != null)
            {
                foreach (var pair in set)
                {
                    Environment.SetEnvironmentVariable(pair.Key, pair.Value);
                }
            }
        }

        public void Dispose()
        {
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                var key = (string)entry.Key;
                if (key.StartsWith("ISPSOFT_", StringComparison.OrdinalIgnoreCase))
                {
                    Environment.SetEnvironmentVariable(key, null);
                }
            }
            foreach (var pair in _saved)
            {
                Environment.SetEnvironmentVariable(pair.Key, pair.Value);
            }
        }
    }
}
