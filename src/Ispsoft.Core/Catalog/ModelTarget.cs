using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class TargetResolution
    {
        public bool Ok { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public string Input { get; set; }
        public string Group { get; set; }
        public string Model { get; set; }
        public int? ModelCode { get; set; }
        public string ModelGroup { get; set; }
        public string Fixture { get; set; }
        public PlcModelRecord Record { get; set; }
        public List<string> FamilyColumns { get; set; } = new List<string>();
    }

    /// <summary>Target model resolution and target option enumeration.</summary>
    public static class ModelTarget
    {
        /// <summary>One selectable entry per known model, used by target-required options and health.</summary>
        public static JArray TargetOptions(PlcModels models)
        {
            var output = new JArray();
            if (models == null)
            {
                return output;
            }

            foreach (var modelKey in models.ModelOrder)
            {
                var record = models.ModelMap[modelKey];
                var option = new JObject
                {
                    ["model"] = modelKey,
                    ["aliases"] = new JArray(record?.Aliases ?? new List<string>()),
                    ["code"] = record?.Code.HasValue == true ? new JValue(record.Code.Value) : JValue.CreateNull(),
                    ["group"] = record?.Group != null ? new JValue(record.Group) : JValue.CreateNull(),
                    ["fixture"] = record?.Fixture != null ? new JValue(record.Fixture) : JValue.CreateNull(),
                    ["family_columns"] = new JArray(
                        InstructionFamilyParser.ResolveColumns(models, modelKey).Columns)
                };
                if (record?.Confidence != null)
                {
                    option["confidence"] = record.Confidence;
                }
                output.Add(option);
            }
            return output;
        }

        /// <summary>
        /// Resolve a request target to an exact model. A device-range group is not
        /// enough to pick a package header, so it is reported as ambiguous.
        /// </summary>
        public static TargetResolution Resolve(PlcModels models, string target)
        {
            var input = (target ?? string.Empty).Trim();
            if (input.Length == 0 || string.Equals(input, "AUTO", System.StringComparison.OrdinalIgnoreCase))
            {
                return new TargetResolution
                {
                    Ok = false,
                    Code = "target-required",
                    Message = "Ask the user for the CPU model.",
                    Input = input.Length > 0 ? input : "auto"
                };
            }

            var resolved = PlcModels.ResolveTarget(models, input);
            if (resolved.Kind == "group")
            {
                return new TargetResolution
                {
                    Ok = false,
                    Code = "target-ambiguous",
                    Message = "Target \"" + input + "\" is a device-range group; ask for one exact model.",
                    Input = input,
                    Group = resolved.Group
                };
            }
            if (resolved.Kind != "model" || resolved.Key == null || models == null)
            {
                return new TargetResolution
                {
                    Ok = false,
                    Code = "target-unknown",
                    Message = "Unknown target CPU \"" + input + "\". Ask the user for a model from plc-models.json.",
                    Input = input
                };
            }

            var record = models.ModelMap.TryGetValue(resolved.Key, out var value) ? value : null;
            return new TargetResolution
            {
                Ok = true,
                Input = input,
                Model = resolved.Key,
                ModelCode = record?.Code,
                ModelGroup = record?.Group,
                Fixture = record?.Fixture,
                Record = record,
                Group = record?.Group,
                FamilyColumns = InstructionFamilyParser.ResolveColumns(models, resolved.Key).Columns
            };
        }
    }
}
