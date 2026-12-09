using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class SpecialRegisterEntry
    {
        [JsonProperty("addresses")]
        public string Addresses { get; set; }

        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("group")]
        public string Group { get; set; }

        [JsonProperty("summary")]
        public string Summary { get; set; }

        [JsonProperty("models")]
        public List<string> Models { get; set; } = new List<string>();

        [JsonProperty("help_page")]
        public string HelpPage { get; set; }
    }

    /// <summary>CHM-derived special-register index.</summary>
    public sealed class SpecialRegisters
    {
        public string Source { get; set; }
        public string SourceVersion { get; set; }
        public string Note { get; set; }
        public List<SpecialRegisterEntry> Registers { get; set; } = new List<SpecialRegisterEntry>();

        public static SpecialRegisters Parse(JObject raw)
        {
            if (raw == null)
            {
                return null;
            }
            var result = new SpecialRegisters
            {
                Source = raw["source"]?.Type == JTokenType.String ? raw.Value<string>("source") : null,
                SourceVersion = raw["source_version"]?.Type == JTokenType.String ? raw.Value<string>("source_version") : null,
                Note = raw["note"]?.Type == JTokenType.String ? raw.Value<string>("note") : null
            };

            var registers = raw["registers"] as JArray;
            if (registers != null)
            {
                result.Registers = registers.ToObject<List<SpecialRegisterEntry>>() ?? new List<SpecialRegisterEntry>();
                foreach (var entry in result.Registers)
                {
                    if (entry.Models == null)
                    {
                        entry.Models = new List<string>();
                    }
                }
            }
            return result;
        }

        public static List<SpecialRegisterEntry> Find(SpecialRegisters index, string query, int limit = 5)
        {
            var upper = (query ?? string.Empty).Trim().ToUpperInvariant();
            if (upper.Length == 0 || index == null)
            {
                return new List<SpecialRegisterEntry>();
            }

            return index.Registers
                .Where(entry =>
                    Matches(entry.Addresses, query) ||
                    (entry.Group ?? string.Empty).ToUpperInvariant().Contains(upper) ||
                    (entry.Summary ?? string.Empty).ToUpperInvariant().Contains(upper))
                .Take(limit)
                .ToList();
        }

        private static readonly Regex DirectAddress = new Regex(@"^([MD])(\d+)$", RegexOptions.CultureInvariant);
        private static readonly Regex RangeAddress =
            new Regex(@"([MD])(\d+)\s*~\s*[MD]?(\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex SingleAddress = new Regex(@"([MD])(\d+)", RegexOptions.CultureInvariant);

        public static bool Matches(string addresses, string query)
        {
            var normalized = (query ?? string.Empty).Trim().ToUpperInvariant();
            if (normalized.Length == 0)
            {
                return false;
            }

            var direct = DirectAddress.Match(normalized);
            var text = (addresses ?? string.Empty).ToUpperInvariant();
            if (!direct.Success)
            {
                return text.Contains(normalized);
            }

            var prefix = direct.Groups[1].Value;
            var number = int.Parse(direct.Groups[2].Value);

            foreach (Match match in RangeAddress.Matches(text))
            {
                if (match.Groups[1].Value != prefix)
                {
                    continue;
                }
                var low = int.Parse(match.Groups[2].Value);
                var high = int.Parse(match.Groups[3].Value);
                if (number >= low && number <= high)
                {
                    return true;
                }
            }

            foreach (Match match in SingleAddress.Matches(text))
            {
                if (match.Groups[1].Value == prefix && int.Parse(match.Groups[2].Value) == number)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
