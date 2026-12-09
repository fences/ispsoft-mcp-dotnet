using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Ispsoft;

namespace Ispsoft.Core.Gate
{
    public static partial class CatalogGate
    {
        private static void CheckProgramDeviceRange(
            string device,
            ParsedNetwork network,
            ProgramDeviceContext context,
            List<GateViolation> violations)
        {
            var error = DeviceRangeLogic.DeviceRangeError(device, context.Ranges, context.Target);
            if (error != null)
            {
                violations.Add(new GateViolation
                {
                    Code = "device-out-of-range",
                    Message = "Network " + NetworkLabel(network) + ": " + error,
                    NetworkId = network.Id
                });
            }
        }

        private static void CheckProgramDeviceBand(
            string device,
            ParsedNetwork network,
            ProgramDeviceContext context,
            List<string> warnings)
        {
            if (!Regex.IsMatch(device ?? string.Empty, "^[TC]\\d+$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) || context.Ranges == null)
            {
                return;
            }
            var resolved = DeviceRangeLogic.ResolveSeries(context.Ranges, context.Target);
            if (resolved == null || !DeviceRangeLogic.HasDeviceBands(resolved.Series))
            {
                return;
            }
            if (DeviceRangeLogic.FindDeviceBand(context.Ranges, device, context.Target) != null)
            {
                return;
            }
            if (DeviceRangeLogic.DeviceRangeError(device, context.Ranges, context.Target) != null)
            {
                return;
            }
            warnings.Add("[device-band-unknown] Network " + NetworkLabel(network) + " uses " + device + ", which is inside the " +
                         resolved.Key + " total but has no documented timer/counter band. Verify its resolution or width in the manual.");
        }

        private static string ScopeLabel(SpecialRegisterMapScope scope)
        {
            return scope == null ? string.Empty : string.Join(", ", scope.Groups ?? new List<string>());
        }

        private static void CheckProgramSpecialRegister(
            string device,
            ParsedNetwork network,
            ProgramDeviceContext context,
            List<GateViolation> violations,
            List<string> warnings)
        {
            var verdict = SpecialRegisterMapLogic.Evaluate(
                context.SpecialRegisterMap,
                device,
                context.Target,
                address => context.SpecialRegisters != null &&
                           SpecialRegisters.Find(context.SpecialRegisters, address, 1).Count > 0);

            if (verdict.Status == "scope-mismatch")
            {
                violations.Add(new GateViolation
                {
                    Code = "special-register-model-mismatch",
                    Message = "Network " + NetworkLabel(network) + " uses " + device + " (" + verdict.Entry.Function +
                              "), but the curated map scopes it to " + ScopeLabel(verdict.Scope) + "; target " +
                              context.Target.Input + " is not in that scope.",
                    NetworkId = network.Id
                });
                return;
            }
            if (verdict.Status == "unverified")
            {
                warnings.Add("[special-register-unverified] Network " + NetworkLabel(network) + " uses " + device +
                             ", which is inside the special area but not in the curated seed. Verify it against the target manual before relying on it.");
            }
        }

        private static void CheckDevice(
            ParsedNode node,
            ParsedNetwork network,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations,
            bool isProgram,
            ProgramDeviceContext context,
            List<string> warnings)
        {
            var device = Field(node, "DEV_NAME");
            if (device.Length == 0)
            {
                violations.Add(new GateViolation
                {
                    Code = "missing-device",
                    Message = "Network " + NetworkLabel(network) + " has TYPE=" + node.Type + " without DEV_NAME",
                    NetworkId = network.Id
                });
                return;
            }
            if (GlobalDevice.IsMatch(device))
            {
                if (isProgram)
                {
                    CheckProgramDeviceRange(device, network, context, violations);
                    CheckProgramDeviceBand(device, network, context, warnings);
                    CheckProgramSpecialRegister(device, network, context, violations, warnings);
                    return;
                }
                violations.Add(new GateViolation
                {
                    Code = "global-address",
                    Message = "Network " + NetworkLabel(network) + " uses global device address " + device +
                              " inside a Function Block",
                    NetworkId = network.Id
                });
                return;
            }
            var indexed = IndexedOperand.Match(device);
            if (indexed.Success)
            {
                var name = indexed.Groups[1].Value;
                if (!declared.TryGetValue(name, out var variable))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "undeclared-device",
                        Message = "Network " + NetworkLabel(network) + " uses undeclared device " + device,
                        NetworkId = network.Id
                    });
                    return;
                }
                if (variable.Array == null)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "not-an-array",
                        Message = "Network " + NetworkLabel(network) + " indexes \"" + name + "\", which is not an array",
                        NetworkId = network.Id
                    });
                    return;
                }
                var index = int.Parse(indexed.Groups[2].Value);
                if (index < variable.Array.Lower || index > variable.Array.Upper)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "array-index",
                        Message = "Network " + NetworkLabel(network) + " uses " + device + "; valid range is " +
                                  variable.Array.Lower + ".." + variable.Array.Upper,
                        NetworkId = network.Id
                    });
                    return;
                }
                if (!string.Equals(variable.Array.ElementType, "BOOL", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "device-type",
                        Message = "Network " + NetworkLabel(network) + " uses " + device +
                                  "; a contact/coil must address a BOOL array element",
                        NetworkId = network.Id
                    });
                }
                return;
            }
            if (!declared.TryGetValue(device, out var scalar))
            {
                violations.Add(new GateViolation
                {
                    Code = "undeclared-device",
                    Message = "Network " + NetworkLabel(network) + " uses undeclared device " + device,
                    NetworkId = network.Id
                });
                return;
            }
            if (scalar.Array != null)
            {
                violations.Add(new GateViolation
                {
                    Code = "device-type",
                    Message = "Network " + NetworkLabel(network) + " uses " + device +
                              "; a contact/coil must address a single BOOL element such as " + device + "[0]",
                    NetworkId = network.Id
                });
                return;
            }
            if (!string.Equals(scalar.Type, "BOOL", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add(new GateViolation
                {
                    Code = "device-type",
                    Message = "Network " + NetworkLabel(network) + " uses " + device + "; a contact/coil must be a BOOL",
                    NetworkId = network.Id
                });
            }
        }

        private static void CheckDeviceMemory(
            ParsedPou pou,
            DeviceRanges ranges,
            ResolvedPlcTarget target,
            List<string> warnings)
        {
            if (ranges == null || target.Kind == "auto")
            {
                return;
            }
            var cpu = target.Input.Trim();
            var seriesKey = target.Group ?? DeviceRangeLogic.LegacySeriesKey(cpu);
            if (string.IsNullOrEmpty(seriesKey))
            {
                return;
            }
            if (!ranges.Series.TryGetValue(seriesKey, out var series) || series?.D == null)
            {
                return;
            }
            foreach (var variable in pou.Variables)
            {
                if (variable.Array == null)
                {
                    continue;
                }
                var elementType = (variable.Array.ElementType ?? string.Empty).ToUpperInvariant();
                var words = elementType == "DWORD" || elementType == "DINT"
                    ? variable.Array.Length * 2
                    : elementType == "WORD" || elementType == "INT"
                        ? variable.Array.Length
                        : 0;
                if (words > series.D.Value)
                {
                    warnings.Add("[target-device-range] Array " + variable.Name + " uses about " + words +
                                 " word(s); target " + cpu + " (" + seriesKey + ") has " + series.D.Value +
                                 " D words. This is advisory because FB instance memory mapping is project-specific.");
                }
            }
        }
    }
}
