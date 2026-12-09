using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Ispsoft.Core.Util
{
    /// <summary>SHA-256 helpers matching the reference sha256/sha256File.</summary>
    public static class Hashing
    {
        public static string Sha256Hex(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes));
            }
        }

        public static string Sha256File(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(stream));
            }
        }

        public static string Sha256Hex(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes ?? Array.Empty<byte>()));
            }
        }

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            foreach (var value in bytes)
            {
                builder.Append(value.ToString("x2"));
            }
            return builder.ToString();
        }
    }
}
