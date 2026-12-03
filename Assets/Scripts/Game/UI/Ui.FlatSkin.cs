using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>街坊小店的米灰窗口、深色常驻栏与共用材质。</summary>
    public static partial class Ui
    {
        public static Color FlatWindow => PanelBg;
        public static Color FlatCard => PanelBg2;
        public static Color FlatButton => ButtonBg;
        public static Color FlatHeader => PanelBg2;
        public static Color FlatInk => TextColor;
        public static Color FlatUp => Good;
        public static Color FlatDown => Warn;
        public static readonly Color FlatCardEdge = Tone("C2B8AB");
        public static readonly Color FlatButtonEdge = Tone("B2A696");
        public static readonly Color FlatHotEdge = Tone("8A6120");
        public static readonly Color FlatWell = Tone("F7F3EC");
        public static readonly Color FlatWellEdge = Tone("ACA194");
        public static readonly Color FlatBand = Tone("E8E2D8");
        public static readonly Color FlatRow = Tone("E5EBDD");
        public static readonly Color SelectionSurface = Tone("EDD298");
        public static readonly Color SelectionEdge = Tone("956229");
        private static readonly Color SelectionUnderlineInk = Tone("88602C");
        private static readonly Color AmberSelectionUnderlineInk = Tone("FFF1C9");
        internal static readonly Color PaperStock = Tone("FCF8EE");
        internal static readonly Color NoteStock = Tone("F9F3E2");
        internal static readonly Color Clipboard = Tone("A79A86");
        internal static readonly Color WoodBoard = Tone("B7AA97");
        internal static readonly Color WoodBack = Tone("DDD3C4");
        internal static readonly Color ShelfChannel = Tone("858479");
        public static readonly Color Chrome = Tone("3A3733");
        public static readonly Color ChromeWell = Tone("2B2825");
        public static readonly Color ChromeButton = Tone("4B443D");
        public static readonly Color ChromeEdge = Tone("7A7268");
        public static readonly Color ChromeInk = Tone("FFF8EA");
        public static readonly Color ChromeDim = Tone("D6CCBF");
        public static readonly Color ChromeGold = Tone("E0BB73");
        public static readonly Color ChromeGood = Tone("B7D3A8");
        public static readonly Color ChromeWarn = Tone("F3AA93");
        internal static readonly Color AmberInk = Tone("241810");
        internal static readonly Color HudTile = Tone("EDE4D5");
        public static readonly Color SuccessSurface = Tone("E3ECDE");
        public static readonly Color PendingSurface = Tone("EEE3CA");
        public static readonly Color InfoInk = Tone("4B6474");
        public static readonly Color InfoSurface = Tone("E1E8EB");
        public static readonly Color WorldShade = Tone("26221E7A");

        public static Color SelectedButton(bool selected) => selected ? FlatRow : ButtonBg;
        internal static Color TabFill(bool selected) => SelectedButton(selected);

        internal static Button[] Segmented(Transform parent, string[] labels, int selectedIndex,
            System.Action<int> onSelect, UiIcon[] icons = null, int height = 44)
        {
            var row = Row(parent, height, 8);
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                bool selected = i == selectedIndex;
                var button = Size(Button(row, labels[i], () => onSelect(index), icons == null ? 20 : 22,
                    selected ? Chrome : ButtonBg), 0, height, 1);
                buttons[i] = button;
                var label = button.GetComponentInChildren<Text>();
                UseCaptionWeight(button, FontStyle.Bold);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = label.fontSize;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                if (icons != null) ButtonArtwork(button, icons[i], size: 34, centered: true);
                if (!selected)
                {
                    FlatBorder(button.image, FlatCardEdge, .75f);
                    continue;
                }
                UseCaptionInk(button, ChromeInk);
                var underline = Panel(button.transform, "SegmentSelectionLine", ChromeGold);
                underline.raycastTarget = false;
                underline.rectTransform.Anchor(0, 0, 1, 0, 10, 2, 10, -6);
                Round(underline);
            }
            return buttons;
        }

        internal static Button SelectedRow(Transform parent, string caption, string status, Color statusColor,
            Sprite icon, bool selected, System.Action onSelect)
        {
            var highlight = Tone("F5EACC");
            var plate = FlatPanel(parent, "SelectableRow", selected ? highlight : ButtonBg,
                selected ? ButtonHot : FlatCardEdge);
            Size(plate, -1, 68);
            if (selected) FlatBorder(plate, ButtonHot, 3);
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            SteadyButtonFeedback(button);
            button.onClick.AddListener(() => onSelect());
            if (selected)
            {
                var stripe = Panel(plate.transform, "SelectedRowStripe", ButtonHot);
                stripe.raycastTarget = false;
                stripe.rectTransform.Anchor(0, 0, 0, 1, 2, 7, -10, 7);
                Round(stripe);
            }
            var artwork = Panel(plate.transform, "PropertyIcon", Color.white);
            artwork.sprite = icon;
            artwork.preserveAspect = true;
            artwork.enabled = icon != null;
            artwork.raycastTarget = false;
            artwork.rectTransform.Anchor(0, .5f, 0, .5f, 20, -23, -66, -23);
            var content = Row(plate.transform, 48, 12).Anchor(0, .5f, 1, .5f, 78, -24, selected ? 160 : 16, -24);
            content.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var name = Label(content, caption, 22);
            name.fontStyle = FontStyle.Bold;
            Size(name, Mathf.Clamp(name.preferredWidth + 6, 60, 560), 48);
            var chip = Panel(content, "PropertyStatus", statusColor);
            chip.raycastTarget = false;
            Round(chip);
            var state = Label(chip.transform, status, 15, TextAnchor.MiddleCenter, Color.white);
            Size(chip, Mathf.Min(218, state.preferredWidth + 20), 26);
            state.rectTransform.Fill(3);
            if (selected)
                Label(plate.transform, GameText.Translate("已选中 ›"), 18, TextAnchor.MiddleRight, Accent)
                    .rectTransform.Anchor(1, 0, 1, 1, -154, 0, 18, 0);
            return button;
        }

        public static Button Tab(Transform parent, string title, System.Action select, bool selected, float width = 124)
        {
            if (parent.TryGetComponent<HorizontalLayoutGroup>(out _) && parent.TryGetComponent<LayoutElement>(out var row)
                && row.preferredHeight >= 0 && row.preferredHeight < 40)
                Size(row, height: 40);
            return Size(StyleTab(Button(parent, title, select, 19, TabFill(selected))), width, 40, 0);
        }

        internal static Button StyleTab(Button button)
        {
            button.image.sprite = _pillPlate ??= BuildPlate(23, true);
            button.image.type = Image.Type.Sliced;
            return button;
        }

        public static void SetButtonFill(Button button, Color fill, bool amberSelected = false)
        {
            if (button is FlatStyledButton styled)
                styled.ApplyFill(fill, amberSelected);
        }

        internal static void DisableButtonScaleFeedback(Button button)
        {
            if (button is FlatStyledButton styled) styled.AnimateScaleFeedback = false;
        }

        internal static void SetButtonPlate(Button button, Sprite normal, Sprite disabled)
        {
            if (button is FlatStyledButton styled) styled.SetPlate(normal, disabled);
        }

        internal static Color SurfaceBehind(Transform parent)
        {
            for (var node = parent; node != null; node = node.parent)
            {
                if (node.TryGetComponent<Image>(out var image) && image.color.a >= .58f)
                    return image.color;
            }
            return PanelBg;
        }

        private static bool Dark(Color color) => color.r * .2126f + color.g * .7152f + color.b * .0722f < .43f;

        internal static Color ReadableInk(Color ink, Color surface)
        {
            if (surface == ButtonHot && (ink == TextColor || ink == Dim)) return AmberInk;
            if (IsActionSurface(surface) && (ink == TextColor || ink == Dim)) return Color.white;
            if (surface == StatusGreen && (ink == TextColor || ink == Dim)) return Tone("201C18");
            if (!Dark(surface)) return ink;
            if (ink == TextColor) return ChromeInk;
            if (ink == Dim) return ChromeDim;
            if (ink == Accent) return ChromeGold;
            if (ink == Good) return ChromeGood;
            if (ink == Warn) return ChromeWarn;
            return ink;
        }

        private static bool IsActionSurface(Color surface) =>
            surface == ButtonHot || surface == ButtonSecondary || surface == ButtonDanger;

        private static Color ControlFill(Color color, bool dark)
        {
            if (color == Accent) return ButtonHot;
            if (color == Warn) return dark ? Warn : WarningSurface;
            if (!dark) return color;
            if (color == ButtonBg || color == PanelBg2) return ChromeButton;
            if (color == FlatWell) return ChromeWell;
            if (color == FlatRow) return Tone("50634F");
            return color;
        }

        private static bool PlateColor(Color color) => color == PanelBg || color == PanelBg2 || color == FlatBand
            || color == Chrome || color == ChromeWell || color == ChromeButton || color == WarningSurface
            || color == PendingSurface || color == SuccessSurface || color == InfoSurface;

        private static void SkinSurface(Image image, string name, Color color)
        {
            if (name == "TitleBar" || name.StartsWith("Window_", System.StringComparison.Ordinal)) return;
            if (name == "Choice" || name == "Input")
                image.color = ControlFill(FlatWell, Dark(SurfaceBehind(image.transform.parent)));
            if (name == "Button" || name == "Choice" || name == "Input" || name == "Panel"
                || name == "Portrait" || name == "Toast" || name == "Bubble" || PlateColor(color))
            {
                Round(image);
                if (name == "TopBar" || name == "BottomBar") FlatBorder(image, ChromeEdge);
            }
        }

        internal static void Round(Image image)
        {
            image.sprite = RoundedPlate;
            image.type = Image.Type.Sliced;
        }

        internal static void Capsule(Image image)
        {
            image.sprite = _pillPlate ??= BuildPlate(23, true);
            image.type = Image.Type.Sliced;
        }

        internal static void StyleWindow(Image frame, Image header)
        {
            if (frame != null)
            {
                frame.sprite = _windowPlate ??= BuildPlate(14, true);
                frame.type = Image.Type.Sliced;
                SurfaceShadow(frame, -6, .30f);
            }
            if (header != null && frame != null)
            {
                header.sprite = _titlePlate ??= BuildPlate(14, false, topOnly: true);
                header.type = Image.Type.Sliced;
            }
        }

        private static void SurfaceShadow(Image image, float offset, float opacity)
        {
            var shadow = image.GetComponent<Shadow>() ?? image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.149f, .133f, .118f, opacity);
            shadow.effectDistance = new Vector2(0, offset);
        }

        internal static void StyleMenuPlate(Image image, Color edge)
        {
            Round(image);
            // An Outline also derives from Shadow. Keep the rim and drop shadow separate.
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.149f, .133f, .118f, .36f);
            shadow.effectDistance = new Vector2(0, -2);
            FlatBorder(image, edge, 1.5f);
        }

        private static Color SurfaceEdge(Color color, string name)
        {
            if (color.a <= .01f) return Color.clear;
            if (color == ButtonHot) return FlatHotEdge;
            if (color == FlatRow) return SelectionEdge;
            if (color == ButtonSecondary) return Tone("665F56");
            if (color == ButtonDanger) return Tone("8A2D27");
            if (color == StatusGreen) return Good;
            if (color == WarningSurface || color == Warn) return Tone("C98569");
            if (Dark(color)) return ChromeEdge;
            if (name == "Choice" || name == "Input" || color == FlatWell) return FlatWellEdge;
            if (PlateColor(color) || name == "Panel") return FlatCardEdge;
            return FlatButtonEdge;
        }

        /// <summary>给任意图形加方角描边。</summary>
        public static void FlatBorder(Graphic graphic, Color edge, float width = 1)
        {
            var line = graphic.GetComponent<Outline>() ?? graphic.gameObject.AddComponent<Outline>();
            line.effectColor = edge;
            line.effectDistance = new Vector2(width, -width);
            line.useGraphicAlpha = graphic is Image;
        }

        internal static void StylePaperRow(Image image, bool selected = true)
        {
            image.color = ButtonBg;
            image.raycastTarget = false;
            Round(image);
            if (selected) FlatBorder(image, SelectionEdge, 1.7f);
            if (image.TryGetComponent<Outline>(out var edge)) edge.enabled = selected;
        }

        /// <summary>平面卡片：底色 + 细描边。</summary>
        public static Image FlatPanel(Transform parent, string name, Color? fill = null, Color? edge = null)
        {
            var image = Panel(parent, name, fill ?? FlatCard);
            Round(image);
            FlatBorder(image, edge ?? FlatCardEdge);
            if (image.color.a >= .98f) SurfaceShadow(image, -2, .18f);
            return image;
        }

        private static Sprite _paperSurface, _receiptSurface, _woodSurface, _selectionFrame;

        private static Sprite SelectionFrame
        {
            get
            {
                if (_selectionFrame != null) return _selectionFrame;
                const int size = 8;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Selection frame",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (x < 2 || x >= size - 2 || y < 2 || y >= size - 2)
                            pixels[y * size + x] = Color.white;
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _selectionFrame = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f,
                    100, 0, SpriteMeshType.FullRect, Vector4.one * 2);
                _selectionFrame.hideFlags = HideFlags.HideAndDontSave;
                return _selectionFrame;
            }
        }

        internal static Image PaperPanel(Transform parent, string name, Color? fill = null, bool lifted = false, bool torn = false)
        {
            var image = Panel(parent, name, fill ?? PaperStock);
            ApplyPaper(image, lifted, torn);
            return image;
        }

        internal static void ApplyPaper(Image image, bool lifted = false, bool torn = false)
        {
            if (torn)
            {
                if (_receiptSurface == null) _receiptSurface = CreateSurfaceTexture(false, true);
                image.sprite = _receiptSurface;
            }
            else
            {
                if (_paperSurface == null) _paperSurface = CreateSurfaceTexture(false);
                image.sprite = _paperSurface;
            }
            image.type = Image.Type.Simple;
            FlatBorder(image, FlatWellEdge, .65f);
            if (!lifted) return;
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Tone("37302636");
            shadow.effectDistance = new Vector2(1, -3);
        }

        internal static Image WoodPanel(Transform parent, string name, Color fill)
        {
            var image = Panel(parent, name, fill);
            if (_woodSurface == null) _woodSurface = CreateSurfaceTexture(true);
            image.sprite = _woodSurface;
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        internal static void Trim(RectTransform parent, string name, Color color, float inset, bool top = false)
        {
            float edge = top ? 1 : 0;
            var trim = Panel(parent, name, color);
            trim.raycastTarget = false;
            trim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            trim.rectTransform.Anchor(0, edge, 1, edge, 0,
                top ? -inset - 1 : inset, 0, top ? inset : -inset - 1);
        }

        private static Sprite CreateSurfaceTexture(bool wood, bool torn = false)
        {
            int width = wood ? 256 : 192;
            int height = wood ? 96 : 192;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = wood ? "Neighborhood pale wood" : torn ? "Neighborhood receipt" : "Neighborhood paper",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[width * height];
            var random = new System.Random(wood ? 582 : 147);
            for (int y = 0; y < height; y++)
            {
                int grain = wood ? random.Next(-8, 6) : 0;
                for (int x = 0; x < width; x++)
                {
                    float line = wood ? Mathf.Sin(y * 1.31f + Mathf.Sin(x * .026f + y * .19f) * .8f) * 4 : 0;
                    byte tone = (byte)Mathf.Clamp(248 + grain + Mathf.RoundToInt(line) + random.Next(-3, 4), 0, 255);
                    byte alpha = torn && y < 2 * Mathf.Abs(x % 8 - 4) ? (byte)0 : (byte)255;
                    pixels[y * width + x] = new Color32(tone, tone, tone, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        internal static void UseCaptionInk(Button button, Color ink)
        {
            if (button is FlatStyledButton styled) styled.SetInk(ink);
        }

        internal static void UseCaptionWeight(Button button, FontStyle weight)
        {
            if (button is FlatStyledButton styled) styled.SetCaptionWeight(weight);
        }

        internal static void UseCaptionIcon(Button button, Image icon)
        {
            if (button is FlatStyledButton styled) styled.SetIcon(icon);
        }

        internal static Button QuietClick(Button button)
        {
            if (button is FlatStyledButton styled) styled.Quiet = true;
            return button;
        }

        private sealed class FlatStyledButton : Button
        {
            public bool Quiet { get; set; }
            public bool AnimateScaleFeedback { get; set; } = true;
            private Text _caption, _shortcutHint;
            private FontStyle? _captionWeight;
            private Image _icon;
            private Image _baseEdge, _selectionUnderline;
            private Outline _edge;
            private bool _captionDimmed;
            private Sprite _normalPlate, _disabledPlate;

            public void SetPlate(Sprite normal, Sprite disabled)
            {
                if (_normalPlate == normal && _disabledPlate == disabled) return;
                _normalPlate = normal;
                _disabledPlate = disabled;
                RefreshStyle();
            }

            private bool _amberSelected;
            private Color? _fixedInk;
            private Color _enabledInk;
            private Color? _requestedFill;

            private UiFx.PressFx _fx;
            private bool _hover, _down;

            public override void OnPointerEnter(PointerEventData eventData)
            {
                base.OnPointerEnter(eventData);
                _hover = true;
                RefreshPressFx();
            }

            public override void OnPointerExit(PointerEventData eventData)
            {
                base.OnPointerExit(eventData);
                _hover = _down = false;
                RefreshPressFx();
            }

            public override void OnPointerDown(PointerEventData eventData)
            {
                base.OnPointerDown(eventData);
                if (eventData.button == PointerEventData.InputButton.Left) _down = true;
                RefreshPressFx();
            }

            public override void OnPointerUp(PointerEventData eventData)
            {
                base.OnPointerUp(eventData);
                _down = false;
                RefreshPressFx();
            }

            protected override void OnDisable()
            {
                base.OnDisable();
                _hover = _down = false;
                _fx?.Reset();
            }

            private void RefreshPressFx()
            {
                if (!AnimateScaleFeedback || !UiFx.Enabled || !IsInteractable())
                {
                    _fx?.SetTarget(0);
                    return;
                }
                _fx ??= new UiFx.PressFx(this);
                _fx.SetTarget(_down ? -.05f : _hover ? .035f : 0f);
            }

            public override void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable())
                {
                    base.OnPointerClick(eventData);
                    return;
                }
                bool tab = image != null && image.sprite == _pillPlate;
                if (tab) UiFx.MarkTab();
                Sfx? fallback = Quiet || TryGetComponent<HoldRepeat>(out _) ? null : tab ? Sfx.TabSwitch : Sfx.Click;
                SoundFx.BeginButtonAudio();
                try { base.OnPointerClick(eventData); }
                finally { SoundFx.EndButtonAudio(fallback); }
            }

            public override void OnSubmit(BaseEventData eventData)
            {
                if (!IsActive() || !IsInteractable()) return;
                bool tab = image != null && image.sprite == _pillPlate;
                if (tab) UiFx.MarkTab();
                Sfx? fallback = Quiet || TryGetComponent<HoldRepeat>(out _) ? null : tab ? Sfx.TabSwitch : Sfx.Click;
                SoundFx.BeginButtonAudio();
                try { base.OnSubmit(eventData); }
                finally { SoundFx.EndButtonAudio(fallback); }
            }

            public void SetCaption(Text caption, Color fill)
            {
                _caption = caption;
                ApplyFill(fill);
            }

            public void ApplyFill(Color fill, bool amberSelected = false)
            {
                if (_requestedFill == fill && _amberSelected == amberSelected) return;
                bool existing = _requestedFill.HasValue;
                bool wasHighlighted = existing && (_requestedFill == FlatRow || _requestedFill == ButtonHot);
                _requestedFill = fill;
                _amberSelected = amberSelected;
                RefreshStyle();
                bool highlighted = fill == FlatRow || fill == ButtonHot;
                if (!AnimateScaleFeedback || !highlighted || !UiFx.Enabled || !isActiveAndEnabled) return;
                // 已有控件被切换成选中/强调：弹一下。重建出来的新标签在刚点过标签页时从略小弹出。
                if (existing && !wasHighlighted) UiFx.Pop(transform, .08f, .26f);
                else if (!existing && fill == FlatRow && UiFx.RecentTab) UiFx.PopIn(transform, .9f, .26f);
            }

            private void RefreshStyle()
            {
                if (!_requestedFill.HasValue) return;
                Color fill = _requestedFill.Value;
                bool action = IsActionSurface(fill);
                bool selected = fill == FlatRow;
                Color face = selected ? SelectionSurface : fill;
                if (fill == Warn) face = ControlFill(fill, Dark(SurfaceBehind(transform.parent)));
                bool hud = fill == HudTile || fill == Chrome || fill == ChromeButton
                    || image.canvas?.rootCanvas.name == "UI_Hud" && Dark(SurfaceBehind(transform.parent));
                bool paper = fill == ButtonBg || fill == FlatWell || fill == HudTile;
                bool disabled = _captionDimmed && !selected;
                if (hud && fill == HudTile) face = ButtonBg;
                if (disabled) face = hud || _disabledPlate != null ? HudDisabledFill : DisabledFill;
                image.color = face;
                if (face == ButtonHot && _baseEdge == null)
                {
                    _baseEdge = Panel(transform, "PrimaryButtonBase", FlatHotEdge);
                    _baseEdge.raycastTarget = false;
                    _baseEdge.rectTransform.Anchor(0, 0, 1, 0, 6, 1, 6, -3);
                }
                if (_baseEdge != null && _baseEdge.enabled != (face == ButtonHot)) _baseEdge.enabled = face == ButtonHot;
                // The line under a tab would cross the second line on a two-line option.
                string caption = _caption.text;
                bool singleLine = caption.IndexOf('\n') < 0 && caption.IndexOf('\r') < 0;
                bool underlineVisible = singleLine && (selected || _amberSelected && face == ButtonHot);
                if (underlineVisible && _selectionUnderline == null)
                {
                    _selectionUnderline = Panel(transform, "SelectionUnderline", SelectionUnderlineInk);
                    _selectionUnderline.raycastTarget = false;
                    _selectionUnderline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    _selectionUnderline.rectTransform.Anchor(.5f, 0, .5f, 0, -14, 4, -14, -7);
                }
                if (_selectionUnderline != null)
                {
                    _selectionUnderline.enabled = underlineVisible;
                    _selectionUnderline.color = selected ? SelectionUnderlineInk : AmberSelectionUnderlineInk;
                }
                if (!disabled && (paper || action || selected || fill == Chrome || fill == Warn || fill == StatusGreen))
                {
                    Color edge = selected ? SelectionEdge : paper ? (hud ? HudPaperBorder : PaperBorder) : SurfaceEdge(face, "Button");
                    FlatBorder(image, edge, selected ? 1.7f : paper ? 2f : 1f);
                    _edge = GetComponent<Outline>();
                    _edge.enabled = true;
                }
                else if (_edge != null) _edge.enabled = false;
                Color under = face.a < .58f ? SurfaceBehind(transform.parent) : face;
                _enabledInk = _fixedInk ?? ReadableInk(fill == Warn ? Warn : TextColor, under);
                if (_normalPlate != null)
                {
                    image.sprite = disabled ? _disabledPlate : _normalPlate;
                    image.type = Image.Type.Sliced;
                    image.color = Color.white;
                    if (_edge != null) _edge.enabled = false;
                    if (_baseEdge != null) _baseEdge.enabled = false;
                    if (_selectionUnderline != null) _selectionUnderline.enabled = false;
                }
                UpdateInk();
                _caption.fontStyle = _captionWeight ?? (fill == ButtonHot || fill == ButtonDanger ? FontStyle.Bold : FontStyle.Normal);
            }

            public void SetCaptionWeight(FontStyle weight)
            {
                _captionWeight = weight;
                if (_caption != null) _caption.fontStyle = weight;
            }

            public void SetInk(Color ink)
            {
                if (_fixedInk == ink) return;
                _fixedInk = ink;
                RefreshStyle();
            }

            public void SetIcon(Image icon)
            {
                _icon = icon;
                UpdateInk();
            }

            public void SetShortcutHint(Text hint)
            {
                _shortcutHint = hint;
                UpdateInk();
            }

            private void UpdateInk()
            {
                bool disabled = _captionDimmed && _requestedFill != FlatRow;
                Color disabledInk = _disabledPlate != null || Dark(image.color) ? ChromeDim : DisabledInk;
                _caption.color = disabled ? disabledInk : _enabledInk;
                if (_shortcutHint != null)
                    _shortcutHint.color = disabled ? disabledInk : ReadableInk(Dim, image.color);
                if (_icon != null) _icon.color = new Color(1, 1, 1, disabled ? .40f : 1f);
            }

            protected override void DoStateTransition(SelectionState state, bool instant)
            {
                // The disabled palette is set directly, without multiplying it by the selectable tint.
                bool paper = _requestedFill == ButtonBg || _requestedFill == FlatRow || _requestedFill == FlatWell;
                bool neutralState = state == SelectionState.Disabled || (paper && state == SelectionState.Selected);
                base.DoStateTransition(neutralState ? SelectionState.Normal : state, instant);
                if (_caption == null) return;
                bool dimmed = state == SelectionState.Disabled;
                if (dimmed == _captionDimmed) return;
                _captionDimmed = dimmed;
                RefreshStyle();
            }
        }
    }
}
