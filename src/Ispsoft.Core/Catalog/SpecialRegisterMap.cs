using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class SpecialRegisterMapScope
    {
        [JsonProperty("groups")]
        public List<string> Groups { get; set; } = new List<string>();

        [JsonProperty("models")]
        public List<string> Models { get; set; } = new List<string>();

        [JsonProperty("notes")]
        public string Notes { get; set; }
    }

    public sealed class SpecialRegisterMapSource
    {
        [JsonProperty("page")]
        public int Page { get; set; }

        [JsonProperty("section")]
        public string Section { get; set; }
    }

    public sealed class SpecialRegisterMapTiming
    {
        [JsonProperty("period")]
        public int Period { get; set; }

        [JsonProperty("on")]
        public int On { get; set; }

        [JsonProperty("off")]
        public int Off { get; set; }
    }

    public sealed class SpecialRegisterMapEntry
    {
        [JsonProperty("addresses")]
        public string Addresses { get; set; }

        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("group")]
        public string Group { get; set; }

        [JsonProperty("function")]
        public string Function { get; set; }

        [JsonProperty("timing_ms")]
        public SpecialRegisterMapTiming TimingMs { get; set; }

        [JsonProperty("applies_to")]
        public SpecialRegisterMapScope AppliesTo { get; set; }

        [JsonProperty("source")]
        public SpecialRegisterMapSource Source { get; set; }

        [JsonProperty("confidence")]
        public string Confidence { get; set; }

        [JsonProperty("notes")]
        public string Notes { get; set; }
    }

    public sealed class SpecialRegisterMap
    {
        public int SchemaVersion { get; set; }
        public string Source { get; set; }
        public string SourceVersion { get; set; }
        public string Family { get; set; }
        public string Note { get; set; }
        public SpecialRegisterMapScope DefaultScope { get; set; } = new SpecialRegisterMapScope();
        public List<SpecialRegisterMapEntry> Entries { get; set; } = new List<SpecialRegisterMapEntry>();

        public static SpecialRegisterMap Parse(JObject raw)
        {
            if (raw == null)
            {
                return null;
            }

            var result = new SpecialRegisterMap
            {
                SchemaVersion = raw["schema_version"]?.Type == JTokenType.Integer
                    ? raw.Value<int?>("schema_version") ?? 0
                    : 0,
                Source = raw["source"]?.Type == JTokenType.String ? raw.Value<string>("source") : null,
                SourceVersion = raw["source_version"]?.Type == JTokenType.String ? raw.Value<string>("source_version") : null,
                Family = raw["family"]?.Type == JTokenType.String ? raw.Value<string>("family") : null,
                Note = raw["note"]?.Type == JTokenType.String ? raw.Value<string>("note") : null,
                DefaultScope = (raw["default_scope"] as JObject)?.ToObject<SpecialRegisterMapScope>() ??
                               new SpecialRegisterMapScope()
            };

            var entries = raw["entries"] as JArray;
            if (entries != null)
            {
                result.Entries = entries.ToObject<List<SpecialRegisterMapEntry>>() ?? new List<SpecialRegisterMapEntry>();
            }

            if (result.DefaultScope.Groups == null)
            {
                result.DefaultScope.Groups = new List<string>();
            }
            if (result.DefaultScope.Models == null)
            {
                result.DefaultScope.Models = new List<string>();
            }
            return result;
        }
    }

    public sealed class SpecialRegisterAddress
    {
        public string Kind { get; set; }
        public int Low { get; set; }
        public int High { get; set; }
    }

    public sealed class SpecialRegisterMapMatch
    {
        public SpecialRegisterMapEntry Entry { get; set; }
        public string Match { get; set; }
    }

    public sealed class SpecialRegisterVerdict
    {
        public string Status { get; set; }
        public string Source { get; set; }
        public SpecialRegisterMapEntry Entry { get; set; }
        public SpecialRegisterMapScope Scope { get; set; }
    }

    /// <summary>Special-register map loader.</summary>
    public static class SpecialRegisterMapLogic
    {
        private static readonly Regex AddressPattern =
            new Regex(@"^([MD])(\d+)(?:\s*~\s*[MD]?(\d+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex SingleAddressPattern =
            new Regex(@"^[MD]\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex SpecialAreaGroup =
            new Regex(@"^special\s+[MD]\s+area", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static SpecialRegisterAddress ParseAddress(string text)
        {
            var match = AddressPattern.Match((text ?? string.Empty).Trim());
            if (!match.Success)
            {
                return null;
            }
            var low = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var high = match.Groups[3].Success
                ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)
                : low;
            if (high < low)
            {
                return null;
            }
            return new SpecialRegisterAddress
            {
                Kind = match.Groups[1].Value.ToUpperInvariant(),
                Low = low,
                High = high
            };
        }

        public static bool AddressInRange(SpecialRegisterAddress address, SpecialRegisterAddress range)
        {
            return address.Kind == range.Kind && address.Low >= range.Low && address.High <= range.High;
        }

        public static string ScopeMatch(SpecialRegisterMapScope scope, ResolvedPlcTarget target)
        {
            var groups = scope?.Groups ?? new List<string>();
            var models = scope?.Models ?? new List<string>();

            if (target.Kind == "model")
            {
                if (target.Key != null && models.Contains(target.Key))
                {
                    return "exact";
                }
                return target.Group != null && groups.Contains(target.Group) ? "group" : "none";
            }
            if (target.Kind == "group")
            {
                return target.Group != null && groups.Contains(target.Group) ? "group" : "none";
            }
            return "group";
        }

        public static List<SpecialRegisterMapMatch> FindEntries(
            SpecialRegisterMap map,
            string addressText,
            ResolvedPlcTarget target)
        {
            if (map == null)
            {
                return new List<SpecialRegisterMapMatch>();
            }
            var address = ParseAddress(addressText);
            if (address == null)
            {
                return new List<SpecialRegisterMapMatch>();
            }

            var matches = new List<SpecialRegisterMapMatch>();
            var sizes = new Dictionary<SpecialRegisterMapMatch, int>();
            foreach (var entry in map.Entries)
            {
                var range = ParseAddress(entry.Addresses);
                if (range == null || !AddressInRange(address, range))
                {
                    continue;
                }
                var scope = entry.AppliesTo ?? map.DefaultScope;
                var match = new SpecialRegisterMapMatch
                {
                    Entry = entry,
                    Match = ScopeMatch(scope, target)
                };
                matches.Add(match);
                sizes[match] = range.High - range.Low;
            }

            return matches
                .OrderBy(match => sizes[match])
                .ThenBy(match => ScopeRank(match.Match))
                .ToList();
        }

        public static bool IsSpecialAreaEntry(SpecialRegisterMapEntry entry)
        {
            if (entry == null)
            {
                return false;
            }
            if (entry.Addresses != null)
            {
                var range = ParseAddress(entry.Addresses);
                if (range != null)
                {
                    return range.Low == 1000 && range.High == 1999;
                }
            }
            return SpecialAreaGroup.IsMatch((entry.Group ?? string.Empty).Trim());
        }

        public static bool IsSpecialAreaAddress(SpecialRegisterMap map, string addressText)
        {
            var address = ParseAddress(addressText);
            if (map == null || address == null)
            {
                return false;
            }
            return map.Entries
                .Where(IsSpecialAreaEntry)
                .Any(entry =>
                {
                    var range = ParseAddress(entry.Addresses);
                    return range != null && AddressInRange(address, range);
                });
        }

        public static bool IsCuratedMapFamilyTarget(SpecialRegisterMap map, ResolvedPlcTarget target)
        {
            if (map == null)
            {
                return false;
            }
            var scope = map.DefaultScope;
            var groups = scope?.Groups ?? new List<string>();
            var models = scope?.Models ?? new List<string>();

            if (target.Kind == "group")
            {
                return target.Group != null && groups.Contains(target.Group);
            }
            if (target.Kind == "model")
            {
                return (target.Key != null && models.Contains(target.Key)) ||
                       (target.Group != null && groups.Contains(target.Group));
            }
            return false;
        }

        public static SpecialRegisterVerdict Evaluate(
            SpecialRegisterMap map,
            string addressText,
            ResolvedPlcTarget target,
            Func<string, bool> hasChmEvidence = null)
        {
            if (map == null || !SingleAddressPattern.IsMatch((addressText ?? string.Empty).Trim()))
            {
                return new SpecialRegisterVerdict { Status = "not-special" };
            }
            if (target.Kind != "model" && target.Kind != "group")
            {
                return new SpecialRegisterVerdict { Status = "not-special" };
            }

            var matches = FindEntries(map, addressText, target);

            var specific = matches.FirstOrDefault(match => !IsSpecialAreaEntry(match.Entry) && match.Match != "none");
            if (specific != null)
            {
                return new SpecialRegisterVerdict
                {
                    Status = "documented",
                    Source = "curated",
                    Entry = specific.Entry
                };
            }

            var outOfScope = matches.FirstOrDefault(match => !IsSpecialAreaEntry(match.Entry));
            if (outOfScope != null)
            {
                if (!IsSpecialAreaAddress(map, addressText))
                {
                    return new SpecialRegisterVerdict { Status = "not-special" };
                }
                return new SpecialRegisterVerdict
                {
                    Status = "scope-mismatch",
                    Entry = outOfScope.Entry,
                    Scope = outOfScope.Entry.AppliesTo ?? map.DefaultScope
                };
            }

            if (!IsSpecialAreaAddress(map, addressText))
            {
                return new SpecialRegisterVerdict { Status = "not-special" };
            }

            return hasChmEvidence != null && hasChmEvidence(addressText)
                ? new SpecialRegisterVerdict { Status = "documented", Source = "chm" }
                : new SpecialRegisterVerdict { Status = "unverified" };
        }

        public static string FormatTiming(SpecialRegisterMapTiming timing)
        {
            if (timing == null)
            {
                return null;
            }
            return FormatDuration(timing.Period) + " (" + FormatDuration(timing.On) + " ON / " +
                   FormatDuration(timing.Off) + " OFF)";
        }

        private static string FormatDuration(int milliseconds)
        {
            if (milliseconds >= 1000)
            {
                return (milliseconds / 1000.0).ToString("0.############", CultureInfo.InvariantCulture) + " s";
            }
            return milliseconds.ToString(CultureInfo.InvariantCulture) + " ms";
        }

        private static int ScopeRank(string match)
        {
            if (match == "exact")
            {
                return 0;
            }
            if (match == "group")
            {
                return 1;
            }
            return 2;
        }
    }
}
