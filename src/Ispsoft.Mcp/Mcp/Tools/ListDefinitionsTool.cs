using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>List JSON work definitions (fbs/ and prgs/).</summary>
    public static class ListDefinitionsTool
    {
        public static McpToolResult Handle(RuntimeState state)
        {
            var groups = new[]
            {
                new { Kind = "fb", Label = "fbs", Dir = state.Toolkit.FbsDir },
                new { Kind = "prg", Label = "prgs", Dir = state.Toolkit.ProgramsDir }
            };

            var lines = new List<string>();
            foreach (var group in groups)
            {
                if (!Directory.Exists(group.Dir))
                {
                    continue;
                }
                try
                {
                    var names = Directory.GetFiles(group.Dir, "*.json", SearchOption.TopDirectoryOnly)
                        .Select(Path.GetFileNameWithoutExtension)
                        .OrderBy(name => name, StringComparer.Ordinal)
                        .ToList();
                    foreach (var name in names)
                    {
                        lines.Add(group.Kind + "  " + name + "  (" + group.Label + "/" + name + ".json)");
                    }
                }
                catch
                {
                    // the folder may not exist yet
                }
            }

            if (lines.Count == 0)
            {
                return ToolOutcome.Success("No POU definitions yet", "fbs/ and prgs/ are empty.").ToResult();
            }
            return ToolOutcome.Success(lines.Count + " definition(s)", string.Join("\n", lines)).ToResult();
        }
    }
}
