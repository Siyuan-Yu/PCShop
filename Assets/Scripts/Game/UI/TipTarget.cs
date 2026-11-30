using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>悬停说明的触发点：鼠标移上来记下自己，由 <see cref="GameUi"/> 每帧显示说明。</summary>
    public sealed class TipTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public static TipTarget Hover;
        public Func<string> Text;
        public Func<string> Heading;
        public RectTransform LeftOf;
        public Image Highlight;
        public Color HoverColor;
        private Color _normalColor;
        private bool _highlighted;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Hover == this) return;
            Hover = this;
            if (Highlight == null) return;
            _normalColor = Highlight.color;
            Highlight.color = HoverColor;
            _highlighted = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ClearHover();
        }

        private void OnDisable()
        {
            ClearHover();
        }

        private void ClearHover()
        {
            if (Hover == this) Hover = null;
            if (_highlighted && Highlight != null) Highlight.color = _normalColor;
            _highlighted = false;
        }
    }
}
