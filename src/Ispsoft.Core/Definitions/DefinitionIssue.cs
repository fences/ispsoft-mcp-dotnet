using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Definitions
{
    /// <summary>Stable, machine-readable definition issue (parser or validator).</summary>
    public sealed class DefinitionIssue
    {
        public DefinitionIssue(string code, string message, string path = null)
        {
            Code = code;
            Message = message;
            Path = path;
        }

        public string Code { get; }
        public string Message { get; }
        public string Path { get; }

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
            return json;
        }
    }
}
