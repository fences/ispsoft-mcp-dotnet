using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Packaging;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Decodes an ISPSoft package and returns its text; it never writes a file.
    /// The summary includes the decoded POU properties/variables/networks when
    /// the parser accepts the text.
    /// </summary>
    public static class DecodePackageTool
    {
        private const long MaxPackageBytes = 64L * 1024 * 1024;
        private const int MaxModelChars = 200000;

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var rawPath = ToolArgs.StringArg(args, "path").Trim();
            if (rawPath.Length == 0)
            {
                return ToolOutcome.Failure("decode_package needs a path",
                    "Pass a .FBU/.MPU/.FCU/.CLU path.",
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            var includeText = ToolArgs.BoolArg(args, "includeText", false);
            var config = state.Config;
            var toolkit = state.Toolkit;
            var baseDir = config.WorkspaceRoots != null && config.WorkspaceRoots.Count > 0
                ? config.WorkspaceRoots[0]
                : toolkit.WorkRoot;

            string resolved;
            try
            {
                resolved = ResolveInputPath(rawPath, baseDir);
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure("Cannot resolve path: " + error.Message, rawPath,
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }

            if (!IsReadable(resolved, config, toolkit))
            {
                return ToolOutcome.Failure(
                    "The path is outside the allowed workspace",
                    resolved + "\nSet ISPSOFT_ALLOW_OUTSIDE_READS=1 to allow reads outside the workspace.",
                    "decode_package only reads inside the configured workspace/toolkit roots.",
                    "Move the package into the workspace, or enable ISPSOFT_ALLOW_OUTSIDE_READS=1.",
                    ToolErrorCodes.PathOutsideWorkspace)
                    .ToResult();
            }

            if (Directory.Exists(resolved))
            {
                return ToolOutcome.Failure("decode_package needs a file path", resolved,
                    code: ToolErrorCodes.InvalidArgs).ToResult();
            }
            if (!File.Exists(resolved))
            {
                return ToolOutcome.Failure("Cannot read " + resolved + ": file not found",
                    "Check the path and extension; decode_package needs a package file, not a folder.",
                    hint: "Use an absolute path or a path under ISPSOFT_WORK_ROOT.",
                    code: ToolErrorCodes.NotFound).ToResult();
            }

            try
            {
                var info = new FileInfo(resolved);
                if (info.Length > MaxPackageBytes)
                {
                    return ToolOutcome.Failure(
                        "Package is larger than 64 MB; refusing to load it into memory",
                        "The package exceeds the input cap.",
                        code: ToolErrorCodes.ProjectTooLarge).ToResult();
                }
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure("Cannot read " + resolved + ": " + error.Message).ToResult();
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(resolved);
            }
            catch (Exception error)
            {
                return ToolOutcome.Failure("Cannot read " + resolved + ": " + error.Message).ToResult();
            }

            try
            {
                var decoded = PackageDecoder.Decode(bytes);
                var summary = "Decoded " + Path.GetFileName(resolved) + " (" +
                              decoded.UncompressedSize.ToString(CultureInfo.InvariantCulture) + " bytes)";

                var detail = string.Join("\n", new List<string>
                {
                    "Entry: " + decoded.EntryName,
                    "PLC model code (header 0x10): " +
                    (decoded.PlcModel.HasValue
                        ? decoded.PlcModel.Value.ToString(CultureInfo.InvariantCulture)
                        : "unknown"),
                    "Sizes: compressed " + decoded.CompressedSize.ToString(CultureInfo.InvariantCulture) +
                    ", uncompressed " + decoded.UncompressedSize.ToString(CultureInfo.InvariantCulture),
                    "Encrypted: " + (decoded.Encrypted ? "true" : "false"),
                    "ZIP offset: " + decoded.ZipOffset.ToString(CultureInfo.InvariantCulture)
                });

                detail += BuildPouSummary(decoded.Text);

                if (includeText)
                {
                    detail += "\n\n--- decoded text ---\n" + SliceText(decoded.Text, MaxModelChars);
                }

                return ToolOutcome.Success(summary, detail).ToResult();
            }
            catch (PackageDecodeException error)
            {
                return Protocol.ErrorResult(error.Code, error.Message, error.Detail);
            }
            catch (Exception error)
            {
                Log.Error("decode_package failed", error);
                return ToolOutcome.Failure(
                    "Tool decode_package failed", error.Message).ToResult();
            }
        }

        private static string BuildPouSummary(string text)
        {
            ParsedPou pou;
            try
            {
                pou = PouParser.Parse(text);
            }
            catch (PouParseException error)
            {
                return "\n\nPOU summary: unavailable (" + error.Code + ")";
            }
            catch (Exception)
            {
                return "\n\nPOU summary: unavailable";
            }

            var lines = new List<string>
            {
                "POU: " + (string.IsNullOrEmpty(pou.Name) ? "(unnamed)" : pou.Name) +
                " (" + pou.Variables.Count + " variable(s), " + pou.Networks.Count + " network(s))"
            };

            if (pou.Properties.Count > 0)
            {
                var properties = new List<string>();
                foreach (var pair in pou.Properties)
                {
                    if (properties.Count >= 8)
                    {
                        break;
                    }
                    properties.Add(pair.Key + "=" + pair.Value);
                }
                lines.Add("POU properties: " + string.Join(", ", properties));
            }

            if (pou.Variables.Count > 0)
            {
                var scopes = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var variable in pou.Variables)
                {
                    var scope = string.IsNullOrEmpty(variable.Scope) ? "(none)" : variable.Scope;
                    scopes.TryGetValue(scope, out var count);
                    scopes[scope] = count + 1;
                }
                var parts = new List<string>();
                foreach (var pair in scopes)
                {
                    parts.Add(pair.Key + " " + pair.Value.ToString(CultureInfo.InvariantCulture));
                }
                lines.Add("Variable scopes: " + string.Join(", ", parts));
            }

            return "\n\nPOU summary:\n" + string.Join("\n", lines);
        }

        private static bool IsReadable(string file, McpConfig config, Toolkit toolkit)
        {
            if (config.WorkspaceRoots != null)
            {
                foreach (var root in config.WorkspaceRoots)
                {
                    if (!string.IsNullOrEmpty(root) && PathGuard.IsInside(file, root))
                    {
                        return true;
                    }
                }
            }
            if (PathGuard.IsInside(file, toolkit.Root) || PathGuard.IsInside(file, toolkit.WorkRoot))
            {
                return true;
            }
            return config.AllowOutsideReads;
        }

        private static string ResolveInputPath(string raw, string baseDir)
        {
            var value = (raw ?? string.Empty).Trim();
            if (value.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    value = new Uri(value).LocalPath;
                }
                catch
                {
                    // Keep the raw value; the caller reports a normal file error.
                }
            }

            value = StripQuotes(value);

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (value == "~")
            {
                value = home;
            }
            else if (value.StartsWith("~/", StringComparison.Ordinal) ||
                     value.StartsWith("~\\", StringComparison.Ordinal))
            {
                value = Path.Combine(home, value.Substring(2));
            }

            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(baseDir, value));
        }

        private static string StripQuotes(string value)
        {
            if (value.Length >= 2)
            {
                var first = value[0];
                var last = value[value.Length - 1];
                if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
                {
                    return value.Substring(1, value.Length - 2);
                }
            }
            return value;
        }

        private static string SliceText(string text, int max)
        {
            if (text == null || text.Length <= max)
            {
                return text ?? string.Empty;
            }
            return text.Substring(0, max);
        }
    }
}
