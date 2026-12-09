using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class PlcModelRecord
    {
        /// <summary>Header 0x10 value; null for a model that has not been sampled.</summary>
        [JsonProperty("code")]
        public int? Code { get; set; }

        /// <summary>Device-range group; null when there is no group.</summary>
        [JsonProperty("group")]
        public string Group { get; set; }

        [JsonProperty("aliases")]
        public List<string> Aliases { get; set; } = new List<string>();

        [JsonProperty("confidence")]
        public string Confidence { get; set; }

        [JsonProperty("fixture")]
        public string Fixture { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }
    }

    public sealed class PlcModelGroup
    {
        [JsonProperty("models")]
        public List<string> Models { get; set; } = new List<string>();

        [JsonProperty("note")]
        public string Note { get; set; }
    }

    public sealed class ResolvedPlcTarget
    {
        /// <summary>auto | group | model | unknown</summary>
        public string Kind { get; set; }

        public string Input { get; set; }

        /// <summary>Canonical model key when Kind is model.</summary>
        public string Key { get; set; }

        /// <summary>Device-range group for a model or group target.</summary>
        public string Group { get; set; }

        /// <summary>Case-insensitive keys/aliases accepted for catalog model matching.</summary>
        public HashSet<string> Aliases { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string Confidence { get; set; }
    }

    /// <summary>PLC model catalog loader.</summary>
    public sealed class PlcModels
    {
        public int? SchemaVersion { get; set; }
        public List<string> GroupOrder { get; } = new List<string>();
        public Dictionary<string, PlcModelGroup> Groups { get; } =
            new Dictionary<string, PlcModelGroup>(StringComparer.Ordinal);
        public List<string> ModelOrder { get; } = new List<string>();
        public Dictionary<string, PlcModelRecord> ModelMap { get; } =
            new Dictionary<string, PlcModelRecord>(StringComparer.Ordinal);
        public List<string> Unresolved { get; set; } = new List<string>();

        public static PlcModels Parse(JObject raw)
        {
            if (raw == null)
            {
                return null;
            }

            var models = new PlcModels
            {
                SchemaVersion = raw["schema_version"]?.Type == JTokenType.Integer
                    ? raw["schema_version"].Value<int?>()
                    : null,
                Unresolved = raw["unresolved"]?.ToObject<List<string>>() ?? new List<string>()
            };

            var groups = raw["groups"] as JObject;
            if (groups != null)
            {
                foreach (var property in groups.Properties())
                {
                    var info = property.Value is JObject value
                        ? value.ToObject<PlcModelGroup>()
                        : null;
                    models.GroupOrder.Add(property.Name);
                    models.Groups[property.Name] = info ?? new PlcModelGroup();
                }
            }

            var modelEntries = raw["models"] as JObject;
            if (modelEntries != null)
            {
                foreach (var property in modelEntries.Properties())
                {
                    var record = property.Value is JObject value
                        ? value.ToObject<PlcModelRecord>()
                        : null;
                    models.ModelOrder.Add(property.Name);
                    models.ModelMap[property.Name] = record ?? new PlcModelRecord();
                }
            }

            return models;
        }

        public static ResolvedPlcTarget ResolveTarget(PlcModels models, string target)
        {
            var input = (target ?? string.Empty).Trim();
            if (input.Length == 0 || string.Equals(input, "AUTO", StringComparison.OrdinalIgnoreCase))
            {
                return new ResolvedPlcTarget { Kind = "auto", Input = input };
            }

            if (models == null)
            {
                return new ResolvedPlcTarget { Kind = "unknown", Input = input };
            }

            var wanted = Normalize(input);

            foreach (var groupKey in models.GroupOrder)
            {
                if (Normalize(groupKey) != wanted)
                {
                    continue;
                }

                var info = models.Groups[groupKey];
                var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Normalize(groupKey) };
                foreach (var modelKey in info.Models ?? new List<string>())
                {
                    aliases.Add(Normalize(modelKey));
                    if (models.ModelMap.TryGetValue(modelKey, out var modelRecord) && modelRecord?.Aliases != null)
                    {
                        foreach (var alias in modelRecord.Aliases)
                        {
                            aliases.Add(Normalize(alias));
                        }
                    }
                }

                return new ResolvedPlcTarget
                {
                    Kind = "group",
                    Input = input,
                    Group = groupKey,
                    Aliases = aliases
                };
            }

            foreach (var modelKey in models.ModelOrder)
            {
                var record = models.ModelMap[modelKey];
                var matched = Normalize(modelKey) == wanted;
                if (!matched && record?.Aliases != null)
                {
                    foreach (var alias in record.Aliases)
                    {
                        if (Normalize(alias) == wanted)
                        {
                            matched = true;
                            break;
                        }
                    }
                }

                if (!matched)
                {
                    continue;
                }

                var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Normalize(modelKey) };
                if (record?.Aliases != null)
                {
                    foreach (var alias in record.Aliases)
                    {
                        aliases.Add(Normalize(alias));
                    }
                }

                return new ResolvedPlcTarget
                {
                    Kind = "model",
                    Input = input,
                    Key = modelKey,
                    Group = record?.Group,
                    Aliases = aliases,
                    Confidence = record?.Confidence
                };
            }

            return new ResolvedPlcTarget { Kind = "unknown", Input = input };
        }

        private static string Normalize(string value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }
    }
}
