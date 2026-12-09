using System;
using System.IO;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// The toolkit copy of the definition schema and format guide must stay in
    /// sync with the canonical repository files.
    /// </summary>
    public sealed class DocPackagingTests
    {
        [Fact]
        public void ToolkitSchemaMatchesCanonicalSchema()
        {
            var root = FindRepoRoot();
            var canonical = File.ReadAllText(Path.Combine(root, "schema", "pou-definition.schema.json"));
            var packaged = File.ReadAllText(Path.Combine(
                root, "content", "toolkit", "schema", "pou-definition.schema.json"));
            Assert.Equal(canonical.Replace("\r\n", "\n"), packaged.Replace("\r\n", "\n"));
        }

        [Fact]
        public void ToolkitDefinitionFormatMatchesCanonicalDocument()
        {
            var root = FindRepoRoot();
            var canonical = File.ReadAllText(Path.Combine(root, "docs", "04-definition-format.md"));
            var packaged = File.ReadAllText(Path.Combine(
                root, "content", "toolkit", "docs", "22-definition-format.md"));
            Assert.Equal(canonical.Replace("\r\n", "\n"), packaged.Replace("\r\n", "\n"));
        }

        [Fact]
        public void EveryReadDocPathExistsInTheToolkit()
        {
            var toolkit = TestEnv.ToolkitRoot();
            foreach (var relative in Ispsoft.Mcp.Tools.DocCatalog.RequiredPaths)
            {
                var path = Path.Combine(toolkit, relative.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(path), "Missing read_doc document: " + relative);
            }
        }

        private static string FindRepoRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Ispsoft.sln")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
            throw new InvalidOperationException("Repository root not found.");
        }
    }
}
