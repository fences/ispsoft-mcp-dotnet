using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Bundled documentation reader.</summary>
    public static class ReadDocTool
    {
        private const int DocFullLimit = 10000;
        private const int DocSliceDefault = 12000;
        private const int DocSliceMax = 50000;

        private sealed class Section
        {
            public int Level { get; set; }
            public string Title { get; set; }
            public int Start { get; set; }
            public int End { get; set; }
        }

        private static readonly Regex Heading =
            new Regex(@"^(#{1,6})\s+(.+?)\s*$", RegexOptions.CultureInvariant);

        private static readonly Regex Fence =
            new Regex(@"^\s*```", RegexOptions.CultureInvariant);

        private static readonly Regex LeadingHashes =
            new Regex(@"^#+\s*", RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var rawName = ToolArgs.StringArg(args, "name");
            var name = DocCatalog.Normalize(rawName);
            if (name == null)
            {
                return ToolOutcome.Failure(
                    "Unknown document name: \"" + rawName + "\"",
                    "Allowed: " + DocCatalog.AllowedText() + ".\n" +
                    "Valid examples: \"01\", \"22\", \"definition-format\", " +
                    "\"schema/pou-definition.schema.json\", \"AGENTS.md\".",
                    hint: "Use a two-digit number (01-08, 20, 21, 22), an alias, or one of the exact allowed paths.",
                    code: ToolErrorCodes.InvalidArgs)
                    .ToResult();
            }

            string full;
            try
            {
                full = PathGuard.RequireInside(Path.Combine(state.Toolkit.Root, name), state.Toolkit.Root);
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure(
                    "Document path is outside the toolkit: \"" + rawName + "\"",
                    error.Message,
                    code: ToolErrorCodes.PathOutsideWorkspace)
                    .ToResult();
            }

            string text;
            try
            {
                text = File.ReadAllText(full);
            }
            catch (FileNotFoundException)
            {
                return ToolOutcome.Failure(
                    "Document not found: " + name,
                    "The document is allowed but missing from the toolkit snapshot at " +
                    state.Toolkit.Root + ". Reinstall or update content/toolkit.",
                    hint: "Check that the package is complete; do not point read_doc at a missing file.",
                    code: ToolErrorCodes.NotFound)
                    .ToResult();
            }
            catch (DirectoryNotFoundException)
            {
                return ToolOutcome.Failure(
                    "Document not found: " + name,
                    "The toolkit docs directory is missing from " + state.Toolkit.Root +
                    ". Reinstall or update content/toolkit.",
                    hint: "Check that the package is complete; do not point read_doc at a missing file.",
                    code: ToolErrorCodes.NotFound)
                    .ToResult();
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure(
                    "Cannot read " + name + ": " + error.Message,
                    hint: "Check file permissions and toolkit integrity.",
                    code: ToolErrorCodes.ToolFailed)
                    .ToResult();
            }

            var offset = ToolArgs.NumberArg(args, "offset");
            if (offset.HasValue)
            {
                var start = (int)Math.Max(0, Math.Min(Math.Floor(offset.Value), text.Length));
                var limit = ToolArgs.NumberArg(args, "limit");
                var size = (int)Math.Max(1, Math.Min(Math.Floor(limit ?? DocSliceDefault), DocSliceMax));
                var end = (int)Math.Min(text.Length, (double)start + size);
                return ToolOutcome.Success(
                    "Read " + name + " [" + start + ".." + end + "] (" + (end - start) + " chars)",
                    text.Substring(start, end - start)).ToResult();
            }

            var sections = MarkdownSections(text);
            var rawSection = ToolArgs.StringArg(args, "section");
            var query = LeadingHashes.Replace(rawSection.Trim(), string.Empty).ToLowerInvariant();
            if (query.Length > 0)
            {
                var match = sections.FirstOrDefault(section => section.Title.ToLowerInvariant() == query) ??
                            sections.FirstOrDefault(section => section.Title.ToLowerInvariant().Contains(query));
                if (match == null)
                {
                    return ToolOutcome.Failure(
                        "Section \"" + rawSection + "\" not found in " + name,
                        "Available sections:\n" + SectionList(sections),
                        hint: "Call read_doc again with one of the section titles listed above.",
                        code: ToolErrorCodes.NotFound).ToResult();
                }
                var body = text.Substring(match.Start, match.End - match.Start).Trim();
                return ToolOutcome.Success(
                    "Read " + name + " section \"" + match.Title + "\" (" + body.Length + " chars)",
                    body).ToResult();
            }

            if (text.Length <= DocFullLimit)
            {
                return ToolOutcome.Success("Read " + name + " (" + text.Length + " chars)", text).ToResult();
            }

            if (sections.Count == 0)
            {
                var slice = Math.Min(DocSliceDefault, text.Length);
                return ToolOutcome.Success(
                    "Read " + name + " first " + DocSliceDefault + " chars",
                    text.Substring(0, slice) +
                    "\n\n[Document is large; use offset/limit to read another part.]").ToResult();
            }

            var toc = string.Join("\n", new[]
            {
                "# " + name,
                "",
                "Sections:",
                SectionList(sections),
                "",
                "[Large document: call read_doc again with section=\"<title>\" or offset/limit to read one part.]"
            });
            return ToolOutcome.Success(
                "Read " + name + " table of contents (" + sections.Count + " sections, " + text.Length + " chars)",
                toc).ToResult();
        }

        private static List<Section> MarkdownSections(string text)
        {
            var headings = new List<Section>();
            var offset = 0;
            var inFence = false;
            foreach (var line in text.Split('\n'))
            {
                var clean = line.EndsWith("\r", StringComparison.Ordinal)
                    ? line.Substring(0, line.Length - 1)
                    : line;
                if (Fence.IsMatch(clean))
                {
                    inFence = !inFence;
                }
                if (!inFence)
                {
                    var match = Heading.Match(clean);
                    if (match.Success)
                    {
                        headings.Add(new Section
                        {
                            Level = match.Groups[1].Value.Length,
                            Title = match.Groups[2].Value,
                            Start = offset
                        });
                    }
                }
                offset += line.Length + 1;
            }

            for (var index = 0; index < headings.Count; index++)
            {
                var end = text.Length;
                for (var next = index + 1; next < headings.Count; next++)
                {
                    if (headings[next].Level <= headings[index].Level)
                    {
                        end = headings[next].Start;
                        break;
                    }
                }
                headings[index].End = end;
            }
            return headings;
        }

        private static string SectionList(IEnumerable<Section> sections)
        {
            return string.Join("\n", sections.Select(section =>
                new string(' ', 2 * Math.Max(0, section.Level - 1)) + "- " + section.Title));
        }
    }
}
