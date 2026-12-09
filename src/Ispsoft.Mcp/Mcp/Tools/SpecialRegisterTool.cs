using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Special-register lookup tool.</summary>
    public static class SpecialRegisterTool
    {
        private sealed class ChmMatch
        {
            public SpecialRegisterEntry Entry { get; set; }
            public string Applies { get; set; }
        }

        private static readonly Regex M8Pattern =
            new Regex(@"^M8\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var query = ToolArgs.StringArg(args, "query").Trim();
            if (query.Length == 0)
            {
                return ToolOutcome.Failure(
                    "special_register requires an address or name",
                    "Pass a special M/D address or a name such as RTC or 100ms clock. " +
                    "Examples: M1000, M1012, D1000, RTC.",
                    hint: "Use a documented special-register address; do not pass an empty query.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var index = state.SpecialRegisters();
            var map = state.SpecialRegisterMap();
            var models = state.PlcModels();
            if (index == null && map == null)
            {
                return ToolOutcome.Failure(
                    "Special-register data is missing from the toolkit",
                    "Expected catalog/special-registers.json and catalog/special-register-map.json under " +
                    state.Toolkit.Root + ". Reinstall or update content/toolkit.",
                    hint: "Run --doctor to verify the toolkit snapshot.",
                    code: ToolErrorCodes.ToolkitMissing).ToResult();
            }

            var targetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu"));
            var target = PlcModels.ResolveTarget(models, targetCpu);

            var targetDetail = new JObject
            {
                ["input"] = target.Input,
                ["kind"] = target.Kind
            };
            if (target.Key != null)
            {
                targetDetail["model"] = target.Key;
            }
            if (target.Group != null)
            {
                targetDetail["group"] = target.Group;
            }

            var isAddress = SpecialRegisterMapLogic.ParseAddress(query) != null;
            var curated = new List<SpecialRegisterMapMatch>();
            if (map != null)
            {
                if (isAddress)
                {
                    curated = SpecialRegisterMapLogic.FindEntries(map, query, target);
                }
                else
                {
                    var upper = query.ToUpperInvariant();
                    foreach (var entry in map.Entries)
                    {
                        var text = ((entry.Group ?? string.Empty) + " " + (entry.Function ?? string.Empty) + " " +
                                    (entry.Notes ?? string.Empty)).ToUpperInvariant();
                        if (!text.Contains(upper))
                        {
                            continue;
                        }
                        curated.Add(new SpecialRegisterMapMatch
                        {
                            Entry = entry,
                            Match = SpecialRegisterMapLogic.ScopeMatch(entry.AppliesTo ?? map.DefaultScope, target)
                        });
                    }
                }
            }

            var chm = index != null ? SpecialRegisters.Find(index, query) : new List<SpecialRegisterEntry>();
            var chmMatches = new List<ChmMatch>();
            foreach (var entry in chm)
            {
                var applies = "unknown";
                if (target.Kind == "model" || target.Kind == "group")
                {
                    if (entry.Models == null || entry.Models.Count == 0)
                    {
                        applies = "unknown";
                    }
                    else
                    {
                        applies = entry.Models.Any(model => target.Aliases.Contains(model.ToUpperInvariant()))
                            ? "yes"
                            : "no";
                    }
                }
                chmMatches.Add(new ChmMatch { Entry = entry, Applies = applies });
            }

            if (curated.Count == 0 && chmMatches.Count == 0)
            {
                var suggestions = new JArray();
                if (map != null)
                {
                    foreach (var entry in map.Entries.Where(entry => entry.Group == "Internal Clock Pulse"))
                    {
                        var suggestion = new JObject
                        {
                            ["addresses"] = entry.Addresses,
                            ["function"] = entry.Function
                        };
                        var timing = SpecialRegisterMapLogic.FormatTiming(entry.TimingMs);
                        if (timing != null)
                        {
                            suggestion["timing"] = timing;
                        }
                        suggestions.Add(suggestion);
                    }
                }

                var message = M8Pattern.IsMatch(query)
                    ? query +
                      " is not a documented special register for the target CPU. The ES2/EX2/SS2/SA2/SX2/SE clock pulses are M1011 (10 ms), M1012 (100 ms), M1013 (1 s) and M1014 (1 min)."
                    : "No curated or CHM entry matched \"" + query +
                      "\". Do not use an invented address; ask the user or use a documented device.";
                var detail = new JObject
                {
                    ["target"] = targetDetail,
                    ["query"] = query,
                    ["message"] = message,
                    ["suggestions"] = suggestions
                };
                return ToolOutcome.Failure(
                    "No special register matched \"" + query + "\"",
                    detail.ToString(Formatting.Indented),
                    hint: "Do not use an invented address; ask the user or use a documented device.",
                    code: ToolErrorCodes.NotFound).ToResult();
            }

            var leadMatch = curated.FirstOrDefault(match => !SpecialRegisterMapLogic.IsSpecialAreaEntry(match.Entry));
            var lead = leadMatch?.Entry;
            var leadTiming = SpecialRegisterMapLogic.FormatTiming(lead?.TimingMs);

            if (lead == null && chmMatches.Count == 0)
            {
                var area = curated.FirstOrDefault()?.Entry;
                var message = area != null
                    ? query + " is inside " + area.Addresses + " (" + area.Function +
                      ") but has no specific curated or CHM entry. Verify it against the target manual before relying on it."
                    : "No specific curated or CHM entry matched \"" + query + "\".";

                var matches = new JArray();
                foreach (var match in curated)
                {
                    var item = new JObject
                    {
                        ["source"] = "curated-2018-pdf",
                        ["addresses"] = match.Entry.Addresses,
                        ["group"] = match.Entry.Group,
                        ["function"] = match.Entry.Function,
                        ["scope"] = match.Match
                    };
                    if (match.Entry.Source != null)
                    {
                        item["source_page"] = match.Entry.Source.Page;
                    }
                    matches.Add(item);
                }

                var detail = new JObject
                {
                    ["target"] = targetDetail,
                    ["query"] = query,
                    ["message"] = message,
                    ["matches"] = matches
                };
                var areaSummary = area != null
                    ? "No specific description for \"" + query + "\"; only area " + area.Addresses + " matched"
                    : "No specific description for \"" + query + "\"";
                return ToolOutcome.Failure(
                    areaSummary,
                    detail.ToString(Formatting.Indented),
                    hint: "Verify the address in the target manual; do not assume a specific function.",
                    code: ToolErrorCodes.NotFound).ToResult();
            }

            var allMatches = new JArray();
            foreach (var match in curated)
            {
                var item = new JObject
                {
                    ["source"] = "curated-2018-pdf",
                    ["addresses"] = match.Entry.Addresses,
                    ["group"] = match.Entry.Group,
                    ["function"] = match.Entry.Function
                };
                var timing = SpecialRegisterMapLogic.FormatTiming(match.Entry.TimingMs);
                if (timing != null)
                {
                    item["timing"] = timing;
                }
                item["scope"] = match.Match;
                item["applies_to"] = ScopeToJson(match.Entry.AppliesTo ?? map.DefaultScope);
                if (match.Entry.Source != null)
                {
                    item["source_page"] = match.Entry.Source.Page;
                    if (match.Entry.Source.Section != null)
                    {
                        item["source_section"] = match.Entry.Source.Section;
                    }
                }
                if (match.Entry.Confidence != null)
                {
                    item["confidence"] = match.Entry.Confidence;
                }
                if (match.Entry.Notes != null)
                {
                    item["notes"] = match.Entry.Notes;
                }
                allMatches.Add(item);
            }

            foreach (var match in chmMatches)
            {
                var item = new JObject
                {
                    ["source"] = "chm",
                    ["addresses"] = match.Entry.Addresses,
                    ["group"] = match.Entry.Group,
                    ["models"] = JArray.FromObject(match.Entry.Models ?? new List<string>()),
                    ["applies"] = match.Applies
                };
                if (match.Entry.HelpPage != null)
                {
                    item["page"] = match.Entry.HelpPage;
                }
                if (match.Entry.Summary != null)
                {
                    item["summary"] = match.Entry.Summary;
                }
                allMatches.Add(item);
            }

            var resultDetail = new JObject
            {
                ["target"] = targetDetail,
                ["matches"] = allMatches,
                ["fb_rule"] =
                    "Special registers are global devices. They are not allowed inside a reusable Function Block; read the value in the calling program and pass it as a VAR_INPUT."
            };

            var summary = lead != null
                ? lead.Addresses + " — " + lead.Function + (leadTiming != null ? " (" + leadTiming + ")" : string.Empty)
                : "Special register lookup: " + string.Join(", ", chmMatches.Select(match => match.Entry.Addresses));

            return ToolOutcome.Success(summary, resultDetail.ToString(Formatting.Indented)).ToResult();
        }

        private static JObject ScopeToJson(SpecialRegisterMapScope scope)
        {
            var result = new JObject
            {
                ["groups"] = JArray.FromObject(scope?.Groups ?? new List<string>()),
                ["models"] = JArray.FromObject(scope?.Models ?? new List<string>())
            };
            if (scope?.Notes != null)
            {
                result["notes"] = scope.Notes;
            }
            return result;
        }
    }
}
