using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Plans;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// prepare_plan: validate a JSON definition, write it to the work fbs/prgs
    /// store, and create a one-time plan.
    /// </summary>
    public static class PreparePlanTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var config = state.Config;
            var modeError = PlanToolSupport.RequireWriteMode(config);
            if (modeError != null)
            {
                return modeError;
            }

            var name = ToolArgs.StringArg(args, "name").Trim();
            var kind = PlanToolSupport.KindArg(args, true);
            var content = ToolArgs.StringArg(args, "content");
            if (!PlanToolSupport.NamePattern.IsMatch(name))
            {
                return Protocol.ErrorResult("invalid-name",
                    "Use letters, digits and underscore; start with a letter or underscore; max 31 characters.");
            }
            if (kind == null)
            {
                return Protocol.ErrorResult("invalid-kind", "kind must be \"fb\" or \"prg\"");
            }
            if (string.IsNullOrWhiteSpace(content))
            {
                return Protocol.ErrorResult("invalid-arguments", "prepare_plan needs non-empty content");
            }
            if (Encoding.UTF8.GetByteCount(content) > config.MaxDefinitionBytes)
            {
                return Protocol.ErrorResult("definition-too-large",
                    "Definition is larger than " + config.MaxDefinitionBytes + " bytes");
            }

            var models = state.PlcModels();
            var requestedTarget = ToolArgs.StringArg(args, "targetCpu");
            if (string.IsNullOrEmpty(requestedTarget))
            {
                requestedTarget = config.TargetCpu;
            }
            var resolution = ModelTarget.Resolve(models, requestedTarget);
            if (!resolution.Ok)
            {
                var payload = new JObject
                {
                    ["ok"] = false,
                    ["code"] = resolution.Code,
                    ["message"] = resolution.Message,
                    ["targetCpu"] = resolution.Input,
                    ["options"] = ModelTarget.TargetOptions(models)
                };
                return Protocol.TextResult(payload, true);
            }

            var devicePlan = PlanToolSupport.NormalizeDevicePlan(args?["devicePlan"]);
            if (devicePlan == null)
            {
                return Protocol.ErrorResult("invalid-device-plan",
                    "devicePlan must be an array of {address, symbol?, purpose?}. Every Program address must be listed before the write.");
            }
            var fbInterfaces = PlanToolSupport.NormalizeInterfaces(args?["fbInterfaces"]);
            if (fbInterfaces == null)
            {
                return Protocol.ErrorResult("invalid-fb-interfaces",
                    "fbInterfaces must be an array of {name, inputs:[{name,type}], outputs:[{name,type}]}.");
            }

            return PlanToolSupport.WithMutationLock(config, () =>
            {
                var definitionPath = Path.Combine(
                    kind == "prg" ? state.Toolkit.ProgramsDir : state.Toolkit.FbsDir,
                    name + ".json");
                var planHash = Hashing.Sha256Hex(content);
                if (File.Exists(definitionPath))
                {
                    var existingHash = Hashing.Sha256File(definitionPath);
                    if (existingHash != planHash && !ToolArgs.BoolArg(args, "overwrite"))
                    {
                        return Protocol.ErrorResult("definition-exists",
                            name + ".json already exists with different content. Pass overwrite=true after reviewing the change.",
                            new JObject
                            {
                                ["definitionPath"] = definitionPath,
                                ["existingHash"] = existingHash,
                                ["newHash"] = planHash
                            });
                    }
                }

                var plan = PlanStore.Create(config, planHash, name, kind, definitionPath,
                    resolution.Model, ToolArgs.StringArg(args, "reason"),
                    devicePlan, fbInterfaces);

                var failure = Validate(state, plan, content, devicePlan, fbInterfaces, out var writeSummary,
                    out var writeDetail);
                if (failure != null)
                {
                    PlanStore.Delete(config, plan.PlanId, true);
                    return failure;
                }

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(definitionPath));
                    File.WriteAllText(definitionPath, content, PlanToolSupport.Utf8NoBom);
                }
                catch (Exception error)
                {
                    PlanStore.Delete(config, plan.PlanId, true);
                    return Protocol.ErrorResult("prepare-failed", "Could not write the definition: " + error.Message);
                }

                var updated = PlanStore.Update(config, new PlanRecord
                {
                    Version = plan.Version,
                    PlanId = plan.PlanId,
                    PlanHash = plan.PlanHash,
                    Name = plan.Name,
                    Kind = plan.Kind,
                    DefinitionPath = plan.DefinitionPath,
                    StagingOutputDir = plan.StagingOutputDir,
                    CreatedAt = plan.CreatedAt,
                    UpdatedAt = plan.UpdatedAt,
                    ExpiresAt = plan.ExpiresAt,
                    Status = PlanStatus.Prepared,
                    TargetCpu = plan.TargetCpu,
                    Reason = plan.Reason,
                    DevicePlan = plan.DevicePlan,
                    FbInterfaces = plan.FbInterfaces,
                    WriteSummary = writeSummary,
                    WriteDetail = writeDetail
                });
                return Protocol.TextResult(new JObject
                {
                    ["ok"] = true,
                    ["code"] = "prepared",
                    ["plan"] = PlanToolSupport.Summary(updated),
                    ["summary"] = writeSummary,
                    ["detail"] = writeDetail,
                    ["next"] = "Call build_plan with planId " + updated.PlanId +
                               " and expectHash " + updated.PlanHash + "."
                });
            });
        }

        private static McpToolResult Validate(
            RuntimeState state,
            PlanRecord plan,
            string content,
            JArray devicePlan,
            JArray fbInterfaces,
            out string summary,
            out string detail)
        {
            summary = string.Empty;
            detail = string.Empty;
            var parsed = DefinitionJson.Parse(content);
            var issues = new List<JObject>();
            if (!parsed.Ok || parsed.Definition == null)
            {
                foreach (var issue in parsed.Errors)
                {
                    issues.Add(issue.ToJson());
                }
                summary = "The JSON definition could not be parsed.";
                detail = IssuesText(parsed.Errors);
                return PrepareFailure("parse-failed", summary, detail, issues, null);
            }

            var definition = parsed.Definition;
            var validation = DefinitionValidator.Validate(definition);
            foreach (var issue in validation.Errors)
            {
                issues.Add(issue.ToJson());
            }
            if (!string.Equals(definition.Name, plan.Name, StringComparison.Ordinal))
            {
                issues.Add(new DefinitionIssue("name-mismatch",
                    "Definition name '" + (definition.Name ?? string.Empty) + "' does not match the requested name '" +
                    plan.Name + "'.",
                    "name",
                    expected: "name=" + plan.Name,
                    suggestion: "Set the definition name to \"" + plan.Name + "\" or pass name=\"" +
                                (definition.Name ?? string.Empty) + "\".").ToJson());
            }
            if (!string.Equals(definition.Kind, plan.Kind, StringComparison.Ordinal))
            {
                issues.Add(new DefinitionIssue("kind-mismatch",
                    "Definition kind '" + (definition.Kind ?? string.Empty) + "' does not match the requested kind '" +
                    plan.Kind + "'.",
                    "kind",
                    expected: "kind=" + plan.Kind,
                    allowed: new[] { "fb", "prg" },
                    suggestion: "Set kind to \"" + plan.Kind + "\" or change the definition's kind field.").ToJson());
            }
            if (validation.Errors.Count > 0 || issues.Count > 0)
            {
                summary = "The definition failed validation.";
                detail = IssuesText(validation.Errors);
                if (detail.Length == 0)
                {
                    detail = string.Join("\n", issues.Select(issue => (string)issue["message"]));
                }
                return PrepareFailure("validation-failed", summary, detail, issues, null);
            }

            JObject preflight = null;
            var warnings = new List<string>();
            if (plan.Kind == "prg")
            {
                var report = DevicePreflight.Run(definition, plan.TargetCpu,
                    state.DeviceRanges(), state.PlcModels(),
                    state.SpecialRegisterMap(), state.SpecialRegisters());
                preflight = report.ToJson();
                warnings.AddRange(report.Warnings);
                if (report.Errors.Count > 0)
                {
                    summary = "Program uses device addresses outside the target CPU range.";
                    detail = string.Join("\n", report.Errors.Select(issue => "[" + issue.Code + "] " + issue.Message));
                    var preflightIssues = new JArray();
                    foreach (var issue in report.Errors)
                    {
                        preflightIssues.Add(issue.ToJson());
                    }
                    return PrepareFailure("preflight-failed", summary, detail, issues, preflightIssues);
                }

                var usedDevices = DevicePreflight.CollectDeviceAddresses(definition);
                var planned = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
                if (devicePlan != null)
                {
                    foreach (var item in devicePlan)
                    {
                        if (item is JObject entry)
                        {
                            var address = PlanToolSupport.StringToken(entry["address"]);
                            if (!string.IsNullOrEmpty(address))
                            {
                                planned[address.ToUpperInvariant()] = entry;
                            }
                        }
                    }
                }
                if (usedDevices.Count > 0 && planned.Count == 0)
                {
                    summary = "device-plan-required";
                    detail = "A Program write must include devicePlan covering every device address in the definition. Detected devices: " +
                             string.Join(", ", usedDevices);
                    return PrepareFailure("device-plan-required", summary, detail, issues, preflight);
                }
                var missing = usedDevices.Where(address => !planned.ContainsKey(address)).ToList();
                if (missing.Count > 0)
                {
                    summary = "device-plan-incomplete";
                    detail = "The definition uses addresses that are not in devicePlan: " + string.Join(", ", missing) +
                             "\nDetected devices: " + string.Join(", ", usedDevices);
                    return PrepareFailure("device-plan-incomplete", summary, detail, issues, preflight);
                }
                foreach (var address in planned.Keys)
                {
                    if (!usedDevices.Contains(address, StringComparer.OrdinalIgnoreCase))
                    {
                        warnings.Add("devicePlan lists " + address + ", but the definition does not use it.");
                    }
                }

                var called = PlanToolSupport.CalledFbTypes(definition);
                var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var iface in PlanToolSupport.InterfacesFromJson(fbInterfaces))
                {
                    available.Add(iface.Name);
                }
                var missingInterfaces = called.Where(type => !available.Contains(type)).ToList();
                if (missingInterfaces.Count > 0)
                {
                    summary = "fb-interface-required";
                    detail = "The Program calls FBs whose interface is not available: " +
                             string.Join(", ", missingInterfaces) +
                             "\nPass fbInterfaces copied from the approved spec.";
                    return PrepareFailure("fb-interface-required", summary, detail, issues, preflight);
                }
            }

            var otherDir = plan.Kind == "prg" ? state.Toolkit.FbsDir : state.Toolkit.ProgramsDir;
            if (File.Exists(Path.Combine(otherDir, plan.Name + ".json")))
            {
                summary = "POU name already used by the other kind";
                detail = plan.Name + ".json already exists in " +
                         (plan.Kind == "prg" ? "fbs" : "prgs") +
                         "/. Use a distinct name so the two ".Replace("the two ", "") + plan.Name +
                         ".src.txt deliverables do not collide.";
                return PrepareFailure("name-in-use", summary, detail, issues, preflight);
            }

            var folder = plan.Kind == "prg" ? "prgs" : "fbs";
            summary = "Wrote " + folder + "/" + plan.Name + ".json (" +
                      content.Split('\n').Length + " lines)";
            var detailLines = new List<string> { "Path: " + plan.DefinitionPath };
            if (warnings.Count > 0)
            {
                detailLines.Add(string.Empty);
                detailLines.Add("Warnings:");
                detailLines.AddRange(warnings.Select(warning => "- " + warning));
            }
            detail = string.Join("\n", detailLines);
            return null;
        }

        private static McpToolResult PrepareFailure(
            string code,
            string summary,
            string detail,
            List<JObject> issues,
            JToken preflight)
        {
            var payload = new JObject
            {
                ["ok"] = false,
                ["code"] = "prepare-failed",
                ["cause"] = code,
                ["summary"] = summary,
                ["detail"] = detail,
                ["errors"] = new JArray(issues ?? new List<JObject>())
            };
            var hint = FailureHint(code);
            if (hint != null)
            {
                payload["hint"] = hint;
            }
            if (preflight != null)
            {
                payload["preflight"] = preflight;
            }
            return Protocol.TextResult(payload, true);
        }

        private static string FailureHint(string code)
        {
            switch (code)
            {
                case "parse-failed":
                    return "The content must be strict JSON matching pou-definition.schema.json; fix the syntax and call prepare_plan again.";
                case "validation-failed":
                    return "Fix the listed errors and call prepare_plan again.";
                case "preflight-failed":
                    return "Use device addresses inside the target CPU range, or pass the correct targetCpu.";
                case "device-plan-required":
                case "device-plan-incomplete":
                    return "Pass devicePlan with one entry for every global address or Kn token the Program uses.";
                case "fb-interface-required":
                    return "Pass fbInterfaces for every FB type the Program calls.";
                case "name-in-use":
                    return "Choose a different POU name; the other kind already uses this one.";
                default:
                    return null;
            }
        }

        private static string IssuesText(IEnumerable<DefinitionIssue> issues)
        {
            return string.Join("\n", issues.Select(issue => "[" + issue.Code + "] " + issue.Message));
        }
    }
}


