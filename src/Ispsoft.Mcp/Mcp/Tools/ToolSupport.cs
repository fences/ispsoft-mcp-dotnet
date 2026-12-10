using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Stable tool error codes exposed in the JSON payload.</summary>
    public static class ToolErrorCodes
    {
        public const string InvalidArgs = "invalid-args";
        public const string NotFound = "not-found";
        public const string ToolkitMissing = "toolkit-missing";
        public const string PathOutsideWorkspace = "path-outside-workspace";
        public const string ProjectTooLarge = "project-too-large";
        public const string ToolFailed = "tool-failed";
    }

    /// <summary>Outcome of a read-only tool handler.</summary>
    public sealed class ToolOutcome
    {
        public bool Ok { get; set; }
        public string Code { get; set; }
        public string Summary { get; set; }
        public string Detail { get; set; }
        public string Hint { get; set; }
        public string Next { get; set; }
        public bool Retain { get; set; }

        public JObject ToPayload()
        {
            var payload = new JObject
            {
                ["ok"] = Ok,
                ["code"] = Ok ? "ok" : (Code ?? ToolErrorCodes.ToolFailed),
                ["summary"] = Summary ?? string.Empty
            };
            if (Detail != null)
            {
                payload["detail"] = Detail;
            }
            if (!string.IsNullOrEmpty(Hint))
            {
                payload["hint"] = Hint;
            }
            if (!string.IsNullOrEmpty(Next))
            {
                payload["next"] = Next;
            }
            return payload;
        }

        public McpToolResult ToResult()
        {
            return Protocol.TextResult(ToPayload(), !Ok);
        }

        public static ToolOutcome Success(string summary, string detail = null, string next = null)
        {
            return new ToolOutcome { Ok = true, Summary = summary, Detail = detail, Next = next };
        }

        public static ToolOutcome Failure(
            string summary,
            string detail = null,
            string hint = null,
            string next = null,
            string code = ToolErrorCodes.ToolFailed)
        {
            return new ToolOutcome
            {
                Ok = false,
                Code = code,
                Summary = summary,
                Detail = detail,
                Hint = hint,
                Next = next
            };
        }
    }

    /// <summary>Argument coercion mirroring src/mcp/tools.ts and agent/tools.ts.</summary>
    public static class ToolArgs
    {
        public static string StringArg(JObject args, string key, string fallback = "")
        {
            var token = args == null ? null : args[key];
            if (token == null || token.Type == JTokenType.Null)
            {
                return fallback;
            }
            if (token.Type == JTokenType.String)
            {
                return token.Value<string>();
            }
            return JsString(token);
        }

        public static bool BoolArg(JObject args, string key, bool fallback = false)
        {
            var token = args == null ? null : args[key];
            return token != null && token.Type == JTokenType.Boolean ? token.Value<bool>() : fallback;
        }

        /// <summary>JS numberArg: only finite JSON numbers are accepted.</summary>
        public static double? NumberArg(JObject args, string key)
        {
            var token = args == null ? null : args[key];
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                return null;
            }
            var value = token.Value<double>();
            return double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;
        }

        private static string JsString(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Boolean:
                    return token.Value<bool>() ? "true" : "false";
                case JTokenType.Integer:
                    return token.Value<long>().ToString(CultureInfo.InvariantCulture);
                case JTokenType.Float:
                    return token.Value<double>().ToString("0.################", CultureInfo.InvariantCulture);
                case JTokenType.Array:
                    return string.Join(",", token.Select(item =>
                        item.Type == JTokenType.Null ? string.Empty : JsString(item)));
                case JTokenType.Object:
                    return "[object Object]";
                default:
                    return token.ToString();
            }
        }
    }
}
