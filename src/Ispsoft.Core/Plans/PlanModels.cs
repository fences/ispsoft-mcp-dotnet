using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Plans
{
    /// <summary>Status values used by planStore.ts.</summary>
    public static class PlanStatus
    {
        public const string Prepared = "prepared";
        public const string Built = "built";
        public const string Failed = "failed";
        public const string Delivered = "delivered";
        public const string Discarded = "discarded";
    }

    public sealed class PlanArtifact
    {
        [JsonProperty("srcPath")]
        public string SrcPath { get; set; }

        [JsonProperty("packagePath")]
        public string PackagePath { get; set; }

        [JsonProperty("template")]
        public string Template { get; set; }

        [JsonProperty("verified")]
        public bool Verified { get; set; }

        [JsonProperty("networks")]
        public int Networks { get; set; }

        [JsonProperty("variables")]
        public int Variables { get; set; }

        [JsonProperty("warnings")]
        public List<string> Warnings { get; set; } = new List<string>();

        [JsonProperty("srcHash")]
        public string SrcHash { get; set; }

        [JsonProperty("packageHash")]
        public string PackageHash { get; set; }
    }

    public sealed class PlanDelivery
    {
        [JsonProperty("deliveredAt")]
        public long DeliveredAt { get; set; }

        [JsonProperty("srcPath")]
        public string SrcPath { get; set; }

        [JsonProperty("packagePath")]
        public string PackagePath { get; set; }

        [JsonProperty("outputDir")]
        public string OutputDir { get; set; }
    }

    public sealed class PlanRecord
    {
        [JsonProperty("version")]
        public int Version { get; set; } = 1;

        [JsonProperty("planId")]
        public string PlanId { get; set; }

        [JsonProperty("planHash")]
        public string PlanHash { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("definitionPath")]
        public string DefinitionPath { get; set; }

        [JsonProperty("stagingOutputDir")]
        public string StagingOutputDir { get; set; }

        [JsonProperty("createdAt")]
        public long CreatedAt { get; set; }

        [JsonProperty("updatedAt")]
        public long UpdatedAt { get; set; }

        [JsonProperty("expiresAt")]
        public long ExpiresAt { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("targetCpu", NullValueHandling = NullValueHandling.Ignore)]
        public string TargetCpu { get; set; }

        [JsonProperty("reason", NullValueHandling = NullValueHandling.Ignore)]
        public string Reason { get; set; }

        [JsonProperty("devicePlan", NullValueHandling = NullValueHandling.Ignore)]
        public JArray DevicePlan { get; set; }

        [JsonProperty("fbInterfaces", NullValueHandling = NullValueHandling.Ignore)]
        public JArray FbInterfaces { get; set; }

        [JsonProperty("writeSummary", NullValueHandling = NullValueHandling.Ignore)]
        public string WriteSummary { get; set; }

        [JsonProperty("writeDetail", NullValueHandling = NullValueHandling.Ignore)]
        public string WriteDetail { get; set; }

        [JsonProperty("build", NullValueHandling = NullValueHandling.Ignore)]
        public PlanArtifact Build { get; set; }

        [JsonProperty("lastError", NullValueHandling = NullValueHandling.Ignore)]
        public string LastError { get; set; }

        [JsonProperty("delivered", NullValueHandling = NullValueHandling.Ignore)]
        public PlanDelivery Delivered { get; set; }
    }

    public sealed class ApprovalRecord
    {
        [JsonProperty("version")]
        public int Version { get; set; } = 1;

        [JsonProperty("planId")]
        public string PlanId { get; set; }

        [JsonProperty("planHash")]
        public string PlanHash { get; set; }

        [JsonProperty("createdAt")]
        public long CreatedAt { get; set; }

        [JsonProperty("expiresAt")]
        public long ExpiresAt { get; set; }
    }

    public sealed class PlanStoreException : System.Exception
    {
        public PlanStoreException(string code, string message) : base(message)
        {
            Code = code;
        }

        public string Code { get; }
    }

    public sealed class ApprovalResult
    {
        public bool Ok { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public ApprovalRecord Record { get; set; }
    }
}
