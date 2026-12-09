using System;
using System.IO;

namespace Ispsoft.Core.Config
{
    /// <summary>
    /// Path resolution and confinement. Model-supplied paths must never escape
    /// the configured workspace roots. This implements the `assertInside` guard.
    /// The server is Windows-only, so comparisons are case-insensitive.
    /// </summary>
    public static class PathGuard
    {
        public static string ResolveFrom(string root, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Path.GetFullPath(root);
            }
            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(root, value));
        }

        public static bool IsInside(string child, string parent)
        {
            var resolvedChild = Path.GetFullPath(child);
            var resolvedParent = Path.GetFullPath(parent);

            if (string.Equals(resolvedChild, resolvedParent, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var prefix = resolvedParent;
            if (!(prefix.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                  prefix.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal)))
            {
                prefix = prefix + Path.DirectorySeparatorChar;
            }

            return resolvedChild.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the resolved child when it is inside <paramref name="parent"/>;
        /// otherwise throws. Mirrors assertInside()'s throw with a stable message.
        /// </summary>
        public static string RequireInside(string child, string parent)
        {
            var resolvedChild = Path.GetFullPath(child);
            if (!IsInside(resolvedChild, parent))
            {
                throw new InvalidOperationException("Path escapes the allowed root: " + resolvedChild);
            }
            return resolvedChild;
        }

        public static string EnsureDir(string directory)
        {
            Directory.CreateDirectory(directory);
            return directory;
        }
    }
}
