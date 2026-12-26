using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace BetterFPS.Infrastructure
{
    /// <summary>
    /// Minimal JSON key-value reader for Localization/*.json {"entries":[{"key":"...","value":"..."}]}
    /// without external dependencies or System.Text.Json.
    /// </summary>
    public static class LocalizationCatalog
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, Dictionary<string, string>> Cache =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static string _modRoot;

        public static void SetModRoot(string modRootDir)
        {
            lock (Sync)
            {
                _modRoot = modRootDir;
                Cache.Clear();
            }
        }

        public static void Invalidate()
        {
            lock (Sync)
            {
                Cache.Clear();
            }
        }

        public static string NormalizeLocale(string locale)
        {
            if (string.IsNullOrWhiteSpace(locale))
                return "zh-HANT";
            if (locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return "zh-HANT";
            return "en-US";
        }

        public static string GetText(string locale, string key, string fallback)
        {
            string normalized = NormalizeLocale(locale);
            Dictionary<string, string> dict = LoadLocale(normalized);
            if (dict.TryGetValue(key, out string val) && !string.IsNullOrEmpty(val))
                return val;

            if (!string.Equals(normalized, "en-US", StringComparison.OrdinalIgnoreCase))
            {
                Dictionary<string, string> en = LoadLocale("en-US");
                if (en.TryGetValue(key, out string enVal) && !string.IsNullOrEmpty(enVal))
                    return enVal;
            }

            return fallback;
        }

        public static Dictionary<string, string> GetAllEntries(string locale)
        {
            string normalized = NormalizeLocale(locale);
            Dictionary<string, string> dict = LoadLocale(normalized);
            return new Dictionary<string, string>(dict, StringComparer.Ordinal);
        }

        private static Dictionary<string, string> LoadLocale(string locale)
        {
            lock (Sync)
            {
                if (Cache.TryGetValue(locale, out Dictionary<string, string> cached))
                    return cached;

                var dict = new Dictionary<string, string>(StringComparer.Ordinal);
                try
                {
                    string filePath = ResolveLocalePath(locale);
                    if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
                    {
                        string json = File.ReadAllText(filePath, Encoding.UTF8);
                        ParseFlatEntries(json, dict);
                    }
                    else
                    {
                        ModDiagnostics.Warn("Locale file not found for " + locale + " (modRoot=" + (_modRoot ?? "<null>") + ")");
                    }
                }
                catch (Exception e)
                {
                    ModDiagnostics.Error("Locale load failed (" + locale + ")", e);
                }

                Cache[locale] = dict;
                return dict;
            }
        }

        private static void ParseFlatEntries(string json, Dictionary<string, string> target)
        {
            if (string.IsNullOrEmpty(json))
                return;

            int idx = 0;
            int len = json.Length;
            while (idx < len)
            {
                int keyTag = json.IndexOf("\"key\"", idx, StringComparison.Ordinal);
                if (keyTag < 0) break;

                int keyColon = json.IndexOf(':', keyTag + 5);
                if (keyColon < 0) break;

                string key = ReadJsonString(json, keyColon + 1, out int afterKey);
                if (key == null) break;

                int valTag = json.IndexOf("\"value\"", afterKey, StringComparison.Ordinal);
                if (valTag < 0) break;

                int valColon = json.IndexOf(':', valTag + 7);
                if (valColon < 0) break;

                string val = ReadJsonString(json, valColon + 1, out int afterVal);
                if (val == null) break;

                if (!string.IsNullOrEmpty(key))
                    target[key] = val;

                idx = afterVal;
            }
        }

        private static string ReadJsonString(string s, int start, out int nextIndex)
        {
            nextIndex = start;
            int len = s.Length;
            while (start < len && char.IsWhiteSpace(s[start])) start++;
            if (start >= len || s[start] != '"') return null;

            start++;
            var sb = new StringBuilder();
            for (int i = start; i < len; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < len)
                {
                    char esc = s[i + 1];
                    if (esc == '"' || esc == '\\' || esc == '/')
                    {
                        sb.Append(esc);
                        i++;
                    }
                    else if (esc == 'n') { sb.Append('\n'); i++; }
                    else if (esc == 'r') { sb.Append('\r'); i++; }
                    else if (esc == 't') { sb.Append('\t'); i++; }
                    else if (esc == 'u' && i + 5 < len)
                    {
                        string hex = s.Substring(i + 2, 4);
                        if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int code))
                        {
                            sb.Append((char)code);
                        }
                        i += 5;
                    }
                    else
                    {
                        sb.Append(esc);
                        i++;
                    }
                }
                else if (c == '"')
                {
                    nextIndex = i + 1;
                    return sb.ToString();
                }
                else
                {
                    sb.Append(c);
                }
            }
            return null;
        }

        private static string ResolveLocalePath(string locale)
        {
            string fileName = locale + ".json";
            if (!string.IsNullOrWhiteSpace(_modRoot))
            {
                string p1 = Path.Combine(_modRoot, "Localization", fileName);
                if (File.Exists(p1)) return p1;
                string p2 = Path.Combine(_modRoot, fileName);
                if (File.Exists(p2)) return p2;
            }

            string p3 = Path.Combine(Application.persistentDataPath, "Mods", "BetterFPS", "Localization", fileName);
            return p3;
        }
    }
}
