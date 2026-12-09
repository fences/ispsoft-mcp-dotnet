using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Definitions
{
    /// <summary>Stable, machine-readable definition issue (parser or validator).</summary>
    public sealed class DefinitionIssue
    {
        public DefinitionIssue(
            string code,
            string message,
            string path = null,
            string expected = null,
            IEnumerable<string> allowed = null,
            string suggestion = null,
            string pointer = null)
        {
            Code = code;
            Message = message;
            Path = path;
            Expected = expected;
            Allowed = allowed == null ? new List<string>() : allowed.Where(value => value != null).ToList();
            Suggestion = suggestion;
            Pointer = pointer ?? JsonPointer.FromPath(path);
        }

        public string Code { get; }
        public string Message { get; }

        /// <summary>Legacy dot/bracket path, for example networks[0].root[1].device.</summary>
        public string Path { get; }

        /// <summary>RFC 6901 JSON Pointer derived from Path.</summary>
        public string Pointer { get; }

        /// <summary>Human-readable expected value or type.</summary>
        public string Expected { get; }

        /// <summary>Allowed values for enum-like fields.</summary>
        public List<string> Allowed { get; }

        /// <summary>Suggested correction, when one is known.</summary>
        public string Suggestion { get; }

        public JObject ToJson()
        {
            var json = new JObject
            {
                ["code"] = Code,
                ["message"] = Message
            };
            if (!string.IsNullOrEmpty(Path))
            {
                json["path"] = Path;
            }
            if (!string.IsNullOrEmpty(Pointer))
            {
                json["pointer"] = Pointer;
            }
            if (!string.IsNullOrEmpty(Expected))
            {
                json["expected"] = Expected;
            }
            if (Allowed != null && Allowed.Count > 0)
            {
                json["allowed"] = new JArray(Allowed);
            }
            if (!string.IsNullOrEmpty(Suggestion))
            {
                json["suggestion"] = Suggestion;
            }
            return json;
        }
    }

    /// <summary>Converts the parser's dot/bracket paths to RFC 6901 pointers.</summary>
    public static class JsonPointer
    {
        public static string FromPath(string path)
        {
            var value = (path ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return string.Empty;
            }

            value = DefinitionIssueIndex.Replace(value, "/$1");
            value = value.Replace('.', '/');
            return "/" + value.Trim('/');
        }

        private static readonly Regex DefinitionIssueIndex =
            new Regex(@"\[(\d+)\]", RegexOptions.CultureInvariant);
    }
}
