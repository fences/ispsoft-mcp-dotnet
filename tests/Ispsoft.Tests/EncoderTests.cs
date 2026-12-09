using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// The JSON encoder must reproduce every calibration .src.txt byte-for-byte
    /// (CP1252, CRLF, no BOM).
    /// </summary>
    public sealed class EncoderTests
    {
        public static IEnumerable<object[]> Fixtures()
        {
            return Directory.GetFiles(TestEnv.DefinitionsDir(), "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new object[] { path })
                .ToList();
        }

        [Theory]
        [MemberData(nameof(Fixtures))]
        public void EncoderMatchesCalibrationSource(string fixturePath)
        {
            var parsed = DefinitionJson.Parse(File.ReadAllText(fixturePath));
            Assert.True(parsed.Ok,
                Path.GetFileName(fixturePath) + ": " +
                string.Join("; ", parsed.Errors.Select(issue => issue.Code + ": " + issue.Message)));

            var expectedPath = Path.Combine(
                TestEnv.ToolkitRoot(),
                "calibration",
                Path.GetFileNameWithoutExtension(fixturePath) + ".src.txt");
            Assert.True(File.Exists(expectedPath), "Missing golden source: " + expectedPath);
            var expected = File.ReadAllBytes(expectedPath);

            var actual = LadderEncoder.Encode(parsed.Definition).Bytes;
            Assert.Equal(expected.Length, actual.Length);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void EncoderUsesCrlfAndCp1252WithoutBom()
        {
            var parsed = DefinitionJson.Parse(File.ReadAllText(
                Path.Combine(TestEnv.DefinitionsDir(), "SampleFbGuide.json")));
            Assert.True(parsed.Ok);

            var bytes = LadderEncoder.Encode(parsed.Definition).Bytes;
            Assert.NotEqual(0xEF, bytes[0]);
            Assert.NotEqual(0xBB, bytes[1]);
            Assert.NotEqual(0xBF, bytes[2]);
            Assert.Contains((byte)0x0D, bytes);
            Assert.Contains((byte)0x0A, bytes);
            Assert.Contains((byte)0x97, bytes);
        }
    }
}
