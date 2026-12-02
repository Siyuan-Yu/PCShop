using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public enum GameLanguage { Chinese, Japanese, English, Korean, Spanish, BrazilianPortuguese, French, TraditionalChinese }

    /// <summary>Menu text is data-driven; language preference is independent of game saves.</summary>
    public static class MenuLocalization
    {
        public const string PreferenceKey = "pcss_language";
        [Serializable]
        public sealed class Entry
        {
            public string key, zh, ja, en, ko, es, ptBR, fr, zhTW;

            public string For(GameLanguage language) => language switch
            {
                GameLanguage.English => en,
                GameLanguage.Japanese => ja,
                GameLanguage.Korean => ko,
                GameLanguage.Spanish => es,
                GameLanguage.BrazilianPortuguese => ptBR,
                GameLanguage.French => fr,
                GameLanguage.TraditionalChinese => zhTW,
                _ => zh
            };
        }
        [Serializable] public sealed class Catalog { public Entry[] entries; }
        private static Dictionary<string, Entry> _entries;
        public static GameLanguage Current
        {
            get
            {
                string code = PlayerPrefs.GetString(PreferenceKey, "zh-CN");
                return code switch
                {
                    "en" => GameLanguage.English,
                    "ja" => GameLanguage.Japanese,
                    "ko" => GameLanguage.Korean,
                    "es" => GameLanguage.Spanish,
                    "pt-BR" => GameLanguage.BrazilianPortuguese,
                    "fr" => GameLanguage.French,
                    "zh-TW" => GameLanguage.TraditionalChinese,
                    _ => GameLanguage.Chinese
                };
            }
            set
            {
                PlayerPrefs.SetString(PreferenceKey, value switch
                {
                    GameLanguage.English => "en",
                    GameLanguage.Japanese => "ja",
                    GameLanguage.Korean => "ko",
                    GameLanguage.Spanish => "es",
                    GameLanguage.BrazilianPortuguese => "pt-BR",
                    GameLanguage.French => "fr",
                    GameLanguage.TraditionalChinese => "zh-TW",
                    _ => "zh-CN"
                });
                PlayerPrefs.Save();
            }
        }
        public static IEnumerable<Entry> Entries { get { EnsureLoaded(); return _entries.Values; } }
        private static void EnsureLoaded()
        {
            if (_entries != null) return;
            var asset = Resources.Load<TextAsset>("Localization/menu");
            if (asset == null) throw new InvalidOperationException("Missing menu localization catalog");
            var catalog = JsonUtility.FromJson<Catalog>(asset.text);
            var entries = new Dictionary<string, Entry>();
            foreach (var entry in catalog.entries) entries.Add(entry.key, entry);
            _entries = entries;
        }
        public static string Get(string key) => Get(key, Current);
        public static string Get(string key, GameLanguage language)
        {
            EnsureLoaded();
            if (!_entries.TryGetValue(key, out var entry)) throw new ArgumentException("Unknown menu text: " + key);
            return entry.For(language);
        }
        internal static CultureInfo FormatCulture(GameLanguage language) => language switch
        {
            GameLanguage.English => CultureInfo.GetCultureInfo("en-US"),
            GameLanguage.Japanese => CultureInfo.GetCultureInfo("ja-JP"),
            GameLanguage.Korean => CultureInfo.GetCultureInfo("ko-KR"),
            GameLanguage.Spanish => CultureInfo.GetCultureInfo("es-ES"),
            GameLanguage.BrazilianPortuguese => CultureInfo.GetCultureInfo("pt-BR"),
            GameLanguage.French => CultureInfo.GetCultureInfo("fr-FR"),
            GameLanguage.TraditionalChinese => CultureInfo.GetCultureInfo("zh-TW"),
            _ => CultureInfo.CurrentCulture
        };

        public static string Format(string key, params object[] args)
        {
            var language = Current;
            return string.Format(FormatCulture(language), Get(key, language), args);
        }
    }
}
