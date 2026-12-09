using System;
using System.IO;
using Ispsoft.Core.Config;
using Ispsoft.Core.Util;
using Newtonsoft.Json;

namespace Ispsoft.Core.Plans
{
    /// <summary>One-time token approval mode.</summary>
    public static class ApprovalStore
    {
        public static string ApprovalFile(McpConfig config, string planId)
        {
            return Path.Combine(config.ApprovalsRoot, planId + ".json");
        }

        public static ApprovalRecord Write(McpConfig config, PlanRecord plan, long? ttlMs = null)
        {
            var now = PlanStore.Now();
            var record = new ApprovalRecord
            {
                Version = 1,
                PlanId = plan.PlanId,
                PlanHash = plan.PlanHash,
                CreatedAt = now,
                ExpiresAt = now + (ttlMs ?? config.ApprovalTtlMs)
            };
            JsonAtomic.Write(ApprovalFile(config, plan.PlanId), record);
            return record;
        }

        /// <summary>
        /// Consume the one-time token. The file is deleted only when it matches
        /// and is still valid; a stale or mismatched token is reported.
        /// </summary>
        public static ApprovalResult Consume(McpConfig config, PlanRecord plan)
        {
            var file = ApprovalFile(config, plan.PlanId);
            if (!File.Exists(file))
            {
                return new ApprovalResult
                {
                    Ok = false,
                    Code = "approval-token-required",
                    Message = "Approval mode is \"token\": run \"Ispsoft.Mcp.exe approve " + plan.PlanId + "\" first."
                };
            }
            ApprovalRecord record;
            try
            {
                record = JsonConvert.DeserializeObject<ApprovalRecord>(File.ReadAllText(file));
            }
            catch
            {
                record = null;
            }
            if (record == null || record.PlanId != plan.PlanId || record.PlanHash != plan.PlanHash)
            {
                TryDelete(file);
                return new ApprovalResult
                {
                    Ok = false,
                    Code = "approval-token-mismatch",
                    Message = "The approval token does not match this plan; approve the current planHash again."
                };
            }
            if (PlanStore.Now() > record.ExpiresAt)
            {
                TryDelete(file);
                return new ApprovalResult
                {
                    Ok = false,
                    Code = "approval-token-expired",
                    Message = "The approval token expired; run the approve command again."
                };
            }
            TryDelete(file);
            return new ApprovalResult { Ok = true, Record = record };
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // best effort; the token is checked before use
            }
        }
    }
}
