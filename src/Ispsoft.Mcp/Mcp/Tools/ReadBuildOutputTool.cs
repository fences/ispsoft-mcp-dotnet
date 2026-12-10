using System;
using System.IO;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Core.Packaging;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Read &lt;output&gt;/&lt;NAME&gt;.src.txt or a plan's staging output.
    /// </summary>
    public static class ReadBuildOutputTool
    {
        private const int MaxModelChars = 200000;

        private static readonly Regex NamePattern =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,30}$", RegexOptions.CultureInvariant);

        private static readonly Regex PlanIdPattern =
            new Regex(@"^[A-Za-z0-9_-]{1,80}$", RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var planId = ToolArgs.StringArg(args, "planId").Trim();
            string directory;
            if (planId.Length > 0)
            {
                if (!PlanIdPattern.IsMatch(planId))
                {
                    return ToolOutcome.Failure("Invalid planId",
                        "planId must be a path-safe plan identifier.",
                        code: ToolErrorCodes.InvalidArgs).ToResult();
                }
                directory = Path.Combine(state.Config.StagingRoot, planId);
                try
                {
                    directory = PathGuard.RequireInside(directory, state.Config.StagingRoot);
                }
                catch (Exception error)
                {
                    return ToolOutcome.Failure("Invalid plan staging path", error.Message,
                        code: ToolErrorCodes.PathOutsideWorkspace).ToResult();
                }
            }
            else
            {
                directory = state.Config.OutputDir;
            }

            var name = ToolArgs.StringArg(args, "name").Trim();
            if (name.Length == 0)
            {
                return ToolOutcome.Failure("No build output to read",
                    "Pass a POU name, or build one first.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }
            if (!NamePattern.IsMatch(name))
            {
                return ToolOutcome.Failure("Invalid POU name", "Use a POU identifier.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            string file;
            try
            {
                file = PathGuard.RequireInside(
                    Path.Combine(directory, name + ".src.txt"),
                    directory);
            }
                catch (Exception error)
                {
                    return ToolOutcome.Failure("Invalid build output path", error.Message,
                        code: ToolErrorCodes.PathOutsideWorkspace).ToResult();
                }

            if (!File.Exists(file))
            {
                return ToolOutcome.Failure(
                    Path.GetFileName(file) + " does not exist in " + directory,
                    "Build the POU first, or pass a different name.",
                    planId.Length > 0
                        ? "The plan staging folder has no generated source of that name."
                        : "The final output folder has not received that source yet.",
                    planId.Length > 0
                        ? "Call build_plan for this planId, then read again."
                        : "Run prepare_plan -> build_plan -> deliver_plan, then read the output.",
                    ToolErrorCodes.NotFound).ToResult();
            }

            string text;
            try
            {
                text = Cp1252.Decode(File.ReadAllBytes(file));
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure("Cannot read " + file + ": " + error.Message).ToResult();
            }

            var detail = text.Length > MaxModelChars ? text.Substring(0, MaxModelChars) : text;
            return ToolOutcome.Success(
                "Read " + Path.GetFileName(file) + " (" + CountLines(text) + " lines)",
                detail).ToResult();
        }

        private static int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }
            var lines = 1;
            for (var index = 0; index < text.Length; index++)
            {
                if (text[index] == '\n')
                {
                    lines++;
                }
            }
            return lines;
        }
    }
}
