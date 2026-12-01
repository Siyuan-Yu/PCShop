using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public static partial class Ui
    {
        private static readonly string[] EmptyStatePrefixes = { "还没有", "暂无", "暂时没有", "没有任何" };

        /// <summary>
        /// “还没有xxx”这类灰色提示文字，在竖排布局里换成带漂浮图标的空状态；
        /// 非布局容器里保持原样，避免破坏手写锚点的页面。
        /// </summary>
        internal static bool IsEmptyStateText(Transform parent, string text, int size, Color? color)
        {
            if (text == null || size > 20 || text.Length > 30) return false;
            if (color.HasValue && color.Value != Dim) return false;
            if (parent == null || parent.GetComponent<VerticalLayoutGroup>() == null) return false;
            // 只用于窗口内容。店铺面板、HUD 等寸土寸金的区域（§24 一屏原则）保持单行小字。
            var canvas = parent.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.rootCanvas.name != "UI_Modal") return false;
            foreach (var prefix in EmptyStatePrefixes)
                if (text.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            return false;
        }

        private static UiIcon EmptyStateIcon(string text)
        {
            if (text.Contains("员工") || text.Contains("人")) return UiIcon.Employees;
            if (text.Contains("订单") || text.Contains("采购")) return UiIcon.Orders;
            if (text.Contains("通知") || text.Contains("消息")) return UiIcon.Notice;
            if (text.Contains("流水") || text.Contains("账") || text.Contains("记录")) return UiIcon.Ledger;
            if (text.Contains("任务")) return UiIcon.Quests;
            if (text.Contains("库存") || text.Contains("商品") || text.Contains("货")) return UiIcon.Stock;
            if (text.Contains("报告") || text.Contains("报表") || text.Contains("数据")) return UiIcon.Report;
            return UiIcon.Notice;
        }

        internal static Text EmptyState(Transform parent, string text, int size)
        {
            const float height = 72, iconSize = 44;
            var box = Rect(parent, "EmptyState");
            var layout = box.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = height;
            layout.flexibleWidth = 1;

            var icon = Artwork(box, EmptyStateIcon(text));
            if (icon != null)
            {
                var rect = icon.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(iconSize, iconSize);
                rect.anchoredPosition = new Vector2(14 + iconSize / 2, 0);
                icon.color = new Color(1, 1, 1, .55f);
                UiFx.Float(rect);
            }

            var label = Label(box, text, size, TextAnchor.MiddleLeft, Dim);
            label.rectTransform.Anchor(0, 0, 1, 1, icon != null ? 14 + iconSize + 14 : 14, 0, 8, 0);
            return label;
        }
    }
}
