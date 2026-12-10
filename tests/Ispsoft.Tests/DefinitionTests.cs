using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Model;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// JSON definitions parse strictly, the validator enforces schema + semantics,
    /// reserved names/FB interfaces are ported, the Program preflight works, and
    /// every calibration definition has a validating JSON fixture.
    /// </summary>
    public sealed class DefinitionTests
    {
        private static string FixturePath(string name)
        {
            return Path.Combine(TestEnv.DefinitionsDir(), name + ".json");
        }

        private static string FixtureText(string name)
        {
            return File.ReadAllText(FixturePath(name));
        }

        private static JObject LoadFixture(string name)
        {
            return JObject.Parse(FixtureText(name));
        }

        private static DefinitionParseResult Parse(JObject definition)
        {
            return DefinitionJson.Parse(definition.ToString(Formatting.Indented));
        }

        private static JObject Network(string title, string root, string output)
        {
            return new JObject
            {
                ["title"] = title,
                ["root"] = JArray.Parse(root),
                ["out"] = JArray.Parse(output)
            };
        }

        private static string Definition(
            string name,
            string kind,
            JArray variables,
            JArray networks)
        {
            var obj = new JObject
            {
                ["name"] = name,
                ["kind"] = kind
            };
            if (variables != null)
            {
                obj["variables"] = variables;
            }
            obj["networks"] = networks;
            return obj.ToString(Formatting.Indented);
        }

        private static JObject Variable(string name, string type, string scope, string device = null)
        {
            var variable = new JObject
            {
                ["name"] = name,
                ["type"] = type,
                ["scope"] = scope
            };
            if (device != null)
            {
                variable["device"] = device;
            }
            return variable;
        }

        private static string SimpleFb(string name = "T", JArray variables = null)
        {
            var networks = new JArray(
                Network("n", "[{\"kind\":\"no\",\"device\":\"A\"}]", "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            return Definition(name, "fb", variables, networks);
        }

        private static void AssertParseCode(string text, string code)
        {
            var parsed = DefinitionJson.Parse(text);
            Assert.False(parsed.Ok);
            Assert.Contains(parsed.Errors, issue => issue.Code == code);
        }

        private static void AssertValidationCode(string text, string code)
        {
            var parsed = DefinitionJson.Parse(text);
            Assert.True(parsed.Ok, string.Join("; ", parsed.Errors.Select(issue => issue.Code + ": " + issue.Message)));
            var report = DefinitionValidator.Validate(parsed.Definition);
            Assert.Contains(report.Errors, issue => issue.Code == code);
        }

        public static IEnumerable<object[]> Fixtures()
        {
            return Directory.GetFiles(TestEnv.DefinitionsDir(), "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new object[] { path })
                .ToList();
        }

        [Theory]
        [MemberData(nameof(Fixtures))]
        public void ConvertedFixtureParsesAndValidates(string path)
        {
            var parsed = DefinitionJson.Parse(File.ReadAllText(path));
            Assert.True(parsed.Ok,
                Path.GetFileName(path) + ": " +
                string.Join("; ", parsed.Errors.Select(issue => issue.Code + ": " + issue.Message)));

            var report = DefinitionValidator.Validate(parsed.Definition);
            Assert.True(report.Ok,
                Path.GetFileName(path) + ": " +
                string.Join("; ", report.Errors.Select(issue => issue.Code + ": " + issue.Message)));
            Assert.Empty(report.Reserved);

            var iface = FbInterface.FromDefinition(parsed.Definition);
            Assert.NotNull(iface);
            Assert.Equal(parsed.Definition.Name, iface.Name);

            var serialized = DefinitionJson.Serialize(parsed.Definition);
            var reparsed = DefinitionJson.Parse(serialized);
            Assert.True(reparsed.Ok);
            Assert.Equal(parsed.Definition.Kind, reparsed.Definition.Kind);
            Assert.Equal(parsed.Definition.Variables.Count, reparsed.Definition.Variables.Count);
            Assert.Equal(parsed.Definition.Networks.Count, reparsed.Definition.Networks.Count);
        }

        [Fact]
        public void AllFixturesHaveCalibrationSources()
        {
            var calibrationDir = Path.Combine(TestEnv.ToolkitRoot(), "calibration");
            var json = Directory.GetFiles(
                TestEnv.DefinitionsDir(),
                "*.json",
                SearchOption.TopDirectoryOnly);
            Assert.Equal(70, json.Length);
            foreach (var fixture in json)
            {
                var pair = Path.Combine(calibrationDir, Path.GetFileNameWithoutExtension(fixture) + ".src.txt");
                Assert.True(File.Exists(pair), "Missing paired calibration source: " + pair);
            }
        }

        [Fact]
        public void SampleFbGuideKeepsItsCp1252Title()
        {
            var parsed = DefinitionJson.Parse(FixtureText("SampleFbGuide"));
            Assert.True(parsed.Ok);
            var report = DefinitionValidator.Validate(parsed.Definition);
            Assert.True(report.Ok);
            Assert.Contains(parsed.Definition.Networks, network => network.Title.Contains("\u2014"));
        }

        [Fact]
        public void InvalidJsonAndDuplicatePropertyAreRejected()
        {
            AssertParseCode("not json", "invalid-json");
            AssertParseCode(
                "{\"name\":\"T\",\"kind\":\"fb\",\"networks\":[]} trailing",
                "invalid-json");
            AssertParseCode(
                "{\"name\":\"T\",\"kind\":\"fb\",\"networks\":[],\"name\":\"X\"}",
                "invalid-json");
        }

        [Fact]
        public void UnknownAndMissingFieldsAreRejected()
        {
            var unknown = LoadFixture("CAL_API_ARRAY_A");
            unknown["unexpected"] = 1;
            AssertParseCode(unknown.ToString(Formatting.Indented), "unknown-field");

            var missing = LoadFixture("CAL_API_ARRAY_A");
            missing.Remove("networks");
            AssertParseCode(missing.ToString(Formatting.Indented), "missing-field");

            var wrongType = LoadFixture("CAL_API_ARRAY_A");
            wrongType["networks"] = "not-an-array";
            AssertParseCode(wrongType.ToString(Formatting.Indented), "wrong-type");
        }

        [Fact]
        public void ParserIssuesIncludePointerExpectedAllowedAndSuggestion()
        {
            var unknownKind = LoadFixture("CAL_API_ARRAY_A");
            unknownKind["networks"][0]["root"][0]["kind"] = "bogus";
            var parsed = DefinitionJson.Parse(unknownKind.ToString(Formatting.Indented));
            Assert.False(parsed.Ok);

            var issue = parsed.Errors.First(item => item.Code == "unknown-node-kind");
            Assert.Equal("/networks/0/root/0/kind", issue.Pointer);
            Assert.Contains("no", issue.Allowed);
            Assert.False(string.IsNullOrWhiteSpace(issue.Expected));
            Assert.False(string.IsNullOrWhiteSpace(issue.Suggestion));
            var json = issue.ToJson();
            Assert.Equal(issue.Pointer, (string)json["pointer"]);
            Assert.NotNull(json["allowed"]);
            Assert.NotNull(json["suggestion"]);
        }

        [Fact]
        public void ValidateDefinitionAggregatesEveryIssue()
        {
            var definition = Definition("T", "fb",
                new JArray(
                    Variable("1BAD", "BOOL", "VAR_X"),
                    Variable("A", "BOOL", "VAR"),
                    Variable("A", "BOOL", "VAR")),
                new JArray(Network("n",
                    "[{\"kind\":\"no\",\"device\":\"A\"}]",
                    "[{\"kind\":\"out\",\"device\":\"Q\"}]")));
            var state = new RuntimeState(TestEnv.CreateConfig());
            var payload = Payload(ValidateDefinitionTool.Handle(state, new JObject
            {
                ["content"] = definition
            }));
            var errors = (JArray)payload["errors"];
            Assert.True(errors.Count >= 3,
                "Expected multiple validation errors, got: " + errors.ToString());
            var codes = errors.Select(item => (string)item["code"]).ToList();
            Assert.Contains("invalid-identifier", codes);
            Assert.Contains("invalid-scope", codes);
            Assert.Contains("duplicate-variable", codes);
        }

        [Fact]
        public void ValidateDefinitionCanEmitSourceWithoutWriting()
        {
            var state = new RuntimeState(TestEnv.CreateConfig());
            var payload = Payload(ValidateDefinitionTool.Handle(state, new JObject
            {
                ["content"] = FixtureText("CAL_API_ARRAY_A"),
                ["emitSource"] = true
            }));
            Assert.True((bool)payload["ok"], payload.ToString());
            var source = (JObject)payload["source"];
            Assert.Contains("<POU>", (string)source["text"]);
            Assert.Equal(64, ((string)source["sha256"]).Length);
            Assert.Equal("CP1252", (string)source["encoding"]);
        }

        [Fact]
        public void ReadDocServesDefinitionFormatAndSchema()
        {
            var state = new RuntimeState(TestEnv.CreateConfig());
            var doc = ReadDocTool.Handle(state, new JObject { ["name"] = "22" });
            Assert.False(doc.IsError, doc.Content[0].Text);
            Assert.Contains("definition", doc.Content[0].Text.ToLowerInvariant());

            var schema = ReadDocTool.Handle(state, new JObject
            {
                ["name"] = "schema/pou-definition.schema.json"
            });
            Assert.False(schema.IsError, schema.Content[0].Text);
            Assert.Contains("ISPSoft POU definition", schema.Content[0].Text);
        }

        [Fact]
        public void UnknownNodeKindAndMalformedNodesAreRejected()
        {
            var unknownKind = LoadFixture("CAL_API_ARRAY_A");
            unknownKind["networks"][0]["root"][0]["kind"] = "bogus";
            AssertParseCode(unknownKind.ToString(Formatting.Indented), "unknown-node-kind");

            var cmp = new JArray(Network("cmp", "[{\"kind\":\"cmp\",\"operator\":\"=\",\"a\":\"A\"}]",
                "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            AssertParseCode(Definition("T", "fb", null, cmp), "missing-field");

            var inst = new JArray(Network("inst", "[{\"kind\":\"inst\",\"symbol\":\"MOV\",\"api\":\"28\"}]",
                "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            AssertParseCode(Definition("T", "fb", null, inst), "wrong-type");

            var oneLeg = new JArray(Network("branch", "[{\"kind\":\"branch\",\"legs\":[{\"items\":[]}]}]",
                "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            AssertParseCode(Definition("T", "fb", null, oneLeg), "invalid-node-shape");
        }

        [Fact]
        public void EmptyDefinitionsAndNetworksAreRejected()
        {
            AssertParseCode(Definition("T", "fb", null, new JArray()), "missing-network");
            AssertValidationCode(
                Definition("T", "fb", null,
                    new JArray(Network("empty", "[]", "[]"))),
                "empty-network");

            var noOutput = new JArray(Network("no-output", "[{\"kind\":\"no\",\"device\":\"A\"}]", "[]"));
            AssertValidationCode(Definition("T", "fb", null, noOutput), "network-without-output");
        }

        [Fact]
        public void ProgramFbCallMustBeInRoot()
        {
            var variables = new JArray(Variable("I1", "FB_X", "VAR"));
            var inOut = new JArray(Network("out",
                "[{\"kind\":\"no\",\"device\":\"M1000\"}]",
                "[{\"kind\":\"fbcall\",\"symbol\":\"FB_X\",\"instance\":\"I1\"}]"));
            AssertValidationCode(Definition("P", "prg", variables, inOut), "fb-call-in-out");

            var inRoot = new JArray(Network("root",
                "[{\"kind\":\"no\",\"device\":\"M1000\"},{\"kind\":\"fbcall\",\"symbol\":\"FB_X\",\"instance\":\"I1\"}]",
                "[]"));
            var parsed = DefinitionJson.Parse(Definition("P", "prg", variables, inRoot));
            Assert.True(parsed.Ok);
            var report = DefinitionValidator.Validate(parsed.Definition);
            Assert.True(report.Ok,
                string.Join("; ", report.Errors.Select(issue => issue.Code + ": " + issue.Message)));
        }

        [Fact]
        public void VariableSemanticCodesAreStable()
        {
            var duplicate = new JArray(Variable("A", "BOOL", "VAR"), Variable("A", "BOOL", "VAR"));
            AssertValidationCode(SimpleFb(variables: duplicate), "duplicate-variable");

            var badScope = new JArray(Variable("A", "BOOL", "VAR_X"));
            AssertValidationCode(SimpleFb(variables: badScope), "invalid-scope");

            var badName = new JArray(Variable("1BAD", "BOOL", "VAR"));
            AssertValidationCode(SimpleFb(variables: badName), "invalid-identifier");

            var badType = new JArray(Variable("A", "ARRAY [x] OF BOOL", "VAR"));
            AssertValidationCode(SimpleFb(variables: badType), "invalid-type");

            var nonAscii = new JArray(Variable("A", "BOOL", "VAR"));
            nonAscii[0]["comment"] = "caf\u00e9";
            AssertValidationCode(SimpleFb(variables: nonAscii), "non-ascii");

            var deviceOnFb = new JArray(Variable("A", "WORD", "VAR", "D100"));
            AssertValidationCode(SimpleFb(variables: deviceOnFb), "device-not-allowed");
        }

        [Fact]
        public void ReservedNamesAreStable()
        {
            AssertValidationCode(SimpleFb(name: "M0"), "reserved-name");
            AssertValidationCode(SimpleFb(variables: new JArray(Variable("MOV", "BOOL", "VAR"))),
                "reserved-name");

            Assert.Equal("instruction", ReservedNames.IsReserved("MOV").Kind);
            Assert.Equal("device", ReservedNames.IsReserved("M0").Kind);
            Assert.Equal("type", ReservedNames.IsReserved("BOOL").Kind);
            Assert.Equal("keyword", ReservedNames.IsReserved("IF").Kind);
            Assert.Equal("special", ReservedNames.IsReserved("END").Kind);
            Assert.Null(ReservedNames.IsReserved("STOP_IN"));
            Assert.Null(ReservedNames.IsReserved("_STOP"));

            var suggestions = ReservedNames.SuggestNameAlternatives("M0", "VAR");
            Assert.Equal(3, suggestions.Count);
            Assert.All(suggestions, name =>
            {
                Assert.True(ReservedNames.IsValidIdentifier(name));
                Assert.Null(ReservedNames.IsReserved(name));
            });
        }

        [Fact]
        public void NonAsciiTitleMustBeCp1252Representable()
        {
            var emDash = new JArray(Network("CAL \u2014 MOV", "[{\"kind\":\"no\",\"device\":\"A\"}]",
                "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            var parsed = DefinitionJson.Parse(Definition("T", "fb", null, emDash));
            Assert.True(parsed.Ok);
            Assert.True(DefinitionValidator.Validate(parsed.Definition).Ok);

            var cjk = new JArray(Network("CAL \u4E2D", "[{\"kind\":\"no\",\"device\":\"A\"}]",
                "[{\"kind\":\"out\",\"device\":\"Q\"}]"));
            AssertValidationCode(Definition("T", "fb", null, cjk), "non-cp1252");
        }

        [Fact]
        public void FbInterfaceExtractionAndNormalization()
        {
            var parsed = DefinitionJson.Parse(FixtureText("CAL_API_ARRAY_A"));
            var iface = FbInterface.FromDefinition(parsed.Definition);
            Assert.Equal("CAL_API_ARRAY_A", iface.Name);
            Assert.Equal(11, iface.Inputs.Count);
            Assert.Empty(iface.Outputs);
            Assert.Equal("RUN", iface.Inputs[0].Name);
            Assert.Equal("BOOL", iface.Inputs[0].Type);
            Assert.Equal("ARRAY [3] OF WORD", iface.Inputs[7].Type);

            var normalized = FbInterface.Normalize(JObject.Parse(
                "{\"name\":\"X\",\"inputs\":[{\"name\":\"A\",\"type\":\" bool \"}],\"outputs\":[]}"));
            Assert.NotNull(normalized);
            Assert.Equal("BOOL", normalized.Inputs[0].Type);
            Assert.Null(FbInterface.Normalize(JObject.Parse("{\"name\":\"X\",\"outputs\":[]}")));
        }

        [Fact]
        public void ProgramPreflightRejectsOutOfRangeDevice()
        {
            var parsed = DefinitionJson.Parse(FixtureText("CAL_PRG_IO"));
            Assert.True(parsed.Ok);
            parsed.Definition.Networks[0].Out[0].Device = "Y400";

            var state = new RuntimeState(TestEnv.CreateConfig(targetCpu: "DVP-SS2"));
            var report = DevicePreflight.Run(
                parsed.Definition,
                "DVP-SS2",
                state.DeviceRanges(),
                state.PlcModels(),
                state.SpecialRegisterMap(),
                state.SpecialRegisters());
            Assert.Contains(report.Errors, issue => issue.Code == "device-out-of-range");

            var auto = DevicePreflight.Run(
                parsed.Definition,
                "auto",
                state.DeviceRanges(),
                state.PlcModels(),
                state.SpecialRegisterMap(),
                state.SpecialRegisters());
            Assert.Empty(auto.Errors);
            Assert.Empty(auto.Warnings);
        }

        [Fact]
        public void ProgramPreflightReportsSpecialRegisterScopeMismatch()
        {
            var variables = new JArray(Variable("V", "WORD", "VAR", "D1110"));
            var networks = new JArray(Network("n",
                "[{\"kind\":\"no\",\"device\":\"M1000\"}]", "[]"));
            var parsed = DefinitionJson.Parse(Definition("P", "prg", variables, networks));
            Assert.True(parsed.Ok);

            var state = new RuntimeState(TestEnv.CreateConfig(targetCpu: "DVP-SS2"));
            var report = DevicePreflight.Run(
                parsed.Definition,
                "DVP-SS2",
                state.DeviceRanges(),
                state.PlcModels(),
                state.SpecialRegisterMap(),
                state.SpecialRegisters());
            Assert.Contains(report.Errors, issue => issue.Code == "special-register-model-mismatch");
        }

        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        [Fact]
        public void ValidateDefinitionToolMatchesFixture()
        {
            var state = new RuntimeState(TestEnv.CreateConfig(targetCpu: "DVP-SX2"));
            var result = ValidateDefinitionTool.Handle(state, new JObject
            {
                ["content"] = FixtureText("CAL_API_ARRAY_A")
            });

            var payload = Payload(result);
            Assert.False(result.IsError);
            Assert.True((bool)payload["ok"]);
            Assert.Equal("ok", (string)payload["code"]);
            Assert.Equal("CAL_API_ARRAY_A", (string)payload["name"]);
            Assert.Equal("fb", (string)payload["kind"]);
            Assert.Empty((JArray)payload["reserved"]);
            Assert.Empty((JArray)payload["preflight"]["errors"]);
        }

        [Fact]
        public void ValidateDefinitionToolRejectsInvalidJsonAndPreflightIssues()
        {
            var state = new RuntimeState(TestEnv.CreateConfig(targetCpu: "DVP-SS2"));
            var invalid = ValidateDefinitionTool.Handle(state, new JObject { ["content"] = "not json" });
            Assert.True(invalid.IsError);
            var invalidPayload = Payload(invalid);
            Assert.Equal("validation-failed", (string)invalidPayload["code"]);
            Assert.Contains(((JArray)invalidPayload["errors"]).Children<JObject>(),
                issue => (string)issue["code"] == "invalid-json");

            var variables = new JArray(Variable("V", "WORD", "VAR", "D1110"));
            var networks = new JArray(Network("n",
                "[{\"kind\":\"no\",\"device\":\"M1000\"}]", "[]"));
            var content = Definition("P", "prg", variables, networks);
            var preflight = ValidateDefinitionTool.Handle(state, new JObject
            {
                ["content"] = content,
                ["kind"] = "prg",
                ["targetCpu"] = "DVP-SS2"
            });
            Assert.True(preflight.IsError);
            var preflightPayload = Payload(preflight);
            Assert.False((bool)preflightPayload["ok"]);
            Assert.Contains(((JArray)preflightPayload["preflight"]["errors"]).Children<JObject>(),
                issue => (string)issue["code"] == "special-register-model-mismatch");
        }

        [Fact]
        public void ReadDefinitionToolReturnsProvenanceAndMissingFileFails()
        {
            var temp = TestEnv.NewTempDir();
            var work = Path.Combine(temp, "work");
            var fbs = Path.Combine(work, "fbs");
            Directory.CreateDirectory(fbs);
            File.WriteAllText(Path.Combine(fbs, "TEST.json"), FixtureText("CAL_API_ARRAY_A"));

            var state = new RuntimeState(TestEnv.CreateConfig(workRoot: work));
            var result = ReadDefinitionTool.Handle(state, JObject.Parse("{\"name\":\"TEST\"}"));
            Assert.False(result.IsError);
            var payload = Payload(result);
            Assert.True((bool)payload["ok"]);
            Assert.Contains("Read fbs/TEST.json", (string)payload["summary"]);
            var detail = (string)payload["detail"];
            Assert.Contains("SHA-256:", detail);
            Assert.Contains("\"name\": \"CAL_API_ARRAY_A\"", detail);

            var summaryResult = ReadDefinitionTool.Handle(state,
                JObject.Parse("{\"name\":\"TEST\",\"detail\":\"summary\"}"));
            var summary = Payload(summaryResult);
            Assert.DoesNotContain("\"name\": \"CAL_API_ARRAY_A\"", (string)summary["detail"]);
            Assert.Equal(0, (int)summary["definition"]["returnedChars"]);
            Assert.True((int)summary["definition"]["networks"] > 0);
            Assert.Equal(summaryResult.Content[0].Text.Length, (int)summaryResult.Meta["chars"]);

            var paged = Payload(ReadDefinitionTool.Handle(state,
                JObject.Parse("{\"name\":\"TEST\",\"maxChars\":10}")));
            Assert.Equal(10, (int)paged["definition"]["returnedChars"]);
            Assert.True((bool)paged["definition"]["truncated"]);
            Assert.Equal(10, (int)paged["definition"]["nextOffset"]);

            var missing = ReadDefinitionTool.Handle(state, JObject.Parse("{\"name\":\"MISSING\"}"));
            Assert.True(missing.IsError);
        }

        [Fact]
        public void ToolRegistryBindsDefinitionTools()
        {
            var config = TestEnv.CreateConfig();
            var state = new RuntimeState(config);
            var registry = new ToolRegistry(config, state);

            Assert.True(registry.TryGet("validate_definition", out var validate));
            var validated = validate.Handler(new JObject { ["content"] = FixtureText("CAL_API_ARRAY_A") });
            Assert.NotEqual("not-implemented", (string)Payload(validated)["code"]);

            Assert.True(registry.TryGet("read_definition", out var read));
            var readResult = read.Handler(new JObject { ["name"] = "MISSING" });
            Assert.NotEqual("not-implemented", (string)Payload(readResult)["code"]);

            Assert.True(registry.TryGet("list_definitions", out var list));
            var listResult = list.Handler(new JObject());
            Assert.NotEqual("not-implemented", (string)Payload(listResult)["code"]);
        }

        [Fact]
        public void ListDefinitionsToolListsJsonFiles()
        {
            var temp = TestEnv.NewTempDir();
            var work = Path.Combine(temp, "work");
            Directory.CreateDirectory(Path.Combine(work, "fbs"));
            Directory.CreateDirectory(Path.Combine(work, "prgs"));
            File.WriteAllText(Path.Combine(work, "fbs", "AAA.json"), FixtureText("CAL_API_ARRAY_A"));
            File.WriteAllText(Path.Combine(work, "prgs", "BBB.json"), FixtureText("CAL_API_CJ_A"));

            var state = new RuntimeState(TestEnv.CreateConfig(workRoot: work));
            var result = ListDefinitionsTool.Handle(state);
            var payload = Payload(result);
            Assert.False(result.IsError);
            Assert.Equal("2 definition(s)", (string)payload["summary"]);
            Assert.Contains("fb  AAA  (fbs/AAA.json, ", (string)payload["detail"]);
            Assert.Contains("prg  BBB  (prgs/BBB.json, ", (string)payload["detail"]);
            var definitions = (JArray)payload["definitions"];
            Assert.Equal(2, definitions.Count);
            Assert.NotNull(definitions[0]["sha256"]);
            Assert.True((bool)definitions[0]["parseOk"]);

            var emptyWork = Path.Combine(TestEnv.NewTempDir(), "work");
            var empty = new RuntimeState(TestEnv.CreateConfig(workRoot: emptyWork));
            var emptyResult = ListDefinitionsTool.Handle(empty);
            Assert.Equal("No POU definitions yet", (string)Payload(emptyResult)["summary"]);
        }
    }
}
