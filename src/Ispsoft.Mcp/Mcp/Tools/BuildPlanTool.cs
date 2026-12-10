using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Gate;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Packaging;
using Ispsoft.Core.Plans;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// build_plan: verify plan/hash/definition, resolve the model template,
    /// rebuild only the staging folder, encode/pack/round-trip, run the full
    /// catalog gate, and record artifact hashes.
    /// </summary>
    public static class BuildPlanTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var config = state.Config;
            var modeError = PlanToolSupport.RequireWriteMode(config);
            if (modeError != null)
            {
                return modeError;
            }

            return PlanToolSupport.WithMutationLock(config, () =>
            {
                PlanRecord plan;
                try
                {
                    plan = PlanStore.Load(config, ToolArgs.StringArg(args, "planId"));
                }
                catch (Exception error)
                {
                    return PlanToolSupport.PlanFailure(error);
                }
                if (plan.Status == PlanStatus.Delivered)
                {
                    return Protocol.ErrorResult("plan-delivered",
                        "This plan was already delivered. Prepare a new plan to rebuild.");
                }
                var expectHash = ToolArgs.StringArg(args, "expectHash");
                if (!string.IsNullOrEmpty(expectHash) && expectHash != plan.PlanHash)
                {
                    return Protocol.ErrorResult("plan-hash-mismatch",
                        "expectHash does not match the prepared plan.",
                        new JObject { ["expected"] = plan.PlanHash, ["received"] = expectHash });
                }
                if (!File.Exists(plan.DefinitionPath))
                {
                    return Protocol.ErrorResult("definition-missing",
                        "Definition not found: " + plan.DefinitionPath);
                }
                var currentHash = Hashing.Sha256File(plan.DefinitionPath);
                if (currentHash != plan.PlanHash)
                {
                    return Protocol.ErrorResult("definition-changed",
                        "The definition file changed after prepare_plan. Prepare again to get a new planId/hash.",
                        new JObject
                        {
                            ["definitionPath"] = plan.DefinitionPath,
                            ["planHash"] = plan.PlanHash,
                            ["currentHash"] = currentHash
                        });
                }

                var models = state.PlcModels();
                var targetText = !string.IsNullOrEmpty(plan.TargetCpu) ? plan.TargetCpu.Trim() : config.TargetCpu;
                var resolution = ModelTarget.Resolve(models, targetText);
                if (!resolution.Ok)
                {
                    return Protocol.TextResult(new JObject
                    {
                        ["ok"] = false,
                        ["code"] = resolution.Code,
                        ["message"] = resolution.Message,
                        ["targetCpu"] = resolution.Input,
                        ["options"] = ModelTarget.TargetOptions(models)
                    }, true);
                }

                var templateResolution = ResolveTemplate(state.Toolkit.Root, plan.Kind, resolution,
                    ToolArgs.StringArg(args, "template"));
                if (!templateResolution.Ok)
                {
                    return Protocol.ErrorResult(templateResolution.Code, templateResolution.Message,
                        templateResolution.Detail);
                }

                try
                {
                    if (Directory.Exists(plan.StagingOutputDir))
                    {
                        Directory.Delete(plan.StagingOutputDir, true);
                    }
                    Directory.CreateDirectory(plan.StagingOutputDir);

                    var parsed = DefinitionJson.Parse(File.ReadAllText(plan.DefinitionPath));
                    if (!parsed.Ok || parsed.Definition == null)
                    {
                        return Fail(config, plan, "parse-failed",
                            "The JSON definition could not be parsed.",
                            string.Join("\n", parsed.Errors.Select(issue => "[" + issue.Code + "] " + issue.Message)),
                            new JObject
                            {
                                ["errors"] = new JArray(parsed.Errors.Select(issue => issue.ToJson()))
                            });
                    }

                    var verify = BuildPipeline.Verify(parsed.Definition, templateResolution.Template);
                    var extension = plan.Kind == "prg" ? "MPU" : "FBU";
                    var srcPath = Path.Combine(plan.StagingOutputDir, plan.Name + ".src.txt");
                    var packagePath = Path.Combine(plan.StagingOutputDir, plan.Name + "." + extension);
                    File.WriteAllBytes(srcPath, verify.SourceBytes);
                    File.WriteAllBytes(packagePath, verify.PackageBytes);

                    var interfaces = PlanToolSupport.InterfacesFromJson(plan.FbInterfaces);
                    var gate = CatalogGate.Run(new GateOptions
                    {
                        Catalog = state.Catalog(),
                        SrcText = verify.SourceText,
                        ExpectedName = plan.Name,
                        Kind = plan.Kind,
                        KnownFbTypes = interfaces.Select(iface => iface.Name).ToList(),
                        KnownFbInterfaces = interfaces,
                        HelpIndex = state.HelpIndex(),
                        DocumentedInstructions = state.DocumentedInstructions(),
                        ApiCatalog = state.ApiCatalog(),
                        InstructionFamilies = state.InstructionFamilies(),
                        OperandConstraints = state.OperandConstraints(),
                        DeviceRanges = state.DeviceRanges(),
                        PlcModels = models,
                        SpecialRegisters = state.SpecialRegisters(),
                        SpecialRegisterMap = state.SpecialRegisterMap(),
                        TargetCpu = resolution.Model,
                        TargetFirmware = config.TargetFirmware
                    });
                    if (!gate.Ok)
                    {
                        var codes = gate.Violations.Select(violation => violation.Code).ToList();
                        var detailJson = new JObject
                        {
                            ["violations"] = new JArray(gate.Violations.Select(violation => violation.ToJson())),
                            ["warnings"] = new JArray(gate.Warnings)
                        };
                        return Fail(config, plan, "catalog-violation",
                            "catalog-violation: " + string.Join(", ", codes), detailJson.ToString(),
                            new JObject
                            {
                                // Structured copy so the model does not have to parse a
                                // JSON string inside "detail" to fix the violation.
                                ["violations"] = new JArray(
                                    gate.Violations.Select(violation => violation.ToJson())),
                                ["warnings"] = new JArray(gate.Warnings)
                            });
                    }

                    var warnings = new List<string>(templateResolution.Warnings);
                    warnings.AddRange(gate.Warnings);
                    var artifact = new PlanArtifact
                    {
                        SrcPath = srcPath,
                        PackagePath = packagePath,
                        Template = templateResolution.Template,
                        Verified = true,
                        Networks = gate.NetworkCount,
                        Variables = gate.VariableCount,
                        Warnings = warnings,
                        SrcHash = Hashing.Sha256File(srcPath),
                        PackageHash = Hashing.Sha256File(packagePath)
                    };
                    plan.Status = PlanStatus.Built;
                    plan.Build = artifact;
                    plan.LastError = null;
                    var updated = PlanStore.Update(config, plan);
                    var summary = "Built " + plan.Name + ": " + artifact.Networks + " network(s), " +
                                  artifact.Variables + " variable(s), verified round-trip.";
                    var detail = "Source: " + srcPath + "\nPackage: " + packagePath;
                    return Protocol.TextResult(new JObject
                    {
                        ["ok"] = true,
                        ["code"] = "built",
                        ["plan"] = PlanToolSupport.Summary(updated),
                        ["summary"] = summary,
                        ["detail"] = detail,
                        ["warnings"] = new JArray(warnings),
                        ["logTail"] = string.Empty,
                        ["next"] = "Call deliver_plan with approve=true after a human approves; pass planId " +
                                   plan.PlanId + " and expectHash " + plan.PlanHash + "."
                    });
                }
                catch (Exception error)
                {
                    Log.Error("build_plan failed for " + plan.PlanId, error);
                    return Fail(config, plan, "build-failed", error.Message, error.Message);
                }
            });
        }

        private static McpToolResult Fail(
            McpConfig config,
            PlanRecord plan,
            string code,
            string message,
            string detail,
            JObject extra = null)
        {
            plan.Status = PlanStatus.Failed;
            plan.LastError = message;
            try
            {
                PlanStore.Update(config, plan);
            }
            catch
            {
                // the original failure is more useful
            }
            var payload = new JObject
            {
                ["ok"] = false,
                ["code"] = "build-failed",
                ["cause"] = code,
                ["message"] = message,
                ["detail"] = detail,
                ["plan"] = PlanToolSupport.Summary(plan),
                ["hint"] = "Fix the cause, then call build_plan again; the plan is marked failed until a successful build."
            };
            if (extra != null)
            {
                foreach (var property in extra.Properties())
                {
                    payload[property.Name] = property.Value;
                }
            }
            return Protocol.TextResult(payload, true);
        }

        private sealed class TemplateResolution
        {
            public bool Ok { get; set; }
            public string Code { get; set; }
            public string Message { get; set; }
            public string Detail { get; set; }
            public string Template { get; set; }
            public List<string> Warnings { get; set; } = new List<string>();
        }

        private static TemplateResolution ResolveTemplate(
            string toolkitRoot,
            string kind,
            TargetResolution target,
            string manual)
        {
            var warnings = new List<string>();
            string templatePath;
            var manualText = (manual ?? string.Empty).Trim();
            if (manualText.Length > 0)
            {
                templatePath = ToToolkitPath(toolkitRoot, manualText);
            }
            else if (kind == "prg")
            {
                if (string.IsNullOrEmpty(target.Fixture))
                {
                    return new TemplateResolution
                    {
                        Ok = false,
                        Code = "template-missing",
                        Message = "plc-models.json has no fixture for " + target.Model + "."
                    };
                }
                templatePath = ToToolkitPath(toolkitRoot, target.Fixture);
            }
            else
            {
                var guide = ToToolkitPath(toolkitRoot, "calibration/SampleFbGuide.FBU");
                var guideCode = HeaderReader.ReadModelCode(guide);
                if (guideCode.HasValue && target.ModelCode.HasValue && guideCode.Value == (uint)target.ModelCode.Value)
                {
                    templatePath = guide;
                }
                else if (!string.IsNullOrEmpty(target.Fixture))
                {
                    templatePath = ToToolkitPath(toolkitRoot, target.Fixture);
                    warnings.Add("template-probe-required: no FB template exists for " + target.Model + "; " +
                                 Path.GetFileName(templatePath) +
                                 " is used as a header donor. Confirm the package with an ISPSoft import.");
                }
                else
                {
                    return new TemplateResolution
                    {
                        Ok = false,
                        Code = "template-missing",
                        Message = "plc-models.json has no fixture for " + target.Model + "."
                    };
                }
            }

            if (!File.Exists(templatePath))
            {
                return new TemplateResolution
                {
                    Ok = false,
                    Code = "template-missing",
                    Message = "Template not found: " + templatePath
                };
            }
            if (target.ModelCode.HasValue)
            {
                var actual = HeaderReader.ReadModelCode(templatePath);
                if (!actual.HasValue || actual.Value != (uint)target.ModelCode.Value)
                {
                    return new TemplateResolution
                    {
                        Ok = false,
                        Code = "template-model-mismatch",
                        Message = "Template header 0x10 is " +
                                  (actual.HasValue ? actual.Value.ToString(CultureInfo.InvariantCulture) : "unreadable") +
                                  ", but " + target.Model + " requires " + target.ModelCode.Value + ".",
                        Detail = new JObject
                        {
                            ["expected"] = target.ModelCode.Value,
                            ["actual"] = actual.HasValue ? (JToken)actual.Value : JValue.CreateNull(),
                            ["template"] = templatePath,
                            ["model"] = target.Model
                        }.ToString()
                    };
                }
            }
            return new TemplateResolution
            {
                Ok = true,
                Template = templatePath,
                Warnings = warnings
            };
        }

        private static string ToToolkitPath(string toolkitRoot, string value)
        {
            var normalized = (value ?? string.Empty).Trim();
            return Path.GetFullPath(Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(toolkitRoot, normalized));
        }
    }
}

