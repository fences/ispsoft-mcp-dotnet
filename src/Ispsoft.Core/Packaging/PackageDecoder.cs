using System;
using System.IO;
using System.IO.Compression;

namespace Ispsoft.Core.Packaging
{
    public static class PackageDecodeErrorCode
    {
        public const string NoZip = "no-zip";
        public const string UnsupportedMethod = "unsupported-method";
        public const string BadPassword = "bad-password";
        public const string CrcMismatch = "crc-mismatch";
        public const string InflateFailed = "inflate-failed";
        public const string Truncated = "truncated";
    }

    public sealed class PackageDecodeException : Exception
    {
        public PackageDecodeException(string code, string message, string detail = null)
            : base(message)
        {
            Code = code;
            Detail = detail;
        }

        public string Code { get; }

        public string Detail { get; }
    }

    public sealed class DecodedPackage
    {
        public string Text { get; set; }
        public string EntryName { get; set; }
        public uint Crc32 { get; set; }
        public uint CompressedSize { get; set; }
        public uint UncompressedSize { get; set; }
        public bool Encrypted { get; set; }

        /// <summary>Vendor header field 0x10 = PLC model/family code, when present.</summary>
        public uint? PlcModel { get; set; }

        /// <summary>Offset of the ZIP local file header inside the package.</summary>
        public int ZipOffset { get; set; }
    }

    /// <summary>
    /// Decoder for ISPSoft packages (.FBU/.MPU/.FCU/.CLU): 152-byte vendor
    /// header followed by a ZipCrypto-protected ZIP with one raw-deflate entry.
    /// </summary>
    public static class PackageDecoder
    {
        public const string Password = "eL$@.i$-$TuP!D~";
        private const int VendorHeaderBytes = 152;
        private const uint ZipLocalHeader = 0x04034B50u;

        public static DecodedPackage DecodeFile(string path)
        {
            return Decode(File.ReadAllBytes(path));
        }

        public static DecodedPackage Decode(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            var zipOffset = FindLocalHeader(bytes);
            if (zipOffset < 0)
            {
                throw new PackageDecodeException(PackageDecodeErrorCode.NoZip, "No ZIP local file header found");
            }
            if (bytes.Length < zipOffset + 30)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.Truncated,
                    "Truncated ZIP local file header");
            }

            var signature = ByteView.U32(bytes, zipOffset);
            if (signature != ZipLocalHeader)
            {
                throw new PackageDecodeException(PackageDecodeErrorCode.NoZip, "No ZIP local file header found");
            }

            var flags = ByteView.U16(bytes, zipOffset + 6);
            var method = ByteView.U16(bytes, zipOffset + 8);
            var dosTime = ByteView.U16(bytes, zipOffset + 10);
            var crc32 = ByteView.U32(bytes, zipOffset + 14);
            var compressedSize = ByteView.U32(bytes, zipOffset + 18);
            var uncompressedSize = ByteView.U32(bytes, zipOffset + 22);
            var nameLength = ByteView.U16(bytes, zipOffset + 26);
            var extraLength = ByteView.U16(bytes, zipOffset + 28);

            if (method != 8 && method != 0)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.UnsupportedMethod,
                    "Unsupported compression method " + method);
            }

            var nameStart = (long)zipOffset + 30;
            var dataStart = nameStart + nameLength + extraLength;
            var dataEnd = dataStart + compressedSize;
            if (dataEnd > bytes.Length)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.Truncated,
                    "ZIP payload extends past the end of the file");
            }

            var entryName = DecodeAscii(bytes, (int)nameStart, nameLength);
            var raw = Slice(bytes, (int)dataStart, (int)compressedSize);
            var encrypted = (flags & 0x0001) != 0;

            var payload = encrypted ? ZipCrypto.Decrypt(raw, Password, crc32, dosTime) : raw;

            byte[] plain;
            if (method == 8)
            {
                try
                {
                    plain = InflateRaw(payload);
                }
                catch (Exception error)
                {
                    throw new PackageDecodeException(
                        PackageDecodeErrorCode.InflateFailed,
                        "Could not inflate the ZIP payload",
                        error.Message);
                }
            }
            else
            {
                plain = payload;
            }

            if ((uint)plain.Length != uncompressedSize)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.CrcMismatch,
                    "Uncompressed size mismatch (expected " + uncompressedSize + ", got " + plain.Length + ")");
            }
            var actualCrc = Crc32.Of(plain);
            if (actualCrc != crc32)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.CrcMismatch,
                    "CRC-32 mismatch (expected " + crc32.ToString("x") + ", got " + actualCrc.ToString("x") + ")");
            }

            return new DecodedPackage
            {
                Text = Cp1252.Decode(plain),
                EntryName = entryName,
                Crc32 = crc32,
                CompressedSize = compressedSize,
                UncompressedSize = uncompressedSize,
                Encrypted = encrypted,
                PlcModel = HeaderReader.ReadModelCode(bytes),
                ZipOffset = zipOffset
            };
        }

        private static int FindLocalHeader(byte[] bytes)
        {
            if (bytes.Length >= VendorHeaderBytes &&
                ByteView.U32(bytes, VendorHeaderBytes) == ZipLocalHeader)
            {
                return VendorHeaderBytes;
            }

            var limit = Math.Min(bytes.Length - 4, 4096);
            for (var index = 0; index <= limit; index++)
            {
                if (bytes[index] == 0x50 && bytes[index + 1] == 0x4B &&
                    bytes[index + 2] == 0x03 && bytes[index + 3] == 0x04)
                {
                    return index;
                }
            }
            return -1;
        }

        private static string DecodeAscii(byte[] bytes, int start, int length)
        {
            var chars = new char[length];
            for (var index = 0; index < length; index++)
            {
                chars[index] = (char)bytes[start + index];
            }
            return new string(chars);
        }

        private static byte[] Slice(byte[] bytes, int start, int length)
        {
            var output = new byte[length];
            if (length > 0)
            {
                Array.Copy(bytes, start, output, 0, length);
            }
            return output;
        }

        private static byte[] InflateRaw(byte[] payload)
        {
            using (var input = new MemoryStream(payload, false))
            using (var inflater = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                inflater.CopyTo(output);
                return output.ToArray();
            }
        }
    }
}
