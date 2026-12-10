using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Model;
using Ispsoft.Core.Packaging;

namespace Ispsoft.Core.Definitions
{
    public sealed class ValidationReport
    {
        public List<DefinitionIssue> Errors { get; } = new List<DefinitionIssue>();
        public List<DefinitionIssue> Warnings { get; } = new List<DefinitionIssue>();
        public List<ReservedIssue> Reserved { get; } = new List<ReservedIssue>();

        public bool Ok
        {
            get { return Errors.Count == 0 && Reserved.Count == 0; }
        }
    }

    /// <summary>
    /// Schema + semantic validation for JSON definitions.
    /// Catalog-dependent checks (instruction families, operand ranges, timers in
    /// FBs) belong to the catalog gate, not here.
    /// </summary>
    public static class DefinitionValidator
    {
        private static readonly Regex NamePattern =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,30}$", RegexOptions.CultureInvariant);

        private static readonly Regex ArrayTypePattern =
            new Regex(@"^ARRAY\s*\[\s*\d+\s*\]\s+OF\s+\S.*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex DevicePattern =
            new Regex(@"^(?:SM|SD|SR|SF|S|X|Y|M|D|T|C)\d+[A-Z]?(?:\.[0-7])?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly string[] Scopes =
        {
            "VAR_INPUT", "VAR_OUTPUT", "VAR", "VAR_IN_OUT"
        };

        public static ValidationReport Validate(PouDefinition definition)
        {
            var report = new ValidationReport();
            if (definition == null)
            {
                report.Errors.Add(new DefinitionIssue("invalid-definition", "Definition is missing.",
                    expected: "JSON object"));
                return report;
            }

            ValidateName(definition, report);
            if (definition.Kind != "fb" && definition.Kind != "prg")
            {
                report.Errors.Add(new DefinitionIssue("invalid-kind",
                    "kind must be \"fb\" or \"prg\".",
                    "kind",
                    expected: "one of: fb, prg",
                    allowed: new[] { "fb", "prg" },
                    suggestion: "Set kind to \"fb\" for a Function Block or \"prg\" for a Program."));
            }
            if (!IsAscii(definition.Comment))
            {
                report.Errors.Add(new DefinitionIssue("non-ascii",
                    "POU comment must be ASCII.",
                    "comment",
                    expected: "ASCII text",
                    suggestion: "Replace non-ASCII characters with ASCII equivalents."));
            }

            ValidateVariables(definition, report);
            ValidateNetworks(definition, report);
            CollectReserved(definition, report);
            return report;
        }

        private static void ValidateName(PouDefinition definition, ValidationReport report)
        {
            var name = definition.Name ?? string.Empty;
            if (name.Length == 0)
            {
                report.Errors.Add(new DefinitionIssue("invalid-name", "POU name is required.", "name",
                    expected: "identifier matching ^[A-Za-z_][A-Za-z0-9_]{0,30}$",
                    suggestion: "Use a name such as FB_MOTOR or MAIN."));
            }
            else if (!NamePattern.IsMatch(name))
            {
                report.Errors.Add(new DefinitionIssue("invalid-name",
                    "POU name must match ^[A-Za-z_][A-Za-z0-9_]{0,30}$.", "name",
                    expected: "identifier matching ^[A-Za-z_][A-Za-z0-9_]{0,30}$",
                    suggestion: "Use letters, digits and underscore; start with a letter or underscore; max 31 characters."));
            }
        }

        private static void ValidateVariables(PouDefinition definition, ValidationReport report)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var variables = definition.Variables ?? new List<PouVariable>();
            for (var index = 0; index < variables.Count; index++)
            {
                var variable = variables[index];
                var path = "variables[" + index + "]";
                if (variable == null)
                {
                    report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                        "Variable entry is null.", path));
                    continue;
                }

                var name = (variable.Name ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    report.Errors.Add(new DefinitionIssue("invalid-identifier",
                        "Variable name is required.", path + ".name",
                        expected: "identifier matching ^[A-Za-z_][A-Za-z0-9_]{0,30}$",
                        suggestion: "Give the variable a name such as RUN or ALARM."));
                }
                else
                {
                    if (!NamePattern.IsMatch(name))
                    {
                        report.Errors.Add(new DefinitionIssue("invalid-identifier",
                            "Variable name must match ^[A-Za-z_][A-Za-z0-9_]{0,30}$.",
                            path + ".name",
                            expected: "identifier matching ^[A-Za-z_][A-Za-z0-9_]{0,30}$",
                            suggestion: "Use letters, digits and underscore; start with a letter or underscore."));
                    }
                    if (!seen.Add(name))
                    {
                        report.Errors.Add(new DefinitionIssue("duplicate-variable",
                            "Duplicate variable '" + name + "'.", path + ".name",
                            expected: "unique variable name",
                            suggestion: "Rename one of the duplicate variables."));
                    }
                }

                var scope = (variable.Scope ?? string.Empty).Trim().ToUpperInvariant();
                if (Array.IndexOf(Scopes, scope) < 0)
                {
                    report.Errors.Add(new DefinitionIssue("invalid-scope",
                        "scope must be VAR_INPUT, VAR_OUTPUT, VAR or VAR_IN_OUT.",
                        path + ".scope",
                        expected: "one of: VAR_INPUT, VAR_OUTPUT, VAR, VAR_IN_OUT",
                        allowed: Scopes));
                }

                if (!IsValidType(variable.Type))
                {
                    report.Errors.Add(new DefinitionIssue("invalid-type",
                        "Variable type is empty, malformed or contains a line break.",
                        path + ".type",
                        expected: "BOOL, WORD, REAL, ARRAY [n] OF <type>, or another single-line type",
                        suggestion: "Use a non-empty type on one line."));
                }

                if (!IsAscii(variable.Comment))
                {
                    report.Errors.Add(new DefinitionIssue("non-ascii",
                        "Variable comment must be ASCII.", path + ".comment",
                        expected: "ASCII text",
                        suggestion: "Replace non-ASCII characters with ASCII equivalents."));
                }

                var device = (variable.Device ?? string.Empty).Trim();
                if (device.Length > 0)
                {
                    if (definition.Kind != "prg" || scope != "VAR")
                    {
                        report.Errors.Add(new DefinitionIssue("device-not-allowed",
                            "A device is allowed only for kind=prg variables with scope=VAR.",
                            path + ".device",
                            expected: "empty device for an FB or non-VAR scope",
                            suggestion: "Remove the device field; FB bodies stay symbolic."));
                    }
                    else if (!DevicePattern.IsMatch(device))
                    {
                        report.Errors.Add(new DefinitionIssue("invalid-device",
                            "Device '" + device + "' is not a valid global device address.",
                            path + ".device",
                            expected: "global device address such as Y0, M100 or D100",
                            suggestion: "Use a device from the target CPU device range."));
                    }
                }
            }
        }

        private static void ValidateNetworks(PouDefinition definition, ValidationReport report)
        {
            var networks = definition.Networks ?? new List<PouNetwork>();
            if (networks.Count == 0)
            {
                report.Errors.Add(new DefinitionIssue("missing-network",
                    "Definition must contain at least one network.", "networks",
                    expected: "at least one network",
                    suggestion: "Add a network with title, root and out."));
                return;
            }

            for (var index = 0; index < networks.Count; index++)
            {
                var network = networks[index];
                var path = "networks[" + index + "]";
                if (network == null)
                {
                    report.Errors.Add(new DefinitionIssue("invalid-network",
                        "Network entry is null.", path));
                    continue;
                }

                if (!IsCp1252(network.Title) || HasControlCharacters(network.Title))
                {
                    report.Errors.Add(new DefinitionIssue("non-cp1252",
                        "Network title must be representable in CP1252 and free of line breaks.",
                        path + ".title",
                        expected: "CP1252-encodable single-line text",
                        suggestion: "Use ASCII or another CP1252 character."));
                }
                if (!IsCp1252(network.Label) || HasControlCharacters(network.Label))
                {
                    report.Errors.Add(new DefinitionIssue("non-cp1252",
                        "Network label must be representable in CP1252 and free of line breaks.",
                        path + ".label",
                        expected: "CP1252-encodable single-line text",
                        suggestion: "Use ASCII or another CP1252 character."));
                }

                var root = network.Root ?? new List<PouNode>();
                var output = network.Out ?? new List<PouNode>();
                if (root.Count == 0 && output.Count == 0)
                {
                    report.Errors.Add(new DefinitionIssue("empty-network",
                        "Network '" + (network.Title ?? string.Empty) + "' is empty.", path,
                        expected: "non-empty root or out array",
                        suggestion: "Add a contact to root and an output element to out."));
                }
                if (definition.Kind == "fb" && output.Count == 0)
                {
                    report.Errors.Add(new DefinitionIssue("network-without-output",
                        "FB network '" + (network.Title ?? string.Empty) +
                        "' needs at least one output element.", path + ".out",
                        expected: "at least one coil or instruction",
                        suggestion: "Add an out node such as a coil or instruction."));
                }
                if (definition.Kind == "prg" && ContainsFbCall(output))
                {
                    report.Errors.Add(new DefinitionIssue("fb-call-in-out",
                        "Program network '" + (network.Title ?? string.Empty) +
                        "' places an FB call in out. An FB call is a series element and belongs in root.",
                        path + ".out",
                        expected: "fbcall in root",
                        suggestion: "Move the fbcall node to root; use out only for a coil/ENO or a terminal instruction chain."));
                }

                ValidateNodes(root, path + ".root", report);
                ValidateNodes(output, path + ".out", report);
            }
        }

        private static bool ContainsFbCall(IEnumerable<PouNode> nodes)
        {
            foreach (var node in nodes ?? Enumerable.Empty<PouNode>())
            {
                if (node == null)
                {
                    continue;
                }
                if (node.Kind == PouNode.FbCall)
                {
                    return true;
                }
                if (node.Kind == PouNode.Branch || node.Kind == PouNode.OutBranch)
                {
                    foreach (var leg in node.Legs ?? new List<PouLeg>())
                    {
                        if (leg != null && ContainsFbCall(leg.Items))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static void ValidateNodes(IEnumerable<PouNode> nodes, string path, ValidationReport report)
        {
            var index = 0;
            foreach (var node in nodes ?? Enumerable.Empty<PouNode>())
            {
                var nodePath = path + "[" + index + "]";
                index++;
                if (node == null)
                {
                    report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                        "Node entry is null.", nodePath,
                        expected: "JSON object",
                        suggestion: "Remove the null entry or replace it with a node object."));
                    continue;
                }

                switch (node.Kind)
                {
                    case PouNode.No:
                    case PouNode.Nc:
                    case PouNode.Ldp:
                    case PouNode.Ldf:
                    case PouNode.Out:
                    case PouNode.Set:
                    case PouNode.Rst:
                        if (string.IsNullOrWhiteSpace(node.Device))
                        {
                            report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                                "Contact/coil node needs a device.", nodePath + ".device",
                                expected: "symbolic variable or device name",
                                suggestion: "Add a device field, for example \"RUN\" or \"X0\"."));
                        }
                        break;

                    case PouNode.Inv:
                        break;

                    case PouNode.Cmp:
                        RequireText(node.Operator, "cmp node needs an operator.", nodePath + ".operator", report,
                            allowed: new[] { "=", "<>", "<", ">", "<=", ">=" });
                        RequireText(node.A, "cmp node needs operand a.", nodePath + ".a", report);
                        RequireText(node.B, "cmp node needs operand b.", nodePath + ".b", report);
                        break;

                    case PouNode.Inst:
                        RequireText(node.Symbol, "inst node needs a symbol.", nodePath + ".symbol", report);
                        if (!node.Api.HasValue)
                        {
                            report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                                "inst node needs an api number.", nodePath + ".api",
                                expected: "integer API number from the catalog",
                                suggestion: "Look up the instruction with catalog and copy its api_num."));
                        }
                        break;

                    case PouNode.FbCall:
                        RequireText(node.Symbol, "fbcall node needs an FB type symbol.",
                            nodePath + ".symbol", report);
                        RequireText(node.Instance, "fbcall node needs an instance.",
                            nodePath + ".instance", report);
                        break;

                    case PouNode.Branch:
                    case PouNode.OutBranch:
                        var legs = node.Legs ?? new List<PouLeg>();
                        if (legs.Count < 2)
                        {
                            report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                                "A branch needs at least two legs.", nodePath + ".legs",
                                expected: "at least two legs",
                                suggestion: "Add a second leg with its own items array."));
                        }
                        for (var legIndex = 0; legIndex < legs.Count; legIndex++)
                        {
                            var leg = legs[legIndex];
                            if (leg == null)
                            {
                                report.Errors.Add(new DefinitionIssue("invalid-node-shape",
                                    "Branch leg is null.", nodePath + ".legs[" + legIndex + "]"));
                                continue;
                            }
                            ValidateNodes(leg.Items, nodePath + ".legs[" + legIndex + "].items", report);
                        }
                        break;

                    default:
                        var kinds = new[]
                        {
                            PouNode.No, PouNode.Nc, PouNode.Ldp, PouNode.Ldf, PouNode.Inv,
                            PouNode.Out, PouNode.Set, PouNode.Rst, PouNode.Cmp, PouNode.Inst,
                            PouNode.FbCall, PouNode.Branch, PouNode.OutBranch
                        };
                        report.Errors.Add(new DefinitionIssue("unknown-node-kind",
                            "Unknown node kind '" + (node.Kind ?? string.Empty) + "'.",
                            nodePath + ".kind",
                            expected: "one of the supported node kinds",
                            allowed: kinds,
                            suggestion: "Use one of: " + string.Join(", ", kinds) + "."));
                        break;
                }
            }
        }

        private static void RequireText(
            string value,
            string message,
            string path,
            ValidationReport report,
            IEnumerable<string> allowed = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                report.Errors.Add(new DefinitionIssue("invalid-node-shape", message, path,
                    expected: allowed != null && allowed.Count() > 0
                        ? "one of: " + string.Join(", ", allowed)
                        : "non-empty text",
                    allowed: allowed));
            }
        }

        private static void CollectReserved(PouDefinition definition, ValidationReport report)
        {
            foreach (var issue in ReservedNames.Collect(definition))
            {
                report.Reserved.Add(issue);
                string path;
                if (string.Equals(issue.Scope, "POU", StringComparison.OrdinalIgnoreCase))
                {
                    path = "name";
                }
                else
                {
                    var index = IndexOfVariable(definition, issue.Name);
                    path = index >= 0 ? "variables[" + index + "].name" : "name";
                }
                var suggestions = ReservedNames.SuggestNameAlternatives(issue.Name, issue.Scope);
                report.Errors.Add(new DefinitionIssue("reserved-name",
                    "'" + issue.Name + "' is a reserved " + issue.Kind + " name.",
                    path,
                    expected: "non-reserved identifier",
                    suggestion: suggestions.Count > 0
                        ? "Use a different name, for example: " + string.Join(", ", suggestions) + "."
                        : "Use a different name that is not an ISPSoft/IEC keyword, type, instruction or device."));
            }
        }

        private static int IndexOfVariable(PouDefinition definition, string name)
        {
            var variables = definition.Variables ?? new List<PouVariable>();
            for (var index = 0; index < variables.Count; index++)
            {
                if (variables[index] != null &&
                    string.Equals(variables[index].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }
            return -1;
        }

        private static bool IsValidType(string type)
        {
            var text = (type ?? string.Empty).Trim();
            if (text.Length == 0 || HasControlCharacters(text))
            {
                return false;
            }
            if (text.StartsWith("ARRAY", StringComparison.OrdinalIgnoreCase))
            {
                return ArrayTypePattern.IsMatch(text);
            }
            return true;
        }

        private static bool IsAscii(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }
            foreach (var ch in text)
            {
                if (ch > 0x7F)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsCp1252(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }
            try
            {
                Cp1252.Encode(text);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static bool HasControlCharacters(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            foreach (var ch in text)
            {
                if (ch < 0x20 && ch != '\t')
                {
                    return true;
                }
            }
            return false;
        }
    }
}
