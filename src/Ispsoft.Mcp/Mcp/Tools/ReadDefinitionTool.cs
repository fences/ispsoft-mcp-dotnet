using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Model;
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
                    "Pass a POU name, or create one first.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var requestedKind = ToolArgs.StringArg(args, "kind").Trim().ToLowerInvariant();
            if (requestedKind.Length > 0 && requestedKind != "fb" && requestedKind != "prg")
            {
                return ToolOutcome.Failure("Invalid POU kind", "Use \"fb\" or \"prg\".",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var located = FindDefinition(state, rawName, requestedKind);
            if (located == null)
            {
                return ToolOutcome.Failure(
                    rawName + ".json does not exist in fbs/ or prgs/",
                    "Use list_definitions to inspect the work definition folders.",
                    hint: "The work store may be empty; prepare a definition first.",
                    code: ToolErrorCodes.NotFound).ToResult();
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
            PouDefinition model = null;
            var parse = DefinitionJson.Parse(raw);
            if (parse.Ok)
            {
                model = parse.Definition;
                text = DefinitionJson.Serialize(model);
            }

            var detailMode = ToolArgs.StringArg(args, "detail").Trim().ToLowerInvariant();
            if (detailMode.Length > 0 && detailMode != "full" && detailMode != "summary")
            {
                return ToolOutcome.Failure(
                    "Invalid detail mode: \"" + detailMode + "\"",
                    "Use detail=\"summary\" for metadata only or detail=\"full\" for the definition text.",
                    hint: "summary omits the JSON text; full (the default) includes it.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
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

            var definitionInfo = new JObject
            {
                ["name"] = rawName,
                ["kind"] = located.Kind,
                ["folder"] = folder,
                ["path"] = located.File,
                ["bytes"] = bytes.Length,
                ["modified"] = modified,
                ["sha256"] = hash,
                ["lines"] = CountLines(text),
                ["totalChars"] = text.Length,
                ["parseOk"] = parse.Ok
            };

            string detail;
            if (detailMode == "summary")
            {
                detail = header;
                definitionInfo["offset"] = 0;
                definitionInfo["returnedChars"] = 0;
                definitionInfo["truncated"] = false;
                if (model != null)
                {
                    definitionInfo["variables"] = (model.Variables ?? new List<PouVariable>()).Count;
                    definitionInfo["networks"] = (model.Networks ?? new List<PouNetwork>()).Count;
                    var titles = new JArray();
                    var networks = model.Networks ?? new List<PouNetwork>();
                    for (var index = 0; index < networks.Count && index < SummaryTitleLimit; index++)
                    {
                        titles.Add(networks[index].Title ?? string.Empty);
                    }
                    definitionInfo["networkTitles"] = titles;
                    definitionInfo["titlesTruncated"] = networks.Count > SummaryTitleLimit;
                }
            }
            else
            {
                var offset = OffsetArg(args);
                var maxChars = MaxCharsArg(args);
                var slice = Slice(text, offset, maxChars, out var truncated);
                detail = header + "\n\n" + slice;
                definitionInfo["offset"] = offset;
                definitionInfo["returnedChars"] = slice.Length;
                definitionInfo["truncated"] = truncated;
                definitionInfo["nextOffset"] = truncated
                    ? (JToken)(offset + slice.Length)
                    : JValue.CreateNull();
            }

            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["summary"] = "Read " + folder + "/" + rawName + ".json (" +
                              CountLines(text) + " lines, " + source + ")",
                ["detail"] = detail,
                ["definition"] = definitionInfo
            };
            return Protocol.TextResult(payload);
        }

        private const int SummaryTitleLimit = 20;

        private static int OffsetArg(JObject args)
        {
            var value = ToolArgs.NumberArg(args, "offset");
            if (!value.HasValue || double.IsNaN(value.Value) || value.Value <= 0)
            {
                return 0;
            }
            return value.Value > int.MaxValue ? int.MaxValue : (int)value.Value;
        }

        private static int MaxCharsArg(JObject args)
        {
            var value = ToolArgs.NumberArg(args, "maxChars");
            if (!value.HasValue || double.IsNaN(value.Value))
            {
                return MaxModelChars;
            }
            return (int)Math.Min(MaxTextLimit, Math.Max(1, value.Value));
        }

        private const int MaxTextLimit = 500000;

        private static string Slice(string text, int offset, int limit, out bool truncated)
        {
            text = text ?? string.Empty;
            if (offset >= text.Length)
            {
                truncated = false;
                return string.Empty;
            }
            var available = text.Length - offset;
            var take = Math.Min(limit, available);
            truncated = take < available;
            return text.Substring(offset, take);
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
