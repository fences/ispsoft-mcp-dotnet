using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ispsoft.Core.Ispsoft
{
    /// <summary>Branch reconstruction and layout validation.</summary>
    public sealed class LadderElement
    {
        public string Kind { get; set; }
        public string Device { get; set; }
        public string Symbol { get; set; }
        public double? ApiNum { get; set; }
        public List<string> Operands { get; set; } = new List<string>();
        public List<int> NodeTypes { get; set; } = new List<int>();
        public List<ParsedNode> Nodes { get; set; } = new List<ParsedNode>();
    }

    public sealed class LayoutItem
    {
        public string Kind { get; set; }
        public double Width { get; set; }
        public LadderElement Element { get; set; }
        public List<LayoutLeg> Legs { get; set; }
        public ParsedNode Merge { get; set; }
        public bool Legacy { get; set; }
    }

    public sealed class LayoutLeg
    {
        public List<LayoutItem> Items { get; set; } = new List<LayoutItem>();
        public double ContentWidth { get; set; }
        public int Padding { get; set; }
    }

    public sealed class LayoutResult
    {
        public List<LayoutItem> Items { get; set; } = new List<LayoutItem>();
        public double Columns { get; set; }
        public List<string> Warnings { get; set; } = new List<string>();
        public bool Supported { get; set; }
        public bool Legacy { get; set; }
    }

    public static class LadderLayout
    {
        private const double CellWidth = 1;
        private const double ChainWidth = 3;

        private sealed class BranchInfo
        {
            public int Start { get; set; }
            public int End { get; set; }
            public double MaxWidth { get; set; }
            public List<LayoutLeg> Legs { get; set; } = new List<LayoutLeg>();
            public ParsedNode Merge { get; set; }
            public bool Legacy { get; set; }
        }

        private sealed class Consumed
        {
            public LayoutItem Item { get; set; }
            public double Width { get; set; }
            public int Count { get; set; }
        }

        public static LayoutResult Analyze(ParsedNetwork network)
        {
            var nodes = new List<ParsedNode>();
            nodes.AddRange(network.Root);
            nodes.AddRange(network.Out);

            var warnings = new List<string>();
            var parsed = new List<BranchInfo>();
            var byStart = new Dictionary<int, BranchInfo>();
            var legacy = false;

            for (var index = 0; index < nodes.Count; index++)
            {
                if (nodes[index].Type != 6 && nodes[index].Type != 29)
                {
                    continue;
                }
                var info = ParseBranch(nodes, index, parsed);
                if (info == null)
                {
                    warnings.Add("Could not reconstruct the branch that ends at node " + index);
                    continue;
                }
                legacy = legacy || info.Legacy;
                parsed.Add(info);
                byStart[info.Start] = info;
            }

            var topLevel = new List<BranchInfo>();
            foreach (var info in byStart.Values)
            {
                var covered = false;
                foreach (var other in byStart.Values)
                {
                    if (!ReferenceEquals(other, info) && other.Start < info.Start && other.End >= info.End)
                    {
                        covered = true;
                        break;
                    }
                }
                if (!covered)
                {
                    topLevel.Add(info);
                }
            }
            topLevel.Sort((a, b) => a.Start.CompareTo(b.Start));

            var previousEnd = -1;
            var topLevelByStart = new Dictionary<int, BranchInfo>();
            foreach (var info in topLevel)
            {
                if (info.Start <= previousEnd)
                {
                    warnings.Add("Overlapping branch groups");
                }
                previousEnd = Math.Max(previousEnd, info.End);
                topLevelByStart[info.Start] = info;
            }

            var items = new List<LayoutItem>();
            var cursor = 0;
            while (cursor < nodes.Count)
            {
                if (topLevelByStart.TryGetValue(cursor, out var branch))
                {
                    items.Add(BranchItem(branch));
                    cursor = branch.End + 1;
                    continue;
                }
                var node = nodes[cursor];
                if (node.Type == 6 || node.Type == 29)
                {
                    warnings.Add("Orphan branch merge at node " + cursor);
                    cursor++;
                    continue;
                }
                if (node.Type == 5)
                {
                    warnings.Add("Unexpected padding node at " + cursor);
                    cursor++;
                    continue;
                }
                var consumed = ConsumeForward(nodes, cursor, nodes.Count);
                if (consumed != null)
                {
                    items.Add(consumed.Item);
                    cursor += consumed.Count;
                    continue;
                }
                warnings.Add("Unsupported node sequence at " + cursor + " (TYPE=" + node.Type + ")");
                items.Add(UnknownItem(new List<ParsedNode> { node }));
                cursor++;
            }

            var columns = 0.0;
            foreach (var item in items)
            {
                columns += item.Width;
            }
            return new LayoutResult
            {
                Items = items,
                Columns = columns,
                Warnings = warnings,
                Supported = warnings.Count == 0,
                Legacy = legacy
            };
        }

        private static BranchInfo ParseBranch(List<ParsedNode> nodes, int end, List<BranchInfo> parsed)
        {
            var merge = nodes[end];
            if (merge == null || (merge.Type != 6 && merge.Type != 29))
            {
                return null;
            }
            var legCount = NumberField(merge, "LNK_C");
            var linkLength = NumberField(merge, "LNK_L");
            if (!legCount.HasValue || !linkLength.HasValue || legCount.Value < 1 || linkLength.Value < 1)
            {
                return null;
            }

            // Primary: LNK_L is the widest leg in columns.
            for (var start = end - 1; start >= 0; start--)
            {
                var info = TryParseGroup(nodes, start, end, legCount.Value, linkLength.Value, parsed, false);
                if (info != null)
                {
                    return info;
                }
            }

            // Legacy: old packages wrote LNK_L = 1 + total padding.
            for (var start = end - 1; start >= 0; start--)
            {
                var info = TryParseGroup(nodes, start, end, legCount.Value, linkLength.Value, parsed, true);
                if (info != null)
                {
                    info.Legacy = true;
                    return info;
                }
            }
            return null;
        }

        private static BranchInfo TryParseGroup(
            List<ParsedNode> nodes,
            int start,
            int end,
            double legCount,
            double linkLength,
            List<BranchInfo> parsed,
            bool legacyOnly)
        {
            foreach (var info in parsed)
            {
                if (info.Start < start && start <= info.End)
                {
                    return null;
                }
            }

            var cursor = start;
            var totalWidth = 0.0;
            var padding = 0;

            while (cursor < end)
            {
                var nestedAtCursor = BranchStartingAt(parsed, cursor, end);
                if (nestedAtCursor != null)
                {
                    totalWidth += CellWidth;
                    cursor = nestedAtCursor.End + 1;
                    continue;
                }
                var node = nodes[cursor];
                if (node.Type == 5)
                {
                    padding++;
                    cursor++;
                    continue;
                }
                if (node.Type == 6 || node.Type == 29)
                {
                    var nested = FindByEnd(parsed, cursor);
                    if (nested == null || nested.Start < start)
                    {
                        return null;
                    }
                    totalWidth += CellWidth;
                    cursor = nested.End + 1;
                    continue;
                }
                var consumed = ConsumeForward(nodes, cursor, end);
                if (consumed == null)
                {
                    return null;
                }
                totalWidth += consumed.Width;
                cursor += consumed.Count;
            }
            if (cursor != end)
            {
                return null;
            }
            var total = totalWidth + padding;
            if (total % legCount != 0)
            {
                return null;
            }
            var maxWidth = total / legCount;
            if (maxWidth < 1)
            {
                return null;
            }
            if (legacyOnly ? linkLength != 1 + padding : maxWidth != linkLength)
            {
                return null;
            }

            cursor = start;
            var legs = new List<LayoutLeg>();
            var legCountInt = (int)legCount;
            for (var legIndex = 0; legIndex < legCountInt; legIndex++)
            {
                var width = 0.0;
                while (cursor < end && nodes[cursor].Type != 5 && width < maxWidth)
                {
                    var nestedAtCursor = BranchStartingAt(parsed, cursor, end);
                    if (nestedAtCursor != null)
                    {
                        width += CellWidth;
                        cursor = nestedAtCursor.End + 1;
                        continue;
                    }
                    var node = nodes[cursor];
                    if (node.Type == 6 || node.Type == 29)
                    {
                        var nested = FindByEnd(parsed, cursor);
                        if (nested == null || nested.Start < start)
                        {
                            return null;
                        }
                        width += CellWidth;
                        cursor = nested.End + 1;
                    }
                    else
                    {
                        var consumed = ConsumeForward(nodes, cursor, end);
                        if (consumed == null)
                        {
                            return null;
                        }
                        width += consumed.Width;
                        cursor += consumed.Count;
                    }
                    if (width > maxWidth)
                    {
                        return null;
                    }
                }
                var legPadding = 0;
                while (cursor < end && nodes[cursor].Type == 5)
                {
                    legPadding++;
                    cursor++;
                }
                if (width < 1 || width + legPadding != maxWidth)
                {
                    return null;
                }
                legs.Add(new LayoutLeg { ContentWidth = width, Padding = legPadding });
            }
            if (cursor != end)
            {
                return null;
            }

            // Second pass: build the actual items for each leg.
            cursor = start;
            for (var legIndex = 0; legIndex < legCountInt; legIndex++)
            {
                var items = new List<LayoutItem>();
                var leg = legs[legIndex];
                var width = 0.0;
                while (cursor < end && nodes[cursor].Type != 5 && width < leg.ContentWidth)
                {
                    var nestedAtCursor = BranchStartingAt(parsed, cursor, end);
                    if (nestedAtCursor != null)
                    {
                        items.Add(BranchItem(nestedAtCursor));
                        width += CellWidth;
                        cursor = nestedAtCursor.End + 1;
                        continue;
                    }
                    var node = nodes[cursor];
                    if (node.Type == 6 || node.Type == 29)
                    {
                        var nested = FindByEnd(parsed, cursor);
                        if (nested == null)
                        {
                            return null;
                        }
                        items.Add(BranchItem(nested));
                        width += CellWidth;
                        cursor = nested.End + 1;
                    }
                    else
                    {
                        var consumed = ConsumeForward(nodes, cursor, end);
                        if (consumed == null)
                        {
                            return null;
                        }
                        items.Add(consumed.Item);
                        width += consumed.Width;
                        cursor += consumed.Count;
                    }
                }
                while (cursor < end && nodes[cursor].Type == 5)
                {
                    cursor++;
                }
                leg.Items = items;
            }

            return new BranchInfo
            {
                Start = start,
                End = end,
                MaxWidth = maxWidth,
                Legs = legs,
                Merge = nodes[end],
                Legacy = legacyOnly
            };
        }

        private static BranchInfo FindByEnd(List<BranchInfo> parsed, int end)
        {
            foreach (var info in parsed)
            {
                if (info.End == end)
                {
                    return info;
                }
            }
            return null;
        }

        private static BranchInfo BranchStartingAt(List<BranchInfo> parsed, int start, int end)
        {
            BranchInfo best = null;
            foreach (var info in parsed)
            {
                if (info.Start == start && info.End < end)
                {
                    if (best == null || info.End < best.End)
                    {
                        best = info;
                    }
                }
            }
            return best;
        }

        private static LayoutItem BranchItem(BranchInfo info)
        {
            return new LayoutItem
            {
                Kind = "branch",
                Width = info.MaxWidth,
                Legs = info.Legs,
                Merge = info.Merge,
                Legacy = info.Legacy
            };
        }

        private static Consumed ConsumeForward(List<ParsedNode> nodes, int index, int limit)
        {
            if (index < 0 || index >= nodes.Count || index >= limit)
            {
                return null;
            }
            var node = nodes[index];
            if (node.Type == 1 || node.Type == 2 || node.Type == 3 || node.Type == 4)
            {
                return new Consumed
                {
                    Item = new LayoutItem { Kind = "element", Width = 1, Element = ContactElement(node) },
                    Width = 1,
                    Count = 1
                };
            }
            if (node.Type == 26)
            {
                return new Consumed
                {
                    Item = new LayoutItem { Kind = "element", Width = 0, Element = InverterElement(node) },
                    Width = 0,
                    Count = 1
                };
            }
            if (node.Type == 13 || node.Type == 15 || node.Type == 16)
            {
                return new Consumed
                {
                    Item = new LayoutItem { Kind = "element", Width = 1, Element = CoilElement(node) },
                    Width = 1,
                    Count = 1
                };
            }
            if (node.Type == 11)
            {
                return TryReadChain(nodes, index, limit);
            }
            if (node.Type == 5 || node.Type == 6 || node.Type == 7 || node.Type == 9 || node.Type == 10 ||
                node.Type == 12 || node.Type == 29)
            {
                return null;
            }
            return new Consumed
            {
                Item = new LayoutItem
                {
                    Kind = "element",
                    Width = 1,
                    Element = UnknownElement(new List<ParsedNode> { node }, null)
                },
                Width = 1,
                Count = 1
            };
        }

        private static Consumed TryReadChain(List<ParsedNode> nodes, int index, int limit)
        {
            if (index + 3 >= limit)
            {
                return null;
            }
            var first = nodes[index];
            var middle = nodes[index + 1];
            var second = nodes[index + 2];
            var terminator = nodes[index + 3];
            if (first.Type != 11 || second.Type != 12 || terminator.Type != 7)
            {
                return null;
            }
            if (middle.Type != 8 && middle.Type != 9 && middle.Type != 10)
            {
                return null;
            }
            var operands = new List<string>(first.Operands);
            operands.AddRange(second.Operands);
            var rawNodes = new List<ParsedNode> { first, middle, second, terminator };
            var nodeTypes = new List<int> { first.Type, middle.Type, second.Type, terminator.Type };

            LadderElement element;
            if (middle.Type == 8)
            {
                element = new LadderElement
                {
                    Kind = "fb-call",
                    Device = Field(middle, "DEV_NAME"),
                    Symbol = Field(middle, "SYMB"),
                    ApiNum = NumberField(middle, "API_NUM"),
                    Operands = operands,
                    NodeTypes = nodeTypes,
                    Nodes = rawNodes
                };
            }
            else if (middle.Type == 10)
            {
                var symbol = middle.Fields.TryGetValue("SYMB", out var symb) ? symb : "=";
                element = new LadderElement
                {
                    Kind = "compare",
                    Device = Field(middle, "DEV_NAME"),
                    Symbol = symbol,
                    ApiNum = NumberField(middle, "API_NUM"),
                    Operands = operands,
                    NodeTypes = nodeTypes,
                    Nodes = rawNodes
                };
            }
            else
            {
                element = new LadderElement
                {
                    Kind = "instruction",
                    Device = Field(middle, "DEV_NAME"),
                    Symbol = Field(middle, "SYMB"),
                    ApiNum = NumberField(middle, "API_NUM"),
                    Operands = operands,
                    NodeTypes = nodeTypes,
                    Nodes = rawNodes
                };
            }

            return new Consumed
            {
                Item = new LayoutItem { Kind = "element", Width = ChainWidth, Element = element },
                Width = ChainWidth,
                Count = 4
            };
        }

        private static LadderElement ContactElement(ParsedNode node)
        {
            var kind = node.Type == 2
                ? "contact-nc"
                : node.Type == 3
                    ? "contact-rise"
                    : node.Type == 4
                        ? "contact-fall"
                        : "contact-no";
            return new LadderElement
            {
                Kind = kind,
                Device = Field(node, "DEV_NAME"),
                Symbol = string.Empty,
                ApiNum = null,
                NodeTypes = new List<int> { node.Type },
                Nodes = new List<ParsedNode> { node }
            };
        }

        private static LadderElement InverterElement(ParsedNode node)
        {
            return new LadderElement
            {
                Kind = "inverter",
                Device = string.Empty,
                Symbol = "INV",
                ApiNum = null,
                NodeTypes = new List<int> { node.Type },
                Nodes = new List<ParsedNode> { node }
            };
        }

        private static LadderElement CoilElement(ParsedNode node)
        {
            var kind = node.Type == 15 ? "coil-set" : node.Type == 16 ? "coil-reset" : "coil-out";
            return new LadderElement
            {
                Kind = kind,
                Device = Field(node, "DEV_NAME"),
                Symbol = string.Empty,
                ApiNum = null,
                NodeTypes = new List<int> { node.Type },
                Nodes = new List<ParsedNode> { node }
            };
        }

        private static LayoutItem UnknownItem(List<ParsedNode> nodes)
        {
            return new LayoutItem
            {
                Kind = "element",
                Width = 1,
                Element = UnknownElement(nodes, null)
            };
        }

        private static LadderElement UnknownElement(List<ParsedNode> nodes, string label)
        {
            var first = nodes.Count > 0 ? nodes[0] : null;
            var element = new LadderElement
            {
                Kind = "unknown",
                Device = first == null ? string.Empty : Field(first, "DEV_NAME"),
                Symbol = label ?? ("TYPE " + (first == null ? "?" : first.Type.ToString(CultureInfo.InvariantCulture))),
                ApiNum = null,
                Nodes = new List<ParsedNode>(nodes)
            };
            foreach (var node in nodes)
            {
                element.Operands.AddRange(node.Operands);
                element.NodeTypes.Add(node.Type);
            }
            return element;
        }

        private static string Field(ParsedNode node, string key)
        {
            return node.Fields.TryGetValue(key, out var value) ? value : string.Empty;
        }

        public static double? NumberField(ParsedNode node, string key)
        {
            if (!node.Fields.TryGetValue(key, out var raw) || raw == null || raw.Trim().Length == 0)
            {
                return null;
            }
            var value = PouParser.JsNumber(raw);
            return double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;
        }

        public static bool HasBranchPadding(ParsedNetwork network)
        {
            foreach (var node in network.Root)
            {
                if (node.Type == 5)
                {
                    return true;
                }
            }
            foreach (var node in network.Out)
            {
                if (node.Type == 5)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
