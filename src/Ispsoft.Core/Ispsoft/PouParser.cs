using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Ispsoft.Core.Ispsoft
{
    /// <summary>
    /// Parser for the ISPSoft pseudo-XML POU text (Unzipped.src). The format is
    /// not valid XML; it is a flat sequence of tags, KEY=VALUE fields, brace
    /// blocks and LD_NODE blocks. This parser is deliberately line-oriented and
    /// tolerant of CRLF/LF.
    /// </summary>
    public sealed class PouParseException : Exception
    {
        public PouParseException(string code, string message) : base(message)
        {
            Code = code;
        }

        /// <summary>no-pou | bad-variable | bad-network</summary>
        public string Code { get; }
    }

    public sealed class PouArrayType
    {
        public int Length { get; set; }
        public int Lower { get; set; }
        public int Upper { get; set; }
        public string ElementType { get; set; }
    }

    public sealed class ParsedVariable
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Initial { get; set; }
        public string Scope { get; set; }
        public string Address { get; set; }
        public string Comment { get; set; }
        public PouArrayType Array { get; set; }
    }

    public sealed class ParsedNode
    {
        public int Type { get; set; }
        public Dictionary<string, string> Fields { get; } =
            new Dictionary<string, string>(StringComparer.Ordinal);
        public List<string> Operands { get; } = new List<string>();
    }

    public sealed class ParsedNetwork
    {
        public double Id { get; set; }
        public string Label { get; set; }
        public bool Active { get; set; }
        public bool Bookmark { get; set; }
        public bool Modify { get; set; }
        public bool Fold { get; set; }
        public string Comment { get; set; }
        public List<ParsedNode> Root { get; set; } = new List<ParsedNode>();
        public List<ParsedNode> Out { get; set; } = new List<ParsedNode>();
    }

    public sealed class ParsedPou
    {
        public string Name { get; set; }
        public int ContentType { get; set; }
        public string ContentName { get; set; }
        public string ContentPath { get; set; }
        public Dictionary<string, string> Properties { get; } =
            new Dictionary<string, string>(StringComparer.Ordinal);
        public string Comment { get; set; }
        public List<ParsedVariable> Variables { get; } = new List<ParsedVariable>();
        public List<ParsedNetwork> Networks { get; } = new List<ParsedNetwork>();
    }

    public static class PouParser
    {
        private static readonly Regex PropertyLine =
            new Regex(@"^([A-Za-z_][A-Za-z0-9_]*)=(.*)$", RegexOptions.CultureInvariant);

        private static readonly Regex FolderBlock =
            new Regex(@"<FolderContent>([\s\S]*?)</FolderContent>", RegexOptions.CultureInvariant);

        private static readonly Regex FolderContentType =
            new Regex(@"^ContentType=(\d+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex FolderContentName =
            new Regex(@"^ContentName=(.*)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex FolderContentPath =
            new Regex(@"^ContentPath=(.*)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex NetworkPattern =
            new Regex(@"<NETWORK_START>([\s\S]*?)<NETWORK_END>", RegexOptions.CultureInvariant);

        private static readonly Regex NodePattern =
            new Regex(@"\[LD_NODE\]([\s\S]*?)\[END_LD_NODE\]", RegexOptions.CultureInvariant);

        private static readonly Regex CommentPattern =
            new Regex(@"\(\*([\s\S]*?)\*\)", RegexOptions.CultureInvariant);

        private static readonly Regex DeclarationWithAddress =
            new Regex(
                @"^([A-Za-z_][A-Za-z0-9_]*)\s*:\s*(.+?)\s*:=\s*(.*?)\s*\[@([^@]*)@\]\s*\{([A-Z_]+)\}$",
                RegexOptions.CultureInvariant);

        private static readonly Regex DeclarationWithoutAddress =
            new Regex(
                @"^([A-Za-z_][A-Za-z0-9_]*)\s*:\s*(.+?)\s*:=\s*(.*?)\s*\{([A-Z_]+)\}$",
                RegexOptions.CultureInvariant);

        private static readonly Regex ArrayType =
            new Regex(@"^ARRAY\s*\[\s*(\d+)(?:\s*\.\.\s*(\d+))?\s*\]\s*OF\s+([A-Za-z_][A-Za-z0-9_]*)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ParsedPou Parse(string text)
        {
            var normalized = (text ?? string.Empty).Replace("\r\n", "\n");
            var pouStart = normalized.IndexOf("<POU>", StringComparison.Ordinal);
            if (pouStart < 0)
            {
                throw new PouParseException("no-pou", "The decoded text does not contain a <POU> block");
            }

            var pouEnd = normalized.LastIndexOf("</POU>", StringComparison.Ordinal);
            var body = pouEnd > pouStart
                ? normalized.Substring(pouStart + "<POU>".Length, pouEnd - (pouStart + "<POU>".Length))
                : normalized.Substring(pouStart);

            var folder = ParseFolder(normalized);
            var localStart = body.IndexOf("<LOCAL_VAR>", StringComparison.Ordinal);
            var header = localStart >= 0 ? body.Substring(0, localStart) : body;

            var result = new ParsedPou
            {
                ContentType = folder.ContentType,
                ContentName = folder.ContentName,
                ContentPath = folder.ContentPath
            };

            foreach (var line in header.Split('\n'))
            {
                var match = PropertyLine.Match(line.Trim());
                if (match.Success)
                {
                    result.Properties[match.Groups[1].Value] = match.Groups[2].Value;
                }
            }

            result.Name = result.Properties.TryGetValue("P_Name", out var name)
                ? name
                : (folder.ContentName.Length > 0 ? folder.ContentName : "POU");

            result.Comment = string.Join("\n", ExtractComments(header)).Trim();

            foreach (var variable in ParseVariables(body))
            {
                result.Variables.Add(variable);
            }
            foreach (var network in ParseNetworks(body))
            {
                result.Networks.Add(network);
            }

            return result;
        }

        private sealed class FolderInfo
        {
            public int ContentType { get; set; }
            public string ContentName { get; set; } = string.Empty;
            public string ContentPath { get; set; } = string.Empty;
        }

        private static FolderInfo ParseFolder(string text)
        {
            var block = FolderBlock.Match(text);
            var body = block.Success ? block.Groups[1].Value : string.Empty;
            var contentTypeMatch = FolderContentType.Match(body);
            var contentType = contentTypeMatch.Success
                ? int.Parse(contentTypeMatch.Groups[1].Value, CultureInfo.InvariantCulture)
                : 1;
            var contentNameMatch = FolderContentName.Match(body);
            var contentPathMatch = FolderContentPath.Match(body);
            return new FolderInfo
            {
                ContentType = contentType,
                ContentName = contentNameMatch.Success ? contentNameMatch.Groups[1].Value.Trim() : string.Empty,
                ContentPath = contentPathMatch.Success ? contentPathMatch.Groups[1].Value.Trim() : string.Empty
            };
        }

        private static List<ParsedVariable> ParseVariables(string body)
        {
            var variables = new List<ParsedVariable>();
            var localStart = body.IndexOf("<LOCAL_VAR>", StringComparison.Ordinal);
            if (localStart < 0)
            {
                return variables;
            }
            var localEnd = body.IndexOf("</LOCAL_VAR>", localStart, StringComparison.Ordinal);
            var local = localEnd > localStart
                ? body.Substring(localStart, localEnd - localStart)
                : body.Substring(localStart);

            var varStart = local.IndexOf("<VAR>", StringComparison.Ordinal);
            if (varStart < 0)
            {
                return variables;
            }
            var varEnd = local.IndexOf("</VAR>", varStart, StringComparison.Ordinal);
            var section = varEnd > varStart
                ? local.Substring(varStart + "<VAR>".Length, varEnd - (varStart + "<VAR>".Length))
                : local.Substring(varStart);

            var lines = section.Split('\n');
            var index = 0;
            while (index < lines.Length)
            {
                if (lines[index].Trim() != "{")
                {
                    index++;
                    continue;
                }
                index++;
                var block = new List<string>();
                while (index < lines.Length && lines[index].Trim() != "}")
                {
                    block.Add(lines[index]);
                    index++;
                }
                index++;

                var declarationIndex = -1;
                for (var position = 0; position < block.Count; position++)
                {
                    if (block[position].Trim().Length > 0)
                    {
                        declarationIndex = position;
                        break;
                    }
                }
                if (declarationIndex < 0)
                {
                    continue;
                }
                var declaration = block[declarationIndex].Trim();
                var parsed = ParseDeclaration(declaration);
                if (parsed == null)
                {
                    throw new PouParseException("bad-variable",
                        "Unrecognized variable declaration: " + declaration);
                }
                parsed.Comment = string.Join("\n", ExtractComments(string.Join("\n", block))).Trim();
                variables.Add(parsed);
            }
            return variables;
        }

        private static ParsedVariable ParseDeclaration(string line)
        {
            var withAddress = DeclarationWithAddress.Match(line);
            if (withAddress.Success)
            {
                return BuildDeclaration(
                    withAddress.Groups[1].Value,
                    withAddress.Groups[2].Value,
                    withAddress.Groups[3].Value,
                    withAddress.Groups[5].Value,
                    withAddress.Groups[4].Value);
            }
            var withoutAddress = DeclarationWithoutAddress.Match(line);
            if (withoutAddress.Success)
            {
                return BuildDeclaration(
                    withoutAddress.Groups[1].Value,
                    withoutAddress.Groups[2].Value,
                    withoutAddress.Groups[3].Value,
                    withoutAddress.Groups[4].Value,
                    null);
            }
            return null;
        }

        private static ParsedVariable BuildDeclaration(
            string name,
            string type,
            string initial,
            string scope,
            string address)
        {
            var normalizedType = type.Trim();
            var variable = new ParsedVariable
            {
                Name = name,
                Type = normalizedType,
                Initial = initial.Trim(),
                Scope = scope
            };
            if (address != null && address.Trim().Length > 0)
            {
                variable.Address = address.Trim();
            }
            var array = ParseArrayType(normalizedType);
            if (array != null)
            {
                variable.Array = array;
            }
            return variable;
        }

        /// <summary>
        /// Parses ARRAY [n] OF TYPE and ARRAY [a..b] OF TYPE. A single bound is
        /// the element count (ARRAY [8] is Wi_Buf[0]..Wi_Buf[7]).
        /// </summary>
        private static PouArrayType ParseArrayType(string type)
        {
            var match = ArrayType.Match(type);
            if (!match.Success)
            {
                return null;
            }
            if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var first))
            {
                return null;
            }
            if (first < 0)
            {
                return null;
            }
            if (!match.Groups[2].Success)
            {
                if (first == 0)
                {
                    return null;
                }
                return new PouArrayType
                {
                    Length = first,
                    Lower = 0,
                    Upper = first - 1,
                    ElementType = match.Groups[3].Value
                };
            }
            if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var second))
            {
                return null;
            }
            if (second < first)
            {
                return null;
            }
            return new PouArrayType
            {
                Length = second - first + 1,
                Lower = first,
                Upper = second,
                ElementType = match.Groups[3].Value
            };
        }

        private static List<ParsedNetwork> ParseNetworks(string body)
        {
            var networks = new List<ParsedNetwork>();
            foreach (Match match in NetworkPattern.Matches(body))
            {
                var block = match.Groups[1].Value;
                var propertiesStart = block.IndexOf("<PROPERTIES_START>", StringComparison.Ordinal);
                var propertiesEnd = block.IndexOf("<PROPERTIES_END>", StringComparison.Ordinal);
                var properties = propertiesStart >= 0 && propertiesEnd > propertiesStart
                    ? block.Substring(propertiesStart + "<PROPERTIES_START>".Length,
                        propertiesEnd - (propertiesStart + "<PROPERTIES_START>".Length))
                    : string.Empty;

                var propertyMap = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var line in properties.Split('\n'))
                {
                    var field = PropertyLine.Match(line.Trim());
                    if (field.Success)
                    {
                        propertyMap[field.Groups[1].Value] = field.Groups[2].Value;
                    }
                }

                var comments = ExtractComments(properties);
                var comment = comments.Count > 0 ? comments[comments.Count - 1].Trim() : string.Empty;
                var id = propertyMap.TryGetValue("NET_ID", out var idText)
                    ? JsNumber(idText)
                    : networks.Count + 1;
                if (double.IsNaN(id) || double.IsInfinity(id))
                {
                    throw new PouParseException("bad-network", "Network has an invalid NET_ID");
                }

                var label = propertyMap.TryGetValue("NET_LABEL", out var labelText) ? labelText : string.Empty;
                var network = new ParsedNetwork
                {
                    Id = id,
                    Label = label,
                    Active = ParseBool(propertyMap.TryGetValue("NET_ACTIVE", out var active) ? active : null, true),
                    Bookmark = ParseBool(propertyMap.TryGetValue("NET_BOOKMARK", out var bookmark) ? bookmark : null, false),
                    Modify = ParseBool(propertyMap.TryGetValue("NET_MODIFY", out var modify) ? modify : null, false),
                    Fold = ParseBool(propertyMap.TryGetValue("NET_FOLD", out var fold) ? fold : null, false),
                    Comment = comment
                };
                foreach (var node in ParseNodes(ExtractLink(block, "ROOTLINK")))
                {
                    network.Root.Add(node);
                }
                foreach (var node in ParseNodes(ExtractLink(block, "OUTLINK")))
                {
                    network.Out.Add(node);
                }
                networks.Add(network);
            }
            return networks;
        }

        private static string ExtractLink(string block, string name)
        {
            var open = "<" + name + "_START>";
            var close = "<" + name + "_END>";
            var start = block.IndexOf(open, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }
            var end = block.IndexOf(close, start, StringComparison.Ordinal);
            return end > start
                ? block.Substring(start + open.Length, end - (start + open.Length))
                : block.Substring(start + open.Length);
        }

        public static List<ParsedNode> ParseNodes(string text)
        {
            var nodes = new List<ParsedNode>();
            foreach (Match match in NodePattern.Matches(text ?? string.Empty))
            {
                nodes.Add(ParseNode(match.Groups[1].Value));
            }
            return nodes;
        }

        private static ParsedNode ParseNode(string block)
        {
            var node = new ParsedNode();
            foreach (var rawLine in block.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("<", StringComparison.Ordinal))
                {
                    continue;
                }
                var separator = line.IndexOf('=');
                if (separator < 0)
                {
                    continue;
                }
                var key = line.Substring(0, separator);
                var value = line.Substring(separator + 1);
                if (key == "VAR_NAME")
                {
                    node.Operands.Add(value);
                }
                else
                {
                    node.Fields[key] = value;
                }
            }
            node.Type = JsInt(node.Fields.TryGetValue("TYPE", out var type) ? type : "0");
            return node;
        }

        private static bool ParseBool(string value, bool fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }
            return value.Trim().ToUpperInvariant() == "TRUE";
        }

        private static List<string> ExtractComments(string text)
        {
            var comments = new List<string>();
            foreach (Match match in CommentPattern.Matches(text ?? string.Empty))
            {
                comments.Add(match.Groups[1].Value.TrimStart('\n').TrimEnd('\n'));
            }
            return comments;
        }

        /// <summary>JS Number(text) for the decimal forms used by the POU format.</summary>
        internal static double JsNumber(string text)
        {
            if (text == null)
            {
                return double.NaN;
            }
            var trimmed = text.Trim();
            if (trimmed.Length == 0)
            {
                return 0;
            }
            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }
            return double.NaN;
        }

        internal static int JsInt(string text)
        {
            var value = JsNumber(text);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return int.MinValue;
            }
            if (value > int.MaxValue || value < int.MinValue)
            {
                return int.MinValue;
            }
            return (int)value;
        }
    }
}
