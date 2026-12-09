using System;
using System.Collections.Generic;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Gate;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Runs the same catalog/rules gate as build_plan on .src text, including
    /// instruction families, operand constraints, documented API metadata and
    /// curated special-register scope.
    /// </summary>
    public static class ValidateSourceTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var srcText = ToolArgs.StringArg(args, "srcText");
            if (string.IsNullOrWhiteSpace(srcText))
            {
                return Protocol.ErrorResult("invalid-arguments", "validate_source needs non-empty srcText");
            }

            var interfaces = NormalizeInterfaces(args?["fbInterfaces"] as JArray);
            var knownFbTypes = new List<string>();
            foreach (var iface in interfaces)
            {
                knownFbTypes.Add(iface.Name);
            }

            var requestedName = ToolArgs.StringArg(args, "name");
            var requestedKind = ToolArgs.StringArg(args, "kind").Trim().ToLowerInvariant();
            var kind = requestedKind == "fb" || requestedKind == "prg" ? requestedKind : "fb";

            var gate = CatalogGate.Run(new GateOptions
            {
                Catalog = state.Catalog(),
                SrcText = srcText,
                ExpectedName = string.IsNullOrEmpty(requestedName) ? null : requestedName,
                Kind = kind,
                KnownFbTypes = knownFbTypes,
                KnownFbInterfaces = interfaces,
                StrictFbInterfaces = ToolArgs.BoolArg(args, "strictFbInterfaces"),
                HelpIndex = state.HelpIndex(),
                DocumentedInstructions = state.DocumentedInstructions(),
                ApiCatalog = state.ApiCatalog(),
                InstructionFamilies = state.InstructionFamilies(),
                OperandConstraints = state.OperandConstraints(),
                DeviceRanges = state.DeviceRanges(),
                PlcModels = state.PlcModels(),
                SpecialRegisters = state.SpecialRegisters(),
                SpecialRegisterMap = state.SpecialRegisterMap(),
                TargetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu")),
                TargetFirmware = state.Config.TargetFirmware
            });

            var violations = new JArray();
            foreach (var violation in gate.Violations)
            {
                violations.Add(violation.ToJson());
            }
            var warnings = new JArray();
            foreach (var warning in gate.Warnings)
            {
                warnings.Add(warning);
            }
            var payload = new JObject
            {
                ["ok"] = gate.Ok,
                ["code"] = gate.Ok ? "ok" : "gate-rejected",
                ["violations"] = violations,
                ["warnings"] = warnings,
                ["networkCount"] = gate.NetworkCount,
                ["variableCount"] = gate.VariableCount
            };
            return Protocol.TextResult(payload, !gate.Ok);
        }

        private static List<FbInterface> NormalizeInterfaces(JArray array)
        {
            var interfaces = new List<FbInterface>();
            if (array == null)
            {
                return interfaces;
            }
            foreach (var item in array)
            {
                var record = item as JObject;
                if (record == null)
                {
                    continue;
                }
                var name = StringToken(record["name"]);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }
                interfaces.Add(new FbInterface
                {
                    Name = name.Trim(),
                    Source = StringToken(record["source"]),
                    Inputs = NormalizePins(record["inputs"]),
                    Outputs = NormalizePins(record["outputs"])
                });
            }
            return interfaces;
        }

        private static List<FbInterfacePin> NormalizePins(JToken token)
        {
            var pins = new List<FbInterfacePin>();
            if (!(token is JArray array))
            {
                return pins;
            }
            foreach (var item in array)
            {
                var record = item as JObject;
                if (record == null)
                {
                    continue;
                }
                var name = StringToken(record["name"]) ?? string.Empty;
                var type = StringToken(record["type"]) ?? string.Empty;
                pins.Add(new FbInterfacePin(name.Trim(), FbInterface.NormalizeType(type)));
            }
            return pins;
        }

        private static string StringToken(JToken token)
        {
            return token != null && token.Type == JTokenType.String ? token.Value<string>() : null;
        }
    }
}
