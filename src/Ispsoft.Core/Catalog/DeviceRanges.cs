using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public sealed class DeviceTimerBand
    {
        [JsonProperty("range")]
        public string Range { get; set; }

        [JsonProperty("resolution_ms")]
        public int ResolutionMs { get; set; }

        [JsonProperty("accumulative")]
        public bool? Accumulative { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }
    }

    public sealed class DeviceCounterBand
    {
        [JsonProperty("range")]
        public string Range { get; set; }

        [JsonProperty("bits")]
        public int Bits { get; set; }

        [JsonProperty("direction")]
        public string Direction { get; set; }

        [JsonProperty("high_speed")]
        public bool? HighSpeed { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }
    }

    public sealed class DeviceRangeModelOverride
    {
        [JsonProperty("timer_bands")]
        public List<DeviceTimerBand> TimerBands { get; set; }

        [JsonProperty("counter_bands")]
        public List<DeviceCounterBand> CounterBands { get; set; }

        [JsonProperty("notes")]
        public List<string> Notes { get; set; }
    }

    public sealed class DeviceRangeSeries
    {
        [JsonProperty("D")]
        public int? D { get; set; }

        [JsonProperty("source_page")]
        public string SourcePage { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }

        [JsonProperty("models")]
        public List<string> Models { get; set; }

        [JsonProperty("ranges")]
        public Dictionary<string, string> Ranges { get; set; }

        [JsonProperty("notes")]
        public List<string> Notes { get; set; }

        [JsonProperty("timer_bands")]
        public List<DeviceTimerBand> TimerBands { get; set; }

        [JsonProperty("counter_bands")]
        public List<DeviceCounterBand> CounterBands { get; set; }

        [JsonProperty("bands_source")]
        public string BandsSource { get; set; }

        [JsonProperty("model_overrides")]
        public Dictionary<string, DeviceRangeModelOverride> ModelOverrides { get; set; }
    }

    public sealed class DeviceRanges
    {
        public string Source { get; set; }
        public string SourceVersion { get; set; }
        public string Note { get; set; }
        public Dictionary<string, DeviceRangeSeries> Series { get; } =
            new Dictionary<string, DeviceRangeSeries>(StringComparer.Ordinal);

        public static DeviceRanges Parse(JObject raw)
        {
            if (raw == null)
            {
                return null;
            }
            var result = new DeviceRanges
            {
                Source = raw["source"]?.Type == JTokenType.String ? raw.Value<string>("source") : null,
                SourceVersion = raw["source_version"]?.Type == JTokenType.String ? raw.Value<string>("source_version") : null,
                Note = raw["note"]?.Type == JTokenType.String ? raw.Value<string>("note") : null
            };

            var series = raw["series"] as JObject;
            if (series != null)
            {
                foreach (var property in series.Properties())
                {
                    result.Series[property.Name] = property.Value is JObject value
                        ? value.ToObject<DeviceRangeSeries>()
                        : null;
                }
            }
            return result;
        }
    }

    public sealed class DeviceSeriesResolution
    {
        public string Key { get; set; }
        public DeviceRangeSeries Series { get; set; }
        public DeviceRangeModelOverride Override { get; set; }
        public string Source { get; set; }
    }

    public sealed class DeviceBandMatch
    {
        public string Kind { get; set; }
        public string SeriesKey { get; set; }
        public DeviceTimerBand Timer { get; set; }
        public DeviceCounterBand Counter { get; set; }
        public string Source { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
    }

    public sealed class KnDevice
    {
        public string Text { get; set; }
        public int Count { get; set; }
        public string Kind { get; set; }
        public int Address { get; set; }
        public bool Octal { get; set; }
    }

    public sealed class KnSpan
    {
        public string Start { get; set; }
        public string End { get; set; }
    }

    // Device band and Kn helper logic shared by the catalog and the gate.
    public static class DeviceRangeLogic
    {
        private static readonly Regex KnDevicePattern =
            new Regex(@"^K(\d+)(X|Y|M|S)(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex KnDeviceLikePattern =
            new Regex(@"^K\d+(X|Y|M|S)\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex ScalarDevicePattern =
            new Regex(@"^(X|Y|M|D|T|C|S)(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex BandRangePattern =
            new Regex(@"^([TC])(\d+)(?:\s*~\s*[TC]?(\d+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex OctalMarker =
            new Regex(@"\(octal\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex RangeListPattern =
            new Regex(@"([A-Z]+)\s*(\d+)\s*(?:~\s*[A-Z]*\s*(\d+))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, string> TargetSeries =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ES/EX/SS"] = "ES/EX/SS",
                ["SA/SX/SC"] = "SA/SX/SC",
                ["EH2/SV"] = "EH2/SV",
                ["EH3/SV2"] = "EH3/SV2",
                ["EH2"] = "EH2/SV",
                ["SV"] = "EH2/SV",
                ["EH3"] = "EH3/SV2",
                ["EH3L"] = "EH3/SV2",
                ["SV2"] = "EH3/SV2",
                ["ES2/EX2"] = "ES2/EX2",
                ["ES2"] = "ES2/EX2",
                ["EX2"] = "ES2/EX2",
                ["SS2"] = "SS2",
                ["SA2/SX2"] = "SA2/SX2",
                ["SA2"] = "SA2/SX2",
                ["SX2"] = "SA2/SX2",
                ["SE"] = "SE"
            };

        public static DeviceSeriesResolution ResolveSeries(DeviceRanges ranges, ResolvedPlcTarget target)
        {
            if (ranges == null || (target.Kind != "model" && target.Kind != "group") || target.Group == null)
            {
                return null;
            }
            if (!ranges.Series.TryGetValue(target.Group, out var series) || series == null)
            {
                return null;
            }

            DeviceRangeModelOverride overrideEntry = null;
            if (target.Kind == "model" && target.Key != null && series.ModelOverrides != null)
            {
                series.ModelOverrides.TryGetValue(target.Key, out overrideEntry);
            }

            return new DeviceSeriesResolution
            {
                Key = target.Group,
                Series = series,
                Override = overrideEntry,
                Source = series.BandsSource
            };
        }

        public static bool HasDeviceBands(DeviceRangeSeries series)
        {
            if (series == null)
            {
                return false;
            }
            if ((series.TimerBands?.Count ?? 0) > 0 || (series.CounterBands?.Count ?? 0) > 0)
            {
                return true;
            }
            return (series.ModelOverrides?.Values ?? Enumerable.Empty<DeviceRangeModelOverride>()).Any(entry =>
                (entry.TimerBands?.Count ?? 0) > 0 || (entry.CounterBands?.Count ?? 0) > 0);
        }

        public static DeviceBandMatch FindDeviceBand(DeviceRanges ranges, string device, ResolvedPlcTarget target)
        {
            var match = Regex.Match((device ?? string.Empty).Trim(), @"^([TC])(\d+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                return null;
            }

            var resolved = ResolveSeries(ranges, target);
            if (resolved == null)
            {
                return null;
            }

            var kind = match.Groups[1].Value.ToUpperInvariant();
            var value = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);

            if (kind == "T")
            {
                var bands = resolved.Override?.TimerBands ?? resolved.Series.TimerBands ?? new List<DeviceTimerBand>();
                foreach (var band in bands)
                {
                    var range = ParseBandRange(band.Range);
                    if (range == null || range.Kind != kind || value < range.Low || value > range.High)
                    {
                        continue;
                    }
                    return new DeviceBandMatch
                    {
                        Kind = kind,
                        SeriesKey = resolved.Key,
                        Timer = band,
                        Source = resolved.Source,
                        Notes = BuildNotes(resolved.Override, band.Note)
                    };
                }
                return null;
            }

            var counterBands = resolved.Override?.CounterBands ?? resolved.Series.CounterBands ??
                               new List<DeviceCounterBand>();
            foreach (var band in counterBands)
            {
                var range = ParseBandRange(band.Range);
                if (range == null || range.Kind != kind || value < range.Low || value > range.High)
                {
                    continue;
                }
                return new DeviceBandMatch
                {
                    Kind = kind,
                    SeriesKey = resolved.Key,
                    Counter = band,
                    Source = resolved.Source,
                    Notes = BuildNotes(resolved.Override, band.Note)
                };
            }
            return null;
        }

        public static KnDevice ParseKnDevice(string operand)
        {
            var match = KnDevicePattern.Match((operand ?? string.Empty).Trim());
            if (!match.Success)
            {
                return null;
            }
            var count = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (count < 1 || count > 8)
            {
                return null;
            }
            var kind = match.Groups[2].Value.ToUpperInvariant();
            var octal = kind == "X" || kind == "Y";
            var addressText = match.Groups[3].Value;
            if (octal && (addressText.IndexOf('8') >= 0 || addressText.IndexOf('9') >= 0))
            {
                return null;
            }
            var parsed = ParseRadix(addressText, octal ? 8 : 10);
            if (!parsed.HasValue)
            {
                return null;
            }
            return new KnDevice
            {
                Text = (operand ?? string.Empty).Trim().ToUpperInvariant(),
                Count = count,
                Kind = kind,
                Address = parsed.Value,
                Octal = octal
            };
        }

        public static KnSpan KnDeviceSpan(KnDevice device)
        {
            var end = device.Address + device.Count * 4 - 1;
            var radix = device.Octal ? 8 : 10;
            return new KnSpan
            {
                Start = device.Kind + JsonUtil.ToRadix(device.Address, radix),
                End = device.Kind + JsonUtil.ToRadix(end, radix)
            };
        }

        public static string DeviceRangeError(string device, DeviceRanges ranges, ResolvedPlcTarget target)
        {
            if (ranges == null || target.Kind == "auto")
            {
                return null;
            }

            var knLike = KnDeviceLikePattern.IsMatch((device ?? string.Empty).Trim());
            var kn = ParseKnDevice(device);
            Match match = null;
            if (!knLike)
            {
                var candidate = ScalarDevicePattern.Match(device ?? string.Empty);
                if (candidate.Success)
                {
                    match = candidate;
                }
            }

            if (knLike && kn == null)
            {
                return device +
                       " is not a valid Kn device; use K1..K8 followed by X/Y/M/S and an address (X/Y are octal)";
            }
            if (kn == null && match == null)
            {
                return null;
            }

            var seriesKey = target.Group ?? LegacySeriesKey(target.Input);
            if (seriesKey == null)
            {
                return null;
            }

            var kind = kn != null ? kn.Kind : match.Groups[1].Value.ToUpperInvariant();
            if (!ranges.Series.TryGetValue(seriesKey, out var series) || series?.Ranges == null ||
                !series.Ranges.TryGetValue(kind, out var rangeText) || rangeText == null)
            {
                return null;
            }

            var octal = OctalMarker.IsMatch(rangeText);
            var bounds = ParseDeviceRangeList(rangeText, octal);
            if (bounds.Count == 0)
            {
                return null;
            }

            if (kn != null)
            {
                var start = kn.Address;
                var end = start + kn.Count * 4 - 1;
                if (bounds.Any(item => start >= item.Low && end <= item.High))
                {
                    return null;
                }
                var span = KnDeviceSpan(kn);
                return device + " covers " + span.Start + ".." + span.End + ", outside the " + target.Input + " (" +
                       seriesKey + ") range " + rangeText;
            }

            if (octal && (match.Groups[2].Value.IndexOf('8') >= 0 || match.Groups[2].Value.IndexOf('9') >= 0))
            {
                return device + " is not a valid octal X/Y address; " + target.Input + " (" + seriesKey +
                       ") allows " + rangeText;
            }

            var value = ParseRadix(match.Groups[2].Value, octal ? 8 : 10);
            if (value.HasValue && bounds.Any(item => value.Value >= item.Low && value.Value <= item.High))
            {
                return null;
            }

            return device + " is outside the " + target.Input + " (" + seriesKey + ") range " + rangeText;
        }

        public static string LegacySeriesKey(string input)
        {
            var wanted = (input ?? string.Empty).Trim();
            return TargetSeries.TryGetValue(wanted, out var key) ? key : null;
        }

        private sealed class BandRange
        {
            public string Kind { get; set; }
            public int Low { get; set; }
            public int High { get; set; }
        }

        private sealed class DeviceRangeBounds
        {
            public int Low { get; set; }
            public int High { get; set; }
        }

        private static BandRange ParseBandRange(string text)
        {
            var match = BandRangePattern.Match((text ?? string.Empty).Trim());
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
            return new BandRange
            {
                Kind = match.Groups[1].Value.ToUpperInvariant(),
                Low = low,
                High = high
            };
        }

        private static List<DeviceRangeBounds> ParseDeviceRangeList(string text, bool octal)
        {
            var bounds = new List<DeviceRangeBounds>();
            foreach (Match match in RangeListPattern.Matches(text ?? string.Empty))
            {
                var low = ParseRadix(match.Groups[2].Value, octal ? 8 : 10);
                var high = match.Groups[3].Success
                    ? ParseRadix(match.Groups[3].Value, octal ? 8 : 10)
                    : low;
                if (!low.HasValue || !high.HasValue)
                {
                    continue;
                }
                bounds.Add(new DeviceRangeBounds { Low = low.Value, High = high.Value });
            }
            return bounds;
        }

        private static int? ParseRadix(string text, int radix)
        {
            try
            {
                return Convert.ToInt32(text, radix);
            }
            catch
            {
                return null;
            }
        }

        private static List<string> BuildNotes(DeviceRangeModelOverride overrideEntry, string bandNote)
        {
            var notes = new List<string>();
            if (overrideEntry?.Notes != null)
            {
                notes.AddRange(overrideEntry.Notes);
            }
            if (bandNote != null)
            {
                notes.Add(bandNote);
            }
            return notes;
        }
    }
}
