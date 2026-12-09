using System.Collections.Generic;
using Ispsoft.Core.Catalog;
using Ispsoft.Core.Definitions;
using Ispsoft.Core.Ispsoft;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Gate
{
    public sealed class GateViolation
    {
        public string Code { get; set; }
        public string Message { get; set; }
        public double? NetworkId { get; set; }

        public JObject ToJson()
        {
            var json = new JObject
            {
                ["code"] = Code,
                ["message"] = Message
            };
            if (NetworkId.HasValue)
            {
                json["networkId"] = NetworkId.Value;
            }
            return json;
        }
    }

    public sealed class GateResult
    {
        public bool Ok { get; set; }
        public List<GateViolation> Violations { get; set; } = new List<GateViolation>();
        public List<string> Warnings { get; set; } = new List<string>();
        public int NetworkCount { get; set; }
        public int VariableCount { get; set; }
        public ParsedPou Pou { get; set; }
    }

    /// <summary>All inputs to the catalog gate.</summary>
    public sealed class GateOptions
    {
        public JObject Catalog { get; set; }
        public string SrcText { get; set; }
        public string ExpectedName { get; set; }
        /// <summary>fb | prg; null means fb.</summary>
        public string Kind { get; set; }
        public List<string> KnownFbTypes { get; set; }
        public List<FbInterface> KnownFbInterfaces { get; set; }
        public bool StrictFbInterfaces { get; set; }
        public string DefinitionText { get; set; }
        public JObject HelpIndex { get; set; }
        public JObject DocumentedInstructions { get; set; }
        public JObject ApiCatalog { get; set; }
        public InstructionFamilies InstructionFamilies { get; set; }
        public OperandConstraints OperandConstraints { get; set; }
        public DeviceRanges DeviceRanges { get; set; }
        public PlcModels PlcModels { get; set; }
        public SpecialRegisters SpecialRegisters { get; set; }
        public SpecialRegisterMap SpecialRegisterMap { get; set; }
        public string TargetCpu { get; set; }
        public string TargetFirmware { get; set; }
    }

    internal sealed class DeclaredVariable
    {
        public string Type { get; set; }
        public string Scope { get; set; }
        public string Initial { get; set; }
        public PouArrayType Array { get; set; }
        public string Address { get; set; }
    }

    internal sealed class ResolvedDestination
    {
        public string Operand { get; set; }
        public DeclaredVariable Variable { get; set; }
        public bool Indexed { get; set; }
        public bool IsArray { get; set; }
        public string Type { get; set; }
        public int? Remaining { get; set; }
    }

    internal sealed class ProgramDeviceContext
    {
        public DeviceRanges Ranges { get; set; }
        public ResolvedPlcTarget Target { get; set; }
        public SpecialRegisterMap SpecialRegisterMap { get; set; }
        public SpecialRegisters SpecialRegisters { get; set; }
    }
}
