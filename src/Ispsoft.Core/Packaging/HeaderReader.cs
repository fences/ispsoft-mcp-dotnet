using System.IO;

namespace Ispsoft.Core.Packaging
{
    /// <summary>Vendor header fields; 0x10 is the PLC model/family code.</summary>
    public static class HeaderReader
    {
        public static uint? ReadModelCode(byte[] bytes)
        {
            return ByteView.U32At(bytes, 0x10);
        }

        public static uint? ReadModelCode(string path)
        {
            try
            {
                return ReadModelCode(File.ReadAllBytes(path));
            }
            catch
            {
                return null;
            }
        }
    }
}
