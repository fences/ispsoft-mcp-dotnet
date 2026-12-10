using System;
using System.Collections.Generic;
using System.IO;
using Ispsoft.Core;
using Ispsoft.Core.Config;
using Ispsoft.Mcp.Tools;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    /// <summary>
    /// MCP resources for the static toolkit data (docs, schema, catalog tables).
    /// URIs map to a fixed allowlist under the toolkit root; there is no
    /// model-supplied path, so a resource read can never escape the snapshot.
    /// </summary>
    public sealed class ResourceRegistry
    {
        public const string Scheme = "ispsoft://";

        private static readonly string[] CatalogPaths =
        {
            "catalog/ispsoft-3.22.json",
            "catalog/instruction-families.csv",
            "catalog/operand-constraints.json",
            "catalog/device-ranges.json",
            "catalog/special-registers.json",
            "catalog/special-register-map.json",
            "catalog/plc-models.json",
            "catalog/help-index.json"
        };

        private readonly string _root;
        private readonly Dictionary<string, ResourceEntry> _byRelative =
            new Dictionary<string, ResourceEntry>(StringComparer.Ordinal);

        private sealed class ResourceEntry
        {
            public string Relative { get; set; }
            public string MimeType { get; set; }
        }

        public ResourceRegistry(RuntimeState state)
        {
            _root = state.Toolkit.Root;
            foreach (var relative in DocCatalog.RequiredPaths)
            {
                Add(relative, MimeType(relative));
            }
            foreach (var relative in CatalogPaths)
            {
                Add(relative, MimeType(relative));
            }
        }

        private void Add(string relative, string mimeType)
        {
            if (!_byRelative.ContainsKey(relative))
            {
                _byRelative[relative] = new ResourceEntry { Relative = relative, MimeType = mimeType };
            }
        }

        public JArray List()
        {
            var resources = new JArray();
            foreach (var entry in _byRelative.Values)
            {
                var path = FullPath(entry.Relative);
                if (path == null || !File.Exists(path))
                {
                    continue;
                }
                var info = new FileInfo(path);
                resources.Add(new JObject
                {
                    ["uri"] = Scheme + entry.Relative,
                    ["name"] = entry.Relative,
                    ["mimeType"] = entry.MimeType,
                    ["size"] = info.Length
                });
            }
            return resources;
        }

        public JObject Read(string uri)
        {
            if (string.IsNullOrEmpty(uri) || !uri.StartsWith(Scheme, StringComparison.Ordinal))
            {
                throw new RpcException(JsonRpcErrorCodes.InvalidParams,
                    "Resource URIs start with " + Scheme + " (for example " + Scheme +
                    "docs/22-definition-format.md).");
            }

            var relative = uri.Substring(Scheme.Length);
            ResourceEntry entry;
            if (!_byRelative.TryGetValue(relative, out entry))
            {
                throw new RpcException(JsonRpcErrorCodes.InvalidParams,
                    "Unknown resource: " + uri + ". Call resources/list for the allowed URIs.");
            }

            var path = FullPath(entry.Relative);
            if (path == null || !File.Exists(path))
            {
                throw new RpcException(JsonRpcErrorCodes.InvalidParams,
                    "Resource not found in the toolkit snapshot: " + uri);
            }

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception error)
            {
                throw new RpcException(JsonRpcErrorCodes.InternalError,
                    "Cannot read resource " + uri + ": " + error.Message);
            }

            return new JObject
            {
                ["contents"] = new JArray
                {
                    new JObject
                    {
                        ["uri"] = uri,
                        ["mimeType"] = entry.MimeType,
                        ["text"] = text
                    }
                }
            };
        }

        private string FullPath(string relative)
        {
            try
            {
                var combined = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
                return PathGuard.RequireInside(combined, _root);
            }
            catch
            {
                return null;
            }
        }

        private static string MimeType(string relative)
        {
            if (relative.EndsWith(".schema.json", StringComparison.OrdinalIgnoreCase) ||
                relative == "schema/pou-definition.schema.json")
            {
                return "application/schema+json";
            }
            if (relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return "application/json";
            }
            if (relative.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                return "text/csv";
            }
            return "text/markdown";
        }
    }
}
