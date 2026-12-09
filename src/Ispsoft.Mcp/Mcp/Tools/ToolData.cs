using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    public sealed class ToolkitCheck
    {
        public bool Ok { get; set; }
        public string Source { get; set; }
        public string Root { get; set; }
        public bool Catalog { get; set; }
        public bool Tools { get; set; }
        public bool Docs { get; set; }
        public bool Calibration { get; set; }

        public JObject ToJson()
        {
            return new JObject
            {
                ["ok"] = Ok,
                ["source"] = Source,
                ["root"] = Root,
                ["catalog"] = Catalog,
                ["tools"] = Tools,
                ["docs"] = Docs,
                ["calibration"] = Calibration
            };
        }
    }

    public sealed class ElementAlias
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Wrapper { get; set; }
    }

    /// <summary>Shared data helpers for the read-only tools.</summary>
    public static class ToolData
    {
        public static readonly List<ElementAlias> Elements = new List<ElementAlias>
        {
            new ElementAlias { Name = "LD", Type = "1", Wrapper = "LdNo" },
            new ElementAlias { Name = "LDI", Type = "2", Wrapper = "LdNc" },
            new ElementAlias { Name = "LDP", Type = "3", Wrapper = "LdLdp" },
            new ElementAlias { Name = "LDF", Type = "4", Wrapper = "LdLdf" },
            new ElementAlias { Name = "OUT", Type = "13", Wrapper = "LdOut" },
            new ElementAlias { Name = "SET", Type = "15", Wrapper = "LdSet" },
            new ElementAlias { Name = "RST", Type = "16", Wrapper = "LdRst" },
            new ElementAlias { Name = "INV", Type = "26", Wrapper = "LdInv" }
        };

        public static ElementAlias FindElement(string mnemonic)
        {
            var name = (mnemonic ?? string.Empty).Trim().ToUpperInvariant();
            return Elements.FirstOrDefault(element => element.Name == name);
        }

        public static string ElementHint()
        {
            return string.Join(", ", Elements.Select(element =>
                element.Name + "=TYPE " + element.Type + " (" + element.Wrapper + ")"));
        }

        public static JObject DefinitionSchemaInfo(Toolkit toolkit)
        {
            var path = toolkit == null
                ? null
                : Path.Combine(toolkit.Root, "schema", "pou-definition.schema.json");
            var available = !string.IsNullOrEmpty(path) && JsonUtil.FileExists(path);
            var info = new JObject
            {
                ["name"] = "pou-definition.schema.json",
                ["path"] = path == null ? JValue.CreateNull() : new JValue(path),
                ["available"] = available
            };
            if (!available)
            {
                return info;
            }

            try
            {
                var schema = JsonUtil.ReadJsonObject(path);
                if (schema != null)
                {
                    info["id"] = schema.Value<string>("$id") ?? string.Empty;
                    info["draft"] = schema.Value<string>("$schema") ?? string.Empty;
                    info["title"] = schema.Value<string>("title") ?? string.Empty;
                }
            }
            catch
            {
                info["available"] = false;
                info["error"] = "schema-unreadable";
            }
            return info;
        }

        public static ToolkitCheck CheckToolkit(RuntimeState state)
        {
            var toolkit = state.Toolkit;
            var catalog = JsonUtil.FileExists(toolkit.CatalogPath);
            var docs = JsonUtil.DirectoryExists(toolkit.DocsDir);
            var calibration = JsonUtil.DirectoryExists(Path.Combine(toolkit.Root, "calibration"));
            return new ToolkitCheck
            {
                Ok = catalog && docs && calibration,
                Source = toolkit.Source ?? "bundled",
                Root = toolkit.Root,
                Catalog = catalog,
                Tools = JsonUtil.DirectoryExists(Path.Combine(toolkit.Root, "tools")),
                Docs = docs,
                Calibration = calibration
            };
        }

        public static JObject CatalogInstructions(JObject catalog)
        {
            return catalog == null ? null : catalog["instructions"] as JObject;
        }

        public static int InstructionCount(JObject catalog)
        {
            var instructions = CatalogInstructions(catalog);
            return instructions == null ? 0 : instructions.Count;
        }

        public static int VerifiedInstructionCount(JObject catalog)
        {
            var instructions = CatalogInstructions(catalog);
            if (instructions == null)
            {
                return 0;
            }
            return instructions.Properties().Count(property => IsVerified(property.Value as JObject));
        }

        public static bool IsVerified(JObject entry)
        {
            return entry != null && entry["status"]?.Type == JTokenType.String &&
                   entry.Value<string>("status") == "verified";
        }

        public static JObject FamilySummary(
            JObject catalog,
            InstructionFamilies families,
            PlcModels models,
            string targetCpu)
        {
            var resolved = InstructionFamilyParser.ResolveColumns(models, targetCpu);
            var blocked = new JArray();
            var unrecorded = new JArray();

            var instructions = CatalogInstructions(catalog);
            if (catalog != null && families != null && resolved.Columns.Count > 0 && instructions != null)
            {
                foreach (var property in instructions.Properties())
                {
                    var entry = property.Value as JObject;
                    if (!IsVerified(entry))
                    {
                        continue;
                    }
                    var check = InstructionFamilyParser.Check(families, property.Name, resolved.Columns);
                    if (check.Status == "unsupported" || check.Status == "partial")
                    {
                        blocked.Add(property.Name);
                    }
                    else if (check.Status == "unknown")
                    {
                        unrecorded.Add(property.Name);
                    }
                }
            }

            return new JObject
            {
                ["targetCpu"] = targetCpu,
                ["columns"] = new JArray(resolved.Columns),
                ["ambiguous"] = resolved.Ambiguous,
                ["blocked"] = blocked,
                ["unrecorded"] = unrecorded
            };
        }

        public static List<string> MissingEvidenceFiles(JObject entry, Toolkit toolkit)
        {
            var missing = new List<string>();
            var evidence = entry?["evidence"] as JArray;
            if (evidence == null)
            {
                return missing;
            }

            foreach (var token in evidence)
            {
                if (token.Type != JTokenType.String)
                {
                    continue;
                }
                var label = token.Value<string>();
                var relative = (label ?? string.Empty).Split('#')[0];
                if (!relative.StartsWith("calibration/", StringComparison.Ordinal) && !Path.IsPathRooted(relative))
                {
                    continue;
                }
                var full = Path.IsPathRooted(relative) ? relative : Path.Combine(toolkit.Root, relative);
                if (!JsonUtil.FileExists(full))
                {
                    missing.Add(label);
                }
            }

            return missing;
        }

        public static void CopyIfPresent(JObject source, string key, JObject target)
        {
            var property = source == null ? null : source.Property(key);
            if (property != null)
            {
                target[key] = property.Value.DeepClone();
            }
        }

        public static JArray FilterOperands(JArray operands, string role)
        {
            if (role == null || role.Length == 0)
            {
                return operands == null ? new JArray() : (JArray)operands.DeepClone();
            }
            var filtered = new JArray();
            if (operands != null)
            {
                foreach (var token in operands)
                {
                    var item = token as JObject;
                    if (item != null && item["role"]?.Type == JTokenType.String &&
                        item.Value<string>("role").ToUpperInvariant() == role.ToUpperInvariant())
                    {
                        filtered.Add(item.DeepClone());
                    }
                }
            }
            return filtered;
        }
    }
}
