using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ispsoft.Core.Model;
using Ispsoft.Core.Packaging;

namespace Ispsoft.Core.Ispsoft
{
    public sealed class LadderEncodeResult
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Text { get; set; }
        public byte[] Bytes { get; set; }
    }

    /// <summary>
    /// Source writer for the ISPSoft POU text format.
    /// Produces the CP1252 .src.txt bytes ISPSoft 3.22 stores for a ladder POU.
    /// </summary>
    public static class LadderEncoder
    {
        public const string NewLine = "\r\n";

        private sealed class FolderInfo
        {
            public string Folder;
            public string Tag;
            public string Path;
            public int ContentType;
            public int PType;
        }

        public static LadderEncodeResult Encode(PouDefinition definition)
        {
            var text = EncodeText(definition);
            return new LadderEncodeResult
            {
                Name = definition.Name,
                Kind = NormalizeKind(definition.Kind),
                Text = text,
                Bytes = Cp1252.Encode(text)
            };
        }

        public static string EncodeText(PouDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            var kind = NormalizeKind(definition.Kind);
            var info = FolderInfoFor(kind);
            var name = definition.Name ?? string.Empty;
            var sb = new StringBuilder();

            sb.Append("<GroupPOUFolder>").Append(NewLine);
            sb.Append('<').Append(info.Tag).Append('>').Append(NewLine);
            sb.Append("<FolderContent>").Append(NewLine);
            sb.Append("ContentType=").Append(info.ContentType.ToString(CultureInfo.InvariantCulture)).Append(NewLine);
            sb.Append("ContentName=").Append(name).Append(" [").Append(info.Folder).Append(",LD]").Append(NewLine);
            sb.Append("ContentPath=").Append(info.Path).Append('/').Append(name).Append(" [")
                .Append(info.Folder).Append(",LD]").Append(NewLine);
            sb.Append("</FolderContent>").Append(NewLine);
            sb.Append("</").Append(info.Tag).Append('>').Append(NewLine);
            sb.Append("</GroupPOUFolder>").Append(NewLine);
            sb.Append("<POU>").Append(NewLine);
            sb.Append("P_Name=").Append(name).Append(NewLine);
            sb.Append("P_En_Eno=").Append(definition.EnEno.HasValue && !definition.EnEno.Value ? "FALSE" : "TRUE")
                .Append(NewLine);
            sb.Append("P_Last_Chg=").Append(NewLine);
            sb.Append("P_type=").Append(info.PType.ToString(CultureInfo.InvariantCulture)).Append(NewLine);
            sb.Append("P_Rtn_Type=").Append(NewLine);
            sb.Append("P_Lang=1").Append(NewLine);
            sb.Append("P_Step=0").Append(NewLine);
            sb.Append("P_Version=").Append(definition.Version ?? "1.00").Append(NewLine);
            sb.Append("P_DeltaFB=FALSE").Append(NewLine);
            sb.Append("P_Security=").Append(NewLine);
            sb.Append("P_Active=TRUE").Append(NewLine);
            sb.Append("P_Priority=9999").Append(NewLine);
            sb.Append("P_DFBName=").Append(NewLine);
            sb.Append("(*").Append(NewLine);
            sb.Append(definition.Comment ?? string.Empty).Append(NewLine);
            sb.Append("*)").Append(NewLine);

            AppendVariables(sb, definition.Variables ?? new List<PouVariable>());
            sb.Append("<VAR_EXTERN>").Append(NewLine);
            sb.Append("</VAR_EXTERN>").Append(NewLine);
            sb.Append("<VAR_EXTERN_C>").Append(NewLine);
            sb.Append("</VAR_EXTERN_C>").Append(NewLine);

            var id = 1;
            foreach (var network in definition.Networks ?? new List<PouNetwork>())
            {
                AppendNetwork(sb, network, id);
                id++;
            }

            sb.Append("</POU>").Append(NewLine);
            return sb.ToString();
        }

        private static void AppendVariables(StringBuilder sb, List<PouVariable> variables)
        {
            sb.Append("<LOCAL_VAR>").Append(NewLine);
            if (variables.Count > 0)
            {
                sb.Append("<VAR>").Append(NewLine);
                foreach (var variable in variables)
                {
                    AppendVariable(sb, variable);
                }
                sb.Append("</VAR>").Append(NewLine);
            }
            sb.Append("</LOCAL_VAR>").Append(NewLine);
        }

        private static void AppendVariable(StringBuilder sb, PouVariable variable)
        {
            var device = (variable.Device ?? string.Empty).Trim();
            var address = device.Length > 0 ? "[@" + device + "@]" : "[@@]";
            var initial = variable.Initial ?? DefaultInitial(variable.Type, variable.Scope);
            var comment = variable.Comment ?? string.Empty;

            sb.Append('{').Append(NewLine);
            sb.Append(variable.Name ?? string.Empty).Append(" : ").Append(variable.Type ?? string.Empty)
                .Append(" := ").Append(initial).Append(' ').Append(address)
                .Append(" {").Append(variable.Scope ?? string.Empty).Append('}')
                .Append(NewLine);
            sb.Append("(*").Append(NewLine);
            sb.Append(comment).Append(NewLine);
            sb.Append("*)").Append(NewLine);
            sb.Append('}').Append(NewLine);
        }

        private static void AppendNetwork(StringBuilder sb, PouNetwork network, int id)
        {
            var label = network.Label ?? string.Empty;
            if (label.Length > 0 && !label.EndsWith(":", StringComparison.Ordinal))
            {
                label += ":";
            }

            sb.Append("<NETWORK_START>").Append(NewLine);
            sb.Append("<PROPERTIES_START>").Append(NewLine);
            sb.Append("NET_ID=").Append(id.ToString(CultureInfo.InvariantCulture)).Append(NewLine);
            sb.Append("NET_LABEL=").Append(label).Append(NewLine);
            sb.Append("NET_ACTIVE=TRUE").Append(NewLine);
            sb.Append("NET_BOOKMARK=FALSE").Append(NewLine);
            sb.Append("NET_MODIFY=").Append(network.Modified ? "TRUE" : "FALSE").Append(NewLine);
            sb.Append("NET_FOLD=FALSE").Append(NewLine);
            sb.Append("(*").Append(NewLine);
            sb.Append(network.Title ?? string.Empty).Append(NewLine);
            sb.Append("*)").Append(NewLine);
            sb.Append("<PROPERTIES_END>").Append(NewLine);
            sb.Append("<ROOTLINK_START>").Append(NewLine);
            sb.Append(ListText(network.Root));
            sb.Append("<ROOTLINK_END>").Append(NewLine);
            sb.Append("<OUTLINK_START>").Append(NewLine);
            sb.Append(ListText(network.Out));
            sb.Append("<OUTLINK_END>").Append(NewLine);
            sb.Append("<NETWORK_END>").Append(NewLine);
        }

        private static string ListText(IEnumerable<PouNode> nodes)
        {
            var sb = new StringBuilder();
            foreach (var node in nodes ?? Enumerable.Empty<PouNode>())
            {
                sb.Append(ElementText(node));
            }
            return sb.ToString();
        }

        private static string ElementText(PouNode node)
        {
            if (node == null)
            {
                throw new InvalidOperationException("Cannot encode a null node.");
            }
            switch (node.Kind)
            {
                case PouNode.No:
                    return Node(1, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Nc:
                    return Node(2, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Ldp:
                    return Node(3, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Ldf:
                    return Node(4, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Inv:
                    return Node(26, "DEV_NAME=???");
                case PouNode.Out:
                    return Node(13, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Set:
                    return Node(15, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Rst:
                    return Node(16, "DEV_NAME=" + (node.Device ?? string.Empty));
                case PouNode.Cmp:
                    return VarNode(11, new[] { node.A, node.B }) +
                           Node(10, "SYMB=" + (node.Operator ?? string.Empty), "DEV_NAME=", "API_NUM=-1") +
                           Node(12) +
                           Node(7);
                case PouNode.Inst:
                    return (node.Inputs != null && node.Inputs.Count > 0
                               ? VarNode(11, node.Inputs)
                               : Node(11)) +
                           Node(9, "SYMB=" + (node.Symbol ?? string.Empty), "DEV_NAME=",
                               "API_NUM=" + (node.Api ?? 0).ToString(CultureInfo.InvariantCulture)) +
                           (node.Outputs != null && node.Outputs.Count > 0
                               ? VarNode(12, node.Outputs)
                               : Node(12)) +
                           Node(7);
                case PouNode.FbCall:
                    return (node.Inputs != null && node.Inputs.Count > 0
                               ? VarNode(11, node.Inputs)
                               : Node(11)) +
                           Node(8, "SYMB=" + (node.Symbol ?? string.Empty),
                               "DEV_NAME=" + (node.Instance ?? string.Empty), "API_NUM=-1") +
                           (node.Outputs != null && node.Outputs.Count > 0
                               ? VarNode(12, node.Outputs)
                               : Node(12)) +
                           Node(7);
                case PouNode.Branch:
                    return BranchText(node, 6);
                case PouNode.OutBranch:
                    return BranchText(node, 29);
                default:
                    throw new InvalidOperationException("Unknown element kind '" + node.Kind + "'");
            }
        }

        private static string BranchText(PouNode node, int mergeType)
        {
            var legs = node.Legs ?? new List<PouLeg>();
            var widths = new List<int>();
            foreach (var leg in legs)
            {
                var width = 0;
                foreach (var item in leg?.Items ?? new List<PouNode>())
                {
                    width += ElementWidth(item);
                }
                widths.Add(width);
            }
            var maxWidth = widths.Count == 0 ? 0 : widths.Max();

            var sb = new StringBuilder();
            for (var index = 0; index < legs.Count; index++)
            {
                var leg = legs[index];
                foreach (var item in leg?.Items ?? new List<PouNode>())
                {
                    sb.Append(ElementText(item));
                }
                for (var padding = 0; padding < maxWidth - widths[index]; padding++)
                {
                    sb.Append(Node(5, "DEV_NAME="));
                }
            }
            sb.Append(Node(mergeType,
                "LNK_C=" + legs.Count.ToString(CultureInfo.InvariantCulture),
                "LNK_L=" + maxWidth.ToString(CultureInfo.InvariantCulture)));
            return sb.ToString();
        }

        private static int ElementWidth(PouNode node)
        {
            if (node == null)
            {
                return 1;
            }
            switch (node.Kind)
            {
                case PouNode.Inv:
                    return 0;
                case PouNode.Cmp:
                case PouNode.Inst:
                case PouNode.FbCall:
                    return 3;
                default:
                    return 1;
            }
        }

        private static string Node(int type, params string[] lines)
        {
            var sb = new StringBuilder();
            sb.Append("[LD_NODE]").Append(NewLine);
            sb.Append("TYPE=").Append(type.ToString(CultureInfo.InvariantCulture)).Append(NewLine);
            if (lines != null && lines.Length > 0)
            {
                foreach (var line in lines)
                {
                    sb.Append(line).Append(NewLine);
                }
            }
            sb.Append("[END_LD_NODE]").Append(NewLine);
            return sb.ToString();
        }

        private static string VarNode(int type, IEnumerable<string> names)
        {
            var lines = new List<string> { "<VAR_NODE_S>" };
            foreach (var name in names ?? Enumerable.Empty<string>())
            {
                lines.Add("VAR_NAME=" + (name ?? string.Empty));
            }
            lines.Add("<VAR_NODE_E>");
            return Node(type, lines.ToArray());
        }

        private static FolderInfo FolderInfoFor(string kind)
        {
            return kind == "prg"
                ? new FolderInfo { Folder = "PRG", Tag = "ProgramFolder", Path = "Program", ContentType = 0, PType = 0 }
                : new FolderInfo { Folder = "FB", Tag = "FBFolder", Path = "FB", ContentType = 1, PType = 1 };
        }

        private static string NormalizeKind(string kind)
        {
            return string.Equals(kind, "prg", StringComparison.OrdinalIgnoreCase) ? "prg" : "fb";
        }

        private static string DefaultInitial(string type, string scope)
        {
            var upperScope = (scope ?? string.Empty).Trim().ToUpperInvariant();
            var text = (type ?? string.Empty).Trim();
            var isBool = string.Equals(text, "BOOL", StringComparison.OrdinalIgnoreCase);
            var isArray = text.StartsWith("ARRAY", StringComparison.OrdinalIgnoreCase);

            if (upperScope == "VAR_INPUT" || upperScope == "VAR_IN_OUT")
            {
                return string.Empty;
            }
            if (upperScope == "VAR_OUTPUT")
            {
                return isBool ? "FALSE" : isArray ? string.Empty : "0";
            }
            if (isBool)
            {
                return "FALSE";
            }
            if (isArray)
            {
                return string.Empty;
            }
            return StandardTypes.Contains(text) ? "0" : string.Empty;
        }

        private static readonly HashSet<string> StandardTypes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "BOOL", "BYTE", "WORD", "DWORD", "INT", "DINT", "UINT", "UDINT",
                "SINT", "USINT", "LINT", "ULINT", "LWORD", "REAL", "LREAL", "STRING",
                "TIME", "DATE", "TOD", "DT"
            };
    }
}
