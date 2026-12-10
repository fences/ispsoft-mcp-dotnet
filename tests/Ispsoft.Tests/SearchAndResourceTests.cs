using System.Linq;
using Ispsoft.Core;
using Ispsoft.Mcp;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// search_catalog, search_docs and the static MCP resources added for
    /// token-efficient discovery.
    /// </summary>
    public sealed class SearchAndResourceTests
    {
        private static RuntimeState State(string targetCpu = "DVP-SX2")
        {
            return new RuntimeState(TestEnv.CreateConfig(targetCpu: targetCpu));
        }

        private static JObject Payload(McpToolResult result)
        {
            return (JObject)result.StructuredContent;
        }

        [Fact]
        public void SearchCatalogFindsMovWithoutTheWholeIndex()
        {
            var result = SearchCatalogTool.Handle(State(), JObject.Parse("{\"query\":\"MOV\"}"));
            var payload = Payload(result);

            Assert.False(result.IsError);
            Assert.True((bool)payload["ok"]);
            var matches = (JArray)payload["matches"];
            Assert.NotEmpty(matches);
            var mov = matches.FirstOrDefault(item => (string)item["name"] == "MOV");
            Assert.NotNull(mov);
            Assert.Equal(28, (int)mov["api"]);
            Assert.Equal("catalog", (string)mov["source"]);
            Assert.Equal((int)payload["count"], matches.Count);
            Assert.True((int)payload["totalMatched"] >= matches.Count);
        }

        [Fact]
        public void SearchCatalogFiltersAndFindsElementMnemonics()
        {
            var verified = Payload(SearchCatalogTool.Handle(State(),
                JObject.Parse("{\"query\":\"MOV\",\"status\":\"verified\"}")));
            Assert.All(((JArray)verified["matches"]).Cast<JObject>(),
                item => Assert.Equal("catalog", (string)item["source"]));

            var elements = Payload(SearchCatalogTool.Handle(State(),
                JObject.Parse("{\"query\":\"LDP\",\"limit\":100}")));
            Assert.Contains(((JArray)elements["matches"]).Cast<JObject>(),
                item => (string)item["source"] == "element" && (string)item["name"] == "LDP");
        }

        [Fact]
        public void SearchCatalogRejectsEmptyQuery()
        {
            var result = SearchCatalogTool.Handle(State(), new JObject());
            Assert.True(result.IsError);
            Assert.Equal("invalid-args", (string)Payload(result)["code"]);
        }

        [Fact]
        public void SearchDocsReturnsLineMatchesWithSection()
        {
            var result = SearchDocsTool.Handle(State(), JObject.Parse("{\"query\":\"definition\",\"limit\":3}"));
            var payload = Payload(result);

            Assert.False(result.IsError);
            var matches = (JArray)payload["matches"];
            Assert.NotEmpty(matches);
            Assert.True(matches.Count <= 3);
            foreach (var match in matches.Cast<JObject>())
            {
                Assert.False(string.IsNullOrEmpty((string)match["doc"]));
                Assert.True((int)match["line"] > 0);
                Assert.False(string.IsNullOrEmpty((string)match["text"]));
            }
        }

        [Fact]
        public void ResourcesAreListedAndConfinedToTheToolkit()
        {
            var registry = new ResourceRegistry(State());
            var list = registry.List();

            Assert.Contains(list.Cast<JObject>(),
                item => (string)item["uri"] == "ispsoft://docs/22-definition-format.md");
            Assert.Contains(list.Cast<JObject>(),
                item => (string)item["uri"] == "ispsoft://schema/pou-definition.schema.json");

            var doc = registry.Read("ispsoft://docs/22-definition-format.md");
            Assert.Contains("definition",
                ((string)((JArray)doc["contents"])[0]["text"]).ToLowerInvariant());

            Assert.Throws<RpcException>(() => registry.Read("ispsoft://../secret.txt"));
            Assert.Throws<RpcException>(() => registry.Read("ispsoft://docs/does-not-exist.md"));
        }
    }
}
