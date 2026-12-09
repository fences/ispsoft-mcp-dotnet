using System;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Plans;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>plan_status: one plan or the 50 most recently updated plans.</summary>
    public static class PlanStatusTool
    {
        public static McpToolResult Handle(RuntimeState state, JObject args)
        {
            var config = state.Config;
            var planId = ToolArgs.StringArg(args, "planId");
            if (!string.IsNullOrEmpty(planId))
            {
                try
                {
                    var plan = PlanStore.Load(config, planId);
                    return Protocol.TextResult(new JObject
                    {
                        ["ok"] = true,
                        ["plan"] = PlanToolSupport.Summary(plan)
                    });
                }
                catch (Exception error)
                {
                    return PlanToolSupport.PlanFailure(error);
                }
            }

            var plans = PlanStore.List(config);
            return Protocol.TextResult(new JObject
            {
                ["ok"] = true,
                ["count"] = plans.Count,
                ["plans"] = new JArray(plans.Take(50).Select(PlanToolSupport.Summary))
            });
        }
    }
}
