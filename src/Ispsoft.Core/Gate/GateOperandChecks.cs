using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Gate
{
    public static partial class CatalogGate
    {
        private static readonly Regex DirectDeviceNumber =
            new Regex(@"^\s*([A-Za-z]+)(\d+)(?:\[\d+\])?\s*$", RegexOptions.CultureInvariant);

        private static readonly Regex HelpRoleWhitespace =
            new Regex(@"\s+", RegexOptions.CultureInvariant);

        private static readonly Regex ElementArrayType =
            new Regex(@"^ARRAY\s*\[[^\]]*\]\s*OF\s+(.+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static ResolvedDestination ResolveDestination(
            string operand,
            Dictionary<string, DeclaredVariable> declared)
        {
            if (string.IsNullOrEmpty(operand))
            {
                return null;
            }
            var match = IndexedOperand.Match(operand);
            if (match.Success)
            {
                if (!declared.TryGetValue(match.Groups[1].Value, out var variable) || variable.Array == null)
                {
                    return null;
                }
                var index = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                if (index < variable.Array.Lower || index > variable.Array.Upper)
                {
                    return null;
                }
                return new ResolvedDestination
                {
                    Operand = operand,
                    Variable = variable,
                    Indexed = true,
                    IsArray = false,
                    Type = variable.Array.ElementType.ToUpperInvariant(),
                    Remaining = variable.Array.Upper - index + 1
                };
            }
            if (!declared.TryGetValue(operand, out var scalar))
            {
                return null;
            }
            return new ResolvedDestination
            {
                Operand = operand,
                Variable = scalar,
                Indexed = false,
                IsArray = scalar.Array != null,
                Type = (scalar.Type ?? string.Empty).ToUpperInvariant(),
                Remaining = scalar.Array?.Length
            };
        }

        private static string BaseOperandName(string operand)
        {
            var match = IndexedOperand.Match(operand ?? string.Empty);
            return match.Success ? match.Groups[1].Value : operand;
        }

        private static void CheckOperand(
            string operand,
            ParsedNetwork network,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations,
            bool isProgram,
            ProgramDeviceContext context,
            List<string> warnings)
        {
            operand = operand ?? string.Empty;
            if (isProgram && StringLiteral.IsMatch(operand))
            {
                return;
            }
            if (isProgram && GlobalDevice.IsMatch(operand))
            {
                CheckProgramDeviceRange(operand, network, context, violations);
                CheckProgramDeviceBand(operand, network, context, warnings);
                CheckProgramSpecialRegister(operand, network, context, violations, warnings);
                return;
            }
            if (isProgram && KnDeviceLike.IsMatch(operand))
            {
                if (DeviceRangeLogic.ParseKnDevice(operand) == null)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "kn-device",
                        Message = "Network " + NetworkLabel(network) + " uses invalid Kn operand \"" + operand +
                                  "\"; use K1..K8 followed by X/Y/M/S and an address (X/Y are octal)",
                        NetworkId = network.Id
                    });
                    return;
                }
                CheckProgramDeviceRange(operand, network, context, violations);
                return;
            }
            if (!isProgram && KnDeviceLike.IsMatch(operand))
            {
                violations.Add(new GateViolation
                {
                    Code = "global-address",
                    Message = "Network " + NetworkLabel(network) + " uses global device combination " + operand +
                              " inside a Function Block",
                    NetworkId = network.Id
                });
                return;
            }
            var reference = IndexedOperand.Match(operand);
            if (reference.Success)
            {
                var name = reference.Groups[1].Value;
                if (!declared.TryGetValue(name, out var variable))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "undeclared-operand",
                        Message = "Network " + NetworkLabel(network) + " uses undeclared operand \"" + operand + "\"",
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
                var index = int.Parse(reference.Groups[2].Value, CultureInfo.InvariantCulture);
                if (index < variable.Array.Lower || index > variable.Array.Upper)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "array-index",
                        Message = "Network " + NetworkLabel(network) + " uses " + operand + "; valid range is " +
                                  variable.Array.Lower + ".." + variable.Array.Upper,
                        NetworkId = network.Id
                    });
                }
                return;
            }
            if (!declared.ContainsKey(operand) && !Constant.IsMatch(operand))
            {
                violations.Add(new GateViolation
                {
                    Code = "undeclared-operand",
                    Message = "Network " + NetworkLabel(network) + " uses undeclared operand \"" + operand + "\"",
                    NetworkId = network.Id
                });
            }
        }

        private static double? ResolveCount(
            string operand,
            ParsedNetwork network,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations,
            bool allowVariable,
            List<string> warnings,
            bool isProgram)
        {
            if (string.IsNullOrEmpty(operand))
            {
                violations.Add(new GateViolation
                {
                    Code = "operand-count-unknown",
                    Message = "Network " + NetworkLabel(network) +
                              " does not provide the count/length needed to validate an array size",
                    NetworkId = network.Id
                });
                return null;
            }
            if (isProgram && GlobalDevice.IsMatch(operand))
            {
                return null;
            }
            double? value = null;
            DeclaredVariable variable = null;
            if (Constant.IsMatch(operand))
            {
                value = PouParser.JsNumber(operand);
            }
            else
            {
                declared.TryGetValue(BaseOperandName(operand), out variable);
                if (variable != null && Constant.IsMatch(variable.Initial ?? string.Empty))
                {
                    value = PouParser.JsNumber(variable.Initial);
                }
            }
            if (!value.HasValue)
            {
                if (allowVariable && variable != null)
                {
                    warnings?.Add("Network " + NetworkLabel(network) + " uses " + operand +
                                  " as a count/length; it is not a literal, so the array length cannot be checked");
                    return null;
                }
                violations.Add(new GateViolation
                {
                    Code = "operand-count-unknown",
                    Message = "Network " + NetworkLabel(network) + " uses " + operand +
                              " as a count/length; use a positive numeric literal so the gate can validate the array size",
                    NetworkId = network.Id
                });
                return null;
            }
            if (!IsInteger(value.Value) || value.Value <= 0)
            {
                violations.Add(new GateViolation
                {
                    Code = "operand-count-unknown",
                    Message = "Network " + NetworkLabel(network) + " uses " + operand +
                              " as a count/length; the value must be a positive integer",
                    NetworkId = network.Id
                });
                return null;
            }
            return value;
        }

        private static bool IsInteger(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && Math.Abs(value - Math.Round(value)) < 1e-12;
        }

        private static bool IsWritableScope(string scope)
        {
            return scope == "VAR" || scope == "VAR_IN_OUT" || scope == "VAR_OUTPUT";
        }

        private static void CheckWritableOperands(
            List<string> operands,
            ParsedNetwork network,
            string symbol,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations)
        {
            foreach (var operand in operands)
            {
                if (Constant.IsMatch(operand ?? string.Empty))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "operand-not-writable",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  "; a constant cannot be written as an operand",
                        NetworkId = network.Id
                    });
                    continue;
                }
                if (StringLiteral.IsMatch(operand ?? string.Empty))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "operand-not-writable",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  "; a string literal cannot be written as an operand",
                        NetworkId = network.Id
                    });
                    continue;
                }
                if (!declared.TryGetValue(BaseOperandName(operand), out var variable))
                {
                    continue;
                }
                if (!IsWritableScope(variable.Scope))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "operand-not-writable",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " + operand +
                                  " has scope " + variable.Scope +
                                  " and cannot be written. Use VAR, VAR_IN_OUT, or VAR_OUTPUT.",
                        NetworkId = network.Id
                    });
                }
            }
        }

        private static void CheckDestination(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations,
            List<string> warnings,
            bool isProgram)
        {
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (middle.Type != 9 || second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                if (!instructions.TryGetValue(symbol, out var entry))
                {
                    index += 3;
                    continue;
                }
                var policy = StringToken(entry["destination"]);
                if (string.IsNullOrEmpty(policy) || policy == "in-place")
                {
                    index += 3;
                    continue;
                }
                if (policy == "needs-calibration")
                {
                    violations.Add(new GateViolation
                    {
                        Code = "destination-needs-calibration",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  "; its destination shape is not calibrated yet",
                        NetworkId = network.Id
                    });
                    index += 3;
                    continue;
                }
                if (policy == "in-place-writable")
                {
                    CheckWritableOperands(first.Operands, network, symbol, declared, violations);
                    index += 3;
                    continue;
                }
                if (policy == "multi-output")
                {
                    foreach (var output in second.Operands)
                    {
                        if (string.IsNullOrEmpty(output))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "missing-destination",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + " without a destination",
                                NetworkId = network.Id
                            });
                            continue;
                        }
                        if (Constant.IsMatch(output))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "operand-not-writable",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          output + " is a constant and cannot be written",
                                NetworkId = network.Id
                            });
                            continue;
                        }
                        var resolvedOutput = ResolveDestination(output, declared);
                        if (resolvedOutput != null && (resolvedOutput.IsArray || resolvedOutput.Indexed))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          output + " must be a scalar or a single array element",
                                NetworkId = network.Id
                            });
                        }
                    }
                    index += 3;
                    continue;
                }

                var destination = second.Operands.Count > 0 ? second.Operands[0] : null;
                if (string.IsNullOrEmpty(destination))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "missing-destination",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + " without a destination",
                        NetworkId = network.Id
                    });
                    index += 3;
                    continue;
                }
                if (Constant.IsMatch(destination))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "operand-not-writable",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " + destination +
                                  " is a constant and cannot be written",
                        NetworkId = network.Id
                    });
                    index += 3;
                    continue;
                }
                var resolved = ResolveDestination(destination, declared);
                if (resolved == null)
                {
                    index += 3;
                    continue;
                }
                var variable = resolved.Variable;
                var indexed = resolved.Indexed;
                var isArray = resolved.IsArray;
                var type = resolved.Type;
                var width = IntToken(entry["width_bits"]);

                if (policy == "local-bit")
                {
                    if (type != "BOOL" || isArray)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be a scalar BOOL or a BOOL array element",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-2-dword")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 2 ||
                        !IsOneOf(variable.Array.ElementType, "DWORD", "DINT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[2] OF DWORD/DINT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-2-word-or-dword")
                {
                    if (isArray && variable.Array != null)
                    {
                        if (variable.Array.Length < 2 || !IsOneOf(variable.Array.ElementType, "WORD", "INT"))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          destination + " must be ARRAY[2] OF WORD/INT or a scalar DWORD/DINT",
                                NetworkId = network.Id
                            });
                        }
                    }
                    else if (indexed || !IsOneOf(type, "DWORD", "DINT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[2] OF WORD/INT or a scalar DWORD/DINT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-3-bool")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 3 ||
                        !IsOneOf(variable.Array.ElementType, "BOOL"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[3] OF BOOL",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-4-bool")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 4 ||
                        !IsOneOf(variable.Array.ElementType, "BOOL"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[4] OF BOOL",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-3-word")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 3 ||
                        !IsOneOf(variable.Array.ElementType, "WORD", "INT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[3] OF WORD/INT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-7-word")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 7 ||
                        !IsOneOf(variable.Array.ElementType, "WORD", "INT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[7] OF WORD/INT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-5-word")
                {
                    if (indexed || !isArray || variable.Array == null || variable.Array.Length < 5 ||
                        !IsOneOf(variable.Array.ElementType, "WORD", "INT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be ARRAY[5] OF WORD/INT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "local-scalar")
                {
                    if (isArray)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be a scalar or a single array element, not an array base",
                            NetworkId = network.Id
                        });
                    }
                    else if (width == 16 && !IsOneOf(type, "WORD", "INT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be WORD/INT",
                            NetworkId = network.Id
                        });
                    }
                    else if (width == 32 && !IsOneOf(type, "DWORD", "DINT"))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be DWORD/DINT",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "local-real")
                {
                    if (isArray)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be a scalar or a single array element, not an array base",
                            NetworkId = network.Id
                        });
                    }
                    else if (type != "REAL")
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must be REAL",
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-element-word")
                {
                    var count = ResolveCount(first.Operands.Count > 1 ? first.Operands[1] : null, network, declared,
                        violations, true, warnings, isProgram);
                    var wordType = IsOneOf(type, "WORD", "INT");
                    if (isArray)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " is an array base. Use a single element such as " + destination +
                                      "[0], or a scalar WORD when n=1",
                            NetworkId = network.Id
                        });
                    }
                    else if (!wordType)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " must address a WORD/INT element",
                            NetworkId = network.Id
                        });
                    }
                    else if (!IsWritableScope(variable.Scope))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "operand-not-writable",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " has scope " + variable.Scope +
                                      " and cannot be written. Use VAR, VAR_IN_OUT, or VAR_OUTPUT.",
                            NetworkId = network.Id
                        });
                    }
                    else if (!indexed)
                    {
                        if (!count.HasValue)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "operand-count-unknown",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                          "; a scalar destination requires a literal n=1 because a non-literal n cannot be validated",
                                NetworkId = network.Id
                            });
                        }
                        else if (count.Value != 1)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                          "; a scalar destination is allowed only when n=1 (got n=" + FormatNumber(count.Value) +
                                          "); use an array element",
                                NetworkId = network.Id
                            });
                        }
                    }
                    else if (count.HasValue && (resolved.Remaining ?? 0) < count.Value)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "destination-type",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                      destination + " leaves " + (resolved.Remaining ?? 0) + " element(s) but n=" +
                                      FormatNumber(count.Value),
                            NetworkId = network.Id
                        });
                    }
                }
                else if (policy == "array-n-bool")
                {
                    var count = ResolveCount(first.Operands.Count > 1 ? first.Operands[1] : null, network, declared,
                        violations, false, null, isProgram);
                    if (count.HasValue)
                    {
                        var required = symbol == "DECO" ? Math.Pow(2, count.Value) : count.Value;
                        if (indexed || !isArray || variable.Array == null ||
                            !IsOneOf(variable.Array.ElementType, "BOOL") || variable.Array.Length < required)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          destination + " must be ARRAY[" + FormatNumber(required) + "] OF BOOL",
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                else if (policy == "array-n-word")
                {
                    var count = ResolveCount(first.Operands.Count > 1 ? first.Operands[1] : null, network, declared,
                        violations, false, null, isProgram);
                    if (count.HasValue)
                    {
                        var scalarOk = count.Value == 1 && !indexed && !isArray && IsOneOf(type, "WORD", "INT");
                        var arrayOk = !indexed && isArray && variable.Array != null &&
                                      IsOneOf(variable.Array.ElementType, "WORD", "INT") &&
                                      variable.Array.Length >= count.Value;
                        if (!scalarOk && !arrayOk)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          destination + " must be ARRAY[" + FormatNumber(count.Value) +
                                          "] OF WORD (or a scalar WORD when n=1)",
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                else if (policy == "array-n-dword")
                {
                    var count = ResolveCount(first.Operands.Count > 1 ? first.Operands[1] : null, network, declared,
                        violations, false, null, isProgram);
                    if (count.HasValue)
                    {
                        var scalarOk = count.Value == 1 && !indexed && !isArray && IsOneOf(type, "DWORD", "DINT");
                        var arrayOk = !indexed && isArray && variable.Array != null &&
                                      IsOneOf(variable.Array.ElementType, "DWORD", "DINT") &&
                                      variable.Array.Length >= count.Value;
                        if (!scalarOk && !arrayOk)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "destination-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; destination " +
                                          destination + " must be ARRAY[" + FormatNumber(count.Value) +
                                          "] OF DWORD (or a scalar DWORD when n=1)",
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                else
                {
                    violations.Add(new GateViolation
                    {
                        Code = "destination-policy-unknown",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  "; the catalog destination policy \"" + policy + "\" is not supported by the gate",
                        NetworkId = network.Id
                    });
                }
                index += 3;
            }
        }

        private static bool IsOneOf(string value, params string[] options)
        {
            var upper = (value ?? string.Empty).ToUpperInvariant();
            foreach (var option in options)
            {
                if (upper == option)
                {
                    return true;
                }
            }
            return false;
        }

        private static void CheckSource(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations,
            bool isProgram)
        {
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (middle.Type != 9 || second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                if (!instructions.TryGetValue(symbol, out var entry) || string.IsNullOrEmpty(StringToken(entry["source"])))
                {
                    index += 3;
                    continue;
                }
                var sourceOperand = first.Operands.Count > 0 ? first.Operands[0] : null;
                if (string.IsNullOrEmpty(sourceOperand))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "missing-source",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + " without a source operand",
                        NetworkId = network.Id
                    });
                    index += 3;
                    continue;
                }
                if (!declared.TryGetValue(BaseOperandName(sourceOperand), out var variable))
                {
                    index += 3;
                    continue;
                }
                var type = (variable.Type ?? string.Empty).ToUpperInvariant();
                var elementType = variable.Array?.ElementType?.ToUpperInvariant();
                var count = first.Operands.Count > 1 && !string.IsNullOrEmpty(first.Operands[1])
                    ? ResolveCount(first.Operands[1], network, declared, violations, false, null, isProgram)
                    : (double?)null;
                Func<string[], bool> scalarOk = allowed => variable.Array == null && arrayContains(allowed, type);
                Func<string[], bool> arrayOk = allowed =>
                    variable.Array != null && elementType != null && arrayContains(allowed, elementType) &&
                    count.HasValue && variable.Array.Length >= count.Value;

                var ok = true;
                switch (StringToken(entry["source"]))
                {
                    case "scalar-bit":
                        ok = scalarOk(new[] { "BOOL" });
                        break;
                    case "scalar-word":
                        ok = scalarOk(new[] { "WORD", "INT" });
                        break;
                    case "scalar-dword":
                        ok = scalarOk(new[] { "DWORD", "DINT" });
                        break;
                    case "array-word":
                        ok = arrayOk(new[] { "WORD", "INT" });
                        break;
                    case "array-dword":
                        ok = arrayOk(new[] { "DWORD", "DINT" });
                        break;
                    case "array-or-scalar-word":
                        ok = count.HasValue && count.Value == 1
                            ? scalarOk(new[] { "WORD", "INT" }) || arrayOk(new[] { "WORD", "INT" })
                            : arrayOk(new[] { "WORD", "INT" });
                        break;
                    case "array-or-scalar-dword":
                        ok = count.HasValue && count.Value == 1
                            ? scalarOk(new[] { "DWORD", "DINT" }) || arrayOk(new[] { "DWORD", "DINT" })
                            : arrayOk(new[] { "DWORD", "DINT" });
                        break;
                    default:
                        violations.Add(new GateViolation
                        {
                            Code = "source-policy-unknown",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                      "; the catalog source policy \"" + StringToken(entry["source"]) +
                                      "\" is not supported by the gate",
                            NetworkId = network.Id
                        });
                        break;
                }
                if (!ok)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "source-type",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; source " + sourceOperand +
                                  " does not match the catalog source policy \"" + StringToken(entry["source"]) + "\"",
                        NetworkId = network.Id
                    });
                }
                index += 3;
            }
        }

        private static bool arrayContains(string[] options, string value)
        {
            foreach (var option in options)
            {
                if (option == value)
                {
                    return true;
                }
            }
            return false;
        }

        private static void CheckOperandRanges(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            OperandConstraints constraints,
            List<GateViolation> violations,
            bool isProgram)
        {
            if (constraints == null)
            {
                return;
            }
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (middle.Type != 9 || second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                if (!instructions.TryGetValue(symbol, out var entry))
                {
                    index += 3;
                    continue;
                }
                var groups = new List<(List<string> Operands, List<string> Roles)>
                {
                    (first.Operands, Roles(entry, "group1")),
                    (second.Operands, Roles(entry, "group2"))
                };
                foreach (var group in groups)
                {
                    for (var position = 0; position < group.Operands.Count; position++)
                    {
                        var role = position < group.Roles.Count ? group.Roles[position] : null;
                        if (string.IsNullOrEmpty(role))
                        {
                            continue;
                        }
                        if (isProgram)
                        {
                            var violation = OperandConstraintChecks.CheckDevice(constraints, symbol, role,
                                group.Operands[position]);
                            if (violation != null)
                            {
                                violations.Add(new GateViolation
                                {
                                    Code = "operand-range",
                                    Message = "Network " + NetworkLabel(network) + " uses " +
                                              OperandConstraintChecks.Message(violation),
                                    NetworkId = network.Id
                                });
                            }
                        }
                        var valueViolation = OperandConstraintChecks.CheckConstant(constraints, symbol, role,
                            group.Operands[position]);
                        if (valueViolation != null)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "operand-value-range",
                                Message = "Network " + NetworkLabel(network) + " uses " +
                                          OperandConstraintChecks.Message(valueViolation),
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                if (isProgram && string.Equals(symbol, "IST", StringComparison.OrdinalIgnoreCase))
                {
                    var d1 = ParseDirectDeviceNumber(first.Operands.Count > 1 ? first.Operands[1] : null);
                    var d2 = ParseDirectDeviceNumber(first.Operands.Count > 2 ? first.Operands[2] : null);
                    if (d1.HasValue && d2.HasValue && d1.Value.Device == "S" && d2.Value.Device == "S" &&
                        d1.Value.Value >= d2.Value.Value)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "operand-order",
                            Message = "Network " + NetworkLabel(network) + " uses IST operands D1 (" +
                                      first.Operands[1] + ") and D2 (" + first.Operands[2] +
                                      "); D1 must be smaller than D2 (ES2 programming manual 3-159)",
                            NetworkId = network.Id
                        });
                    }
                }
                index += 3;
            }
        }

        private static (string Device, int Value)? ParseDirectDeviceNumber(string operand)
        {
            var match = DirectDeviceNumber.Match(operand ?? string.Empty);
            if (!match.Success)
            {
                return null;
            }
            return (match.Groups[1].Value.ToUpperInvariant(),
                int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
        }

        private static void CheckChainOperandCounts(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            Dictionary<string, JObject> comparisons,
            List<GateViolation> violations)
        {
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                if (middle.Type != 9 && middle.Type != 10)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                var map = middle.Type == 9 ? instructions : comparisons;
                if (!map.TryGetValue(symbol, out var entry))
                {
                    continue;
                }
                var total = first.Operands.Count + second.Operands.Count;
                var expected = IntToken(entry["operands"]);
                if (expected.HasValue && total != expected.Value)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "operand-count",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + " with " + total +
                                  " operands, expected " + expected.Value,
                        NetworkId = network.Id
                    });
                }
                index += 3;
            }
        }

        private static string NormalizeHelpRole(string role)
        {
            return HelpRoleWhitespace.Replace(role ?? string.Empty, string.Empty).ToUpperInvariant();
        }

        private static void CheckHelpOperands(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            JObject helpIndex,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations)
        {
            if (helpIndex == null)
            {
                return;
            }
            var helpEntries = helpIndex["instructions"] as JObject;
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (middle.Type != 9 || second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                if (!instructions.TryGetValue(symbol, out var entry))
                {
                    index += 3;
                    continue;
                }
                var help = helpEntries?[symbol] as JObject;
                if (help == null)
                {
                    index += 3;
                    continue;
                }
                if (StringToken(entry["destination"]) == "in-place-writable")
                {
                    index += 3;
                    continue;
                }
                var roles = Roles(entry, "group1");
                var limit = Math.Min(roles.Count, first.Operands.Count);
                for (var position = 0; position < limit; position++)
                {
                    CheckHelpOperand(roles[position], first.Operands[position], help, network, symbol,
                        IntToken(entry["width_bits"]), declared, violations);
                }
                index += 3;
            }
        }

        private static void CheckHelpOperand(
            string role,
            string operand,
            JObject help,
            ParsedNetwork network,
            string symbol,
            int? widthBits,
            Dictionary<string, DeclaredVariable> declared,
            List<GateViolation> violations)
        {
            JObject expected = null;
            var operands = help["operands"] as JArray;
            if (operands != null)
            {
                foreach (var item in operands)
                {
                    if (item is JObject candidate &&
                        NormalizeHelpRole(StringToken(candidate["role"]) ?? string.Empty) == NormalizeHelpRole(role))
                    {
                        expected = candidate;
                        break;
                    }
                }
            }
            var dataType = StringToken(expected?["data_type"]);
            if (string.IsNullOrEmpty(dataType))
            {
                return;
            }
            if (Constant.IsMatch(operand ?? string.Empty))
            {
                if (expected["allows_constant"] != null && expected["allows_constant"].Type == JTokenType.Boolean &&
                    !expected["allows_constant"].Value<bool>())
                {
                    violations.Add(new GateViolation
                    {
                        Code = "help-operand-constant",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " + role + " (" +
                                  operand + ") does not accept a constant according to the CHM device range",
                        NetworkId = network.Id
                    });
                }
                return;
            }
            var resolved = ResolveDestination(operand, declared);
            if (resolved == null)
            {
                return;
            }
            var actual = (resolved.Variable.Array?.ElementType ?? resolved.Type).ToUpperInvariant();
            var type = dataType.ToUpperInvariant();
            var wordOrWide = widthBits == 32 && IsOneOf(actual, "WORD", "INT", "DWORD", "DINT");
            var ok = type == "BIT"
                ? actual == "BOOL"
                : type == "WORD"
                    ? IsOneOf(actual, "WORD", "INT") || wordOrWide
                    : type == "DWORD"
                        ? IsOneOf(actual, "DWORD", "DINT")
                        : type == "REAL"
                            ? IsOneOf(actual, "REAL", "FLOAT")
                            : true;
            if (!ok)
            {
                violations.Add(new GateViolation
                {
                    Code = "help-operand-type",
                    Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " + role + " (" +
                              operand + ") is " + actual + ", but the CHM operand type is " + type,
                    NetworkId = network.Id
                });
            }
        }

        private static string ResolveApiFamily(JObject catalog, ResolvedPlcTarget target)
        {
            if (catalog == null || (target.Kind != "model" && target.Kind != "group"))
            {
                return null;
            }
            var group = target.Group;
            if (string.IsNullOrEmpty(group))
            {
                return null;
            }
            var groups = catalog["groups"] as JObject;
            var families = catalog["families"] as JObject;
            var mapped = StringToken(groups?[group]);
            if (mapped != null)
            {
                return mapped;
            }
            return families?[group] != null ? group : null;
        }

        private static bool IsDvpApiTarget(ResolvedPlcTarget target)
        {
            return (target.Kind == "model" || target.Kind == "group") &&
                   target.Group != null && DvpTargetGroups.Contains(target.Group);
        }

        private static string DocumentedDeviceToken(string operand)
        {
            var kn = KnDevicePattern.Match(operand ?? string.Empty);
            if (kn.Success)
            {
                return "Kn" + kn.Groups[2].Value.ToUpperInvariant();
            }
            var device = DocumentedDevice.Match(operand ?? string.Empty);
            return device.Success ? device.Groups[1].Value.ToUpperInvariant() : null;
        }

        private static (string Type, bool Array)? DocumentedElementType(string dataType)
        {
            if (string.IsNullOrEmpty(dataType))
            {
                return null;
            }
            var normalized = dataType.Trim().ToUpperInvariant();
            if (normalized.Length == 0)
            {
                return null;
            }
            var array = ElementArrayType.Match(normalized);
            return array.Success
                ? (array.Groups[1].Value.Trim(), true)
                : (normalized, false);
        }

        private static bool DocumentedTypeMatches(string expected, string actual, int? widthBits)
        {
            switch (expected)
            {
                case "BIT":
                case "BOOL":
                    return actual == "BOOL";
                case "WORD":
                    return IsOneOf(actual, "WORD", "INT") ||
                           (widthBits == 32 && IsOneOf(actual, "DWORD", "DINT"));
                case "DWORD":
                    return IsOneOf(actual, "DWORD", "DINT");
                case "REAL":
                case "FLOAT":
                    return IsOneOf(actual, "REAL", "FLOAT");
                case "TIMER":
                    return actual == "TIMER";
                case "COUNTER":
                    return actual == "COUNTER";
                default:
                    return true;
            }
        }

        private static void CheckDocumentedOperands(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            JObject documented,
            JObject apiCatalog,
            JObject helpIndex,
            Dictionary<string, DeclaredVariable> declared,
            bool isProgram,
            ResolvedPlcTarget target,
            List<GateViolation> violations)
        {
            var family = ResolveApiFamily(apiCatalog, target);
            var apiInstructions = family != null
                ? apiCatalog?["families"]?[family]?["instructions"] as JObject
                : null;
            var docInstructions = documented?["instructions"] as JObject;
            if (apiInstructions == null && (documented == null || !IsDvpApiTarget(target)))
            {
                return;
            }
            var helpEntries = helpIndex?["instructions"] as JObject;
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (middle.Type != 9 || second.Type != 12 || terminator.Type != 7)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                if (!instructions.TryGetValue(symbol, out var entry))
                {
                    index += 3;
                    continue;
                }
                var doc = docInstructions?[symbol] as JObject;
                var apiEntry = apiInstructions?[symbol] as JObject;
                if (doc == null && apiEntry == null)
                {
                    index += 3;
                    continue;
                }
                var help = helpEntries?[symbol] as JObject;
                var groups = new List<(List<string> Operands, List<string> Roles, JArray ApiOperands, bool Destination)>
                {
                    (first.Operands, Roles(entry, "group1"), apiEntry?["inputs"] as JArray, false),
                    (second.Operands, Roles(entry, "group2"), apiEntry?["outputs"] as JArray, true)
                };
                foreach (var group in groups)
                {
                    for (var position = 0; position < group.Operands.Count; position++)
                    {
                        var operand = group.Operands[position];
                        if (string.IsNullOrEmpty(operand))
                        {
                            continue;
                        }
                        var role = position < group.Roles.Count ? group.Roles[position] : null;
                        JObject expected = null;
                        if (group.ApiOperands != null && position < group.ApiOperands.Count)
                        {
                            expected = group.ApiOperands[position] as JObject;
                        }
                        else if (doc != null && !string.IsNullOrEmpty(role))
                        {
                            var docOperands = doc["operands"] as JArray;
                            if (docOperands != null)
                            {
                                foreach (var item in docOperands)
                                {
                                    if (item is JObject candidate &&
                                        NormalizeHelpRole(StringToken(candidate["role"]) ?? string.Empty) ==
                                        NormalizeHelpRole(role))
                                    {
                                        expected = candidate;
                                        break;
                                    }
                                }
                            }
                        }
                        if (expected == null)
                        {
                            continue;
                        }
                        var roleLabel = role ?? StringToken(expected["name"]) ?? position.ToString(CultureInfo.InvariantCulture);
                        var destinationPolicy = StringToken(entry["destination"]);
                        var checkConstant = group.Destination ? string.IsNullOrEmpty(destinationPolicy) : help == null;
                        if (StringLiteral.IsMatch(operand))
                        {
                            var lengthToken = expected["string_length"];
                            int? length = lengthToken != null && (lengthToken.Type == JTokenType.Integer || lengthToken.Type == JTokenType.Float)
                                ? (int)lengthToken.Value<double>()
                                : (int?)null;
                            if (!length.HasValue || length.Value == 0)
                            {
                                violations.Add(new GateViolation
                                {
                                    Code = "api-operand-string",
                                    Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " +
                                              roleLabel + " (" + operand +
                                              ") does not accept a string literal according to the ISPSoft API table",
                                    NetworkId = network.Id
                                });
                            }
                            else if (operand.Length - 2 != length.Value)
                            {
                                violations.Add(new GateViolation
                                {
                                    Code = "api-operand-string-length",
                                    Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " +
                                              roleLabel + " (" + operand + ") must be " + length.Value + " characters",
                                    NetworkId = network.Id
                                });
                            }
                            continue;
                        }
                        if (Constant.IsMatch(operand))
                        {
                            var helpAllowsToken = expected["help_allows_constant"];
                            var allowsConstant =
                                (expected["allows_constant"] != null &&
                                 expected["allows_constant"].Type == JTokenType.Boolean &&
                                 expected["allows_constant"].Value<bool>()) ||
                                (helpAllowsToken != null && helpAllowsToken.Type == JTokenType.Boolean &&
                                 helpAllowsToken.Value<bool>());
                            if (checkConstant && !allowsConstant)
                            {
                                violations.Add(new GateViolation
                                {
                                    Code = "api-operand-constant",
                                    Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " +
                                              roleLabel + " (" + operand +
                                              ") does not accept a constant according to the ISPSoft API table",
                                    NetworkId = network.Id
                                });
                            }
                            continue;
                        }
                        if (isProgram)
                        {
                            var token = DocumentedDeviceToken(operand);
                            if (token != null)
                            {
                                var allowed = StringArray(expected["allowed_devices"]);
                                if (allowed.Count > 0 &&
                                    !allowed.Any(item => string.Equals(item, token, StringComparison.OrdinalIgnoreCase)))
                                {
                                    violations.Add(new GateViolation
                                    {
                                        Code = "api-operand-device",
                                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " +
                                                  roleLabel + " (" + operand +
                                                  ") is not allowed by the ISPSoft API table (" + string.Join(", ", allowed) + ")",
                                        NetworkId = network.Id
                                    });
                                }
                                continue;
                            }
                        }
                        var checkType = group.Destination ? string.IsNullOrEmpty(destinationPolicy) : help == null;
                        if (!checkType)
                        {
                            continue;
                        }
                        var resolved = ResolveDestination(operand, declared);
                        if (resolved == null)
                        {
                            continue;
                        }
                        var expectedType = DocumentedElementType(StringToken(expected["data_type"]));
                        if (!expectedType.HasValue || expectedType.Value.Type == "NULL")
                        {
                            continue;
                        }
                        if (expectedType.Value.Array && !resolved.IsArray && !resolved.Indexed)
                        {
                            continue;
                        }
                        var actual = (resolved.Variable.Array?.ElementType ?? resolved.Type).ToUpperInvariant();
                        if (!DocumentedTypeMatches(expectedType.Value.Type, actual, IntToken(entry["width_bits"])))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "api-operand-type",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " +
                                          roleLabel + " (" + operand + ") is " + actual +
                                          ", but the ISPSoft API table expects " + expectedType.Value.Type,
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                index += 3;
            }
        }

        private static void CheckKnOperands(
            ParsedNetwork network,
            Dictionary<string, JObject> instructions,
            JObject helpIndex,
            List<GateViolation> violations,
            List<string> warnings)
        {
            var helpEntries = helpIndex?["instructions"] as JObject;
            var nodes = new List<ParsedNode>(network.Root);
            nodes.AddRange(network.Out);
            for (var index = 0; index < nodes.Count; index++)
            {
                var first = nodes[index];
                if (first.Type != 11)
                {
                    continue;
                }
                var middle = index + 1 < nodes.Count ? nodes[index + 1] : null;
                var second = index + 2 < nodes.Count ? nodes[index + 2] : null;
                var terminator = index + 3 < nodes.Count ? nodes[index + 3] : null;
                if (middle == null || second == null || terminator == null)
                {
                    continue;
                }
                if (second.Type != 12 || terminator.Type != 7 || middle.Type != 9)
                {
                    continue;
                }
                var symbol = Field(middle, "SYMB");
                instructions.TryGetValue(symbol, out var entry);
                var help = helpEntries?[symbol] as JObject;
                var groups = new List<(string Role, List<string> Operands, List<string> Roles)>
                {
                    ("source", first.Operands, Roles(entry, "group1")),
                    ("destination", second.Operands, Roles(entry, "group2"))
                };
                foreach (var group in groups)
                {
                    for (var position = 0; position < group.Operands.Count; position++)
                    {
                        var operand = group.Operands[position];
                        if (!KnDeviceLike.IsMatch(operand ?? string.Empty))
                        {
                            continue;
                        }
                        var parsed = DeviceRangeLogic.ParseKnDevice(operand);
                        if (parsed == null)
                        {
                            continue;
                        }
                        var width = IntToken(entry?["width_bits"]);
                        if (width == 16 && parsed.Count > 4)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "kn-width",
                                Message = "Network " + NetworkLabel(network) + " uses " + operand +
                                          " with the 16-bit instruction " + (symbol.Length > 0 ? symbol : "?") +
                                          "; K count must be 1..4",
                                NetworkId = network.Id
                            });
                        }
                        else if (width == 32 && parsed.Count < 8)
                        {
                            warnings.Add("[kn-partial-width] Network " + NetworkLabel(network) + " uses " + operand +
                                         " with the 32-bit instruction " + (symbol.Length > 0 ? symbol : "?") +
                                         "; only " + parsed.Count * 4 +
                                         " bits are supplied and the upper bits are 0. Use K8 for a full 32-bit value.");
                        }
                        if (group.Role == "destination" && parsed.Kind == "X")
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "kn-destination",
                                Message = "Network " + NetworkLabel(network) + " uses " + operand +
                                          " as a destination; KnX is read-only",
                                NetworkId = network.Id
                            });
                            continue;
                        }
                        var role = position < group.Roles.Count ? group.Roles[position] : null;
                        if (string.IsNullOrEmpty(role) || help == null)
                        {
                            continue;
                        }
                        JObject expected = null;
                        var helpOperands = help["operands"] as JArray;
                        if (helpOperands != null)
                        {
                            foreach (var item in helpOperands)
                            {
                                if (item is JObject candidate &&
                                    NormalizeHelpRole(StringToken(candidate["role"]) ?? string.Empty) ==
                                    NormalizeHelpRole(role))
                                {
                                    expected = candidate;
                                    break;
                                }
                            }
                        }
                        var deviceRange = StringToken(expected?["device_range"]);
                        if (!string.IsNullOrEmpty(deviceRange) &&
                            !deviceRange.ToUpperInvariant().Contains("KN" + parsed.Kind))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "help-operand-device",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; operand " + role +
                                          " (" + operand + ") is not allowed by the CHM device range \"" +
                                          deviceRange + "\"",
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                index += 3;
            }
        }
    }
}
