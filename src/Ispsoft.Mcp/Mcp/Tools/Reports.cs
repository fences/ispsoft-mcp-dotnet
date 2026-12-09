using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// --health and --doctor JSON reports built from .NET Framework, OS and
    /// bitness checks.
    /// </summary>
    public static class Reports
    {
        public static JObject CliHealth(McpConfig config, RuntimeState state)
        {
            var toolkit = ToolData.CheckToolkit(state);
            var catalog = state.Catalog();
            var catalogOk = catalog != null;
            var operandConstraints = state.OperandConstraints();
            var docs = DocCatalog.Report(state.Toolkit);
            var definitionSchema = ToolData.DefinitionSchemaInfo(state.Toolkit);

            return new JObject
            {
                ["ok"] = toolkit.Ok && catalogOk,
                ["server"] = new JObject
                {
                    ["name"] = config.ServerName,
                    ["version"] = config.ServerVersion
                },
                ["mode"] = config.ModeText,
                ["approvalMode"] = config.ApprovalModeText,
                ["configFile"] = config.ConfigFile == null ? JValue.CreateNull() : new JValue(config.ConfigFile),
                ["targetCpu"] = config.TargetCpu,
                ["targets"] = ModelTarget.TargetOptions(state.PlcModels()),
                ["toolkit"] = toolkit.ToJson(),
                ["docs"] = docs,
                ["definitionSchema"] = definitionSchema,
                ["runtime"] = RuntimeInfo.Describe(),
                ["catalog"] = catalogOk
                    ? new JObject
                    {
                        ["ok"] = true,
                        ["instructions"] = ToolData.InstructionCount(catalog),
                        ["verified"] = ToolData.VerifiedInstructionCount(catalog)
                    }
                    : new JObject { ["ok"] = false, ["error"] = "catalog-missing" },
                ["operand_constraints"] = new JObject
                {
                    ["source"] = operandConstraints?.Source == null
                        ? JValue.CreateNull()
                        : new JValue(operandConstraints.Source),
                    ["count"] = operandConstraints?.Constraints.Count ?? 0
                },
                ["paths"] = new JObject
                {
                    ["toolkitRoot"] = config.ToolkitRoot,
                    ["workRoot"] = config.WorkRoot,
                    ["outputDir"] = config.OutputDir,
                    ["decodedDir"] = config.DecodedDir,
                    ["calibrationRoot"] = config.CalibrationRoot == null
                        ? JValue.CreateNull()
                        : new JValue(config.CalibrationRoot)
                },
                ["plans"] = 0
            };
        }

        public static JObject Doctor(McpConfig config, RuntimeState state)
        {
            var toolkit = ToolData.CheckToolkit(state);
            var catalog = state.Catalog();
            var catalogOk = catalog != null;
            var release = RuntimeInfo.FrameworkRelease();
            var osOk = RuntimeInfo.IsWindows();
            var frameworkOk = release.HasValue && release.Value >= 528040;
            var workWritable = CheckWritable(config.WorkRoot);
            var outputWritable = CheckWritable(config.OutputDir);
            var docs = DocCatalog.Report(state.Toolkit);
            var definitionSchema = ToolData.DefinitionSchemaInfo(state.Toolkit);
            var ok = toolkit.Ok && catalogOk && workWritable && outputWritable && frameworkOk && osOk;

            return new JObject
            {
                ["ok"] = ok,
                ["configFile"] = config.ConfigFile == null ? JValue.CreateNull() : new JValue(config.ConfigFile),
                ["checks"] = new JObject
                {
                    ["os"] = new JObject
                    {
                        ["ok"] = osOk,
                        ["platform"] = Environment.OSVersion.Platform.ToString(),
                        ["version"] = Environment.OSVersion.VersionString,
                        ["build"] = Environment.OSVersion.Version.Build
                    },
                    ["framework"] = new JObject
                    {
                        ["ok"] = frameworkOk,
                        ["release"] = release.HasValue ? new JValue(release.Value) : JValue.CreateNull(),
                        ["name"] = RuntimeInfo.FrameworkName(),
                        ["clrVersion"] = Environment.Version.ToString(),
                        ["installHint"] = frameworkOk
                            ? JValue.CreateNull()
                            : new JValue(InstallHint(Environment.OSVersion.Version))
                    },
                    ["bitness"] = new JObject
                    {
                        ["ok"] = true,
                        ["is64BitProcess"] = Environment.Is64BitProcess,
                        ["is64BitOS"] = Environment.Is64BitOperatingSystem
                    },
                    ["toolkit"] = toolkit.ToJson(),
                    ["docs"] = docs,
                    ["definitionSchema"] = definitionSchema,
                    ["catalog"] = catalogOk
                        ? new JObject
                        {
                            ["ok"] = true,
                            ["instructions"] = ToolData.InstructionCount(catalog),
                            ["verified"] = ToolData.VerifiedInstructionCount(catalog)
                        }
                        : new JObject { ["ok"] = false, ["error"] = "catalog-missing" },
                    ["workRoot"] = new JObject { ["ok"] = workWritable, ["path"] = config.WorkRoot },
                    ["outputDir"] = new JObject { ["ok"] = outputWritable, ["path"] = config.OutputDir }
                },
                ["targetCpu"] = config.TargetCpu,
                ["targetCount"] = ModelTarget.TargetOptions(state.PlcModels()).Count,
                ["approvalMode"] = config.ApprovalModeText,
                ["mode"] = config.ModeText,
                ["paths"] = new JObject
                {
                    ["toolkitRoot"] = config.ToolkitRoot,
                    ["workRoot"] = config.WorkRoot,
                    ["outputDir"] = config.OutputDir,
                    ["stagingRoot"] = config.StagingRoot,
                    ["plansRoot"] = config.PlansRoot,
                    ["approvalsRoot"] = config.ApprovalsRoot,
                    ["decodedDir"] = config.DecodedDir,
                    ["calibrationRoot"] = config.CalibrationRoot == null
                        ? JValue.CreateNull()
                        : new JValue(config.CalibrationRoot)
                }
            };
        }

        private static string InstallHint(Version os)
        {
            const string url = "https://dotnet.microsoft.com/download/dotnet-framework/net48";
            if (os.Major == 6 && os.Minor == 1)
            {
                return "Windows 7 SP1 needs .NET Framework 4.8 plus SHA-2 support and KB4019990 " +
                       "(D3DCompiler_47). Install 4.8 (offline installer recommended): " + url;
            }
            if (os.Major == 6 && (os.Minor == 2 || os.Minor == 3))
            {
                return "Windows 8/8.1 needs .NET Framework 4.8 installed once. Download: " + url;
            }
            return "Install .NET Framework 4.8 once (runtime for the app, Developer Pack for builds): " + url;
        }

        private static bool CheckWritable(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var probe = Path.Combine(directory,
                    ".doctor-" + Process.GetCurrentProcess().Id + "-" + DateTime.UtcNow.Ticks);
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
