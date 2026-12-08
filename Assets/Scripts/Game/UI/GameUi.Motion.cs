using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private bool CanAnimateUi => Application.isPlaying && !Application.isBatchMode && _ctrl.isActiveAndEnabled;
        private UiReveal NewUiReveal() => CanAnimateUi ? new UiReveal() : null;

        private void PlayUiReveal(UiReveal reveal)
        {
            if (reveal != null) _ctrl.StartCoroutine(reveal.Play());
        }

        private void RevealAppearance(Transform target, float duration, float initialOpacity)
        {
            var reveal = NewUiReveal();
            if (reveal == null) return;
            reveal.Fade(target, 0, duration, initialOpacity);
            PlayUiReveal(reveal);
        }

        private GameSession _cashMotionSession;
        private Money _cashFrom, _cashTarget, _cashShown;
        private float _cashMotionStart;
        private Text _cashCaption, _cashDeltaText;
        private Image _cashDeltaBadge;
        private CanvasGroup _cashDeltaOpacity;
        private float _cashDeltaTravel;
        private const float CashMotionSeconds = .18f;
        private const float CashDeltaSeconds = .9f;
        private const float CashDeltaHeight = 24f;
        private const float CashDeltaRight = 8f;
        private const float CashDeltaTop = 2f;

        private void BuildHudCashDelta(Transform tile, Text caption)
        {
            _cashCaption = caption;
            _cashDeltaBadge = Ui.Panel(tile, "HudCashDelta", Ui.SelectionSurface);
            _cashDeltaBadge.raycastTarget = false;
            var rect = _cashDeltaBadge.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            _cashDeltaOpacity = _cashDeltaBadge.gameObject.AddComponent<CanvasGroup>();
            _cashDeltaOpacity.blocksRaycasts = false;
            _cashDeltaOpacity.interactable = false;
            _cashDeltaText = Ui.Label(rect, "", 16, TextAnchor.MiddleCenter, Ui.Accent);
            _cashDeltaText.fontStyle = FontStyle.Bold;
            _cashDeltaText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _cashDeltaText.rectTransform.Anchor(0, 0, 1, 1, 6, 0, 6, 0);
            _cashDeltaBadge.gameObject.SetActive(false);
        }

        private void UpdateHudCashMotion()
        {
            var session = S;
            Money balance = session.Ledger.Balance;
            if (_cashMotionSession != session || !CanAnimateUi)
            {
                if (_cashMotionSession != session || _cashShown != balance) WriteHudCash(balance);
                _cashMotionSession = session;
                _cashFrom = _cashTarget = _cashShown = balance;
                HideHudCashDelta();
                return;
            }

            float now = Time.unscaledTime;
            if (_cashShown != _cashTarget)
            {
                float progress = EaseOut(Mathf.Clamp01((now - _cashMotionStart) / CashMotionSeconds));
                Money shown = InterpolateMoney(_cashFrom, _cashTarget, progress);
                if (_cashShown != shown)
                {
                    _cashShown = shown;
                    WriteHudCash(shown);
                }
            }
            if (balance != _cashTarget)
            {
                // Use the change to the actual balance, excluding any unfinished count animation.
                decimal change = (decimal)balance.Cents - _cashTarget.Cents;
                ShowHudCashDelta(change);
                FlashHudCash(change > 0);
                _cashFrom = _cashShown;
                _cashTarget = balance;
                _cashMotionStart = now;
            }

            if (!_cashDeltaBadge.gameObject.activeSelf) return;
            float elapsed = now - _cashMotionStart;
            if (elapsed >= CashDeltaSeconds)
            {
                HideHudCashDelta();
                return;
            }
            float drift = EaseOut(Mathf.InverseLerp(.10f, CashDeltaSeconds, elapsed));
            _cashDeltaBadge.rectTransform.anchoredPosition = new Vector2(-CashDeltaRight, -CashDeltaTop + _cashDeltaTravel * drift);
            _cashDeltaOpacity.alpha = 1f - Mathf.InverseLerp(.38f, CashDeltaSeconds, elapsed);
        }

        private void ShowHudCashDelta(decimal cents)
        {
            bool income = cents > 0;
            _cashDeltaText.text = (income ? "+" : "−") + GameText.CompactAmount(Math.Abs(cents), fixedCents: true);
            _cashDeltaText.color = income ? Ui.Accent : Ui.Warn;
            _cashDeltaBadge.color = income ? Ui.SelectionSurface : Ui.WarningSurface;
            _cashDeltaTravel = income ? 6f : -6f;

            var rect = _cashDeltaBadge.rectTransform;
            float tileWidth = Mathf.Max(HudCashWidth, ((RectTransform)rect.parent).rect.width);
            float width = Mathf.Min(tileWidth - 2 * CashDeltaRight, Mathf.Ceil(_cashDeltaText.preferredWidth) + 12);
            rect.sizeDelta = new Vector2(width, CashDeltaHeight);
            float captionEnd = _cashCaption.rectTransform.offsetMin.x + _cashCaption.preferredWidth;
            _cashCaption.enabled = tileWidth - CashDeltaRight - width >= captionEnd + 6;
            _cashDeltaBadge.gameObject.SetActive(true);
        }

        private void HideHudCashDelta()
        {
            if (!_cashDeltaBadge.gameObject.activeSelf) return;
            _cashDeltaBadge.gameObject.SetActive(false);
            _cashCaption.enabled = true;
        }

        private void WriteHudCash(Money balance)
        {
            _cashText.text = GameText.CompactAmount(balance);
            _cashText.color = CashInk(balance);
        }

        private float _cashFlash;
        private Color _cashFlashColor;
        private Image _weatherIcon;

        private Color CashInk(Money balance)
        {
            Color ink = balance.IsNegative ? Ui.Warn : Ui.Accent;
            return _cashFlash > 0 ? Color.Lerp(ink, _cashFlashColor, _cashFlash) : ink;
        }

        /// <summary>入账时使用金色提示，支出时使用警示色。</summary>
        private void FlashHudCash(bool income)
        {
            if (!UiFx.Enabled || _cashText == null) return;
            _cashFlashColor = income ? Ui.Accent : Ui.Warn;
            var tile = _cashText.transform.parent;
            UiFx.Pop(tile, .05f, .3f);
            if (tile.TryGetComponent<Image>(out var face))
            {
                var tint = income ? Ui.ChromeGold : _cashFlashColor;
                tint.a = income ? .12f : .28f;
                UiFx.FlashOverlay(face, tint, .6f);
            }
            UiFx.Run(_cashText, .7f, p =>
            {
                _cashFlash = 1 - UiFx.OutCubic(p);
                _cashText.color = CashInk(_cashShown);
            }, done: () => { _cashFlash = 0; if (_cashText != null) _cashText.color = CashInk(_cashShown); });
        }

        /// <summary>天气图标随昼夜变色：白天原色，夜里偏冷蓝；清晨、黄昏平滑过渡。</summary>
        private void TintWeatherIconByDaylight(int minuteOfDay)
        {
            if (_weatherIcon == null) return;
            float night = minuteOfDay < 330 ? 1
                : minuteOfDay < 450 ? 1 - (minuteOfDay - 330) / 120f
                : minuteOfDay < 1080 ? 0
                : minuteOfDay < 1200 ? (minuteOfDay - 1080) / 120f
                : 1;
            var tint = Color.Lerp(Color.white, new Color(.62f, .72f, 1f, 1f), night * .85f);
            if (_weatherIcon.color != tint) _weatherIcon.color = tint;
        }

        private static float EaseOut(float progress) => progress * (2f - progress);

        private static Money InterpolateMoney(Money from, Money to, float progress) => progress >= 1
            ? to : Money.FromCents((long)Math.Round(from.Cents + ((decimal)to.Cents - from.Cents) * (decimal)progress));

        private sealed class UiReveal
        {
            private readonly List<(Transform Target, float Delay, float Duration, Action<float> Apply)> _tracks =
                new List<(Transform, float, float, Action<float>)>();
            private bool _finishing;
            public bool Pending => _tracks.Count != 0;

            public void Fade(Transform target, float delay, float duration = .20f, float initialOpacity = .34f)
            {
                var group = target.GetComponent<CanvasGroup>();
                if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
                float opacity = group.alpha;
                Add(target, delay, duration, progress => group.alpha = opacity * Mathf.Lerp(initialOpacity, 1, progress));
            }

            public void CountMoney(Text label, Money total, Func<Money, string> format, float delay = .03f)
            {
                if (total == Money.Zero) return;
                Add(label.transform, delay, .36f, progress => label.text = format(InterpolateMoney(Money.Zero, total, progress)));
            }

            public void Emphasize(Transform target, float delay)
            {
                var scale = target.localScale;
                Add(target, delay, .26f, progress =>
                    target.localScale = scale * (1 + .045f * Mathf.Sin(Mathf.PI * progress)));
            }

            public void Pop(Transform target, float delay = 0, float from = .85f)
            {
                var scale = target.localScale;
                Fade(target, delay, .18f, 0);
                Add(target, delay, .18f, p =>
                    target.localScale = scale * (Mathf.Lerp(from, 1, p) + .055f * Mathf.Sin(Mathf.PI * p)));
            }

            public void Slide(RectTransform target, float delay, Vector2 offset, float duration = .20f)
            {
                var position = target.anchoredPosition;
                Add(target, delay, duration, p => target.anchoredPosition = position + offset * (1 - p));
            }

            public void FillBar(Image bar, float delay, float from, float to, float duration = .4f)
            {
                Add(bar.transform, delay, duration, p =>
                {
                    float value = Mathf.Lerp(from, to, p);
                    if (bar.type == Image.Type.Filled) bar.fillAmount = value;
                    else bar.rectTransform.anchorMax = new Vector2(value, bar.rectTransform.anchorMax.y);
                });
            }

            public void CountNumber(Text label, double from, double to, Func<double, string> format, float delay = 0, float duration = .36f) =>
                Add(label.transform, delay, duration, p => label.text = format(from + (to - from) * p));

            public void Stamp(Transform target, float delay)
            {
                var scale = target.localScale;
                var position = target.localPosition;
                Fade(target, delay, .20f, 0);
                Add(target, delay, .20f, p =>
                {
                    target.localScale = scale * Mathf.Lerp(1.6f, 1, p);
                    target.localPosition = position - new Vector3(0, 2 * Mathf.Sin(Mathf.PI * p) * p, 0);
                });
            }

            public void Shake(RectTransform target, float delay, float amplitude = 3, float duration = .22f)
            {
                var at = target.anchoredPosition;
                Add(target, delay, duration, p => target.anchoredPosition = at + new Vector2(Mathf.Sin(p * 6 * Mathf.PI) * (1 - p) * amplitude, 0));
            }

            public void Bounce(RectTransform target, float delay, int beats, Vector2 distance, float duration)
            {
                var at = target.anchoredPosition;
                Add(target, delay, duration, p =>
                {
                    float beat = Mathf.Sin(p * beats * Mathf.PI);
                    float impulse = distance.y == 0 ? beat : Mathf.Abs(beat);
                    target.anchoredPosition = at + distance * (impulse * (1 - p));
                });
            }

            public void TypeLine(Text label, string text, float delay, float duration)
            {
                var elements = System.Globalization.StringInfo.ParseCombiningCharacters(text);
                Add(label.transform, delay, duration, progress =>
                {
                    int count = Mathf.Min(elements.Length, Mathf.FloorToInt(progress * elements.Length));
                    label.text = count == elements.Length ? text : text.Substring(0, elements[count]);
                }, linear: true);
            }

            public void At(Transform target, float delay, Action action, bool onSkip = true)
            {
                bool applied = false;
                Add(target, delay, .03f, progress =>
                {
                    if (applied || progress <= 0) return;
                    applied = true;
                    if (!_finishing || onSkip) action();
                });
            }

            public void Lerp(Image target, Color to, float delay = 0, float duration = .25f)
            {
                var from = target.color;
                Add(target.transform, delay, duration, p => target.color = Color.Lerp(from, to, p));
            }

            public void FinishAll()
            {
                _finishing = true;
                try
                {
                    foreach (var track in _tracks.OrderBy(track => track.Delay))
                        if (track.Target != null) track.Apply(1);
                }
                finally { _tracks.Clear(); _finishing = false; }
            }

            public void Add(Transform target, float delay, float duration, Action<float> apply, bool linear = false)
            {
                apply(0f);
                _tracks.Add((target, delay, duration, linear ? apply : progress => apply(EaseOut(progress))));
            }

            public IEnumerator Play()
            {
                var ordered = _tracks.OrderBy(track => track.Delay).ToArray();
                _tracks.Clear();
                _tracks.AddRange(ordered);
                float start = Time.unscaledTime;
                while (_tracks.Count > 0)
                {
                    float elapsed = Time.unscaledTime - start;
                    for (int i = 0; i < _tracks.Count;)
                    {
                        var track = _tracks[i];
                        if (track.Target == null)
                        {
                            _tracks.RemoveAt(i);
                            continue;
                        }
                        if (elapsed < track.Delay) break;
                        float progress = Mathf.Clamp01((elapsed - track.Delay) / track.Duration);
                        track.Apply(progress);
                        if (i >= _tracks.Count || _tracks[i].Apply != track.Apply) continue;
                        if (progress >= 1f) _tracks.RemoveAt(i);
                        else i++;
                    }
                    if (_tracks.Count > 0) yield return null;
                }
            }
        }
    }
}
