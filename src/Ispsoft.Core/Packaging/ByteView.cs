namespace Ispsoft.Core.Packaging
{
    /// <summary>Little-endian integer reads over a byte array.</summary>
    public static class ByteView
    {
        public static ushort U16(byte[] bytes, int offset)
        {
            return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
        }

        public static uint U32(byte[] bytes, int offset)
        {
            return (uint)(bytes[offset] |
                          (bytes[offset + 1] << 8) |
                          (bytes[offset + 2] << 16) |
                          (bytes[offset + 3] << 24));
        }

        public static uint? U32At(byte[] bytes, int offset)
        {
            if (bytes == null || offset < 0 || offset + 4 > bytes.Length)
            {
                return null;
            }
            return U32(bytes, offset);
        }
    }
}
