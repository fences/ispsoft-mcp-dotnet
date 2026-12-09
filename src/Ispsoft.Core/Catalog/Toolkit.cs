using System.IO;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Catalog
{
    /// <summary>
    /// Read-only paths for a toolkit snapshot plus the work-store paths.
    /// </summary>
    public sealed class Toolkit
    {
        public string Root { get; set; }

        /// <summary>Writable root for fbs/, prgs/, inbox/ and the fallback build/.</summary>
        public string WorkRoot { get; set; }

        public string Source { get; set; }

        public string CatalogPath { get; set; }
        public string HelpIndexPath { get; set; }
        public string DocumentedInstructionsPath { get; set; }
        public string ApiCatalogPath { get; set; }
        public string InstructionFamiliesPath { get; set; }
        public string OperandConstraintsPath { get; set; }
        public string SpecialRegistersPath { get; set; }
        public string SpecialRegisterMapPath { get; set; }
        public string DeviceRangesPath { get; set; }
        public string PlcModelsPath { get; set; }

        public string FbsDir { get; set; }
        public string ProgramsDir { get; set; }
        public string BuildDir { get; set; }
        public string InboxDir { get; set; }
        public string DocsDir { get; set; }

        /// <summary>Optional user calibration overlay root (advisory).</summary>
        public string OverlayRoot { get; set; }
    }

    public static class ToolkitLoader
    {
        public static Toolkit At(string root)
        {
            return new Toolkit
            {
                Root = root,
                WorkRoot = root,
                Source = "external",
                CatalogPath = Path.Combine(root, "catalog", "ispsoft-3.22.json"),
                HelpIndexPath = Path.Combine(root, "catalog", "help-index.json"),
                DocumentedInstructionsPath = Path.Combine(root, "catalog", "documented-instructions.json"),
                ApiCatalogPath = Path.Combine(root, "catalog", "api-catalog-dvp.json"),
                InstructionFamiliesPath = Path.Combine(root, "catalog", "instruction-families.csv"),
                OperandConstraintsPath = Path.Combine(root, "catalog", "operand-constraints.json"),
                SpecialRegistersPath = Path.Combine(root, "catalog", "special-registers.json"),
                SpecialRegisterMapPath = Path.Combine(root, "catalog", "special-register-map.json"),
                DeviceRangesPath = Path.Combine(root, "catalog", "device-ranges.json"),
                PlcModelsPath = Path.Combine(root, "catalog", "plc-models.json"),
                FbsDir = Path.Combine(root, "fbs"),
                ProgramsDir = Path.Combine(root, "prgs"),
                BuildDir = Path.Combine(root, "build"),
                InboxDir = Path.Combine(root, "inbox"),
                DocsDir = Path.Combine(root, "docs")
            };
        }

        public static Toolkit Bundled(string resourcesRoot, string workRoot)
        {
            var toolkit = At(resourcesRoot);
            toolkit.Source = "bundled";
            toolkit.WorkRoot = workRoot;
            toolkit.FbsDir = Path.Combine(workRoot, "fbs");
            toolkit.ProgramsDir = Path.Combine(workRoot, "prgs");
            toolkit.BuildDir = Path.Combine(workRoot, "build");
            toolkit.InboxDir = Path.Combine(workRoot, "inbox");
            return toolkit;
        }

        public static bool IsToolkitRoot(string dir)
        {
            return !string.IsNullOrEmpty(dir) &&
                   JsonUtil.FileExists(Path.Combine(dir, "catalog", "ispsoft-3.22.json")) &&
                   JsonUtil.DirectoryExists(Path.Combine(dir, "calibration"));
        }

        public static JObject ReadCatalog(Toolkit toolkit)
        {
            return JsonUtil.ReadJsonObject(toolkit.CatalogPath);
        }

        public static JObject ReadHelpIndex(Toolkit toolkit)
        {
            return JsonUtil.ReadJsonObject(toolkit.HelpIndexPath);
        }

        public static JObject ReadDocumentedInstructions(Toolkit toolkit)
        {
            return JsonUtil.ReadJsonObject(toolkit.DocumentedInstructionsPath);
        }

        public static JObject ReadApiCatalog(Toolkit toolkit)
        {
            return JsonUtil.ReadJsonObject(toolkit.ApiCatalogPath);
        }

        public static PlcModels ReadPlcModels(Toolkit toolkit)
        {
            return PlcModels.Parse(JsonUtil.ReadJsonObject(toolkit.PlcModelsPath));
        }

        public static DeviceRanges ReadDeviceRanges(Toolkit toolkit)
        {
            return DeviceRanges.Parse(JsonUtil.ReadJsonObject(toolkit.DeviceRangesPath));
        }

        public static SpecialRegisters ReadSpecialRegisters(Toolkit toolkit)
        {
            return SpecialRegisters.Parse(JsonUtil.ReadJsonObject(toolkit.SpecialRegistersPath));
        }

        public static SpecialRegisterMap ReadSpecialRegisterMap(Toolkit toolkit)
        {
            return SpecialRegisterMap.Parse(JsonUtil.ReadJsonObject(toolkit.SpecialRegisterMapPath));
        }

        public static InstructionFamilies ReadInstructionFamilies(Toolkit toolkit)
        {
            var text = JsonUtil.ReadText(toolkit.InstructionFamiliesPath);
            if (text == null)
            {
                return null;
            }
            try
            {
                return InstructionFamilyParser.Parse(text);
            }
            catch
            {
                return null;
            }
        }

        public static OperandConstraints ReadOperandConstraints(Toolkit toolkit)
        {
            var text = JsonUtil.ReadText(toolkit.OperandConstraintsPath);
            if (text == null)
            {
                return null;
            }
            try
            {
                return OperandConstraints.Parse(text);
            }
            catch
            {
                return null;
            }
        }
    }
}
