using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static RawImage EventCgImage(Transform parent, string name, Texture2D texture, bool fill = false)
        {
            var image = Ui.Rect(parent, name).Fill().gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            if (fill)
            {
                var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)texture.width / texture.height;
            }
            else FitImageToParent(image);
            return image;
        }

        private Texture2D ScenePersonTexture(string id, bool seated, out bool hasSeatedArt)
        {
            var seatedArt = seated ? SeatedGuestArt(id) : null;
            hasSeatedArt = seatedArt != null;
            return seatedArt ?? Resources.Load<Texture2D>("EventCg/person_" + id)
                ?? ScenePortraits.FromPortrait(PortraitForPerson(id));
        }

        // 单人用餐优先使用与桌椅一同绘制的场景。多人同桌不能把其中一人烘在背景中。
        private static Texture2D DiningSceneFor(string id) => id == "res_grandpa"
            ? Resources.Load<Texture2D>("EventCg/friend_meal_res_grandpa") : null;

        private static Texture2D SeatedGuestArt(string id) => string.IsNullOrEmpty(id) ? null
            : Resources.Load<Texture2D>("EventCg/person_" + id + "_seated");

        private static void DrawTableDish(RectTransform holder, Texture2D art, string name)
        {
            // 落影随盘子一起移动和缩放。窗在左边，投影略偏右。
            var bounds = Ui.Rect(holder, "DishBounds").Fill();
            var fit = bounds.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)art.width / art.height;
            Shadow(.23f, -.005f, 1.05f, .32f, .18f);
            Shadow(.24f, .01f, .81f, .205f, .23f);
            var image = Ui.Rect(bounds, name).Fill().gameObject.AddComponent<RawImage>();
            image.texture = art;
            image.raycastTarget = false;

            void Shadow(float x, float y, float right, float top, float alpha)
            {
                var shade = Ui.Rect(bounds, "DishShadow").Anchor(x, y, right, top).gameObject.AddComponent<Image>();
                shade.sprite = CircleSprite();
                shade.color = new Color(.25f, .14f, .07f, alpha);
                shade.raycastTarget = false;
            }
        }

        private void DiningGuestPortrait(Transform parent, string id, int index, int count, bool compact = false)
        {
            var person = S.CityPerson(id);
            if (person == null) return;
            float width = Mathf.Min(compact ? .11f : count == 1 ? .14f : .10f, .86f / count);
            float left = .025f + index * (width + .012f);
            float height = compact ? .58f : width * 2.42f;
            var card = Ui.FlatPanel(parent, "DiningGuestPortrait", Ui.Chrome, Ui.FlatCardEdge);
            card.raycastTarget = false;
            card.rectTransform.Anchor(left, .95f - height, left + width, .95f);
            FitPortrait(Ui.Rect(card.transform, "Portrait").Anchor(0, .15f, 1, 1, 4, 0, 4, 4), id).raycastTarget = false;
            var name = Ui.Label(card.transform, GameText.Translate(person.Name), compact ? 16 : 19, TextAnchor.MiddleCenter, Color.white);
            name.raycastTarget = false;
            name.rectTransform.Anchor(0, 0, 1, .15f, 3, 0, 3);
            FitText(name, 14, compact ? 16 : 19);
        }

        private RectTransform BuildEventCg(Transform parent, EventCgFrame frame, float height, bool featureDish = false)
        {
            var dining = frame.Seated && frame.Background == "friend_meal";
            var paintedGuest = dining ? DiningSceneFor(frame.PersonId) : null;
            var seated = frame.Seated && paintedGuest == null ? SeatedGuestArt(frame.PersonId) : null;
            bool tableView = dining && paintedGuest == null && seated == null && !string.IsNullOrEmpty(frame.PersonId);
            var background = paintedGuest ?? Resources.Load<Texture2D>("EventCg/" + (tableView ? "friend_meal_table" : frame.Background));
            if (background == null) return null;
            var canvas = Ui.Size(Ui.Rect(parent, "EventIllustration"), -1, height);
            canvas.gameObject.AddComponent<RectMask2D>();
            if (frame.Background.StartsWith("Relationships/", System.StringComparison.Ordinal))
            {
                string animatedPerson = frame.Background.Substring("Relationships/".Length);
                string variant = animatedPerson == "keeper_phone" ? "choice" : animatedPerson == "lin" ? "original" : null;
                var jointMotion = PartnerDateRig.Create(canvas, animatedPerson, 0, variant);
                if (jointMotion != null)
                {
                    jointMotion.AutoPlay = true;
                    return canvas;
                }
                if (animatedPerson == "life_singer")
                {
                    var singer = SingerDateRig.Create(canvas);
                    if (singer != null) { singer.AutoPlay = true; return canvas; }
                }
            }
            var location = EventCgImage(canvas, "Location", background, true);
            if (paintedGuest != null) location.rectTransform.pivot = new Vector2(.5f, .47f);
            location.color = frame.Lighting switch
            {
                EventCgLighting.Blackout => new Color(.34f, .38f, .49f),
                EventCgLighting.Emergency => new Color(.67f, .65f, .55f),
                EventCgLighting.Candle => new Color(.49f, .40f, .36f),
                EventCgLighting.Evening => new Color(.94f, .84f, .79f),
                EventCgLighting.Rain => new Color(.72f, .79f, .89f),
                _ => Color.white
            };

            var person = string.IsNullOrEmpty(frame.PersonId) ? null : S.CityPerson(frame.PersonId);
            if (frame.Prop != EventCgProp.None)
            {
                var prop = Resources.Load<Texture2D>("EventCg/prop_" + frame.Prop.ToString().ToLowerInvariant());
                if (prop != null)
                {
                    float edge = person == null ? .97f : .69f;
                    var propFrame = Ui.Rect(canvas, "OutcomeProp");
                    if (frame.Prop == EventCgProp.EmergencyLamp)
                        propFrame.Anchor(.69f, .71f, .93f, .94f, 0, 0, 0, 0);
                    else if (paintedGuest != null)
                        propFrame.Anchor(.22f, .02f, .44f, .24f);
                    else if (tableView)
                        propFrame.Anchor(.27f, .13f, .68f, featureDish ? .86f : .75f);
                    else if (featureDish)
                        propFrame.Anchor(.32f, .015f, .70f, .53f, 0, 0, 0, 0);
                    else if (frame.Seated)
                        propFrame.Anchor(.47f, .055f, .69f, .24f, 0, 0, 0, 0);
                    else
                        propFrame.Anchor(edge - .20f, .08f, edge, .49f, 0, 0, 0, 0);
                    if (dining) DrawTableDish(propFrame, prop, frame.Prop.ToString());
                    else EventCgImage(propFrame, frame.Prop.ToString(), prop);
                }
            }

            if (person != null)
            {
                if (tableView)
                    DiningGuestPortrait(canvas, person.Id, 0, 1, compact: true);
                else
                {
                    if (paintedGuest == null)
                    {
                        var character = seated ?? ScenePersonTexture(person.Id, false, out _);
                        if (character != null)
                        {
                            var holder = Ui.Rect(canvas, "SceneParticipant");
                            if (seated != null) holder.Anchor(.61f, .28f, .94f, .94f);
                            else holder.Anchor(.71f, 0f, 1f, .98f);
                            EventCgImage(holder, person.Id, character);
                        }
                    }
                    EventCgCaption(canvas, GameText.Translate(person.Name), .73f, .98f, TextAnchor.MiddleCenter);
                }
            }
            if (!string.IsNullOrEmpty(frame.Caption))
                EventCgCaption(canvas, PCShopSell.Game.Runtime.GameText.Render(frame.Caption, frame.CaptionTemplate),
                    .02f, person == null ? .75f : .49f, TextAnchor.MiddleLeft);
            return canvas;
        }

        private static void EventCgCaption(Transform parent, string caption, float left, float right, TextAnchor alignment)
        {
            var strip = Ui.Panel(parent, "IllustrationCaption", Ui.Chrome);
            strip.raycastTarget = false;
            strip.rectTransform.Anchor(left, 0f, right, 0f, 0, 10, 0, -43);
            var label = Ui.Label(strip.transform, caption, 16, alignment);
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 15;
            label.resizeTextMaxSize = 16;
            label.rectTransform.Fill(7);
        }
    }
}
