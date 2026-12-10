using System.Collections.Generic;

namespace Ispsoft.Core.Config
{
    public enum McpMode
    {
        Readonly,
        Write
    }

    public enum ApprovalMode
    {
        Client,
        Token,
        None
    }

    /// <summary>
    /// Resolved, absolute configuration.
    /// </summary>
    public sealed class McpConfig
    {
        public string PackageRoot { get; set; }

        /// <summary>Absolute path of the JSON config file in use, when one was loaded.</summary>
        public string ConfigFile { get; set; }

        public string ToolkitRoot { get; set; }
        public string WorkRoot { get; set; }
        public string OutputDir { get; set; }
        public string StagingRoot { get; set; }
        public string PlansRoot { get; set; }
        public string ApprovalsRoot { get; set; }
        public string DecodedDir { get; set; }
        public string CalibrationRoot { get; set; }

        public McpMode Mode { get; set; }
        public ApprovalMode ApprovalMode { get; set; }
        public string TargetCpu { get; set; }
        public string TargetFirmware { get; set; }
        public string DefaultTemplate { get; set; }
        public string DefaultProgramTemplate { get; set; }

        public long RequestTimeoutMs { get; set; }
        public long MaxAttachmentKB { get; set; }
        public long MaxDefinitionBytes { get; set; }
        public long MaxIspUncompressedBytes { get; set; }
        public long PlanTtlMs { get; set; }
        public long ApprovalTtlMs { get; set; }
        public long LockTimeoutMs { get; set; }
        public bool AllowOutsideReads { get; set; }

        public string ServerName { get; set; }
        public string ServerVersion { get; set; }

        public List<string> WorkspaceRoots { get; set; } = new List<string>();

        public string ModeText
        {
            get { return Mode == McpMode.Write ? "write" : "readonly"; }
        }

        public string ApprovalModeText
        {
            get
            {
                switch (ApprovalMode)
                {
                    case ApprovalMode.Token:
                        return "token";
                    case ApprovalMode.None:
                        return "none";
                    default:
                        return "client";
                }
            }
        }
    }
}
