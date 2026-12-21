using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly string[][] CreatorOptions = {
            "原款短发 寸头 短碎发 偏分短发 中分短发 短卷发 齐耳短发 齐颈波波 齐肩直发 低马尾 高丸子头 双麻花辫 爆炸头 高平顶 羊毛卷 大波浪 耳下外翘 狼尾 鲻鱼头 莫西干 刺猬头 飞机头 侧剃偏分 锅盖头 高双马尾 低双马尾 高马尾 侧马尾 双丸子 半扎丸子 单麻花辫 双泡泡辫 编发盘冠 贴头编发 半扎长发 姬发式".Split(' '),
            "原款脸 圆脸 短圆脸 长圆脸 鹅蛋脸 长椭圆 方脸 短方脸 长方脸 心形脸 菱形脸 梨形脸".Split(' '),
            "自然眉 平直眉 短平眉 长平眉 粗直眉 细弧眉 圆拱眉 柔挑眉 高挑眉 折角眉 下垂眉 短浓眉".Split(' '),
            "原款点眼 圆点眼 小圆眼 宽椭圆 细椭圆 长竖眼 短竖眼 微上挑 微下垂 杏仁眼 窄弧眼 豆形眼".Split(' ')
        };
        private static Font _latinSignatureFont, _chineseSignatureFont, _japaneseSignatureFont;
        private Window _newCharacterWindow;

        private static Text SignatureLabel(Transform parent, string name)
        {
            var label = Ui.Label(parent, name, 34, TextAnchor.MiddleCenter, Ui.TextColor);
            FormatSignature(label, name);
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Ui.SecondaryTextSize;
            label.resizeTextMaxSize = 34;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private static void FormatSignature(Text label, string name)
        {
            static bool Supports(Font font, string text) =>
                font != null && text.All(c => char.IsWhiteSpace(c) || font.HasCharacter(c));

            _latinSignatureFont ??= Resources.Load<Font>("Fonts/Caveat-Regular");
            if (Supports(_latinSignatureFont, name))
                label.font = _latinSignatureFont;
            else
            {
                Font handwritten = null;
                if (MenuLocalization.Current == GameLanguage.Japanese)
                {
                    _japaneseSignatureFont ??= Resources.Load<Font>("Fonts/KleeOne-Regular");
                    if (Supports(_japaneseSignatureFont, name)) handwritten = _japaneseSignatureFont;
                }
                if (handwritten == null)
                {
                    _chineseSignatureFont ??= Resources.Load<Font>("Fonts/LXGWWenKaiLite-Regular");
                    if (Supports(_chineseSignatureFont, name)) handwritten = _chineseSignatureFont;
                }
                label.font = handwritten != null ? handwritten : Ui.Font;
            }
            label.fontStyle = FontStyle.Normal;
            label.text = name;
        }

        internal void CreateCharacter(Action<PlayerIdentity> begin)
        {
            var window = OpenCharacterEditor(new PlayerIdentity(), begin);
            _newCharacterWindow = window;
            window.OnClosed += () =>
            {
                if (_newCharacterWindow == window) _newCharacterWindow = null;
            };
        }

        private Window OpenCharacterEditor(PlayerIdentity draft, Action<PlayerIdentity> complete, string equippedOutfit = null)
        {
            bool editing = equippedOutfit != null;
            string titleText = editing ? "重新捏脸" : "创建角色";
            var hero = new AvatarPreview(creatorStage: 1);
            var random = new System.Random();
            int outfitIndex = 0, active = 0;
            bool naming = false, pickingColor = false, autoFrame = true;
            float distance = 1f, targetDistance = 1f, yaw = -12f;
            Coroutine cameraMove = null;
            string[] labels = { "发型", "脸型", "眉型", "眼型", "肤色" };
            void Refresh()
            {
                hero.SetCreatorAppearance(draft, equippedOutfit ?? draft.StarterOutfit, yaw);
                hero.RenderCreatorFrame(distance);
            }

            IEnumerator MoveCamera()
            {
                float velocity = 0f;
                do
                {
                    yield return null;
                    distance = Mathf.SmoothDamp(distance, targetDistance, ref velocity, .12f,
                        Mathf.Infinity, Time.unscaledDeltaTime);
                    if (Mathf.Abs(distance - targetDistance) < .0005f) distance = targetDistance;
                    hero.RenderCreatorFrame(distance);
                } while (distance != targetDistance);
                cameraMove = null;
            }

            void ClosePreview()
            {
                if (cameraMove != null) _ctrl.StopCoroutine(cameraMove);
                hero.Destroy();
            }

            return OpenWindow(titleText, 0, 0, w =>
            {
                var portrait = Ui.Rect(w.Content, "角色外观预览").Fill().gameObject.AddComponent<RawImage>();
                portrait.texture = hero.Texture;
                var controls = portrait.gameObject.AddComponent<CreatorPortraitControl>();
                var canvas = w.Root.GetComponentInParent<Canvas>();
                void FrameViewport()
                {
                    if (w.Closed) return;
                    Vector2 size = portrait.rectTransform.rect.size * canvas.scaleFactor;
                    hero.SetCreatorViewport(size.x, size.y);
                    Refresh();
                }
                controls.Resized = FrameViewport;
                controls.Rotate = delta => { yaw = Mathf.Repeat(yaw - delta, 360f); Refresh(); };
                string ZoomAction() => GameText.Translate(targetDistance > .5f ? "面部近景" : "全身");
                Text zoomLabel = null;
                void Zoom(float next)
                {
                    targetDistance = Mathf.Clamp01(next);
                    zoomLabel.text = ZoomAction();
                    if (!CanAnimateUi)
                    {
                        distance = targetDistance;
                        hero.RenderCreatorFrame(distance);
                    }
                    else if (cameraMove == null && distance != targetDistance)
                        cameraMove = _ctrl.StartCoroutine(MoveCamera());
                }
                void ManualZoom(float next)
                {
                    autoFrame = false;
                    Zoom(next);
                }
                controls.Zoom = delta => ManualZoom(targetDistance - delta * .09f);

                var title = Ui.FlatPanel(w.Content, titleText, Ui.Chrome, Ui.ChromeEdge).rectTransform;
                title.Anchor(0,1,0,1,32,-85,-230,30);
                Ui.Artwork(title, UiIcon.Profile).rectTransform.Anchor(0,0,0,1,12,9,-48,9);
                Ui.Label(title, titleText, 24, color:Ui.ChromeInk).rectTransform.Anchor(0,0,1,1,59,0,8,0);

                var panel = Ui.FlatPanel(w.Content, "外观操作", Ui.PanelBg, Ui.PaperBorder).rectTransform;
                float halfHeight = naming ? 181 : pickingColor ? 224 : editing ? 233 : 261;
                float width = pickingColor ? 540 : 400;
                panel.Anchor(1, .5f, 1, .5f, -width - 32, -halfHeight, 32, -halfHeight);
                var header = Ui.FlatPanel(panel, "栏头", Ui.Chrome, Ui.ChromeEdge).rectTransform.Anchor(0, 1, 1, 1, 0, -45);
                var headerTitle = Ui.Label(header, naming ? "姓名与签名" : pickingColor ? "发色" : "调整外观", 21, color: Ui.ChromeInk);
                headerTitle.rectTransform.Anchor(0, 0, 1, 1, 12, 0, 150, 0);
                FitText(headerTitle, 16, 21);
                var zoom = Ui.Button(header, ZoomAction(), () => ManualZoom(targetDistance > .5f ? AvatarPreview.CreatorFaceZoom : 1f), 16, Ui.ChromeButton);
                ((RectTransform)zoom.transform).Anchor(1, .5f, 1, .5f, -142, -16, 8, -16);
                zoomLabel = zoom.GetComponentInChildren<Text>();
                FitText(zoomLabel, 14, 16);

                var body = Ui.Rect(panel, "内容").Anchor(0, 0, 1, 1, 10, 67, 10, 53);
                Ui.VList(body, 6, 2);
                var divider = Ui.Panel(panel, "操作分隔线", Ui.FlatWellEdge);
                divider.raycastTarget = false;
                divider.rectTransform.Anchor(0, 0, 1, 0, 12, 64, 12, -65);
                var actions = Ui.Row(panel, 44, 8).Anchor(0, 0, 1, 0, 12, 11, 12, -55);
                var back = Ui.Size(Ui.Button(actions, editing ? "取消" : naming ? "返回外观" : "返回", () =>
                {
                    if (!naming) { w.Close(); return; }
                    naming = false;
                    w.Rebuild();
                }, 17, Ui.ButtonSecondary), naming ? 124 : 84, 44);
                FitText(back.GetComponentInChildren<Text>(), 14, 17);
                var next = Ui.Size(Ui.Button(actions, editing ? "保存外观" : naming ? "开始生活" : "下一步 · 取名", () =>
                {
                    if (editing || naming)
                    {
                        if (naming && !PlayerIdentity.ValidName(draft.Name)) return;
                        w.Close();
                        complete(draft);
                    }
                    else { naming = true; pickingColor = false; w.Rebuild(); }
                }, 20, Ui.ButtonHot), 0, 44, 1);
                FitText(next.GetComponentInChildren<Text>(), 15, 20);

                if (naming)
                {
                    Line(body,"角色姓名",20);
                    var input = Ui.Size(Ui.TextInput(body,draft.Name,"输入姓名",null),-1,47);
                    input.characterLimit = 32;
                    input.textComponent.supportRichText = false;
                    var hint = Ui.Size(Ui.Label(body,"",16,color:Ui.Dim),-1,28);
                    Ui.Size(Ui.Panel(body,"分隔线",Ui.FlatWellEdge),-1,1);
                    Line(body,"合同签名",18,Ui.Accent);
                    var ink = Ui.Size(SignatureLabel(body,draft.Name),-1,73);
                    void UpdateName(string value)
                    {
                        draft.Name = value;
                        next.interactable = PlayerIdentity.ValidName(value);
                        hint.text = next.interactable ? "买房、租房时会用这个名字签约。" : "请输入 1—12 个字的姓名";
                        FormatSignature(ink,next.interactable ? value.Trim() : "");
                    }
                    UpdateName(input.text);
                    input.onValueChanged.AddListener(UpdateName);
                }
                else if (pickingColor)
                {
                    BuildHairColor(body,draft,Refresh);
                    var done = Ui.Size(Ui.Button(actions, "完成", () => { pickingColor = false; w.Rebuild(); }, 17, Ui.ButtonSecondary), 112, 44);
                    done.transform.SetSiblingIndex(1);
                }
                else
                {
                    var rows = new List<Image>();
                    void Select(int index)
                    {
                        active = index;
                        for (int i = 0; i < rows.Count; i++)
                            rows[i].color = i == active ? Ui.SelectionSurface : Ui.FlatWell;
                    }
                    RectTransform Row(string label)
                    {
                        var plate = Ui.FlatPanel(body,label,Ui.FlatWell,Ui.PanelBg2);
                        Ui.Size(plate,-1,50);
                        rows.Add(plate);
                        var row = Ui.Row(plate.transform,46,4).Fill(4);
                        Ui.Size(Ui.Label(row,label,18),88,40);
                        return row;
                    }
                    void Stepper(string label,int count,Func<int> read,Action<int> write,Func<int,string> name)
                    {
                        int rowIndex = rows.Count;
                        var row = Row(label);
                        Text current = null;
                        void Change(int delta)
                        {
                            int index = (read()+delta+count)%count;
                            write(index);
                            current.text = name(index);
                            Select(rowIndex);
                            // 第一次换发型或五官时靠近。手动调整过距离后，继续沿用玩家的机位。
                            if (rowIndex < 4 && autoFrame && targetDistance > .5f)
                                Zoom(AvatarPreview.CreatorFaceZoom);
                            Refresh();
                        }
                        Ui.Size(Ui.Button(row,"‹",()=>Change(-1),23),43,40);
                        current = Ui.Size(Ui.Label(row,name(read()),18,TextAnchor.MiddleCenter),0,40,1);
                        Ui.Size(Ui.Button(row,"›",()=>Change(1),23),43,40);
                    }
                    foreach (int feature in new[]{0,1,3,2,4})
                    {
                        int count = feature == 4 ? PlayerIdentity.SkinColors.Length : CreatorOptions[feature].Length;
                        Stepper(labels[feature],count,()=>GetFeature(draft,feature),i=>SetFeature(draft,feature,i),
                            i=>feature == 4 ? "肤色 "+(i+1).ToString("00") : CreatorOptions[feature][i]);
                    }
                    var colorRow = Row("发色");
                    Ui.Size(Ui.FlatPanel(colorRow,"当前发色",ArtDirection.Hex(draft.HairRgb.ToString("X6"))),29,29);
                    Ui.Size(Ui.Label(colorRow,"#"+draft.HairRgb.ToString("X6"),16,TextAnchor.MiddleCenter),0,40,1);
                    Ui.Size(Ui.Button(colorRow,"色彩轮盘",()=>{active=5;pickingColor=true;w.Rebuild();}),108,40);
                    if (!editing)
                        Stepper("初始服装",Outfits.Starters.Count,()=>outfitIndex,i=>
                        {
                            outfitIndex = i;
                            draft.StarterOutfit = Outfits.Starters[i].Id;
                            autoFrame = true;
                            Zoom(1f);
                        },i=>i==0 ? "原版棕夹克" : Outfits.Starters[i].Name);
                    Select(active);
                    var shuffle = Ui.Size(Ui.Button(actions, "随机外观", () =>
                    {
                        draft.Hair=random.Next(PlayerIdentity.HairCount);
                        draft.Face=random.Next(PlayerIdentity.FeatureCount);
                        draft.Brows=random.Next(PlayerIdentity.FeatureCount);
                        draft.Eyes=random.Next(PlayerIdentity.FeatureCount);
                        draft.Skin=random.Next(PlayerIdentity.SkinColors.Length);
                        draft.HairRgb=random.Next(0x1000000);
                        if (!editing)
                        {
                            outfitIndex=random.Next(Outfits.Starters.Count);
                            draft.StarterOutfit=Outfits.Starters[outfitIndex].Id;
                        }
                        w.Rebuild();
                    }, 17, Ui.ButtonSecondary), 124, 44);
                    FitText(shuffle.GetComponentInChildren<Text>(), 14, 17);
                    shuffle.transform.SetSiblingIndex(1);
                }
                FrameViewport();
            }, onClosed:ClosePreview,scrollContent:false,allowDuringOpeningMeal:true,showTitleBar:false,fullScreen:true);
        }


        private static int GetFeature(PlayerIdentity look,int tab) => tab switch {
            0=>look.Hair,1=>look.Face,2=>look.Brows,3=>look.Eyes,_=>look.Skin
        };
        private static void SetFeature(PlayerIdentity look,int tab,int value)
        {
            switch(tab){case 0:look.Hair=value;break;case 1:look.Face=value;break;case 2:look.Brows=value;break;case 3:look.Eyes=value;break;default:look.Skin=value;break;}
        }

        private static void BuildHairColor(RectTransform panel,PlayerIdentity draft,Action render)
        {
            Color.RGBToHSV(ArtDirection.Hex(draft.HairRgb.ToString("X6")),out float hue,out float sat,out float val);
            var row=Ui.Row(panel,320,18);
            var square=Ui.Size(Ui.Rect(row,"发色色盘"),304,304);
            var wheel=square.gameObject.AddComponent<CreatorColorWheel>();
            wheel.Initialize(hue,sat);
            var settings=Ui.Size(Ui.Rect(row,"发色数值"),0,275,1);
            Ui.VList(settings,10,10);
            var chip=Ui.Size(Ui.Panel(settings,"当前发色",Color.white),-1,42);
            Ui.Size(Ui.Label(settings,"明度",18),-1,28);
            InputField hex=null;
            void UpdateColor()
            {
                Color color=Color.HSVToRGB(hue,sat,val);
                string rgb=ColorUtility.ToHtmlStringRGB(color);
                draft.HairRgb=Convert.ToInt32(rgb,16);
                chip.color=color;hex?.SetTextWithoutNotify("#"+rgb);
                render();
            }
            var slider=Ui.Size(Ui.Slider(settings,0,1,val,v=>{val=v;UpdateColor();}),-1,32);
            Ui.Size(Ui.Label(settings,"HEX 色值",17),-1,25);
            hex=Ui.Size(Ui.TextInput(settings,"#"+draft.HairRgb.ToString("X6"),"#RRGGBB",null),-1,42);
            hex.characterLimit=7;
            hex.onEndEdit.AddListener(text=>{
                string value=text.Trim().TrimStart('#');
                if(value.Length==6 && ColorUtility.TryParseHtmlString("#"+value,out var color))
                {
                    Color.RGBToHSV(color,out hue,out sat,out val);
                    slider.SetValueWithoutNotify(val);wheel.Mark(hue,sat);
                }
                UpdateColor();
            });
            wheel.Changed=(h,s)=>{hue=h;sat=s;UpdateColor();};
            chip.color=Color.HSVToRGB(hue,sat,val);
        }
    }

    internal sealed class CreatorPortraitControl : MonoBehaviour, IDragHandler, IScrollHandler
    {
        internal Action<float> Rotate, Zoom;
        internal Action Resized;
        private void OnRectTransformDimensionsChange() => Resized?.Invoke();
        public void OnDrag(PointerEventData e){e.eligibleForClick=false;Rotate?.Invoke(e.delta.x*.55f);}
        public void OnScroll(PointerEventData e)=>Zoom?.Invoke(e.scrollDelta.y);
    }

    internal sealed class CreatorColorWheel : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private static Texture2D disk;
        private RectTransform marker;
        internal Action<float,float> Changed;
        internal void Initialize(float h,float s)
        {
            if(disk==null)
            {
                const int size=192;
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    var v=new Vector2((x+.5f)/size*2-1,(y+.5f)/size*2-1);
                    var c=Color.HSVToRGB(Hue(v),Mathf.Clamp01(v.magnitude),1);
                    c.a=Mathf.Clamp01((1-v.magnitude)*size);pixels[y*size+x]=c;
                }
                disk=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                disk.SetPixels32(pixels);disk.Apply(false,true);
            }
            gameObject.AddComponent<RawImage>().texture=disk;
            var ring=Ui.Label(transform,"◎",26,TextAnchor.MiddleCenter,Color.white);
            ring.gameObject.AddComponent<Outline>().effectColor=Color.black;
            marker=ring.rectTransform;Mark(h,s);
        }
        internal void Mark(float h,float s)
        {
            float a=h*2*Mathf.PI;
            marker.anchorMin=marker.anchorMax=new Vector2(.5f+.5f*s*Mathf.Cos(a),.5f+.5f*s*Mathf.Sin(a));
            marker.sizeDelta=new Vector2(34,34);marker.anchoredPosition=Vector2.zero;
        }
        private static float Hue(Vector2 p)=>Mathf.Repeat(Mathf.Atan2(p.y,p.x)/(2*Mathf.PI),1);
        public void OnPointerDown(PointerEventData e)=>OnDrag(e);
        public void OnDrag(PointerEventData e)
        {
            var rect=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var p))return;
            var delta=p-rect.rect.center;delta=new Vector2(2*delta.x/rect.rect.width,2*delta.y/rect.rect.height);
            float h=Hue(delta),s=Mathf.Clamp01(delta.magnitude);Mark(h,s);Changed?.Invoke(h,s);
        }
    }
}
