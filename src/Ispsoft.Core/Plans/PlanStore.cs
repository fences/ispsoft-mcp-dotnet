using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ispsoft.Core.Config;
using Ispsoft.Core.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Plans
{
    /// <summary>Plan records, TTL and atomic JSON persistence.</summary>
    public static class PlanStore
    {
        public static long Now()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public static PlanRecord Create(
            McpConfig config,
            string planHash,
            string name,
            string kind,
            string definitionPath,
            string targetCpu,
            string reason,
            JArray devicePlan,
            JArray fbInterfaces)
        {
            var now = Now();
            var planId = PlanId.New();
            var plan = new PlanRecord
            {
                Version = 1,
                PlanId = planId,
                PlanHash = planHash,
                Name = name,
                Kind = kind,
                DefinitionPath = Path.GetFullPath(definitionPath),
                StagingOutputDir = Path.Combine(config.StagingRoot, planId),
                CreatedAt = now,
                UpdatedAt = now,
                ExpiresAt = now + config.PlanTtlMs,
                Status = PlanStatus.Prepared,
                TargetCpu = targetCpu,
                Reason = reason,
                DevicePlan = devicePlan,
                FbInterfaces = fbInterfaces
            };
            JsonAtomic.Write(PlanFile(config, plan.PlanId), plan);
            return plan;
        }

        public static PlanRecord Load(McpConfig config, string planId)
        {
            if (!PlanId.IsPlanId(planId))
            {
                throw new PlanStoreException("invalid-plan-id", "Invalid planId");
            }
            var file = PlanFile(config, planId);
            if (!File.Exists(file))
            {
                throw new PlanStoreException("plan-not-found", "Plan not found: " + planId);
            }
            PlanRecord plan;
            try
            {
                plan = JsonConvert.DeserializeObject<PlanRecord>(File.ReadAllText(file));
            }
            catch (Exception error)
            {
                throw new PlanStoreException("plan-invalid", "Cannot read plan " + planId + ": " + error.Message);
            }
            if (plan == null)
            {
                throw new PlanStoreException("plan-invalid", "Plan record is empty: " + planId);
            }
            if (plan.Version != 1)
            {
                throw new PlanStoreException("plan-invalid",
                    "Unsupported plan version: " + plan.Version.ToString(CultureInfo.InvariantCulture));
            }
            if (plan.Status != PlanStatus.Delivered && Now() > plan.ExpiresAt)
            {
                throw new PlanStoreException("plan-expired", "plan-expired: call prepare_plan again");
            }
            return plan;
        }

        public static PlanRecord Update(McpConfig config, PlanRecord plan)
        {
            plan.UpdatedAt = Now();
            JsonAtomic.Write(PlanFile(config, plan.PlanId), plan);
            return plan;
        }

        public static void Delete(McpConfig config, string planId, bool removeStaging)
        {
            var file = PlanFile(config, planId);
            if (File.Exists(file))
            {
                File.Delete(file);
            }
            if (removeStaging)
            {
                var staging = Path.Combine(config.StagingRoot, planId);
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
        }

        public static List<PlanRecord> List(McpConfig config)
        {
            var plans = new List<PlanRecord>();
            try
            {
                if (!Directory.Exists(config.PlansRoot))
                {
                    return plans;
                }
                foreach (var file in Directory.GetFiles(config.PlansRoot, "*.json"))
                {
                    try
                    {
                        var plan = JsonConvert.DeserializeObject<PlanRecord>(File.ReadAllText(file));
                        if (plan != null)
                        {
                            plans.Add(plan);
                        }
                    }
                    catch
                    {
                        // ignore unreadable plan files
                    }
                }
            }
            catch
            {
                return plans;
            }
            return plans.OrderByDescending(plan => plan.UpdatedAt).ToList();
        }

        public static string PlanFile(McpConfig config, string planId)
        {
            return Path.Combine(config.PlansRoot, planId + ".json");
        }
    }
}
