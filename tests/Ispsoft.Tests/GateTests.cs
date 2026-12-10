using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Gate;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Catalog gate checks against expected verdicts plus negative fixtures that
    /// must produce the expected stable violation codes.
    /// </summary>
    public sealed class GateTests
    {
        private static readonly Dictionary<string, string> NegativeExpectations =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["kn-width.src.txt"] = "kn-width",
                ["kn-destination.src.txt"] = "kn-destination",
                ["kn-in-fb.src.txt"] = "global-address",
                ["device-range.src.txt"] = "device-out-of-range",
                ["device-octal.src.txt"] = "device-out-of-range",
                ["instruction-unverified.src.txt"] = "instruction-unverified",
                ["api-mismatch.src.txt"] = "api-mismatch",
                ["timer-counter-in-fb.src.txt"] = "timer-counter-in-fb",
                ["undeclared-operand.src.txt"] = "undeclared-operand",
                ["undeclared-device.src.txt"] = "undeclared-device",
                ["array-index.src.txt"] = "array-index",
                ["reserved-name.src.txt"] = "reserved-name",
                ["comment-ascii.src.txt"] = "comment-ascii",
                ["fb-call-in-outlink.src.txt"] = "fb-call-in-outlink",
                ["instruction-family.src.txt"] = "instruction-family-unsupported"
            };

        private static string FixturesDir()
        {
            return Path.GetDirectoryName(TestEnv.DefinitionsDir());
        }

        private static GateOptions ToolOptions(string srcText)
        {
            // validate_source passes exactly these catalog resources.
            var toolkit = ToolkitLoader.At(TestEnv.ToolkitRoot());
            return new GateOptions
            {
                Catalog = ToolkitLoader.ReadCatalog(toolkit),
                SrcText = srcText,
                HelpIndex = ToolkitLoader.ReadHelpIndex(toolkit),
                DeviceRanges = ToolkitLoader.ReadDeviceRanges(toolkit),
                PlcModels = ToolkitLoader.ReadPlcModels(toolkit),
                SpecialRegisters = ToolkitLoader.ReadSpecialRegisters(toolkit)
            };
        }

        private static GateOptions FullOptions(string srcText, string targetCpu)
        {
            var options = ToolOptions(srcText);
            var toolkit = ToolkitLoader.At(TestEnv.ToolkitRoot());
            options.DocumentedInstructions = ToolkitLoader.ReadDocumentedInstructions(toolkit);
            options.ApiCatalog = ToolkitLoader.ReadApiCatalog(toolkit);
            options.InstructionFamilies = ToolkitLoader.ReadInstructionFamilies(toolkit);
            options.OperandConstraints = ToolkitLoader.ReadOperandConstraints(toolkit);
            options.SpecialRegisterMap = ToolkitLoader.ReadSpecialRegisterMap(toolkit);
            options.TargetCpu = targetCpu;
            return options;
        }

        private static JObject LoadExpectations()
        {
            return JObject.Parse(File.ReadAllText(Path.Combine(FixturesDir(), "gate-expectations.json")));
        }

        [Fact]
        public void EveryCalibrationSourceMatchesGateExpectations()
        {
            var expectations = LoadExpectations();
            var calibration = Path.Combine(TestEnv.ToolkitRoot(), "calibration");
            var sources = Directory.GetFiles(calibration, "*.src.txt", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
            Assert.NotEmpty(sources);

            var failures = new List<string>();
            foreach (var path in sources)
            {
                var file = Path.GetFileName(path);
                var expected = expectations[file] as JObject;
                Assert.True(expected != null, "Missing expectation entry for " + file);
                var text = File.ReadAllText(path);
                var parsed = PouParser.Parse(text);
                var options = ToolOptions(text);
                options.ExpectedName = parsed.Name;
                options.Kind = parsed.Properties.TryGetValue("P_type", out var type) && type == "0" ? "prg" : "fb";
                var gate = CatalogGate.Run(options);
                var expectedCodes = expected["codes"].Values<string>().ToList();
                var actualCodes = gate.Violations.Select(v => v.Code).ToList();
                var expectedOk = expected["ok"].Value<bool>();
                if (gate.Ok != expectedOk || !actualCodes.SequenceEqual(expectedCodes))
                {
                    failures.Add(file + " expected ok=" + expectedOk + " [" + string.Join(",", expectedCodes) +
                                 "] got ok=" + gate.Ok + " [" + string.Join(",", actualCodes) + "]");
                }
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
        }

        [Fact]
        public void ValidateSourceUsesTheFullBuildGate()
        {
            var state = new RuntimeState(TestEnv.CreateConfig(targetCpu: "DVP-SS2"));
            var text = File.ReadAllText(Path.Combine(FixturesDir(), "negative", "instruction-family.src.txt"));
            var result = ValidateSourceTool.Handle(state, new JObject { ["srcText"] = text });
            var payload = (JObject)result.StructuredContent;
            Assert.True((bool)payload["ok"] == false, payload.ToString());
            var codes = ((JArray)payload["violations"]).Select(item => (string)item["code"]).ToList();
            Assert.Contains("instruction-family-unsupported", codes);
        }

        [Fact]
        public void ProgramFbCallInRootPassesGate()
        {
            var text = File.ReadAllText(Path.Combine(FixturesDir(), "positive", "fb-call-in-root.src.txt"));
            var parsed = PouParser.Parse(text);
            var options = FullOptions(text, "DVP-SS2");
            options.ExpectedName = parsed.Name;
            options.Kind = "prg";
            var gate = CatalogGate.Run(options);
            Assert.True(gate.Ok,
                string.Join("; ", gate.Violations.Select(violation => violation.Code + ": " + violation.Message)));
        }

        [Fact]
        public void EncoderOutputMatchesGateExpectations()
        {
            var expectations = LoadExpectations();
            var failures = new List<string>();
            foreach (var fixture in Directory.GetFiles(TestEnv.DefinitionsDir(), "*.json")
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                var parsed = DefinitionJson.Parse(File.ReadAllText(fixture));
                Assert.True(parsed.Ok, Path.GetFileName(fixture));
                var encoded = LadderEncoder.Encode(parsed.Definition);
                var file = Path.GetFileNameWithoutExtension(fixture) + ".src.txt";
                var expected = expectations[file] as JObject;
                Assert.True(expected != null, "Missing expectation entry for " + file);
                var options = ToolOptions(encoded.Text);
                options.ExpectedName = parsed.Definition.Name;
                options.Kind = parsed.Definition.Kind;
                var gate = CatalogGate.Run(options);
                var expectedCodes = expected["codes"].Values<string>().ToList();
                var actualCodes = gate.Violations.Select(v => v.Code).ToList();
                if (gate.Ok != expected["ok"].Value<bool>() || !actualCodes.SequenceEqual(expectedCodes))
                {
                    failures.Add(file + " -> ok=" + gate.Ok + " [" + string.Join(",", actualCodes) + "]");
                }
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
        }

        public static IEnumerable<object[]> NegativeFixtures()
        {
            var directory = Path.Combine(FixturesDir(), "negative");
            return Directory.GetFiles(directory, "*.src.txt")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new object[] { Path.GetFileName(path) })
                .ToList();
        }

        [Theory]
        [MemberData(nameof(NegativeFixtures))]
        public void NegativeFixtureProducesExpectedCode(string file)
        {
            Assert.True(NegativeExpectations.TryGetValue(file, out var expectedCode),
                "No expectation registered for " + file);
            var path = Path.Combine(FixturesDir(), "negative", file);
            var text = File.ReadAllText(path);
            var parsed = PouParser.Parse(text);
            var options = FullOptions(text, "DVP-SS2");
            options.ExpectedName = parsed.Name;
            options.Kind = parsed.Properties.TryGetValue("P_type", out var type) && type == "0" ? "prg" : "fb";
            var gate = CatalogGate.Run(options);
            Assert.False(gate.Ok, file + " should be rejected");
            Assert.Contains(gate.Violations, violation => violation.Code == expectedCode);
        }
    }
}
