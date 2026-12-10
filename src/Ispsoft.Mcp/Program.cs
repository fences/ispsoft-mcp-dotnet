using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Core.Plans;
using Ispsoft.Core.Util;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    public static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                var argv = args ?? Array.Empty<string>();
                var packageRoot = AppDomain.CurrentDomain.BaseDirectory;
                var config = ConfigLoader.Load(argv, packageRoot, GetVersion());

                if (argv.Contains("--version"))
                {
                    WriteStdout(config.ServerName + " " + config.ServerVersion);
                    return 0;
                }

                if (argv.Contains("--print-config"))
                {
                    WriteStdoutJson(ConfigLoader.Printable(config));
                    return 0;
                }

                var state = new RuntimeState(config);

                if (argv.Length > 0 && string.Equals(argv[0], "approve", StringComparison.Ordinal))
                {
                    return Approve(config, argv.Length > 1 ? argv[1] : null);
                }

                if (argv.Contains("--doctor"))
                {
                    var report = Reports.Doctor(config, state);
                    WriteStdoutJson(report);
                    return report.Value<bool?>("ok") == true ? 0 : 1;
                }

                if (argv.Contains("--health"))
                {
                    WriteStdoutJson(Reports.CliHealth(config, state));
                    return 0;
                }

                var tools = new ToolRegistry(config, state);
                var resources = new ResourceRegistry(state);
                var server = new JsonRpcServer(config.ServerName, config.ServerVersion, tools, resources);
                server.Start();
                return 0;
            }
            catch (Exception error)
            {
                Log.Error("fatal startup error", error);
                return 1;
            }
        }

        /// <summary>
        /// Token approval mode: write a one-time approval file for a prepared or
        /// built plan. Mirrors `node dist/mcp.js approve &lt;planId&gt;`.
        /// </summary>
        private static int Approve(McpConfig config, string planId)
        {
            if (string.IsNullOrWhiteSpace(planId))
            {
                WriteStdoutJson(new JObject
                {
                    ["ok"] = false,
                    ["code"] = "missing-plan-id",
                    ["message"] = "Usage: Ispsoft.Mcp.exe approve <planId>"
                });
                return 1;
            }
            try
            {
                var plan = PlanStore.Load(config, planId);
                if (plan.Status == PlanStatus.Delivered || plan.Status == PlanStatus.Discarded ||
                    plan.Status == PlanStatus.Failed)
                {
                    WriteStdoutJson(new JObject
                    {
                        ["ok"] = false,
                        ["code"] = "plan-not-approvable",
                        ["message"] = "Plan status is \"" + plan.Status + "\"; approve a prepared or built plan."
                    });
                    return 1;
                }
                var record = ApprovalStore.Write(config, plan);
                WriteStdoutJson(new JObject
                {
                    ["ok"] = true,
                    ["code"] = "approved",
                    ["planId"] = record.PlanId,
                    ["planHash"] = record.PlanHash,
                    ["expiresAt"] = record.ExpiresAt,
                    ["approvalFile"] = ApprovalStore.ApprovalFile(config, record.PlanId)
                });
                return 0;
            }
            catch (Exception error)
            {
                WriteStdoutJson(new JObject
                {
                    ["ok"] = false,
                    ["code"] = "approve-failed",
                    ["message"] = error.Message
                });
                return 1;
            }
        }

        /// <summary>
        /// Informational version from the shared Directory.Build.props (1.2.1).
        /// Any "+source" metadata is stripped so --version matches the reference.
        /// </summary>
        private static string GetVersion()
        {
            var assembly = typeof(Program).Assembly;
            var informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;

            if (!string.IsNullOrEmpty(informational))
            {
                var plus = informational.IndexOf('+');
                return plus >= 0 ? informational.Substring(0, plus) : informational;
            }

            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        private static void WriteStdout(string text)
        {
            using (var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)))
            {
                writer.Write(text + "\n");
                writer.Flush();
            }
        }

        private static void WriteStdoutJson(JObject value)
        {
            WriteStdout(JsonConvert.SerializeObject(value, Formatting.Indented));
        }
    }
}
