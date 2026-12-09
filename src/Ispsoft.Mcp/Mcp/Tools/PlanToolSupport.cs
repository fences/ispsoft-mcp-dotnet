using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Model;
using Ispsoft.Core.Plans;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Shared plan-tool helpers.</summary>
    internal static class PlanToolSupport
    {
        public static readonly Regex NamePattern =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,30}$", RegexOptions.CultureInvariant);

        public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string KindArg(JObject args, bool required)
        {
            var raw = ToolArgs.StringArg(args, "kind").Trim().ToLowerInvariant();
            if (raw.Length == 0)
            {
                return required ? null : "fb";
            }
            return raw == "fb" || raw == "prg" ? raw : null;
        }

        public static McpToolResult RequireWriteMode(McpConfig config)
        {
            if (config.Mode != McpMode.Write)
            {
                return Protocol.ErrorResult("write-disabled",
                    "This server is in readonly mode. Set ISPSOFT_MODE=write on the MCP server process to prepare/build/deliver.",
                    null,
                    "Write tools are disabled in readonly mode.",
                    "Restart the MCP server process with ISPSOFT_MODE=write.");
            }
            if (config.ApprovalMode == ApprovalMode.None)
            {
                return Protocol.ErrorResult("approval-none",
                    "Approval mode \"none\" forbids write tools. Use \"client\" or \"token\" for a write deployment.",
                    null,
                    "Approval mode \"none\" blocks every mutating tool.",
                    "Set ISPSOFT_APPROVAL_MODE=client (or token) and restart the server.");
            }
            return null;
        }

        public static McpToolResult WithMutationLock(McpConfig config, Func<McpToolResult> body)
        {
            try
            {
                return WorkLock.WithLock(config, body);
            }
            catch (WorkLockException error)
            {
                return Protocol.ErrorResult("work-locked", error.Message);
            }
        }

        public static JObject Summary(PlanRecord plan)
        {
            var json = new JObject
            {
                ["planId"] = plan.PlanId,
                ["planHash"] = plan.PlanHash,
                ["name"] = plan.Name,
                ["kind"] = plan.Kind,
                ["status"] = plan.Status,
                ["targetCpu"] = plan.TargetCpu != null ? (JToken)plan.TargetCpu : JValue.CreateNull(),
                ["definitionPath"] = plan.DefinitionPath,
                ["stagingOutputDir"] = plan.StagingOutputDir,
                ["createdAt"] = plan.CreatedAt,
                ["updatedAt"] = plan.UpdatedAt,
                ["expiresAt"] = plan.ExpiresAt
            };
            if (plan.Reason != null)
            {
                json["reason"] = plan.Reason;
            }
            if (plan.WriteSummary != null)
            {
                json["writeSummary"] = plan.WriteSummary;
            }
            if (plan.Build != null)
            {
                json["build"] = JObject.FromObject(plan.Build);
            }
            if (plan.Delivered != null)
            {
                json["delivered"] = JObject.FromObject(plan.Delivered);
            }
            if (plan.LastError != null)
            {
                json["lastError"] = plan.LastError;
            }
            return json;
        }

        /// <summary>Trim/uppercase device-plan entries; null when a shape is invalid.</summary>
        public static JArray NormalizeDevicePlan(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null)
            {
                return new JArray();
            }
            var array = value as JArray;
            if (array == null)
            {
                return null;
            }
            var plan = new JArray();
            foreach (var item in array)
            {
                if (!(item is JObject record))
                {
                    return null;
                }
                var address = StringToken(record["address"]);
                address = (address ?? string.Empty).Trim().ToUpperInvariant();
                if (!DevicePlanAddress.IsMatch(address))
                {
                    return null;
                }
                var entry = new JObject { ["address"] = address };
                var symbol = StringToken(record["symbol"]);
                if (symbol != null && symbol.Trim().Length > 0)
                {
                    entry["symbol"] = symbol.Trim();
                }
                var purpose = StringToken(record["purpose"]);
                if (purpose != null && purpose.Trim().Length > 0)
                {
                    entry["purpose"] = purpose.Trim();
                }
                plan.Add(entry);
            }
            return plan;
        }

        private static readonly Regex DevicePlanAddress =
            new Regex(@"^(?:K\d+[XYMS]\d+|(?:X|Y|M|D|T|C|S|SM|SD|SR|SF)\d+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Normalize interfaces; null when any entry is unusable.</summary>
        public static JArray NormalizeInterfaces(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null)
            {
                return new JArray();
            }
            var array = value as JArray;
            if (array == null)
            {
                return null;
            }
            var result = new JArray();
            foreach (var item in array)
            {
                var iface = FbInterface.Normalize(item);
                if (iface == null)
                {
                    return null;
                }
                var source = StringToken((item as JObject)?["source"]) ?? "spec";
                result.Add(new JObject
                {
                    ["name"] = iface.Name,
                    ["inputs"] = PinsJson(iface.Inputs),
                    ["outputs"] = PinsJson(iface.Outputs),
                    ["source"] = source
                });
            }
            return result;
        }

        private static JArray PinsJson(List<FbInterfacePin> pins)
        {
            var array = new JArray();
            foreach (var pin in pins ?? new List<FbInterfacePin>())
            {
                array.Add(new JObject
                {
                    ["name"] = pin.Name,
                    ["type"] = pin.Type
                });
            }
            return array;
        }

        public static List<FbInterface> InterfacesFromJson(JArray array)
        {
            var interfaces = new List<FbInterface>();
            if (array == null)
            {
                return interfaces;
            }
            foreach (var item in array)
            {
                var iface = FbInterface.Normalize(item);
                if (iface != null)
                {
                    interfaces.Add(iface);
                }
            }
            return interfaces;
        }

        /// <summary>FB types called by a definition (used for the interface requirement).</summary>
        public static List<string> CalledFbTypes(PouDefinition definition)
        {
            var types = new List<string>();
            if (definition == null)
            {
                return types;
            }
            foreach (var node in definition.AllNodes())
            {
                if (node != null && node.Kind == PouNode.FbCall &&
                    !string.IsNullOrWhiteSpace(node.Symbol) && !types.Contains(node.Symbol))
                {
                    types.Add(node.Symbol);
                }
            }
            return types;
        }

        public static string StringToken(JToken token)
        {
            return token != null && token.Type == JTokenType.String ? token.Value<string>() : null;
        }

        public static McpToolResult PlanFailure(Exception error)
        {
            if (error is PlanStoreException planError)
            {
                return Protocol.ErrorResult(planError.Code, planError.Message);
            }
            return Protocol.ErrorResult("plan-error", error.Message);
        }

        public static void EnsureDirectory(string directory)
        {
            Directory.CreateDirectory(directory);
        }
    }
}

