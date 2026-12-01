using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PCShopSell.Game.UI
{
    /// <summary>
    /// 界面动效的统一引擎：补间、弹簧、循环、粒子纸屑。
    /// 全部使用不受时间暂停影响的时钟，窗口打开时游戏时间被 Hold 也照常播放。
    /// 缩放一律按“倍数叠加”，所以和已有的 Emphasize / 按钮反馈叠在一起不会互相覆盖。
    /// 编辑器非运行状态（冒烟测试、截图）默认不播放，保证截图和测试结果稳定；
    /// 需要时把 <see cref="ForceEnabled"/> 置 true 并手动调用 <see cref="Tick"/>。
    /// </summary>
    public static class UiFx
    {
        public static bool ForceEnabled;
        public static bool Enabled => Application.isPlaying || ForceEnabled;

        private static float _clock, _trigger = -10, _tabTrigger = -10;
        public static float Clock => _clock;

        /// <summary>刚打开窗口或刚点了标签页的 0.45 秒内，新建的图表会从左到右画出来。</summary>
        public static bool Fresh => Enabled && _clock - _trigger < .45f;
        /// <summary>刚点了标签页的 0.25 秒内，新选中的标签会弹一下，内容淡入。</summary>
        public static bool RecentTab => Enabled && _clock - _tabTrigger < .25f;
        public static void MarkTrigger() => _trigger = _clock;
        public static void MarkTab() { _tabTrigger = _clock; _trigger = _clock; }

        // ---------- 缓动 ----------

        public static float OutCubic(float p) { p = 1 - Mathf.Clamp01(p); return 1 - p * p * p; }
        public static float OutBack(float p, float overshoot = 1.25f)
        {
            p = Mathf.Clamp01(p) - 1;
            return 1 + (overshoot + 1) * p * p * p + overshoot * p * p;
        }

        // ---------- 补间 ----------

        private sealed class Tween
        {
            public Object Owner;
            public float Delay, Duration, T;
            public Action<float> Apply;
            public Action Done;
        }

        private static readonly List<Tween> Tweens = new List<Tween>();
        private static readonly List<Tween> Buffer = new List<Tween>();
        private static readonly List<(Object Owner, Action<float> Apply, float Start)> Loops = new List<(Object, Action<float>, float)>();
        private static readonly List<PressFx> Presses = new List<PressFx>();
        private static readonly List<PressFx> PressBuffer = new List<PressFx>();

        /// <summary>owner 被销毁时补间自动丢弃；不启用动效时直接落到终态。</summary>
        public static void Run(Object owner, float duration, Action<float> apply, float delay = 0, Action done = null)
        {
            if (!Enabled || owner == null || duration <= 0)
            {
                apply(1);
                done?.Invoke();
                return;
            }
            EnsureDriver();
            Tweens.Add(new Tween { Owner = owner, Delay = delay, Duration = duration, Apply = apply, Done = done });
            apply(0);
        }

        public static void Loop(Object owner, Action<float> apply)
        {
            if (!Enabled || owner == null) return;
            EnsureDriver();
            Loops.Add((owner, apply, _clock));
        }

        public static void Tick(float dt)
        {
            dt = Mathf.Clamp(dt, 0, .1f);
            _clock += dt;
            if (Tweens.Count > 0)
            {
                Buffer.Clear();
                Buffer.AddRange(Tweens);
                foreach (var tween in Buffer)
                {
                    if (tween.Owner == null) { Tweens.Remove(tween); continue; }
                    tween.T += dt;
                    if (tween.T < tween.Delay) continue;
                    float p = Mathf.Clamp01((tween.T - tween.Delay) / tween.Duration);
                    tween.Apply(p);
                    if (p < 1) continue;
                    Tweens.Remove(tween);
                    tween.Done?.Invoke();
                }
            }
            for (int i = Loops.Count - 1; i >= 0; i--)
            {
                var loop = Loops[i];
                if (loop.Owner == null) { Loops.RemoveAt(i); continue; }
                loop.Apply(_clock - loop.Start);
            }
            if (Presses.Count > 0)
            {
                PressBuffer.Clear();
                PressBuffer.AddRange(Presses);
                foreach (var press in PressBuffer) press.Step(dt);
            }
        }

        // ---------- 驱动 ----------

        private sealed class Driver : MonoBehaviour
        {
            private void Update() => Tick(Time.unscaledDeltaTime);
        }

        private static Driver _driver;

        private static void EnsureDriver()
        {
            if (!Application.isPlaying || _driver != null) return;
            var go = new GameObject("UiFxDriver") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            _driver = go.AddComponent<Driver>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Tweens.Clear(); Loops.Clear(); Presses.Clear();
            _driver = null; _clock = 0; _trigger = _tabTrigger = -10;
        }

        // ---------- 缩放叠加 ----------

        internal static void Multiply(Transform t, ref Vector3 applied, Vector3 factor)
        {
            if (t == null) return;
            var s = t.localScale;
            t.localScale = new Vector3(
                s.x / Mathf.Max(.01f, applied.x) * factor.x,
                s.y / Mathf.Max(.01f, applied.y) * factor.y,
                s.z / Mathf.Max(.01f, applied.z) * factor.z);
            applied = factor;
        }

        /// <summary>先放大再回落，用于“确认到了”的轻微强调。</summary>
        public static void Pop(Transform target, float amount = .06f, float duration = .24f)
        {
            if (!Enabled || target == null) return;
            Vector3 applied = Vector3.one;
            Run(target, duration, p =>
            {
                float f = 1 + amount * Mathf.Sin(Mathf.PI * p) * (1 - .35f * p);
                Multiply(target, ref applied, new Vector3(f, f, 1));
            }, done: null);
        }

        /// <summary>从略小的尺寸弹到原大小。</summary>
        public static void PopIn(Transform target, float from = .94f, float duration = .22f, float delay = 0)
        {
            if (!Enabled || target == null) return;
            Vector3 applied = Vector3.one;
            Run(target, duration, p =>
            {
                float f = Mathf.LerpUnclamped(from, 1, OutBack(p, 1.1f));
                Multiply(target, ref applied, new Vector3(f, f, 1));
            }, delay);
        }

        public static void FadeIn(Transform target, float duration = .18f, float delay = 0, float from = 0)
        {
            if (!Enabled || target == null) return;
            var group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            float baseAlpha = group.alpha;
            Run(target, duration, p => group.alpha = baseAlpha * Mathf.Lerp(from, 1, OutCubic(p)), delay);
        }

        /// <summary>窗口刚打开：内容的前几项依次淡入并轻弹。</summary>
        public static void Stagger(Transform content, int max = 14, float step = .035f, float duration = .18f)
        {
            if (!Enabled || content == null) return;
            int shown = 0;
            for (int i = 0; i < content.childCount && shown < max; i++)
            {
                var child = content.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                // 已带 CanvasGroup 的子项自己在控制透明度（UiReveal 等），不去叠加。
                if (child.GetComponent<CanvasGroup>() != null) continue;
                float delay = shown * step;
                FadeIn(child, duration, delay);
                PopIn(child, .975f, duration + .04f, delay);
                shown++;
            }
        }

        /// <summary>左右轻微晃动，用于新任务出现。</summary>
        public static void Shake(Transform target, float degrees = 2.4f, float duration = .42f)
        {
            if (!Enabled || target == null) return;
            var start = target.localRotation;
            Run(target, duration, p =>
            {
                float angle = Mathf.Sin(p * Mathf.PI * 5) * degrees * (1 - p);
                target.localRotation = start * Quaternion.Euler(0, 0, angle);
            }, done: () => { if (target != null) target.localRotation = start; });
        }

        /// <summary>在按钮或卡片上盖一层同形状的颜色，渐渐散去。</summary>
        public static void FlashOverlay(Image source, Color color, float duration = .55f)
        {
            if (!Enabled || source == null) return;
            var overlay = Ui.Rect(source.transform, "FxFlash").gameObject.AddComponent<Image>();
            overlay.rectTransform.SetAsFirstSibling();
            overlay.color = color;
            overlay.sprite = source.sprite;
            overlay.type = source.type;
            overlay.raycastTarget = false;
            overlay.rectTransform.Fill();
            overlay.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Run(overlay, duration, p =>
            {
                var c = color;
                c.a = color.a * (1 - OutCubic(p));
                overlay.color = c;
            }, done: () => { if (overlay != null) Kill(overlay.gameObject); });
        }

        /// <summary>图表从左到右“画”出来：盖一块与底板同色的幕布，向右收起。</summary>
        public static void WipeIfFresh(RectTransform chart, float duration = .5f)
        {
            if (!Fresh || chart == null) return;
            var curtain = Ui.Rect(chart, "FxWipe").gameObject.AddComponent<Image>();
            curtain.color = Ui.SurfaceBehind(chart.transform);
            curtain.raycastTarget = false;
            curtain.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rect = curtain.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Run(curtain, duration, p =>
            {
                rect.SetAsLastSibling();
                rect.anchorMin = new Vector2(OutCubic(p), 0);
            }, .06f, () => { if (curtain != null) Kill(curtain.gameObject); });
        }

        /// <summary>图标上下轻轻漂浮，用在空状态上。</summary>
        public static void Float(RectTransform rect, float amplitude = 3f, float period = 2.6f)
        {
            if (!Enabled || rect == null) return;
            var origin = rect.anchoredPosition;
            Loop(rect, time => rect.anchoredPosition = origin + new Vector2(0, Mathf.Sin(time * Mathf.PI * 2 / period) * amplitude));
        }

        // ---------- 窗口 ----------

        public static void WindowOpen(Image shade, RectTransform panel, Transform content, bool fullScreen)
        {
            if (!Enabled || shade == null) return;
            MarkTrigger();
            var group = shade.GetComponent<CanvasGroup>();
            if (group == null) group = shade.gameObject.AddComponent<CanvasGroup>();
            Run(shade, .16f, p => group.alpha = OutCubic(p));
            if (!fullScreen && panel != null) PopIn(panel, .955f, .24f);
            Stagger(content);
        }

        public static void WindowClose(RectTransform root, RectTransform panel)
        {
            if (root == null) return;
            if (!Enabled || !root.gameObject.activeInHierarchy)
            {
                root.gameObject.SetActive(false);
                Kill(root.gameObject);
                return;
            }
            root.name = "Closing_" + root.name;
            // 退场的 0.1 秒里不再响应点击，也不再跑窗口自带的刷新脚本。
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                string ns = behaviour.GetType().Namespace ?? "";
                if (ns.StartsWith("PCShopSell", StringComparison.Ordinal)) behaviour.enabled = false;
            }
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            float from = group.alpha;
            Vector3 applied = Vector3.one;
            Run(root, .1f, p =>
            {
                group.alpha = from * (1 - p);
                if (panel != null && panel != root)
                {
                    float f = Mathf.Lerp(1, .985f, p);
                    Multiply(panel, ref applied, new Vector3(f, f, 1));
                }
            }, done: () => { if (root != null) { root.gameObject.SetActive(false); Kill(root.gameObject); } });
        }

        private static void Kill(GameObject go) => PCShopSell.Game.Kill.It(go);

        // ---------- 纸屑 ----------

        /// <summary>完成类事件的小礼花：纯色小纸片向上喷出再落下并淡出。</summary>
        public static void Confetti(RectTransform parent, Vector2 center, int count = 28)
        {
            if (!Enabled || parent == null) return;
            Color[] palette = { Ui.ButtonHot, Ui.ChromeGold, Ui.Good, Ui.PaperStock, Ui.ButtonDanger };
            for (int i = 0; i < count; i++)
            {
                var piece = Ui.Panel(parent, "FxConfetti", palette[i % palette.Length]);
                piece.raycastTarget = false;
                var rect = piece.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(UnityEngine.Random.Range(7f, 11f), UnityEngine.Random.Range(11f, 17f));
                rect.anchoredPosition = center;
                float angle = Mathf.Deg2Rad * UnityEngine.Random.Range(35f, 145f);
                float speed = UnityEngine.Random.Range(380f, 760f);
                var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                float spin = UnityEngine.Random.Range(-540f, 540f);
                float life = UnityEngine.Random.Range(1.1f, 1.7f);
                Run(piece, life, p =>
                {
                    float t = p * life;
                    rect.anchoredPosition = center + velocity * t + new Vector2(0, -900f * t * t * .5f);
                    rect.localRotation = Quaternion.Euler(0, 0, spin * t);
                    var c = piece.color;
                    c.a = 1 - Mathf.InverseLerp(.62f, 1, p);
                    piece.color = c;
                }, done: () => { if (piece != null) Kill(piece.gameObject); });
            }
        }

        // ---------- 按钮按下 / 悬停的弹簧 ----------

        /// <summary>悬停略放大，按下略缩小，松开带一点回弹。大按钮横向变化按比例收小，避免整行变形。</summary>
        internal sealed class PressFx
        {
            private readonly RectTransform _rect;
            private Vector3 _applied = Vector3.one;
            private float _offset, _velocity, _target;
            private bool _registered;

            public PressFx(Component owner) => _rect = owner.transform as RectTransform;

            public void SetTarget(float target)
            {
                _target = target;
                if (_registered || _rect == null) return;
                if (!Enabled) return;
                EnsureDriver();
                Presses.Add(this);
                _registered = true;
            }

            public void Step(float dt)
            {
                if (_rect == null) { Unregister(); return; }
                if (!_rect.gameObject.activeInHierarchy) { Reset(); return; }
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt / (1f / 120f)));
                float h = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    float acceleration = 520f * (_target - _offset) - 26f * _velocity;
                    _velocity += acceleration * h;
                    _offset += _velocity * h;
                }
                if (_target == 0 && Mathf.Abs(_offset) < .0006f && Mathf.Abs(_velocity) < .02f)
                {
                    Reset();
                    return;
                }
                float width = Mathf.Max(1, _rect.rect.width);
                float widthShare = Mathf.Clamp01(70f / width);
                Multiply(_rect, ref _applied, new Vector3(1 + _offset * widthShare, 1 + _offset, 1));
            }

            public void Reset()
            {
                if (_rect != null) Multiply(_rect, ref _applied, Vector3.one);
                _applied = Vector3.one;
                _offset = _velocity = _target = 0;
                Unregister();
            }

            private void Unregister()
            {
                if (!_registered) return;
                Presses.Remove(this);
                _registered = false;
            }
        }
    }
}
