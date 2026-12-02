using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // Saved data and gameplay IDs keep their original values. Translation happens at presentation.
    internal static class GameText
    {
        private const string QuestHighlight = "<color=#FFC966>";
        private static Dictionary<string, MenuLocalization.Entry> _bySource;

        private static Dictionary<string, MenuLocalization.Entry> Sources
        {
            get
            {
                if (_bySource != null) return _bySource;
                var asset = Resources.Load<TextAsset>("Localization/gameplay");
                var catalog = asset == null ? null : JsonUtility.FromJson<MenuLocalization.Catalog>(asset.text);
                var sources = new Dictionary<string, MenuLocalization.Entry>(StringComparer.Ordinal);
                if (catalog?.entries != null)
                    foreach (var entry in catalog.entries) sources.Add(entry.zh, entry);
                return _bySource = sources;
            }
        }

        internal static string Translate(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            var language = MenuLocalization.Current;
            if (language == GameLanguage.Chinese) return source;
            return Find(source, language) ?? source;
        }

        internal static string Quest(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            var language = MenuLocalization.Current;
            if (language == GameLanguage.Chinese) return source;
            string plain = source.IndexOf(QuestHighlight, StringComparison.Ordinal) < 0 ? source
                : source.Replace(QuestHighlight, "").Replace("</color>", "");
            return Find(plain, language) ?? source;
        }

        internal static string Dialogue(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            var language = MenuLocalization.Current;
            if (language == GameLanguage.Chinese) return source;
            string translated = Find(source, language);
            if (translated != null) return translated;
            if (!source.Contains("\n\n")) return source;
            var paragraphs = source.Split(new[] { "\n\n" }, StringSplitOptions.None);
            for (int i = 0; i < paragraphs.Length; i++)
                paragraphs[i] = Find(paragraphs[i], language) ?? paragraphs[i];
            return string.Join("\n\n", paragraphs);
        }

        internal static string Format(string source, params object[] arguments)
        {
            var language = MenuLocalization.Current;
            var format = language == GameLanguage.Chinese ? source : Find(source, language) ?? source;
            return arguments.Length == 0 ? format : string.Format(MenuLocalization.FormatCulture(language), format, arguments);
        }

        private static string Find(string source, GameLanguage language) =>
            Sources.TryGetValue(source, out var entry) ? entry.For(language) : null;
    }
}
