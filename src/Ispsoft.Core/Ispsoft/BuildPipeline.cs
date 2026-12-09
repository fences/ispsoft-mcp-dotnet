using System;
using System.IO;
using Ispsoft.Core.Model;
using Ispsoft.Core.Packaging;

namespace Ispsoft.Core.Ispsoft
{
    public sealed class BuildVerifyResult
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string SourceText { get; set; }
        public byte[] SourceBytes { get; set; }
        public byte[] PackageBytes { get; set; }
        public string DecodedText { get; set; }
        public uint Crc32 { get; set; }
        public uint? TemplateModelCode { get; set; }
        public uint? PackageModelCode { get; set; }
        public int ZipOffset { get; set; }
    }

    /// <summary>
    /// Encode -> pack -> decode -> byte-compare, verifying a build without
    /// invoking an external process.
    /// </summary>
    public static class BuildPipeline
    {
        public static BuildVerifyResult Verify(PouDefinition definition, byte[] templateBytes)
        {
            var encoded = LadderEncoder.Encode(definition);
            var package = PackageWriter.Write(encoded.Bytes, templateBytes);
            var decoded = PackageDecoder.Decode(package);
            var decodedBytes = Cp1252.Encode(decoded.Text);

            if (!BytesEqual(encoded.Bytes, decodedBytes))
            {
                throw new InvalidOperationException(
                    "Round-trip mismatch for '" + encoded.Name + "' (" +
                    encoded.Bytes.Length + " vs " + decodedBytes.Length + " bytes)");
            }
            if (!string.Equals(decoded.EntryName, PackageWriter.EntryName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Unexpected package entry '" + decoded.EntryName + "'; expected '" +
                    PackageWriter.EntryName + "'");
            }
            if (decoded.UncompressedSize != (uint)encoded.Bytes.Length)
            {
                throw new InvalidOperationException(
                    "Round-trip size mismatch (" + decoded.UncompressedSize + " vs " +
                    encoded.Bytes.Length + ")");
            }

            var templateModel = HeaderReader.ReadModelCode(templateBytes);
            if (templateModel.HasValue && decoded.PlcModel != templateModel)
            {
                throw new InvalidOperationException(
                    "PLC model code changed in the package (" +
                    (decoded.PlcModel.HasValue ? decoded.PlcModel.Value.ToString() : "null") +
                    " vs template " + templateModel.Value + ")");
            }

            return new BuildVerifyResult
            {
                Name = encoded.Name,
                Kind = encoded.Kind,
                SourceText = encoded.Text,
                SourceBytes = encoded.Bytes,
                PackageBytes = package,
                DecodedText = decoded.Text,
                Crc32 = decoded.Crc32,
                TemplateModelCode = templateModel,
                PackageModelCode = decoded.PlcModel,
                ZipOffset = decoded.ZipOffset
            };
        }

        public static BuildVerifyResult Verify(PouDefinition definition, string templatePath)
        {
            return Verify(definition, File.ReadAllBytes(templatePath));
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            for (var index = 0; index < left.Length; index++)
            {
                if (left[index] != right[index])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
