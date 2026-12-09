using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Core.Plans;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// prepare -> build -> deliver end to end, staging-only builds,
    /// exactly two delivered files, hashes, TTL, overwrite and token approval.
    /// </summary>
    public sealed class PlanLifecycleTests
    {
        private const string FbFixture = "CAL_VAR_IN_OUT_SCALAR";
        private const string ProgramFixture = "CAL_API_ASC_C";
        private const string Target = "DVP-ES2";

        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        private static McpConfig WriteConfig(bool token = false, long planTtlMs = 1800000)
        {
            var config = TestEnv.CreateConfig();
            config.Mode = McpMode.Write;
            config.ApprovalMode = token ? ApprovalMode.Token : ApprovalMode.Client;
            config.PlanTtlMs = planTtlMs;
            return config;
        }

        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestEnv.DefinitionsDir(), name + ".json"));
        }

        private static McpToolResult Prepare(
            RuntimeState state,
            string name,
            string kind,
            string content,
            bool overwrite = false,
            IEnumerable<(string Address, string Symbol)> devicePlan = null,
            JArray interfaces = null)
        {
            var args = new JObject
            {
                ["name"] = name,
                ["kind"] = kind,
                ["content"] = content,
                ["targetCpu"] = Target,
                ["overwrite"] = overwrite
            };
            if (devicePlan != null)
            {
                var plan = new JArray();
                foreach (var entry in devicePlan)
                {
                    plan.Add(new JObject
                    {
                        ["address"] = entry.Address,
                        ["symbol"] = entry.Symbol
                    });
                }
                args["devicePlan"] = plan;
            }
            if (interfaces != null)
            {
                args["fbInterfaces"] = interfaces;
            }
            return PreparePlanTool.Handle(state, args);
        }

        private static McpToolResult Build(RuntimeState state, string planId, string expectHash, string template = null)
        {
            var args = new JObject
            {
                ["planId"] = planId,
                ["expectHash"] = expectHash
            };
            if (template != null)
            {
                args["template"] = template;
            }
            return BuildPlanTool.Handle(state, args);
        }

        private static McpToolResult Deliver(
            RuntimeState state,
            string planId,
            bool approve = true,
            bool overwrite = false,
            string expectHash = null)
        {
            var args = new JObject
            {
                ["planId"] = planId,
                ["approve"] = approve,
                ["overwrite"] = overwrite
            };
            if (expectHash != null)
            {
                args["expectHash"] = expectHash;
            }
            return DeliverPlanTool.Handle(state, args);
        }

        [Fact]
        public void PrepareBuildDeliverEndToEnd()
        {
            var config = WriteConfig();
            var state = new RuntimeState(config);
            var content = Fixture(FbFixture);

            var prepared = Payload(Prepare(state, FbFixture, "fb", content));
            Assert.True((bool)prepared["ok"], prepared.ToString());
            Assert.Equal("prepared", (string)prepared["code"]);
            Assert.Contains("build_plan", (string)prepared["next"]);
            var plan = (JObject)prepared["plan"];
            var planId = (string)plan["planId"];
            var planHash = (string)plan["planHash"];
            Assert.Matches("^plan_[0-9a-fA-F-]{36}$", planId);
            Assert.Equal(Target, (string)plan["targetCpu"]);
            var definitionPath = Path.Combine(config.WorkRoot, "fbs", FbFixture + ".json");
            Assert.Equal(planHash, Ispsoft.Core.Util.Hashing.Sha256File(definitionPath));
            Assert.Equal(content, File.ReadAllText(definitionPath));
            var staging = Path.Combine(config.StagingRoot, planId);
            Assert.False(Directory.Exists(staging));

            var built = Payload(Build(state, planId, planHash));
            Assert.True((bool)built["ok"], built.ToString());
            Assert.Equal("built", (string)built["code"]);
            Assert.Contains("deliver_plan", (string)built["next"]);
            var artifact = (JObject)built["plan"]["build"];
            Assert.True((bool)artifact["verified"]);
            var srcPath = (string)artifact["srcPath"];
            var packagePath = (string)artifact["packagePath"];
            Assert.StartsWith(staging, srcPath);
            Assert.StartsWith(staging, packagePath);
            Assert.EndsWith(FbFixture + ".src.txt", srcPath);
            Assert.EndsWith(FbFixture + ".FBU", packagePath);
            Assert.Equal(2, Directory.GetFiles(staging).Length);
            Assert.False(Directory.Exists(config.OutputDir) && Directory.GetFiles(config.OutputDir).Length > 0);
            Assert.Equal((string)artifact["srcHash"], Ispsoft.Core.Util.Hashing.Sha256File(srcPath));
            Assert.Equal((string)artifact["packageHash"], Ispsoft.Core.Util.Hashing.Sha256File(packagePath));

            var delivered = Payload(Deliver(state, planId));
            Assert.True((bool)delivered["ok"], delivered.ToString());
            Assert.Equal("delivered", (string)delivered["code"]);
            var outputFiles = Directory.GetFiles(config.OutputDir).OrderBy(path => path).ToList();
            Assert.Equal(2, outputFiles.Count);
            Assert.Equal(new[] { FbFixture + ".FBU", FbFixture + ".src.txt" },
                outputFiles.Select(Path.GetFileName).OrderBy(name => name).ToArray());
            Assert.Equal(File.ReadAllBytes(srcPath),
                File.ReadAllBytes(Path.Combine(config.OutputDir, FbFixture + ".src.txt")));
            Assert.Equal(File.ReadAllBytes(packagePath),
                File.ReadAllBytes(Path.Combine(config.OutputDir, FbFixture + ".FBU")));

            var status = Payload(PlanStatusTool.Handle(state, new JObject { ["planId"] = planId }));
            Assert.Equal("delivered", (string)status["plan"]["status"]);
        }

        [Fact]
        public void ProgramRequiresDevicePlanAndBuilds()
        {
            var config = WriteConfig();
            var state = new RuntimeState(config);
            var content = Fixture(ProgramFixture);

            var missing = Payload(Prepare(state, ProgramFixture, "prg", content));
            Assert.False((bool)missing["ok"]);
            Assert.Equal("prepare-failed", (string)missing["code"]);
            Assert.Equal("device-plan-required", (string)missing["cause"]);
            Assert.Contains("devicePlan", (string)missing["hint"]);

            var prepared = Payload(Prepare(state, ProgramFixture, "prg", content, false,
                new[] { ("M1000", "RUN"), ("D100", "RESULT") }));
            Assert.True((bool)prepared["ok"], prepared.ToString());
            var plan = (JObject)prepared["plan"];
            var planId = (string)plan["planId"];
            var built = Payload(Build(state, planId, (string)plan["planHash"]));
            Assert.True((bool)built["ok"], built.ToString());
            Assert.EndsWith(ProgramFixture + ".MPU", (string)built["plan"]["build"]["packagePath"]);
            Assert.EndsWith(ProgramFixture + ".MPU",
                (string)Payload(Deliver(state, planId))["plan"]["delivered"]["packagePath"]);
            Assert.Equal(2, Directory.GetFiles(config.OutputDir).Length);
        }

        [Fact]
        public void ReadonlyAndApprovalNoneRefuseWrites()
        {
            var readonlyConfig = TestEnv.CreateConfig();
            var readonlyState = new RuntimeState(readonlyConfig);
            var content = Fixture(FbFixture);
            var readOnly = Payload(Prepare(readonlyState, FbFixture, "fb", content));
            Assert.Equal("write-disabled", (string)readOnly["code"]);
            Assert.Equal("write-disabled",
                (string)Payload(Build(readonlyState, "plan_00000000-0000-0000-0000-000000000000", null))["code"]);
            Assert.Equal("write-disabled", (string)Payload(Deliver(readonlyState, "plan_00000000-0000-0000-0000-000000000000"))["code"]);

            var noneConfig = WriteConfig();
            noneConfig.ApprovalMode = ApprovalMode.None;
            var noneState = new RuntimeState(noneConfig);
            Assert.Equal("approval-none", (string)Payload(Prepare(noneState, FbFixture, "fb", content))["code"]);
        }

        [Fact]
        public void TokenModeRequiresTheApprovalFile()
        {
            var config = WriteConfig(token: true);
            var state = new RuntimeState(config);
            var content = Fixture(FbFixture);
            var prepared = Payload(Prepare(state, FbFixture, "fb", content));
            Assert.True((bool)prepared["ok"], prepared.ToString());
            var planId = (string)prepared["plan"]["planId"];
            var planHash = (string)prepared["plan"]["planHash"];
            Assert.True((bool)Payload(Build(state, planId, planHash))["ok"]);

            var blocked = Payload(Deliver(state, planId));
            Assert.Equal("approval-token-required", (string)blocked["code"]);
            Assert.Empty(Directory.GetFiles(config.OutputDir));

            ApprovalStore.Write(config, PlanStore.Load(config, planId));
            var delivered = Payload(Deliver(state, planId));
            Assert.True((bool)delivered["ok"], delivered.ToString());
            Assert.Equal(2, Directory.GetFiles(config.OutputDir).Length);
            Assert.False(File.Exists(ApprovalStore.ApprovalFile(config, planId)));
        }

        [Fact]
        public void ExpiredPlanCannotBuild()
        {
            var config = WriteConfig(planTtlMs: -1000);
            var state = new RuntimeState(config);
            var content = Fixture(FbFixture);
            var prepared = Payload(Prepare(state, FbFixture, "fb", content));
            Assert.True((bool)prepared["ok"], prepared.ToString());
            var planId = (string)prepared["plan"]["planId"];
            var built = Payload(Build(state, planId, (string)prepared["plan"]["planHash"]));
            Assert.False((bool)built["ok"]);
            Assert.Equal("plan-expired", (string)built["code"]);
        }

        [Fact]
        public void OverwriteRulesAreEnforced()
        {
            var config = WriteConfig();
            var state = new RuntimeState(config);
            var first = Fixture(FbFixture);
            var second = Variant(first, "variant B");

            var p1 = Payload(Prepare(state, FbFixture, "fb", first));
            Assert.True((bool)p1["ok"], p1.ToString());
            Assert.Equal("definition-exists",
                (string)Payload(Prepare(state, FbFixture, "fb", second))["code"]);

            var p2 = Payload(Prepare(state, FbFixture, "fb", second, overwrite: true));
            Assert.True((bool)p2["ok"], p2.ToString());
            var plan1Id = (string)p1["plan"]["planId"];
            var plan1Hash = (string)p1["plan"]["planHash"];
            var plan2Id = (string)p2["plan"]["planId"];
            var plan2Hash = (string)p2["plan"]["planHash"];
            Assert.Equal("definition-changed",
                (string)Payload(Build(state, plan1Id, plan1Hash))["code"]);

            Assert.True((bool)Payload(Build(state, plan2Id, plan2Hash))["ok"]);
            Assert.True((bool)Payload(Deliver(state, plan2Id))["ok"]);
            Assert.Equal(2, Directory.GetFiles(config.OutputDir).Length);

            var third = Variant(first, "variant C");
            var p3 = Payload(Prepare(state, FbFixture, "fb", third, overwrite: true));
            Assert.True((bool)p3["ok"], p3.ToString());
            var plan3Id = (string)p3["plan"]["planId"];
            Assert.True((bool)Payload(Build(state, plan3Id, (string)p3["plan"]["planHash"]))["ok"]);
            Assert.Equal("output-exists", (string)Payload(Deliver(state, plan3Id))["code"]);
            Assert.True((bool)Payload(Deliver(state, plan3Id, overwrite: true))["ok"]);
        }

        [Fact]
        public void RebuildKeepsTheSourceHashStable()
        {
            var config = WriteConfig();
            var state = new RuntimeState(config);
            var prepared = Payload(Prepare(state, FbFixture, "fb", Fixture(FbFixture)));
            var planId = (string)prepared["plan"]["planId"];
            var hash = (string)prepared["plan"]["planHash"];

            var first = Payload(Build(state, planId, hash));
            Assert.True((bool)first["ok"], first.ToString());
            var firstArtifact = (JObject)first["plan"]["build"];
            var second = Payload(Build(state, planId, hash));
            Assert.True((bool)second["ok"], second.ToString());
            var secondArtifact = (JObject)second["plan"]["build"];
            Assert.Equal((string)firstArtifact["srcHash"], (string)secondArtifact["srcHash"]);
            // ZipCrypto uses a random salt, so the package
            // bytes can differ per rebuild; each recorded hash must match its file.
            Assert.Equal((string)secondArtifact["packageHash"],
                Ispsoft.Core.Util.Hashing.Sha256File((string)secondArtifact["packagePath"]));
        }

        [Fact]
        public void DiscardRemovesRecordAndStagingOnly()
        {
            var config = WriteConfig();
            var state = new RuntimeState(config);
            var prepared = Payload(Prepare(state, FbFixture, "fb", Fixture(FbFixture)));
            var planId = (string)prepared["plan"]["planId"];
            Assert.True((bool)Payload(Build(state, planId, (string)prepared["plan"]["planHash"]))["ok"]);
            var staging = Path.Combine(config.StagingRoot, planId);
            Assert.True(Directory.Exists(staging));

            var discarded = Payload(DiscardPlanTool.Handle(state,
                new JObject { ["planId"] = planId }));
            Assert.True((bool)discarded["ok"], discarded.ToString());
            Assert.False(File.Exists(PlanStore.PlanFile(config, planId)));
            Assert.False(Directory.Exists(staging));
            Assert.True(File.Exists(Path.Combine(config.WorkRoot, "fbs", FbFixture + ".json")));
            Assert.Equal("plan-not-found",
                (string)Payload(PlanStatusTool.Handle(state, new JObject { ["planId"] = planId }))["code"]);
        }

        private static string Variant(string content, string title)
        {
            var json = JObject.Parse(content);
            foreach (var network in (JArray)json["networks"])
            {
                network["title"] = title;
                break;
            }
            return JsonConvert.SerializeObject(json, Formatting.Indented);
        }
    }
}
