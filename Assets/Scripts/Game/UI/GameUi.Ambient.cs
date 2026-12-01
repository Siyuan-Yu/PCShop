using System.Globalization;
using PCShopSell.Core.Common;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Image _sceneFade;
        private int _sceneFadeSerial;
        private int _onsiteCelebrated = -1;

        /// <summary>进店 / 回家 / 出门这类镜头瞬间切换时，盖一层暗色再淡掉（0.28 秒），窗口和提示在它上面不受影响。</summary>
        public void SceneFade()
        {
            if (!UiFx.Enabled) return;
            if (_sceneFade == null)
            {
                _sceneFade = Ui.Panel(_toastCanvas.transform, "SceneFade", new Color(.17f, .16f, .145f, 0));
                _sceneFade.raycastTarget = false;
                _sceneFade.rectTransform.Fill();
            }
            _sceneFade.rectTransform.SetAsFirstSibling();
            int serial = ++_sceneFadeSerial;
            var fade = _sceneFade;
            UiFx.Run(fade.gameObject, .28f, p =>
            {
                if (serial != _sceneFadeSerial) return;
                var c = fade.color;
                c.a = .92f * (1f - UiFx.OutCubic(p));
                fade.color = c;
            });
        }

        /// <summary>
        /// 成交飘字：在柜台上方浮起 “+¥xx”，随镜头走（UI 层、屏幕里恒定大小，不是 3D 字）。
        /// 同屏最多 4 条，连续成交时错开高度。
        /// </summary>
        public void SaleFloat(Vector3 world, Money amount)
        {
            if (!UiFx.Enabled || amount.Cents <= 0) return;
            int lane = 0;
            foreach (Transform child in _labelCanvas.transform) if (child.name == "SaleFloat") lane++;
            if (lane >= 4) return;
            string number = amount.Cents % 100 == 0
                ? (amount.Cents / 100).ToString("N0", CultureInfo.InvariantCulture)
                : (amount.Cents / 100m).ToString("N2", CultureInfo.InvariantCulture);
            var label = Ui.Label(_labelCanvas.transform, "+¥" + number, 24, TextAnchor.MiddleCenter, new Color(.66f, .93f, .70f));
            label.name = "SaleFloat";
            label.fontStyle = FontStyle.Bold;
            label.raycastTarget = false;
            var edge = label.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(.07f, .10f, .13f, .95f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);
            var rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(.5f, 0);
            rt.sizeDelta = new Vector2(180, 34);

            var canvasRt = (RectTransform)_labelCanvas.transform;
            var color = label.color;
            UiFx.Run(label.gameObject, 1.15f, p =>
            {
                Vector3 sp = _ctrl.Cam.WorldToScreenPoint(world);
                bool visible = sp.z > 0;
                label.enabled = visible;
                edge.enabled = visible;
                if (!visible) return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, LabelCam, out Vector2 local);
                float rise = 56f * UiFx.OutCubic(p) + lane * 22f;
                rt.anchoredPosition = local + canvasRt.rect.size * .5f + Vector2.up * rise;
                float alpha = p < .12f ? p / .12f : p > .6f ? 1f - (p - .6f) / .4f : 1f;
                label.color = new Color(color.r, color.g, color.b, alpha);
                edge.effectColor = new Color(.07f, .10f, .13f, .95f * alpha);
                rt.localScale = Vector3.one * Mathf.LerpUnclamped(.7f, 1f, UiFx.OutBack(Mathf.Clamp01(p / .22f)));
            }, 0, () =>
            {
                if (label != null) Kill.It(label.gameObject);
            });
        }
    }
}
