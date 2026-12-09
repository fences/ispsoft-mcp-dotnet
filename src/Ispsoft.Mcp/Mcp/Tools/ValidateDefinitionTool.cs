using System;
using System.Collections.Generic;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Model;
using Ispsoft.Core.Util;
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
                        "' does not match the requested kind '" + requestedKind + "'.",
                        "kind",
                        expected: "kind=" + (definition.Kind ?? string.Empty),
                        allowed: new[] { "fb", "prg" },
                        suggestion: "Set kind to \"" + (definition.Kind ?? string.Empty) +
                                    "\" or change the definition's kind field."));
                }

                if (nameArg.Length > 0 &&
                    !string.Equals(nameArg, definition.Name, StringComparison.OrdinalIgnoreCase))
                {
                    var hit = ReservedNames.IsReserved(nameArg);
                    if (hit != null)
                    {
                        reserved.Add(new ReservedIssue(hit.Name, "POU", hit.Kind));
                        errors.Add(new DefinitionIssue("reserved-name",
                            "'" + hit.Name + "' is a reserved " + hit.Kind + " name.", "name",
                            expected: "non-reserved identifier",
                            suggestion: SuggestionForReserved(hit)));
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

            JObject source = null;
            string sourceError = null;
            var emitSource = ToolArgs.BoolArg(args, "emitSource") || ToolArgs.BoolArg(args, "dryRun");
            if (emitSource)
            {
                if (!parsed.Ok || definition == null)
                {
                    sourceError = "The definition is not valid JSON, so no source was generated.";
                }
                else
                {
                    try
                    {
                        var encoded = LadderEncoder.Encode(definition);
                        source = new JObject
                        {
                            ["text"] = encoded.Text,
                            ["chars"] = encoded.Text.Length,
                            ["bytes"] = encoded.Bytes.Length,
                            ["encoding"] = "CP1252",
                            ["lineEnding"] = "CRLF",
                            ["sha256"] = Hashing.Sha256Hex(encoded.Bytes)
                        };
                    }
                    catch (Exception error)
                    {
                        sourceError = error.Message;
                    }
                }
            }

            var ok = errors.Count == 0 && preflight.Errors.Count == 0 && sourceError == null;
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
            if (emitSource)
            {
                payload["source"] = source == null ? JValue.CreateNull() : (JToken)source;
                if (sourceError != null)
                {
                    payload["sourceError"] = sourceError;
                }
            }
            if (validation != null && validation.Warnings.Count > 0)
            {
                payload["warnings"] = IssuesJson(validation.Warnings);
            }
            return Protocol.TextResult(payload, !ok);
        }

        private static string SuggestionForReserved(ReservedHit hit)
        {
            var suggestions = ReservedNames.SuggestNameAlternatives(hit.Name, "POU");
            return suggestions.Count > 0
                ? "Use a different name, for example: " + string.Join(", ", suggestions) + "."
                : "Use a different name that is not an ISPSoft/IEC keyword, type, instruction or device.";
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
