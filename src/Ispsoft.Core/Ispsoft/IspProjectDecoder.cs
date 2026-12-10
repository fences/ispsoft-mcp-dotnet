using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Ispsoft.Core.Packaging;

namespace Ispsoft.Core.Ispsoft
{
    /// <summary>Stable codes for .isp project decode failures.</summary>
    public static class IspDecodeErrorCode
    {
        public const string NotIsp = "not-isp";
        public const string Truncated = "truncated";
        public const string UnsupportedMethod = "unsupported-method";
        public const string InflateFailed = "inflate-failed";
        public const string BadCrc = "bad-crc";
        public const string SizeMismatch = "size-mismatch";
        public const string UnsupportedCodePage = "unsupported-codepage";
        public const string Locked = "isp-locked";
        public const string TooLarge = "isp-too-large";
    }

    public sealed class IspDecodeException : Exception
    {
        public IspDecodeException(string code, string message, string detail = null)
            : base(message)
        {
            Code = code;
            Detail = detail;
        }

        public string Code { get; }
        public string Detail { get; }
    }

    /// <summary>One POU parsed out of the decoded project source.</summary>
    public sealed class IspPouInfo
    {
        /// <summary>P_Name.</summary>
        public string Name { get; set; }

        /// <summary>P_type: 0 = Program, 1 = Function Block.</summary>
        public int TypeCode { get; set; }

        /// <summary>program | fb | unknown.</summary>
        public string Type { get; set; }

        /// <summary>P_Lang if present.</summary>
        public int? Language { get; set; }

        /// <summary>Number of NETWORK_START blocks.</summary>
        public int NetworkCount { get; set; }

        /// <summary>
        /// Start index of the full &lt;POU&gt;...&lt;/POU&gt; block inside
        /// <see cref="IspProject.SourceText"/>. Stored instead of a string copy so a
        /// large project is not duplicated once per POU.
        /// </summary>
        public int SourceStart { get; set; }

        /// <summary>Length of the POU block inside <see cref="IspProject.SourceText"/>.</summary>
        public int SourceLength { get; set; }
    }

    /// <summary>
    /// Decoded Delta ISPSoft .isp/.bak project container.
    /// The container is an unprotected project: a 164-byte vendor header, a
    /// position table and a raw DEFLATE stream. Two layouts are supported:
    /// the ISPSoft 3.25 program-data offset/size table and the earlier
    /// fixed 0xA4/0xAA layout.
    /// </summary>
    public sealed class IspProject
    {
        /// <summary>
        /// Decoded source text. The raw inflated bytes are intentionally not kept:
        /// retaining both copies doubles memory for a large project. Use
        /// <see cref="Encoding"/>-decoded text and POU ranges instead.
        /// </summary>
        public string SourceText { get; set; }
        public int CodePage { get; set; }
        public uint PlcType { get; set; }
        public string PlcFamily { get; set; }
        public string IspSoftVersion { get; set; }
        public int UncompressedSize { get; set; }
        public int ProgramDataOffset { get; set; }
        public int ProgramDataSize { get; set; }
        public string Layout { get; set; }
        public Dictionary<string, string> Properties { get; set; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<IspPouInfo> Pous { get; set; } = new List<IspPouInfo>();

        /// <summary>Returns the POU block text from the single decoded source string.</summary>
        public string PouSource(IspPouInfo pou)
        {
            if (pou == null || SourceText == null || pou.SourceLength <= 0 || pou.SourceStart < 0)
            {
                return string.Empty;
            }
            if ((long)pou.SourceStart + pou.SourceLength > SourceText.Length)
            {
                return string.Empty;
            }
            return SourceText.Substring(pou.SourceStart, pou.SourceLength);
        }
    }

    public static class IspProjectDecoder
    {
        public const int HeaderSize = 0xA4;
        public const int MinimumLength = HeaderSize;

        /// <summary>
        /// Default ceiling for the inflated program-data stream. The compressed
        /// file size is capped separately by the tool; this bounds a DEFLATE
        /// expansion so a corrupt or hostile .isp cannot exhaust memory.
        /// </summary>
        public const int DefaultMaxUncompressedBytes = 64 * 1024 * 1024;

        private const int ProgramDataSizeOffset = 0x94;
        private const int ProgramDataOffsetOffset = 0x98;
        private const int UncompressedSizeOffset = 0x7C;
        private const int PlcTypeOffset = 0x10;
        private const int FooterOffset = 0x58;
        private const int FooterSizeOffset = 0x5C;

        private static readonly Regex PouBlock =
            new Regex(@"<POU>([\s\S]*?)</POU>", RegexOptions.CultureInvariant);

        private static readonly Regex PropertyLine =
            new Regex(@"^([A-Za-z_][A-Za-z0-9_]*)=(.*)$",
                RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex ActiveCodePage =
            new Regex(@"^Active_CodePage=(\d+)\r?$",
                RegexOptions.Multiline | RegexOptions.CultureInvariant);

        public static IspProject DecodeFile(string path, int maxUncompressedBytes = 0)
        {
            return Decode(File.ReadAllBytes(path), maxUncompressedBytes);
        }

        public static IspProject Decode(byte[] bytes, int maxUncompressedBytes = 0)
        {
            if (bytes == null || bytes.Length < MinimumLength)
            {
                throw new IspDecodeException(IspDecodeErrorCode.NotIsp,
                    "The file is too short to be an ISPSoft .isp container.");
            }

            var maxBytes = maxUncompressedBytes > 0
                ? maxUncompressedBytes
                : DefaultMaxUncompressedBytes;

            var plcType = ByteView.U32(bytes, PlcTypeOffset);
            var declaredSize = ByteView.U32(bytes, UncompressedSizeOffset);
            if (declaredSize != 0 && (long)declaredSize > maxBytes)
            {
                throw TooLarge(declaredSize, maxBytes);
            }
            var layout = LocateLayout(bytes);

            byte[] source;
            try
            {
                source = InflateRaw(bytes, layout.DataOffset, layout.DataSize, maxBytes);
            }
            catch (IspDecodeException)
            {
                throw;
            }
            catch (Exception error)
            {
                throw new IspDecodeException(IspDecodeErrorCode.InflateFailed,
                    "The .isp DEFLATE stream could not be decoded.", error.Message);
            }

            var crc = ByteView.U32(bytes, layout.StreamOffset + 2);
            var actualCrc = Crc32.Of(source);
            if (crc != actualCrc)
            {
                throw new IspDecodeException(IspDecodeErrorCode.BadCrc,
                    "The .isp source CRC-32 does not match the header.",
                    "expected=0x" + crc.ToString("X8") + " actual=0x" + actualCrc.ToString("X8"));
            }
            if (declaredSize != 0 && declaredSize != (uint)source.Length)
            {
                throw new IspDecodeException(IspDecodeErrorCode.SizeMismatch,
                    "The .isp uncompressed size does not match the header.",
                    "expected=" + declaredSize + " actual=" + source.Length);
            }

            var codePage = DetectCodePage(source);
            var encoding = GetEncoding(codePage);
            var text = encoding.GetString(source);

            var project = new IspProject
            {
                SourceText = text,
                CodePage = codePage,
                PlcType = plcType,
                UncompressedSize = source.Length,
                ProgramDataOffset = layout.StreamOffset,
                ProgramDataSize = layout.StreamSize,
                Layout = layout.Name
            };
            FillProperties(project, text);
            ParsePous(project, text);
            return project;
        }

        private sealed class Layout
        {
            public string Name { get; set; }
            public int StreamOffset { get; set; }
            public int StreamSize { get; set; }
            public int DataOffset { get; set; }
            public int DataSize { get; set; }
        }

        private static Layout LocateLayout(byte[] bytes)
        {
            var errors = new List<IspDecodeException>();

            // ISPSoft 3.25: explicit program-data offset/size at 0x98/0x94.
            var rawOffset = ByteView.U32(bytes, ProgramDataOffsetOffset);
            var rawSize = ByteView.U32(bytes, ProgramDataSizeOffset);
            if (rawOffset >= HeaderSize && rawSize >= 6 &&
                (long)rawOffset + rawSize <= bytes.Length)
            {
                var offset = checked((int)rawOffset);
                var size = checked((int)rawSize);
                if (ByteView.U16(bytes, offset) == 8)
                {
                    return new Layout
                    {
                        Name = "program-data-table",
                        StreamOffset = offset,
                        StreamSize = size,
                        DataOffset = offset + 6,
                        DataSize = size - 6
                    };
                }
                errors.Add(new IspDecodeException(IspDecodeErrorCode.UnsupportedMethod,
                    "The .isp program-data stream is not DEFLATE (method " +
                    ByteView.U16(bytes, offset) + ")."));
            }

            // Earlier layout: method at 0xA4, CRC at 0xA6, stream at 0xAA to EOF.
            if (bytes.Length >= HeaderSize + 6 && ByteView.U16(bytes, HeaderSize) == 8)
            {
                var size = bytes.Length - HeaderSize;
                return new Layout
                {
                    Name = "fixed-0xA4",
                    StreamOffset = HeaderSize,
                    StreamSize = size,
                    DataOffset = HeaderSize + 6,
                    DataSize = size - 6
                };
            }

            if (errors.Count > 0)
            {
                throw errors[0];
            }
            throw new IspDecodeException(IspDecodeErrorCode.NotIsp,
                "No supported .isp program-data table or DEFLATE stream was found.");
        }

        private static byte[] InflateRaw(byte[] bytes, int offset, int length, int maxBytes)
        {
            if (offset < 0 || length < 0 || (long)offset + length > bytes.Length)
            {
                throw new IspDecodeException(IspDecodeErrorCode.Truncated,
                    "The .isp compressed stream extends past the end of the file.");
            }

            using (var input = new MemoryStream(bytes, offset, length, false))
            using (var inflater = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = inflater.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        throw TooLarge(total, maxBytes);
                    }
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }

        private static IspDecodeException TooLarge(long observed, int maxBytes)
        {
            return new IspDecodeException(IspDecodeErrorCode.TooLarge,
                "The .isp program data expands past the configured limit of " +
                maxBytes + " bytes; raise ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES only on a 64-bit host.",
                "observed>=" + observed + " limit=" + maxBytes);
        }

        private static int DetectCodePage(byte[] source)
        {
            var probeLength = Math.Min(source.Length, 4096);
            var probe = Encoding.ASCII.GetString(source, 0, probeLength);
            var match = ActiveCodePage.Match(probe);
            if (match.Success)
            {
                if (int.TryParse(match.Groups[1].Value, out var codePage))
                {
                    return codePage;
                }
            }
            return 1252;
        }

        private static Encoding GetEncoding(int codePage)
        {
            try
            {
                // net48 ships the full code-page set. A .NET Core host must
                // register System.Text.Encoding.CodePages before calling this.
                return Encoding.GetEncoding(codePage);
            }
            catch (Exception error)
            {
                throw new IspDecodeException(IspDecodeErrorCode.UnsupportedCodePage,
                    "Code page " + codePage + " is not available on this machine.",
                    error.Message);
            }
        }

        private static void FillProperties(IspProject project, string text)
        {
            var firstPou = text.IndexOf("<POU>", StringComparison.Ordinal);
            // Project properties live in the header. Bound the probe so a project
            // without a <POU> block never copies the whole source just to scan it.
            const int headerProbeLimit = 65536;
            var headerLength = firstPou >= 0
                ? firstPou
                : Math.Min(text.Length, headerProbeLimit);
            var header = text.Substring(0, headerLength);
            foreach (Match match in PropertyLine.Matches(header))
            {
                var key = match.Groups[1].Value;
                if (!project.Properties.ContainsKey(key))
                {
                    project.Properties[key] = match.Groups[2].Value.Trim();
                }
            }

            project.Properties.TryGetValue("Prj_DT", out var family);
            project.PlcFamily = string.IsNullOrEmpty(family) ? PlcFamilyName(project.PlcType) : family;

            if (project.Properties.TryGetValue("Prj_ISPVer", out var version))
            {
                var comma = version.IndexOf(',');
                project.IspSoftVersion = (comma > 0 ? version.Substring(0, comma) : version).Trim();
            }
        }

        private static void ParsePous(IspProject project, string text)
        {
            foreach (Match match in PouBlock.Matches(text))
            {
                var body = match.Groups[1].Value;
                var name = LineValue(body, "P_Name");
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }
                var typeCode = ParseInt(LineValue(body, "P_type")) ?? 0;
                project.Pous.Add(new IspPouInfo
                {
                    Name = name,
                    TypeCode = typeCode,
                    Type = typeCode == 1 ? "fb" : typeCode == 0 ? "program" : "unknown",
                    Language = ParseInt(LineValue(body, "P_Lang")),
                    NetworkCount = Regex.Matches(body, "<NETWORK_START>").Count,
                    SourceStart = match.Index,
                    SourceLength = match.Length
                });
            }
        }

        private static string LineValue(string body, string key)
        {
            var match = Regex.Match(body, @"(?m)^" + Regex.Escape(key) + @"=(.*)$",
                RegexOptions.CultureInvariant);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        private static int? ParseInt(string value)
        {
            return int.TryParse(value, out var number) ? number : (int?)null;
        }

        private static string PlcFamilyName(uint plcType)
        {
            switch (plcType)
            {
                case 0x08: return "ES2";
                case 0x09: return "EX2";
                case 0x0C: return "SA";
                case 0x0E: return "SX";
                case 0x0F: return "SS2";
                case 0x10: return "SX2";
                case 0x11: return "SA2";
                case 0x13: return "SE";
                case 0x16: return "SC";
                case 0x17: return "SV";
                default: return null;
            }
        }
    }
}
