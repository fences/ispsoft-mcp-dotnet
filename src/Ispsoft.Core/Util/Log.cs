using System;

namespace Ispsoft.Core.Util
{
    /// <summary>
    /// stderr-only logger. stdout is reserved for the JSON-RPC protocol.
    /// Prefix and shape mirror the Node reference (src/logger.ts).
    /// </summary>
    public static class Log
    {
        private const string Prefix = "[ispsoft-mcp]";

        public static void Info(string message)
        {
            Console.Error.WriteLine(Prefix + " " + message);
        }

        public static void Error(string message, Exception error = null)
        {
            if (error == null)
            {
                Console.Error.WriteLine(Prefix + " " + message);
                return;
            }

            var detail = error.Message + "\n" + (error.StackTrace ?? string.Empty);
            Console.Error.WriteLine(Prefix + " " + message + "\n" + detail);
        }
    }
}
