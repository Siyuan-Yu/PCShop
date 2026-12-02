using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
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
                var sources = new Dictionary<string, MenuLocalization.Entry>(StringComparer.Ordinal);
                Load("gameplay", sources);
                Load("district", sources);
                Load("events", sources);
                Load("conversation", sources);
                Load("shop", sources);
                Load("world", sources);
                return _bySource = sources;
            }
        }

        private static void Load(string name, Dictionary<string, MenuLocalization.Entry> sources)
        {
            var asset = Resources.Load<TextAsset>("Localization/" + name);
            var catalog = asset == null ? null : JsonUtility.FromJson<MenuLocalization.Catalog>(asset.text);
            if (catalog?.entries == null) return;
            foreach (var entry in catalog.entries) sources.Add(entry.zh, entry);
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
            return Find(plain, language) ?? TranslateLines(source, language);
        }

        internal static string Dialogue(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            var language = MenuLocalization.Current;
            if (language == GameLanguage.Chinese) return source;
            return Find(source, language) ?? TranslateLines(source, language);
        }

        private static string TranslateLines(string source, GameLanguage language)
        {
            if (source.IndexOf('\n') < 0) return source;
            var lines = source.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                lines[i] = Find(lines[i], language) ?? lines[i];
            return string.Join("\n", lines);
        }

        internal static string Format(string source, params object[] arguments)
        {
            var language = MenuLocalization.Current;
            var format = language == GameLanguage.Chinese ? source : Find(source, language) ?? source;
            if (arguments.Length == 0) return format;
            var culture = MenuLocalization.FormatCulture(language);
            var values = arguments;
            if (language != GameLanguage.Chinese)
            {
                for (int i = 0; i < arguments.Length; i++)
                {
                    if (arguments[i] is not Money amount) continue;
                    if (ReferenceEquals(values, arguments)) values = (object[])arguments.Clone();
                    values[i] = FormatAmount(amount, culture);
                }
            }
            return string.Format(culture, format, values);
        }

        internal static string Amount(Money amount) => MenuLocalization.Current == GameLanguage.Chinese
            ? amount.ToString() : FormatAmount(amount, MenuLocalization.FormatCulture(MenuLocalization.Current));

        private static string FormatAmount(Money amount, CultureInfo culture)
        {
            string sign = amount.IsNegative ? culture.NumberFormat.NegativeSign : "";
            string number = Math.Abs(amount.Cents / 100m).ToString(amount.Cents % 100 == 0 ? "N0" : "N2", culture);
            return sign + "¥" + number;
        }

        internal static string Render(string source, FormattableString template)
        {
            if (template == null) return Dialogue(source);
            if (MenuLocalization.Current == GameLanguage.Chinese) return source ?? template.ToString();
            var arguments = template.GetArguments();
            var display = new object[arguments.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                display[i] = arguments[i] switch
                {
                    string text => Dialogue(text),
                    FormattableString nested => Render(nested.ToString(), nested),
                    FormattableString[] lines => string.Join("\n", lines.Select(line => Render(line.ToString(), line))),
                    string[] names => string.Join(Translate("、"), names.Select(Translate)),
                    GameDate date => Format("第{0}年{1}月{2}日", date.Year, date.Month, date.Day),
                    GameTimestamp time => Format("第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day,
                        $"{time.Hour:00}:{time.Minute:00}"),
                    _ => arguments[i]
                };
            }
            return Format(template.Format, display);
        }

        private static string Find(string source, GameLanguage language) =>
            Sources.TryGetValue(source, out var entry) ? entry.For(language) : null;
    }
}
