using System;
using System.Collections.Generic;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Model;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Validates a JSON definition. Runs the strict schema / semantic validator
    /// plus reserved-name checks and, for a Program, the device-range /
    /// special-register preflight. Nothing is written.
    /// </summary>
    public static class ValidateDefinitionTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var content = ToolArgs.StringArg(args, "content");
            if (string.IsNullOrWhiteSpace(content))
            {
                return Protocol.ErrorResult("invalid-arguments",
                    "validate_definition needs non-empty content");
            }
            if (Encoding.UTF8.GetByteCount(content) > state.Config.MaxDefinitionBytes)
            {
                return Protocol.ErrorResult("definition-too-large",
                    "Definition is larger than " + state.Config.MaxDefinitionBytes + " bytes");
            }

            var requestedKind = ToolArgs.StringArg(args, "kind").Trim().ToLowerInvariant();
            if (requestedKind.Length > 0 && requestedKind != "fb" && requestedKind != "prg")
            {
                return Protocol.ErrorResult("invalid-arguments",
                    "kind must be \"fb\" or \"prg\"");
            }

            var parsed = DefinitionJson.Parse(content);
            var definition = parsed.Definition;
            var nameArg = ToolArgs.StringArg(args, "name").Trim();
            var name = nameArg.Length > 0
                ? nameArg
                : (definition != null && !string.IsNullOrEmpty(definition.Name)
                    ? definition.Name
                    : "POU");
            var kind = requestedKind.Length > 0
                ? requestedKind
                : (definition != null && !string.IsNullOrEmpty(definition.Kind) ? definition.Kind : "fb");

            var errors = new List<DefinitionIssue>(parsed.Errors);
            var reserved = new List<ReservedIssue>();
            ValidationReport validation = null;

            if (parsed.Ok && definition != null)
            {
                validation = DefinitionValidator.Validate(definition);
                errors.AddRange(validation.Errors);
                reserved.AddRange(validation.Reserved);

                if (requestedKind.Length > 0 &&
                    !string.Equals(definition.Kind, requestedKind, StringComparison.Ordinal))
                {
                    errors.Add(new DefinitionIssue("kind-mismatch",
                        "Definition kind '" + (definition.Kind ?? string.Empty) +
                        "' does not match the requested kind '" + requestedKind + "'.", "kind"));
                }

                if (nameArg.Length > 0 &&
                    !string.Equals(nameArg, definition.Name, StringComparison.OrdinalIgnoreCase))
                {
                    var hit = ReservedNames.IsReserved(nameArg);
                    if (hit != null)
                    {
                        reserved.Add(new ReservedIssue(hit.Name, "POU", hit.Kind));
                        errors.Add(new DefinitionIssue("reserved-name",
                            "'" + hit.Name + "' is a reserved " + hit.Kind + " name.", "name"));
                    }
                }
            }

            var preflight = new PreflightReport();
            if (kind == "prg" && parsed.Ok && definition != null)
            {
                var targetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu"));
                preflight = DevicePreflight.Run(
                    definition,
                    targetCpu,
                    state.DeviceRanges(),
                    state.PlcModels(),
                    state.SpecialRegisterMap(),
                    state.SpecialRegisters());
            }

            var ok = errors.Count == 0 && preflight.Errors.Count == 0;
            var payload = new JObject
            {
                ["ok"] = ok,
                ["code"] = ok ? "ok" : "validation-failed",
                ["name"] = name,
                ["kind"] = kind,
                ["errors"] = IssuesJson(errors),
                ["reserved"] = ReservedJson(reserved),
                ["preflight"] = preflight.ToJson()
            };
            if (validation != null && validation.Warnings.Count > 0)
            {
                payload["warnings"] = IssuesJson(validation.Warnings);
            }
            return Protocol.TextResult(payload, !ok);
        }

        private static JArray IssuesJson(IEnumerable<DefinitionIssue> issues)
        {
            var array = new JArray();
            foreach (var issue in issues ?? new List<DefinitionIssue>())
            {
                array.Add(issue.ToJson());
            }
            return array;
        }

        private static JArray ReservedJson(IEnumerable<ReservedIssue> issues)
        {
            var array = new JArray();
            foreach (var issue in issues ?? new List<ReservedIssue>())
            {
                array.Add(new JObject
                {
                    ["name"] = issue.Name,
                    ["scope"] = issue.Scope,
                    ["kind"] = issue.Kind
                });
            }
            return array;
        }
    }
}
