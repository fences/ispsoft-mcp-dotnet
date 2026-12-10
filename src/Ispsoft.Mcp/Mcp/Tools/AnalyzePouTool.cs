using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// analyze_pou: structural summary of one POU inside an unprotected .isp
    /// project (variables, networks, instructions, devices) without returning the
    /// raw source. Keeps large projects usable in a model context.
    /// </summary>
    public static class AnalyzePouTool
    {
        private const long MaxProjectBytes = 64L * 1024 * 1024;
        private const int DefaultNetworkLimit = 100;
        private const int MaxNetworkLimit = 1000;
        private const int DefaultVariableLimit = 200;
        private const int MaxVariableLimit = 2000;
        private const int MaxSnippetChars = 160;

        private static readonly Regex DevicePattern = new Regex(
            @"^(?:K\d+[XYMS]\d+|(?:X|Y|M|S|SM|SD|SR|SF|D|T|C)\d+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var rawPath = ToolArgs.StringArg(args, "path").Trim();
            if (rawPath.Length == 0)
            {
                return ToolOutcome.Failure(
                    "analyze_pou needs a path",
                    "Pass the .isp/.bak path and the POU name.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }
            var pouName = ToolArgs.StringArg(args, "pou").Trim();
            if (pouName.Length == 0)
            {
                return ToolOutcome.Failure(
                    "analyze_pou needs a POU name",
                    "Call decode_isp first to list POU names, then pass pou=NAME.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var config = state.Config;
            var toolkit = state.Toolkit;
            var baseDir = config.WorkspaceRoots != null && config.WorkspaceRoots.Count > 0
                ? config.WorkspaceRoots[0]
                : toolkit.WorkRoot;

            var resolved = ResolvePath(rawPath, baseDir);
            if (!IsReadable(resolved, config, toolkit))
            {
                return Protocol.ErrorResult(ToolErrorCodes.PathOutsideWorkspace,
                    "The path is outside the allowed workspace", resolved,
                    "analyze_pou only reads inside the configured workspace/toolkit roots.",
                    "Move the .isp into the workspace, or set ISPSOFT_ALLOW_OUTSIDE_READS=1.");
            }
            if (!File.Exists(resolved))
            {
                return Protocol.ErrorResult(ToolErrorCodes.NotFound,
                    "Cannot read " + resolved + ": file not found", null,
                    "The path does not point at an existing .isp/.bak file.",
                    "Check the path, or pass a path under ISPSOFT_WORK_ROOT.");
            }
            try
            {
                if (new FileInfo(resolved).Length > MaxProjectBytes)
                {
                    return Protocol.ErrorResult(ToolErrorCodes.ProjectTooLarge,
                        "The .isp file is larger than 64 MB; refusing to load it into memory.");
                }
            }
            catch (Exception error)
            {
                return Protocol.ErrorResult(ToolErrorCodes.ToolFailed,
                    "Cannot read " + resolved + ": " + error.Message);
            }

            IspProject project;
            try
            {
                var maxUncompressed = config.MaxIspUncompressedBytes <= 0 ||
                                      config.MaxIspUncompressedBytes > int.MaxValue
                    ? 0
                    : (int)config.MaxIspUncompressedBytes;
                project = IspProjectDecoder.Decode(File.ReadAllBytes(resolved), maxUncompressed);
            }
            catch (IspDecodeException error)
            {
                return Protocol.ErrorResult(error.Code, error.Message, error.Detail,
                    "The .isp may be protected, locked by an open ISPSoft session, or unsupported.",
                    "Close ISPSoft, confirm the project is unprotected, and try again.");
            }
            catch (Exception error)
            {
                return Protocol.ErrorResult("isp-decode-failed",
                    "The .isp project could not be decoded.", error.Message);
            }

            IspPouInfo selected = null;
            foreach (var pou in project.Pous)
            {
                if (string.Equals(pou.Name, pouName, StringComparison.OrdinalIgnoreCase))
                {
                    selected = pou;
                    break;
                }
            }
            if (selected == null)
            {
                return ToolOutcome.Failure(
                    "No POU named " + pouName,
                    "Known POUs: " + string.Join(", ", project.Pous.Select(item => item.Name)),
                    "POU names are case-insensitive but must match P_Name.",
                    "Call decode_isp without pou to list the project POUs.",
                    ToolErrorCodes.NotFound).ToResult();
            }

            ParsedPou parsed;
            try
            {
                parsed = PouParser.Parse(project.PouSource(selected));
            }
            catch (PouParseException error)
            {
                return Protocol.ErrorResult(error.Code,
                    "The POU source could not be parsed: " + error.Message,
                    null,
                    "The POU may use a language this server does not model.",
                    "Call decode_isp with pou=NAME and includeText=true to inspect the raw source.");
            }

            var networkLimit = Limit(args, "networkLimit", DefaultNetworkLimit, MaxNetworkLimit);
            var variableLimit = Limit(args, "variableLimit", DefaultVariableLimit, MaxVariableLimit);

            var networks = new JArray();
            var allInstructions = new Dictionary<string, JObject>(StringComparer.Ordinal);
            var allDevices = new HashSet<string>(StringComparer.Ordinal);

            var networkIndex = 0;
            foreach (var network in parsed.Networks)
            {
                if (networks.Count >= networkLimit)
                {
                    break;
                }
                networkIndex++;
                var instructions = new JArray();
                var devices = new JArray();
                var seenInNetwork = new HashSet<string>(StringComparer.Ordinal);

                foreach (var node in network.Root.Concat(network.Out))
                {
                    if (node == null)
                    {
                        continue;
                    }
                    var isInstruction = node.Type == 8 || node.Type == 9;
                    if (isInstruction &&
                        node.Fields.TryGetValue("SYMB", out var symbol) &&
                        !string.IsNullOrWhiteSpace(symbol))
                    {
                        int? api = null;
                        if (node.Fields.TryGetValue("API_NUM", out var apiText) &&
                            int.TryParse(apiText, out var parsedApi) && parsedApi >= 0)
                        {
                            api = parsedApi;
                        }
                        var item = new JObject { ["symbol"] = symbol };
                        if (api.HasValue)
                        {
                            item["api"] = api.Value;
                        }
                        instructions.Add(item);

                        if (!allInstructions.TryGetValue(symbol, out var aggregate))
                        {
                            aggregate = new JObject { ["symbol"] = symbol, ["count"] = 0 };
                            if (api.HasValue)
                            {
                                aggregate["api"] = api.Value;
                            }
                            allInstructions[symbol] = aggregate;
                        }
                        aggregate["count"] = (int)aggregate["count"] + 1;
                    }

                    if (node.Fields.TryGetValue("DEV_NAME", out var device) &&
                        DevicePattern.IsMatch(device) && seenInNetwork.Add(device))
                    {
                        devices.Add(device);
                        allDevices.Add(device);
                    }
                }

                var entry = new JObject
                {
                    ["index"] = networkIndex,
                    ["label"] = network.Label ?? string.Empty,
                    ["nodes"] = network.Root.Count + network.Out.Count,
                    ["instructions"] = instructions,
                    ["devices"] = devices
                };
                if (!string.IsNullOrWhiteSpace(network.Comment))
                {
                    entry["comment"] = Clip(network.Comment);
                }
                networks.Add(entry);
            }

            var variables = new JArray();
            foreach (var variable in parsed.Variables)
            {
                if (variables.Count >= variableLimit)
                {
                    break;
                }
                var entry = new JObject
                {
                    ["name"] = variable.Name,
                    ["type"] = variable.Type,
                    ["scope"] = variable.Scope
                };
                if (!string.IsNullOrEmpty(variable.Initial))
                {
                    entry["initial"] = variable.Initial;
                }
                if (!string.IsNullOrEmpty(variable.Address))
                {
                    entry["address"] = variable.Address;
                }
                variables.Add(entry);
            }

            var instructionList = new JArray(allInstructions.Values
                .OrderBy(item => (string)item["symbol"], StringComparer.Ordinal));
            var deviceList = new JArray(allDevices.OrderBy(item => item, StringComparer.Ordinal));

            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["project"] = Path.GetFileName(resolved),
                ["pou"] = new JObject
                {
                    ["name"] = selected.Name,
                    ["type"] = selected.Type,
                    ["language"] = selected.Language.HasValue
                        ? (JToken)selected.Language.Value
                        : JValue.CreateNull(),
                    ["networks"] = parsed.Networks.Count,
                    ["variables"] = parsed.Variables.Count,
                    ["sourceLength"] = selected.SourceLength
                },
                ["variables"] = variables,
                ["variablesTruncated"] = parsed.Variables.Count > variables.Count,
                ["networks"] = networks,
                ["networksTruncated"] = parsed.Networks.Count > networks.Count,
                ["nextNetwork"] = parsed.Networks.Count > networks.Count ? (JToken)networks.Count : JValue.CreateNull(),
                ["instructions"] = instructionList,
                ["devices"] = deviceList,
                ["note"] = "Structural summary only. Use decode_isp pou=NAME includeText=true for the raw source."
            };
            var summary = "Analyzed " + selected.Name + ": " + parsed.Networks.Count + " network(s), " +
                          parsed.Variables.Count + " variable(s), " + instructionList.Count +
                          " instruction(s), " + deviceList.Count + " device(s)";
            return Protocol.TextResult(payload, false, new JObject { ["truncated"] =
                parsed.Networks.Count > networks.Count || parsed.Variables.Count > variables.Count });
        }

        private static int Limit(JObject args, string key, int fallback, int max)
        {
            var value = ToolArgs.NumberArg(args, key);
            if (!value.HasValue || double.IsNaN(value.Value))
            {
                return fallback;
            }
            return (int)Math.Min(max, Math.Max(1, value.Value));
        }

        private static string Clip(string text)
        {
            var value = (text ?? string.Empty).Trim();
            return value.Length <= MaxSnippetChars ? value : value.Substring(0, MaxSnippetChars) + "…";
        }

        private static bool IsReadable(string file, McpConfig config, Toolkit toolkit)
        {
            if (config.WorkspaceRoots != null)
            {
                foreach (var root in config.WorkspaceRoots)
                {
                    if (!string.IsNullOrEmpty(root) && PathGuard.IsInside(file, root))
                    {
                        return true;
                    }
                }
            }
            if (PathGuard.IsInside(file, toolkit.Root) || PathGuard.IsInside(file, toolkit.WorkRoot))
            {
                return true;
            }
            return config.AllowOutsideReads;
        }

        private static string ResolvePath(string raw, string baseDir)
        {
            var value = (raw ?? string.Empty).Trim();
            if (value.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    value = new Uri(value).LocalPath;
                }
                catch
                {
                    // fall through to the raw value
                }
            }
            if (value.Length >= 2)
            {
                var first = value[0];
                var last = value[value.Length - 1];
                if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
                {
                    value = value.Substring(1, value.Length - 2);
                }
            }
            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(baseDir, value));
        }
    }
}
