using System.IO;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Failure results must be actionable for a model: a stable code, one of
    /// message/summary, and hint/next where the caller can do something. Plan
    /// failures also expose structured violations/errors instead of a JSON string.
    /// </summary>
    public sealed class ErrorContractTests
    {
        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        private static RuntimeState State(bool write = false)
        {
            var config = TestEnv.CreateConfig(targetCpu: "DVP-ES2");
            if (write)
            {
                config.Mode = McpMode.Write;
                config.ApprovalMode = ApprovalMode.Client;
            }
            return new RuntimeState(config);
        }

        private static void AssertActionable(McpToolResult result, string code)
        {
            Assert.True(result.IsError, "expected isError:true");
            var payload = Payload(result);
            Assert.Equal(code, (string)payload["code"]);
            Assert.False(string.IsNullOrEmpty((string)payload["summary"]));
            Assert.True(
                !string.IsNullOrEmpty((string)payload["hint"]) ||
                !string.IsNullOrEmpty((string)payload["next"]),
                "a failure must say what to do next");
            Assert.NotNull(result.Meta);
        }

        [Fact]
        public void MissingArtifactsAndDefinitionsUseNotFound()
        {
            var state = State();

            AssertActionable(ReadBuildOutputTool.Handle(state,
                new JObject { ["name"] = "MISSING_OUTPUT" }), "not-found");

            var definition = ReadDefinitionTool.Handle(state,
                new JObject { ["name"] = "MISSING_DEFINITION" });
            var payload = Payload(definition);
            Assert.True(definition.IsError);
            Assert.Equal("not-found", (string)payload["code"]);

            AssertActionable(DecodePackageTool.Handle(state,
                new JObject { ["path"] = "missing.FBU" }), "not-found");
        }

        [Fact]
        public void InvalidArgumentsUseTheCanonicalCode()
        {
            var state = State(write: true);

            var badKind = ValidateDefinitionTool.Handle(state,
                new JObject { ["content"] = "{}", ["kind"] = "bad" });
            Assert.Equal("invalid-args", (string)Payload(badKind)["code"]);

            var noSource = ValidateSourceTool.Handle(state, new JObject());
            Assert.Equal("invalid-args", (string)Payload(noSource)["code"]);

            var noContent = PreparePlanTool.Handle(state,
                new JObject { ["name"] = "ERR_ARGS", ["kind"] = "fb" });
            Assert.Equal("invalid-args", (string)Payload(noContent)["code"]);

            var badOutputName = ReadBuildOutputTool.Handle(state,
                new JObject { ["name"] = "not a name!" });
            Assert.Equal("invalid-args", (string)Payload(badOutputName)["code"]);
        }

        [Fact]
        public void BuildGateFailureExposesStructuredViolations()
        {
            var state = State(write: true);
            var definition = new JObject
            {
                ["name"] = "ERR_GATE",
                ["kind"] = "fb",
                ["variables"] = new JArray(
                    new JObject { ["name"] = "A", ["type"] = "BOOL", ["scope"] = "VAR" },
                    new JObject { ["name"] = "B", ["type"] = "BOOL", ["scope"] = "VAR" }),
                ["networks"] = new JArray(new JObject
                {
                    ["title"] = "N1",
                    ["root"] = new JArray(new JObject { ["kind"] = "no", ["device"] = "A" }),
                    ["out"] = new JArray(new JObject
                    {
                        ["kind"] = "inst",
                        ["symbol"] = "NOPE",
                        ["api"] = 0,
                        ["inputs"] = new JArray("A"),
                        ["outputs"] = new JArray("B")
                    })
                })
            };

            var prepared = Payload(PreparePlanTool.Handle(state, new JObject
            {
                ["name"] = "ERR_GATE",
                ["kind"] = "fb",
                ["content"] = definition.ToString(),
                ["targetCpu"] = "DVP-ES2"
            }));
            Assert.True((bool)prepared["ok"], prepared.ToString());
            var plan = (JObject)prepared["plan"];

            var built = BuildPlanTool.Handle(state, new JObject
            {
                ["planId"] = (string)plan["planId"],
                ["expectHash"] = (string)plan["planHash"]
            });

            Assert.True(built.IsError, "the unknown instruction must fail the gate");
            var payload = Payload(built);
            Assert.True((string)payload["cause"] == "catalog-violation", payload.ToString());
            var violations = payload["violations"] as JArray;
            Assert.NotNull(violations);
            Assert.NotEmpty(violations);
            Assert.False(string.IsNullOrEmpty((string)violations[0]["code"]));
            Assert.False(string.IsNullOrEmpty((string)violations[0]["message"]));
            // detail remains for older clients, but it is no longer the only copy.
            Assert.Equal(JTokenType.String, payload["detail"].Type);
        }
    }
}
