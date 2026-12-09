using System.Text;

namespace Ispsoft.Core.Packaging
{
    /// <summary>Traditional PKWARE ZipCrypto key schedule and stream decryptor.</summary>
    public sealed class ZipCrypto
    {
        private uint _k0 = 0x12345678;
        private uint _k1 = 0x23456789;
        private uint _k2 = 0x34567890;

        public ZipCrypto(string password)
        {
            foreach (var value in Encoding.ASCII.GetBytes(password ?? string.Empty))
            {
                Update(value);
            }
        }

        public void Update(byte value)
        {
            unchecked
            {
                _k0 = Crc32.Update(_k0, value);
                _k1 = (_k1 + (_k0 & 0xFF)) * 134775813u + 1u;
                _k2 = Crc32.Update(_k2, (byte)((_k1 >> 24) & 0xFF));
            }
        }

        public byte StreamByte()
        {
            unchecked
            {
                var temp = (_k2 | 2u) & 0xFFFFu;
                return (byte)(((temp * (temp ^ 1u)) >> 8) & 0xFFu);
            }
        }

        public byte[] Decrypt(byte[] data)
        {
            var output = new byte[data.Length];
            for (var index = 0; index < data.Length; index++)
            {
                var plain = (byte)(data[index] ^ StreamByte());
                output[index] = plain;
                Update(plain);
            }
            return output;
        }

        /// <summary>Encrypts a plain payload with the same key schedule.</summary>
        public byte[] Encrypt(byte[] data)
        {
            var output = new byte[data.Length];
            for (var index = 0; index < data.Length; index++)
            {
                var plain = data[index];
                output[index] = (byte)(plain ^ StreamByte());
                Update(plain);
            }
            return output;
        }

        /// <summary>
        /// Decrypts a ZipCrypto payload: the 12-byte header check byte must match
        /// either the CRC high byte or the DOS-time high byte.
        /// </summary>
        public static byte[] Decrypt(byte[] data, string password, uint crc32, ushort dosTime)
        {
            if (data == null || data.Length < 12)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.Truncated,
                    "Encrypted ZIP payload is shorter than the 12-byte header");
            }

            var crypto = new ZipCrypto(password);
            var header = crypto.Decrypt(Slice(data, 0, 12));
            var check = header[11];
            var crcCheck = (byte)((crc32 >> 24) & 0xFF);
            var timeCheck = (byte)((dosTime >> 8) & 0xFF);
            if (check != crcCheck && check != timeCheck)
            {
                throw new PackageDecodeException(
                    PackageDecodeErrorCode.BadPassword,
                    "ZipCrypto header check failed (wrong key or damaged file)");
            }

            return crypto.Decrypt(Slice(data, 12, data.Length - 12));
        }

        private static byte[] Slice(byte[] data, int start, int length)
        {
            var output = new byte[length];
            System.Array.Copy(data, start, output, 0, length);
            return output;
        }
    }
}
