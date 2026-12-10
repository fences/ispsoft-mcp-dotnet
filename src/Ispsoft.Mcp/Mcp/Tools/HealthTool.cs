using System.Collections.Generic;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Health and readiness tool.</summary>
    public static class HealthTool
    {
        public static McpToolResult Handle(RuntimeState state)
        {
            return Handle(state, new JObject());
        }

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var config = state.Config;
            var toolkit = ToolData.CheckToolkit(state);
            var catalog = state.Catalog();
            var families = state.InstructionFamilies();
            var models = state.PlcModels();
            var operandConstraints = state.OperandConstraints();
            var catalogOk = catalog != null;
            var family = ToolData.FamilySummary(catalogOk ? catalog : null, families, models, config.TargetCpu);
            var target = ModelTarget.Resolve(models, config.TargetCpu);
            var docs = DocCatalog.Report(state.Toolkit);
            var definitionSchema = ToolData.DefinitionSchemaInfo(state.Toolkit);

            var payload = new JObject
            {
                ["ok"] = toolkit.Ok && catalogOk,
                ["code"] = toolkit.Ok ? "ok" : "toolkit-invalid",
                ["server"] = new JObject
                {
                    ["name"] = config.ServerName,
                    ["version"] = config.ServerVersion,
                    ["protocol"] = "mcp-stdio"
                },
                ["mode"] = config.ModeText,
                ["approvalMode"] = config.ApprovalModeText,
                ["configFile"] = config.ConfigFile == null ? JValue.CreateNull() : new JValue(config.ConfigFile),
                ["targetCpu"] = config.TargetCpu,
                ["targetFirmware"] = config.TargetFirmware,
                ["targets"] = ModelTarget.TargetOptions(models),
                ["target"] = new JObject
                {
                    ["requested"] = config.TargetCpu,
                    ["code"] = target.Ok ? "ok" : target.Code,
                    ["resolved"] = target.Ok ? (JToken)target.Model : JValue.CreateNull(),
                    ["group"] = target.Ok && target.Group != null ? (JToken)target.Group : JValue.CreateNull(),
                    ["modelCode"] = target.ModelCode.HasValue ? (JToken)target.ModelCode.Value : JValue.CreateNull(),
                    ["fixture"] = target.Fixture != null ? (JToken)target.Fixture : JValue.CreateNull(),
                    ["familyColumns"] = new JArray(target.FamilyColumns ?? new List<string>())
                },
                ["templates"] = new JObject
                {
                    ["fb"] = config.DefaultTemplate,
                    ["program"] = config.DefaultProgramTemplate
                },
                ["docs"] = docs,
                ["definitionSchema"] = definitionSchema,
                ["family"] = family,
                ["operand_constraints"] = new JObject
                {
                    ["source"] = operandConstraints?.Source == null
                        ? JValue.CreateNull()
                        : new JValue(operandConstraints.Source),
                    ["count"] = operandConstraints?.Constraints.Count ?? 0
                },
                ["paths"] = new JObject
                {
                    ["packageRoot"] = config.PackageRoot,
                    ["toolkitRoot"] = config.ToolkitRoot,
                    ["workRoot"] = config.WorkRoot,
                    ["outputDir"] = config.OutputDir,
                    ["stagingRoot"] = config.StagingRoot,
                    ["plansRoot"] = config.PlansRoot,
                    ["decodedDir"] = config.DecodedDir,
                    ["calibrationRoot"] = config.CalibrationRoot == null
                        ? JValue.CreateNull()
                        : new JValue(config.CalibrationRoot)
                },
                ["runtime"] = RuntimeInfo.Describe(),
                ["toolkit"] = toolkit.ToJson(),
                ["catalog"] = catalogOk
                    ? new JObject
                    {
                        ["ok"] = true,
                        ["instructions"] = ToolData.InstructionCount(catalog),
                        ["verified"] = ToolData.VerifiedInstructionCount(catalog)
                    }
                    : new JObject { ["ok"] = false, ["error"] = "catalog-missing" },
                ["plans"] = new JObject { ["count"] = 0, ["active"] = 0 },
                ["warnings"] = BuildWarnings(config, toolkit, family)
            };

            var warnings = (JArray)payload["warnings"];
            if (!(bool)docs["ok"])
            {
                warnings.Add("toolkit documentation is incomplete; missing: " +
                             string.Join(", ", ((JArray)docs["missing"]).Select(token => token.ToString())));
            }
            if (!(bool)definitionSchema["available"])
            {
                warnings.Add("schema/pou-definition.schema.json is missing from the toolkit package");
            }

            var detailMode = ToolArgs.StringArg(args, "detail").Trim().ToLowerInvariant();
            if (detailMode.Length > 0 && detailMode != "summary" && detailMode != "full")
            {
                return Protocol.ErrorResult("invalid-args",
                    "detail must be \"summary\" or \"full\"",
                    null,
                    "summary is the default and omits paths, the model list and toolkit flags.");
            }
            if (detailMode != "full")
            {
                // Keep the decision fields (mode, target, templates, catalog counts,
                // docs availability, warnings) and drop the diagnostic tail that a
                // CPU/readiness question does not need.
                payload.Remove("configFile");
                payload.Remove("targets");
                payload.Remove("paths");
                payload.Remove("toolkit");
                payload["docs"] = new JObject
                {
                    ["ok"] = docs["ok"],
                    ["required"] = docs["required"],
                    ["missing"] = docs["missing"],
                    ["missingCount"] = ((JArray)docs["missing"]).Count
                };
                payload["detailMode"] = "summary";
            }

            return Protocol.TextResult(payload, false);
        }

        private static JArray BuildWarnings(McpConfig config, ToolkitCheck toolkit, JObject family)
        {
            var warnings = new JArray();
            if (config.Mode == McpMode.Readonly)
            {
                warnings.Add("readonly mode: write tools are disabled");
            }
            if (config.ApprovalMode == ApprovalMode.None && config.Mode == McpMode.Write)
            {
                warnings.Add("approval mode \"none\" blocks write tools; use \"client\" or \"token\"");
            }
            if (config.TargetCpu.Trim().ToLowerInvariant() == "auto")
            {
                warnings.Add(
                    "targetCpu is \"auto\"; mutating plans must pass an exact targetCpu (for example DVP-SS2)");
            }
            if (!toolkit.Ok)
            {
                warnings.Add("toolkit check failed; see toolkit details");
            }

            var blocked = family["blocked"] as JArray;
            if (blocked != null && blocked.Count > 0)
            {
                var columns = family["columns"] as JArray;
                var columnText = columns == null
                    ? string.Empty
                    : string.Join("/", columns.Select(token => token.ToString()));
                warnings.Add(blocked.Count + " verified instruction(s) are not applicable to " + config.TargetCpu +
                             " (" + columnText + "): " +
                             string.Join(", ", blocked.Select(token => token.ToString())));
            }
            if (config.CalibrationRoot != null)
            {
                warnings.Add(
                    "The user calibration overlay is not applied yet; the bundled catalog is used.");
            }
            return warnings;
        }
    }
}
