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
        private const int DefaultLimit = 5;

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
            var limit = ToolArgs.NumberArg(args, "limit");
            var take = limit.HasValue
                ? (int)Math.Min(50, Math.Max(1, limit.Value))
                : DefaultLimit;
            var page = plans.Take(take).ToList();
            return Protocol.TextResult(new JObject
            {
                ["ok"] = true,
                ["count"] = plans.Count,
                ["returned"] = page.Count,
                ["truncated"] = plans.Count > page.Count,
                ["plans"] = new JArray(page.Select(PlanToolSupport.Summary))
            });
        }
    }
}
