using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ispsoft.Core.Ispsoft;

namespace Ispsoft.Core.Gate
{
    public static partial class CatalogGate
    {
        private static void CheckOutputs(ParsedNetwork network, List<GateViolation> violations)
        {
            var outputs = 0;
            var nodes = network.Out;
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                if (node.Type == 11)
                {
                    outputs++;
                    if (index + 1 < nodes.Count && nodes[index + 1].Type == 10)
                    {
                        violations.Add(new GateViolation
                        {
                            Code = "comparison-output",
                            Message = "Network " + NetworkLabel(network) +
                                      " uses a comparison chain as its output; use a coil or an instruction",
                            NetworkId = network.Id
                        });
                    }
                    index += 3;
                }
                else if (node.Type == 13 || node.Type == 15 || node.Type == 16)
                {
                    outputs++;
                }
            }
            if (outputs == 0)
            {
                violations.Add(new GateViolation
                {
                    Code = "no-output",
                    Message = "Network " + NetworkLabel(network) + " has no output element (coil or instruction)",
                    NetworkId = network.Id
                });
            }
            else if (outputs > 1)
            {
                violations.Add(new GateViolation
                {
                    Code = "multiple-outputs",
                    Message = "Network " + NetworkLabel(network) + " has " + outputs +
                              " output elements; the project rule is one output per network",
                    NetworkId = network.Id
                });
            }
        }

        // An FB call (TYPE=8) is a series element. ISPSoft draws the output
        // column as a dangling branch when the chain lives in OUTLINK, so a
        // Program must keep the call in ROOTLINK and use OUTLINK only for a
        // coil/ENO or a terminal instruction chain.
        private static void CheckOutputPlacement(
            ParsedNetwork network,
            bool isProgram,
            List<GateViolation> violations)
        {
            if (!isProgram)
            {
                return;
            }
            foreach (var node in network.Out)
            {
                if (node.Type != 8)
                {
                    continue;
                }
                violations.Add(new GateViolation
                {
                    Code = "fb-call-in-outlink",
                    Message = "Network " + NetworkLabel(network) +
                              " places an FB call chain in OUTLINK; an FB call is a series element and belongs in ROOTLINK. " +
                              "Move the fbcall node to root and leave out empty, or put an ENO coil in out.",
                    NetworkId = network.Id
                });
                return;
            }
        }

        private static void CheckDefinitionText(
            string text,
            string pouName,
            bool isProgram,
            List<GateViolation> violations)
        {
            var nameMatch = DefinitionNamePattern.Match(text ?? string.Empty);
            if (nameMatch.Success && nameMatch.Groups[1].Value != pouName)
            {
                violations.Add(new GateViolation
                {
                    Code = "definition-name",
                    Message = "The definition declares Name='" + nameMatch.Groups[1].Value +
                              "' but the generated POU is \"" + pouName + "\""
                });
            }
            if (!NewFbNetworkPattern.IsMatch(text ?? string.Empty))
            {
                violations.Add(new GateViolation
                {
                    Code = "definition-empty",
                    Message = "The definition does not create any network"
                });
            }

            if (!isProgram)
            {
                foreach (Match match in DefinitionGlobalLiteral.Matches(text ?? string.Empty))
                {
                    violations.Add(new GateViolation
                    {
                        Code = "global-address",
                        Message = "The definition uses the global device address \"" + match.Groups[1].Value + "\""
                    });
                }
            }

            if (DangerousCommand.IsMatch(text ?? string.Empty))
            {
                violations.Add(new GateViolation
                {
                    Code = "forbidden-command",
                    Message = "The definition contains a command that is not allowed in an FB definition"
                });
            }
        }
    }
}
