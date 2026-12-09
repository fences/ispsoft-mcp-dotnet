using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Model;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Definitions
{
    public sealed class FbInterfacePin
    {
        public FbInterfacePin(string name, string type)
        {
            Name = name;
            Type = type;
        }

        public string Name { get; }
        public string Type { get; }
    }

    public sealed class FbInterface
    {
        public string Name { get; set; }
        public string Source { get; set; }
        public List<FbInterfacePin> Inputs { get; set; } = new List<FbInterfacePin>();
        public List<FbInterfacePin> Outputs { get; set; } = new List<FbInterfacePin>();

        private static readonly Regex PinName =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,30}$", RegexOptions.CultureInvariant);

        /// <summary>Extract the declaration order of an FB's inputs/outputs.</summary>
        public static FbInterface FromDefinition(PouDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }
            var result = new FbInterface { Name = (definition.Name ?? string.Empty).Trim() };
            foreach (var variable in definition.Variables ?? new List<PouVariable>())
            {
                if (variable == null)
                {
                    continue;
                }
                var scope = (variable.Scope ?? string.Empty).Trim().ToUpperInvariant();
                if (scope != "VAR_INPUT" && scope != "VAR_OUTPUT")
                {
                    continue;
                }
                var pin = new FbInterfacePin((variable.Name ?? string.Empty).Trim(), NormalizeType(variable.Type));
                if (scope == "VAR_INPUT")
                {
                    result.Inputs.Add(pin);
                }
                else
                {
                    result.Outputs.Add(pin);
                }
            }
            return result;
        }

        /// <summary>
        /// Normalize an interface supplied by a tool argument. Returns null when the
        /// shape is unusable so callers reject it instead of trusting arbitrary JSON.
        /// </summary>
        public static FbInterface Normalize(JToken value, string fallbackName = "")
        {
            var record = value as JObject;
            if (record == null)
            {
                return null;
            }
            var nameToken = record["name"];
            var name = nameToken != null && nameToken.Type == JTokenType.String
                ? nameToken.Value<string>().Trim()
                : (fallbackName ?? string.Empty).Trim();
            if (!PinName.IsMatch(name))
            {
                return null;
            }
            var inputs = NormalizePins(record["inputs"]);
            var outputs = NormalizePins(record["outputs"]);
            if (inputs == null || outputs == null)
            {
                return null;
            }
            var sourceToken = record["source"];
            return new FbInterface
            {
                Name = name,
                Source = sourceToken != null && sourceToken.Type == JTokenType.String
                    ? sourceToken.Value<string>()
                    : null,
                Inputs = inputs,
                Outputs = outputs
            };
        }

        private static List<FbInterfacePin> NormalizePins(JToken token)
        {
            var array = token as JArray;
            if (array == null)
            {
                return null;
            }
            var pins = new List<FbInterfacePin>();
            foreach (var item in array)
            {
                var record = item as JObject;
                if (record == null)
                {
                    return null;
                }
                var nameToken = record["name"];
                var typeToken = record["type"];
                var name = nameToken != null && nameToken.Type == JTokenType.String
                    ? nameToken.Value<string>().Trim()
                    : string.Empty;
                var type = typeToken != null && typeToken.Type == JTokenType.String
                    ? typeToken.Value<string>().Trim()
                    : string.Empty;
                if (!PinName.IsMatch(name) || type.Length == 0)
                {
                    return null;
                }
                pins.Add(new FbInterfacePin(name, NormalizeType(type)));
            }
            return pins;
        }

        public static string NormalizeType(string type)
        {
            var trimmed = (type ?? string.Empty).Trim();
            return Regex.Replace(trimmed, @"\s+", " ").ToUpperInvariant();
        }

        public static bool Same(FbInterface left, FbInterface right)
        {
            if (left == null || right == null)
            {
                return left == right;
            }
            return string.Equals(left.Name, right.Name, StringComparison.OrdinalIgnoreCase) &&
                   SamePins(left.Inputs, right.Inputs) &&
                   SamePins(left.Outputs, right.Outputs);
        }

        private static bool SamePins(IReadOnlyList<FbInterfacePin> left, IReadOnlyList<FbInterfacePin> right)
        {
            left = left ?? new List<FbInterfacePin>();
            right = right ?? new List<FbInterfacePin>();
            if (left.Count != right.Count)
            {
                return false;
            }
            for (var index = 0; index < left.Count; index++)
            {
                if (!string.Equals(left[index].Name, right[index].Name, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(NormalizeType(left[index].Type), NormalizeType(right[index].Type),
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        public static JArray ToJson(IEnumerable<FbInterface> interfaces)
        {
            var array = new JArray();
            foreach (var item in interfaces ?? Enumerable.Empty<FbInterface>())
            {
                if (item == null)
                {
                    continue;
                }
                array.Add(new JObject
                {
                    ["name"] = item.Name,
                    ["inputs"] = PinsJson(item.Inputs),
                    ["outputs"] = PinsJson(item.Outputs)
                });
            }
            return array;
        }

        private static JArray PinsJson(IEnumerable<FbInterfacePin> pins)
        {
            var array = new JArray();
            foreach (var pin in pins ?? Enumerable.Empty<FbInterfacePin>())
            {
                array.Add(new JObject
                {
                    ["name"] = pin.Name,
                    ["type"] = pin.Type
                });
            }
            return array;
        }
    }
}
