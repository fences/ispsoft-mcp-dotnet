using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// decode_isp: read an unprotected Delta ISPSoft .isp/.bak project,
    /// decompress its raw DEFLATE source, and return the project properties and
    /// POU inventory. It never writes a file and never spawns a process.
    /// </summary>
    public static class DecodeIspTool
    {
        private const long MaxProjectBytes = 64L * 1024 * 1024;
        private const int DefaultTextLimit = 200000;
        private const int MaxTextLimit = 500000;

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var rawPath = ToolArgs.StringArg(args, "path").Trim();
            if (rawPath.Length == 0)
            {
                return ToolOutcome.Failure("decode_isp needs a path",
                    "Pass a .isp/.bak path.", code: ToolErrorCodes.InvalidArgs).ToResult();
            }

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
                return Protocol.ErrorResult(ToolErrorCodes.InvalidArgs,
                    "Cannot resolve path: " + error.Message, rawPath,
                    "Pass an absolute path, a path under ISPSOFT_WORK_ROOT, or a file:/// URI.");
            }

            if (!IsReadable(resolved, config, toolkit))
            {
                return Protocol.ErrorResult(ToolErrorCodes.PathOutsideWorkspace,
                    "The path is outside the allowed workspace",
                    resolved + "\nSet ISPSOFT_ALLOW_OUTSIDE_READS=1 to allow reads outside the workspace.",
                    "decode_isp only reads inside the configured workspace/toolkit roots by default.",
                    "Move the .isp into the workspace, or enable ISPSOFT_ALLOW_OUTSIDE_READS=1.");
            }
            if (Directory.Exists(resolved))
            {
                return Protocol.ErrorResult(ToolErrorCodes.InvalidArgs,
                    "decode_isp needs a .isp file, not a directory", resolved);
            }
            if (!File.Exists(resolved))
            {
                return Protocol.ErrorResult(ToolErrorCodes.NotFound,
                    "Cannot read " + resolved + ": file not found", null,
                    "The path does not point at an existing .isp/.bak file.",
                    "Check the path, or pass a path under ISPSOFT_WORK_ROOT.");
            }
            try
            {
                var info = new FileInfo(resolved);
                if (info.Length > MaxProjectBytes)
                {
                    return Protocol.ErrorResult(ToolErrorCodes.ProjectTooLarge,
                        "The .isp file is larger than 64 MB; refusing to load it into memory.");
                }
            }
            catch (Exception error)
            {
                return Protocol.ErrorResult(ToolErrorCodes.ToolFailed,
                    "Cannot read " + resolved + ": " + error.Message);
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(resolved);
            }
            catch (Exception error)
            {
                return Protocol.ErrorResult(ToolErrorCodes.ToolFailed,
                    "Cannot read " + resolved + ": " + error.Message);
            }

            IspProject project;
            try
            {
                var maxUncompressed = config.MaxIspUncompressedBytes <= 0 ||
                                      config.MaxIspUncompressedBytes > int.MaxValue
                    ? 0
                    : (int)config.MaxIspUncompressedBytes;
                project = IspProjectDecoder.Decode(bytes, maxUncompressed);
            }
            catch (IspDecodeException error)
            {
                return Protocol.ErrorResult(error.Code, error.Message, error.Detail,
                    "The .isp may be protected, locked by an open ISPSoft session, or from an unsupported version.",
                    "Close ISPSoft, confirm the project is unprotected, and try again.");
            }
            catch (Exception error)
            {
                return Protocol.ErrorResult("isp-decode-failed",
                    "The .isp project could not be decoded.", error.Message);
            }

            return BuildResult(resolved, project, args);
        }

        private static McpToolResult BuildResult(string path, IspProject project, JObject args)
        {
            var programCount = 0;
            var fbCount = 0;
            foreach (var pou in project.Pous)
            {
                if (pou.Type == "program") programCount++;
                else if (pou.Type == "fb") fbCount++;
            }

            var summary = "Decoded " + Path.GetFileName(path) + ": " +
                          programCount.ToString(CultureInfo.InvariantCulture) + " program(s), " +
                          fbCount.ToString(CultureInfo.InvariantCulture) + " FB(s), " +
                          project.UncompressedSize.ToString(CultureInfo.InvariantCulture) + " source bytes";

            var payload = new JObject
            {
                ["ok"] = true,
                ["code"] = "ok",
                ["summary"] = summary,
                ["project"] = ProjectJson(path, project, programCount, fbCount),
                ["detail"] = DetailText(path, project, programCount, fbCount)
            };

            var requestedPou = ToolArgs.StringArg(args, "pou").Trim();
            var limit = LimitArg(args);
            var offset = OffsetArg(args);

            var pousOffset = OffsetArg(args, "pousOffset");
            var pousLimit = LimitArg(args, "pousLimit", DefaultPousLimit, MaxPousLimit);
            var pous = new JArray();
            var pousEnd = Math.Min(project.Pous.Count, pousOffset + pousLimit);
            for (var index = pousOffset; index < pousEnd; index++)
            {
                pous.Add(PouSummaryJson(project.Pous[index]));
            }
            payload["pous"] = pous;
            payload["pouTotal"] = project.Pous.Count;
            payload["pousOffset"] = pousOffset;
            payload["pousReturned"] = pous.Count;
            payload["pousTruncated"] = pousEnd < project.Pous.Count;
            payload["pousNextOffset"] = pousEnd < project.Pous.Count
                ? (JToken)pousEnd
                : JValue.CreateNull();

            if (requestedPou.Length > 0)
            {
                IspPouInfo selected = null;
                foreach (var pou in project.Pous)
                {
                    if (string.Equals(pou.Name, requestedPou, StringComparison.OrdinalIgnoreCase))
                    {
                        selected = pou;
                        break;
                    }
                }
                if (selected == null)
                {
                    return ToolOutcome.Failure(
                        "No POU named " + requestedPou,
                        "Known POUs: " + string.Join(", ", Names(project)),
                        "POU names are case-insensitive but must match P_Name.",
                        "Call decode_isp without pou to list the project POUs.").ToResult();
                }

                var pouText = project.PouSource(selected);
                var source = Slice(pouText, offset, limit, out var truncated);
                payload["pou"] = new JObject
                {
                    ["name"] = selected.Name,
                    ["type"] = selected.Type,
                    ["typeCode"] = selected.TypeCode,
                    ["language"] = selected.Language.HasValue
                        ? (JToken)selected.Language.Value
                        : JValue.CreateNull(),
                    ["networks"] = selected.NetworkCount,
                    ["sourceLength"] = pouText.Length,
                    ["source"] = source,
                    ["offset"] = offset,
                    ["returnedChars"] = source.Length,
                    ["truncated"] = truncated,
                    ["nextOffset"] = truncated ? offset + source.Length : (JToken)JValue.CreateNull()
                };
            }
            else if (ToolArgs.BoolArg(args, "includeText"))
            {
                var text = Slice(project.SourceText, offset, limit, out var truncated);
                payload["source"] = text;
                payload["offset"] = offset;
                payload["totalChars"] = project.SourceText.Length;
                payload["returnedChars"] = text.Length;
                payload["truncated"] = truncated;
                payload["nextOffset"] = truncated ? offset + text.Length : (JToken)JValue.CreateNull();
            }

            return Protocol.TextResult(payload, false);
        }

        private static JObject ProjectJson(string path, IspProject project, int programs, int fbs)
        {
            var name = Property(project, "Prj_Name");
            if (string.IsNullOrEmpty(name))
            {
                name = Property(project, "Prj_DevLabel");
            }
            if (string.IsNullOrEmpty(name))
            {
                name = Path.GetFileNameWithoutExtension(path);
            }

            return new JObject
            {
                ["name"] = name,
                ["file"] = Path.GetFileName(path),
                ["plcType"] = project.PlcType,
                ["plcFamily"] = project.PlcFamily != null
                    ? (JToken)project.PlcFamily
                    : JValue.CreateNull(),
                ["ispSoftVersion"] = project.IspSoftVersion != null
                    ? (JToken)project.IspSoftVersion
                    : JValue.CreateNull(),
                ["codePage"] = project.CodePage,
                ["layout"] = project.Layout,
                ["sourceBytes"] = project.UncompressedSize,
                ["pouCount"] = project.Pous.Count,
                ["programCount"] = programs,
                ["fbCount"] = fbs,
                ["versionForSave"] = PropertyJson(project, "VERSION_FORSAVE")
            };
        }

        private static string DetailText(string path, IspProject project, int programs, int fbs)
        {
            var lines = new List<string>
            {
                "File: " + path,
                "Project: " + (Property(project, "Prj_Name") ?? Property(project, "Prj_DevLabel") ?? "(unnamed)"),
                "PLC family: " + (project.PlcFamily ?? "unknown") +
                " (plc_type 0x" + project.PlcType.ToString("X", CultureInfo.InvariantCulture) + ")",
                "ISPSoft: " + (project.IspSoftVersion ?? "unknown"),
                "Code page: " + project.CodePage.ToString(CultureInfo.InvariantCulture) +
                " | layout: " + project.Layout,
                "Source: " + project.UncompressedSize.ToString(CultureInfo.InvariantCulture) +
                " bytes | " + programs.ToString(CultureInfo.InvariantCulture) + " program(s), " +
                fbs.ToString(CultureInfo.InvariantCulture) + " FB(s)",
                // The POU inventory is returned once, in the "pous" array. Do not
                // repeat it here: the old duplicate list doubled the payload.
                "POUs are listed in the \"pous\" array."
            };
            return string.Join("\n", lines);
        }

        private static JObject PouSummaryJson(IspPouInfo pou)
        {
            return new JObject
            {
                ["name"] = pou.Name,
                ["type"] = pou.Type,
                ["typeCode"] = pou.TypeCode,
                ["language"] = pou.Language.HasValue ? (JToken)pou.Language.Value : JValue.CreateNull(),
                ["networks"] = pou.NetworkCount,
                ["sourceLength"] = pou.SourceLength
            };
        }

        private static List<string> Names(IspProject project)
        {
            var names = new List<string>();
            foreach (var pou in project.Pous)
            {
                names.Add(pou.Name);
            }
            return names;
        }

        private static string Property(IspProject project, string key)
        {
            return project.Properties.TryGetValue(key, out var value) ? value : null;
        }

        private static JToken PropertyJson(IspProject project, string key)
        {
            var value = Property(project, key);
            return value != null ? (JToken)value : JValue.CreateNull();
        }

        private const int DefaultPousLimit = 200;
        private const int MaxPousLimit = 5000;

        private static int OffsetArg(JObject args)
        {
            return OffsetArg(args, "offset");
        }

        private static int OffsetArg(JObject args, string key)
        {
            var value = ToolArgs.NumberArg(args, key);
            if (!value.HasValue || double.IsNaN(value.Value) || value.Value <= 0)
            {
                return 0;
            }
            return value.Value > int.MaxValue ? int.MaxValue : (int)value.Value;
        }

        private static int LimitArg(JObject args)
        {
            return LimitArg(args, "limit", DefaultTextLimit, MaxTextLimit);
        }

        private static int LimitArg(JObject args, string key, int fallback, int max)
        {
            var value = ToolArgs.NumberArg(args, key);
            if (!value.HasValue || double.IsNaN(value.Value))
            {
                return fallback;
            }
            return (int)Math.Min(max, Math.Max(1, value.Value));
        }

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
    }
}
