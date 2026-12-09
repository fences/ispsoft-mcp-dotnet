using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Ispsoft.Core.Util
{
    /// <summary>
    /// Atomic JSON writes: 2-space indent plus a trailing newline, written to a
    /// sibling temp file and then moved over the target.
    /// </summary>
    public static class JsonAtomic
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static void Write(string path, object value)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            var text = JsonConvert.SerializeObject(value, Formatting.Indented) + "\n";
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, text, Utf8NoBom);
            try
            {
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            catch
            {
                if (File.Exists(temp))
                {
                    try
                    {
                        File.Delete(temp);
                    }
                    catch
                    {
                        // best effort
                    }
                }
                throw;
            }
        }

        public static string ReadText(string path)
        {
            return File.ReadAllText(path);
        }
    }
}
