using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Packaging;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Encode -> pack -> decode -> byte compare, plus read_build_output.
    /// Package bytes are not compared (ZipCrypto salt is random); decode output is.
    /// </summary>
    public sealed class RoundTripTests
    {
        public static IEnumerable<object[]> Fixtures()
        {
            return Directory.GetFiles(TestEnv.DefinitionsDir(), "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new object[] { path })
                .ToList();
        }

        private static string TemplateFor(string kind)
        {
            return Path.Combine(
                TestEnv.ToolkitRoot(),
                "calibration",
                kind == "prg" ? "SampleProgram.MPU" : "SampleFbGuide.FBU");
        }

        [Theory]
        [MemberData(nameof(Fixtures))]
        public void EncodePackDecodeRoundTrips(string fixturePath)
        {
            var parsed = DefinitionJson.Parse(File.ReadAllText(fixturePath));
            Assert.True(parsed.Ok);

            var templateBytes = File.ReadAllBytes(TemplateFor(parsed.Definition.Kind));
            var result = BuildPipeline.Verify(parsed.Definition, templateBytes);

            Assert.Equal(result.SourceBytes, Cp1252.Encode(result.DecodedText));
            Assert.Equal(PackageWriter.EntryName, PackageDecoder.Decode(result.PackageBytes).EntryName);
            Assert.Equal(result.TemplateModelCode, result.PackageModelCode);
            Assert.Equal(152, result.ZipOffset);
            Assert.True(result.PackageBytes.Length > 152);
            Assert.Equal((uint)result.PackageBytes.Length - 152u, ByteView.U32(result.PackageBytes, 0x94));
        }

        [Fact]
        public void BuildPipelineRejectsAnUnrepresentableSource()
        {
            var parsed = DefinitionJson.Parse(File.ReadAllText(
                Path.Combine(TestEnv.DefinitionsDir(), "CAL_API_ARRAY_A.json")));
            Assert.True(parsed.Ok);
            parsed.Definition.Networks[0].Title = "CAL \u4E2D";
            Assert.Throws<InvalidOperationException>(() =>
                BuildPipeline.Verify(parsed.Definition, File.ReadAllBytes(TemplateFor("fb"))));
        }

        [Fact]
        public void ReadBuildOutputReturnsTextAndReadsPlanStaging()
        {
            var temp = TestEnv.NewTempDir();
            var config = TestEnv.CreateConfig(outputDir: temp);
            var state = new Ispsoft.Core.RuntimeState(config);
            var text = "hello\r\nworld\r\n";
            File.WriteAllBytes(Path.Combine(temp, "TEST.src.txt"), Cp1252.Encode(text));

            var result = ReadBuildOutputTool.Handle(state, JObject.Parse("{\"name\":\"TEST\"}"));
            Assert.False(result.IsError);
            var payload = (JObject)result.StructuredContent;
            Assert.True((bool)payload["ok"]);
            Assert.Equal("Read TEST.src.txt (3 lines)", (string)payload["summary"]);
            Assert.Equal(text, (string)payload["detail"]);

            var missing = ReadBuildOutputTool.Handle(state, JObject.Parse("{\"name\":\"MISSING\"}"));
            Assert.True(missing.IsError);

            var staging = Path.Combine(config.StagingRoot, "plan_test");
            Directory.CreateDirectory(staging);
            File.WriteAllBytes(Path.Combine(staging, "PLANNED.src.txt"), Cp1252.Encode("planned\r\n"));
            var plan = ReadBuildOutputTool.Handle(state,
                JObject.Parse("{\"name\":\"PLANNED\",\"planId\":\"plan_test\"}"));
            Assert.False(plan.IsError);
            Assert.Equal("planned\r\n", (string)((JObject)plan.StructuredContent)["detail"]);

            var unsafePlan = ReadBuildOutputTool.Handle(state,
                JObject.Parse("{\"name\":\"PLANNED\",\"planId\":\"../escape\"}"));
            Assert.True(unsafePlan.IsError);
        }
    }
}
