using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>Device and operand range lookup tool.</summary>
    public static class DeviceRangeTool
    {
        private static readonly Regex KnLike =
            new Regex(@"^K\d+[XYMS]\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex ScalarLike =
            new Regex(@"^[XYMSDTC]\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var device = ToolArgs.StringArg(args, "device").Trim().ToUpperInvariant();
            var knLike = KnLike.IsMatch(device);
            var kn = DeviceRangeLogic.ParseKnDevice(device);

            if (knLike && kn == null)
            {
                return ToolOutcome.Failure(
                    "lookup_device_range needs a valid Kn combination",
                    "Use K1..K8 followed by X/Y/M/S and an address, for example K2X0 or K4Y0. X/Y are octal; K1=4 bits and K4=16 bits.",
                    "A Kn token needs a group width, a bit device letter and an address.",
                    "Try K4Y0, K2X0 or a scalar device such as T200.")
                    .ToResult();
            }

            if (kn == null && !ScalarLike.IsMatch(device))
            {
                return ToolOutcome.Failure(
                    "lookup_device_range needs a scalar global device or a Kn combination",
                    "Use X, Y, M, S, D, T or C plus a decimal number (T200, C235, X17, M1012, D100), or a Kn combination such as K4Y0.",
                    "Pass a device letter plus a number, or a Kn token.",
                    "Examples: T200, C235, X17, M1012, D100, K4Y0.")
                    .ToResult();
            }

            var ranges = state.DeviceRanges();
            var models = state.PlcModels();
            if (ranges == null)
            {
                return ToolOutcome.Failure("device-ranges.json is missing from the toolkit").ToResult();
            }

            var targetCpu = state.EffectiveTargetCpu(ToolArgs.StringArg(args, "targetCpu"));
            var target = PlcModels.ResolveTarget(models, targetCpu);
            if (target.Kind == "auto" || target.Kind == "unknown")
            {
                return ToolOutcome.Failure(
                    "No device-range band for target " + (target.Input.Length > 0 ? target.Input : "auto"),
                    "Set targetCpu (ISPSOFT_TARGET_CPU) to a model or device-range group before looking up T/C resolution or width.",
                    "The target is auto or unknown, so no device band can be resolved.",
                    "Pass targetCpu, for example DVP-ES2 or DVP-SS2.")
                    .ToResult();
            }

            var resolved = DeviceRangeLogic.ResolveSeries(ranges, target);
            if (resolved == null)
            {
                return ToolOutcome.Failure(
                    "No device-range series for " + target.Input,
                    "The target resolves to " + target.Kind + " " + (target.Group ?? string.Empty) +
                    ", which is not present in device-ranges.json.")
                    .ToResult();
            }

            var kind = kn != null ? kn.Kind : device.Substring(0, 1);
            var span = kn != null ? DeviceRangeLogic.KnDeviceSpan(kn) : null;
            string rangeText = null;
            if (resolved.Series.Ranges != null)
            {
                resolved.Series.Ranges.TryGetValue(kind, out rangeText);
            }
            var rangeError = DeviceRangeLogic.DeviceRangeError(device, ranges, target);
            var band = kn != null ? null : DeviceRangeLogic.FindDeviceBand(ranges, device, target);
            var timer = band?.Timer;
            var counter = band?.Counter;

            var lines = new List<string>
            {
                "Target: " + target.Input + " (" + target.Kind +
                (target.Group != null ? ", group " + target.Group : string.Empty) + ")"
            };
            if (kn != null && span != null)
            {
                lines.Add("Combination: " + device + " covers " + span.Start + ".." + span.End + " (" +
                          (kn.Count * 4) + " bits; " + (kn.Octal ? "octal" : "decimal") + " numbering)");
            }
            lines.Add("Range: " + (rangeText ?? "not documented for this device kind"));
            if (rangeError != null)
            {
                lines.Add("Out of range: " + rangeError);
            }
            if (timer != null)
            {
                lines.Add("Timer band: " + timer.Range + " — " + timer.ResolutionMs + " ms" +
                          (timer.Accumulative == true ? " (accumulative)" : string.Empty));
            }
            if (counter != null)
            {
                lines.Add("Counter band: " + counter.Range + " — " + counter.Bits + "-bit" +
                          (counter.Direction != null ? " " + counter.Direction : string.Empty) +
                          (counter.HighSpeed == true ? ", high-speed" : string.Empty));
            }
            if ((kind == "T" || kind == "C") && band == null)
            {
                lines.Add("No documented " + kind + " band covers " + device + " on " + resolved.Key +
                          "; verify it in the manual before relying on its resolution or width.");
            }
            var source = band?.Source ?? resolved.Source;
            if (source != null)
            {
                lines.Add("Source: " + source);
            }
            if (band?.Notes != null)
            {
                foreach (var note in band.Notes)
                {
                    lines.Add("Note: " + note);
                }
            }
            if (resolved.Series.Notes != null)
            {
                foreach (var note in resolved.Series.Notes)
                {
                    lines.Add("Series note: " + note);
                }
            }

            string summary;
            if (kn != null && span != null)
            {
                summary = device + ": covers " + span.Start + ".." + span.End + " on " + resolved.Key;
            }
            else if (band != null)
            {
                summary = timer != null
                    ? device + ": " + timer.Range + " " + timer.ResolutionMs + " ms" +
                      (timer.Accumulative == true ? " accumulative" : string.Empty) + " on " + resolved.Key
                    : device + ": " + (counter?.Range ?? string.Empty) + " " + (counter?.Bits.ToString() ?? string.Empty) +
                      "-bit" + (counter?.HighSpeed == true ? " high-speed" : string.Empty) + " on " + resolved.Key;
            }
            else
            {
                summary = device + ": " + (rangeText ?? "range not documented") + " on " + resolved.Key;
            }

            return ToolOutcome.Success(
                summary,
                string.Join("\n", lines.Where(line => !string.IsNullOrEmpty(line)))).ToResult();
        }
    }
}
