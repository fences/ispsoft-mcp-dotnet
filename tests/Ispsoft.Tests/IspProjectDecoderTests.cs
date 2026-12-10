using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Ispsoft;
using Ispsoft.Core.Packaging;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// decode_isp: the unprotected Delta ISPSoft project container
    /// (164-byte header + raw DEFLATE program data).
    /// </summary>
    public sealed class IspProjectDecoderTests
    {
        private const string DemoSource =
            "<PROJECT>\r\n" +
            "Prj_Name=DemoLine\r\n" +
            "Prj_DT=ES2\r\n" +
            "Prj_ISPVer=3.25 ,2026/9/22,2026\r\n" +
            "Active_CodePage=1256\r\n" +
            "VERSION_FORSAVE=1020\r\n" +
            "</PROJECT>\r\n" +
            "<POU>\r\n" +
            "P_Name=PRG_MAIN\r\n" +
            "P_type=0\r\n" +
            "P_Lang=1\r\n" +
            "<LOCAL_VAR>\r\n" +
            "RUN : BOOL := FALSE {VAR}\r\n" +
            "</LOCAL_VAR>\r\n" +
            "<NETWORK_START>\r\n" +
            "[LD_NODE]\r\nTYPE=1\r\nDEV_NAME=X0\r\n[END_LD_NODE]\r\n" +
            "<NETWORK_END>\r\n" +
            "</POU>\r\n" +
            "<POU>\r\n" +
            "P_Name=FB_JACK\r\n" +
            "P_type=1\r\n" +
            "P_Lang=1\r\n" +
            "(* سلام *)\r\n" +
            "<LOCAL_VAR>\r\n" +
            "</LOCAL_VAR>\r\n" +
            "<NETWORK_START>\r\n" +
            "<NETWORK_END>\r\n" +
            "<NETWORK_START>\r\n" +
            "<NETWORK_END>\r\n" +
            "</POU>\r\n";

        private static byte[] BuildSource(string text, int codePage)
        {
            return Encoding.GetEncoding(codePage).GetBytes(text);
        }

        private static byte[] Deflate(byte[] data)
        {
            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, true))
                {
                    deflate.Write(data, 0, data.Length);
                }
                return output.ToArray();
            }
        }

        private static void U16(byte[] target, int offset, ushort value)
        {
            target[offset] = (byte)(value & 0xFF);
            target[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        private static void U32(byte[] target, int offset, uint value)
        {
            target[offset] = (byte)(value & 0xFF);
            target[offset + 1] = (byte)((value >> 8) & 0xFF);
            target[offset + 2] = (byte)((value >> 16) & 0xFF);
            target[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static byte[] BuildIsp(
            string text,
            int codePage = 1256,
            bool legacy = false,
            bool corruptCrc = false,
            ushort method = 8)
        {
            var source = BuildSource(text, codePage);
            var compressed = Deflate(source);
            var header = new byte[IspProjectDecoder.HeaderSize];
            U32(header, 0x10, 8); // ES2
            U32(header, 0x7C, (uint)source.Length);
            U32(header, 0x5C, 40);
            header[0x5E] = 0;
            header[0x5F] = 1;

            var payload = new byte[6 + compressed.Length];
            U16(payload, 0, method);
            U32(payload, 2, corruptCrc ? 0 : Crc32.Of(source));
            Buffer.BlockCopy(compressed, 0, payload, 6, compressed.Length);

            if (legacy)
            {
                U32(header, 0x94, (uint)payload.Length);
                U32(header, 0x98, 0);
                return header.Concat(payload).ToArray();
            }

            const int compiledGap = 12;
            var programOffset = IspProjectDecoder.HeaderSize + compiledGap;
            U32(header, 0x94, (uint)payload.Length);
            U32(header, 0x98, (uint)programOffset);
            U32(header, 0x9C, compiledGap);
            U32(header, 0x58, (uint)(programOffset + payload.Length));

            var bytes = new byte[programOffset + payload.Length + 40];
            Buffer.BlockCopy(header, 0, bytes, 0, header.Length);
            Buffer.BlockCopy(payload, 0, bytes, programOffset, payload.Length);
            return bytes;
        }

        private static string WriteProject(string directory, string name, byte[] bytes)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        [Fact]
        public void DecodesProgramDataTableLayout()
        {
            var project = IspProjectDecoder.Decode(BuildIsp(DemoSource));

            Assert.Equal(1256, project.CodePage);
            Assert.Equal("program-data-table", project.Layout);
            Assert.Equal(8u, project.PlcType);
            Assert.Equal("ES2", project.PlcFamily);
            Assert.Equal("3.25", project.IspSoftVersion);
            Assert.Equal("DemoLine", project.Properties["Prj_Name"]);
            Assert.Equal(BuildSource(DemoSource, 1256).Length, project.UncompressedSize);
            Assert.Contains("سلام", project.SourceText);

            Assert.Equal(2, project.Pous.Count);
            Assert.Equal("PRG_MAIN", project.Pous[0].Name);
            Assert.Equal("program", project.Pous[0].Type);
            Assert.Equal(1, project.Pous[0].NetworkCount);
            Assert.Equal("FB_JACK", project.Pous[1].Name);
            Assert.Equal("fb", project.Pous[1].Type);
            Assert.Equal(2, project.Pous[1].NetworkCount);
        }

        [Fact]
        public void DecodesLegacyFixedLayout()
        {
            var project = IspProjectDecoder.Decode(BuildIsp(DemoSource, legacy: true));

            Assert.Equal("fixed-0xA4", project.Layout);
            Assert.Equal("DemoLine", project.Properties["Prj_Name"]);
            Assert.Equal(2, project.Pous.Count);
        }

        [Fact]
        public void RejectsStreamAboveConfiguredLimit()
        {
            var bytes = BuildIsp(DemoSource);
            var error = Assert.Throws<IspDecodeException>(
                () => IspProjectDecoder.Decode(bytes, maxUncompressedBytes: 64));
            Assert.Equal(IspDecodeErrorCode.TooLarge, error.Code);
            Assert.Contains("limit=64", error.Detail);
        }

        [Fact]
        public void RejectsDeclaredSizeAboveLimitBeforeInflating()
        {
            var bytes = BuildIsp(DemoSource);
            U32(bytes, 0x7C, 10 * 1024 * 1024);
            var error = Assert.Throws<IspDecodeException>(
                () => IspProjectDecoder.Decode(bytes, maxUncompressedBytes: 1024));
            Assert.Equal(IspDecodeErrorCode.TooLarge, error.Code);
        }

        [Fact]
        public void PouOffsetsSelectTheSameBlockWithoutPerPouCopies()
        {
            var project = IspProjectDecoder.Decode(BuildIsp(DemoSource));

            var pou = project.Pous[1];
            var text = project.PouSource(pou);
            Assert.StartsWith("<POU>", text);
            Assert.Contains("P_Name=FB_JACK", text);
            Assert.Equal(pou.SourceLength, text.Length);
            Assert.Equal(project.SourceText.Substring(pou.SourceStart, pou.SourceLength), text);
        }

        [Fact]
        public void RejectsBadCrc()
        {
            var error = Assert.Throws<IspDecodeException>(
                () => IspProjectDecoder.Decode(BuildIsp(DemoSource, corruptCrc: true)));
            Assert.Equal(IspDecodeErrorCode.BadCrc, error.Code);
        }

        [Fact]
        public void RejectsUnsupportedMethod()
        {
            var error = Assert.Throws<IspDecodeException>(
                () => IspProjectDecoder.Decode(BuildIsp(DemoSource, method: 0)));
            Assert.Equal(IspDecodeErrorCode.UnsupportedMethod, error.Code);
        }

        [Fact]
        public void RejectsShortFile()
        {
            var error = Assert.Throws<IspDecodeException>(
                () => IspProjectDecoder.Decode(new byte[32]));
            Assert.Equal(IspDecodeErrorCode.NotIsp, error.Code);
        }

        [Fact]
        public void ToolReturnsInventoryAndOnePou()
        {
            var work = TestEnv.NewTempDir();
            WriteProject(work, "DemoLine.isp", BuildIsp(DemoSource));
            var state = new RuntimeState(TestEnv.CreateConfig(workRoot: work));

            var inventoryResult = DecodeIspTool.Handle(state,
                new JObject { ["path"] = "DemoLine.isp" });
            var inventory = (JObject)inventoryResult.StructuredContent;
            Assert.True((bool)inventory["ok"], inventory.ToString());
            Assert.Equal(2, ((JArray)inventory["pous"]).Count);
            Assert.Equal("ES2", (string)inventory["project"]["plcFamily"]);
            Assert.Null(inventory["source"]);
            Assert.NotNull(inventoryResult.Meta);
            Assert.Equal(inventoryResult.Content[0].Text.Length, (int)inventoryResult.Meta["chars"]);

            // The POU inventory is returned once (as "pous"); the text detail must
            // not repeat every POU line.
            Assert.DoesNotContain("P_type=", (string)inventory["detail"]);

            var one = (JObject)DecodeIspTool.Handle(state,
                new JObject { ["path"] = "DemoLine.isp", ["pou"] = "fb_jack" }).StructuredContent;
            Assert.True((bool)one["ok"], one.ToString());
            Assert.Equal("FB_JACK", (string)one["pou"]["name"]);
            Assert.Contains("P_Name=FB_JACK", (string)one["pou"]["source"]);
            Assert.False((bool)one["pou"]["truncated"]);
            Assert.Equal(0, (int)one["pou"]["offset"]);
            Assert.Equal(((string)one["pou"]["source"]).Length, (int)one["pou"]["returnedChars"]);
            Assert.Equal((int)one["pou"]["sourceLength"], (int)one["pou"]["returnedChars"]);

            var full = (JObject)DecodeIspTool.Handle(state,
                new JObject { ["path"] = "DemoLine.isp", ["includeText"] = true, ["limit"] = 50 })
                .StructuredContent;
            Assert.Contains("<PROJECT>", (string)full["source"]);
            Assert.Equal(50, ((string)full["source"]).Length);
            Assert.True((bool)full["truncated"]);
            Assert.Equal(50, (int)full["nextOffset"]);
            Assert.True((int)full["totalChars"] > 50);

            var paged = (JObject)DecodeIspTool.Handle(state,
                new JObject { ["path"] = "DemoLine.isp", ["pousLimit"] = 1 }).StructuredContent;
            Assert.Equal(2, (int)paged["pouTotal"]);
            Assert.Equal(1, (int)paged["pousReturned"]);
            Assert.True((bool)paged["pousTruncated"]);
            Assert.Equal(1, (int)paged["pousNextOffset"]);
            Assert.Single((JArray)paged["pous"]);

            var missing = DecodeIspTool.Handle(state,
                new JObject { ["path"] = "DemoLine.isp", ["pou"] = "NOPE" });
            Assert.True(missing.IsError);
            var missingPayload = (JObject)missing.StructuredContent;
            Assert.Contains("decode_isp", (string)missingPayload["next"]);
        }

        [Fact]
        public void AnalyzePouReturnsStructureWithoutRawSource()
        {
            var work = TestEnv.NewTempDir();
            var source = string.Join("\r\n", new[]
            {
                "<PROJECT>",
                "Prj_Name=AnalyzeDemo",
                "Prj_DT=ES2",
                "</PROJECT>",
                "<POU>",
                "P_Name=PRG_MAIN",
                "P_type=0",
                "P_Lang=1",
                "<LOCAL_VAR>",
                "<VAR>",
                "{",
                "RUN : BOOL := FALSE {VAR}",
                "}",
                "</VAR>",
                "</LOCAL_VAR>",
                "<NETWORK_START>",
                "<PROPERTIES_START>",
                "NET_ID=1",
                "<PROPERTIES_END>",
                "<ROOTLINK_START>",
                "[LD_NODE]", "TYPE=1", "DEV_NAME=X0", "[END_LD_NODE]",
                "[LD_NODE]", "TYPE=9", "SYMB=MOV", "DEV_NAME=", "API_NUM=28", "[END_LD_NODE]",
                "[LD_NODE]", "TYPE=12", "[END_LD_NODE]",
                "[LD_NODE]", "TYPE=7", "[END_LD_NODE]",
                "<ROOTLINK_END>",
                "<OUTLINK_START>",
                "[LD_NODE]", "TYPE=13", "DEV_NAME=D0", "[END_LD_NODE]",
                "<OUTLINK_END>",
                "<NETWORK_END>",
                "</POU>",
                string.Empty
            });
            WriteProject(work, "Analyze.isp", BuildIsp(source));
            var state = new RuntimeState(TestEnv.CreateConfig(workRoot: work));

            var result = AnalyzePouTool.Handle(state,
                new JObject { ["path"] = "Analyze.isp", ["pou"] = "prg_main" });
            var payload = (JObject)result.StructuredContent;
            Assert.True((bool)payload["ok"], payload.ToString());
            Assert.Equal("PRG_MAIN", (string)payload["pou"]["name"]);
            Assert.Equal(1, (int)payload["pou"]["networks"]);
            Assert.Null(payload["source"]);
            Assert.DoesNotContain("NETWORK_START", payload.ToString());
            var variables = (JArray)payload["variables"];
            Assert.True(variables.Count > 0, payload.ToString());
            Assert.Equal("RUN", (string)variables[0]["name"]);
            var instructions = (JArray)payload["instructions"];
            Assert.True(instructions.Count > 0, payload.ToString());
            Assert.Equal("MOV", (string)instructions[0]["symbol"]);
            Assert.Equal(28, (int)instructions[0]["api"]);
            var devices = ((JArray)payload["devices"]).Select(token => (string)token).ToList();
            Assert.Contains("X0", devices);
            Assert.Contains("D0", devices);

            var missing = AnalyzePouTool.Handle(state,
                new JObject { ["path"] = "Analyze.isp", ["pou"] = "NOPE" });
            Assert.True(missing.IsError);
            Assert.Equal("not-found", (string)((JObject)missing.StructuredContent)["code"]);
        }

        [Fact]
        public void ToolRejectsOutsidePathWhenReadsAreConfined()
        {
            var work = TestEnv.NewTempDir();
            var outside = TestEnv.NewTempDir();
            var path = WriteProject(outside, "Outside.isp", BuildIsp(DemoSource));
            var state = new RuntimeState(TestEnv.CreateConfig(workRoot: work));

            var result = DecodeIspTool.Handle(state, new JObject { ["path"] = path });
            Assert.True(result.IsError);
            Assert.Equal("path-outside-workspace",
                (string)((JObject)result.StructuredContent)["code"]);
        }
    }
}
