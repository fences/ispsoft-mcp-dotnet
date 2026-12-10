using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// End-to-end contract checks over stdio: 19 tools, valid JSON-RPC
    /// envelopes, tool-level isError, protocol-level unknown-tool errors, and
    /// the CLI report flags.
    /// </summary>
    public sealed class ToolContractTests
    {
        private static Dictionary<string, string> ServerEnvironment()
        {
            var temp = TestEnv.NewTempDir();
            return new Dictionary<string, string>
            {
                ["ISPSOFT_TOOLKIT_ROOT"] = TestEnv.ToolkitRoot(),
                ["ISPSOFT_WORK_ROOT"] = Path.Combine(temp, "work"),
                ["ISPSOFT_OUTPUT_DIR"] = Path.Combine(temp, "output"),
                ["ISPSOFT_DATA_ROOT"] = Path.Combine(temp, "data"),
                ["ISPSOFT_TARGET_CPU"] = "auto"
            };
        }

        [Fact]
        public void ToolsOverStdioExposeContractAndToolErrors()
        {
            var environment = ServerEnvironment();
            var requests = new[]
            {
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 1,
                    ["method"] = "initialize",
                    ["params"] = new JObject
                    {
                        ["protocolVersion"] = "2025-06-18",
                        ["capabilities"] = new JObject(),
                        ["clientInfo"] = new JObject { ["name"] = "xunit", ["version"] = "1" }
                    }
                }.ToString(Formatting.None),
                new JObject { ["jsonrpc"] = "2.0", ["id"] = 2, ["method"] = "tools/list" }
                    .ToString(Formatting.None),
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 3,
                    ["method"] = "tools/call",
                    ["params"] = new JObject { ["name"] = "health", ["arguments"] = new JObject() }
                }.ToString(Formatting.None),
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 4,
                    ["method"] = "tools/call",
                    ["params"] = new JObject
                    {
                        ["name"] = "catalog",
                        ["arguments"] = new JObject { ["instruction"] = "MOV", ["targetCpu"] = "DVP-SX2" }
                    }
                }.ToString(Formatting.None),
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 5,
                    ["method"] = "tools/call",
                    ["params"] = new JObject
                    {
                        ["name"] = "validate_source",
                        ["arguments"] = new JObject { ["srcText"] = "x" }
                    }
                }.ToString(Formatting.None),
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 6,
                    ["method"] = "tools/call",
                    ["params"] = new JObject { ["name"] = "nope", ["arguments"] = new JObject() }
                }.ToString(Formatting.None),
                new JObject { ["jsonrpc"] = "2.0", ["id"] = 7, ["method"] = "resources/list" }
                    .ToString(Formatting.None),
                new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = 8,
                    ["method"] = "resources/read",
                    ["params"] = new JObject { ["uri"] = "ispsoft://docs/22-definition-format.md" }
                }.ToString(Formatting.None)
            };

            var result = TestProcess.Run(null, requests, environment);

            Assert.Equal(0, result.ExitCode);
            Assert.True(result.StdoutBytes.Length > 0);
            Assert.Equal((byte)'{', result.StdoutBytes[0]);
            Assert.Contains("[ispsoft-mcp]", result.Stderr);
            Assert.DoesNotContain("[ispsoft-mcp]", result.StdoutText);

            var lines = result.StdoutText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(8, lines.Length);
            var responses = lines.Select(JObject.Parse).ToList();

            var instructions = (string)responses[0]["result"]["instructions"];
            Assert.Equal("ispsoft-mcp", (string)responses[0]["result"]["serverInfo"]["name"]);
            Assert.Contains("JSON", instructions);
            Assert.Contains("never executes scripts or external processes", instructions);
            Assert.Contains("Markdown", instructions);
            Assert.Contains("user's language", instructions);

            var tools = (JArray)responses[1]["result"]["tools"];
            Assert.Equal(22, tools.Count);
            Assert.Equal(new[]
            {
                "health", "catalog", "search_catalog", "help", "device_range", "special_register",
                "read_doc", "search_docs", "decode_package", "decode_isp", "analyze_pou",
                "list_definitions", "read_definition", "read_build_output", "validate_definition",
                "validate_source", "run_regression", "prepare_plan", "build_plan", "deliver_plan",
                "plan_status", "discard_plan"
            }, tools.Select(tool => (string)tool["name"]).ToArray());

            foreach (var tool in tools)
            {
                Assert.Equal("object", (string)tool["inputSchema"]["type"]);
                Assert.False((bool)tool["inputSchema"]["additionalProperties"]);
                Assert.NotNull(tool["annotations"]);
                Assert.False(string.IsNullOrWhiteSpace((string)tool["title"]));
            }

            var byName = tools.ToDictionary(tool => (string)tool["name"]);
            Assert.Equal(new[] { "name", "kind", "content" },
                byName["prepare_plan"]["inputSchema"]["required"].Select(token => (string)token).ToArray());
            Assert.Equal(new[] { "planId", "approve" },
                byName["deliver_plan"]["inputSchema"]["required"].Select(token => (string)token).ToArray());
            Assert.NotNull(byName["catalog"]["inputSchema"]["properties"]["instruction"]);
            Assert.NotNull(byName["help"]["inputSchema"]["properties"]["role"]);
            Assert.NotNull(byName["device_range"]["inputSchema"]["properties"]["device"]);
            Assert.NotNull(byName["special_register"]["inputSchema"]["properties"]["query"]);
            Assert.NotNull(byName["decode_isp"]["inputSchema"]["properties"]["path"]);
            Assert.NotNull(byName["decode_isp"]["inputSchema"]["properties"]["pou"]);
            Assert.NotNull(byName["validate_definition"]["inputSchema"]["properties"]["emitSource"]);
            Assert.NotNull(byName["validate_definition"]["inputSchema"]["properties"]["dryRun"]);

            Assert.False((bool)responses[2]["result"]["isError"]);
            Assert.True((bool)responses[2]["result"]["structuredContent"]["ok"]);
            Assert.Contains(".NETFramework,Version=v4.8",
                (string)responses[2]["result"]["structuredContent"]["runtime"]["framework"]);
            Assert.NotNull(responses[2]["result"]["structuredContent"]["target"]);
            Assert.NotNull(responses[2]["result"]["structuredContent"]["templates"]["fb"]);

            Assert.False((bool)responses[3]["result"]["isError"]);
            Assert.True((bool)responses[3]["result"]["structuredContent"]["ok"]);
            Assert.Contains("Catalog entry MOV: API 28",
                (string)responses[3]["result"]["structuredContent"]["summary"]);

            Assert.True((bool)responses[4]["result"]["isError"]);
            Assert.Equal("gate-rejected", (string)responses[4]["result"]["structuredContent"]["code"]);
            Assert.Equal("parse",
                (string)responses[4]["result"]["structuredContent"]["violations"][0]["code"]);
            Assert.Null(responses[4]["error"]);

            Assert.Equal(-32602, (int)responses[5]["error"]["code"]);
            Assert.Equal("Unknown tool: nope", (string)responses[5]["error"]["message"]);

            var resources = (JArray)responses[6]["result"]["resources"];
            Assert.NotEmpty(resources);
            Assert.Contains(resources, item => (string)item["uri"] == "ispsoft://docs/22-definition-format.md");
            Assert.Contains(resources, item => (string)item["uri"] == "ispsoft://catalog/ispsoft-3.22.json");

            var contents = (JArray)responses[7]["result"]["contents"];
            Assert.Single(contents);
            Assert.Equal("ispsoft://docs/22-definition-format.md", (string)contents[0]["uri"]);
            Assert.Contains("definition", ((string)contents[0]["text"]).ToLowerInvariant());
        }

        [Fact]
        public void CliHealthDoctorAndVersionAreValid()
        {
            var environment = ServerEnvironment();

            var health = TestProcess.Run(new[] { "--health" }, null, environment);
            Assert.Equal(0, health.ExitCode);
            Assert.Equal((byte)'{', health.StdoutBytes[0]);
            var healthReport = JObject.Parse(health.StdoutText);
            Assert.True((bool)healthReport["ok"]);
            Assert.Equal("ispsoft-mcp", (string)healthReport["server"]["name"]);
            Assert.Contains("4.8", (string)healthReport["runtime"]["framework"]);
            Assert.Equal(398, (int)healthReport["catalog"]["instructions"]);
            Assert.Equal(73, (int)healthReport["operand_constraints"]["count"]);
            Assert.Equal(23, ((JArray)healthReport["targets"]).Count);

            var doctor = TestProcess.Run(new[] { "--doctor" }, null, environment);
            Assert.Equal(0, doctor.ExitCode);
            var doctorReport = JObject.Parse(doctor.StdoutText);
            Assert.True((bool)doctorReport["ok"]);
            Assert.True((bool)doctorReport["checks"]["framework"]["ok"]);
            Assert.True((int)doctorReport["checks"]["framework"]["release"] >= 528040);
            Assert.True((bool)doctorReport["checks"]["os"]["ok"]);
            Assert.True((bool)doctorReport["checks"]["workRoot"]["ok"]);
            Assert.True((bool)doctorReport["checks"]["outputDir"]["ok"]);
            Assert.Equal(23, (int)doctorReport["targetCount"]);

            var version = TestProcess.Run(new[] { "--version" }, null, environment);
            Assert.Equal(0, version.ExitCode);
            Assert.Equal((byte)'i', version.StdoutBytes[0]);
            Assert.Equal("ispsoft-mcp 1.2.1", version.StdoutText.Trim());
        }
    }
}
