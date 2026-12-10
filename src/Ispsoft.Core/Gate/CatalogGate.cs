using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Gate
{
    /// <summary>Catalog gate entry point and rule helpers.</summary>
    public static partial class CatalogGate
    {
        internal static readonly Regex GlobalDevice =
            new Regex(@"^(?:X|Y|M|D|T|C|S|SM|SD|SR|SF|P)\d+[A-Z]?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static readonly Regex KnDevicePattern =
            new Regex(@"^K(\d+)(X|Y|M|S)(\d+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static readonly Regex KnDeviceLike =
            new Regex(@"^K\d+(X|Y|M|S)\d+$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static readonly Regex Constant =
            new Regex(@"^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$",
                RegexOptions.CultureInvariant);

        internal static readonly Regex StringLiteral =
            new Regex("^\"[^\"]*\"$", RegexOptions.CultureInvariant);

        internal static readonly Regex AsciiComment =
            new Regex(@"^[\x20-\x7e\r\n\t]*$", RegexOptions.CultureInvariant);

        internal static readonly Regex Identifier =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        internal static readonly Regex IndexedOperand =
            new Regex(@"^([A-Za-z_][A-Za-z0-9_]*)\[(\d+)\]$", RegexOptions.CultureInvariant);

        internal static readonly Regex DocumentedDevice =
            new Regex(@"^(SM|SD|SR|SF|ST|HC|DX|DY|AR|FR|PR|W|U|S|X|Y|M|T|C|D|E|F|P)\d+(?:\.[0-7])?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> DvpTargetGroups = new HashSet<string>(StringComparer.Ordinal)
        {
            "ES/EX/SS", "SA/SX/SC", "EH2/SV", "EH3/SV2", "ES2/EX2", "SS2", "SA2/SX2", "SE"
        };

        private static readonly Regex DefinitionNamePattern =
            new Regex(@"\bName\s*=\s*'([^']+)'", RegexOptions.CultureInvariant);

        private static readonly Regex NewFbNetworkPattern =
            new Regex(@"\bNew-FbNetwork\b", RegexOptions.CultureInvariant);

        private static readonly Regex DefinitionGlobalLiteral =
            new Regex(@"['\""]((?:X|Y|M|D|T|C|S|SM|SD|SR|SF)\d+[A-Z]?)['\""]",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex DangerousCommand =
            new Regex(
                @"\b(?:Invoke-Expression|iex|Start-Process|Start-Job|New-Object|Add-Type|Set-Content|Add-Content|Out-File|Remove-Item|Invoke-WebRequest|Invoke-RestMethod|curl|wget|Import-Module)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static GateResult Run(GateOptions options)
        {
            options = options ?? new GateOptions();
            var violations = new List<GateViolation>();
            var warnings = new List<string>();
            var kind = string.IsNullOrEmpty(options.Kind) ? "fb" : options.Kind;
            var isProgram = kind == "prg";
            var knownFbTypes = options.KnownFbTypes ?? new List<string>();
            var knownFbInterfaces = new Dictionary<string, FbInterface>(StringComparer.Ordinal);
            foreach (var iface in options.KnownFbInterfaces ?? new List<FbInterface>())
            {
                if (iface != null)
                {
                    knownFbInterfaces[ReservedNames.NormalizeIdentifier(iface.Name)] = iface;
                }
            }
            var strictFbInterfaces = options.StrictFbInterfaces;
            var plcModels = options.PlcModels;
            var target = PlcModels.ResolveTarget(plcModels, options.TargetCpu);
            var instructionFamilies = options.InstructionFamilies;
            var operandConstraints = options.OperandConstraints;
            var familyColumns = InstructionFamilyParser.ResolveColumns(plcModels, options.TargetCpu).Columns;
            var programDeviceContext = new ProgramDeviceContext
            {
                Ranges = options.DeviceRanges,
                Target = target,
                SpecialRegisterMap = options.SpecialRegisterMap,
                SpecialRegisters = options.SpecialRegisters
            };
            if (plcModels != null && target.Kind == "unknown")
            {
                violations.Add(new GateViolation
                {
                    Code = "target-cpu-unknown",
                    Message = "Target CPU \"" + target.Input +
                              "\" is not listed in catalog/plc-models.json. Use a known model key, a group key, or auto."
                });
            }

            ParsedPou pou;
            try
            {
                pou = PouParser.Parse(options.SrcText);
            }
            catch (PouParseException error)
            {
                return new GateResult
                {
                    Ok = false,
                    Violations = new List<GateViolation>
                    {
                        new GateViolation { Code = "parse", Message = error.Message }
                    },
                    Warnings = warnings,
                    NetworkCount = 0,
                    VariableCount = 0
                };
            }

            if (!string.IsNullOrEmpty(options.ExpectedName) && pou.Name != options.ExpectedName)
            {
                violations.Add(new GateViolation
                {
                    Code = "name-mismatch",
                    Message = "POU name \"" + pou.Name + "\" does not match the requested name \"" +
                              options.ExpectedName + "\""
                });
            }
            if (pou.Name.Length == 0 || pou.Name.Length > 31)
            {
                violations.Add(new GateViolation { Code = "name-length", Message = "POU name must be 1-31 characters" });
            }
            var pouNameHit = ReservedNames.IsReserved(pou.Name);
            if (pouNameHit != null)
            {
                var suggestions = ReservedNames.SuggestNameAlternatives(pou.Name, "POU");
                violations.Add(new GateViolation
                {
                    Code = "reserved-name",
                    Message = "POU name \"" + pou.Name + "\" is reserved in ISPSoft (" +
                              ReservedReason(pouNameHit.Kind) + "). Use a different name, for example: " +
                              string.Join(", ", suggestions) + "."
                });
            }

            var expectedPType = isProgram ? "0" : "1";
            if (!pou.Properties.TryGetValue("P_type", out var pType) || pType != expectedPType)
            {
                violations.Add(new GateViolation
                {
                    Code = "pou-type",
                    Message = isProgram
                        ? "The generated POU is not a Program (P_type != 0)"
                        : "The generated POU is not a Function Block (P_type != 1)"
                });
            }
            if (!pou.Properties.TryGetValue("P_Lang", out var pLang) || pLang != "1")
            {
                violations.Add(new GateViolation { Code = "pou-lang", Message = "The generated POU is not Ladder (P_Lang != 1)" });
            }
            if (pou.ContentName.Length > 0 && !pou.ContentName.StartsWith(pou.Name + " ", StringComparison.Ordinal))
            {
                violations.Add(new GateViolation
                {
                    Code = "content-name",
                    Message = "ContentName \"" + pou.ContentName + "\" does not start with the POU name"
                });
            }
            var expectedFolder = isProgram ? "Program" : "FB";
            if (pou.ContentPath.Length > 0 &&
                !pou.ContentPath.StartsWith(expectedFolder + "/" + pou.Name + " ", StringComparison.Ordinal))
            {
                violations.Add(new GateViolation
                {
                    Code = "content-path",
                    Message = "ContentPath \"" + pou.ContentPath + "\" does not match " + expectedFolder + "/" + pou.Name
                });
            }

            var catalogReserved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var reserved in StringArray(options.Catalog?["constraints"]?["reserved_variable_names"]))
            {
                catalogReserved.Add(ReservedNames.NormalizeIdentifier(reserved));
            }

            var declared = new Dictionary<string, DeclaredVariable>(StringComparer.Ordinal);
            foreach (var variable in pou.Variables)
            {
                if (!Identifier.IsMatch(variable.Name))
                {
                    violations.Add(new GateViolation { Code = "variable-name", Message = "Invalid variable name: " + variable.Name });
                }
                if (variable.Name.Length > 31)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "variable-name",
                        Message = "Variable name is longer than 31 chars: " + variable.Name
                    });
                }
                var reservedHit = ReservedNames.IsReserved(variable.Name);
                if (reservedHit != null || catalogReserved.Contains(ReservedNames.NormalizeIdentifier(variable.Name)))
                {
                    var reason = reservedHit != null
                        ? ReservedReason(reservedHit.Kind)
                        : "reserved by the toolkit catalog";
                    var suggestions = ReservedNames.SuggestNameAlternatives(variable.Name, variable.Scope);
                    violations.Add(new GateViolation
                    {
                        Code = "reserved-name",
                        Message = "Variable name \"" + variable.Name + "\" is reserved in ISPSoft (" + reason +
                                  "). Suggested alternatives: " + string.Join(", ", suggestions) + "."
                    });
                }
                if (declared.ContainsKey(variable.Name))
                {
                    violations.Add(new GateViolation { Code = "duplicate-variable", Message = "Duplicate variable: " + variable.Name });
                }
                if (variable.Scope != "VAR_INPUT" && variable.Scope != "VAR_OUTPUT" && variable.Scope != "VAR" &&
                    variable.Scope != "VAR_IN_OUT")
                {
                    violations.Add(new GateViolation
                    {
                        Code = "variable-scope",
                        Message = "Invalid scope for " + variable.Name + ": " + variable.Scope
                    });
                }
                if (!string.IsNullOrEmpty(variable.Address) && !isProgram)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "variable-address",
                        Message = "Variable " + variable.Name + " has device address " + variable.Address +
                                  "; FB variables must stay symbolic"
                    });
                }
                if (!AsciiComment.IsMatch(variable.Comment ?? string.Empty))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "comment-ascii",
                        Message = "Comment for variable " + variable.Name + " contains non-ASCII characters"
                    });
                }
                declared[variable.Name] = new DeclaredVariable
                {
                    Type = variable.Type,
                    Scope = variable.Scope,
                    Initial = variable.Initial,
                    Array = variable.Array,
                    Address = variable.Address
                };
            }

            if (!AsciiComment.IsMatch(pou.Comment ?? string.Empty))
            {
                violations.Add(new GateViolation { Code = "comment-ascii", Message = "The POU comment contains non-ASCII characters" });
            }

            var allowedNodeTypes = new HashSet<int>();
            var nodeTypes = options.Catalog?["node_types"] as JObject;
            if (nodeTypes != null)
            {
                foreach (var property in nodeTypes.Properties())
                {
                    if (StringToken(property.Value?["status"]) == "verified" &&
                        int.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var type))
                    {
                        allowedNodeTypes.Add(type);
                    }
                }
            }
            var allowedInstructions = VerifiedEntries(options.Catalog?["instructions"] as JObject);
            var allowedComparisons = VerifiedEntries(options.Catalog?["comparisons"] as JObject);

            if (pou.Networks.Count == 0)
            {
                violations.Add(new GateViolation { Code = "no-networks", Message = "The POU has no networks" });
            }

            foreach (var network in pou.Networks)
            {
                if (!AsciiComment.IsMatch(network.Comment ?? string.Empty))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "comment-ascii",
                        Message = "Network " + NetworkLabel(network) + " comment contains non-ASCII characters",
                        NetworkId = network.Id
                    });
                }
                if (string.IsNullOrWhiteSpace(network.Comment))
                {
                    warnings.Add("Network " + NetworkLabel(network) + " has no title/comment");
                }

                var layout = LadderLayout.Analyze(network);
                if (!layout.Supported)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "branch-shape",
                        Message = "Network " + NetworkLabel(network) + " uses an uncalibrated node sequence: " +
                                  string.Join("; ", layout.Warnings),
                        NetworkId = network.Id
                    });
                }
                if (layout.Legacy)
                {
                    warnings.Add("Network " + NetworkLabel(network) +
                                 " uses the legacy LNK_L encoding (1 + padding); rebuild it with the current encoder.");
                }

                var nodes = new List<ParsedNode>(network.Root);
                nodes.AddRange(network.Out);
                if (nodes.Count == 0)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "empty-network",
                        Message = "Network " + NetworkLabel(network) + " is empty",
                        NetworkId = network.Id
                    });
                }

                for (var nodeIndex = 0; nodeIndex < nodes.Count; nodeIndex++)
                {
                    var node = nodes[nodeIndex];
                    if (!allowedNodeTypes.Contains(node.Type))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "node-unverified",
                            Message = "Network " + NetworkLabel(network) + " uses TYPE=" + node.Type +
                                      ", which is not verified in the catalog",
                            NetworkId = network.Id
                        });
                        continue;
                    }
                    if (node.Type == 5)
                    {
                        continue;
                    }
                    if (node.Type == 9)
                    {
                        CheckInstruction(node, network, allowedInstructions, violations, warnings, target,
                            options.TargetFirmware, isProgram, plcModels != null, instructionFamilies,
                            familyColumns);
                    }
                    else if (node.Type == 10)
                    {
                        CheckComparison(node, network, allowedComparisons, violations);
                    }
                    else if (node.Type == 8)
                    {
                        if (!isProgram)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "fb-call-in-fb",
                                Message = "Network " + NetworkLabel(network) +
                                          " calls a Function Block; FB calls are only allowed in a Program POU",
                                NetworkId = network.Id
                            });
                        }
                        else
                        {
                            CheckFbCall(node, network, nodes, nodeIndex, declared, knownFbTypes,
                                knownFbInterfaces, strictFbInterfaces, violations, warnings);
                        }
                    }
                    else if (node.Type == 1 || node.Type == 2 || node.Type == 3 || node.Type == 4 ||
                             node.Type == 13 || node.Type == 15 || node.Type == 16)
                    {
                        CheckDevice(node, network, declared, violations, isProgram, programDeviceContext, warnings);
                    }
                    else if (node.Type == 11 || node.Type == 12)
                    {
                        foreach (var operand in node.Operands)
                        {
                            CheckOperand(operand, network, declared, violations, isProgram, programDeviceContext,
                                warnings);
                        }
                    }
                }

                if (!isProgram)
                {
                    CheckOutputs(network, violations);
                }
                CheckOutputPlacement(network, isProgram, violations);
                CheckChainOperandCounts(network, allowedInstructions, allowedComparisons, violations);
                CheckDestination(network, allowedInstructions, declared, violations, warnings, isProgram);
                CheckSource(network, allowedInstructions, declared, violations, isProgram);
                CheckHelpOperands(network, allowedInstructions, options.HelpIndex, declared, violations);
                CheckOperandRanges(network, allowedInstructions, operandConstraints, violations, isProgram);
                CheckKnOperands(network, allowedInstructions, options.HelpIndex, violations, warnings);
                CheckDocumentedOperands(network, allowedInstructions, options.DocumentedInstructions,
                    options.ApiCatalog, options.HelpIndex, declared, isProgram, target, violations);
            }

            CheckDeviceMemory(pou, options.DeviceRanges, target, warnings);

            if (!string.IsNullOrEmpty(options.DefinitionText))
            {
                CheckDefinitionText(options.DefinitionText, pou.Name, isProgram, violations);
            }

            return new GateResult
            {
                Ok = violations.Count == 0,
                Violations = violations,
                Warnings = warnings,
                NetworkCount = pou.Networks.Count,
                VariableCount = pou.Variables.Count,
                Pou = pou
            };
        }

        private static void CheckInstruction(
            ParsedNode node,
            ParsedNetwork network,
            Dictionary<string, JObject> allowed,
            List<GateViolation> violations,
            List<string> warnings,
            ResolvedPlcTarget target,
            string targetFirmware,
            bool isProgram,
            bool hasModelMap,
            InstructionFamilies instructionFamilies,
            List<string> familyColumns)
        {
            var symbol = Field(node, "SYMB");
            var api = PouParser.JsNumber(Field(node, "API_NUM", "NaN"));
            if (!allowed.TryGetValue(symbol, out var entry))
            {
                violations.Add(new GateViolation
                {
                    Code = "instruction-unverified",
                    Message = "Network " + NetworkLabel(network) + " uses " + (symbol.Length > 0 ? symbol : "an empty instruction") +
                              ", which is not verified",
                    NetworkId = network.Id
                });
                return;
            }
            if (!isProgram)
            {
                if (symbol == "TMR" || symbol == "CNT")
                {
                    violations.Add(new GateViolation
                    {
                        Code = "timer-counter-in-fb",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  " inside a Function Block, which the project rules forbid",
                        NetworkId = network.Id
                    });
                }
                else if (BoolToken(entry["banned_in_fb"]))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "banned-in-fb",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  ", which is forbidden inside a Function Block",
                        NetworkId = network.Id
                    });
                }
                if (entry["fb_safe"] != null && entry["fb_safe"].Type == JTokenType.Boolean &&
                    entry["fb_safe"].Value<bool>() == false)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "instruction-not-fb-safe",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  ", which is not reusable-FB safe",
                        NetworkId = network.Id
                    });
                }
            }
            var models = StringArray(entry["models"]);
            if (models.Count > 0)
            {
                var firmware = targetFirmware?.Trim();
                var supportedModels = models.Select(model => model.Trim().ToUpperInvariant()).ToList();
                var targetLabel = string.IsNullOrEmpty(target.Input) ? "auto" : target.Input;
                if (target.Kind == "auto")
                {
                    warnings.Add("Network " + NetworkLabel(network) + " uses " + symbol + "; the catalog restricts it to " +
                                 string.Join("/", models) + " v" + (StringToken(entry["min_firmware"]) ?? "?") +
                                 "+. Confirm the target CPU.");
                }
                else if (target.Kind == "unknown")
                {
                    if (!hasModelMap)
                    {
                        var supported = supportedModels.Contains(targetLabel.ToUpperInvariant());
                        if (!supported)
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "target-cpu-unsupported",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; target CPU " +
                                          targetLabel + " is not in the supported list " + string.Join("/", models),
                                NetworkId = network.Id
                            });
                        }
                        else if (!string.IsNullOrEmpty(firmware) && !string.IsNullOrEmpty(StringToken(entry["min_firmware"])) &&
                                 !VersionAtLeast(firmware, StringToken(entry["min_firmware"])))
                        {
                            violations.Add(new GateViolation
                            {
                                Code = "target-firmware-unsupported",
                                Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; target firmware " +
                                          firmware + " is older than the required " + StringToken(entry["min_firmware"]),
                                NetworkId = network.Id
                            });
                        }
                    }
                }
                else
                {
                    var supported = hasModelMap
                        ? models.Any(model => target.Aliases.Contains(model.Trim().ToUpperInvariant()))
                        : supportedModels.Contains(targetLabel.ToUpperInvariant());
                    var minimum = StringToken(entry["min_firmware"]);
                    if (!supported)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "target-cpu-unsupported",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; target " + targetLabel +
                                      " is not in the supported list " + string.Join("/", models),
                            NetworkId = network.Id
                        });
                    }
                    else if (!string.IsNullOrEmpty(firmware) && !string.IsNullOrEmpty(minimum) &&
                             !VersionAtLeast(firmware, minimum))
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "target-firmware-unsupported",
                            Message = "Network " + NetworkLabel(network) + " uses " + symbol + "; target firmware " +
                                      firmware + " is older than the required " + minimum,
                            NetworkId = network.Id
                        });
                    }
                    else
                    {
                        warnings.Add("Network " + NetworkLabel(network) + " uses " + symbol + "; target " + targetLabel +
                                     (string.IsNullOrEmpty(firmware) ? string.Empty : " v" + firmware) + " matches " +
                                     string.Join("/", models) + " v" + (minimum ?? "?") + "+.");
                    }
                }
            }
            if (instructionFamilies != null && familyColumns.Count > 0)
            {
                var family = InstructionFamilyParser.Check(instructionFamilies, symbol, familyColumns);
                if (family.Status == "unsupported")
                {
                    violations.Add(new GateViolation
                    {
                        Code = "instruction-family-unsupported",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol + ", which is not supported on " +
                                  string.Join("/", familyColumns) + " according to catalog/instruction-families.csv",
                        NetworkId = network.Id
                    });
                }
                else if (family.Status == "partial")
                {
                    violations.Add(new GateViolation
                    {
                        Code = "instruction-family-partial",
                        Message = "Network " + NetworkLabel(network) + " uses " + symbol +
                                  ", which is supported on only some of " + string.Join("/", familyColumns) +
                                  " according to catalog/instruction-families.csv",
                        NetworkId = network.Id
                    });
                }
                else if (family.Status == "unknown")
                {
                    warnings.Add("Network " + NetworkLabel(network) + " uses " + symbol +
                                 "; no family row was found in catalog/instruction-families.csv for " +
                                 string.Join("/", familyColumns) + ", so family support is unrecorded.");
                }
            }
            var expectedApi = NumberToken(entry["api_num"]);
            if (double.IsNaN(api) || double.IsInfinity(api) || !expectedApi.HasValue || api != expectedApi.Value)
            {
                violations.Add(new GateViolation
                {
                    Code = "api-mismatch",
                    Message = "Network " + NetworkLabel(network) + " uses " + symbol + " with API_NUM=" +
                              Field(node, "API_NUM") + ", expected " +
                              FormatNumber(expectedApi.HasValue ? expectedApi.Value : double.NaN),
                    NetworkId = network.Id
                });
            }
        }

        private static void CheckComparison(
            ParsedNode node,
            ParsedNetwork network,
            Dictionary<string, JObject> allowed,
            List<GateViolation> violations)
        {
            var symbol = Field(node, "SYMB");
            var api = PouParser.JsNumber(Field(node, "API_NUM", "NaN"));
            if (!allowed.ContainsKey(symbol))
            {
                violations.Add(new GateViolation
                {
                    Code = "comparison-unverified",
                    Message = "Network " + NetworkLabel(network) + " uses comparison \"" + symbol + "\", which is not verified",
                    NetworkId = network.Id
                });
                return;
            }
            if (api != -1)
            {
                violations.Add(new GateViolation
                {
                    Code = "api-mismatch",
                    Message = "Network " + NetworkLabel(network) + " uses comparison \"" + symbol + "\" with API_NUM=" +
                              Field(node, "API_NUM") + ", expected -1",
                    NetworkId = network.Id
                });
            }
        }

        private static void CheckFbCall(
            ParsedNode node,
            ParsedNetwork network,
            List<ParsedNode> nodes,
            int nodeIndex,
            Dictionary<string, DeclaredVariable> declared,
            List<string> knownFbTypes,
            Dictionary<string, FbInterface> knownFbInterfaces,
            bool strictFbInterfaces,
            List<GateViolation> violations,
            List<string> warnings)
        {
            var fbType = Field(node, "SYMB").Trim();
            var instance = Field(node, "DEV_NAME").Trim();
            var api = PouParser.JsNumber(Field(node, "API_NUM", "NaN"));
            if (fbType.Length == 0)
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-call-missing-type",
                    Message = "Network " + NetworkLabel(network) + " has a TYPE=8 FB call without SYMB",
                    NetworkId = network.Id
                });
            }
            if (instance.Length == 0)
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-call-missing-instance",
                    Message = "Network " + NetworkLabel(network) + " has a TYPE=8 FB call without DEV_NAME",
                    NetworkId = network.Id
                });
            }
            if (!double.IsNaN(api) && !double.IsInfinity(api) && api != -1)
            {
                violations.Add(new GateViolation
                {
                    Code = "api-mismatch",
                    Message = "Network " + NetworkLabel(network) + " calls " + (fbType.Length > 0 ? fbType : "an FB") +
                              " with API_NUM=" + Field(node, "API_NUM") + ", expected -1",
                    NetworkId = network.Id
                });
            }
            if (fbType.Length == 0 || instance.Length == 0)
            {
                return;
            }
            if (!declared.TryGetValue(instance, out var variable))
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-instance-undeclared",
                    Message = "Network " + NetworkLabel(network) + " calls " + fbType + " through undeclared instance \"" +
                              instance + "\"",
                    NetworkId = network.Id
                });
            }
            else if (ReservedNames.NormalizeIdentifier(variable.Type) != ReservedNames.NormalizeIdentifier(fbType))
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-instance-type-mismatch",
                    Message = "Network " + NetworkLabel(network) + " calls " + fbType + " through \"" + instance +
                              "\", which is declared as " + variable.Type,
                    NetworkId = network.Id
                });
            }
            else if (variable.Scope != "VAR")
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-instance-scope",
                    Message = "Network " + NetworkLabel(network) + " uses \"" + instance +
                              "\" as an FB instance, but its scope is " + variable.Scope + "; use VAR",
                    NetworkId = network.Id
                });
            }

            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in knownFbTypes)
            {
                known.Add(ReservedNames.NormalizeIdentifier(name));
            }
            foreach (var iface in knownFbInterfaces.Values)
            {
                known.Add(ReservedNames.NormalizeIdentifier(iface.Name));
            }
            if (known.Count == 0)
            {
                if (!strictFbInterfaces)
                {
                    warnings.Add("Network " + NetworkLabel(network) + " calls " + fbType +
                                 "; the FB type is not part of this build bundle. Confirm it exists in the target ISPSoft project.");
                }
            }
            else if (!known.Contains(ReservedNames.NormalizeIdentifier(fbType)))
            {
                var labels = new List<string>(knownFbTypes);
                labels.AddRange(knownFbInterfaces.Values.Select(iface => iface.Name));
                violations.Add(new GateViolation
                {
                    Code = "fb-type-unknown",
                    Message = "Network " + NetworkLabel(network) + " calls " + fbType +
                              ", which has no interface in this build bundle (" + string.Join(", ", labels) + ")",
                    NetworkId = network.Id
                });
            }

            if (!knownFbInterfaces.TryGetValue(ReservedNames.NormalizeIdentifier(fbType), out var ifaceEntry))
            {
                if (strictFbInterfaces)
                {
                    violations.Add(new GateViolation
                    {
                        Code = "fb-interface-required",
                        Message = "Network " + NetworkLabel(network) + " calls " + fbType +
                                  ", but no verified interface is available. Attach the FB, declare its pins from the approved spec, or read it with explicit user approval.",
                        NetworkId = network.Id
                    });
                }
                else
                {
                    warnings.Add("Network " + NetworkLabel(network) + " calls " + fbType +
                                 "; its pin signature is not verified against a known interface.");
                }
                return;
            }

            var pins = FbCallPins(nodes, nodeIndex);
            var expectedInputs = ifaceEntry.Inputs ?? new List<FbInterfacePin>();
            var expectedOutputs = ifaceEntry.Outputs ?? new List<FbInterfacePin>();
            if (pins.Inputs.Count != expectedInputs.Count)
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-pin-count",
                    Message = "Network " + NetworkLabel(network) + " passes " + pins.Inputs.Count + " input pin(s) to " +
                              fbType + ", but its interface declares " + expectedInputs.Count + " (" +
                              string.Join(", ", expectedInputs.Select(pin => pin.Name)) + ").",
                    NetworkId = network.Id
                });
            }
            if (pins.Outputs.Count != expectedOutputs.Count)
            {
                violations.Add(new GateViolation
                {
                    Code = "fb-pin-count",
                    Message = "Network " + NetworkLabel(network) + " maps " + pins.Outputs.Count + " output pin(s) from " +
                              fbType + ", but its interface declares " + expectedOutputs.Count + " (" +
                              string.Join(", ", expectedOutputs.Select(pin => pin.Name)) + ").",
                    NetworkId = network.Id
                });
            }
            if (ifaceEntry.Source == "library")
            {
                warnings.Add("Network " + NetworkLabel(network) + " calls " + fbType +
                             "; its interface came from the shared library, not from this chat or an attachment.");
            }
        }

        private sealed class FbPins
        {
            public List<string> Inputs { get; set; } = new List<string>();
            public List<string> Outputs { get; set; } = new List<string>();
        }

        private static FbPins FbCallPins(List<ParsedNode> nodes, int index)
        {
            return new FbPins
            {
                Inputs = index > 0 && nodes[index - 1].Type == 11
                    ? new List<string>(nodes[index - 1].Operands)
                    : new List<string>(),
                Outputs = index + 1 < nodes.Count && nodes[index + 1].Type == 12
                    ? new List<string>(nodes[index + 1].Operands)
                    : new List<string>()
            };
        }

        internal static string ReservedReason(string kind)
        {
            switch (kind)
            {
                case "instruction":
                    return "ISPSoft instruction code";
                case "device":
                    return "ISPSoft device name";
                case "type":
                    return "IEC data type";
                case "function":
                    return "IEC standard function";
                case "functionBlock":
                    return "IEC standard function block";
                case "special":
                    return "name reserved by ISPSoft";
                default:
                    return "IEC keyword";
            }
        }

        internal static string NetworkLabel(ParsedNetwork network)
        {
            return FormatNumber(network.Id);
        }

        internal static string FormatNumber(double value)
        {
            if (double.IsNaN(value))
            {
                return "NaN";
            }
            if (double.IsPositiveInfinity(value))
            {
                return "Infinity";
            }
            if (double.IsNegativeInfinity(value))
            {
                return "-Infinity";
            }
            if (Math.Abs(value - Math.Round(value)) < 1e-12)
            {
                return ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture);
            }
            return value.ToString("0.############", CultureInfo.InvariantCulture);
        }

        internal static string Field(ParsedNode node, string key, string fallback = "")
        {
            return node.Fields.TryGetValue(key, out var value) ? value : fallback;
        }

        internal static string StringToken(JToken token)
        {
            return token != null && token.Type == JTokenType.String ? token.Value<string>() : null;
        }

        internal static bool BoolToken(JToken token)
        {
            return token != null && token.Type == JTokenType.Boolean && token.Value<bool>();
        }

        internal static double? NumberToken(JToken token)
        {
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                return null;
            }
            return token.Value<double>();
        }

        internal static List<string> StringArray(JToken token)
        {
            var result = new List<string>();
            if (token is JArray array)
            {
                foreach (var item in array)
                {
                    if (item.Type == JTokenType.String)
                    {
                        result.Add(item.Value<string>());
                    }
                }
            }
            return result;
        }

        private static Dictionary<string, JObject> VerifiedEntries(JObject section)
        {
            var result = new Dictionary<string, JObject>(StringComparer.Ordinal);
            if (section == null)
            {
                return result;
            }
            foreach (var property in section.Properties())
            {
                if (property.Value is JObject entry && StringToken(entry["status"]) == "verified")
                {
                    result[property.Name] = entry;
                }
            }
            return result;
        }

        internal static List<string> Roles(JObject entry, string key)
        {
            return entry == null ? new List<string>() : StringArray(entry[key]);
        }

        internal static int? IntToken(JToken token)
        {
            var value = NumberToken(token);
            return value.HasValue ? (int)value.Value : (int?)null;
        }

        private static bool VersionAtLeast(string actual, string minimum)
        {
            var left = actual.Split('.').Select(part =>
                int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0).ToList();
            var right = minimum.Split('.').Select(part =>
                int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0).ToList();
            var length = Math.Max(left.Count, right.Count);
            for (var index = 0; index < length; index++)
            {
                var a = index < left.Count ? left[index] : 0;
                var b = index < right.Count ? right[index] : 0;
                if (a > b)
                {
                    return true;
                }
                if (a < b)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
