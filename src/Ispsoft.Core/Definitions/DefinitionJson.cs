using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ispsoft.Core.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Definitions
{
    public sealed class DefinitionParseResult
    {
        public PouDefinition Definition { get; set; }
        public List<DefinitionIssue> Errors { get; } = new List<DefinitionIssue>();

        public bool Ok
        {
            get { return Errors.Count == 0; }
        }
    }

    /// <summary>
    /// Strict JSON definition reader/writer. The parser is intentionally manual
    /// (not JsonConvert.DeserializeObject) so unknown fields, wrong types and
    /// missing required fields produce stable codes and paths.
    /// </summary>
    public static class DefinitionJson
    {
        private static readonly string[] TopFields =
        {
            "name", "kind", "comment", "enEno", "version", "variables", "networks"
        };

        private static readonly string[] VariableFields =
        {
            "name", "type", "scope", "initial", "comment", "device"
        };

        private static readonly string[] NetworkFields =
        {
            "title", "label", "modified", "root", "out"
        };

        private static readonly string[] NodeKinds =
        {
            PouNode.No, PouNode.Nc, PouNode.Ldp, PouNode.Ldf, PouNode.Inv,
            PouNode.Out, PouNode.Set, PouNode.Rst, PouNode.Cmp, PouNode.Inst,
            PouNode.FbCall, PouNode.Branch, PouNode.OutBranch
        };

        public static DefinitionParseResult Parse(string text)
        {
            var result = new DefinitionParseResult();
            if (string.IsNullOrWhiteSpace(text))
            {
                result.Errors.Add(new DefinitionIssue("invalid-json", "Definition text is empty."));
                return result;
            }

            JToken root;
            try
            {
                var settings = new JsonLoadSettings
                {
                    CommentHandling = CommentHandling.Ignore,
                    LineInfoHandling = LineInfoHandling.Load,
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                };
                using (var reader = new JsonTextReader(new StringReader(text)))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    root = JToken.ReadFrom(reader, settings);
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment)
                        {
                            throw new JsonReaderException("Unexpected content after the JSON definition.");
                        }
                    }
                }
            }
            catch (JsonException error)
            {
                result.Errors.Add(new DefinitionIssue("invalid-json", error.Message));
                return result;
            }

            var obj = root as JObject;
            if (obj == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type", "Definition must be a JSON object."));
                return result;
            }

            result.Definition = ParseDefinition(obj, result);
            return result;
        }

        public static string Serialize(PouDefinition definition)
        {
            return JsonConvert.SerializeObject(ToJson(definition), Formatting.Indented);
        }

        public static JObject ToJson(PouDefinition definition)
        {
            var obj = new JObject
            {
                ["name"] = definition.Name ?? string.Empty,
                ["kind"] = definition.Kind ?? string.Empty
            };
            AddOptional(obj, "comment", definition.Comment);
            if (definition.EnEno.HasValue)
            {
                obj["enEno"] = definition.EnEno.Value;
            }
            if (definition.Version != null)
            {
                obj["version"] = definition.Version;
            }

            if (definition.Variables != null && definition.Variables.Count > 0)
            {
                var variables = new JArray();
                foreach (var variable in definition.Variables)
                {
                    var item = new JObject
                    {
                        ["name"] = variable.Name ?? string.Empty,
                        ["type"] = variable.Type ?? string.Empty,
                        ["scope"] = variable.Scope ?? string.Empty
                    };
                    AddOptional(item, "comment", variable.Comment);
                    if (variable.Initial != null)
                    {
                        item["initial"] = variable.Initial;
                    }
                    AddOptional(item, "device", variable.Device);
                    variables.Add(item);
                }
                obj["variables"] = variables;
            }

            var networks = new JArray();
            foreach (var network in definition.Networks ?? new List<PouNetwork>())
            {
                var item = new JObject
                {
                    ["title"] = network.Title ?? string.Empty
                };
                AddOptional(item, "label", network.Label);
                if (network.Modified)
                {
                    item["modified"] = true;
                }
                item["root"] = NodeArray(network.Root);
                item["out"] = NodeArray(network.Out);
                networks.Add(item);
            }
            obj["networks"] = networks;
            return obj;
        }

        private static void AddOptional(JObject obj, string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                obj[key] = value;
            }
        }

        private static JArray NodeArray(IEnumerable<PouNode> nodes)
        {
            var array = new JArray();
            foreach (var node in nodes ?? Enumerable.Empty<PouNode>())
            {
                if (node != null)
                {
                    array.Add(NodeJson(node));
                }
            }
            return array;
        }

        private static JObject NodeJson(PouNode node)
        {
            var obj = new JObject { ["kind"] = node.Kind ?? string.Empty };
            switch (node.Kind)
            {
                case PouNode.No:
                case PouNode.Nc:
                case PouNode.Ldp:
                case PouNode.Ldf:
                case PouNode.Out:
                case PouNode.Set:
                case PouNode.Rst:
                    obj["device"] = node.Device ?? string.Empty;
                    break;
                case PouNode.Cmp:
                    obj["operator"] = node.Operator ?? string.Empty;
                    obj["a"] = node.A ?? string.Empty;
                    obj["b"] = node.B ?? string.Empty;
                    break;
                case PouNode.Inst:
                    obj["symbol"] = node.Symbol ?? string.Empty;
                    obj["api"] = node.Api ?? 0;
                    if (node.Inputs != null && node.Inputs.Count > 0)
                    {
                        obj["inputs"] = new JArray(node.Inputs);
                    }
                    if (node.Outputs != null && node.Outputs.Count > 0)
                    {
                        obj["outputs"] = new JArray(node.Outputs);
                    }
                    break;
                case PouNode.FbCall:
                    obj["symbol"] = node.Symbol ?? string.Empty;
                    obj["instance"] = node.Instance ?? string.Empty;
                    if (node.Inputs != null && node.Inputs.Count > 0)
                    {
                        obj["inputs"] = new JArray(node.Inputs);
                    }
                    if (node.Outputs != null && node.Outputs.Count > 0)
                    {
                        obj["outputs"] = new JArray(node.Outputs);
                    }
                    break;
                case PouNode.Branch:
                case PouNode.OutBranch:
                    var legs = new JArray();
                    foreach (var leg in node.Legs ?? new List<PouLeg>())
                    {
                        legs.Add(new JObject { ["items"] = NodeArray(leg?.Items) });
                    }
                    obj["legs"] = legs;
                    break;
            }
            return obj;
        }

        private static PouDefinition ParseDefinition(JObject obj, DefinitionParseResult result)
        {
            var definition = new PouDefinition();
            CheckAllowed(obj, TopFields, string.Empty, result);

            definition.Name = ReadRequiredString(obj, "name", "name", result);
            definition.Kind = ReadRequiredString(obj, "kind", "kind", result, new[] { "fb", "prg" });
            definition.Comment = ReadOptionalString(obj, "comment", "comment", result);
            definition.EnEno = ReadOptionalBoolOrNull(obj, "enEno", "enEno", result);
            definition.Version = ReadOptionalString(obj, "version", "version", result);

            var variables = ReadOptionalArray(obj, "variables", "variables", result);
            if (variables != null)
            {
                for (var index = 0; index < variables.Count; index++)
                {
                    var variable = ParseVariable(variables[index], "variables[" + Index(index) + "]", result);
                    if (variable != null)
                    {
                        definition.Variables.Add(variable);
                    }
                }
            }

            var networks = ReadRequiredArray(obj, "networks", "networks", result);
            if (networks != null)
            {
                if (networks.Count == 0)
                {
                    result.Errors.Add(new DefinitionIssue("missing-network",
                        "Definition must contain at least one network.",
                        "networks",
                        expected: "at least one network",
                        suggestion: "Add a network with title, root and out."));
                }
                for (var index = 0; index < networks.Count; index++)
                {
                    var network = ParseNetwork(networks[index], "networks[" + Index(index) + "]", result);
                    if (network != null)
                    {
                        definition.Networks.Add(network);
                    }
                }
            }

            return definition;
        }

        private static PouVariable ParseVariable(JToken token, string path, DefinitionParseResult result)
        {
            var obj = token as JObject;
            if (obj == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Variable must be a JSON object.", path));
                return null;
            }
            CheckAllowed(obj, VariableFields, path, result);
            return new PouVariable
            {
                Name = ReadRequiredString(obj, "name", Join(path, "name"), result),
                Type = ReadRequiredString(obj, "type", Join(path, "type"), result),
                Scope = ReadRequiredString(obj, "scope", Join(path, "scope"), result,
                    new[] { "VAR_INPUT", "VAR_OUTPUT", "VAR", "VAR_IN_OUT" }),
                Initial = ReadOptionalString(obj, "initial", Join(path, "initial"), result),
                Comment = ReadOptionalString(obj, "comment", Join(path, "comment"), result),
                Device = ReadOptionalString(obj, "device", Join(path, "device"), result)
            };
        }

        private static PouNetwork ParseNetwork(JToken token, string path, DefinitionParseResult result)
        {
            var obj = token as JObject;
            if (obj == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Network must be a JSON object.", path));
                return null;
            }
            CheckAllowed(obj, NetworkFields, path, result);

            var network = new PouNetwork
            {
                Title = ReadRequiredString(obj, "title", Join(path, "title"), result),
                Label = ReadOptionalString(obj, "label", Join(path, "label"), result),
                Modified = ReadOptionalBool(obj, "modified", Join(path, "modified"), result)
            };

            var root = ReadRequiredArray(obj, "root", Join(path, "root"), result);
            if (root != null)
            {
                network.Root = ParseNodeArray(root, Join(path, "root"), result);
            }

            var output = ReadRequiredArray(obj, "out", Join(path, "out"), result);
            if (output != null)
            {
                network.Out = ParseNodeArray(output, Join(path, "out"), result);
            }
            return network;
        }

        private static List<PouNode> ParseNodeArray(JArray array, string path, DefinitionParseResult result)
        {
            var nodes = new List<PouNode>();
            for (var index = 0; index < array.Count; index++)
            {
                var node = ParseNode(array[index], path + "[" + Index(index) + "]", result);
                if (node != null)
                {
                    nodes.Add(node);
                }
            }
            return nodes;
        }

        private static PouNode ParseNode(JToken token, string path, DefinitionParseResult result)
        {
            var obj = token as JObject;
            if (obj == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type", "Node must be a JSON object.", path));
                return null;
            }

            var kind = ReadRequiredString(obj, "kind", Join(path, "kind"), result, NodeKinds);
            if (kind == null)
            {
                return null;
            }

            switch (kind)
            {
                case PouNode.No:
                case PouNode.Nc:
                case PouNode.Ldp:
                case PouNode.Ldf:
                case PouNode.Out:
                case PouNode.Set:
                case PouNode.Rst:
                    CheckAllowed(obj, new[] { "kind", "device" }, path, result);
                    return new PouNode
                    {
                        Kind = kind,
                        Device = ReadRequiredString(obj, "device", Join(path, "device"), result)
                    };

                case PouNode.Inv:
                    CheckAllowed(obj, new[] { "kind" }, path, result);
                    return new PouNode { Kind = kind };

                case PouNode.Cmp:
                    CheckAllowed(obj, new[] { "kind", "operator", "a", "b" }, path, result);
                    return new PouNode
                    {
                        Kind = kind,
                        Operator = ReadRequiredString(obj, "operator", Join(path, "operator"), result),
                        A = ReadRequiredString(obj, "a", Join(path, "a"), result),
                        B = ReadRequiredString(obj, "b", Join(path, "b"), result)
                    };

                case PouNode.Inst:
                    CheckAllowed(obj, new[] { "kind", "symbol", "api", "inputs", "outputs" }, path, result);
                    return new PouNode
                    {
                        Kind = kind,
                        Symbol = ReadRequiredString(obj, "symbol", Join(path, "symbol"), result),
                        Api = ReadRequiredInt(obj, "api", Join(path, "api"), result),
                        Inputs = ReadOptionalStringArray(obj, "inputs", Join(path, "inputs"), result),
                        Outputs = ReadOptionalStringArray(obj, "outputs", Join(path, "outputs"), result)
                    };

                case PouNode.FbCall:
                    CheckAllowed(obj, new[] { "kind", "symbol", "instance", "inputs", "outputs" }, path, result);
                    return new PouNode
                    {
                        Kind = kind,
                        Symbol = ReadRequiredString(obj, "symbol", Join(path, "symbol"), result),
                        Instance = ReadRequiredString(obj, "instance", Join(path, "instance"), result),
                        Inputs = ReadOptionalStringArray(obj, "inputs", Join(path, "inputs"), result),
                        Outputs = ReadOptionalStringArray(obj, "outputs", Join(path, "outputs"), result)
                    };

                case PouNode.Branch:
                case PouNode.OutBranch:
                    CheckAllowed(obj, new[] { "kind", "legs" }, path, result);
                    var node = new PouNode { Kind = kind };
                    var legs = ReadRequiredArray(obj, "legs", Join(path, "legs"), result);
                    if (legs != null)
                    {
                        if (legs.Count < 2)
                        {
                            result.Errors.Add(new DefinitionIssue("invalid-node-shape",
                                "A branch needs at least two legs.", Join(path, "legs")));
                        }
                        for (var index = 0; index < legs.Count; index++)
                        {
                            var legPath = Join(path, "legs") + "[" + Index(index) + "]";
                            var legObj = legs[index] as JObject;
                            if (legObj == null)
                            {
                                result.Errors.Add(new DefinitionIssue("wrong-type",
                                    "A branch leg must be a JSON object.", legPath));
                                continue;
                            }
                            CheckAllowed(legObj, new[] { "items" }, legPath, result);
                            var items = ReadRequiredArray(legObj, "items", Join(legPath, "items"), result);
                            var leg = new PouLeg();
                            if (items != null)
                            {
                                leg.Items = ParseNodeArray(items, Join(legPath, "items"), result);
                            }
                            node.Legs.Add(leg);
                        }
                    }
                    return node;

                default:
                    result.Errors.Add(new DefinitionIssue("unknown-node-kind",
                        "Unknown node kind '" + kind + "'.",
                        Join(path, "kind"),
                        expected: "one of the supported node kinds",
                        allowed: NodeKinds,
                        suggestion: "Use one of: " + string.Join(", ", NodeKinds) + "."));
                    return null;
            }
        }

        private static void CheckAllowed(
            JObject obj,
            IEnumerable<string> allowed,
            string path,
            DefinitionParseResult result)
        {
            var allowedSet = new HashSet<string>(allowed, StringComparer.Ordinal);
            foreach (var property in obj.Properties())
            {
                if (!allowedSet.Contains(property.Name))
                {
                    result.Errors.Add(new DefinitionIssue("unknown-field",
                        "Unknown field '" + property.Name + "'.",
                        Join(path, property.Name),
                        expected: "one of the documented fields",
                        allowed: allowedSet,
                        suggestion: "Remove the field or rename it to one of: " +
                                    string.Join(", ", allowedSet) + "."));
                }
            }
        }

        private static string ReadRequiredString(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result,
            IEnumerable<string> allowed = null)
        {
            var allowedList = allowed == null ? null : allowed.ToList();
            var property = obj.Property(key);
            if (property == null)
            {
                result.Errors.Add(new DefinitionIssue("missing-field",
                    "Missing required field '" + key + "'.",
                    path,
                    expected: "string",
                    allowed: allowedList,
                    suggestion: "Add \"" + key + "\" to the object."));
                return null;
            }
            if (property.Value.Type != JTokenType.String)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be a string.",
                    path,
                    expected: "string",
                    allowed: allowedList,
                    suggestion: allowedList != null && allowedList.Count > 0
                        ? "Use one of: " + string.Join(", ", allowedList) + "."
                        : "Use a quoted string."));
                return null;
            }
            return property.Value.Value<string>();
        }

        private static string ReadOptionalString(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                return null;
            }
            if (property.Value.Type != JTokenType.String)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be a string.", path,
                    expected: "string",
                    suggestion: "Use a quoted string, or remove the optional field."));
                return null;
            }
            return property.Value.Value<string>();
        }

        private static bool ReadOptionalBool(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                return false;
            }
            if (property.Value.Type != JTokenType.Boolean)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be a boolean.", path,
                    expected: "boolean",
                    allowed: new[] { "true", "false" },
                    suggestion: "Use true or false without quotes."));
                return false;
            }
            return property.Value.Value<bool>();
        }

        private static bool? ReadOptionalBoolOrNull(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                return null;
            }
            if (property.Value.Type != JTokenType.Boolean)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be a boolean.", path,
                    expected: "boolean",
                    allowed: new[] { "true", "false" },
                    suggestion: "Use true or false without quotes, or remove the optional field."));
                return null;
            }
            return property.Value.Value<bool>();
        }

        private static int? ReadRequiredInt(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                result.Errors.Add(new DefinitionIssue("missing-field",
                    "Missing required field '" + key + "'.",
                    path,
                    expected: "integer",
                    suggestion: "Add \"" + key + "\" to the object."));
                return null;
            }
            if (property.Value.Type != JTokenType.Integer)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be an integer.", path,
                    expected: "integer",
                    suggestion: "Use a JSON number without quotes or a decimal point."));
                return null;
            }
            var value = property.Value.Value<long>();
            if (value < int.MinValue || value > int.MaxValue)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' is outside the 32-bit integer range.", path,
                    expected: "32-bit integer",
                    suggestion: "Use a value between -2147483648 and 2147483647."));
                return null;
            }
            return (int)value;
        }

        private static JArray ReadRequiredArray(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                result.Errors.Add(new DefinitionIssue("missing-field",
                    "Missing required field '" + key + "'.",
                    path,
                    expected: "array",
                    suggestion: "Add \"" + key + "\" as a JSON array."));
                return null;
            }
            var array = property.Value as JArray;
            if (array == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be an array.", path,
                    expected: "array",
                    suggestion: "Use a JSON array, for example []."));
                return null;
            }
            return array;
        }

        private static JArray ReadOptionalArray(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var property = obj.Property(key);
            if (property == null)
            {
                return null;
            }
            var array = property.Value as JArray;
            if (array == null)
            {
                result.Errors.Add(new DefinitionIssue("wrong-type",
                    "Field '" + key + "' must be an array.", path,
                    expected: "array",
                    suggestion: "Use a JSON array, or remove the optional field."));
                return null;
            }
            return array;
        }

        private static List<string> ReadOptionalStringArray(
            JObject obj,
            string key,
            string path,
            DefinitionParseResult result)
        {
            var array = ReadOptionalArray(obj, key, path, result);
            if (array == null)
            {
                return new List<string>();
            }
            var values = new List<string>();
            for (var index = 0; index < array.Count; index++)
            {
                if (array[index].Type != JTokenType.String)
                {
                    result.Errors.Add(new DefinitionIssue("wrong-type",
                        "Entry " + Index(index) + " of '" + key + "' must be a string.",
                        path + "[" + Index(index) + "]"));
                    continue;
                }
                values.Add(array[index].Value<string>());
            }
            return values;
        }

        private static string Join(string path, string name)
        {
            return string.IsNullOrEmpty(path) ? name : path + "." + name;
        }

        private static string Index(int index)
        {
            return index.ToString(CultureInfo.InvariantCulture);
        }
    }
}
