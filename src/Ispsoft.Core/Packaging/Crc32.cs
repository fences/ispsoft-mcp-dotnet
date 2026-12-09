namespace Ispsoft.Core.Packaging
{
    /// <summary>CRC-32 (IEEE 802.3, reversed polynomial 0xEDB88320) as in decoder.ts.</summary>
    public static class Crc32
    {
        private static readonly uint[] Table = BuildTable();

        public static uint Update(uint crc, byte value)
        {
            return (crc >> 8) ^ Table[(int)((crc ^ value) & 0xFF)];
        }

        public static uint Of(byte[] data)
        {
            var crc = 0xFFFFFFFFu;
            if (data != null)
            {
                foreach (var value in data)
                {
                    crc = Update(crc, value);
                }
            }
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }
                table[n] = c;
            }
            return table;
        }
    }
}
