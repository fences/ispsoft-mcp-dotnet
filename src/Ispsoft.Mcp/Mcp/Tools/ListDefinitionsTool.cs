using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Model;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>List JSON work definitions (fbs/ and prgs/) with a compact summary.</summary>
    public static class ListDefinitionsTool
    {
        public static McpToolResult Handle(RuntimeState state)
        {
            var groups = new[]
            {
                new { Kind = "fb", Label = "fbs", Dir = state.Toolkit.FbsDir },
                new { Kind = "prg", Label = "prgs", Dir = state.Toolkit.ProgramsDir }
            };

            var definitions = new JArray();
            var lines = new List<string>();
            foreach (var group in groups)
            {
                if (!Directory.Exists(group.Dir))
                {
                    continue;
                }
                try
                {
                    var files = Directory.GetFiles(group.Dir, "*.json", SearchOption.TopDirectoryOnly)
                        .OrderBy(path => path, StringComparer.Ordinal)
                        .ToList();
                    foreach (var file in files)
                    {
                        var name = Path.GetFileNameWithoutExtension(file);
                        var entry = Describe(group.Kind, group.Label, name, file);
                        definitions.Add(entry);
                        lines.Add(SummaryLine(entry));
                    }
                }
                catch
                {
                    // the folder may not exist yet or may be unreadable
                }
            }

            var summary = definitions.Count == 0
                ? "No POU definitions yet"
                : definitions.Count + " definition(s)";
            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["summary"] = summary,
                ["detail"] = definitions.Count == 0 ? "fbs/ and prgs/ are empty." : string.Join("\n", lines),
                ["configuredTargetCpu"] = state.Config.TargetCpu,
                ["definitions"] = definitions
            };
            return Protocol.TextResult(payload);
        }

        private static JObject Describe(string kind, string folder, string name, string file)
        {
            var entry = new JObject
            {
                ["kind"] = kind,
                ["name"] = name,
                ["folder"] = folder,
                ["path"] = file
            };
            try
            {
                var bytes = File.ReadAllBytes(file);
                entry["bytes"] = bytes.Length;
                entry["sha256"] = Hashing.Sha256Hex(bytes);
                var parsed = DefinitionJson.Parse(System.Text.Encoding.UTF8.GetString(bytes));
                entry["parseOk"] = parsed.Ok;
                if (parsed.Definition != null)
                {
                    entry["pouName"] = parsed.Definition.Name ?? name;
                    entry["declaredKind"] = parsed.Definition.Kind ?? string.Empty;
                    entry["variables"] = (parsed.Definition.Variables ?? new List<PouVariable>()).Count;
                    entry["networks"] = (parsed.Definition.Networks ?? new List<PouNetwork>()).Count;
                }
                if (!parsed.Ok)
                {
                    var errors = new JArray();
                    foreach (var issue in parsed.Errors)
                    {
                        errors.Add(issue.ToJson());
                    }
                    entry["errors"] = errors;
                }
            }
            catch (Exception error)
            {
                entry["parseOk"] = false;
                entry["error"] = error.Message;
            }
            return entry;
        }

        private static string SummaryLine(JObject entry)
        {
            var hash = entry.Value<string>("sha256");
            return entry.Value<string>("kind") + "  " + entry.Value<string>("name") +
                   "  (" + entry.Value<string>("folder") + "/" + entry.Value<string>("name") +
                   ".json, " + (entry.Value<int?>("variables") ?? 0) + " var, " +
                   (entry.Value<int?>("networks") ?? 0) + " net, sha256 " +
                   (string.IsNullOrEmpty(hash) ? "unknown" : hash.Substring(0, 12)) + ")";
        }
    }
}
