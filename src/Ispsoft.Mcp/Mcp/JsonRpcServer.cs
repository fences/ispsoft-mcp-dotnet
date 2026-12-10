using System;
using Ispsoft.Core.Util;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    /// <summary>
    /// MCP JSON-RPC dispatcher. Exposes all 22 tools; mutating calls are
    /// serialized inside the process (the transport is already sequential).
    /// </summary>
    public sealed class JsonRpcServer
    {
        private static readonly string[] SupportedProtocols =
        {
            "2025-06-18",
            "2025-03-26",
            "2024-11-05"
        };

        private const string DefaultProtocol = "2025-06-18";

        private const string Instructions =
            "ISPSoft FB Studio deterministic PLC tools. Definitions are data-only JSON (pou-definition.schema.json); " +
            "the server never executes scripts or external processes. The catalog and gate are the only source of truth. " +
            "The catalog is filtered by the configured target CPU family from catalog/instruction-families.csv; " +
            "instructions listed in family_blocked are not valid for that target and the gate rejects them. " +
            "Use catalog/help/device_range/special_register before writing a plan. " +
            "prepare_plan -> build_plan -> deliver_plan; deliver_plan requires approve=true and a valid planId. " +
            "Presentation: answer in the user's language, but keep instruction mnemonics, TYPE/SYMB/API_NUM and device addresses unchanged. " +
            "Prefer a concise Markdown summary or table over raw JSON; show the raw payload only when the user asks for it or when debugging. " +
            "For a CPU question, call health and device_range (and catalog when needed), then summarize the model/group, I/O ranges, timer/counter bands, instruction families and template. " +
            "Mark values as verified, documented-only or family_blocked, and never invent catalog data.";

        private readonly string _serverName;
        private readonly string _serverVersion;
        private readonly ToolRegistry _tools;
        private readonly ResourceRegistry _resources;
        private readonly object _mutationGate = new object();
        private readonly StdioTransport _transport;

        public JsonRpcServer(
            string serverName,
            string serverVersion,
            ToolRegistry tools = null,
            ResourceRegistry resources = null)
        {
            _serverName = serverName;
            _serverVersion = serverVersion;
            _tools = tools;
            _resources = resources;
            _transport = new StdioTransport(Dispatch, OnClose);
        }

        public void Start()
        {
            Log.Info(_serverName + " " + _serverVersion + " ready");
            _transport.Run();
        }

        private void OnClose()
        {
            Log.Info("stdin closed; exiting");
        }

        private void Dispatch(JObject message)
        {
            var method = (string)message["method"];
            var hasId = message.TryGetValue("id", out var id);

            if (!hasId)
            {
                // Notification: never reply.
                if (method == "notifications/initialized")
                {
                    Log.Info("client initialized");
                }
                return;
            }

            try
            {
                var result = Handle(method, message["params"] as JObject);
                _transport.Send(Protocol.Result(id, result));
            }
            catch (RpcException error)
            {
                _transport.Send(Protocol.Failure(id, error.Code, error.Message, error.ErrorData));
            }
            catch (Exception error)
            {
                _transport.Send(Protocol.Failure(id, JsonRpcErrorCodes.InternalError, "Internal error", error.ToString()));
            }
        }

        private JToken Handle(string method, JObject parameters)
        {
            switch (method)
            {
                case "initialize":
                    return Initialize(parameters);
                case "ping":
                    return new JObject();
                case "tools/list":
                    return new JObject
                    {
                        ["tools"] = _tools == null ? new JArray() : JArray.FromObject(_tools.Definitions)
                    };
                case "tools/call":
                    return CallTool(parameters);
                case "resources/list":
                    return new JObject
                    {
                        ["resources"] = _resources == null ? new JArray() : _resources.List()
                    };
                case "resources/read":
                    if (_resources == null)
                    {
                        throw new RpcException(
                            JsonRpcErrorCodes.InvalidParams,
                            "No resources are exposed by this server; use the tools.");
                    }
                    var uriToken = parameters?["uri"];
                    var uri = uriToken != null && uriToken.Type == JTokenType.String
                        ? uriToken.Value<string>()
                        : string.Empty;
                    return _resources.Read(uri);
                case "logging/setLevel":
                    return new JObject();
                default:
                    throw new RpcException(
                        JsonRpcErrorCodes.MethodNotFound,
                        "Method not found: " + method);
            }
        }

        private JToken CallTool(JObject parameters)
        {
            var nameToken = parameters?["name"];
            var name = nameToken != null && nameToken.Type == JTokenType.String
                ? nameToken.Value<string>()
                : string.Empty;

            ToolRegistration registration;
            if (_tools == null || !_tools.TryGet(name, out registration))
            {
                throw new RpcException(JsonRpcErrorCodes.InvalidParams, "Unknown tool: " + name);
            }

            var arguments = parameters?["arguments"] as JObject ?? new JObject();
            try
            {
                McpToolResult result;
                if (registration.Mutating)
                {
                    lock (_mutationGate)
                    {
                        result = registration.Handler(arguments);
                    }
                }
                else
                {
                    result = registration.Handler(arguments);
                }
                return JToken.FromObject(result);
            }
            catch (Exception error)
            {
                // Tool failures are normal results with isError:true, not protocol errors.
                // The stack trace goes to stderr only: it is machine-local, noisy, and
                // would be re-read by the model on every failed call.
                Log.Error("tool " + name + " failed", error);
                return JToken.FromObject(
                    Protocol.ErrorResult("tool-error", error.Message, error.GetType().Name,
                        "Internal failure; the full stack trace is in the server stderr log."));
            }
        }

        private JToken Initialize(JObject parameters)
        {
            var versionToken = parameters?["protocolVersion"];
            var requested = versionToken != null && versionToken.Type == JTokenType.String
                ? versionToken.Value<string>()
                : string.Empty;

            var protocolVersion = Array.IndexOf(SupportedProtocols, requested) >= 0
                ? requested
                : DefaultProtocol;

            return new JObject
            {
                ["protocolVersion"] = protocolVersion,
                ["capabilities"] = new JObject
                {
                    ["tools"] = new JObject { ["listChanged"] = false },
                    ["resources"] = new JObject { ["listChanged"] = false },
                    ["logging"] = new JObject()
                },
                ["serverInfo"] = new JObject
                {
                    ["name"] = _serverName,
                    ["version"] = _serverVersion
                },
                ["instructions"] = Instructions
            };
        }
    }
}
