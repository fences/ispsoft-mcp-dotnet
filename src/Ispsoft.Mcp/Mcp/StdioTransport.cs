using System;
using System.IO;
using System.Text;
using Ispsoft.Core.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    /// <summary>
    /// Newline-delimited JSON-RPC over stdin/stdout.
    /// stdout is protocol only (UTF-8, no BOM); diagnostics go to stderr.
    /// </summary>
    public sealed class StdioTransport
    {
        private readonly Action<JObject> _onMessage;
        private readonly Action _onClose;
        private readonly StreamReader _reader;
        private readonly StreamWriter _writer;
        private bool _closed;

        public StdioTransport(Action<JObject> onMessage, Action onClose)
        {
            _onMessage = onMessage ?? throw new ArgumentNullException(nameof(onMessage));
            _onClose = onClose ?? throw new ArgumentNullException(nameof(onClose));

            _reader = new StreamReader(
                Console.OpenStandardInput(),
                new UTF8Encoding(false),
                detectEncodingFromByteOrderMarks: false);

            _writer = new StreamWriter(
                Console.OpenStandardOutput(),
                new UTF8Encoding(false))
            {
                AutoFlush = true
            };
        }

        /// <summary>Read stdin until EOF, dispatching each valid message.</summary>
        public void Run()
        {
            string line;
            while ((line = _reader.ReadLine()) != null)
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                JObject message;
                try
                {
                    message = JObject.Parse(trimmed);
                    var method = message["method"];
                    if (method == null || method.Type != JTokenType.String)
                    {
                        throw new JsonException("Invalid JSON-RPC message");
                    }
                }
                catch (Exception error)
                {
                    Log.Error("invalid JSON-RPC message", error);
                    continue;
                }

                _onMessage(message);
            }

            _closed = true;
            _onClose?.Invoke();
        }

        /// <summary>Write one compact JSON line to stdout.</summary>
        public void Send(JsonRpcResponse response)
        {
            if (_closed)
            {
                return;
            }

            _writer.WriteLine(JsonConvert.SerializeObject(response, Formatting.None));
        }
    }
}
