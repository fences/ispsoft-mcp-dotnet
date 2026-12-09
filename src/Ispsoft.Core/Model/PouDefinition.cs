using System.Collections.Generic;
using System.Linq;

namespace Ispsoft.Core.Model
{
    /// <summary>
    /// Data-only POU definition (schema/pou-definition.schema.json). This replaces
    /// the data-only definition model; it is never executed.
    /// </summary>
    public sealed class PouDefinition
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Comment { get; set; }

        /// <summary>P_En_Eno header flag; null means the ISPSoft default TRUE.</summary>
        public bool? EnEno { get; set; }

        /// <summary>P_Version header text; null means the ISPSoft default 1.00.</summary>
        public string Version { get; set; }

        public List<PouVariable> Variables { get; set; } = new List<PouVariable>();
        public List<PouNetwork> Networks { get; set; } = new List<PouNetwork>();

        public IEnumerable<PouNode> AllNodes()
        {
            foreach (var network in Networks ?? Enumerable.Empty<PouNetwork>())
            {
                foreach (var node in NodesOf(network.Root))
                {
                    yield return node;
                }
                foreach (var node in NodesOf(network.Out))
                {
                    yield return node;
                }
            }
        }

        private static IEnumerable<PouNode> NodesOf(IEnumerable<PouNode> nodes)
        {
            foreach (var node in nodes ?? Enumerable.Empty<PouNode>())
            {
                if (node == null)
                {
                    continue;
                }
                yield return node;
                foreach (var leg in node.Legs ?? new List<PouLeg>())
                {
                    foreach (var child in NodesOf(leg?.Items))
                    {
                        yield return child;
                    }
                }
            }
        }
    }

    public sealed class PouVariable
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Scope { get; set; }
        public string Initial { get; set; }
        public string Comment { get; set; }
        public string Device { get; set; }
    }

    public sealed class PouNetwork
    {
        public string Title { get; set; }
        public string Label { get; set; }
        public bool Modified { get; set; }
        public List<PouNode> Root { get; set; } = new List<PouNode>();
        public List<PouNode> Out { get; set; } = new List<PouNode>();
    }

    /// <summary>
    /// One ladder node. Only the fields relevant to <see cref="Kind"/> are used;
    /// the parser rejects fields that do not belong to that kind.
    /// </summary>
    public sealed class PouNode
    {
        public const string No = "no";
        public const string Nc = "nc";
        public const string Ldp = "ldp";
        public const string Ldf = "ldf";
        public const string Inv = "inv";
        public const string Out = "out";
        public const string Set = "set";
        public const string Rst = "rst";
        public const string Cmp = "cmp";
        public const string Inst = "inst";
        public const string FbCall = "fbcall";
        public const string Branch = "branch";
        public const string OutBranch = "outbranch";

        public string Kind { get; set; }

        /// <summary>Contact/coil device or symbol.</summary>
        public string Device { get; set; }

        /// <summary>cmp operator (=, &lt;&gt;, &lt;, ..., gate checks semantics).</summary>
        public string Operator { get; set; }

        public string A { get; set; }
        public string B { get; set; }

        /// <summary>Instruction mnemonic or FB type name.</summary>
        public string Symbol { get; set; }

        /// <summary>Instruction API number (inst only).</summary>
        public int? Api { get; set; }

        /// <summary>FB instance variable (fbcall only).</summary>
        public string Instance { get; set; }

        public List<string> Inputs { get; set; } = new List<string>();
        public List<string> Outputs { get; set; } = new List<string>();

        public List<PouLeg> Legs { get; set; } = new List<PouLeg>();

        public static bool IsContact(string kind)
        {
            return kind == No || kind == Nc || kind == Ldp || kind == Ldf;
        }

        public static bool IsCoil(string kind)
        {
            return kind == Out || kind == Set || kind == Rst;
        }

        public static bool IsBranch(string kind)
        {
            return kind == Branch || kind == OutBranch;
        }
    }

    public sealed class PouLeg
    {
        public List<PouNode> Items { get; set; } = new List<PouNode>();
    }
}
