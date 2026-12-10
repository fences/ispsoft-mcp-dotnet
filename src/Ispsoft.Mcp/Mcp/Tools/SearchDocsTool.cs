using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// search_docs: line-level search across the bundled toolkit documents so a
    /// model can jump to the right section instead of reading whole files.
    /// </summary>
    public static class SearchDocsTool
    {
        private const int DefaultLimit = 20;
        private const int MaxLimit = 100;
        private const int SnippetChars = 240;

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var query = (ToolArgs.StringArg(args, "query") ?? string.Empty).Trim();
            if (query.Length == 0)
            {
                return ToolOutcome.Failure(
                    "search_docs needs a query",
                    "Pass query=\"device range\" or another phrase.",
                    hint: "Matching is case-insensitive and line-based.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var limitArg = ToolArgs.NumberArg(args, "limit");
            var limit = limitArg.HasValue
                ? (int)Math.Min(MaxLimit, Math.Max(1, limitArg.Value))
                : DefaultLimit;

            var matches = new List<JObject>();
            var total = 0;
            var toolkit = state.Toolkit;

            foreach (var relative in DocCatalog.RequiredPaths)
            {
                string full;
                try
                {
                    full = PathGuard.RequireInside(
                        Path.Combine(toolkit.Root, relative.Replace('/', Path.DirectorySeparatorChar)),
                        toolkit.Root);
                }
                catch
                {
                    continue;
                }
                if (!File.Exists(full))
                {
                    continue;
                }

                string[] lines;
                try
                {
                    lines = File.ReadAllLines(full);
                }
                catch
                {
                    continue;
                }

                var section = string.Empty;
                for (var index = 0; index < lines.Length; index++)
                {
                    var line = lines[index];
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("#", StringComparison.Ordinal))
                    {
                        section = trimmed.TrimStart('#').Trim();
                    }
                    if (line.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    total++;
                    if (matches.Count >= limit)
                    {
                        continue;
                    }
                    matches.Add(new JObject
                    {
                        ["doc"] = relative,
                        ["line"] = index + 1,
                        ["section"] = section,
                        ["text"] = Snippet(trimmed)
                    });
                }
            }

            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["query"] = query,
                ["count"] = matches.Count,
                ["totalMatched"] = total,
                ["truncated"] = total > matches.Count,
                ["matches"] = new JArray(matches),
                ["note"] = "Read the section with read_doc name=DOC section=\"SECTION\"."
            };
            return Protocol.TextResult(payload);
        }

        private static string Snippet(string line)
        {
            if (line.Length <= SnippetChars)
            {
                return line;
            }
            return line.Substring(0, SnippetChars) + "…";
        }
    }
}
