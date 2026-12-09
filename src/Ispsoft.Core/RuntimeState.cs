using Ispsoft.Core.Catalog;
using Ispsoft.Core.Config;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core
{
    /// <summary>
    /// Per-process runtime state: resolved config plus the toolkit snapshot and
    /// its read-only loaders. Tools read fresh data on every call, mirroring the
    /// reference RuntimeState.
    /// </summary>
    public sealed class RuntimeState
    {
        public RuntimeState(McpConfig config)
        {
            Config = config;
            Toolkit = ToolkitLoader.Bundled(config.ToolkitRoot, config.WorkRoot);
            if (config.CalibrationRoot != null)
            {
                Toolkit.OverlayRoot = config.CalibrationRoot;
            }
        }

        public McpConfig Config { get; }

        public Toolkit Toolkit { get; }

        public JObject Catalog()
        {
            return ToolkitLoader.ReadCatalog(Toolkit);
        }

        public JObject HelpIndex()
        {
            return ToolkitLoader.ReadHelpIndex(Toolkit);
        }

        public JObject DocumentedInstructions()
        {
            return ToolkitLoader.ReadDocumentedInstructions(Toolkit);
        }

        public JObject ApiCatalog()
        {
            return ToolkitLoader.ReadApiCatalog(Toolkit);
        }

        public PlcModels PlcModels()
        {
            return ToolkitLoader.ReadPlcModels(Toolkit);
        }

        public DeviceRanges DeviceRanges()
        {
            return ToolkitLoader.ReadDeviceRanges(Toolkit);
        }

        public SpecialRegisters SpecialRegisters()
        {
            return ToolkitLoader.ReadSpecialRegisters(Toolkit);
        }

        public SpecialRegisterMap SpecialRegisterMap()
        {
            return ToolkitLoader.ReadSpecialRegisterMap(Toolkit);
        }

        public InstructionFamilies InstructionFamilies()
        {
            return ToolkitLoader.ReadInstructionFamilies(Toolkit);
        }

        public OperandConstraints OperandConstraints()
        {
            return ToolkitLoader.ReadOperandConstraints(Toolkit);
        }

        /// <summary>Per-call target override, falling back to the configured target.</summary>
        public string EffectiveTargetCpu(string requested)
        {
            var trimmed = (requested ?? string.Empty).Trim();
            return trimmed.Length > 0 ? trimmed : Config.TargetCpu;
        }
    }
}
