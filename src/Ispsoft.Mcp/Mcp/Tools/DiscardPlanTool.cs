using System;
using Ispsoft.Core;
using Ispsoft.Core.Plans;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>discard_plan: delete the record and staging folder only.</summary>
    public static class DiscardPlanTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var config = state.Config;
            var modeError = PlanToolSupport.RequireWriteMode(config);
            if (modeError != null)
            {
                return modeError;
            }

            return PlanToolSupport.WithMutationLock(config, () =>
            {
                PlanRecord plan;
                try
                {
                    plan = PlanStore.Load(config, ToolArgs.StringArg(args, "planId"));
                }
                catch (Exception error)
                {
                    return PlanToolSupport.PlanFailure(error);
                }
                PlanStore.Delete(config, plan.PlanId, true);
                return Protocol.TextResult(new JObject
                {
                    ["ok"] = true,
                    ["code"] = "discarded",
                    ["planId"] = plan.PlanId,
                    ["name"] = plan.Name,
                    ["kind"] = plan.Kind
                });
            });
        }
    }
}
