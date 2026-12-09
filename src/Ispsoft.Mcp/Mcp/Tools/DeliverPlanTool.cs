using System;
using System.IO;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Core.Plans;
using Ispsoft.Core.Util;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp.Tools
{
    /// <summary>
    /// deliver_plan: require approve=true (and a token in token mode), verify the
    /// staged hashes, and copy exactly the two artifacts into the output folder.
    /// </summary>
    public static class DeliverPlanTool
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
                if (!ToolArgs.BoolArg(args, "approve"))
                {
                    return Protocol.ErrorResult("approval-required",
                        "deliver_plan requires approve=true. Do not set it without a human approval.",
                        null,
                        "Delivery writes the two final files, so it needs explicit approval.",
                        "Call deliver_plan again with approve=true only after a human approved the build.");
                }

                PlanRecord plan;
                try
                {
                    plan = PlanStore.Load(config, ToolArgs.StringArg(args, "planId"));
                }
                catch (Exception error)
                {
                    return PlanToolSupport.PlanFailure(error);
                }
                if (plan.Status != PlanStatus.Built || plan.Build == null)
                {
                    return Protocol.ErrorResult("not-built",
                        "This plan has no successful build. Call build_plan first.",
                        new JObject { ["status"] = plan.Status },
                        "Only a successfully built plan can be delivered.",
                        "Call build_plan with the same planId.");
                }
                var expectHash = ToolArgs.StringArg(args, "expectHash");
                if (!string.IsNullOrEmpty(expectHash) && expectHash != plan.PlanHash)
                {
                    return Protocol.ErrorResult("plan-hash-mismatch",
                        "expectHash does not match the prepared plan.",
                        null,
                        "The definition changed or the wrong hash was passed.",
                        "Call prepare_plan again to get a new planId/planHash.");
                }
                var build = plan.Build;
                if (!File.Exists(build.SrcPath) || !File.Exists(build.PackagePath))
                {
                    return Protocol.ErrorResult("build-artifacts-missing",
                        "Staged build artifacts are missing; rebuild the plan.",
                        null,
                        "The staging directory no longer holds both artifacts.",
                        "Call build_plan again with the same planId.");
                }
                var srcHash = Hashing.Sha256File(build.SrcPath);
                var packageHash = Hashing.Sha256File(build.PackagePath);
                if (srcHash != build.SrcHash || packageHash != build.PackageHash)
                {
                    return Protocol.ErrorResult("build-artifacts-changed",
                        "Staged artifacts changed after build_plan; rebuild the plan.",
                        null,
                        "The recorded build hashes no longer match the staged files.",
                        "Call build_plan again before delivering.");
                }

                var outputDir = config.OutputDir;
                Directory.CreateDirectory(outputDir);
                string srcTarget;
                string packageTarget;
                try
                {
                    srcTarget = PathGuard.RequireInside(Path.Combine(outputDir, plan.Name + ".src.txt"), outputDir);
                    packageTarget = PathGuard.RequireInside(
                        Path.Combine(outputDir, plan.Name + "." + (plan.Kind == "prg" ? "MPU" : "FBU")),
                        outputDir);
                }
                catch (Exception error)
                {
                    return Protocol.ErrorResult("invalid-output-path", error.Message);
                }

                var overwrite = ToolArgs.BoolArg(args, "overwrite");
                foreach (var pair in new[]
                         {
                             Tuple.Create(build.SrcPath, srcTarget, srcHash),
                             Tuple.Create(build.PackagePath, packageTarget, packageHash)
                         })
                {
                    if (File.Exists(pair.Item2))
                    {
                        var targetHash = Hashing.Sha256File(pair.Item2);
                        if (targetHash != pair.Item3 && !overwrite)
                        {
                            return Protocol.ErrorResult("output-exists",
                                Path.GetFileName(pair.Item2) +
                                " already exists with different content. Pass overwrite=true after reviewing it.",
                                new JObject
                                {
                                    ["target"] = pair.Item2,
                                    ["targetHash"] = targetHash,
                                    ["sourceHash"] = pair.Item3
                                },
                                "The final folder already holds a different file with this name.",
                                "Review the existing output, then call deliver_plan with overwrite=true.");
                        }
                    }
                }

                if (config.ApprovalMode == ApprovalMode.Token)
                {
                    var approval = ApprovalStore.Consume(config, plan);
                    if (!approval.Ok)
                    {
                        return Protocol.ErrorResult(approval.Code, approval.Message, null,
                            "Token approval mode needs a one-time approval file for this planId.",
                            "Run the approve command for this planId (or switch to client approval), then call deliver_plan again.");
                    }
                }

                File.Copy(build.SrcPath, srcTarget, true);
                File.Copy(build.PackagePath, packageTarget, true);
                var deliveredAt = PlanStore.Now();
                plan.Status = PlanStatus.Delivered;
                plan.Delivered = new PlanDelivery
                {
                    DeliveredAt = deliveredAt,
                    SrcPath = srcTarget,
                    PackagePath = packageTarget,
                    OutputDir = outputDir
                };
                var updated = PlanStore.Update(config, plan);

                return Protocol.TextResult(new JObject
                {
                    ["ok"] = true,
                    ["code"] = "delivered",
                    ["plan"] = PlanToolSupport.Summary(updated),
                    ["summary"] = "Delivered " + (plan.Kind == "prg" ? "Program" : "FB") + " " + plan.Name,
                    ["artifacts"] = new JArray
                    {
                        new JObject
                        {
                            ["label"] = Path.GetFileName(srcTarget),
                            ["path"] = srcTarget,
                            ["kind"] = "source"
                        },
                        new JObject
                        {
                            ["label"] = Path.GetFileName(packageTarget),
                            ["path"] = packageTarget,
                            ["kind"] = plan.Kind
                        }
                    },
                    ["importOrder"] = plan.Kind == "prg"
                        ? new JArray("Import .FBU files first, then the .MPU program.")
                        : new JArray(),
                    ["hashes"] = new JObject
                    {
                        ["src"] = srcHash,
                        ["package"] = packageHash
                    }
                });
            });
        }
    }
}
