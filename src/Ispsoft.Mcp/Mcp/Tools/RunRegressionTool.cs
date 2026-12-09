using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Regression;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// run_regression: in-process encoder + instruction-chain regression.
    /// Read-only; never spawns an external process.
    /// </summary>
    public static class RunRegressionTool
    {
        private const int MaxDetailChars = 20000;

        public static McpToolResult Handle(RuntimeState state)
        {
            var dirs = new List<string>
            {
                Path.Combine(state.Config.WorkRoot, "fbs"),
                Path.Combine(state.Config.WorkRoot, "prgs")
            };
            var result = RegressionRunner.Run(state.Toolkit, dirs);
            var detail = string.Join("\n\n", new[]
            {
                result.Encoder.Output,
                result.Instructions.Output
            });
            if (detail.Length > MaxDetailChars)
            {
                detail = detail.Substring(0, MaxDetailChars);
            }
            var seconds = Math.Round(result.DurationMs / 100.0) / 10.0;
            var payload = new JObject
            {
                ["ok"] = result.Ok,
                ["code"] = result.Ok ? "ok" : "tool-failed",
                ["summary"] = result.Ok
                    ? "Regression tests passed in " + seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "s"
                    : "Regression tests failed",
                ["detail"] = detail,
                ["durationMs"] = result.DurationMs,
                ["encoder"] = new JObject
                {
                    ["ok"] = result.Encoder.Ok,
                    ["output"] = result.Encoder.Output
                },
                ["instructions"] = new JObject
                {
                    ["ok"] = result.Instructions.Ok,
                    ["output"] = result.Instructions.Output
                }
            };
            return Protocol.TextResult(payload, !result.Ok);
        }
    }
}
