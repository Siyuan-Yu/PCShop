using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>街坊小店界面共用的 uGUI 控件。</summary>
    public static partial class Ui
    {
        internal const int MinimumTextSize = 15;
        internal const int SecondaryTextSize = 16;
        internal const int BodyTextSize = 18;
        internal const int CompactButtonTextSize = 17;
        public static Color Gold => Accent;
        public static readonly Color PanelBg = Tone("EFECE6");
        public static readonly Color PanelBg2 = Tone("E2DED5");
        public static readonly Color Accent = Tone("79532B");
        public static readonly Color ButtonBg = Tone("F4EFE6");
        public static readonly Color ButtonHot = Tone("B8812A");
        public static readonly Color ButtonSecondary = Tone("7A7268");
        public static readonly Color ButtonDanger = Tone("B23A32");
        public static readonly Color PaperBorder = Tone("A99E8E");
        public static readonly Color HudPaperBorder = Tone("BDB4A8");
        public static readonly Color DisabledFill = Tone("DDD8CE");
        public static readonly Color DisabledInk = Tone("5E564D");
        public static readonly Color HudDisabledFill = Tone("5A544D");
        public static readonly Color StatusGreen = Tone("6F8B72");
        public static readonly Color Warn = Tone("934638");
        public static readonly Color Good = Tone("3F5F47");
        internal static Color ChangeColor(double change, double threshold = 0) =>
            change > threshold ? Good : change < -threshold ? Warn : Dim;
        public static readonly Color Dim = Tone("534C44");
        public static readonly Color TextColor = Tone("2F2C28");
        public static readonly Color Edge = Tone("BDB4A8");
        public static readonly Color WarningSurface = Tone("F1DFD8");
        internal static string Emphasize(string text, Color? color = null) =>
            $"<b><color=#{ColorUtility.ToHtmlStringRGB(color ?? Accent)}>{text}</color></b>";

        internal static string SecondaryText(string text, Color? ink = null) =>
            $"<size={SecondaryTextSize}><color=#{ColorUtility.ToHtmlStringRGB(ink ?? Dim)}>{text}</color></size>";

        private const string ReadingTag = @"(?<tag></?[a-zA-Z]+(?:=[^<>]+)?>)";
        private const string ReadingMoney = @"[¥￥]\s*\d+(?:[.,\u00A0\u202F]\d+)*";
        private const string SignedReadingMoney = @"(?<signedMoney>[+−-]" + ReadingMoney + ")";
        private static readonly Regex SignedMoneyHighlights = new Regex(ReadingTag + "|" + SignedReadingMoney);
        private static readonly Regex ReadingHighlights = new Regex(
            ReadingTag + "|" + SignedReadingMoney
            + @"|(?<up>往上走(?:一些)?|向上走(?:一些)?|看涨|上涨|上行|涨价|走高|回升|抬高报价|提价|涨了(?=\s*\d))"
            + @"|(?<down>往下走(?:一些)?|向下走(?:一些)?|看跌|下跌|下行|跌价|走低|回落|下降|降价|跌了(?=\s*\d))"
            + @"|(?<focus>"
            + string.Join("|", CityInvestments.All.Select(company => Regex.Escape(company.Name)))
            + @"|(?:硬件|电脑配件|服装|文创|模型手办|餐饮|零售|宠物用品|汽车|物流|地产|房地产|家具)行业"
            + @"|「[^「」<>\r\n]{1,18}」|" + ReadingMoney
            + @"|第\d+年\d+月\d+日(?:\s+[0-2]?\d:[0-5]\d)?"
            + @"|(?<!\d)[0-2]?\d:[0-5]\d"
            + @"|(?<![0-9.])\d+(?:\.\d+)?\s*(?:%|％|万元|元|千克|个游戏小时|游戏分钟|游戏小时|游戏日|小时|分钟|天|家店)"
            + @"|(?<![A-Za-z])(?:WASD|Esc)(?![A-Za-z])|(?<=按\s)F(?![A-Za-z]))");

        internal static string EmphasizeReading(string text, bool signedMoneyOnly = false)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (signedMoneyOnly && text.IndexOf('¥') < 0 && text.IndexOf('￥') < 0) return text;
            int styledDepth = 0;
            var highlights = signedMoneyOnly ? SignedMoneyHighlights : ReadingHighlights;
            return highlights.Replace(text, match =>
            {
                string value = match.Value;
                if (match.Groups["tag"].Success)
                {
                    if (value == "<b>" || value.StartsWith("<color=", System.StringComparison.Ordinal)) styledDepth++;
                    else if ((value == "</b>" || value == "</color>") && styledDepth > 0) styledDepth--;
                    return value;
                }
                if (styledDepth > 0) return value;
                if (match.Groups["signedMoney"].Success)
                    return Emphasize(value, value[0] == '+' ? Good : Warn);
                Color color = match.Groups["up"].Success ? Good : match.Groups["down"].Success ? Warn : Accent;
                return Emphasize(value, color);
            });
        }

        private static Color Tone(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
        private static Sprite _roundedPlate, _windowPlate, _titlePlate, _pillPlate;
        private static Sprite RoundedPlate => _roundedPlate ??= BuildPlate(10, true);

        private static Sprite BuildPlate(int radius, bool edge, bool topOnly = false)
        {
            int n = radius * 2 + 4;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
                { name = "Neighborhood UI panel", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + .5f - n / 2f) - (n / 2f - radius), 0);
                float dy = topOnly ? Mathf.Max(y + .5f - n + radius, 0)
                    : Mathf.Max(Mathf.Abs(y + .5f - n / 2f) - (n / 2f - radius), 0);
                float inside = Mathf.Min(Mathf.Min(x + .5f, n - x - .5f), Mathf.Min(y + .5f, n - y - .5f));
                inside = Mathf.Min(inside, radius - Mathf.Sqrt(dx * dx + dy * dy));
                byte alpha = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(inside + .35f));
                byte shade = edge ? (byte)Mathf.RoundToInt(Mathf.Lerp(224, 255, Mathf.Clamp01(inside - .35f))) : (byte)255;
                pixels[y * n + x] = new Color32(shade, shade, shade, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * .5f,
                100, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        }

        private static Font _font;
        public static void InvalidateFont() => _font = null;
        public static Font BundledFont(GameLanguage language)
        {
            // The Japanese face has proportional Latin quotation marks and retains CJK coverage.
            string resource = language is GameLanguage.Japanese or GameLanguage.English or GameLanguage.Spanish
                or GameLanguage.BrazilianPortuguese or GameLanguage.French
                ? "Fonts/NotoSansCJKjp-Regular"
                : "Fonts/NotoSansCJKsc-Regular";
            return Resources.Load<Font>(resource);
        }

        public static Font Font => _font != null ? _font : _font = BundledFont(MenuLocalization.Current);

        public static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Anchor(this RectTransform rt, float minX, float minY, float maxX, float maxY,
            float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Fill(this RectTransform rt, float pad = 0) => rt.Anchor(0, 0, 1, 1, pad, pad, pad, pad);

        public static Image Panel(Transform parent, string name, Color color)
        {
            RectTransform rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            SkinSurface(img, name, color);
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 20, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            RectTransform rt = Rect(parent, "Text");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = Mathf.Max(MinimumTextSize, size);
            t.alignment = align;
            t.color = ReadableInk(color ?? TextColor, SurfaceBehind(parent));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, int size = 18, Color? bg = null,
            bool interactable = true)
        {
            size = Mathf.Max(CompactButtonTextSize, size);
            Image img = Panel(parent, "Button", bg ?? ButtonBg);
            var b = img.gameObject.AddComponent<FlatStyledButton>();
            b.targetGraphic = img;
            SteadyButtonFeedback(b);
            if (onClick != null)
            {
                if(text=="+"||text=="−"||text=="-")
                {
                    var hold=b.gameObject.AddComponent<HoldRepeat>();
                    hold.Max=int.MaxValue;hold.Commit=n=>onClick();
                    b.onClick.AddListener(hold.ClickOnce);
                }
                else b.onClick.AddListener(() => onClick());
            }
            Text t = Label(img.transform, text, size, TextAnchor.MiddleCenter);
            int inset = SymbolCaption(text) ? 8 : 14;
            int vertical = text != null && text.IndexOf('\n') >= 0 ? 6 : 4;
            t.rectTransform.Anchor(0, 0, 1, 1, inset, vertical, inset, vertical);
            b.SetCaption(t, bg ?? ButtonBg);
            b.interactable = interactable;
            return b;
        }

        private static bool SymbolCaption(string text) => text is "×" or "▾" or "▸" or "?" or "+" or "−" or "-" or "…" or "‹" or "›";

        internal static Button FitButtonWidth(Button button, float height)
        {
            var caption = button.GetComponentInChildren<Text>();
            var rect = caption.rectTransform;
            float padding = rect.offsetMin.x - rect.offsetMax.x;
            return Size(button, Mathf.Ceil(caption.preferredWidth) + padding + 8, height);
        }

        internal static void SteadyButtonFeedback(Selectable button)
        {
            var colors = button.colors;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            colors.selectedColor = new Color(.95f, .95f, .95f);
            colors.pressedColor = new Color(.89f, .89f, .89f);
            colors.disabledColor = Color.white;
            // Hover/press tint eases over a few frames; the scale spring lives in FlatStyledButton.
            colors.fadeDuration = .06f;
            button.colors = colors;
        }

        public static Text Notice(Transform parent, string message, int size = 18)
        {
            var panel = Panel(parent, "Notice", WarningSurface);
            var row = VList(panel.rectTransform, 0, 9);
            row.padding.left = 14;
            var rail = Panel(panel.transform, "WarningRail", Warn);
            rail.rectTransform.Anchor(0, 0, 0, 1, 0, 4, -4, 4);
            rail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rail.raycastTarget = false;
            var label = Label(panel.transform, message, size, TextAnchor.MiddleLeft, Warn);
            label.fontStyle = FontStyle.Bold;
            return label;
        }

        public static InputField TextInput(Transform parent, string value, string placeholder, Action<string> commit)
        {
            var bg = Panel(parent, "Input", PanelBg2);
            var input = bg.gameObject.AddComponent<InputField>();
            var label = Label(bg.transform, "", BodyTextSize, TextAnchor.MiddleLeft);
            label.rectTransform.Anchor(0, 0, 1, 1, 8, 4, 8, 4);
            var hint = Label(bg.transform, placeholder, SecondaryTextSize, TextAnchor.MiddleLeft, Dim);
            hint.rectTransform.Anchor(0, 0, 1, 1, 8, 4, 8, 4);
            input.textComponent = label;
            input.placeholder = hint;
            input.targetGraphic = bg;
            input.text = value ?? "";
            if (commit != null)
                input.onEndEdit.AddListener(text => { if (text != value) commit(text); });
            return input;
        }

        /// <summary>Finite choices without invoking a keyboard. The native list supports scroll and touch.</summary>
        public static ChoiceDropdown Choice(Transform parent, IEnumerable<string> options, int selected, Action<int> choose,
            bool opensUp = false, Color? bg = null, bool fitOptions = false, bool fitWidth = false)
        {
            const float optionHeight = 38;
            const float captionLeft = 14, captionRight = 34, itemPadding = 10;
            var labels = new List<string>(options);
            var face=Panel(parent,"Choice",PanelBg2);
            if (bg.HasValue)
            {
                bool dark = Dark(SurfaceBehind(parent));
                face.color = ControlFill(bg.Value, dark);
                FlatBorder(face, SurfaceEdge(face.color, "Choice"));
            }
            var dropdown=face.gameObject.AddComponent<ChoiceDropdown>();dropdown.targetGraphic=face;
            var caption=Label(face.transform,"",BodyTextSize,TextAnchor.MiddleLeft);caption.rectTransform.Anchor(0,0,1,1,captionLeft,4,captionRight,4);caption.raycastTarget=false;
            var arrow=Label(face.transform,opensUp ? "▴" : "▾",18,TextAnchor.MiddleRight);arrow.name="ChoiceArrow";arrow.rectTransform.Anchor(0,0,1,1,4,6,14,6);arrow.raycastTarget=false;
            var template=FlatPanel(face.transform,"Template",PanelBg2,FlatWellEdge).rectTransform;
            float anchorY = opensUp ? 1 : 0;
            template.anchorMin=new Vector2(0,anchorY);template.anchorMax=new Vector2(1,anchorY);template.pivot=new Vector2(.5f,1-anchorY);
            template.anchoredPosition=Vector2.zero;template.sizeDelta=new Vector2(0,fitOptions ? labels.Count * optionHeight : 220);
            var viewport=Panel(template,"Viewport",PanelBg2).rectTransform;viewport.Fill();viewport.gameObject.AddComponent<RectMask2D>();
            var content=Rect(viewport,"Content");content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,optionHeight);
            var item=FlatPanel(content,"Item",ButtonBg,FlatButtonEdge);item.rectTransform.anchorMin=new Vector2(0,.5f);item.rectTransform.anchorMax=new Vector2(1,.5f);item.rectTransform.sizeDelta=new Vector2(0,optionHeight);
            var toggle=item.gameObject.AddComponent<Toggle>();toggle.targetGraphic=item;
            var mark=Panel(item.transform,"Selected",SelectionEdge);
            mark.sprite=SelectionFrame;mark.type=Image.Type.Sliced;mark.raycastTarget=false;
            mark.rectTransform.Fill(1);toggle.graphic=mark;
            var itemText=Label(item.transform,"",BodyTextSize,TextAnchor.MiddleLeft);itemText.rectTransform.Anchor(0,0,1,1,itemPadding,4,itemPadding,4);itemText.raycastTarget=false;
            if (!fitOptions) AddVerticalScroll(template, viewport, content, optionHeight);
            dropdown.template=template;dropdown.captionText=caption;dropdown.itemText=itemText;
            dropdown.AddOptions(labels);dropdown.SetValueWithoutNotify(Mathf.Clamp(selected,0,Math.Max(0,dropdown.options.Count-1)));dropdown.RefreshShownValue();
            template.gameObject.SetActive(false);
            if (fitWidth)
            {
                var settings = itemText.GetGenerationSettings(Vector2.zero);
                float longestOption = 0;
                foreach (string label in labels)
                {
                    float width = itemText.cachedTextGeneratorForLayout.GetPreferredWidth(label, settings) / itemText.pixelsPerUnit;
                    longestOption = Mathf.Max(longestOption, width);
                }
                float scrollbarGutter = -viewport.offsetMax.x;
                float listWidth = Mathf.Ceil(longestOption) + 2 * itemPadding + scrollbarGutter + 4;
                ResizeChoice();
                dropdown.onValueChanged.AddListener(_ => ResizeChoice());

                void ResizeChoice()
                {
                    float width = Mathf.Max(100, Mathf.Ceil(caption.preferredWidth) + captionLeft + captionRight + 4);
                    Size(dropdown, width);
                    template.offsetMax = new Vector2(Mathf.Max(0, listWidth - width), template.offsetMax.y);
                }
            }
            dropdown.onValueChanged.AddListener(value => choose(value));
            return dropdown;
        }

        /// <summary>给任意界面元素挂鼠标悬停说明（悬停约半秒后在鼠标旁边弹出）。文字每次悬停时现取，所以能显示当前状态。</summary>
        public static T Tip<T>(this T c, Func<string> text) where T : Component
        {
            if (c == null) return c;
            Graphic g = c.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var t = c.GetComponent<TipTarget>() ?? c.gameObject.AddComponent<TipTarget>();
            t.Text = text;
            return c;
        }

        public static T Tip<T>(this T c, string text) where T : Component => c.Tip(() => text);

        internal static T FullAmountTip<T>(this T control, Money amount) where T : Component =>
            GameText.UsesCompactAmount(amount) ? control.Tip(() => GameText.Amount(amount)) : control;

        public static VerticalLayoutGroup VList(RectTransform rt, float spacing = 6, int pad = 10, bool expandHeight = false)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = expandHeight;
            return v;
        }

        public static RectTransform Row(Transform parent, float height, float spacing = 6)
        {
            RectTransform rt = Rect(parent, "Row");
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleLeft;
            Size(rt, -1, height).GetComponent<LayoutElement>().flexibleHeight = 0;
            return rt;
        }

        public static T Size<T>(T c, float width = -1, float height = -1, float flexWidth = -1) where T : Component
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (c is Button button)
            {
                var caption = button.GetComponentInChildren<Text>();
                bool icon = SymbolCaption(caption?.text);
                if (width > 0)
                {
                    width = Mathf.Max(width, icon ? 36 : 44);
                    if (button is FlatStyledButton && caption != null)
                        FitSingleLineInsets(caption, width, icon ? 8 : 14);
                }
                if (height > 0) height = Mathf.Max(height, 36);
            }
            if (width >= 0) le.preferredWidth = width;
            if (height >= 0)
            {
                le.preferredHeight = height;
                le.minHeight = height;
            }
            if (flexWidth >= 0) le.flexibleWidth = flexWidth;
            return c;
        }

        private static void FitSingleLineInsets(Text caption, float width, int defaultInset)
        {
            string text = caption.text;
            if (string.IsNullOrEmpty(text) || width >= (text.Length + 1) * caption.fontSize + 2 * defaultInset
                || text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0 || text.IndexOf('<') >= 0) return;
            var rect = caption.rectTransform;
            if (rect.anchorMin.x != 0 || rect.anchorMax.x != 1 || rect.offsetMin.x != defaultInset || rect.offsetMax.x != -defaultInset) return;
            float inset = Mathf.Floor((width - caption.preferredWidth - 2) / 2);
            if (inset < 2 || inset >= defaultInset) return;
            rect.offsetMin = new Vector2(inset, rect.offsetMin.y);
            rect.offsetMax = new Vector2(-inset, rect.offsetMax.y);
        }

        /// <summary>带竖向滚动的列表，返回放内容的容器（自动撑高）。</summary>
        /// <summary>记下 root 里每个滚动列表滚到哪了（重建前调用）。</summary>
        public static List<Vector2> SaveScroll(Transform root)
        {
            var l = new List<Vector2>();
            foreach (ScrollRect sr in root.GetComponentsInChildren<ScrollRect>())
                l.Add(sr.content != null ? sr.content.anchoredPosition : Vector2.zero);
            return l;
        }

        /// <summary>重建后把滚动列表按顺序滚回原来的位置，买东西时列表不会跳回顶上。</summary>
        public static void RestoreScroll(RectTransform layoutRoot, Transform root, List<Vector2> saved)
        {
            if (saved == null || saved.Count == 0) return;
            ScrollRect[] now = root.GetComponentsInChildren<ScrollRect>();
            if (now.Length == 0) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
            for (int i = 0; i < now.Length && i < saved.Count; i++)
            {
                if (now[i].content == null || !now[i].vertical) continue;
                now[i].StopMovement();
                now[i].content.anchoredPosition = saved[i];
            }
        }

        public static RectTransform Scroll(Transform parent, float height = -1, bool autoSize = true)
        {
            Image bg = Panel(parent, "Scroll", Color.clear);
            if (height >= 0) Size(bg, -1, height);
            RectTransform viewport = Rect(bg.transform, "Viewport").Fill();
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            if (autoSize)
            {
                VList(content, 4, 6);
                var fit = content.gameObject.AddComponent<ContentSizeFitter>();
                fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            AddVerticalScroll(bg.rectTransform, viewport, content, 30);
            return content;
        }

        private static void AddVerticalScroll(RectTransform frame, RectTransform viewport, RectTransform content, float sensitivity)
        {
            const float scrollbarWidth = 10f;
            // A fixed gutter keeps controls clear of the scrollbar without reflowing the list as it changes.
            viewport.offsetMax = new Vector2(-scrollbarWidth - 4, viewport.offsetMax.y);

            var track = Panel(frame, "VerticalScrollbar", FlatBand);
            track.rectTransform.Anchor(1, 0, 1, 1, -scrollbarWidth - 2, 2, 2, 2);
            var slidingArea = Rect(track.transform, "SlidingArea").Fill(2);
            slidingArea.gameObject.AddComponent<RectMask2D>();
            var handle = Panel(slidingArea, "Handle", Tone("908C7D"));
            // Scrollbar drives anchors but leaves offsets unchanged.
            handle.rectTransform.Fill();
            handle.raycastTarget = false;

            var scrollbar = track.gameObject.AddComponent<ListScrollbar>();
            scrollbar.targetGraphic = handle;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            var scroll = frame.gameObject.AddComponent<VerticalListScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = sensitivity;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        public static Slider Slider(Transform parent, float min, float max, float value, Action<float> onChange)
            => Slider<Slider>(parent, min, max, value, onChange);

        internal static T Slider<T>(Transform parent, float min, float max, float value, Action<float> onChange,
            bool wholeNumbers = false) where T : Slider
        {
            RectTransform rt = Rect(parent, "Slider");
            Size(rt, -1, 28, 1);
            Image bg = Panel(rt, "Bg", PanelBg2);
            bg.rectTransform.Anchor(0, 0.35f, 1, 0.65f);
            RectTransform fillArea = Rect(rt, "FillArea").Anchor(0, 0.35f, 1, 0.65f, 8, 0, 8, 0);
            Image fill = Panel(fillArea, "Fill", ButtonHot);
            fill.rectTransform.Fill();
            RectTransform handleArea = Rect(rt, "HandleArea").Anchor(0, 0, 1, 1, 8, 0, 8, 0);
            Image handle = Panel(handleArea, "Handle", ChromeButton);
            Round(handle);
            handle.rectTransform.sizeDelta = new Vector2(18, 0);
            var s = rt.gameObject.AddComponent<T>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = min;
            s.maxValue = max;
            s.wholeNumbers = wholeNumbers;
            s.value = value;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        /// <summary>横向进度条（0~1）。</summary>
        public static Image Bar(Transform parent, float value, Color color, float width = 120, float height = 12)
        {
            Image bg = Panel(parent, "Bar", Edge);
            Size(bg, width, height);
            Image fill = Panel(bg.transform, "Fill", color);
            Round(bg);
            Round(fill);
            fill.rectTransform.Anchor(0, 0, Mathf.Clamp01(value), 1);
            return fill;
        }

        // 货架容量、活动进度和蓄力共用同一套轨道、圆角与描边。
        public static Image CapacityBar(Transform parent, float value, Color color, float width, float height)
        {
            var fill = Bar(parent, value, color, width, height);
            var track = fill.transform.parent.GetComponent<Image>();
            track.color = new Color32(238, 227, 210, 255);
            FlatBorder(track, new Color32(177, 158, 132, 255), .6f);
            return fill;
        }

        // Fixed-position HUDs share the same skin as layout-driven inventory rows.
        public static RectTransform Meter(Transform parent, string name, Color color, out Image fill)
        {
            fill = CapacityBar(parent, 0, color, 0, 0);
            var rail = (RectTransform)fill.transform.parent;
            rail.name = name;
            rail.GetComponent<Image>().raycastTarget = fill.raycastTarget = false;
            return rail;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Kill.It(c);
            }
        }

        public static string Hm(int minuteOfDay) => $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";

        public static string WeekdayName(PCShopSell.Core.Time.GameWeekday d)
        {
            string[] n = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
            return n[(int)d];
        }
    }
    internal sealed class VerticalListScrollRect : ScrollRect
    {
        public override void OnScroll(PointerEventData eventData)
        {
            // Short child lists should not consume wheel input meant for their parent.
            if (viewport != null && content != null && content.rect.height <= viewport.rect.height + .5f)
            {
                if (transform.parent != null)
                    ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, eventData, ExecuteEvents.scrollHandler);
                return;
            }
            base.OnScroll(eventData);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            var scrollbar = verticalScrollbar;
            if (scrollbar == null || viewport == null || content == null) return;
            bool needed = vertical && viewport.rect.height > 0 && content.rect.height > viewport.rect.height + .01f;
            if (scrollbar.gameObject.activeSelf != needed) scrollbar.gameObject.SetActive(needed);
            if (!needed) return;
            var area = (RectTransform)scrollbar.handleRect.parent;
            // A proportional thumb can become almost invisible on long lists such as the purchase catalog.
            float minimumSize = Mathf.Min(0.65f, 24f / Mathf.Max(1f, area.rect.height));
            if (scrollbar.size < minimumSize) scrollbar.size = minimumSize;
        }
    }

    internal sealed class ListScrollbar : Scrollbar
    {
        private static ListScrollbar _pressed;

        public static bool PressedInside(Transform root) => _pressed != null && _pressed.transform.IsChildOf(root);

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable()) _pressed = this;
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (eventData.button == PointerEventData.InputButton.Left && _pressed == this) _pressed = null;
        }

        protected override void OnDisable()
        {
            if (_pressed == this) _pressed = null;
            base.OnDisable();
        }
    }

    public sealed class ChoiceDropdown : Dropdown
    {
        public static int CancelFrame = -1;
        internal Func<int, string> OptionBlocker { get; set; }
        internal Func<int, bool> OptionHeader { get; set; }
        public bool IsChoiceOpen => transform.Find("Dropdown List")!=null;
        internal static bool OpenInside(Transform root)
        {
            foreach (var choice in root.GetComponentsInChildren<ChoiceDropdown>())
                if (choice.IsChoiceOpen) return true;
            return false;
        }
        public override void OnPointerClick(PointerEventData e) { base.OnPointerClick(e);FocusCurrent(); }
        public override void OnSubmit(BaseEventData e) { base.OnSubmit(e);FocusCurrent(); }
        public override void OnCancel(BaseEventData e) { base.OnCancel(e);CancelFrame=Time.frameCount; }
        private void FocusCurrent()
        {
            RefreshOptionAvailability();
            var list=transform.Find("Dropdown List");var scroll=list==null?null:list.GetComponent<ScrollRect>();
            if(scroll==null)return;
            Canvas.ForceUpdateCanvases();scroll.StopMovement();scroll.verticalNormalizedPosition=options.Count<=1?1:1-value/(float)(options.Count-1);
        }
        internal void RefreshOptionAvailability()
        {
            if (OptionBlocker == null || transform.Find("Dropdown List") is not Transform list) return;
            var items = list.GetComponentsInChildren<DropdownItem>();
            Toggle first = null, previous = null;
            for (int index = 0; index < items.Length; index++)
            {
                var item = items[index];
                var toggle = item.toggle;
                bool header = OptionHeader?.Invoke(index) == true;
                string blocker = header ? null : OptionBlocker(index);
                bool available = !header && blocker == null;
                var colors = toggle.colors;
                colors.disabledColor = Color.white;
                toggle.colors = colors;
                toggle.interactable = available;
                item.text.color = header ? Ui.Accent : available ? itemText.color : Ui.DisabledInk;
                if (item.image != null) item.image.color = new Color(1, 1, 1, available ? 1 : .4f);
                item.text.fontStyle = header ? FontStyle.Bold : itemText.fontStyle;
                if (toggle.targetGraphic != null)
                {
                    toggle.targetGraphic.color = header ? Ui.FlatBand : available ? Ui.ButtonBg : Ui.DisabledFill;
                    if (toggle.TryGetComponent<Outline>(out var border)) border.enabled = available;
                }
                toggle.Tip(blocker);
                if (toggle.graphic != null) toggle.graphic.color = available ? Ui.SelectionEdge : Ui.Edge;
                toggle.navigation = new Navigation { mode = available ? Navigation.Mode.Explicit : Navigation.Mode.None,
                    selectOnUp = available ? previous : null, selectOnLeft = available ? previous : null };
                if (!available) continue;
                first ??= toggle;
                if (previous != null)
                {
                    var navigation = previous.navigation;
                    navigation.selectOnDown = navigation.selectOnRight = toggle;
                    previous.navigation = navigation;
                }
                previous = toggle;
            }
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(list)
                && selected.TryGetComponent<Toggle>(out var focused) && !focused.IsInteractable())
                events.SetSelectedGameObject(first != null ? first.gameObject : gameObject);
        }
        public bool CloseChoice()
        {
            if(!IsChoiceOpen)return false;
            Hide();CancelFrame=Time.frameCount;return true;
        }
    }
}
