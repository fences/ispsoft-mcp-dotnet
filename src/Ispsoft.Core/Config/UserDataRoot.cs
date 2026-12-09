using System;
using System.IO;

namespace Ispsoft.Core.Config
{
    /// <summary>
    /// Per-user writable data root; never inside a (possibly read-only) package.
    /// </summary>
    public static class UserDataRoot
    {
        public static string Current()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
                if (!string.IsNullOrWhiteSpace(local))
                {
                    return Path.Combine(local, "ispsoft-fb-mcp");
                }
            }

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, ".ispsoft-fb-mcp");
        }
    }
}
