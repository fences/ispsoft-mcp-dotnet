using System;
using System.IO;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// Builds the 22 tool definitions from the embedded contract and maps each
    /// name to its handler. Tools that are not implemented yet return a
    /// structured not-implemented result (never a protocol error).
    /// </summary>
    public sealed class ToolRegistry
    {
        private readonly System.Collections.Generic.Dictionary<string, ToolRegistration> _byName =
            new System.Collections.Generic.Dictionary<string, ToolRegistration>(StringComparer.Ordinal);

        private readonly System.Collections.Generic.List<ToolRegistration> _ordered =
            new System.Collections.Generic.List<ToolRegistration>();

        private readonly System.Collections.Generic.List<McpToolDefinition> _definitions =
            new System.Collections.Generic.List<McpToolDefinition>();

        public ToolRegistry(McpConfig config, RuntimeState state)
        {
            foreach (var definition in LoadDefinitions())
            {
                var registration = new ToolRegistration
                {
                    Definition = definition,
                    Handler = CreateHandler(definition.Name, state),
                    Mutating = IsMutating(definition.Name)
                };
                _ordered.Add(registration);
                _definitions.Add(definition);
                if (!_byName.ContainsKey(definition.Name))
                {
                    _byName[definition.Name] = registration;
                }
            }
        }

        public System.Collections.Generic.IReadOnlyList<McpToolDefinition> Definitions
        {
            get { return _definitions; }
        }

        public bool TryGet(string name, out ToolRegistration registration)
        {
            return _byName.TryGetValue(name ?? string.Empty, out registration);
        }

        private static Func<JObject, McpToolResult> CreateHandler(string name, RuntimeState state)
        {
            switch (name)
            {
                case "health":
                    return args => HealthTool.Handle(state, args);
                case "catalog":
                    return args => CatalogTool.Handle(state, args);
                case "search_catalog":
                    return args => SearchCatalogTool.Handle(state, args);
                case "help":
                    return args => HelpTool.Handle(state, args);
                case "device_range":
                    return args => DeviceRangeTool.Handle(state, args);
                case "special_register":
                    return args => SpecialRegisterTool.Handle(state, args);
                case "read_doc":
                    return args => ReadDocTool.Handle(state, args);
                case "search_docs":
                    return args => SearchDocsTool.Handle(state, args);
                case "decode_package":
                    return args => DecodePackageTool.Handle(state, args);
                case "decode_isp":
                    return args => DecodeIspTool.Handle(state, args);
                case "analyze_pou":
                    return args => AnalyzePouTool.Handle(state, args);
                case "list_definitions":
                    return args => ListDefinitionsTool.Handle(state, args);
                case "read_definition":
                    return args => ReadDefinitionTool.Handle(state, args);
                case "validate_definition":
                    return args => ValidateDefinitionTool.Handle(state, args);
                case "validate_source":
                    return args => ValidateSourceTool.Handle(state, args);
                case "run_regression":
                    return args => RunRegressionTool.Handle(state);
                case "read_build_output":
                    return args => ReadBuildOutputTool.Handle(state, args);
                case "plan_status":
                    return args => PlanStatusTool.Handle(state, args);
                case "prepare_plan":
                    return args => PreparePlanTool.Handle(state, args);
                case "build_plan":
                    return args => BuildPlanTool.Handle(state, args);
                case "deliver_plan":
                    return args => DeliverPlanTool.Handle(state, args);
                case "discard_plan":
                    return args => DiscardPlanTool.Handle(state, args);
                default:
                    return args => Protocol.ErrorResult("not-implemented", "Tool is not implemented: " + name);
            }
        }

        private static bool IsMutating(string name)
        {
            return name == "prepare_plan" || name == "build_plan" || name == "deliver_plan" ||
                   name == "discard_plan";
        }

        private static System.Collections.Generic.List<McpToolDefinition> LoadDefinitions()
        {
            var assembly = typeof(ToolRegistry).Assembly;
            using (var stream = assembly.GetManifestResourceStream("tool-definitions.json"))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Embedded tool-definitions.json is missing");
                }
                using (var reader = new StreamReader(stream))
                {
                    var array = JArray.Parse(reader.ReadToEnd());
                    return array.ToObject<System.Collections.Generic.List<McpToolDefinition>>() ??
                           new System.Collections.Generic.List<McpToolDefinition>();
                }
            }
        }
    }
}
