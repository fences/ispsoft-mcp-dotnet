using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Model;

namespace Ispsoft.Core.Regression
{
    public sealed class RegressionPart
    {
        public bool Ok { get; set; }
        public string Output { get; set; }
    }

    public sealed class RegressionResult
    {
        public bool Ok { get; set; }
        public long DurationMs { get; set; }
        public RegressionPart Encoder { get; set; }
        public RegressionPart Instructions { get; set; }
    }

    /// <summary>
    /// In-process regression checks for the encoder and instruction chains.
    ///
    /// Encoder: every JSON definition that has a paired calibration `.src.txt`
    /// must encode byte-for-byte. Definitions without a calibration source are
    /// reported as skipped so a production work store can run the check.
    ///
    /// Instructions: the nine operand-split chains are built in memory and
    /// compared chain-by-chain with the ISPSoft export.
    /// </summary>
    public static class RegressionRunner
    {
        private static readonly string[] ChainSymbols =
        {
            "TMR", "CNT", "SUB", "MUL", "DIV", "INC", "DEC", "BMOV", "XCH"
        };

        public static RegressionResult Run(Toolkit toolkit, IEnumerable<string> definitionDirs)
        {
            var started = Stopwatch.StartNew();
            var dirs = (definitionDirs ?? Enumerable.Empty<string>())
                .Where(dir => !string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var encoder = RunEncoder(toolkit, dirs);
            var instructions = RunInstructions(toolkit, dirs);
            started.Stop();
            return new RegressionResult
            {
                Ok = encoder.Ok && instructions.Ok,
                DurationMs = started.ElapsedMilliseconds,
                Encoder = encoder,
                Instructions = instructions
            };
        }

        private static RegressionPart RunEncoder(Toolkit toolkit, List<string> dirs)
        {
            var lines = new List<string>();
            var failures = 0;
            var compared = 0;
            var skipped = 0;
            foreach (var dir in dirs)
            {
                foreach (var fixture in Directory.GetFiles(dir, "*.json").OrderBy(path => path, StringComparer.Ordinal))
                {
                    var name = Path.GetFileNameWithoutExtension(fixture);
                    var expected = Path.Combine(toolkit.Root, "calibration", name + ".src.txt");
                    if (!File.Exists(expected))
                    {
                        skipped++;
                        lines.Add("SKIP  " + name + " (no calibration source)");
                        continue;
                    }
                    var parsed = DefinitionJson.Parse(File.ReadAllText(fixture));
                    if (!parsed.Ok || parsed.Definition == null)
                    {
                        failures++;
                        lines.Add("FAIL  " + name + " (JSON: " +
                                  string.Join("; ", parsed.Errors.Select(issue => issue.Code)) + ")");
                        continue;
                    }
                    var encoded = LadderEncoder.Encode(parsed.Definition);
                    var expectedBytes = File.ReadAllBytes(expected);
                    if (BytesEqual(expectedBytes, encoded.Bytes))
                    {
                        compared++;
                        lines.Add("PASS  " + name);
                    }
                    else
                    {
                        failures++;
                        lines.Add("FAIL  " + name + " (" + encoded.Bytes.Length + " bytes vs expected " +
                                  expectedBytes.Length + ")");
                    }
                }
            }
            if (failures == 0)
            {
                lines.Add("PASS: " + compared + " fixture(s) match the ISPSoft export byte-for-byte" +
                          (skipped > 0 ? " (" + skipped + " skipped)" : string.Empty));
            }
            else
            {
                lines.Add("FAIL: " + failures + " fixture(s) do not match" +
                          (compared > 0 ? " (" + compared + " passed)" : string.Empty));
            }
            return new RegressionPart
            {
                Ok = failures == 0,
                Output = string.Join("\n", lines)
            };
        }

        private static RegressionPart RunInstructions(Toolkit toolkit, List<string> dirs)
        {
            var lines = new List<string>();
            var expectedPath = Path.Combine(toolkit.Root, "calibration", "CAL_TMRCNT.src.txt");
            if (!File.Exists(expectedPath))
            {
                return new RegressionPart
                {
                    Ok = false,
                    Output = "FAIL: calibration/CAL_TMRCNT.src.txt was not found"
                };
            }
            var encoded = LadderEncoder.Encode(BuildChainDefinition());
            var expected = DecodeText(File.ReadAllBytes(expectedPath));
            var actualText = Encoding.GetEncoding(1252).GetString(encoded.Bytes);

            var failures = 0;
            foreach (var symbol in ChainSymbols)
            {
                string expectedChain;
                string actualChain;
                try
                {
                    expectedChain = ExtractChain(expected, symbol);
                    actualChain = ExtractChain(actualText, symbol);
                }
                catch (InvalidOperationException error)
                {
                    failures++;
                    lines.Add("FAIL  " + symbol + " (" + error.Message + ")");
                    continue;
                }
                if (string.Equals(expectedChain, actualChain, StringComparison.Ordinal))
                {
                    lines.Add("PASS  " + symbol);
                }
                else
                {
                    failures++;
                    lines.Add("FAIL  " + symbol + " (first difference at offset " +
                              FirstDifference(expectedChain, actualChain) + ")");
                }
            }
            lines.Add(failures == 0
                ? "PASS: all " + ChainSymbols.Length + " instruction chains match the ISPSoft export byte-for-byte"
                : "FAIL: " + failures + " instruction chain(s) do not match the ISPSoft export");
            return new RegressionPart
            {
                Ok = failures == 0,
                Output = string.Join("\n", lines)
            };
        }

        /// <summary>
        /// Builds the nine operand-split chains in memory (the data equivalent of
        /// the reference Ld* helpers) so the check runs without a PS1 definition.
        /// </summary>
        private static PouDefinition BuildChainDefinition()
        {
            var definition = new PouDefinition
            {
                Name = "CAL_TMRCNT",
                Kind = "fb",
                Variables =
                {
                    Variable("A", "BOOL"),
                    Variable("B", "BOOL"),
                    Variable("W1", "WORD"),
                    Variable("W2", "WORD"),
                    Variable("WOUT", "WORD"),
                    Variable("K2", "WORD"),
                    Variable("D1", "WORD")
                }
            };
            AddChain(definition, "TMR", "A", new[] { "T1", "10" }, new string[0], 257);
            AddChain(definition, "CNT", "A", new[] { "C1", "5" }, new string[0], 258);
            AddChain(definition, "SUB", "A", new[] { "W1", "1" }, new[] { "WOUT" }, 64);
            AddChain(definition, "MUL", "A", new[] { "W1", "2" }, new[] { "WOUT" }, 68);
            AddChain(definition, "DIV", "A", new[] { "W1", "3" }, new[] { "D1" }, 72);
            AddChain(definition, "INC", "A", new string[0], new[] { "W1" }, 76);
            AddChain(definition, "DEC", "B", new string[0], new[] { "W2" }, 80);
            AddChain(definition, "BMOV", "A", new[] { "W1", "W2" }, new[] { "K2" }, 38);
            AddChain(definition, "XCH", "B", new[] { "W1", "W2" }, new string[0], 44);
            return definition;
        }

        private static PouVariable Variable(string name, string type)
        {
            return new PouVariable
            {
                Name = name,
                Type = type,
                Scope = "VAR",
                Initial = type == "BOOL" ? "FALSE" : "0"
            };
        }

        private static void AddChain(
            PouDefinition definition,
            string symbol,
            string rootDevice,
            string[] inputs,
            string[] outputs,
            int api)
        {
            var network = new PouNetwork
            {
                Title = symbol,
                Root = { new PouNode { Kind = PouNode.No, Device = rootDevice } }
            };
            var instruction = new PouNode
            {
                Kind = PouNode.Inst,
                Symbol = symbol,
                Api = api
            };
            instruction.Inputs.AddRange(inputs);
            instruction.Outputs.AddRange(outputs);
            network.Out.Add(instruction);
            definition.Networks.Add(network);
        }

        private static string DecodeText(byte[] bytes)
        {
            return Encoding.GetEncoding(1252).GetString(bytes);
        }

        private static string ExtractChain(string text, string symbol)
        {
            var needle = "SYMB=" + symbol + "\r\nDEV_NAME=\r\nAPI_NUM=";
            var index = text.IndexOf(needle, StringComparison.Ordinal);
            if (index < 0)
            {
                throw new InvalidOperationException("Instruction " + symbol + " not found");
            }
            var marker = "[LD_NODE]\r\nTYPE=11\r\n";
            var start = text.LastIndexOf(marker, index, StringComparison.Ordinal);
            if (start < 0)
            {
                throw new InvalidOperationException("Operand group for " + symbol + " not found");
            }
            var endMarker = "[END_LD_NODE]\r\n";
            var position = start;
            for (var count = 0; count < 4; count++)
            {
                var end = text.IndexOf(endMarker, position, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw new InvalidOperationException("Unterminated node block for " + symbol);
                }
                position = end + endMarker.Length;
            }
            return text.Substring(start, position - start);
        }

        private static int FirstDifference(string left, string right)
        {
            var limit = Math.Min(left.Length, right.Length);
            for (var index = 0; index < limit; index++)
            {
                if (left[index] != right[index])
                {
                    return index;
                }
            }
            return limit;
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            for (var index = 0; index < left.Length; index++)
            {
                if (left[index] != right[index])
                {
                    return false;
                }
            }
            return true;
        }
    }
}

