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
        private const decimal CompactAmountFromCents = 1_000_000_000m;
        private static readonly (decimal Divisor, string Unit)[] ChineseAmountUnits =
            { (1e16m, "京"), (1e12m, "兆"), (1e8m, "亿"), (1e4m, "万") };
        private static readonly (decimal Divisor, string Unit)[] TraditionalChineseAmountUnits =
            { (1e16m, "京"), (1e12m, "兆"), (1e8m, "億"), (1e4m, "萬") };
        private static readonly (decimal Divisor, string Unit)[] JapaneseAmountUnits =
            { (1e16m, "京"), (1e12m, "兆"), (1e8m, "億"), (1e4m, "万") };
        private static readonly (decimal Divisor, string Unit)[] KoreanAmountUnits =
            { (1e16m, "경"), (1e12m, "조"), (1e8m, "억"), (1e4m, "만") };
        private static readonly (decimal Divisor, string Unit)[] EnglishAmountUnits =
            { (1e15m, "Qa"), (1e12m, "T"), (1e9m, "B"), (1e6m, "M") };
        private static readonly (decimal Divisor, string Unit)[] SpanishAmountUnits =
            { (1e12m, "\u00a0B"), (1e6m, "\u00a0M") };
        private static readonly (decimal Divisor, string Unit)[] PortugueseAmountUnits =
            { (1e12m, "\u00a0tri"), (1e9m, "\u00a0bi"), (1e6m, "\u00a0mi") };
        private static readonly (decimal Divisor, string Unit)[] FrenchAmountUnits =
            { (1e12m, "\u00a0Bn"), (1e9m, "\u00a0Md"), (1e6m, "\u00a0M") };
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
                Load("company", sources);
                Load("world", sources);
                Load("maprides", sources);
                Load("weekly-report", sources);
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
                    values[i] = FormatAmount(amount.Cents, culture);
                }
            }
            return string.Format(culture, format, values);
        }

        internal static string Amount(Money amount) => FormatAmount(amount.Cents, AmountCulture(MenuLocalization.Current));

        internal static bool UsesCompactAmount(Money amount) => Math.Abs((decimal)amount.Cents) >= CompactAmountFromCents;

        internal static string CompactAmount(Money amount, bool fixedCents = false) => CompactAmount(amount.Cents, fixedCents);

        // Cash animations can subtract balances whose difference exceeds the range of a single Money value.
        internal static string CompactAmount(decimal cents, bool fixedCents = false)
        {
            var language = MenuLocalization.Current;
            var culture = AmountCulture(language);
            decimal magnitude = Math.Abs(cents);
            if (magnitude < CompactAmountFromCents) return FormatAmount(cents, culture, fixedCents);

            var units = language switch
            {
                GameLanguage.TraditionalChinese => TraditionalChineseAmountUnits,
                GameLanguage.Japanese => JapaneseAmountUnits,
                GameLanguage.Korean => KoreanAmountUnits,
                GameLanguage.English => EnglishAmountUnits,
                GameLanguage.Spanish => SpanishAmountUnits,
                GameLanguage.BrazilianPortuguese => PortugueseAmountUnits,
                GameLanguage.French => FrenchAmountUnits,
                _ => ChineseAmountUnits
            };
            decimal yuan = magnitude / 100m;
            foreach (var (divisor, unit) in units)
            {
                if (yuan < divisor) continue;
                decimal scaled = yuan / divisor;
                // Keep the label short without rounding across unit boundaries.
                decimal precision = scaled >= 1000 ? 1 : scaled >= 100 ? 10 : 100;
                decimal display = decimal.Truncate(scaled * precision) / precision;
                string sign = cents < 0 ? culture.NumberFormat.NegativeSign : "";
                return sign + "¥" + display.ToString("0.##", culture) + unit;
            }
            return FormatAmount(cents, culture, fixedCents);
        }

        private static CultureInfo AmountCulture(GameLanguage language) => language == GameLanguage.Chinese
            ? CultureInfo.InvariantCulture : MenuLocalization.FormatCulture(language);

        private static string FormatAmount(decimal cents, CultureInfo culture, bool fixedCents = false)
        {
            string sign = cents < 0 ? culture.NumberFormat.NegativeSign : "";
            string number = Math.Abs(cents / 100m).ToString(fixedCents || cents % 100 != 0 ? "N2" : "N0", culture);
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
