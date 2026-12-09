using System;
using System.Text.RegularExpressions;

namespace Ispsoft.Core.Util
{
    /// <summary>One-time, path-safe plan identifiers (`plan_<uuid>`).</summary>
    public static class PlanId
    {
        private static readonly Regex Pattern =
            new Regex(@"^plan_[0-9a-fA-F-]{36}$", RegexOptions.CultureInvariant);

        public static string New()
        {
            return "plan_" + Guid.NewGuid().ToString();
        }

        public static bool IsPlanId(string value)
        {
            return value != null && Pattern.IsMatch(value);
        }
    }
}
