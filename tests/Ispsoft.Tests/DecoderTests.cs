using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Packaging;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// Every calibration package decodes byte-for-byte to its paired .src.txt,
    /// the header model code is reported, and negative cases map to stable
    /// decoder codes.
    /// </summary>
    public sealed class DecoderTests
    {
        private static string CalibrationDir()
        {
            return Path.Combine(TestEnv.ToolkitRoot(), "calibration");
        }

        public static IEnumerable<object[]> Packages()
        {
            return Directory.GetFiles(CalibrationDir(), "*", SearchOption.TopDirectoryOnly)
                .Where(path => new[] { ".FBU", ".MPU", ".FCU", ".CLU" }
                    .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new object[] { path })
                .ToList();
        }

        [Theory]
        [MemberData(nameof(Packages))]
        public void CalibrationPackageDecodesToPairedSource(string packagePath)
        {
            var decoded = PackageDecoder.Decode(File.ReadAllBytes(packagePath));

            Assert.Equal("Unzipped.src", decoded.EntryName);
            Assert.Equal(152, decoded.ZipOffset);
            Assert.True(decoded.Encrypted);
            Assert.True(decoded.CompressedSize > 0);
            Assert.True(decoded.UncompressedSize > 0);
            Assert.True(decoded.PlcModel.HasValue);
            Assert.True(decoded.PlcModel.Value > 0);
            Assert.False(string.IsNullOrEmpty(decoded.Text));

            var srcPath = Path.ChangeExtension(packagePath, ".src.txt");
            if (!File.Exists(srcPath))
            {
                return;
            }

            var expected = File.ReadAllBytes(srcPath);
            Assert.Equal(expected, Cp1252.Encode(decoded.Text));
            Assert.Equal((uint)expected.Length, decoded.UncompressedSize);
        }

        [Fact]
        public void HeaderModelCodesMatchReferenceSamples()
        {
            Assert.Equal(8u, HeaderReader.ReadModelCode(Path.Combine(CalibrationDir(), "CAL_API_ARRAY_A.FBU")));
            Assert.Equal(9u, HeaderReader.ReadModelCode(Path.Combine(CalibrationDir(), "CAL_PRG_IO.MPU")));
            Assert.Equal(15u, HeaderReader.ReadModelCode(Path.Combine(CalibrationDir(), "CAL_PRG_MULTI.MPU")));
            Assert.Null(HeaderReader.ReadModelCode(new byte[0x10]));
        }

        [Fact]
        public void Cp1252MatchesReferenceMapping()
        {
            Assert.Equal("abc", Cp1252.Decode(new byte[] { 0x61, 0x62, 0x63 }));
            Assert.Equal('\u20AC', Cp1252.Decode(new byte[] { 0x80 })[0]);
            Assert.Equal(new byte[] { 0x80 }, Cp1252.Encode("\u20AC"));

            var error = Assert.Throws<InvalidOperationException>(() => Cp1252.Encode("\u4E2D"));
            Assert.Contains("not representable in CP1252", error.Message);
            Assert.Contains("U+4E2D", error.Message);
        }

        [Fact]
        public void NoZipAndTruncatedErrors()
        {
            AssertDecodeError(new byte[0], PackageDecodeErrorCode.NoZip);

            var truncatedHeader = new byte[10];
            truncatedHeader[0] = 0x50;
            truncatedHeader[1] = 0x4B;
            truncatedHeader[2] = 0x03;
            truncatedHeader[3] = 0x04;
            AssertDecodeError(truncatedHeader, PackageDecodeErrorCode.Truncated);
        }

        [Fact]
        public void UnsupportedMethodError()
        {
            var bytes = MutateSample("CAL_API_ARRAY_A.FBU",
                (data, zipOffset) => WriteU16(data, zipOffset + 8, 99));
            AssertDecodeError(bytes, PackageDecodeErrorCode.UnsupportedMethod);
        }

        [Fact]
        public void SizeMismatchIsCrcMismatch()
        {
            var bytes = MutateSample("CAL_API_ARRAY_A.FBU",
                (data, zipOffset) => WriteU32(data, zipOffset + 22, ByteView.U32(data, zipOffset + 22) + 1));

            var error = Assert.Throws<PackageDecodeException>(() => PackageDecoder.Decode(bytes));
            Assert.Equal(PackageDecodeErrorCode.CrcMismatch, error.Code);
            Assert.Contains("Uncompressed size mismatch", error.Message);
        }

        [Fact]
        public void InflateFailureError()
        {
            var payload = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF };
            var bytes = BuildLocalZip(0, 8, 0, (uint)payload.Length, 10, payload);
            AssertDecodeError(bytes, PackageDecodeErrorCode.InflateFailed);
        }

        [Fact]
        public void BadPasswordError()
        {
            var sawBadPassword = false;
            for (var last = 0; last < 8 && !sawBadPassword; last++)
            {
                var payload = new byte[12];
                payload[11] = (byte)last;
                var bytes = BuildLocalZip(1, 0, 0, 12, 0, payload);
                try
                {
                    PackageDecoder.Decode(bytes);
                }
                catch (PackageDecodeException error)
                {
                    if (error.Code == PackageDecodeErrorCode.BadPassword)
                    {
                        sawBadPassword = true;
                    }
                }
            }
            Assert.True(sawBadPassword, "Expected at least one bad-password verdict.");
        }

        [Fact]
        public void DecodePackageToolReturnsSummaryAndText()
        {
            var state = new RuntimeState(TestEnv.CreateConfig());
            var path = Path.Combine(CalibrationDir(), "CAL_API_ARRAY_A.FBU");

            var withoutText = DecodePackageTool.Handle(
                state,
                new JObject { ["path"] = path, ["includeText"] = false });
            var payload = (JObject)withoutText.StructuredContent;
            Assert.True((bool)payload["ok"]);
            Assert.Equal("Decoded CAL_API_ARRAY_A.FBU (6371 bytes)", (string)payload["summary"]);
            Assert.Contains("PLC model code (header 0x10): 8", (string)payload["detail"]);
            Assert.Contains("POU summary:", (string)payload["detail"]);
            Assert.Contains("POU: CAL_API_ARRAY_A", (string)payload["detail"]);
            Assert.DoesNotContain("--- decoded text ---", (string)payload["detail"]);

            var withText = DecodePackageTool.Handle(
                state,
                new JObject { ["path"] = path, ["includeText"] = true });
            var textPayload = (JObject)withText.StructuredContent;
            Assert.Contains("--- decoded text ---", (string)textPayload["detail"]);
            Assert.Contains("GroupPOUFolder", (string)textPayload["detail"]);
            Assert.Contains("P_Name=CAL_API_ARRAY_A", (string)textPayload["detail"]);
        }

        [Fact]
        public void DecodePackageToolRejectsOutsidePathAndReportsCode()
        {
            var state = new RuntimeState(TestEnv.CreateConfig());

            var outside = Path.Combine(Path.GetTempPath(), "ispsoft-outside-" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllText(outside, "not a package");
            try
            {
                var rejected = DecodePackageTool.Handle(state, new JObject { ["path"] = outside });
                var payload = (JObject)rejected.StructuredContent;
                Assert.True(rejected.IsError);
                Assert.False((bool)payload["ok"]);
                Assert.Equal("The path is outside the allowed workspace", (string)payload["summary"]);
            }
            finally
            {
                File.Delete(outside);
            }

            var badDirectory = TestEnv.NewTempDir();
            var bad = Path.Combine(badDirectory, "bad.FBU");
            File.WriteAllText(bad, "not a package");
            var badState = new RuntimeState(TestEnv.CreateConfig(workRoot: badDirectory));
            var badResult = DecodePackageTool.Handle(badState, new JObject { ["path"] = bad });
            Assert.True(badResult.IsError);
            Assert.Equal(PackageDecodeErrorCode.NoZip, (string)((JObject)badResult.StructuredContent)["code"]);
        }

        private static void AssertDecodeError(byte[] bytes, string expectedCode)
        {
            var error = Assert.Throws<PackageDecodeException>(() => PackageDecoder.Decode(bytes));
            Assert.Equal(expectedCode, error.Code);
        }

        private static byte[] MutateSample(string name, Action<byte[], int> mutate)
        {
            var bytes = File.ReadAllBytes(Path.Combine(CalibrationDir(), name));
            mutate(bytes, FindZipOffset(bytes));
            return bytes;
        }

        private static int FindZipOffset(byte[] bytes)
        {
            for (var index = 0; index <= Math.Min(bytes.Length - 4, 4096); index++)
            {
                if (bytes[index] == 0x50 && bytes[index + 1] == 0x4B &&
                    bytes[index + 2] == 0x03 && bytes[index + 3] == 0x04)
                {
                    return index;
                }
            }
            throw new InvalidOperationException("No ZIP header in sample.");
        }

        private static byte[] BuildLocalZip(
            ushort flags,
            ushort method,
            uint crc32,
            uint compressedSize,
            uint uncompressedSize,
            byte[] payload)
        {
            var bytes = new byte[30 + payload.Length];
            WriteU32(bytes, 0, 0x04034B50u);
            WriteU16(bytes, 4, 20);
            WriteU16(bytes, 6, flags);
            WriteU16(bytes, 8, method);
            WriteU16(bytes, 10, 0);
            WriteU16(bytes, 12, 0);
            WriteU32(bytes, 14, crc32);
            WriteU32(bytes, 18, compressedSize);
            WriteU32(bytes, 22, uncompressedSize);
            WriteU16(bytes, 26, 0);
            WriteU16(bytes, 28, 0);
            Array.Copy(payload, 0, bytes, 30, payload.Length);
            return bytes;
        }

        private static void WriteU16(byte[] bytes, int offset, ushort value)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        private static void WriteU32(byte[] bytes, int offset, uint value)
        {
            for (var index = 0; index < 4; index++)
            {
                bytes[offset + index] = (byte)((value >> (8 * index)) & 0xFF);
            }
        }
    }
}
