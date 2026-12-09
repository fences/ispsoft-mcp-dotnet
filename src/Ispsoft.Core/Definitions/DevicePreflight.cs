using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Model;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Definitions
{
    public sealed class PreflightIssue
    {
        public PreflightIssue(string code, string message)
        {
            Code = code;
            Message = message;
        }

        public string Code { get; }
        public string Message { get; }

        public JObject ToJson()
        {
            return new JObject
            {
                ["code"] = Code,
                ["message"] = Message
            };
        }
    }

    public sealed class PreflightReport
    {
        public List<PreflightIssue> Errors { get; } = new List<PreflightIssue>();
        public List<string> Warnings { get; } = new List<string>();

        public JObject ToJson()
        {
            return new JObject
            {
                ["errors"] = new JArray(Errors.Select(issue => issue.ToJson())),
                ["warnings"] = new JArray(Warnings)
            };
        }
    }

    /// <summary>
    /// Pre-build device checks for a Program definition. The range checks repeat
    /// on the generated source in the catalog gate; this preflight lets a caller
    /// correct devices before a build. auto/unknown targets stay permissive.
    /// </summary>
    public static class DevicePreflight
    {
        private static readonly Regex DeviceToken =
            new Regex(@"^(?:K\d+[XYMS]\d+|(?:SM|SD|SR|SF|X|Y|M|D|T|C|S)\d+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static PreflightReport Run(
            PouDefinition definition,
            string targetCpu,
            DeviceRanges ranges,
            PlcModels models,
            SpecialRegisterMap map,
            SpecialRegisters specialRegisters)
        {
            var report = new PreflightReport();
            var configured = (targetCpu ?? string.Empty).Trim();
            if (configured.Length == 0 || string.Equals(configured, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return report;
            }

            var target = PlcModels.ResolveTarget(models, configured);
            if (target.Kind != "model" && target.Kind != "group")
            {
                return report;
            }

            var devices = CollectDeviceAddresses(definition);
            if (ranges != null)
            {
                foreach (var device in devices)
                {
                    var message = DeviceRangeLogic.DeviceRangeError(device, ranges, target);
                    if (!string.IsNullOrEmpty(message))
                    {
                        report.Errors.Add(new PreflightIssue("device-out-of-range", message));
                    }
                }
            }

            if (map != null)
            {
                foreach (var device in devices)
                {
                    if (!Regex.IsMatch(device, @"^[MD]\d+$",
                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        continue;
                    }
                    var verdict = SpecialRegisterMapLogic.Evaluate(
                        map,
                        device,
                        target,
                        address => specialRegisters != null &&
                                   SpecialRegisters.Find(specialRegisters, address, 1).Count > 0);
                    if (verdict.Status == "scope-mismatch")
                    {
                        var function = verdict.Entry == null ? string.Empty : verdict.Entry.Function;
                        var groups = verdict.Scope == null
                            ? string.Empty
                            : string.Join(", ", verdict.Scope.Groups ?? new List<string>());
                        report.Errors.Add(new PreflightIssue("special-register-model-mismatch",
                            device + " (" + function + ") is documented only for " + groups +
                            "; target " + target.Input + " is not in that scope."));
                    }
                    else if (verdict.Status == "unverified")
                    {
                        report.Warnings.Add("[special-register-unverified] " + device +
                            " is inside the special M/D area but has no curated or CHM entry for " +
                            target.Input + "; verify it against the target manual.");
                    }
                }
            }

            return report;
        }

        public static List<string> CollectDeviceAddresses(PouDefinition definition)
        {
            var devices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (definition == null)
            {
                return new List<string>();
            }

            foreach (var variable in definition.Variables ?? new List<PouVariable>())
            {
                if (variable == null)
                {
                    continue;
                }
                AddDevice(devices, variable.Device);
            }

            foreach (var node in definition.AllNodes())
            {
                AddDevice(devices, node.Device);
                AddDevice(devices, node.A);
                AddDevice(devices, node.B);
                foreach (var operand in node.Inputs ?? new List<string>())
                {
                    AddDevice(devices, operand);
                }
                foreach (var operand in node.Outputs ?? new List<string>())
                {
                    AddDevice(devices, operand);
                }
            }

            return devices.OrderBy(device => device, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void AddDevice(ISet<string> devices, string value)
        {
            var token = (value ?? string.Empty).Trim();
            if (token.Length > 0 && DeviceToken.IsMatch(token))
            {
                devices.Add(token.ToUpperInvariant());
            }
        }
    }
}
