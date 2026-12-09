using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Read an existing fbs/&lt;NAME&gt;.json or prgs/&lt;NAME&gt;.json definition with
    /// provenance. Read-only; it never builds or writes.
    /// </summary>
    public static class ReadDefinitionTool
    {
        private const int MaxModelChars = 200000;

        private static readonly Regex NamePattern =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,30}$", RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var rawName = ToolArgs.StringArg(args, "name").Trim();
            if (rawName.Length == 0)
            {
                return ToolOutcome.Failure("No definition to read",
                    "Pass a POU name, or create one first.").ToResult();
            }

            var requestedKind = ToolArgs.StringArg(args, "kind").Trim().ToLowerInvariant();
            if (requestedKind.Length > 0 && requestedKind != "fb" && requestedKind != "prg")
            {
                return ToolOutcome.Failure("Invalid POU kind", "Use \"fb\" or \"prg\".").ToResult();
            }

            var located = FindDefinition(state, rawName, requestedKind);
            if (located == null)
            {
                return ToolOutcome.Failure(
                    rawName + ".json does not exist in fbs/ or prgs/",
                    "Use list_definitions to inspect the work definition folders.").ToResult();
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(located.File);
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure("Cannot read " + located.File + ": " + error.Message).ToResult();
            }

            var raw = Encoding.UTF8.GetString(bytes);
            var modified = "unknown";
            try
            {
                modified = File.GetLastWriteTimeUtc(located.File).ToString("o");
            }
            catch
            {
                // keep the fallback
            }

            string hash;
            using (var sha = SHA256.Create())
            {
                hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
            }

            var text = raw;
            var parse = DefinitionJson.Parse(raw);
            if (parse.Ok)
            {
                text = DefinitionJson.Serialize(parse.Definition);
            }

            var folder = located.Kind == "prg" ? "prgs" : "fbs";
            var source = "library";
            var header = string.Join("\n", new[]
            {
                "Source: " + source,
                "Definition: " + folder + "/" + rawName + ".json",
                "Path: " + located.File,
                "Modified: " + modified,
                "SHA-256: " + hash,
                "Warning: this is a shared-library reference. It is not the user's project POU unless they approved this read."
            });
            var detail = (header + "\n\n" + text).Length > MaxModelChars
                ? (header + "\n\n" + text).Substring(0, MaxModelChars)
                : header + "\n\n" + text;
            var summary = "Read " + folder + "/" + rawName + ".json (" +
                          CountLines(text) + " lines, " + source + ")";
            return ToolOutcome.Success(summary, detail).ToResult();
        }

        private sealed class LocatedDefinition
        {
            public string Kind { get; set; }
            public string File { get; set; }
        }

        private static LocatedDefinition FindDefinition(
            RuntimeState state,
            string name,
            string requestedKind)
        {
            if (!NamePattern.IsMatch(name))
            {
                return null;
            }

            if (requestedKind == "fb" || requestedKind == "prg")
            {
                var file = Path.Combine(
                    requestedKind == "prg" ? state.Toolkit.ProgramsDir : state.Toolkit.FbsDir,
                    name + ".json");
                return File.Exists(file) ? new LocatedDefinition { Kind = requestedKind, File = file } : null;
            }

            var program = Path.Combine(state.Toolkit.ProgramsDir, name + ".json");
            if (File.Exists(program))
            {
                return new LocatedDefinition { Kind = "prg", File = program };
            }
            var functionBlock = Path.Combine(state.Toolkit.FbsDir, name + ".json");
            if (File.Exists(functionBlock))
            {
                return new LocatedDefinition { Kind = "fb", File = functionBlock };
            }
            return null;
        }

        private static int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }
            var lines = 1;
            foreach (var ch in text)
            {
                if (ch == '\n')
                {
                    lines++;
                }
            }
            return lines;
        }
    }
}
