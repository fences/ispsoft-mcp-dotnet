using System;
using System.Collections.Generic;
using System.IO;
using Ispsoft.Core.Config;
using Xunit;

namespace Ispsoft.Tests
{
    [CollectionDefinition("EnvSerial", DisableParallelization = true)]
    public sealed class EnvSerialCollection
    {
    }

    [Collection("EnvSerial")]
    public sealed class ConfigPathTests
    {
        [Fact]
        public void DefaultsMatchDocs()
        {
            var package = TestEnv.NewTempDir();
            var data = Path.Combine(package, "data");

            using (new EnvScope(new Dictionary<string, string> { ["ISPSOFT_DATA_ROOT"] = data }))
            {
                var config = ConfigLoader.Load(Array.Empty<string>(), package, "1.2.1");

                Assert.Null(config.ConfigFile);
                Assert.Equal(Path.GetFullPath(Path.Combine(package, "content", "toolkit")), config.ToolkitRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(data, "work")), config.WorkRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(data, "output")), config.OutputDir);
                Assert.Equal(Path.GetFullPath(Path.Combine(data, "decoded")), config.DecodedDir);
                Assert.Equal(Path.GetFullPath(Path.Combine(config.WorkRoot, "mcp-staging")), config.StagingRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(config.WorkRoot, "mcp-plans")), config.PlansRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(config.WorkRoot, "mcp-approvals")), config.ApprovalsRoot);

                Assert.Equal(McpMode.Readonly, config.Mode);
                Assert.Equal(ApprovalMode.Client, config.ApprovalMode);
                Assert.Equal("auto", config.TargetCpu);
                Assert.Equal("", config.TargetFirmware);
                Assert.Equal(240000, config.RequestTimeoutMs);
                Assert.Equal(2000, config.MaxAttachmentKB);
                Assert.Equal(524288, config.MaxDefinitionBytes);
                Assert.Equal(1800000, config.PlanTtlMs);
                Assert.Equal(1800000, config.ApprovalTtlMs);
                Assert.Equal(15000, config.LockTimeoutMs);
                Assert.False(config.AllowOutsideReads);
                Assert.Equal("ispsoft-mcp", config.ServerName);
                Assert.Equal("1.2.1", config.ServerVersion);

                Assert.Contains(config.WorkRoot, config.WorkspaceRoots);
                Assert.Contains(config.OutputDir, config.WorkspaceRoots);
                Assert.Contains(Path.GetDirectoryName(config.ToolkitRoot), config.WorkspaceRoots);
                Assert.Contains(config.PackageRoot, config.WorkspaceRoots);
            }
        }

        [Fact]
        public void EnvironmentOverridesWinAndResolveAgainstPackage()
        {
            var package = TestEnv.NewTempDir();
            var overrides = new Dictionary<string, string>
            {
                ["ISPSOFT_MODE"] = "write",
                ["ISPSOFT_APPROVAL_MODE"] = "token",
                ["ISPSOFT_TARGET_CPU"] = "DVP-SS2",
                ["ISPSOFT_TARGET_FIRMWARE"] = "1.2",
                ["ISPSOFT_TOOLKIT_ROOT"] = "tk",
                ["ISPSOFT_WORK_ROOT"] = "wr",
                ["ISPSOFT_OUTPUT_DIR"] = "out",
                ["ISPSOFT_ALLOW_OUTSIDE_READS"] = "1",
                ["ISPSOFT_REQUEST_TIMEOUT_MS"] = "1000",
                ["ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES"] = "4096",
                ["ISPSOFT_MCP_NAME"] = "custom-name",
                ["ISPSOFT_MCP_VERSION"] = "9.9.9"
            };

            using (new EnvScope(overrides))
            {
                var config = ConfigLoader.Load(Array.Empty<string>(), package, "1.2.1");

                Assert.Equal(Path.GetFullPath(Path.Combine(package, "tk")), config.ToolkitRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(package, "wr")), config.WorkRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(package, "out")), config.OutputDir);
                Assert.Equal(McpMode.Write, config.Mode);
                Assert.Equal(ApprovalMode.Token, config.ApprovalMode);
                Assert.Equal("DVP-SS2", config.TargetCpu);
                Assert.Equal("1.2", config.TargetFirmware);
                Assert.True(config.AllowOutsideReads);
                Assert.Equal(1000, config.RequestTimeoutMs);
                Assert.Equal(4096, config.MaxIspUncompressedBytes);
                Assert.Equal("custom-name", config.ServerName);
                Assert.Equal("9.9.9", config.ServerVersion);
            }
        }

        [Fact]
        public void RelativeConfigFilePathsResolveAgainstTheFileFolder()
        {
            var configDir = TestEnv.NewTempDir();
            var configPath = Path.Combine(configDir, "config.json");
            File.WriteAllText(configPath,
                "{ \"version\": 1, \"toolkitRoot\": \"tk-cfg\", \"workRoot\": \"work-cfg\", " +
                "\"outputDir\": \"out-cfg\", \"mode\": \"write\", \"targetCpu\": \"DVP-SX2\", " +
                "\"requestTimeoutMs\": 1234, \"maxIspUncompressedBytes\": 8192 }");

            using (new EnvScope())
            {
                var config = ConfigLoader.Load(
                    new[] { "--config", configPath },
                    TestEnv.NewTempDir(),
                    "1.2.1");

                Assert.Equal(Path.GetFullPath(configPath), config.ConfigFile);
                Assert.Equal(Path.GetFullPath(Path.Combine(configDir, "tk-cfg")), config.ToolkitRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(configDir, "work-cfg")), config.WorkRoot);
                Assert.Equal(Path.GetFullPath(Path.Combine(configDir, "out-cfg")), config.OutputDir);
                Assert.Equal(McpMode.Write, config.Mode);
                Assert.Equal("DVP-SX2", config.TargetCpu);
                Assert.Equal(1234, config.RequestTimeoutMs);
                Assert.Equal(8192, config.MaxIspUncompressedBytes);
            }
        }

        [Fact]
        public void ConfigEqualsFormIsAccepted()
        {
            var configDir = TestEnv.NewTempDir();
            var configPath = Path.Combine(configDir, "config.json");
            File.WriteAllText(configPath, "{ \"version\": 1 }");

            using (new EnvScope())
            {
                var config = ConfigLoader.Load(
                    new[] { "--config=" + configPath },
                    TestEnv.NewTempDir(),
                    "1.2.1");
                Assert.Equal(Path.GetFullPath(configPath), config.ConfigFile);
            }
        }

        [Fact]
        public void InvalidJsonConfigThrows()
        {
            var configPath = Path.Combine(TestEnv.NewTempDir(), "config.json");
            File.WriteAllText(configPath, "{ not json");

            using (new EnvScope())
            {
                var error = Assert.Throws<InvalidOperationException>(() =>
                    ConfigLoader.Load(new[] { "--config", configPath }, TestEnv.NewTempDir(), "1.2.1"));
                Assert.Contains("not valid JSON", error.Message);
            }
        }

        [Fact]
        public void NonObjectConfigThrows()
        {
            var configPath = Path.Combine(TestEnv.NewTempDir(), "config.json");
            File.WriteAllText(configPath, "[]");

            using (new EnvScope())
            {
                var error = Assert.Throws<InvalidOperationException>(() =>
                    ConfigLoader.Load(new[] { "--config", configPath }, TestEnv.NewTempDir(), "1.2.1"));
                Assert.Contains("must contain a JSON object", error.Message);
            }
        }

        [Fact]
        public void PathConfinementAcceptsInsideAndRejectsEscapes()
        {
            var root = TestEnv.NewTempDir();
            var inside = Path.Combine(root, "sub", "file.txt");
            var escape = Path.Combine(root, "..", "escape.txt");

            Assert.True(PathGuard.IsInside(inside, root));
            Assert.False(PathGuard.IsInside(escape, root));
            Assert.Equal(Path.GetFullPath(inside), PathGuard.RequireInside(inside, root));
            Assert.Equal(Path.GetFullPath(root), PathGuard.RequireInside(root, root));

            var error = Assert.Throws<InvalidOperationException>(() =>
                PathGuard.RequireInside(escape, root));
            Assert.Contains("Path escapes the allowed root", error.Message);

            Assert.Equal(Path.GetFullPath(Path.Combine(root, "rel")), PathGuard.ResolveFrom(root, "rel"));
            Assert.Equal(Path.GetFullPath(escape), PathGuard.ResolveFrom(root, escape));
        }

        [Fact]
        public void UserDataRootIsThePerUserFolder()
        {
            var root = UserDataRoot.Current();
            Assert.True(root.EndsWith("ispsoft-fb-mcp", StringComparison.OrdinalIgnoreCase),
                "Unexpected user data root: " + root);
        }
    }
}
