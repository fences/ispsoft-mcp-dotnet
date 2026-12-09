using System;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Mcp
{
    /// <summary>
    /// .NET Framework, OS and bitness facts.
    /// </summary>
    public static class RuntimeInfo
    {
        public static JObject Describe()
        {
            return new JObject
            {
                ["framework"] = FrameworkName(),
                ["clrVersion"] = Environment.Version.ToString(),
                ["os"] = Environment.OSVersion.VersionString,
                ["is64BitProcess"] = Environment.Is64BitProcess,
                ["is64BitOS"] = Environment.Is64BitOperatingSystem
            };
        }

        public static string FrameworkName()
        {
            try
            {
                var assembly = Assembly.GetEntryAssembly();
                var attribute = assembly == null
                    ? null
                    : assembly.GetCustomAttribute<TargetFrameworkAttribute>();
                return attribute?.FrameworkName ?? "unknown";
            }
            catch
            {
                return "unknown";
            }
        }

        /// <summary>.NET Framework 4.x release key; 4.8 is 528040 or higher.</summary>
        public static int? FrameworkRelease()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(
                           @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    var value = key?.GetValue("Release");
                    if (value == null)
                    {
                        return null;
                    }
                    return Convert.ToInt32(value);
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool IsWindows()
        {
            return Environment.OSVersion.Platform == PlatformID.Win32NT;
        }
    }
}
