using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Config
{
    /// <summary>
    /// Environment-first configuration loader.
    /// A --config / ISPSOFT_CONFIG JSON v1 file supplies defaults; environment
    /// variables override it. Relative paths resolve against the config folder
    /// (or the package root when no file is used).
    /// </summary>
    public static class ConfigLoader
    {
        public static McpConfig Load(string[] args, string packageRoot, string defaultServerVersion)
        {
            packageRoot = Path.GetFullPath(packageRoot);
            var configFile = ConfigPathFromArgs(args ?? Array.Empty<string>());
            var file = configFile != null ? ReadConfigFile(configFile) : new JObject();
            var baseDir = configFile != null
                ? Path.GetDirectoryName(configFile) ?? packageRoot
                : packageRoot;

            var dataRoot = Path.GetFullPath(Env("ISPSOFT_DATA_ROOT") ?? UserDataRoot.Current());

            var toolkitRoot = PickPath(
                "ISPSOFT_TOOLKIT_ROOT",
                FileString(file, "toolkitRoot"),
                Path.Combine(packageRoot, "content", "toolkit"),
                baseDir);
            var workRoot = PickPath(
                "ISPSOFT_WORK_ROOT",
                FileString(file, "workRoot"),
                Path.Combine(dataRoot, "work"),
                baseDir);
            var outputDir = PickPath(
                "ISPSOFT_OUTPUT_DIR",
                FileString(file, "outputDir"),
                Path.Combine(dataRoot, "output"),
                baseDir);
            var decodedDir = PickPath(
                "ISPSOFT_DECODED_DIR",
                FileString(file, "decodedDir"),
                Path.Combine(dataRoot, "decoded"),
                baseDir);
            var stagingRoot = PickPath(
                "ISPSOFT_STAGING_DIR",
                FileString(file, "stagingDir"),
                Path.Combine(workRoot, "mcp-staging"),
                baseDir);
            var plansRoot = PickPath(
                "ISPSOFT_PLANS_DIR",
                FileString(file, "plansDir"),
                Path.Combine(workRoot, "mcp-plans"),
                baseDir);
            var approvalsRoot = Path.GetFullPath(
                Env("ISPSOFT_APPROVALS_DIR") ?? Path.Combine(workRoot, "mcp-approvals"));

            var calibrationEnv = Env("ISPSOFT_CALIBRATION_ROOT");
            var calibrationFile = FileString(file, "calibrationRoot");
            var calibrationValue = calibrationEnv ?? (calibrationFile != null && calibrationFile.Trim().Length > 0
                ? calibrationFile
                : null);
            var calibrationRoot = calibrationValue != null ? PathGuard.ResolveFrom(baseDir, calibrationValue) : null;

            var config = new McpConfig
            {
                PackageRoot = packageRoot,
                ConfigFile = configFile,
                ToolkitRoot = toolkitRoot,
                WorkRoot = workRoot,
                OutputDir = outputDir,
                DecodedDir = decodedDir,
                StagingRoot = stagingRoot,
                PlansRoot = plansRoot,
                ApprovalsRoot = approvalsRoot,
                CalibrationRoot = calibrationRoot,
                Mode = ModeFrom(Env("ISPSOFT_MODE") ?? FileString(file, "mode")),
                ApprovalMode = ApprovalModeFrom(Env("ISPSOFT_APPROVAL_MODE") ?? FileString(file, "approvalMode")),
                TargetCpu = Env("ISPSOFT_TARGET_CPU") ?? FileString(file, "targetCpu")?.Trim() ?? "auto",
                TargetFirmware = Env("ISPSOFT_TARGET_FIRMWARE") ?? FileString(file, "targetFirmware") ?? string.Empty,
                DefaultTemplate = Env("ISPSOFT_DEFAULT_TEMPLATE") ?? "calibration/SampleFbGuide.FBU",
                DefaultProgramTemplate = Env("ISPSOFT_PROGRAM_TEMPLATE") ?? "calibration/SampleProgram.MPU",
                RequestTimeoutMs = NumberEnv("ISPSOFT_REQUEST_TIMEOUT_MS", PositiveNumber(file["requestTimeoutMs"], 240000)),
                MaxAttachmentKB = NumberEnv("ISPSOFT_MAX_ATTACHMENT_KB", 2000),
                MaxDefinitionBytes = NumberEnv("ISPSOFT_MAX_DEFINITION_BYTES", 512 * 1024),
                MaxIspUncompressedBytes = NumberEnv("ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES",
                    PositiveNumber(file["maxIspUncompressedBytes"],
                        IspProjectDecoder.DefaultMaxUncompressedBytes)),
                PlanTtlMs = NumberEnv("ISPSOFT_PLAN_TTL_MS", 30 * 60 * 1000),
                ApprovalTtlMs = NumberEnv("ISPSOFT_APPROVAL_TTL_MS", 30 * 60 * 1000),
                LockTimeoutMs = NumberEnv("ISPSOFT_LOCK_TIMEOUT_MS", 15000),
                ServerName = Env("ISPSOFT_MCP_NAME") ?? "ispsoft-mcp",
                ServerVersion = Env("ISPSOFT_MCP_VERSION") ?? defaultServerVersion
            };

            config.AllowOutsideReads = AllowOutsideReads(file);
            config.WorkspaceRoots = BuildWorkspaceRoots(config, dataRoot);
            return config;
        }

        public static string ConfigPathFromArgs(string[] args)
        {
            var fromArg = ArgValue(args, "--config");
            var fromEnv = Env("ISPSOFT_CONFIG");
            var raw = fromArg ?? fromEnv;
            return raw != null ? Path.GetFullPath(raw) : null;
        }

        /// <summary>Resolved configuration with no secrets, for --print-config.</summary>
        public static JObject Printable(McpConfig config)
        {
            return new JObject
            {
                ["version"] = 1,
                ["configFile"] = config.ConfigFile == null ? JValue.CreateNull() : new JValue(config.ConfigFile),
                ["packageRoot"] = config.PackageRoot,
                ["toolkitRoot"] = config.ToolkitRoot,
                ["workRoot"] = config.WorkRoot,
                ["outputDir"] = config.OutputDir,
                ["stagingRoot"] = config.StagingRoot,
                ["plansRoot"] = config.PlansRoot,
                ["approvalsRoot"] = config.ApprovalsRoot,
                ["decodedDir"] = config.DecodedDir,
                ["calibrationRoot"] = config.CalibrationRoot == null ? JValue.CreateNull() : new JValue(config.CalibrationRoot),
                ["mode"] = config.ModeText,
                ["approvalMode"] = config.ApprovalModeText,
                ["targetCpu"] = config.TargetCpu,
                ["targetFirmware"] = config.TargetFirmware,
                ["allowOutsideReads"] = config.AllowOutsideReads,
                ["maxIspUncompressedBytes"] = config.MaxIspUncompressedBytes,
                ["requestTimeoutMs"] = config.RequestTimeoutMs,
                ["planTtlMs"] = config.PlanTtlMs,
                ["approvalTtlMs"] = config.ApprovalTtlMs,
                ["lockTimeoutMs"] = config.LockTimeoutMs
            };
        }

        private static List<string> BuildWorkspaceRoots(McpConfig config, string dataRoot)
        {
            var roots = new List<string>
            {
                config.WorkRoot,
                config.OutputDir,
                config.StagingRoot,
                config.PlansRoot,
                config.ApprovalsRoot,
                config.DecodedDir,
                dataRoot,
                Path.GetDirectoryName(config.ToolkitRoot) ?? config.ToolkitRoot,
                config.PackageRoot
            };
            if (config.CalibrationRoot != null)
            {
                roots.Add(config.CalibrationRoot);
            }
            return roots;
        }

        private static bool AllowOutsideReads(JObject file)
        {
            var envValue = Env("ISPSOFT_ALLOW_OUTSIDE_READS");
            if (envValue != null)
            {
                return JsonUtil.BoolValue(envValue);
            }
            var token = file["allowOutsideReads"];
            return token != null && token.Type == JTokenType.Boolean && token.Value<bool>();
        }

        private static string PickPath(string envName, string fileValue, string fallback, string baseDir)
        {
            var fromEnv = Env(envName);
            if (fromEnv != null)
            {
                return PathGuard.ResolveFrom(baseDir, fromEnv);
            }
            if (fileValue != null && fileValue.Trim().Length > 0)
            {
                return PathGuard.ResolveFrom(baseDir, fileValue);
            }
            return Path.GetFullPath(fallback);
        }

        private static string Env(string name)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (value == null)
            {
                return null;
            }
            value = value.Trim();
            return value.Length == 0 ? null : value;
        }

        private static string FileString(JObject file, string key)
        {
            var token = file[key];
            return token != null && token.Type == JTokenType.String ? token.Value<string>() : null;
        }

        private static long NumberEnv(string name, long fallback)
        {
            double parsed;
            if (JsonUtil.TryParseInvariantDouble(Env(name), out parsed) && parsed > 0)
            {
                return (long)parsed;
            }
            return fallback;
        }

        private static long PositiveNumber(JToken token, long fallback)
        {
            var value = JsonUtil.PositiveLong(token, null);
            return value ?? fallback;
        }

        private static McpMode ModeFrom(string value)
        {
            return string.Equals(value, "write", StringComparison.OrdinalIgnoreCase)
                ? McpMode.Write
                : McpMode.Readonly;
        }

        private static ApprovalMode ApprovalModeFrom(string value)
        {
            var normalized = value == null ? null : value.ToLowerInvariant();
            if (normalized == "token")
            {
                return ApprovalMode.Token;
            }
            if (normalized == "none")
            {
                return ApprovalMode.None;
            }
            return ApprovalMode.Client;
        }

        private static string ArgValue(string[] args, string name)
        {
            if (args == null)
            {
                return null;
            }

            var prefix = name + "=";
            foreach (var argument in args)
            {
                if (argument != null && argument.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var value = argument.Substring(prefix.Length).Trim();
                    return value.Length == 0 ? null : value;
                }
            }

            for (var index = 0; index < args.Length; index++)
            {
                if (args[index] != name)
                {
                    continue;
                }
                if (index + 1 < args.Length)
                {
                    var next = args[index + 1];
                    if (next != null && !next.StartsWith("-", StringComparison.Ordinal))
                    {
                        var value = next.Trim();
                        return value.Length == 0 ? null : value;
                    }
                }
                break;
            }

            return null;
        }

        private static JObject ReadConfigFile(string file)
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception error)
            {
                throw new InvalidOperationException(
                    "Cannot read config file " + file + ": " + error.Message);
            }

            JToken parsed;
            try
            {
                parsed = JToken.Parse(text);
            }
            catch (Exception error)
            {
                throw new InvalidOperationException(
                    "Config file " + file + " is not valid JSON: " + error.Message);
            }

            var obj = parsed as JObject;
            if (obj == null)
            {
                throw new InvalidOperationException("Config file " + file + " must contain a JSON object");
            }
            return obj;
        }
    }
}
