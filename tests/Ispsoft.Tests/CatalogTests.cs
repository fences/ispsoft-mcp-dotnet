using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Plans;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Read-only tool behaviour against fixed inputs. Expected values come from
    /// the shipped catalog, CSV and docs data.
    /// </summary>
    public sealed class CatalogTests
    {
        private static RuntimeState NewState(string targetCpu = "auto")
        {
            return new RuntimeState(TestEnv.CreateConfig(targetCpu: targetCpu));
        }

        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        private static JObject DetailObject(McpToolResult result)
        {
            return JObject.Parse((string)Payload(result)["detail"]);
        }

        [Fact]
        public void CatalogInstructionMatchesCatalog()
        {
            var result = CatalogTool.Handle(
                NewState(),
                JObject.Parse("{\"instruction\":\"MOV\",\"targetCpu\":\"DVP-SX2\"}"));

            var payload = Payload(result);
            Assert.False(result.IsError);
            Assert.True((bool)payload["ok"]);
            Assert.Equal("ok", (string)payload["code"]);
            Assert.Contains("Catalog entry MOV: API 28, verified, family supported on SX2",
                (string)payload["summary"]);

            var detail = DetailObject(result);
            Assert.Equal("DVP-SX2", (string)detail["target_cpu"]);
            Assert.Equal(new[] { "SX2" }, detail["family_columns"].ToObject<string[]>());
            Assert.Equal("supported", (string)detail["family"]["status"]);
            Assert.Equal("MOV", (string)detail["instruction"]);
            Assert.Equal(28, (int)detail["entry"]["api_num"]);
            Assert.Equal("verified", (string)detail["entry"]["status"]);
            Assert.Equal("ok", (string)detail["evidence_status"]);
            Assert.IsType<JArray>(detail["operand_constraints"]);
        }

        [Fact]
        public void CatalogIndexMatchesCatalog()
        {
            var result = CatalogTool.Handle(NewState(), JObject.Parse("{\"targetCpu\":\"DVP-SS2\"}"));
            var payload = Payload(result);

            Assert.True((bool)payload["ok"]);
            var detailText = (string)payload["detail"];
            Assert.DoesNotContain("\n", detailText);

            var detail = JObject.Parse(detailText);
            Assert.Equal(398, (int)detail["instruction_count"]);
            Assert.Equal(398, (int)detail["verified_instruction_count"]);
            Assert.Equal(new[] { "SS2" }, detail["family_columns"].ToObject<string[]>());
            Assert.False((bool)detail["family_ambiguous_group"]);
            Assert.NotNull(detail["operand_constraint_source"]);
            Assert.Equal(73, ((JArray)detail["constrained_instructions"]).Count);
            Assert.Equal(398, ((JObject)detail["instructions"]).Count);
            Assert.Equal("1", (string)detail["element_mnemonics"]["LD"]["node_type"]);
            Assert.Equal("LdNo", (string)detail["element_mnemonics"]["LD"]["wrapper"]);
        }

        [Fact]
        public void DeviceRangeKnSpanMatchesCatalog()
        {
            var result = DeviceRangeTool.Handle(
                NewState(),
                JObject.Parse("{\"device\":\"K4Y0\",\"targetCpu\":\"DVP-SS2\"}"));

            var payload = Payload(result);
            Assert.True((bool)payload["ok"]);
            Assert.Equal("K4Y0: covers Y0..Y17 on SS2", (string)payload["summary"]);
            Assert.Contains("Combination: K4Y0 covers Y0..Y17 (16 bits; octal numbering)",
                (string)payload["detail"]);
        }

        [Fact]
        public void DeviceRangeTimerBandMatchesCatalog()
        {
            var result = DeviceRangeTool.Handle(
                NewState(),
                JObject.Parse("{\"device\":\"T200\",\"targetCpu\":\"DVP-SS2\"}"));

            var payload = Payload(result);
            Assert.True((bool)payload["ok"]);
            Assert.Equal("T200: T200~T239 10 ms on SS2", (string)payload["summary"]);
            Assert.Contains("Timer band: T200~T239 — 10 ms", (string)payload["detail"]);
        }

        [Fact]
        public void DeviceRangeWithoutExactTargetIsRejected()
        {
            var result = DeviceRangeTool.Handle(NewState(), JObject.Parse("{\"device\":\"T200\"}"));
            var payload = Payload(result);

            Assert.True(result.IsError);
            Assert.False((bool)payload["ok"]);
            Assert.Equal("No device-range band for target auto", (string)payload["summary"]);
            Assert.Contains("targetCpu", (string)payload["next"]);
        }

        [Fact]
        public void SpecialRegisterMatchesCatalog()
        {
            var result = SpecialRegisterTool.Handle(
                NewState(),
                JObject.Parse("{\"query\":\"M1012\",\"targetCpu\":\"DVP-SX2\"}"));

            var payload = Payload(result);
            Assert.True((bool)payload["ok"]);
            Assert.Contains("M1012 — 100 ms clock pulse", (string)payload["summary"]);

            var detail = DetailObject(result);
            Assert.Equal("model", (string)detail["target"]["kind"]);
            Assert.Equal("DVP-SX2", (string)detail["target"]["model"]);

            var matches = (JArray)detail["matches"];
            var curated = matches.FirstOrDefault(token =>
                (string)token["source"] == "curated-2018-pdf" && (string)token["addresses"] == "M1012");
            Assert.NotNull(curated);
            Assert.Equal("100 ms (50 ms ON / 50 ms OFF)", (string)curated["timing"]);
            Assert.Equal("exact", (string)curated["scope"]);
            Assert.Equal(78, (int)curated["source_page"]);
            Assert.Equal("documented", (string)curated["confidence"]);

            Assert.Contains(matches, token => (string)token["source"] == "chm");
        }

        [Fact]
        public void HelpMatchesCatalog()
        {
            var result = HelpTool.Handle(NewState(), JObject.Parse("{\"instruction\":\"MOV\"}"));
            var payload = Payload(result);

            Assert.True((bool)payload["ok"]);
            Assert.Equal("MOV: API 28, verified; 2 operands; page 314.html", (string)payload["summary"]);

            var detail = DetailObject(result);
            Assert.Equal(28, (int)detail["calibration"]["api_num"]);
            Assert.Equal("verified", (string)detail["calibration"]["status"]);
            var operands = (JArray)detail["help"]["operands"];
            Assert.Equal(2, operands.Count);
            Assert.Equal(new[] { "S", "D" }, operands.Select(token => (string)token["role"]).ToArray());
        }

        [Fact]
        public void HelpRoleFilterReturnsOneOperand()
        {
            var result = HelpTool.Handle(NewState(), JObject.Parse("{\"instruction\":\"MOV\",\"role\":\"d\"}"));
            var payload = Payload(result);
            var detail = DetailObject(result);

            var operands = (JArray)detail["help"]["operands"];
            Assert.Single(operands);
            Assert.Equal("D", (string)operands[0]["role"]);
            Assert.Contains("operand D", (string)payload["summary"]);
        }

        [Fact]
        public void ReadDocReturnsFullTextSliceAndToc()
        {
            var state = NewState();

            var full = ReadDocTool.Handle(state, JObject.Parse("{\"name\":\"01\"}"));
            var fullPayload = Payload(full);
            Assert.True((bool)fullPayload["ok"]);
            Assert.Contains("Read docs/01-container-format.md", (string)fullPayload["summary"]);
            Assert.True(((string)fullPayload["detail"]).Length > 100);

            var toc = ReadDocTool.Handle(state, JObject.Parse("{\"name\":\"README.md\"}"));
            var tocPayload = Payload(toc);
            Assert.Contains("table of contents", (string)tocPayload["summary"]);
            Assert.Contains("Sections:", (string)tocPayload["detail"]);

            var slice = ReadDocTool.Handle(state, JObject.Parse("{\"name\":\"01\",\"offset\":0,\"limit\":10}"));
            var slicePayload = Payload(slice);
            Assert.Equal("Read docs/01-container-format.md [0..10] (10 chars)",
                (string)slicePayload["summary"]);
            Assert.Equal(10, ((string)slicePayload["detail"]).Length);

            var unknown = ReadDocTool.Handle(state, JObject.Parse("{\"name\":\"99\"}"));
            var unknownPayload = Payload(unknown);
            Assert.False((bool)unknownPayload["ok"]);
            Assert.Equal("invalid-args", (string)unknownPayload["code"]);
            Assert.Equal("Unknown document name: \"99\"", (string)unknownPayload["summary"]);
        }

        [Theory]
        [InlineData("00")]
        [InlineData("docs/07-FBU-VIEWER.md")]
        public void ReadDocRejectsStaleExampleNames(string name)
        {
            var result = ReadDocTool.Handle(
                NewState(),
                new JObject { ["name"] = name });

            var payload = Payload(result);
            Assert.False((bool)payload["ok"]);
            Assert.Equal("invalid-args", (string)payload["code"]);
            Assert.Contains(name, (string)payload["summary"]);
            Assert.Contains("docs/07-troubleshooting.md", (string)payload["detail"]);
        }

        [Fact]
        public void SpecialRegisterRejectsEmptyQuery()
        {
            var result = SpecialRegisterTool.Handle(
                NewState(),
                JObject.Parse("{\"query\":\"\"}"));

            var payload = Payload(result);
            Assert.False((bool)payload["ok"]);
            Assert.Equal("invalid-args", (string)payload["code"]);
            Assert.Contains("requires an address or name", (string)payload["summary"]);
        }

        [Fact]
        public void SpecialRegisterUnknownAddressIsNotFound()
        {
            var result = SpecialRegisterTool.Handle(
                NewState(),
                JObject.Parse("{\"query\":\"M9999\",\"targetCpu\":\"DVP-ES2\"}"));

            var payload = Payload(result);
            Assert.False((bool)payload["ok"]);
            Assert.Equal("not-found", (string)payload["code"]);
            Assert.Contains("No special register matched", (string)payload["summary"]);
        }

        [Fact]
        public void SpecialRegisterAreaOnlyMatchIsNotFoundWithArea()
        {
            var result = SpecialRegisterTool.Handle(
                NewState(),
                JObject.Parse("{\"query\":\"M1270\",\"targetCpu\":\"DVP-ES2\"}"));

            var payload = Payload(result);
            Assert.False((bool)payload["ok"]);
            Assert.Equal("not-found", (string)payload["code"]);
            Assert.Contains("No specific description for \"M1270\"", (string)payload["summary"]);
            Assert.Contains("M1000~M1999", (string)payload["summary"]);

            var detail = DetailObject(result);
            Assert.Contains("has no specific curated or CHM entry", (string)detail["message"]);
            Assert.Equal("M1000~M1999", (string)detail["matches"][0]["addresses"]);
        }

        [Fact]
        public void ListDefinitionsIsEmptyThenListsJsonFiles()
        {
            var empty = new RuntimeState(TestEnv.CreateConfig());
            var emptyPayload = Payload(ListDefinitionsTool.Handle(empty));
            Assert.Equal("No POU definitions yet", (string)emptyPayload["summary"]);

            var config = TestEnv.CreateConfig();
            Directory.CreateDirectory(Path.Combine(config.WorkRoot, "fbs"));
            Directory.CreateDirectory(Path.Combine(config.WorkRoot, "prgs"));
            File.WriteAllText(Path.Combine(config.WorkRoot, "fbs", "MyFb.json"),
                "{\"name\":\"MyFb\",\"kind\":\"fb\",\"networks\":[]}");
            File.WriteAllText(Path.Combine(config.WorkRoot, "prgs", "MyPrg.json"),
                "{\"name\":\"MyPrg\",\"kind\":\"prg\",\"networks\":[]}");

            var state = new RuntimeState(config);
            var payload = Payload(ListDefinitionsTool.Handle(state));
            Assert.Equal("2 definition(s)", (string)payload["summary"]);
            Assert.Contains("fb  MyFb  (fbs/MyFb.json, ", (string)payload["detail"]);
            Assert.Contains("prg  MyPrg  (prgs/MyPrg.json, ", (string)payload["detail"]);
            var definitions = (JArray)payload["definitions"];
            Assert.Equal(2, definitions.Count);
            Assert.NotNull(definitions[0]["sha256"]);
            Assert.False((bool)definitions[0]["parseOk"]);
        }

        [Fact]
        public void HealthReportsDocsAndDefinitionSchema()
        {
            var payload = Payload(HealthTool.Handle(NewState()));
            Assert.True((bool)payload["ok"], payload.ToString());
            Assert.True((bool)payload["docs"]["ok"], payload["docs"].ToString());
            Assert.Empty((JArray)payload["docs"]["missing"]);
            Assert.True((bool)payload["definitionSchema"]["available"]);
            Assert.Contains("draft/2020-12", (string)payload["definitionSchema"]["draft"]);
        }

        [Fact]
        public void PlanStatusReturnsEmptyListWhenNoPlansExist()
        {
            var state = new RuntimeState(TestEnv.CreateConfig());
            var payload = Payload(PlanStatusTool.Handle(state, new JObject()));
            Assert.True((bool)payload["ok"]);
            Assert.Equal(0, (int)payload["count"]);
            Assert.Empty((JArray)payload["plans"]);
        }

        [Fact]
        public void ListDefinitionsRespectsLimit()
        {
            var config = TestEnv.CreateConfig();
            Directory.CreateDirectory(Path.Combine(config.WorkRoot, "fbs"));
            File.WriteAllText(Path.Combine(config.WorkRoot, "fbs", "One.json"),
                "{\"name\":\"One\",\"kind\":\"fb\",\"networks\":[]}");
            File.WriteAllText(Path.Combine(config.WorkRoot, "fbs", "Two.json"),
                "{\"name\":\"Two\",\"kind\":\"fb\",\"networks\":[]}");
            var state = new RuntimeState(config);

            var payload = Payload(ListDefinitionsTool.Handle(state,
                new JObject { ["limit"] = 1 }));
            Assert.Equal(2, (int)payload["count"]);
            Assert.Equal(1, (int)payload["returned"]);
            Assert.True((bool)payload["truncated"]);
            Assert.Single((JArray)payload["definitions"]);
        }

        [Fact]
        public void PlanStatusRespectsLimit()
        {
            var config = TestEnv.CreateConfig();
            for (var index = 1; index <= 3; index++)
            {
                PlanStore.Create(config, "hash" + index, "PLAN_" + index, "fb",
                    Path.Combine(config.WorkRoot, "fbs", "PLAN_" + index + ".json"),
                    "DVP-ES2", null, new JArray(), new JArray());
            }
            var state = new RuntimeState(config);

            var payload = Payload(PlanStatusTool.Handle(state,
                new JObject { ["limit"] = 2 }));
            Assert.Equal(3, (int)payload["count"]);
            Assert.Equal(2, (int)payload["returned"]);
            Assert.True((bool)payload["truncated"]);
            Assert.Equal(2, ((JArray)payload["plans"]).Count);
        }

        [Fact]
        public void HealthSummaryOmitsDiagnosticsAndFullKeepsThem()
        {
            var state = NewState();

            var summary = Payload(HealthTool.Handle(state, new JObject()));
            Assert.Equal("summary", (string)summary["detailMode"]);
            Assert.Null(summary["paths"]);
            Assert.Null(summary["targets"]);
            Assert.NotNull(summary["target"]);
            Assert.NotNull(summary["templates"]);
            Assert.True((bool)summary["docs"]["ok"]);

            var full = Payload(HealthTool.Handle(state, new JObject { ["detail"] = "full" }));
            Assert.NotNull(full["paths"]);
            Assert.NotNull(full["targets"]);
            Assert.Null(full["detailMode"]);
        }
    }
}
