using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class OperandConstraint
    {
        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("role")]
        public string Role { get; set; }

        [JsonProperty("device", NullValueHandling = NullValueHandling.Ignore)]
        public string Device { get; set; }

        [JsonProperty("min", NullValueHandling = NullValueHandling.Ignore)]
        public int? Min { get; set; }

        [JsonProperty("max", NullValueHandling = NullValueHandling.Ignore)]
        public int? Max { get; set; }

        [JsonProperty("allowed", NullValueHandling = NullValueHandling.Ignore)]
        public List<int> Allowed { get; set; }

        [JsonProperty("source", NullValueHandling = NullValueHandling.Ignore)]
        public string Source { get; set; }

        [JsonProperty("note", NullValueHandling = NullValueHandling.Ignore)]
        public string Note { get; set; }
    }

    public sealed class OperandConstraints
    {
        public string Source { get; set; }
        public string SourceVersion { get; set; }
        public string Note { get; set; }
        public List<string> Order { get; } = new List<string>();
        public Dictionary<string, List<OperandConstraint>> Constraints { get; } =
            new Dictionary<string, List<OperandConstraint>>(StringComparer.Ordinal);

        public static OperandConstraints Parse(string text)
        {
            var raw = JObject.Parse((text ?? string.Empty).TrimStart('\uFEFF'));
            var constraintRoot = raw["constraints"] as JObject;
            if (constraintRoot == null)
            {
                throw new InvalidOperationException("operand-constraints.json must contain a constraints object");
            }

            var result = new OperandConstraints
            {
                Source = raw["source"]?.Type == JTokenType.String ? raw.Value<string>("source") : "operand-constraints.json",
                SourceVersion = raw["source_version"]?.Type == JTokenType.String ? raw.Value<string>("source_version") : null,
                Note = raw["note"]?.Type == JTokenType.String ? raw.Value<string>("note") : null
            };

            foreach (var property in constraintRoot.Properties())
            {
                var list = property.Value as JArray;
                if (list == null)
                {
                    throw new InvalidOperationException("operand constraint for " + property.Name + " must be an array");
                }

                var parsed = new List<OperandConstraint>();
                foreach (var item in list)
                {
                    var entry = item as JObject;
                    var kind = entry?["kind"]?.Type == JTokenType.String &&
                               string.Equals(entry.Value<string>("kind"), "constant", StringComparison.Ordinal)
                        ? "constant"
                        : "device";

                    if (entry == null || entry["role"]?.Type != JTokenType.String ||
                        (kind == "device" && entry["device"]?.Type != JTokenType.String))
                    {
                        throw new InvalidOperationException("operand constraint for " + property.Name + " is malformed");
                    }

                    var minToken = entry["min"];
                    var maxToken = entry["max"];
                    var hasRange = IsNumber(minToken) && IsNumber(maxToken);

                    List<int> allowed = null;
                    var allowedToken = entry["allowed"] as JArray;
                    if (allowedToken != null && allowedToken.All(IsNumber))
                    {
                        allowed = allowedToken.Select(token => (int)token.Value<double>()).ToList();
                    }

                    if (!hasRange && (allowed == null || allowed.Count == 0))
                    {
                        throw new InvalidOperationException("operand constraint for " + property.Name + " is malformed");
                    }

                    parsed.Add(new OperandConstraint
                    {
                        Kind = kind,
                        Role = entry.Value<string>("role").ToUpperInvariant(),
                        Device = kind == "device" ? entry.Value<string>("device").ToUpperInvariant() : null,
                        Min = hasRange ? (int?)minToken.Value<double>() : null,
                        Max = hasRange ? (int?)maxToken.Value<double>() : null,
                        Allowed = allowed,
                        Source = entry["source"]?.Type == JTokenType.String ? entry.Value<string>("source") : null,
                        Note = entry["note"]?.Type == JTokenType.String ? entry.Value<string>("note") : null
                    });
                }

                var mnemonic = property.Name.ToUpperInvariant();
                result.Constraints[mnemonic] = parsed;
                result.Order.Add(mnemonic);
            }

            return result;
        }

        /// <summary>Exact mnemonic first; a P-variant falls back to its base mnemonic.</summary>
        public static List<OperandConstraint> Find(OperandConstraints constraints, string mnemonic)
        {
            if (constraints == null)
            {
                return new List<OperandConstraint>();
            }
            var name = (mnemonic ?? string.Empty).Trim().ToUpperInvariant();
            if (name.Length == 0)
            {
                return new List<OperandConstraint>();
            }
            if (constraints.Constraints.TryGetValue(name, out var exact))
            {
                return exact;
            }
            if (name.EndsWith("P", StringComparison.Ordinal) &&
                constraints.Constraints.TryGetValue(name.Substring(0, name.Length - 1), out var baseEntry))
            {
                return baseEntry;
            }
            return new List<OperandConstraint>();
        }

        private static bool IsNumber(JToken token)
        {
            return token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float);
        }
    }

    public sealed class OperandConstraintViolation
    {
        public OperandConstraint Constraint { get; set; }
        public string Mnemonic { get; set; }
        public string Role { get; set; }
        public string Operand { get; set; }
        public double Value { get; set; }
    }

    public static class OperandConstraintChecks
    {
        private static readonly Regex DirectDevice =
            new Regex(@"^\s*([A-Za-z]+)(\d+)(?:\[\d+\])?\s*$", RegexOptions.CultureInvariant);

        private static readonly Regex ConstantValue =
            new Regex(@"^\s*[+-]?(?:\d+(?:\.\d*)?|\.\d+)\s*$", RegexOptions.CultureInvariant);

        public static OperandConstraintViolation CheckDevice(
            OperandConstraints constraints,
            string mnemonic,
            string role,
            string operand)
        {
            var entries = OperandConstraints.Find(constraints, mnemonic);
            if (entries.Count == 0)
            {
                return null;
            }

            var match = DirectDevice.Match(operand ?? string.Empty);
            if (!match.Success)
            {
                return null;
            }

            var device = match.Groups[1].Value.ToUpperInvariant();
            var value = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            foreach (var constraint in entries)
            {
                if (constraint.Kind != "device" ||
                    constraint.Role != (role ?? string.Empty).ToUpperInvariant() ||
                    constraint.Device != device)
                {
                    continue;
                }
                if (Outside(constraint, value))
                {
                    return new OperandConstraintViolation
                    {
                        Constraint = constraint,
                        Mnemonic = mnemonic.ToUpperInvariant(),
                        Role = role.ToUpperInvariant(),
                        Operand = operand,
                        Value = value
                    };
                }
            }
            return null;
        }

        public static OperandConstraintViolation CheckConstant(
            OperandConstraints constraints,
            string mnemonic,
            string role,
            string operand)
        {
            var entries = OperandConstraints.Find(constraints, mnemonic);
            if (entries.Count == 0 || !ConstantValue.IsMatch(operand ?? string.Empty))
            {
                return null;
            }

            var value = double.Parse((operand ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return null;
            }

            foreach (var constraint in entries)
            {
                if (constraint.Kind != "constant" || constraint.Role != (role ?? string.Empty).ToUpperInvariant())
                {
                    continue;
                }
                if (Outside(constraint, value))
                {
                    return new OperandConstraintViolation
                    {
                        Constraint = constraint,
                        Mnemonic = mnemonic.ToUpperInvariant(),
                        Role = role.ToUpperInvariant(),
                        Operand = operand,
                        Value = value
                    };
                }
            }
            return null;
        }

        public static string Message(OperandConstraintViolation violation)
        {
            var constraint = violation.Constraint;
            var source = constraint.Source != null ? " (" + constraint.Source + ")" : string.Empty;
            var prefix = constraint.Kind == "device" ? constraint.Device ?? string.Empty : string.Empty;
            var range = constraint.Min.HasValue && constraint.Max.HasValue
                ? prefix + constraint.Min.Value.ToString(CultureInfo.InvariantCulture) + "~" +
                  prefix + constraint.Max.Value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            var allowed = constraint.Allowed != null && constraint.Allowed.Count > 0
                ? string.Join(" or ", constraint.Allowed.Select(value => prefix + value.ToString(CultureInfo.InvariantCulture)))
                : string.Empty;
            var expected = string.Join(" and ", new[] { range, allowed }.Where(value => value.Length > 0));
            return violation.Mnemonic + " operand " + violation.Role + " (" + violation.Operand + ") must be " +
                   expected + source;
        }

        private static bool Outside(OperandConstraint constraint, double value)
        {
            var outsideRange = constraint.Min.HasValue && constraint.Max.HasValue &&
                               (value < constraint.Min.Value || value > constraint.Max.Value);
            var outsideAllowed = constraint.Allowed != null && constraint.Allowed.Count > 0 &&
                                 !constraint.Allowed.Any(allowed => Math.Abs(allowed - value) < 1e-9);
            return outsideRange || outsideAllowed;
        }
    }
}
