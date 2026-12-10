using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    /// <summary>JSON-RPC 2.0 error codes used by the server.</summary>
    public static class JsonRpcErrorCodes
    {
        public const int ParseError = -32700;
        public const int MethodNotFound = -32601;
        public const int InvalidParams = -32602;
        public const int InternalError = -32603;
    }

    /// <summary>An error that maps directly onto a JSON-RPC error object.</summary>
    public sealed class RpcException : Exception
    {
        public RpcException(int code, string message, JToken errorData = null)
            : base(message)
        {
            Code = code;
            ErrorData = errorData;
        }

        public int Code { get; }

        public JToken ErrorData { get; }
    }

    public sealed class JsonRpcRequest
    {
        [JsonProperty("jsonrpc")]
        public string JsonRpc { get; set; }

        [JsonProperty("id")]
        public JToken Id { get; set; }

        [JsonProperty("method")]
        public string Method { get; set; }

        [JsonProperty("params")]
        public JObject Params { get; set; }
    }

    public sealed class JsonRpcError
    {
        [JsonProperty("code")]
        public int Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("data", NullValueHandling = NullValueHandling.Ignore)]
        public JToken Data { get; set; }
    }

    public sealed class JsonRpcResponse
    {
        [JsonProperty("jsonrpc")]
        public string JsonRpc { get; set; } = "2.0";

        [JsonProperty("id")]
        public JToken Id { get; set; }

        [JsonProperty("result", NullValueHandling = NullValueHandling.Ignore)]
        public JToken Result { get; set; }

        [JsonProperty("error", NullValueHandling = NullValueHandling.Ignore)]
        public JsonRpcError Error { get; set; }
    }

    public sealed class McpToolAnnotations
    {
        [JsonProperty("readOnlyHint", NullValueHandling = NullValueHandling.Ignore)]
        public bool? ReadOnlyHint { get; set; }

        [JsonProperty("destructiveHint", NullValueHandling = NullValueHandling.Ignore)]
        public bool? DestructiveHint { get; set; }

        [JsonProperty("idempotentHint", NullValueHandling = NullValueHandling.Ignore)]
        public bool? IdempotentHint { get; set; }

        [JsonProperty("openWorldHint", NullValueHandling = NullValueHandling.Ignore)]
        public bool? OpenWorldHint { get; set; }
    }

    public sealed class McpToolDefinition
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("title", NullValueHandling = NullValueHandling.Ignore)]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("inputSchema")]
        public JObject InputSchema { get; set; }

        [JsonProperty("annotations", NullValueHandling = NullValueHandling.Ignore)]
        public McpToolAnnotations Annotations { get; set; }
    }

    public sealed class McpTextContent
    {
        [JsonProperty("type")]
        public string Type { get; set; } = "text";

        [JsonProperty("text")]
        public string Text { get; set; }
    }

    public sealed class McpToolResult
    {
        [JsonProperty("content")]
        public List<McpTextContent> Content { get; set; } = new List<McpTextContent>();

        [JsonProperty("structuredContent")]
        public JObject StructuredContent { get; set; }

        [JsonProperty("isError")]
        public bool IsError { get; set; }

        /// <summary>
        /// MCP result metadata (not part of the tool payload). Carries the size of
        /// the model-visible text so a client can budget context without parsing
        /// the payload again.
        /// </summary>
        [JsonProperty("_meta", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Meta { get; set; }
    }

    /// <summary>One registered MCP tool: its definition, handler and mutation flag.</summary>
    public sealed class ToolRegistration
    {
        public McpToolDefinition Definition { get; set; }
        public Func<JObject, McpToolResult> Handler { get; set; }
        public bool Mutating { get; set; }
    }

    /// <summary>
    /// Response and tool-result builders. Shapes mirror src/mcp/protocol.ts.
    /// </summary>
    public static class Protocol
    {
        public const string JsonRpcVersion = "2.0";

        public static JsonRpcResponse Result(JToken id, JToken result)
        {
            return new JsonRpcResponse
            {
                Id = id?.DeepClone(),
                Result = result
            };
        }

        public static JsonRpcResponse Failure(JToken id, int code, string message, JToken data = null)
        {
            return new JsonRpcResponse
            {
                Id = id?.DeepClone(),
                Error = new JsonRpcError
                {
                    Code = code,
                    Message = message,
                    Data = data
                }
            };
        }

        public static McpToolResult TextResult(object payload, bool isError = false, JObject meta = null)
        {
            string text = payload is string s
                ? s
                : JsonConvert.SerializeObject(payload, Formatting.Indented);

            JObject structured;
            if (payload is JObject obj)
            {
                structured = (JObject)obj.DeepClone();
            }
            else if (payload != null && payload is IDictionary)
            {
                structured = JObject.FromObject(payload);
            }
            else
            {
                structured = new JObject { ["value"] = ToToken(payload) };
            }

            var metaPayload = meta != null ? (JObject)meta.DeepClone() : new JObject();
            metaPayload["chars"] = text.Length;

            return new McpToolResult
            {
                Content = new List<McpTextContent>
                {
                    new McpTextContent { Type = "text", Text = text }
                },
                StructuredContent = structured,
                IsError = isError,
                Meta = metaPayload
            };
        }

        public static McpToolResult ErrorResult(
            string code,
            string message,
            object detail = null,
            string hint = null,
            string next = null)
        {
            var payload = new JObject
            {
                ["ok"] = false,
                ["code"] = code,
                ["message"] = message
            };

            if (detail != null)
            {
                payload["detail"] = ToToken(detail);
            }
            if (!string.IsNullOrEmpty(hint))
            {
                payload["hint"] = hint;
            }
            if (!string.IsNullOrEmpty(next))
            {
                payload["next"] = next;
            }

            return TextResult(payload, true);
        }

        private static JToken ToToken(object payload)
        {
            if (payload == null)
            {
                return JValue.CreateNull();
            }

            if (payload is JToken token)
            {
                return token.DeepClone();
            }

            return JToken.FromObject(payload);
        }
    }
}
