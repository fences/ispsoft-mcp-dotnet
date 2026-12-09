using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    public static class InstructionFamilyColumns
    {
        public const string Es2Ex2 = "ES2/EX2";
        public const string Es2C = "ES2-C";
        public const string Ss2 = "SS2";
        public const string Sa2 = "SA2";
        public const string Se = "SE";
        public const string Sx2 = "SX2";

        public static readonly string[] All =
        {
            Es2Ex2, Es2C, Ss2, Sa2, Se, Sx2
        };
    }

    public sealed class InstructionFamilyEntry
    {
        public string Mnemonic { get; set; }
        public string Api { get; set; }
        public string Category { get; set; }
        public string Function { get; set; }
        public Dictionary<string, bool> Families { get; set; } = EmptyFamilies();

        internal static Dictionary<string, bool> EmptyFamilies()
        {
            var families = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var column in InstructionFamilyColumns.All)
            {
                families[column] = false;
            }
            return families;
        }
    }

    public sealed class InstructionFamilies
    {
        public string Source { get; set; }
        public int RowCount { get; set; }
        public List<string> EntryOrder { get; } = new List<string>();
        public Dictionary<string, InstructionFamilyEntry> Entries { get; } =
            new Dictionary<string, InstructionFamilyEntry>(StringComparer.Ordinal);
    }

    public sealed class InstructionFamilyCheck
    {
        public string Status { get; set; }
        public string Mnemonic { get; set; }
        public InstructionFamilyEntry Entry { get; set; }
        public List<string> Columns { get; set; } = new List<string>();

        public JObject ToJson()
        {
            var output = new JObject
            {
                ["status"] = Status,
                ["mnemonic"] = Mnemonic
            };
            if (Entry != null)
            {
                output["entry"] = EntryToJson(Entry);
            }
            output["columns"] = new JArray(Columns ?? new List<string>());
            return output;
        }

        private static JObject EntryToJson(InstructionFamilyEntry entry)
        {
            var output = new JObject
            {
                ["mnemonic"] = entry.Mnemonic
            };
            if (entry.Api != null)
            {
                output["api"] = entry.Api;
            }
            if (entry.Category != null)
            {
                output["category"] = entry.Category;
            }
            if (entry.Function != null)
            {
                output["function"] = entry.Function;
            }
            var families = new JObject();
            foreach (var column in InstructionFamilyColumns.All)
            {
                families[column] = entry.Families.TryGetValue(column, out var value) && value;
            }
            output["families"] = families;
            return output;
        }
    }

    public sealed class ResolvedInstructionFamilyColumns
    {
        public List<string> Columns { get; set; } = new List<string>();
        public string Label { get; set; }
        public bool Ambiguous { get; set; }
    }

    /// <summary>Instruction-family lookup tables.</summary>
    public static class InstructionFamilyParser
    {
        public static InstructionFamilies Parse(string text, string source = "instruction-families.csv")
        {
            var rows = ParseCsv(text);
            if (rows.Count == 0)
            {
                return new InstructionFamilies { Source = source, RowCount = 0 };
            }

            var header = rows[0].Select(value => value.Trim()).ToArray();
            int IndexOf(string name) => Array.IndexOf(header, name);

            var apiIndex = IndexOf("API");
            var mnemonic16Index = IndexOf("Mnemonic_16bit");
            var mnemonic32Index = IndexOf("Mnemonic_32bit");
            var categoryIndex = IndexOf("Category");
            var functionIndex = IndexOf("Function");

            if (mnemonic16Index < 0 || mnemonic32Index < 0)
            {
                throw new InvalidOperationException(
                    "instruction family CSV is missing mnemonic columns: " + string.Join(", ", header));
            }

            var familyIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var column in InstructionFamilyColumns.All)
            {
                var index = IndexOf(column);
                if (index >= 0)
                {
                    familyIndex[column] = index;
                }
            }
            var es2ColumnIndex = IndexOf(InstructionFamilyColumns.Es2Ex2);

            var result = new InstructionFamilies { Source = source };
            var dataRows = 0;
            for (var rowIndex = 1; rowIndex < rows.Count; rowIndex++)
            {
                var row = rows[rowIndex];
                dataRows++;
                var families = InstructionFamilyEntry.EmptyFamilies();
                foreach (var pair in familyIndex)
                {
                    var cell = pair.Value < row.Length ? row[pair.Value] ?? string.Empty : string.Empty;
                    families[pair.Key] = cell.Trim().ToUpperInvariant() == "V";
                }
                if (es2ColumnIndex >= 0)
                {
                    var cell = es2ColumnIndex < row.Length ? row[es2ColumnIndex] ?? string.Empty : string.Empty;
                    if (cell.Trim().ToUpperInvariant() == "ES2-C")
                    {
                        families[InstructionFamilyColumns.Es2C] = true;
                    }
                }

                var names = new List<string>();
                foreach (var index in new[] { mnemonic16Index, mnemonic32Index })
                {
                    var value = index < row.Length ? (row[index] ?? string.Empty).Trim() : string.Empty;
                    if (value.Length > 0 && value != "-")
                    {
                        names.Add(value);
                    }
                }

                foreach (var name in names)
                {
                    var mnemonic = name.ToUpperInvariant();
                    if (result.Entries.TryGetValue(mnemonic, out var existing))
                    {
                        foreach (var column in InstructionFamilyColumns.All)
                        {
                            existing.Families[column] = existing.Families[column] || families[column];
                        }
                        continue;
                    }

                    var entry = new InstructionFamilyEntry
                    {
                        Mnemonic = mnemonic,
                        Families = families
                    };
                    if (apiIndex >= 0 && apiIndex < row.Length && !string.IsNullOrWhiteSpace(row[apiIndex]))
                    {
                        entry.Api = row[apiIndex].Trim();
                    }
                    if (categoryIndex >= 0 && categoryIndex < row.Length && !string.IsNullOrWhiteSpace(row[categoryIndex]))
                    {
                        entry.Category = row[categoryIndex].Trim();
                    }
                    if (functionIndex >= 0 && functionIndex < row.Length && !string.IsNullOrWhiteSpace(row[functionIndex]))
                    {
                        entry.Function = row[functionIndex].Trim();
                    }

                    result.Entries[mnemonic] = entry;
                    result.EntryOrder.Add(mnemonic);
                }
            }

            result.RowCount = dataRows;
            return result;
        }

        /// <summary>Minimal RFC-4180-style parser: quoted fields, doubled quotes, CRLF/LF.</summary>
        public static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            string source = text ?? string.Empty;
            if (source.Length > 0 && source[0] == '\uFEFF')
            {
                source = source.Substring(1);
            }

            for (var index = 0; index < source.Length; index++)
            {
                var character = source[index];
                if (quoted)
                {
                    if (character == '"')
                    {
                        if (index + 1 < source.Length && source[index + 1] == '"')
                        {
                            field.Append('"');
                            index++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        field.Append(character);
                    }
                    continue;
                }

                if (character == '"')
                {
                    quoted = true;
                }
                else if (character == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (character == '\n')
                {
                    row.Add(StripTrailingCarriageReturn(field.ToString()));
                    rows.Add(row.ToArray());
                    row.Clear();
                    field.Clear();
                }
                else
                {
                    field.Append(character);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(StripTrailingCarriageReturn(field.ToString()));
                rows.Add(row.ToArray());
            }

            return rows.Where(entry => entry.Any(value => value.Trim().Length > 0)).ToList();
        }

        public static ResolvedInstructionFamilyColumns ResolveColumns(PlcModels models, string targetCpu)
        {
            var target = PlcModels.ResolveTarget(models, targetCpu);
            var label = target.Key ?? target.Group ?? target.Input;

            if (target.Kind == "auto" || target.Kind == "unknown")
            {
                return new ResolvedInstructionFamilyColumns
                {
                    Columns = new List<string>(),
                    Label = target.Input.Length > 0 ? target.Input : "auto",
                    Ambiguous = false
                };
            }

            var key = (target.Key ?? string.Empty).ToUpperInvariant();
            if (key == "DVP-SA2")
            {
                return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "SA2" }, Label = label, Ambiguous = false };
            }
            if (key == "DVP-SX2")
            {
                return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "SX2" }, Label = label, Ambiguous = false };
            }

            switch (target.Group)
            {
                case "ES2/EX2":
                    return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "ES2/EX2" }, Label = label, Ambiguous = false };
                case "SS2":
                    return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "SS2" }, Label = label, Ambiguous = false };
                case "SA2/SX2":
                    return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "SA2", "SX2" }, Label = label, Ambiguous = true };
                case "SE":
                    return new ResolvedInstructionFamilyColumns { Columns = new List<string> { "SE" }, Label = label, Ambiguous = false };
                default:
                    return new ResolvedInstructionFamilyColumns { Columns = new List<string>(), Label = label, Ambiguous = false };
            }
        }

        public static InstructionFamilyCheck Check(
            InstructionFamilies families,
            string mnemonic,
            IList<string> columns)
        {
            var name = (mnemonic ?? string.Empty).Trim().ToUpperInvariant();
            var effectiveColumns = columns == null ? new List<string>() : columns.ToList();

            if (families == null || effectiveColumns.Count == 0 || name.Length == 0)
            {
                return new InstructionFamilyCheck { Status = "unknown", Mnemonic = name, Columns = effectiveColumns };
            }

            InstructionFamilyEntry entry;
            if (!families.Entries.TryGetValue(name, out entry) &&
                name.EndsWith("P", StringComparison.Ordinal))
            {
                families.Entries.TryGetValue(name.Substring(0, name.Length - 1), out entry);
            }

            if (entry == null)
            {
                return new InstructionFamilyCheck { Status = "unknown", Mnemonic = name, Columns = effectiveColumns };
            }

            var values = effectiveColumns
                .Select(column => entry.Families.TryGetValue(column, out var value) && value)
                .ToList();

            string status;
            if (values.All(value => value))
            {
                status = "supported";
            }
            else if (values.All(value => !value))
            {
                status = "unsupported";
            }
            else
            {
                status = "partial";
            }

            return new InstructionFamilyCheck
            {
                Status = status,
                Mnemonic = name,
                Entry = entry,
                Columns = effectiveColumns
            };
        }

        public static string SupportLabel(InstructionFamilyCheck check)
        {
            var columns = string.Join("/", check.Columns);
            switch (check.Status)
            {
                case "supported":
                    return check.Mnemonic + " is supported on " + columns;
                case "unsupported":
                    return check.Mnemonic + " is not supported on " + columns;
                case "partial":
                    return check.Mnemonic + " is supported on only some of " + columns;
                default:
                    return check.Mnemonic + " has no family row in instruction-families.csv";
            }
        }

        private static string StripTrailingCarriageReturn(string value)
        {
            return value.EndsWith("\r", StringComparison.Ordinal)
                ? value.Substring(0, value.Length - 1)
                : value;
        }
    }
}
