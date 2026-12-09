using System;
using System.Collections.Generic;
using System.Text;

namespace Ispsoft.Core.Packaging
{
    /// <summary>
    /// Windows-1252 decode/encode matching decoder.ts. Encoding throws for a
    /// character that has no CP1252 byte (it must never silently substitute).
    /// </summary>
    public static class Cp1252
    {
        private static readonly Dictionary<int, char> High = new Dictionary<int, char>
        {
            [0x80] = '\u20AC',
            [0x82] = '\u201A',
            [0x83] = '\u0192',
            [0x84] = '\u201E',
            [0x85] = '\u2026',
            [0x86] = '\u2020',
            [0x87] = '\u2021',
            [0x88] = '\u02C6',
            [0x89] = '\u2030',
            [0x8A] = '\u0160',
            [0x8B] = '\u2039',
            [0x8C] = '\u0152',
            [0x8E] = '\u017D',
            [0x91] = '\u2018',
            [0x92] = '\u2019',
            [0x93] = '\u201C',
            [0x94] = '\u201D',
            [0x95] = '\u2022',
            [0x96] = '\u2013',
            [0x97] = '\u2014',
            [0x98] = '\u02DC',
            [0x99] = '\u2122',
            [0x9A] = '\u0161',
            [0x9B] = '\u203A',
            [0x9C] = '\u0153',
            [0x9E] = '\u017E',
            [0x9F] = '\u0178'
        };

        private static readonly char[] Table = BuildTable();
        private static readonly Dictionary<char, byte> Reverse = BuildReverse();

        public static string Decode(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length);
            foreach (var value in bytes)
            {
                builder.Append(Table[value]);
            }
            return builder.ToString();
        }

        public static byte[] Encode(string text)
        {
            var bytes = new byte[text.Length];
            for (var index = 0; index < text.Length; index++)
            {
                if (!Reverse.TryGetValue(text[index], out var value))
                {
                    throw new InvalidOperationException(
                        "Character U+" + ((int)text[index]).ToString("X") + " is not representable in CP1252");
                }
                bytes[index] = value;
            }
            return bytes;
        }

        private static char[] BuildTable()
        {
            var table = new char[256];
            for (var index = 0; index < 256; index++)
            {
                table[index] = High.TryGetValue(index, out var mapped) ? mapped : (char)index;
            }
            return table;
        }

        private static Dictionary<char, byte> BuildReverse()
        {
            var reverse = new Dictionary<char, byte>();
            for (var index = 0; index < 256; index++)
            {
                if (!reverse.ContainsKey(Table[index]))
                {
                    reverse[Table[index]] = (byte)index;
                }
            }
            return reverse;
        }
    }
}
