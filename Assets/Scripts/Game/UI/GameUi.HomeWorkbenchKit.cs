using System;
using System.Collections.Generic;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>居家工作台的小组件：数值行、进度条行、状态标签、表格行、可点击分组条。</summary>
    public sealed partial class GameUi
    {
        private static Color WbKindFill(char kind)
        {
            return kind switch { 'r' => Ui.WarningSurface, 'y' => Ui.PendingSurface, 'g' => Ui.SuccessSurface, _ => Ui.InfoSurface };
        }
        private static Color WbKindEdge(char kind)
        {
            return kind switch { 'r' => Ui.Warn, 'y' => Ui.FlatHotEdge, 'g' => Ui.Good, _ => Ui.FlatWellEdge };
        }
        private static Color WbKindInk(char kind)
        {
            return kind switch { 'r' => Ui.Warn, 'y' => Ui.Accent, 'g' => Ui.Good, _ => Ui.InfoInk };
        }

        /// <summary>纸面卡片上的暖炭标题。</summary>
        private static Text WbHeading(Transform parent, string text, int size = 22) =>
            Bold(Ui.Size(Ui.Label(parent, GameText.Translate(text), size, TextAnchor.MiddleLeft, Ui.TextColor), -1, size * 1.5f));

        private static Text Bold(Text t) { t.fontStyle = FontStyle.Bold; return t; }

        /// <summary>紧凑操作按钮：固定宽度、不撑满整行；放在行里靠左，尾部用 WbFlex 把剩余空间让出去。</summary>
        private static Button WbAction(Transform parent, string label, Action action, string name, float width = 150, bool primary = false, float height = 32)
        {
            var b = Ui.Button(parent, GameText.Translate(label), action, 15, primary ? Ui.ButtonHot : Ui.ButtonBg);
            b.name = name; Ui.Size(b, width, height, 0); return b;
        }

        /// <summary>入口行：左对齐文字 + 右侧小箭头，用于“点进去看详情”的入口，比整条金色按钮安静。</summary>
        private static Button WbLink(Transform parent, string label, Action action, string name, float height = 40)
        {
            var b = Ui.Button(parent, GameText.Translate(label), action, 16, Ui.FlatBand);
            b.name = name;
            var text = b.GetComponentInChildren<Text>();
            if (text != null) { text.alignment = TextAnchor.MiddleLeft; text.rectTransform.Anchor(0, 0, 1, 1, 14, 0, 34, 0); }
            var arrow = Ui.Label(b.transform, "›", 24, TextAnchor.MiddleRight, WbDim); arrow.raycastTarget = false;
            arrow.rectTransform.Anchor(0, 0, 1, 1, 0, 0, 14, 0);
            Ui.Size(b, -1, height); return b;
        }

        /// <summary>小号分段切换（周期等筛选）：选中使用暖炭色。</summary>
        private static void WbSegment(Transform row, string[] labels, int selected, Action<int> pick, string namePrefix, float width = 76, float height = 28)
        {
            for (int i = 0; i < labels.Length; i++) { int n = i; WbSubTab(row, labels[i], () => pick(n), namePrefix + i, selected == i, width, height); }
        }

        /// <summary>状态小标签：g 绿 / y 黄 / r 红 / n 灰。</summary>
        private static void WbChip(Transform parent, string text, char kind = 'n')
        {
            var chip = Ui.FlatPanel(parent, "Chip", WbKindFill(kind), WbKindEdge(kind)).rectTransform;
            var layout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 1, 1); layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false; layout.childAlignment = TextAnchor.MiddleCenter;
            Ui.Label(chip, GameText.Translate(text), Ui.SecondaryTextSize, TextAnchor.MiddleCenter, WbKindInk(kind)).horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Size(chip, -1, 24, 0);
        }

        private static RectTransform WbFlex(Transform parent) { var spacer = Ui.Rect(parent, "Spacer"); Ui.Size(spacer, 0, -1, 1); return spacer; }

        private static void WbDivider(RectTransform row, Color? color = null)
        {
            var line = Ui.Panel(row, "Divider", color ?? Ui.Edge); line.raycastTarget = false;
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            line.rectTransform.Anchor(0, 0, 1, 0, 0, 0, 0, -1);
        }

        /// <summary>「标签 ……… 数值」一行：标签灰、数值右对齐，底部细分隔线。</summary>
        private static Text WbStat(Transform parent, string label, string value, Color? valueColor = null, int size = 16)
        {
            var row = Ui.Row(parent, size + 12, 8);
            Ui.Size(Ui.Label(row, GameText.Translate(label), size, TextAnchor.MiddleLeft, WbDim), 0, -1, 1);
            var text = Ui.Label(row, value, size, TextAnchor.MiddleRight, valueColor ?? WbInk); text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Size(text, -1, -1, 0);
            WbDivider(row);
            return text;
        }

        /// <summary>「标签 [细条] 数值」一行；warn 时条变红。</summary>
        private static void WbMeter(Transform parent, string label, double value, double max, string valueText = null, bool warn = false)
        {
            var row = Ui.Row(parent, 24, 8); row.name = "Meter_" + label;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            Ui.Size(Ui.Label(row, GameText.Translate(label), 17, TextAnchor.MiddleLeft, WbDim), 84, -1, 0);
            var fill = Ui.Bar(row, (float)(value / Math.Max(1, max)), warn ? Ui.Warn : Ui.Accent, 0, 12);
            fill.name = "Value";
            var track = fill.rectTransform.parent;
            track.name = "MeterTrack";
            Ui.Size(track, flexWidth: 1);
            var number = Ui.Label(row, valueText ?? value.ToString("0"), 17, TextAnchor.MiddleRight, WbInk);
            number.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Size(number, 78, -1, 0);
        }

        /// <summary>表格行：第一格靠左并占满剩余宽度，其余格固定宽度、右对齐。header 为灰色小字表头。</summary>
        private static RectTransform WbTable(Transform parent, string[] cells, float[] widths, bool header = false, Color[] inks = null, float height = 0, string itemKey = null)
        {
            var row = Ui.Row(parent, height > 0 ? height : header ? 25 : 34, 10);
            if (itemKey != null) ItemPortrait(row, itemKey, 30);
            for (int i = 0; i < cells.Length; i++)
            {
                Color ink = header ? WbDim : (inks != null && i < inks.Length && inks[i].a > 0 ? inks[i] : WbInk);
                var text = Ui.Label(row, header ? GameText.Translate(cells[i]) : cells[i], header ? Ui.SecondaryTextSize : Ui.CompactButtonTextSize,
                    i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, ink);
                text.horizontalOverflow = i == 0 ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                if (i == 0) Ui.Size(text, 0, -1, 1); else Ui.Size(text, widths[i - 1], -1, 0);
            }
            if (!header) WbDivider(row, Ui.Edge);
            return row;
        }

        /// <summary>分组条：左侧金色竖条、深色底、金色标题；点击可折叠。</summary>
        private static RectTransform WbGroupBar(Transform parent, string name, string title, string info, Action click, char chipKind = 'n', string chipText = null)
        {
            var image = Ui.Panel(parent, name, Ui.FlatBand); var bar = image.rectTransform;
            var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14; layout.padding = new RectOffset(0, 12, 4, 4);
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = false; layout.childForceExpandHeight = true; layout.childAlignment = TextAnchor.MiddleLeft;
            Ui.Size(bar, -1, 34, 0);
            Ui.Size(Ui.Panel(bar, "Rail", Ui.InfoInk), 5, -1, 0);
            var head = Ui.Label(bar, title, 17, TextAnchor.MiddleLeft, Ui.TextColor); head.fontStyle = FontStyle.Bold; head.horizontalOverflow = HorizontalWrapMode.Overflow; Ui.Size(head, -1, -1, 0);
            var dim = Ui.Label(bar, info, Ui.SecondaryTextSize, TextAnchor.MiddleLeft, WbDim); dim.horizontalOverflow = HorizontalWrapMode.Overflow;
            WbFlex(bar);
            if (!string.IsNullOrEmpty(chipText)) WbChip(bar, chipText, chipKind);
            if (click != null)
            {
                var button = bar.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(() => click());
                Ui.SteadyButtonFeedback(button);
            }
            return bar;
        }

        /// <summary>手风琴行用琥珀描边标记当前展开项。</summary>
        private static RectTransform WbAccordionRow(Transform parent, string name, bool open, Action click)
        {
            var image = Ui.FlatPanel(parent, name, Ui.ButtonBg, open ? Ui.SelectionEdge : Ui.FlatCardEdge); var row = image.rectTransform;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14; layout.padding = new RectOffset(14, 14, 5, 5);
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = false; layout.childForceExpandHeight = true; layout.childAlignment = TextAnchor.MiddleLeft;
            Ui.Size(row, -1, 52, 0);
            var button = row.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(() => click());
            Ui.SteadyButtonFeedback(button);
            return row;
        }

        /// <summary>手风琴行里的一格指标：上面灰色小字名称，下面数值。</summary>
        private static void WbCell(Transform parent, string head, string value, float width = 120, Color? valueColor = null)
        {
            var cell = Ui.Rect(parent, "Cell_" + head); Ui.VList(cell, 0, 0); Ui.Size(cell, width, -1, 0);
            Ui.Size(Ui.Label(cell, head, Ui.SecondaryTextSize, TextAnchor.MiddleLeft, WbDim), -1, 20);
            var text = Ui.Label(cell, value, Ui.BodyTextSize, TextAnchor.MiddleLeft, valueColor ?? WbInk);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Size(text, -1, 22);
        }
    }
}
