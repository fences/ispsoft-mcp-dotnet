using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Ispsoft.Core.Packaging
{
    public sealed class PackageWriteResult
    {
        public byte[] PackageBytes { get; set; }
        public uint Crc32 { get; set; }
        public int SourceSize { get; set; }
        public int DeflatedSize { get; set; }
        public int ZipSize { get; set; }
        public int HeaderSize { get; set; }
    }

    /// <summary>
    /// Writes an ISPSoft package: copy the template's vendor header, patch 0x94
    /// with the ZIP size, and write one ZipCrypto-encrypted raw-deflate
    /// "Unzipped.src" entry with flags 0x0003.
    /// </summary>
    public static class PackageWriter
    {
        public const string EntryName = "Unzipped.src";
        private const int VendorHeaderBytes = 152;
        private const uint ZipLocalHeader = 0x04034B50u;
        private const uint ZipDataDescriptor = 0x08074B50u;
        private const uint ZipCentralHeader = 0x02014B50u;
        private const uint ZipEndOfCentralDirectory = 0x06054B50u;
        private const ushort Flags = 0x0003;
        private const ushort MethodDeflate = 8;
        private const int HeaderZipSizeOffset = 0x94;

        public static byte[] Write(byte[] sourceBytes, byte[] templateBytes)
        {
            return WriteDetailed(sourceBytes, templateBytes).PackageBytes;
        }

        public static PackageWriteResult WriteDetailed(byte[] sourceBytes, byte[] templateBytes)
        {
            if (sourceBytes == null)
            {
                throw new ArgumentNullException(nameof(sourceBytes));
            }
            if (templateBytes == null)
            {
                throw new ArgumentNullException(nameof(templateBytes));
            }

            var templateZip = FindZipOffset(templateBytes);
            if (templateZip < 0)
            {
                throw new InvalidOperationException("Template has no ZIP payload");
            }
            var header = Slice(templateBytes, 0, templateZip);
            var modTime = ByteView.U16(templateBytes, templateZip + 10);
            var modDate = ByteView.U16(templateBytes, templateZip + 12);
            var entryName = Encoding.ASCII.GetBytes(EntryName);
            var crc = Crc32.Of(sourceBytes);
            var deflated = RawDeflate(sourceBytes);

            var plain = new byte[12 + deflated.Length];
            using (var rng = RandomNumberGenerator.Create())
            {
                var salt = new byte[11];
                rng.GetBytes(salt);
                Array.Copy(salt, 0, plain, 0, salt.Length);
            }
            plain[11] = (byte)((crc >> 24) & 0xFF);
            Array.Copy(deflated, 0, plain, 12, deflated.Length);

            var encrypted = new ZipCrypto(PackageDecoder.Password).Encrypt(plain);

            byte[] zipBytes;
            uint centralOffset;
            using (var zip = new MemoryStream())
            {
                using (var writer = new BinaryWriter(zip, Encoding.ASCII, true))
                {
                    WriteU32(writer, ZipLocalHeader);
                    WriteU16(writer, 20);
                    WriteU16(writer, Flags);
                    WriteU16(writer, MethodDeflate);
                    WriteU16(writer, modTime);
                    WriteU16(writer, modDate);
                    WriteU32(writer, crc);
                    WriteU32(writer, (uint)encrypted.Length);
                    WriteU32(writer, (uint)sourceBytes.Length);
                    WriteU16(writer, (ushort)entryName.Length);
                    WriteU16(writer, 0);
                    writer.Write(entryName);
                    writer.Write(encrypted);

                    WriteU32(writer, ZipDataDescriptor);
                    WriteU32(writer, crc);
                    WriteU32(writer, (uint)encrypted.Length);
                    WriteU32(writer, (uint)sourceBytes.Length);

                    centralOffset = (uint)zip.Position;

                    WriteU32(writer, ZipCentralHeader);
                    WriteU16(writer, 20);
                    WriteU16(writer, 20);
                    WriteU16(writer, Flags);
                    WriteU16(writer, MethodDeflate);
                    WriteU16(writer, modTime);
                    WriteU16(writer, modDate);
                    WriteU32(writer, crc);
                    WriteU32(writer, (uint)encrypted.Length);
                    WriteU32(writer, (uint)sourceBytes.Length);
                    WriteU16(writer, (ushort)entryName.Length);
                    WriteU16(writer, 0);
                    WriteU16(writer, 0);
                    WriteU16(writer, 0);
                    WriteU16(writer, 1);
                    WriteU32(writer, 0x20);
                    WriteU32(writer, 0);
                    writer.Write(entryName);

                    var centralEnd = (uint)zip.Position;
                    WriteU32(writer, ZipEndOfCentralDirectory);
                    WriteU16(writer, 0);
                    WriteU16(writer, 0);
                    WriteU16(writer, 1);
                    WriteU16(writer, 1);
                    WriteU32(writer, centralEnd - centralOffset);
                    WriteU32(writer, centralOffset);
                    WriteU16(writer, 0);
                    writer.Flush();
                }
                zipBytes = zip.ToArray();
            }

            if (header.Length < HeaderZipSizeOffset + 4)
            {
                throw new InvalidOperationException("Template header is too short to patch the ZIP size");
            }
            var zipSizeBytes = BitConverter.GetBytes((uint)zipBytes.Length);
            Array.Copy(zipSizeBytes, 0, header, HeaderZipSizeOffset, 4);

            var package = new byte[header.Length + zipBytes.Length];
            Array.Copy(header, 0, package, 0, header.Length);
            Array.Copy(zipBytes, 0, package, header.Length, zipBytes.Length);

            return new PackageWriteResult
            {
                PackageBytes = package,
                Crc32 = crc,
                SourceSize = sourceBytes.Length,
                DeflatedSize = deflated.Length,
                ZipSize = zipBytes.Length,
                HeaderSize = header.Length
            };
        }

        private static int FindZipOffset(byte[] bytes)
        {
            if (bytes.Length >= VendorHeaderBytes && ByteView.U32(bytes, VendorHeaderBytes) == ZipLocalHeader)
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

        private static byte[] RawDeflate(byte[] data)
        {
            using (var output = new MemoryStream())
            {
                using (var deflater = new DeflateStream(output, CompressionLevel.Optimal, true))
                {
                    deflater.Write(data, 0, data.Length);
                }
                return output.ToArray();
            }
        }

        private static void WriteU16(BinaryWriter writer, ushort value)
        {
            writer.Write(value);
        }

        private static void WriteU16(BinaryWriter writer, int value)
        {
            writer.Write((ushort)value);
        }

        private static void WriteU32(BinaryWriter writer, uint value)
        {
            writer.Write(value);
        }

        private static void WriteU32(BinaryWriter writer, int value)
        {
            writer.Write((uint)value);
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
    }
}
