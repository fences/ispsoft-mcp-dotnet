using System;
using System.Collections.Generic;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Catalog lookup tool.</summary>
    public static class CatalogTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var catalog = state.Catalog();
            var families = state.InstructionFamilies();
            var models = state.PlcModels();
            var operandConstraints = state.OperandConstraints();
            var documented = state.DocumentedInstructions();
            var targetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu"));
            var resolvedFamily = InstructionFamilyParser.ResolveColumns(models, targetCpu);
            var familyColumns = resolvedFamily.Columns;
            var instruction = ToolArgs.StringArg(args, "instruction").Trim().ToUpperInvariant();

            if (instruction.Length > 0)
            {
                return InstructionEntry(state, catalog, families, operandConstraints, documented, targetCpu, familyColumns, instruction);
            }
            return Index(catalog, families, models, operandConstraints, documented, targetCpu, resolvedFamily);
        }

        private static McpToolResult InstructionEntry(
            RuntimeState state,
            JObject catalog,
            InstructionFamilies families,
            OperandConstraints operandConstraints,
            JObject documented,
            string targetCpu,
            List<string> familyColumns,
            string instruction)
        {
            var instructions = ToolData.CatalogInstructions(catalog);
            var entry = instructions == null ? null : instructions[instruction] as JObject;
            if (entry != null)
            {
                var missingEvidence = ToolData.MissingEvidenceFiles(entry, state.Toolkit);
                var family = InstructionFamilyParser.Check(families, instruction, familyColumns);
                var constraints = OperandConstraints.Find(operandConstraints, instruction);

                var summary = "Catalog entry " + instruction + ": API " + (entry["api_num"]?.ToString() ?? string.Empty) +
                              ", " + (entry.Value<string>("status") ?? string.Empty) +
                              (familyColumns.Count > 0
                                  ? ", family " + family.Status + " on " + JoinColumns(familyColumns)
                                  : ", family not resolved (target auto/legacy)") +
                              (constraints.Count > 0 ? ", " + constraints.Count + " operand constraint(s)" : string.Empty) +
                              (missingEvidence.Count > 0
                                  ? "; " + missingEvidence.Count + " evidence file(s) missing (build still uses the catalog)"
                                  : string.Empty);

                var detail = new JObject();
                if (catalog?["target"] != null)
                {
                    detail["target"] = catalog["target"].DeepClone();
                }
                detail["target_cpu"] = targetCpu;
                detail["family_columns"] = JArray.FromObject(familyColumns);
                detail["family"] = family.ToJson();
                detail["instruction"] = instruction;
                detail["operand_constraints"] = JArray.FromObject(constraints);
                detail["entry"] = entry.DeepClone();
                detail["evidence_status"] = missingEvidence.Count > 0 ? "missing" : "ok";
                detail["missing_evidence"] = JArray.FromObject(missingEvidence);

                return ToolOutcome.Success(summary, detail.ToString(Formatting.Indented)).ToResult();
            }

            var element = ToolData.FindElement(instruction);
            var nodeTypes = catalog?["node_types"] as JObject;
            var nodeType = element != null && nodeTypes != null ? nodeTypes[element.Type] as JObject : null;
            if (element != null && nodeType != null)
            {
                var polarity = nodeType["polarity"]?.Type == JTokenType.String
                    ? nodeType.Value<string>("polarity")
                    : null;
                var kindText = nodeType["kind"]?.ToString() ?? string.Empty;
                var kind = polarity != null ? kindText + ", " + polarity : kindText;
                var summary = "Element " + instruction + ": node TYPE " + element.Type + " (" + kind + ") — use " +
                              element.Wrapper;

                var detail = new JObject();
                if (catalog?["target"] != null)
                {
                    detail["target"] = catalog["target"].DeepClone();
                }
                detail["element"] = instruction;
                detail["node_type"] = element.Type;
                detail["entry"] = nodeType.DeepClone();
                detail["wrapper"] = element.Wrapper;
                detail["note"] = "Element nodes have no API_NUM or SYMB. Pass the device/name to the wrapper.";

                return ToolOutcome.Success(summary, detail.ToString(Formatting.Indented)).ToResult();
            }

            var documentedEntry = documented?["instructions"]?[instruction] as JObject;
            if (documentedEntry != null)
            {
                var family = InstructionFamilyParser.Check(families, instruction, familyColumns);
                var constraints = OperandConstraints.Find(operandConstraints, instruction);

                var summary = "Documented entry " + instruction + ": Delta API " +
                              (documentedEntry["delta_api"]?.ToString() ?? string.Empty) +
                              ", not calibrated (no .src encoding)" +
                              (familyColumns.Count > 0
                                  ? ", family " + family.Status + " on " + JoinColumns(familyColumns)
                                  : string.Empty) +
                              (constraints.Count > 0 ? ", " + constraints.Count + " operand constraint(s)" : string.Empty);

                var detail = new JObject();
                if (catalog?["target"] != null)
                {
                    detail["target"] = catalog["target"].DeepClone();
                }
                detail["target_cpu"] = targetCpu;
                detail["family_columns"] = JArray.FromObject(familyColumns);
                detail["family"] = family.ToJson();
                detail["instruction"] = instruction;
                detail["operand_constraints"] = JArray.FromObject(constraints);
                detail["documented"] = documentedEntry.DeepClone();
                detail["calibration_required"] = true;
                detail["note"] =
                    "Documented only: this instruction has no verified .FBU/.MPU calibration, so it has no .src TYPE, SYMB, API_NUM or split. Do not call write_pou/build_pou with it. Use request_calibration first.";

                return ToolOutcome.Success(summary, detail.ToString(Formatting.Indented)).ToResult();
            }

            var known = instructions == null
                ? new List<string>()
                : instructions.Properties().Select(property => property.Name)
                    .OrderBy(name => name, StringComparer.Ordinal).ToList();
            var knownText = "Known instructions: " + string.Join(", ", known) + "\n" +
                            "Element mnemonics (node TYPE, no API): " + ToolData.ElementHint() + "\n" +
                            "A documented instruction can be inspected with lookup_help, but it still needs calibration before it can be built.";
            return ToolOutcome.Failure("No catalog entry for " + instruction, knownText,
                "Instruction names are mnemonics; check the spelling and the target-family support.",
                "Call catalog with no instruction to list the known mnemonics.").ToResult();
        }

        private static McpToolResult Index(
            JObject catalog,
            InstructionFamilies families,
            PlcModels models,
            OperandConstraints operandConstraints,
            JObject documented,
            string targetCpu,
            ResolvedInstructionFamilyColumns resolvedFamily)
        {
            var familyColumns = resolvedFamily.Columns;
            var instructions = ToolData.CatalogInstructions(catalog);

            var compactInstructions = new JObject();
            if (instructions != null)
            {
                foreach (var property in instructions.Properties())
                {
                    var source = property.Value as JObject;
                    var item = new JObject();
                    ToolData.CopyIfPresent(source, "api_num", item);
                    ToolData.CopyIfPresent(source, "split", item);
                    ToolData.CopyIfPresent(source, "status", item);
                    ToolData.CopyIfPresent(source, "width_bits", item);
                    ToolData.CopyIfPresent(source, "fb_safe", item);
                    ToolData.CopyIfPresent(source, "program_only", item);
                    compactInstructions[property.Name] = item;
                }
            }

            var familyBlocked = new JArray();
            var familyUnrecorded = new JArray();
            if (familyColumns.Count > 0 && families != null && instructions != null)
            {
                foreach (var property in instructions.Properties())
                {
                    if (!ToolData.IsVerified(property.Value as JObject))
                    {
                        continue;
                    }
                    var check = InstructionFamilyParser.Check(families, property.Name, familyColumns);
                    if (check.Status == "unsupported" || check.Status == "partial")
                    {
                        familyBlocked.Add(property.Name);
                    }
                    else if (check.Status == "unknown")
                    {
                        familyUnrecorded.Add(property.Name);
                    }
                }
            }

            var compact = new JObject();
            if (catalog?["target"] != null)
            {
                compact["target"] = catalog["target"].DeepClone();
            }
            compact["target_cpu"] = targetCpu;
            compact["family_columns"] = JArray.FromObject(familyColumns);
            compact["family_ambiguous_group"] = resolvedFamily.Ambiguous;
            compact["family_blocked"] = familyBlocked;
            compact["family_unrecorded"] = familyUnrecorded;
            compact["family_note"] = familyColumns.Count > 0
                ? "Only use instructions that are not in family_blocked for " + JoinColumns(familyColumns) +
                  ". family_unrecorded means catalog/instruction-families.csv has no row; the gate warns instead of blocking."
                : "Target is auto/legacy: no CSV family columns are resolved, so the gate does not enforce family applicability.";
            compact["operand_constraint_source"] = operandConstraints?.Source == null
                ? JValue.CreateNull()
                : new JValue(operandConstraints.Source);
            compact["constrained_instructions"] = JArray.FromObject(
                operandConstraints?.Order ?? new List<string>());
            compact["operand_constraints_note"] =
                "For instructions in constrained_instructions, read_catalog instruction=NAME returns operand_constraints; direct Program operands outside the min..max range are rejected by the gate.";

            if (catalog?["pou_profiles"] != null)
            {
                compact["pou_profiles"] = catalog["pou_profiles"].DeepClone();
            }
            if (catalog?["node_types"] != null)
            {
                compact["node_types"] = catalog["node_types"].DeepClone();
            }
            if (catalog?["comparisons"] != null)
            {
                compact["comparisons"] = catalog["comparisons"].DeepClone();
            }
            if (catalog?["constraints"] != null)
            {
                compact["constraints"] = catalog["constraints"].DeepClone();
            }
            if (catalog?["branch_encoding"] != null)
            {
                compact["branch_encoding"] = catalog["branch_encoding"].DeepClone();
            }
            if (catalog?["instruction_encoding"] != null)
            {
                compact["instruction_encoding"] = catalog["instruction_encoding"].DeepClone();
            }
            if (catalog?["variable_scopes"] != null)
            {
                compact["variable_scopes"] = catalog["variable_scopes"].DeepClone();
            }

            var elementMnemonics = new JObject();
            foreach (var element in ToolData.Elements)
            {
                elementMnemonics[element.Name] = new JObject
                {
                    ["node_type"] = element.Type,
                    ["wrapper"] = element.Wrapper
                };
            }
            compact["element_mnemonics"] = elementMnemonics;

            var instructionCount = ToolData.InstructionCount(catalog);
            var verifiedCount = ToolData.VerifiedInstructionCount(catalog);
            var documentedCount = documented?["coverage"]?["mnemonics"]?.Value<int?>() ?? 0;
            var comparisonCount = (catalog?["comparisons"] as JObject)?.Count ?? 0;
            var nodeTypeCount = (catalog?["node_types"] as JObject)?.Count ?? 0;
            var constraintCount = operandConstraints?.Constraints.Count ?? 0;

            compact["instruction_count"] = instructionCount;
            compact["verified_instruction_count"] = verifiedCount;
            compact["documented_instruction_count"] = documentedCount;
            compact["documented_note"] =
                "A documented instruction (for example MODRW) has help/Delta API facts but no calibrated .src encoding. Pass instruction=NAME to inspect it; it still needs request_calibration before any build.";
            compact["instructions"] = compactInstructions;
            compact["hint"] =
                "Pass instruction=NAME for a full instruction entry. Element mnemonics (LD, LDI, LDP, LDF, OUT, SET, RST, INV) return their node TYPE instead; they have no API_NUM or SYMB.";

            var summary = "Catalog index: " + instructionCount + " instructions (" + verifiedCount + " verified), " +
                          documentedCount + " documented-only, " + comparisonCount + " comparisons, " +
                          nodeTypeCount + " node types" +
                          (familyColumns.Count > 0
                              ? "; target " + JoinColumns(familyColumns) + ": " + familyBlocked.Count + " blocked, " +
                                familyUnrecorded.Count + " unrecorded"
                              : "; target family not resolved") +
                          "; " + constraintCount + " operand constraints; pass instruction=NAME for full details";

            return ToolOutcome.Success(summary, compact.ToString(Formatting.None)).ToResult();
        }

        private static string JoinColumns(IEnumerable<string> columns)
        {
            return string.Join("/", columns);
        }
    }
}
