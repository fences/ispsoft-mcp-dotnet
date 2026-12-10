using System;
using System.Collections.Generic;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// search_catalog: find instructions by name substring without returning the
    /// whole catalog index. Read-only and catalog-driven; it never invents values.
    /// </summary>
    public static class SearchCatalogTool
    {
        private const int DefaultLimit = 20;
        private const int MaxLimit = 100;

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var query = (ToolArgs.StringArg(args, "query") ?? string.Empty).Trim();
            if (query.Length == 0)
            {
                return ToolOutcome.Failure(
                    "search_catalog needs a query",
                    "Pass query=\"MOV\" or a fragment such as \"CMP\".",
                    hint: "The query matches instruction mnemonics case-insensitively.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var status = (ToolArgs.StringArg(args, "status") ?? string.Empty).Trim().ToLowerInvariant();
            if (status.Length > 0 && status != "verified" && status != "documented")
            {
                return ToolOutcome.Failure(
                    "Invalid status filter: \"" + status + "\"",
                    "Use status=\"verified\", status=\"documented\", or omit it.",
                    hint: "verified returns catalog entries with status=verified; documented returns documented-only instructions.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var limitArg = ToolArgs.NumberArg(args, "limit");
            var limit = limitArg.HasValue
                ? (int)Math.Min(MaxLimit, Math.Max(1, limitArg.Value))
                : DefaultLimit;

            var catalog = state.Catalog();
            var documented = state.DocumentedInstructions();
            var families = state.InstructionFamilies();
            var models = state.PlcModels();
            var targetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu"));
            var columns = InstructionFamilyParser.ResolveColumns(models, targetCpu).Columns;

            var matches = new List<JObject>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var instructions = ToolData.CatalogInstructions(catalog);

            if (instructions != null && status != "documented")
            {
                foreach (var property in instructions.Properties())
                {
                    var name = property.Name;
                    if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    var entry = property.Value as JObject;
                    var verified = ToolData.IsVerified(entry);
                    if (status == "verified" && !verified)
                    {
                        continue;
                    }
                    seen.Add(name);
                    matches.Add(Entry(name, "catalog", entry?["api_num"], verified ? "verified" : "unverified",
                        columns.Count > 0 ? InstructionFamilyParser.Check(families, name, columns).Status : "unresolved"));
                }
            }

            var documentedInstructions = documented?["instructions"] as JObject;
            if (documentedInstructions != null && status != "verified")
            {
                foreach (var property in documentedInstructions.Properties())
                {
                    var name = property.Name;
                    if (seen.Contains(name) || name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    var entry = property.Value as JObject;
                    seen.Add(name);
                    matches.Add(Entry(name, "documented", entry?["delta_api"], "documented-only", "unresolved"));
                }
            }

            if (status.Length == 0 || status == "documented")
            {
                foreach (var element in ToolData.Elements)
                {
                    if (element.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    matches.Add(new JObject
                    {
                        ["name"] = element.Name,
                        ["source"] = "element",
                        ["nodeType"] = element.Type,
                        ["wrapper"] = element.Wrapper,
                        ["status"] = "element",
                        ["family"] = "n/a"
                    });
                }
            }

            var ordered = matches
                .OrderBy(item => (string)item["name"], StringComparer.Ordinal)
                .ToList();
            var page = ordered.Take(limit).ToList();
            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["query"] = query,
                ["targetCpu"] = targetCpu,
                ["count"] = page.Count,
                ["totalMatched"] = ordered.Count,
                ["truncated"] = ordered.Count > page.Count,
                ["matches"] = new JArray(page),
                ["note"] = "Call catalog instruction=NAME for the full entry (operands, family, constraints)."
            };
            var summary = "search_catalog \"" + query + "\": " + page.Count + "/" + ordered.Count + " match(es)";
            return Protocol.TextResult(payload, false, null);
        }

        private static JObject Entry(string name, string source, JToken api, string status, string family)
        {
            var item = new JObject
            {
                ["name"] = name,
                ["source"] = source,
                ["status"] = status,
                ["family"] = family
            };
            if (api != null && api.Type != JTokenType.Null)
            {
                item["api"] = api.DeepClone();
            }
            if (family == "unsupported" || family == "partial")
            {
                item["familyBlocked"] = true;
            }
            return item;
        }
    }
}
