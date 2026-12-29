using System;
using System.Collections.Generic;
using I2.Loc;

namespace ConfigurationManager.Utilities
{
    /// <summary>
    /// Picks the text for the current game language out of the translations supplied by a plugin
    /// </summary>
    internal static class Localizer
    {
        /// <summary>
        /// Tried in this order: exact code (zh-CN), language only (zh), English, fallback
        /// </summary>
        public static string Pick(IDictionary<string, string> texts, string fallback)
        {
            if (texts == null || texts.Count == 0)
                return fallback;

            var code = CurrentCode();
            var separator = code.IndexOfAny(new[] { '-', '_' });

            return Find(texts, code)
                   ?? (separator > 0 ? Find(texts, code.Substring(0, separator)) : null)
                   ?? Find(texts, "en")
                   ?? fallback;
        }

        private static string Find(IDictionary<string, string> texts, string code)
        {
            foreach (var pair in texts)
            {
                if (string.Equals(pair.Key, code, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(pair.Value))
                    return pair.Value;
            }

            return null;
        }

        private static string CurrentCode()
        {
            try { return LocalizationManager.CurrentLanguageCode ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }
    }
}
