using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Catalog;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Document names exposed by read_doc and the files health/doctor verify.
    /// Keep this list in sync with content/toolkit.
    /// </summary>
    public static class DocCatalog
    {
        public static readonly string[] RequiredPaths =
        {
            "AGENTS.md",
            "README.md",
            "tools/README.md",
            "calibration/README.md",
            "docs/01-container-format.md",
            "docs/02-source-format.md",
            "docs/03-ladder-model.md",
            "docs/04-element-catalog.md",
            "docs/05-authoring-guide.md",
            "docs/06-unknown-element-protocol.md",
            "docs/07-troubleshooting.md",
            "docs/08-program-format.md",
            "docs/20-INSTRUCTION-FAMILIES.md",
            "docs/21-OPERAND-CONSTRAINTS.md",
            "docs/22-definition-format.md",
            "schema/pou-definition.schema.json"
        };

        public static readonly Dictionary<string, string> TwoDigit = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["01"] = "docs/01-container-format.md",
            ["02"] = "docs/02-source-format.md",
            ["03"] = "docs/03-ladder-model.md",
            ["04"] = "docs/04-element-catalog.md",
            ["05"] = "docs/05-authoring-guide.md",
            ["06"] = "docs/06-unknown-element-protocol.md",
            ["07"] = "docs/07-troubleshooting.md",
            ["08"] = "docs/08-program-format.md",
            ["20"] = "docs/20-INSTRUCTION-FAMILIES.md",
            ["21"] = "docs/21-OPERAND-CONSTRAINTS.md",
            ["22"] = "docs/22-definition-format.md"
        };

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["definition-format"] = "docs/22-definition-format.md",
            ["pou-schema"] = "schema/pou-definition.schema.json",
            ["schema"] = "schema/pou-definition.schema.json"
        };

        private static readonly HashSet<string> Allowed =
            new HashSet<string>(RequiredPaths, StringComparer.Ordinal);

        private static readonly Regex TwoDigitPattern =
            new Regex(@"^\d{2}$", RegexOptions.CultureInvariant);

        public static string Normalize(string raw)
        {
            var value = (raw ?? string.Empty).Trim().Replace('\\', '/');
            if (TwoDigitPattern.IsMatch(value))
            {
                return TwoDigit.TryGetValue(value, out var mapped) ? mapped : null;
            }
            if (Aliases.TryGetValue(value, out var alias))
            {
                return alias;
            }
            return Allowed.Contains(value) ? value : null;
        }

        public static string AllowedText()
        {
            return string.Join(", ", RequiredPaths);
        }

        public static JArray Missing(Toolkit toolkit)
        {
            var missing = new JArray();
            if (toolkit == null || string.IsNullOrEmpty(toolkit.Root))
            {
                foreach (var path in RequiredPaths)
                {
                    missing.Add(path);
                }
                return missing;
            }

            foreach (var path in RequiredPaths)
            {
                var full = Path.Combine(toolkit.Root, path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full))
                {
                    missing.Add(path);
                }
            }
            return missing;
        }

        public static JObject Report(Toolkit toolkit)
        {
            var missing = Missing(toolkit);
            return new JObject
            {
                ["ok"] = missing.Count == 0,
                ["required"] = RequiredPaths.Length,
                ["missing"] = missing
            };
        }
    }
}
