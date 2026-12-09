using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Regression;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// In-process regression checks (encoder over all definitions and the
    /// instruction-chain split) plus the AV/no-spawn source guard.
    /// </summary>
    public sealed class RegressionTests
    {
        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        [Fact]
        public void RegressionOverAllFixturesMatchesTheToolkit()
        {
            var toolkit = ToolkitLoader.At(TestEnv.ToolkitRoot());
            var result = RegressionRunner.Run(toolkit, new[] { TestEnv.DefinitionsDir() });
            Assert.True(result.Ok, result.Encoder.Output + "\n\n" + result.Instructions.Output);
            Assert.True(result.Encoder.Ok);
            Assert.True(result.Instructions.Ok);
            Assert.True(result.DurationMs >= 0);

            var fixtureCount = Directory.GetFiles(TestEnv.DefinitionsDir(), "*.json").Length;
            Assert.Contains("PASS: " + fixtureCount + " fixture(s)", result.Encoder.Output);
            Assert.DoesNotContain("FAIL", result.Encoder.Output);
            foreach (var symbol in new[] { "TMR", "CNT", "SUB", "MUL", "DIV", "INC", "DEC", "BMOV", "XCH" })
            {
                Assert.Contains("PASS  " + symbol, result.Instructions.Output);
            }
            Assert.Contains("PASS: all 9 instruction chains", result.Instructions.Output);
        }

        [Fact]
        public void RegressionToolReturnsExpectedPayload()
        {
            var config = TestEnv.CreateConfig();
            var state = new RuntimeState(config);
            var payload = Payload(RunRegressionTool.Handle(state));
            Assert.True((bool)payload["ok"], payload.ToString());
            Assert.Equal("ok", (string)payload["code"]);
            Assert.Contains("Regression tests", (string)payload["summary"]);
            Assert.True((int)payload["durationMs"] >= 0);
            Assert.True((bool)payload["encoder"]["ok"]);
            Assert.True((bool)payload["instructions"]["ok"]);
            Assert.Contains("PASS: all 9 instruction chains", (string)payload["instructions"]["output"]);
            Assert.True(((string)payload["detail"]).Length <= 20000);
        }

        [Fact]
        public void RegressionFailsForADefinitionThatDoesNotMatchTheExport()
        {
            var temp = TestEnv.NewTempDir();
            var fixture = Path.Combine(TestEnv.DefinitionsDir(), "CAL_API_ASC_C.json");
            var json = JObject.Parse(File.ReadAllText(fixture));
            json["networks"][0]["title"] = "regression drift";
            File.WriteAllText(Path.Combine(temp, "CAL_API_ASC_C.json"),
                json.ToString(Newtonsoft.Json.Formatting.Indented));

            var toolkit = ToolkitLoader.At(TestEnv.ToolkitRoot());
            var result = RegressionRunner.Run(toolkit, new[] { temp });
            Assert.False(result.Ok);
            Assert.False(result.Encoder.Ok);
            Assert.Contains("FAIL  CAL_API_ASC_C", result.Encoder.Output);
        }

        [Fact]
        public void ShippedSourceDoesNotSpawnShellsOrUseTheNetwork()
        {
            var src = Path.Combine(FindRepoRoot(), "src");
            var forbidden = new[]
            {
                "Process.Start(",
                "new ProcessStartInfo",
                "ProcessStartInfo {",
                "new HttpClient",
                "new WebClient",
                "WebRequest.Create",
                "HttpWebRequest",
                "Assembly.Load",
                "CSharpCodeProvider",
                "CompileAssemblyFromSource"
            };
            foreach (var file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(file);
                foreach (var token in forbidden)
                {
                    Assert.True(text.IndexOf(token, StringComparison.Ordinal) < 0,
                        Path.GetFileName(file) + " contains " + token);
                }
            }
        }

        private static string FindRepoRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Ispsoft.sln")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
            throw new InvalidOperationException("Repository root not found.");
        }
    }
}
