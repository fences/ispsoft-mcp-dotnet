using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;

namespace Ispsoft.Core.Util
{
    /// <summary>
    /// Small filesystem/JSON helpers shared by the config and catalog loaders.
    /// Read failures return null instead of throwing, mirroring the reference
    /// readJson()/readTextIfExists() behaviour.
    /// </summary>
    public static class JsonUtil
    {
        public static bool FileExists(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        public static bool DirectoryExists(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && Directory.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        public static string ReadText(string path)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch
            {
                return null;
            }
        }

        public static JObject ReadJsonObject(string path)
        {
            var text = ReadText(path);
            if (text == null)
            {
                return null;
            }
            try
            {
                return JObject.Parse(text);
            }
            catch
            {
                return null;
            }
        }

        public static JToken ReadJsonToken(string path)
        {
            var text = ReadText(path);
            if (text == null)
            {
                return null;
            }
            try
            {
                return JToken.Parse(text);
            }
            catch
            {
                return null;
            }
        }

        public static string Tail(string text, int max = 6000)
        {
            if (text == null)
            {
                return string.Empty;
            }
            return text.Length <= max ? text : text.Substring(text.Length - max);
        }

        public static bool TryParseInvariantDouble(string value, out double parsed)
        {
            parsed = 0;
            return !string.IsNullOrWhiteSpace(value) &&
                   double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) &&
                   !double.IsNaN(parsed) &&
                   !double.IsInfinity(parsed);
        }

        public static long? PositiveLong(JToken token, long? fallback = null)
        {
            if (token == null)
            {
                return fallback;
            }
            double value;
            switch (token.Type)
            {
                case JTokenType.Integer:
                case JTokenType.Float:
                    value = token.Value<double>();
                    break;
                case JTokenType.String:
                    if (!TryParseInvariantDouble(token.Value<string>(), out value))
                    {
                        return fallback;
                    }
                    break;
                default:
                    return fallback;
            }
            return value > 0 ? (long)value : fallback;
        }

        public static bool BoolValue(JToken token)
        {
            if (token == null)
            {
                return false;
            }
            if (token.Type == JTokenType.Boolean)
            {
                return token.Value<bool>();
            }
            return token.Type == JTokenType.String && BoolValue(token.Value<string>());
        }

        public static bool BoolValue(string value)
        {
            if (value == null)
            {
                return false;
            }
            switch (value.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Formats an integer in a radix (2..16), used for octal Kn spans.</summary>
        public static string ToRadix(int value, int radix)
        {
            if (radix == 10)
            {
                return value.ToString(CultureInfo.InvariantCulture);
            }
            if (value == 0)
            {
                return "0";
            }
            const string digits = "0123456789abcdef";
            var negative = value < 0;
            var magnitude = negative ? -(long)value : value;
            var buffer = new System.Text.StringBuilder();
            while (magnitude > 0)
            {
                buffer.Insert(0, digits[(int)(magnitude % radix)]);
                magnitude /= radix;
            }
            return (negative ? "-" : string.Empty) + buffer;
        }
    }
}
