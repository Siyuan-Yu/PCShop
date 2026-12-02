using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _dateWindow;
        private AudioSource _dateMelodySource;

        private static string DateTitle(DateScene scene) => scene switch
        {
            DateScene.Dinner => "留给你的那一口",
            DateScene.Cinema => "灯亮以后",
            DateScene.Dock => "水纹停下来",
            DateScene.Walk => "在转弯处等你",
            DateScene.Duet => "最后两拍",
            DateScene.Confession => "说出口的那天",
            DateScene.Rabbit => "兔耳朵上的针脚",
            DateScene.Melody => "下一句给你",
            _ => throw new ArgumentOutOfRangeException(nameof(scene))
        };

        private string ScreeningLabel(string detail)
        {
            var parts = detail.Split('/');
            return GameText.Format("{0} · {1}", LocalizedPlaceTitle(parts[0]), GameText.Translate(parts[1]));
        }

        private void PresentPendingDateScene()
        {
            if (S.PendingDateScene is not { } pending || MainMenuOpen || OpeningMealRestricted
                || _dateWindow is { Closed: false } || !Application.isFocused) return;
            S.DismissPendingDateScene();
            if (!S.IsGameOver && S.IsPlayerPartner(pending.Person))
                PlayActivityDate(pending.Scene, pending.Person, pending.Detail);
        }

        private bool TryActivityDate(CityActivity activity, DateScene scene, string detail, Action after = null)
        {
            var session = S;
            string person = session.ActivityPartnerId(activity);
            if (person == null || !session.CanTalkToActivityPartner(activity) || session.HasDateMemory(scene, person, detail)) return false;
            if (_dateWindow is { Closed: false }) return true;
            PlayActivityDate(scene, person, detail, activity, after);
            return true;
        }

        private void PlayActivityDate(DateScene scene, string person, string detail, CityActivity activity = null, Action after = null)
        {
            var session = S;
            bool live = activity != null;
            bool music = scene == DateScene.Melody;
            bool hands = scene == DateScene.Walk || scene == DateScene.Cinema && detail.EndsWith("/爱情片", StringComparison.Ordinal);
            bool responded = live ? hands && session.HasActivityPartnerInteraction(activity, true) : session.RespondedInScene(scene, person, detail);
            var lines = DateLines(scene, detail);
            const string singBack = "对，就是这句。它现在有个结尾了。";
            const string listenOn = "好，我唱给你听。最后这个音，要轻轻收住。";
            string rememberedReply = music ? (responded ? singBack : listenOn) : hands && responded ? session.DateHandReply(person) : null;
            float duration = scene == DateScene.Confession ? Mathf.Clamp(3.5f + (lines.Start.Length + lines.End.Length) * .14f, 7f, 18f)
                : scene == DateScene.Melody ? 8.4f : 7f;
            DateWalkCamera trail = null;
            AudioSource score = null;
            AudioClip opening = null, answer = null, listening = null;
            bool suspended = false;
            string Respond()
            {
                if (music) { responded = true; return singBack; }
                string line = session.InteractWithActivityPartner(activity.Id, true);
                responded = line != null;
                return line;
            }

            OpenDateScene(DateTitle(scene), person, duration, lines, stage =>
            {
                if (scene == DateScene.Dinner) return BuildRestaurantMealCg(stage, new[] { person }, detail, sharedDish: true);
                if (scene == DateScene.Confession) return BuildConfessionShots(stage, person, duration);
                if (scene is DateScene.Rabbit or DateScene.Melody)
                {
                    var draw = BuildPersonalDateShots(stage, scene, detail);
                    if (!music || !Application.isPlaying || Application.isBatchMode) return draw;
                    score = stage.gameObject.AddComponent<AudioSource>();
                    _dateMelodySource = score;
                    score.playOnAwake = false;
                    score.spatialBlend = 0;
                    opening = Resources.Load<AudioClip>("EventCg/DateScenes/melody_opening");
                    answer = Resources.Load<AudioClip>("EventCg/DateScenes/melody_answer");
                    listening = Resources.Load<AudioClip>("EventCg/DateScenes/melody_listen");
                    return t =>
                    {
                        draw(t);
                        var clip = t <= 4.2f ? opening : responded ? answer : listening;
                        if (clip == null) return;
                        score.volume = .72f * GameController.MusicVolume;
                        float position = t <= 4.2f ? t : t - 4.2f;
                        if (position >= clip.length) { if (score.isPlaying) score.Stop(); return; }
                        if (score.clip != clip || Mathf.Abs(score.time - position) > .18f || !score.isPlaying)
                        {
                            score.clip = clip;
                            score.time = Mathf.Clamp(position, 0, clip.length - .01f);
                            score.Play();
                        }
                    };
                }
                if (trail != null) { trail.Dispose(); trail = null; }
                if (scene == DateScene.Walk && _ctrl.Cam != null && _ctrl.World != null
                    && _ctrl.World.Places.TryGetValue(detail.Split('/')[0], out var park) && park.Root.activeInHierarchy
                    && (live || detail.Contains("/rain/") == session.CityIsRaining
                        && detail.EndsWith("/night", StringComparison.Ordinal) == (session.Clock.Now.Hour is >= 18 or < 6)))
                    trail = new DateWalkCamera(park, _ctrl.Cam, session, person);
                return BuildOutingDateShots(stage, scene, person, detail, () => responded, trail);
            },
            live: live ? () => session.ActivityPartnerId(activity) == person && session.CanTalkToActivityPartner(activity) : null,
            complete: live ? () => { session.RememberDateScene(scene, person, detail, responded); after?.Invoke(); } : null,
            close: () =>
            {
                if (score != null) score.Stop();
                if (_dateMelodySource == score) _dateMelodySource = null;
                trail?.Dispose();
            },
            holdHands: live && (music || hands && !responded) ? Respond : null,
            continueLabel: music ? "听她唱完" : scene == DateScene.Cinema ? "并肩离场" : "并肩走",
            focus: active =>
            {
                if (score == null || suspended == !active) return;
                suspended = !active;
                if (suspended) score.Pause();
            },
            responseLabel: music ? "接下一句" : "牵手",
            continueReply: music ? () => listenOn : null,
            recalledReply: !live || hands && responded ? rememberedReply : null);
        }

        private static (string Start, string End) DateLines(DateScene scene, string detail)
        {
            switch (scene)
            {
                case DateScene.Dinner:
                    return ("这边还热着，我转过来一点。", "这口留给你。吃慢点，我还想和你坐一会儿。");
                case DateScene.Cinema:
                    if (detail.EndsWith("/喜剧", StringComparison.Ordinal))
                        return ("我刚刚好不容易忍住，你一笑……", "完了，又想起来了。咱们坐会儿，等我笑完。");
                    if (detail.EndsWith("/爱情片", StringComparison.Ordinal))
                        return ("灯都亮了，我还在想最后那个电话。", "手给我吗？我们一起走出去。");
                    if (detail.EndsWith("/动作片", StringComparison.Ordinal))
                        return ("刚才那辆车从楼顶过去，我都忘了喘气。", "你也往前坐了，我看见了。下回还跟你坐这排。");
                    return ("柜门一开，我还以为自己猜对了。", "幸好坐在你旁边。等灯全亮了，我们再走。");
                case DateScene.Dock:
                    return ("船碰到码头了。先把桨搁在这边。", "你看，刚才那圈水纹还没散。陪我坐到它看不见，好吗？");
                case DateScene.Walk:
                    return (detail.Contains("/rain/") ? "这边树下能躲点雨。我在这儿等你。"
                        : detail.EndsWith("/night", StringComparison.Ordinal) ? "慢点，转弯这里的路暗些。" : "转过来就能看见湖。我想等你一起看。",
                        "还有一段路，咱们慢慢走。");
                case DateScene.Duet:
                    return (GameText.Format("《{0}》都唱完了，你还在打拍子。", GameText.Translate(detail)), "我也一样。听，一、二……这回我们一起停。");
                case DateScene.Confession:
                    string confession = GameText.Dialogue(detail);
                    int pause = confession.IndexOfAny(new[] { '。', '！', '？', '，', '.', '!', '?', ',' }, Math.Min(4, confession.Length));
                    return pause >= 0 && pause < confession.Length - 1
                        ? (confession.Substring(0, pause + 1), confession.Substring(pause + 1).TrimStart()) : ("……", confession);
                case DateScene.Rabbit:
                    var choices = detail.Split('/');
                    string patch = choices[0] == "0" ? "翻过来看，你挑的小太阳！今天出门它也晒着太阳了。"
                        : choices[0] == "1" ? "你挑的深蓝布。数数这几颗歪星星，是不是刚好三颗？"
                        : "摸摸这只耳朵，里面那点棉花再也不会跑出来了。";
                    return (patch, choices[1] == "0" ? "最后一针是你缝的。我特意没把它拆掉。"
                        : choices[1] == "1" ? "给它做小伙伴的那块布，我给咱们留着呢。" : "挂回包上之前，我想先带它来给你看看。");
                case DateScene.Melody:
                    return ("刚才那首唱完了。我还藏着一小段，听我先哼。", "就停在这个音上。下一句，给你。");
                default:
                    throw new ArgumentOutOfRangeException(nameof(scene));
            }
        }

        private static float DateEase(float t, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        private static RawImage DatePlate(RectTransform stage, string resource)
        {
            var texture = Resources.Load<Texture2D>("EventCg/" + resource);
            return texture == null ? null : EventCgImage(stage, resource, texture, true);
        }

        private static void DateCamera(RawImage plate, float zoom, float x, float y, Color light)
        {
            if (plate == null) return;
            var frame = (RectTransform)plate.transform.parent;
            plate.rectTransform.localScale = Vector3.one * zoom;
            plate.rectTransform.anchoredPosition = Vector2.Scale(frame.rect.size, new Vector2(x, y));
            plate.color = light;
        }

        private static Color Opacity(float alpha) => new Color(1, 1, 1, alpha);

        private static Action<float> BuildPersonalDateShots(RectTransform stage, DateScene cut, string detail)
        {
            bool rabbit = cut == DateScene.Rabbit;
            string person = rabbit ? "keeper_phone" : "life_singer";
            var frame = BuildActivityCgFrame(stage, "PersonalDate", null);
            var original = DatePlate(frame, "Relationships/" + person);
            RawImage stitch = null;
            if (rabbit && detail[0] != '-')
                stitch = DatePlate(frame, detail[0] == '0' ? "DateScenes/rabbit_sun" : "DateScenes/rabbit_stars");
            var next = DatePlate(frame, "DateScenes/" + person);
            return t =>
            {
                float movement = DateEase(t, 0, 6.8f);
                DateCamera(original, 1.04f + .055f * movement, -.015f * movement, 0, Color.white);
                DateCamera(stitch, 1.035f + .055f * movement, .013f * movement, 0, Opacity(DateEase(t, .85f, 1.55f)));
                float reveal = DateEase(t, stitch != null ? 3.65f : 2.2f, stitch != null ? 4.35f : 3.45f);
                DateCamera(next, 1.065f - .053f * DateEase(t, 2.7f, 7.8f), 0, 0, Opacity(reveal));
            };
        }

        private Action<float> BuildConfessionShots(RectTransform stage, string person, float duration)
        {
            var frame = BuildActivityCgFrame(stage, "RelationshipPortraitShot", null);
            // Keep this close-up independent of the venue where the conversation took place.
            var ground = Ui.Rect(frame, "PaintedLight").Fill().gameObject.AddComponent<RawImage>();
            ground.raycastTarget = false;
            var first = PortraitForPerson(person);
            var reaction = Resources.Load<Texture2D>("RelationshipPortraits/Reaction/" + person) ?? first;
            var portrait = Ui.Rect(frame, "FirstLook").Anchor(.16f, -.38f, .84f, .99f);
            var eyes = Ui.Rect(frame, "Answer").Anchor(.16f, -.40f, .84f, 1.015f);
            var before = EventCgImage(portrait, "PrivatePortrait", ScenePortraits.FromPortrait(first) ?? first);
            var after = Ui.Rect(eyes, "AnswerPortrait").Fill().gameObject.AddComponent<DatePortraitImage>();
            after.texture = reaction;
            after.raycastTarget = false;
            FitImageToParent(after);
            after.LightBackground(ground, Resources.Load<Texture2D>("EventCg/Relationships/" + person) ?? reaction);
            var shadow = new Color(.47f, .44f, .42f);
            var warm = new Color(.77f, .71f, .66f);
            return t =>
            {
                float reply = DateEase(t, duration * .34f, duration * .46f);
                before.color = Opacity(1 - reply);
                portrait.localScale = Vector3.one * (1 + .045f * DateEase(t, 0, duration * .42f));
                ground.color = Color.Lerp(shadow, warm, reply);
                after.color = Opacity(reply);
                eyes.localScale = Vector3.one * (1 + .048f * DateEase(t, duration * .42f, duration));
            };
        }

        private Action<float> BuildOutingDateShots(RectTransform stage, DateScene cut, string person, string detail, Func<bool> responded, DateWalkCamera trail)
        {
            bool cinema = cut == DateScene.Cinema, dock = cut == DateScene.Dock, walk = cut == DateScene.Walk;
            string resource = cinema ? "DateScenes/" + (detail.StartsWith(CityLifeCatalog.CommunityCinema + "/", StringComparison.Ordinal)
                    ? "cinema_community" : "cinema_park")
                : dock ? "DateScenes/dock" : walk ? "event_park_trail" : "event_karaoke";
            var frame = BuildActivityCgFrame(stage, "OutingCloseUp", null);
            RawImage wide = null;
            ParkRowingGraphic boat = null;
            if (dock)
            {
                wide = DatePlate(frame, "community_park_rowing");
                boat = Ui.Rect(frame, "DockingBoat").Fill().gameObject.AddComponent<ParkRowingGraphic>();
                boat.raycastTarget = false;
                boat.PaintedPond = boat.HasCompanion = true;
                boat.State = new ParkRowingState();
            }
            var view = DatePlate(frame, resource);
            var holder = Ui.Rect(frame, "Companion");
            var actor = EventCgImage(holder, person, ScenePersonTexture(person, false, out _));
            RawImage mic = null;
            if (cut == DateScene.Duet)
            {
                _venueActivityAtlas ??= Resources.Load<Texture2D>("UiArt/VenueActivities");
                if (_venueActivityAtlas != null)
                {
                    mic = EventCgImage(Ui.Rect(frame, "SharedMicrophone"), "Mic", _venueActivityAtlas);
                    mic.uvRect = new Rect(0, .75f, .25f, .25f);
                }
            }

            RawImage joinedHands = cinema && detail.EndsWith("/爱情片", StringComparison.Ordinal)
                ? DatePlate(frame, "DateScenes/cinema_hands") : null;
            RawImage realTrail = null;
            if (trail != null)
            {
                realTrail = Ui.Rect(frame, "ParkAndCompanion").Fill().gameObject.AddComponent<RawImage>();
                realTrail.texture = trail.Texture;
                realTrail.raycastTarget = false;
            }
            bool rain = detail.Contains("/rain/");
            bool night = detail.EndsWith("/night", StringComparison.Ordinal);
            var daylight = night ? new Color(.59f, .65f, .78f) : rain ? new Color(.78f, .84f, .9f) : Color.white;
            bool comedy = cinema && detail.EndsWith("/喜剧", StringComparison.Ordinal);
            return t =>
            {
                float approach = DateEase(t, .65f, 4.15f);
                float close = DateEase(t, 3.35f, 6.85f);
                float lights = DateEase(t, .8f, 4.6f);
                float dissolve = dock ? DateEase(t, 1.65f, 2.48f) : 1;
                Color light = cinema ? Color.Lerp(new Color(.36f, .42f, .59f), new Color(1, .95f, .89f), lights)
                    : walk ? daylight : cut == DateScene.Duet ? new Color(.95f, .87f, .97f) : Color.white;
                if (dock)
                {
                    var state = boat.State;
                    float coast = DateEase(t, 0, 1.6f);
                    state.Position = detail == "far" ? 1 - .019 * (1 - coast) : .019 * (1 - coast);
                    state.ReturnTarget = detail == "far" ? 1 : 0;
                    state.Returning = detail == "near" && coast < 1;
                    state.AtDock = coast >= 1;
                    state.Speed = .075 * (1 - coast);
                    boat.SetVerticesDirty();
                    DateCamera(wide, 1, 0, 0, Color.white);
                }
                DateCamera(view, 1.055f + .035f * approach, (walk ? .022f : -.014f) * approach, 0,
                    new Color(light.r, light.g, light.b, dissolve));

                float hand = responded() ? DateEase(t, 4.2f, 5.25f) : 0;
                float x = walk ? Mathf.Lerp(.39f, .55f, approach) : cinema ? .28f : dock ? .65f : .66f;
                float height = walk ? Mathf.Lerp(.45f, 1.03f, approach) : cinema ? 1.27f : dock ? 1.12f : 1.20f;
                float bottom = walk ? Mathf.Lerp(.19f, -.12f, approach) : cinema ? -.34f : dock ? -.17f : -.27f;
                float beat = cut == DateScene.Duet ? Mathf.Sin(t * Mathf.PI * 3) * (1 - DateEase(t, 2.8f, 5.0f)) : 0;
                float laugh = comedy ? Mathf.Sin(t * 11f) * DateEase(t, 2, 2.45f) * (1 - DateEase(t, 3.7f, 4.5f)) : 0;
                bottom += .005f * beat + .007f * laugh;
                x += hand * .035f;
                height += .045f * close;
                float halfWidth = height * .245f;
                holder.Anchor(x - halfWidth, bottom, x + halfWidth, bottom + height);
                holder.localEulerAngles = Vector3.forward * (walk ? 3 * (1 - approach) : beat + 1.8f * laugh - 2 * hand);
                actor.color = new Color(light.r, light.g, light.b, dock ? DateEase(t, 2.1f, 2.8f)
                    : walk ? DateEase(t, .25f, 1.0f) : DateEase(t, .55f, 1.5f));
                if (mic != null)
                {
                    float lower = DateEase(t, 1.45f, 3.55f);
                    var m = (RectTransform)mic.transform.parent;
                    m.Anchor(.59f - .042f * lower, .53f - .30f * lower, .69f - .042f * lower, .71f - .30f * lower);
                    m.localEulerAngles = Vector3.forward * (-16 + 45 * lower);
                    mic.color = actor.color;
                }
                if (joinedHands != null)
                    DateCamera(joinedHands, 1.04f + .025f * close, -.01f * close, 0,
                        Opacity(responded() ? DateEase(t, 4.24f, 5.08f) : 0));
                if (trail != null)
                {
                    float opacity = Mathf.Max(1 - DateEase(t, 2.6f, 3.22f), DateEase(t, 4.85f, 5.55f));
                    realTrail.color = Opacity(opacity);
                    if (opacity > 0) trail.Render(t, responded());
                }
            };
        }
    }
}
