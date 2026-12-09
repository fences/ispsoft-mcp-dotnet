using System;
using Ispsoft.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Instruction help and examples tool.</summary>
    public static class HelpTool
    {
        private static readonly string[] CalibrationKeys =
        {
            "api_num", "delta_api", "width_bits", "status", "fb_safe", "destination", "source",
            "group1", "group2", "models", "min_firmware", "model_scope", "models_source",
            "models_confidence", "evidence"
        };

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var instruction = ToolArgs.StringArg(args, "instruction").Trim().ToUpperInvariant();
            if (instruction.Length == 0)
            {
                return ToolOutcome.Failure("lookup_help needs an instruction mnemonic", null,
                    "Pass the mnemonic, for example MOV or TMR.",
                    "Call catalog with no instruction to list the known mnemonics.").ToResult();
            }

            var catalog = state.Catalog();
            var helpIndex = state.HelpIndex();
            var documented = state.DocumentedInstructions();

            var entry = (catalog?["instructions"] as JObject)?[instruction] as JObject;
            var help = (helpIndex?["instructions"] as JObject)?[instruction] as JObject;
            var documentedEntry = (documented?["instructions"] as JObject)?[instruction] as JObject;

            if (entry == null && help == null && documentedEntry == null)
            {
                return ToolOutcome.Failure("No catalog or help entry for " + instruction, null,
                    "Mnemonics are case-sensitive and must exist in the catalog, help index or documented list.",
                    "Call catalog with no instruction to list the known mnemonics.").ToResult();
            }

            var role = ToolArgs.StringArg(args, "role").Trim().ToUpperInvariant();
            var helpOperands = help?["operands"] as JArray;
            var documentedOperands = documentedEntry?["operands"] as JArray;

            var detail = new JObject { ["instruction"] = instruction };

            if (entry != null)
            {
                var calibration = new JObject();
                foreach (var key in CalibrationKeys)
                {
                    ToolData.CopyIfPresent(entry, key, calibration);
                }
                detail["calibration"] = calibration;
            }
            else
            {
                detail["calibration"] = JValue.CreateNull();
            }

            if (help != null)
            {
                var helpObject = new JObject();
                if (helpIndex?["source"] != null)
                {
                    helpObject["source"] = helpIndex["source"].DeepClone();
                }
                if (helpIndex?["source_version"] != null)
                {
                    helpObject["source_version"] = helpIndex["source_version"].DeepClone();
                }
                if (help["help_page"] != null)
                {
                    helpObject["page"] = help["help_page"].DeepClone();
                }
                if (role.Length > 0)
                {
                    helpObject["operands"] = ToolData.FilterOperands(helpOperands, role);
                }
                else if (help["operands"] != null)
                {
                    helpObject["operands"] = help["operands"].DeepClone();
                }
                detail["help"] = helpObject;
            }
            else
            {
                detail["help"] = JValue.CreateNull();
            }

            if (documentedEntry != null)
            {
                var documentedObject = new JObject();
                foreach (var key in new[] { "delta_api", "category", "bit32" })
                {
                    ToolData.CopyIfPresent(documentedEntry, key, documentedObject);
                }
                if (documentedEntry["help_page"] != null)
                {
                    documentedObject["page"] = documentedEntry["help_page"].DeepClone();
                }
                if (documentedEntry["summary"] != null)
                {
                    documentedObject["summary"] = documentedEntry["summary"].DeepClone();
                }
                if (role.Length > 0)
                {
                    documentedObject["operands"] = ToolData.FilterOperands(documentedOperands, role);
                }
                else if (documentedEntry["operands"] != null)
                {
                    documentedObject["operands"] = documentedEntry["operands"].DeepClone();
                }
                documentedObject["calibration_required"] = entry == null;
                ToolData.CopyIfPresent(documentedEntry, "catalog_status", documentedObject);
                detail["documented"] = documentedObject;
            }
            else
            {
                detail["documented"] = JValue.CreateNull();
            }

            detail["note"] = entry != null
                ? "This is CHM/registry documentation. API_NUM/TYPE/SYMB/verified status come from the calibrated catalog and .FBU evidence."
                : "Documented only. There is no verified .FBU/.MPU encoding for this instruction, so it cannot be built. Use request_calibration; never guess TYPE/SYMB/API_NUM.";

            var api = entry != null
                ? "API " + (entry["api_num"]?.ToString() ?? string.Empty) + ", " + (entry.Value<string>("status") ?? string.Empty)
                : documentedEntry != null
                    ? "Delta API " + (documentedEntry["delta_api"]?.ToString() ?? string.Empty) +
                      ", documented only (not calibrated)"
                    : "no catalog entry";

            var documentedOperandCount = documentedEntry?["operand_count"]?.Value<int?>();
            var helpOperandCount = helpOperands != null ? (int?)helpOperands.Count : null;
            var operandCount = documentedOperandCount ?? helpOperandCount ?? 0;
            var page = help?["help_page"]?.Type == JTokenType.String
                ? help.Value<string>("help_page")
                : documentedEntry?["help_page"]?.Type == JTokenType.String
                    ? documentedEntry.Value<string>("help_page")
                    : null;

            var summary = instruction + ": " + api + "; " +
                          (role.Length > 0 ? "operand " + role : operandCount + " operands") + "; " +
                          (page != null ? "page " + page : "no exact CHM page entry");

            return ToolOutcome.Success(summary, detail.ToString(Formatting.Indented)).ToResult();
        }
    }
}
