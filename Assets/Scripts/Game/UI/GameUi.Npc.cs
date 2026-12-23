using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>人物立绘、店里的人（店员 / 老板）和对话框：点人物弹出对话框，说话在上面，选项在下面，随交情解锁更多。</summary>
    public sealed partial class GameUi
    {
        private const float NpcPortraitAspect = 3f / 4f;
        private static readonly Dictionary<string, Texture2D> PortraitCache = new Dictionary<string, Texture2D>();
        // 内置近景画到了胸口。工坊仍允许上传旧的半身立绘，不能只凭宽高比判断。
        private static readonly HashSet<Texture> BuiltInBusts = new HashSet<Texture>();

        /// <summary>按资源 ID 加载 3:4 立绘，优先使用确认的私服立绘。</summary>
        public static Texture2D PortraitOf(string npcId)
        {
            npcId = string.IsNullOrWhiteSpace(npcId) ? "default" : npcId;
            if (!PortraitCache.TryGetValue(npcId, out Texture2D tex) || tex == null)
            {
                tex = Resources.Load<Texture2D>("RelationshipPortraits/Private/" + npcId)
                    ?? Resources.Load<Texture2D>("PortraitsAnime/" + npcId)
                    ?? Resources.Load<Texture2D>("PortraitsAnime/default");
                PortraitCache[npcId] = tex;
                if (tex != null) BuiltInBusts.Add(tex);
            }
            return tex;
        }

        private Texture2D PortraitForPerson(string personId)
        {
            var recruit = NpcArtCatalog.Recruit(_ctrl?.Session?.CityPerson(personId)?.RecruitAppearance ?? 0);
            return WorkshopLibrary.Portrait(personId) ?? PortraitOf(recruit?.id ?? personId);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void InvalidatePortraitCache()
        {
            PortraitCache.Clear();
            BuiltInBusts.Clear();
            ScenePortraits.Clear();
        }

        private RawImage FitPortrait(RectTransform frame, string portraitId, float padding = 0)
        {
            var holder = Ui.Rect(frame, "PortraitViewport").Fill(padding);
            holder.gameObject.AddComponent<RectMask2D>();
            var raw = Ui.Rect(holder, "Image").Fill().gameObject.AddComponent<RawImage>();
            var fitter = raw.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            SetPortraitTexture(raw, PortraitForPerson(portraitId));
            // 宽图框优先裁掉衣领下方，避免居中填充时切去发顶。
            if (BuiltInBusts.Contains(raw.texture)) raw.rectTransform.pivot = new Vector2(.5f, 1f);
            return raw;
        }

        private static void SetPortraitTexture(RawImage image, Texture2D texture)
        {
            image.texture = texture;
            var fitter = image.GetComponent<AspectRatioFitter>();
            if (texture != null) fitter.aspectRatio = (float)texture.width / texture.height;
        }

        private static void FitImageToParent(RawImage image)
        {
            if (image.texture == null) return;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)image.texture.width / image.texture.height;
        }

        private static void CropPortraitToSquare(RawImage image) => CropPortrait(image, 1f);

        // 正方形保留全宽和上方 75%。股东会的横框以该区域中心取景，兼顾发顶与下巴。
        internal static bool TryFrameBust(RawImage image, float frameAspect, bool isReaction = false)
        {
            var texture = image.texture;
            if (texture == null || (!isReaction && !BuiltInBusts.Contains(texture))) return false;
            float aspect = (float)texture.width / texture.height;
            float width = Mathf.Min(1f, frameAspect / aspect);
            float height = Mathf.Min(1f, aspect / frameAspect);
            float top = Mathf.Max(0f, (.75f - height) * .5f);
            image.uvRect = new Rect((1f - width) * .5f, 1f - top - height, width, height);
            return true;
        }

        private static void CropPortrait(RawImage image, float frameAspect)
        {
            if (image.texture == null || TryFrameBust(image, frameAspect)) return;
            if (image.texture.width == image.texture.height && frameAspect == 1f) return;
            var crop = new Rect(.12f, .48f, .76f, .5f);
            float aspect = (float)image.texture.width / image.texture.height;
            float width = Mathf.Min(crop.width, crop.height * frameAspect / aspect);
            float height = width * aspect / frameAspect;
            image.uvRect = new Rect(crop.center.x - width * .5f, crop.center.y - height * .5f, width, height);
        }

        /// <summary>立绘卡片（3:4）。onClick 不为空时可点击，右上角有“点击交谈”小标。unknown = 还不认识，只显示暗色剪影。</summary>
        private RectTransform PortraitCard(Transform parent, NpcDef n, float width, System.Action onClick, bool unknown = false) =>
            PortraitCard(parent, n.Id, n.Name, n.Role, width, onClick, unknown);

        private RectTransform PortraitCard(Transform parent, string portraitId, string title, string subtitle, float width, System.Action onClick, bool unknown = false, string tagText = "交谈")
        {
            var slot = Ui.Size(Ui.Rect(parent, "PortraitSlot"), width, width / NpcPortraitAspect);
            slot.GetComponent<LayoutElement>().minWidth = width;
            Image frame = Ui.Panel(slot, "Portrait", Ui.PanelBg2);
            frame.rectTransform.Fill();
            var frameRatio = frame.gameObject.AddComponent<AspectRatioFitter>();
            frameRatio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            frameRatio.aspectRatio = NpcPortraitAspect;

            var raw = FitPortrait(frame.rectTransform, portraitId, 3);
            var imgRt = raw.rectTransform;
            raw.color = unknown ? new Color(0.12f, 0.12f, 0.14f) : Color.white;
            if (raw.texture == null)
            {
                raw.color=new Color(.20f,.24f,.26f);
                var head=Ui.Panel(imgRt,"PortraitPlaceholderHead",new Color(.56f,.60f,.58f));
                head.raycastTarget=false;head.rectTransform.anchorMin=new Vector2(.36f,.58f);head.rectTransform.anchorMax=new Vector2(.64f,.82f);head.rectTransform.offsetMin=head.rectTransform.offsetMax=Vector2.zero;
                var shoulders=Ui.Panel(imgRt,"PortraitPlaceholderBody",new Color(.40f,.49f,.47f));
                shoulders.raycastTarget=false;shoulders.rectTransform.anchorMin=new Vector2(.19f,.17f);shoulders.rectTransform.anchorMax=new Vector2(.81f,.56f);shoulders.rectTransform.offsetMin=shoulders.rectTransform.offsetMax=Vector2.zero;
            }

            if (onClick != null && !unknown)
            {
                var b = imgRt.gameObject.AddComponent<Button>();
                b.targetGraphic = raw;
                Ui.SteadyButtonFeedback(b);
                b.onClick.AddListener(() => onClick());
            }

            Image bar = Ui.Panel(frame.transform, "Caption", new Color(0, 0, 0, 0.62f));
            bar.raycastTarget = false;
            bar.rectTransform.Anchor(0, 0, 1, 0, 3, 3, 3, -34);
            Text cap = Ui.Label(bar.transform, unknown ? "？？？" : $"<b>{title}</b>　<size=15>{subtitle}</size>", 18, TextAnchor.MiddleCenter);
            cap.raycastTarget = false;
            cap.rectTransform.Fill(2);

            if (onClick != null && !unknown && !string.IsNullOrEmpty(tagText))
            {
                Image tag = Ui.Panel(frame.transform, "Tag", Ui.ButtonHot);
                tag.raycastTarget = false;
                tag.rectTransform.Anchor(1, 1, 1, 1, -96, -30, 6, 6);
                Text t = Ui.Label(tag.transform, tagText, 14, TextAnchor.MiddleCenter, Ui.TextColor);
                t.raycastTarget = false;
                t.rectTransform.Fill(1);
            }
            return frame.rectTransform;
        }

        private static string PersonNameWithKolBadge(string personId, string name) =>
            KolMarket.Get(personId) == null ? name
                : $"{name}  <size=15><color=#{ColorUtility.ToHtmlStringRGB(Ui.Accent)}>KOL</color></size>";

        private RectTransform PersonSummary(Transform parent, string personId, string name, string detail, int height = 54,
            System.Action onClick = null, Color? ink = null, Color? muted = null)
        {
            var row = Ui.Row(parent, height, 9);
            PortraitThumb(row, personId, Mathf.Min(48, height - 4), onClick);
            string secondary = ColorUtility.ToHtmlStringRGB(muted ?? Ui.Dim);
            var label = Ui.Label(row, $"<b>{name}</b>\n<size=15><color=#{secondary}>{detail}</color></size>", 17, color: ink);
            Ui.Size(label, -1, -1, 1);
            return row;
        }

        /// <summary>小头像（截取立绘上半部分的脸）。</summary>
        private void PortraitThumb(Transform parent, NpcDef n, float size, System.Action onClick = null)
            => PortraitThumb(parent, n.Id, size, onClick);

        private RawImage PortraitThumb(Transform parent, string portraitId, float size, System.Action onClick, bool dimmed = false)
        {
            Image frame = Ui.Panel(parent, "Thumb", Ui.PanelBg2);
            Ui.Size(frame, size, size);
            frame.GetComponent<LayoutElement>().minWidth = size;
            RectTransform imgRt = Ui.Rect(frame.transform, "Image");
            imgRt.anchorMin = imgRt.anchorMax = Vector2.one * .5f;
            imgRt.sizeDelta = Vector2.one * (size - 4f);
            var raw = imgRt.gameObject.AddComponent<RawImage>();
            raw.texture = PortraitForPerson(portraitId);
            CropPortraitToSquare(raw);
            if (dimmed) raw.color = new Color(.52f, .52f, .52f);
            if (raw.texture == null)
            {
                raw.color=new Color(.20f,.24f,.26f);
                var head=Ui.Panel(imgRt,"PortraitPlaceholderHead",new Color(.56f,.60f,.58f));
                head.raycastTarget=false;head.rectTransform.anchorMin=new Vector2(.36f,.58f);head.rectTransform.anchorMax=new Vector2(.64f,.82f);head.rectTransform.offsetMin=head.rectTransform.offsetMax=Vector2.zero;
                var shoulders=Ui.Panel(imgRt,"PortraitPlaceholderBody",new Color(.40f,.49f,.47f));
                shoulders.raycastTarget=false;shoulders.rectTransform.anchorMin=new Vector2(.19f,.17f);shoulders.rectTransform.anchorMax=new Vector2(.81f,.56f);shoulders.rectTransform.offsetMin=shoulders.rectTransform.offsetMax=Vector2.zero;
            }
            if (onClick != null)
            {
                var b = imgRt.gameObject.AddComponent<Button>();
                b.targetGraphic = raw;
                b.onClick.AddListener(() => onClick());
            }
            return raw;
        }

        // ---------- 店里的人 ----------

        /// <summary>
        /// 左栏显示实际到场的人，值班人员和本次同行者排在前面。返回右侧商品或服务容器。
        /// </summary>
        private RectTransform BuildRosterFrame(Window w, Place p, float bodyHeight, bool scrollGoods = false, float rosterWidth = 210)
        {
            var locations = p.Kind == PlaceKind.Wholesaler ? S.WholesaleStallsAt(p) : new[] { p };
            var present = locations.SelectMany(place => S.PeopleInPlace(place.Id))
                .Where(person => S.CityPerson(person.PersonId) != null && ShowVenueOrderRosterPerson(w, person)).ToArray();
            var activity = S.RunningCityActivity is CityActivity running && running.VenueId == p.Id
                ? running : S.PendingVenueActivity(p);

            var body=Ui.Row(w.Content,bodyHeight,12);
            var people = Ui.FlatPanel(body, "People", Ui.PanelBg2).rectTransform;
            Ui.VList(people, 6, 8);
            // Override the vertical group's flexible width: the roster must not share
            // spare horizontal space with the goods column, especially with a ScrollRect.
            var peopleSize=Ui.Size(people,rosterWidth,-1,0).GetComponent<LayoutElement>();
            peopleSize.minWidth=rosterWidth;
            bool fishing = p.Id == GameSession.FishingVenueId;
            bool hospital = p.Business == GameSession.HospitalBusiness;
            bool sport = p.Business is "venue_court" or "venue_golf";
            var heading = Ui.Label(people, GameText.Translate(fishing ? "钓场在场人物" : sport ? "场地在场人物" : hospital ? "医院在场人物" : "店内在场人物"), 17);
            heading.fontStyle = FontStyle.Bold;
            Ui.Size(heading).GetComponent<LayoutElement>().minHeight = 28;
            float portraitArea = Mathf.Max(140, bodyHeight - 50);
            float portraitWidth = rosterWidth >= 190 ? 100 : 82;
            float portraitRowHeight = portraitWidth * 4f / 3f + 64;
            bool compact = p.Kind == PlaceKind.Wholesaler
                || present.Length > 1 && present.Length * (portraitRowHeight + 4) + 8 > portraitArea;
            var portraits = Ui.Scroll(people);
            var portraitScroll = portraits.parent.parent.gameObject.AddComponent<LayoutElement>();
            portraitScroll.preferredHeight = 0;
            portraitScroll.flexibleHeight = 1;
            if (S.NpcVenueStaffingBlocker(p) is string staffing)
                Para(portraits, GameText.Translate(staffing), 16, Ui.Warn);
            else if (present.Length == 0) Para(portraits, GameText.Translate("此刻没有其他人在场。"), 16, Ui.Dim);
            bool OnDuty(CityPersonState person) => S.IsOnDutyVenueNpc(S.City.GetPlace(person.LocationPlaceId), person)
                || (_venueWalkInOrder?.Window == w && person.Task == CityPersonTask.Working);
            bool Companion(CityPersonState person) => activity?.Participants.Any(participant =>
                participant.PersonId == person.PersonId && participant.Phase != CityParticipantPhase.Left) == true;
            bool sponsorGuide = p.Id == GameSession.VenueSponsorGuidePlaceId;
            bool GuideContact(CityPersonState person) => sponsorGuide && person.PersonId == GameSession.VenueSponsorGuidePersonId;
            bool guideTalk = sponsorGuide && S.VenueSponsorGuideStep == SponsorGuideStep.Talk;
            foreach (var state in present.OrderByDescending(person => guideTalk && GuideContact(person))
                         .ThenByDescending(OnDuty).ThenByDescending(Companion))
            {
                string id=state.PersonId;var def=S.CityPerson(id);
                bool onDuty = OnDuty(state);
                bool companion = Companion(state);
                string role = onDuty ? GameText.Format("{0} · 值班", GameText.Translate(S.CityPersonRole(id)))
                    : GameText.Translate(companion ? "同行" : S.CityPersonRole(id));
                if (id == "lin" && p.Kind == PlaceKind.Wholesaler && MarketFriendHere && S.Clock.Today.TotalDays == 0)
                    role = GameText.Translate("发小 · 聊聊今天的行情？");
                string tooltip = GameText.Translate(CanTalkToScenePerson(id) ? "当面交谈" : "查看人物资料");
                string controlId = GuideContact(state) ? SponsorGuidePortraitControl : null;
                if (compact)
                    BuildCompactRosterPerson(portraits, id, GameText.Translate(def.Name), role,
                        onDuty ? Ui.Accent : companion ? Ui.Good : Ui.Dim, tooltip, controlId);
                else
                    OrgNode(portraits, id, GameText.Translate(def.Name), role, onDuty, false,
                        () => OpenCityPerson(id), portraitWidth, rosterWidth - 42, tooltip, controlId);
            }
            var center=Ui.Rect(body,"Goods");Ui.VList(center,6,0);
            var goodsSize=Ui.Size(center,0,-1,1).GetComponent<LayoutElement>();
            goodsSize.minWidth=0;
            if (!scrollGoods) return center;
            // The roster row has a fixed height. Its product column needs its own viewport;
            // overflow inside a plain layout group is invisible to the window's outer scroll.
            var goods=Ui.Scroll(center);
            var area=(RectTransform)goods.parent.parent;
            area.name="PlaceGoodsScroll";
            var size=area.gameObject.AddComponent<LayoutElement>();
            size.minHeight=0;size.preferredHeight=0;size.flexibleHeight=1;
            return goods;
        }

        private void BuildCompactRosterPerson(Transform parent, string personId, string name, string role,
            Color roleInk, string tooltip, string controlId)
        {
            var row = Ui.Row(parent, -1, 8);
            row.name = controlId ?? "RosterPerson_" + personId;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(7, 7, 6, 6);
            layout.childForceExpandHeight = false;
            var paper = row.gameObject.AddComponent<Image>();
            Ui.StylePaperRow(paper, selected: false);
            Ui.FlatBorder(paper, Ui.FlatCardEdge);

            var portrait = PortraitThumb(row, personId, 46, null);
            var copy = Ui.Size(Ui.Rect(row, "RosterPersonText"), 0, -1, 1);
            Ui.VList(copy, 2, 0);
            Ui.Label(copy, name, 18).fontStyle = FontStyle.Bold;
            Ui.Label(copy, role, 16, color: roleInk);

            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = portrait;
            Ui.SteadyButtonFeedback(button);
            button.onClick.AddListener(() => OpenCityPerson(personId));
            button.Tip(name + "\n" + role + "\n" + tooltip);
        }

        private void OrgNode(Transform parent, string portraitId, string name, string title, bool top, bool locked,
            System.Action onClick, float portraitWidth = 44, float columnWidth = 72, string tooltip = null, string controlId = null)
        {
            float portraitHeight = portraitWidth / NpcPortraitAspect;
            RectTransform row = Ui.Row(parent, portraitHeight + 64, 0);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            RectTransform col = Ui.Rect(row, "Node");
            Ui.VList(col, 1, 0);
            Ui.Size(col, columnWidth, -1, 0);
            col.GetComponent<LayoutElement>().minWidth = columnWidth;

            RectTransform holder = Ui.Rect(col, "Holder");
            var holderRow = holder.gameObject.AddComponent<HorizontalLayoutGroup>();
            holderRow.childAlignment = TextAnchor.MiddleCenter;
            holderRow.childControlWidth = true;
            holderRow.childControlHeight = true;
            holderRow.childForceExpandWidth = false;
            holderRow.childForceExpandHeight = false;
            Ui.Size(holder, -1, portraitHeight + 2);

            Color frameColor = locked ? new Color(0.3f, 0.32f, 0.36f) : top ? new Color(0.88f, 0.70f, 0.28f) : new Color(0.42f, 0.5f, 0.6f);
            Image frame = Ui.Panel(holder, "Frame", frameColor);
            Ui.Size(frame, portraitWidth, portraitHeight);
            frame.GetComponent<LayoutElement>().minWidth = portraitWidth;
            var raw = FitPortrait(frame.rectTransform, portraitId, 2);
            var imgRt = raw.rectTransform;
            raw.color = locked ? new Color(0.1f, 0.1f, 0.12f) : Color.white;
            if (raw.texture == null)
            {
                raw.color=new Color(.20f,.24f,.26f);
                var head=Ui.Panel(imgRt,"PortraitPlaceholderHead",new Color(.56f,.60f,.58f));
                head.raycastTarget=false;head.rectTransform.anchorMin=new Vector2(.36f,.58f);head.rectTransform.anchorMax=new Vector2(.64f,.82f);head.rectTransform.offsetMin=head.rectTransform.offsetMax=Vector2.zero;
                var shoulders=Ui.Panel(imgRt,"PortraitPlaceholderBody",new Color(.40f,.49f,.47f));
                shoulders.raycastTarget=false;shoulders.rectTransform.anchorMin=new Vector2(.19f,.17f);shoulders.rectTransform.anchorMax=new Vector2(.81f,.56f);shoulders.rectTransform.offsetMin=shoulders.rectTransform.offsetMax=Vector2.zero;
            }
            if (onClick != null && !locked)
            {
                var b = imgRt.gameObject.AddComponent<Button>();
                b.targetGraphic = raw;
                Ui.SteadyButtonFeedback(b);
                b.onClick.AddListener(() => onClick());
                if (tooltip != null) b.Tip(tooltip);
                if (controlId != null) b.name = controlId;
            }

            Ui.Size(Ui.Label(col, $"<b>{name}</b>", 14, TextAnchor.MiddleCenter), -1, 20);
            Ui.Size(Ui.Label(col, title, 13, TextAnchor.UpperCenter, top ? Ui.Accent : Ui.Dim), -1, 32);
        }

        /// <summary>上下级之间的连线。</summary>
        private void OrgLink(Transform parent)
        {
            RectTransform row = Ui.Row(parent, 12, 0);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Image line = Ui.Panel(row, "Link", Ui.Edge);
            Ui.Size(line, 2, 12);
        }

        // ---------- 对话框 ----------

        private const string DialogueInviteActivity = "DialogueInviteActivity";

        private const string DialogueBargain = "bargain";

        private sealed class TalkOpt
        {
            public string Label, Blocker, Detail, Id;
            public bool Hot, SeparateBlocker, Invitation, Mainline;
            public System.Action Act;
        }

        private sealed class TalkCtx
        {
            private string _reply;
            public Window W;
            public string ReadingText, ReadingSpeaker;
            public int ReadingOffset;
            public string SpeakerId;
            public EventCgFrame Illustration;
            public bool ShowRelationshipReaction, AlternateRelationshipReaction;
            public TalkOpt[] Replies;
            public bool AwaitingDecision;
            public int LastRelation;
            public string Badge;
            public bool FeedbackPending;
            public string ExitLabel { get; private set; }
            public string Reply
            {
                get => _reply;
                set
                {
                    _reply = value;
                    ReadingOffset = 0;
                }
            }

            public void Show(string text, params TalkOpt[] replies) =>
                SetPage(text, replies.Length > 0 ? replies : null, null);

            public void Finish(string text, string exitLabel) => SetPage(text, null, exitLabel);

            private void SetPage(string text, TalkOpt[] replies, string exitLabel)
            {
                Reply = text;
                Replies = replies;
                ExitLabel = exitLabel;
                if (W == null) return;
                FeedbackPending = true;
                W.ResetScrollOnRebuild = true;
                W.Rebuild();
            }
        }

        private Window OpenDialogue(string portraitId, string name, string role, string greeting,
            System.Func<TalkCtx, List<TalkOpt>> makeOptions, string firstReply = null, System.Action onClosed = null,
            bool remote = false, System.Action<TalkCtx> start = null, string badge = null)
        {
            var ctx = new TalkCtx { Reply = firstReply, Badge = badge, LastRelation = S.Relation(portraitId) };
            start?.Invoke(ctx);
            bool illustratedScene = ctx.Illustration != null;
            int dialogueHeight = illustratedScene ? 650 : 520;
            var dialogue = OpenWindow(name + "　" + role, illustratedScene ? 1170 : 930, dialogueHeight, w =>
            {
                ctx.W = w;
                w.DialoguePreviousPage = w.DialogueNextPage = null;
                if (w.TitleText != null) w.TitleText.text = GameText.Translate(name) + "　" + GameText.Translate(role);
                var panel = (RectTransform)w.Content.parent;
                if (makeOptions != null)
                {
                    w.LiveConversation = true;
                    w.LiveKey = () => ConversationViewKey(portraitId) + "|" + S.MarketTalkBlocker(portraitId, remote)
                        + "|" + S.PersonBarBuzzed(ctx.SpeakerId ?? portraitId);
                    w.LiveStamp = w.LiveKey();
                }
                string speakerId = ctx.SpeakerId ?? portraitId;
                string speakerName = speakerId == portraitId ? name : S.CityPerson(speakerId)?.Name ?? speakerId;
                string speakerRole = speakerId == portraitId ? role : S.CityPersonRole(speakerId);
                if (!illustratedScene && ctx.Illustration == null)
                {
                    DockDialogue(w, panel, true);
                    BuildBottomDialogue(w, ctx, portraitId, speakerId, speakerName, speakerRole, greeting, remote, makeOptions);
                    return;
                }
                if (!illustratedScene) DockDialogue(w, panel, false);
                w.Content.GetComponent<VerticalLayoutGroup>().enabled = true;
                w.DialogueKeys = null;
                const int eventHeight = 650, illustrationHeight = 340;
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, eventHeight);

                var frame = Ui.Panel(w.Content, "DialogueReadingPanel", Ui.FlatWellEdge);
                frame.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
                var reading = Ui.Row(frame.transform, -1, 1).Fill(1);
                var identity = Ui.Panel(reading, "DialogueIdentity", Ui.PanelBg2);
                Ui.Size(identity, ctx.Illustration == null ? 184 : 630, -1, 0);
                var identityLayout = Ui.VList(identity.rectTransform, 5, 12);
                identityLayout.childAlignment = TextAnchor.MiddleCenter;
                if (ctx.Illustration == null || BuildEventCg(identity.transform, ctx.Illustration, illustrationHeight) == null)
                {
                    var portrait = PortraitCard(identity.transform, speakerId, speakerName, "", 148,
                        () => OpenCityPersonProfile(speakerId, fromConversation: true), tagText: null);
                    portrait.Find("Caption").gameObject.SetActive(false);
                    portrait.GetComponentInChildren<Button>().Tip(GameText.Translate("查看人物资料"));
                    if (ctx.ShowRelationshipReaction)
                    {
                        var reaction = ctx.AlternateRelationshipReaction
                            ? Resources.Load<Texture2D>("RelationshipPortraits/Alternate/" + speakerId) : null;
                        reaction ??= Resources.Load<Texture2D>("RelationshipPortraits/Reaction/" + speakerId);
                        if (reaction != null) SetPortraitTexture(portrait.GetComponentInChildren<RawImage>(), reaction);
                    }
                }
                Ui.Label(identity.transform, PersonNameWithKolBadge(speakerId, GameText.Translate(speakerName)), 22, TextAnchor.MiddleCenter, Ui.Accent).fontStyle = FontStyle.Bold;
                Ui.Label(identity.transform, ProfileRoleText(speakerRole), 15, TextAnchor.MiddleCenter, Ui.Dim);
                Ui.Label(identity.transform, GameText.Translate("熟悉度") + " " + S.Relation(speakerId), 16, TextAnchor.MiddleCenter, Ui.Good);
                if (S.IsPlayerPartner(speakerId)) Ui.Label(identity.transform, GameText.Translate("你的伴侣"), 16, TextAnchor.MiddleCenter, Ui.Accent);

                var speech = Ui.Panel(reading, "DialogueSpeech", Ui.FlatWell);
                Ui.Size(speech, -1, -1, 1);
                ctx.AwaitingDecision = false;
                var options = ctx.Replies == null && ctx.ExitLabel == null ? makeOptions?.Invoke(ctx) : null;
                var mainline = options?.Where(opt => opt.Mainline).ToArray();
                int mainlineHeight = mainline == null || mainline.Length == 0 ? 0 : mainline.Length <= 2 ? 48 : 102;
                var line = DialogueSpeechLabel(speech.transform, 22);
                float textBottom = 18 + mainlineHeight;
                line.rectTransform.Anchor(0, 0, 1, 1, 18, textBottom, 18, 18);
                bool nearby = remote || S.CityPersonState(portraitId) == null || S.CitySamePlace(portraitId);
                string district = options != null && ctx.Reply == null ? DistrictDialogueContext(portraitId, remote) : null;
                string currentGreeting = S.PartnerConversation(portraitId) ?? greeting;
                string text = ctx.Reply ?? (nearby ? district ?? currentGreeting : "对方已经离开了，等下次见面再聊吧。");
                text = Ui.EmphasizeReading(GameText.Dialogue(text)) ?? "";
                var mainlineControls = mainlineHeight > 0 ? BuildDialogueMainline(speech.transform, mainline, mainlineHeight) : null;
                var actions = options == null ? ctx.Replies : options.Where(opt => !opt.Mainline).ToArray();
                var footer = ctx.Replies != null || ctx.AwaitingDecision
                    ? BuildDialogueReplies(w, actions, eventHeight, ctx.Illustration == null ? 330 : illustrationHeight + 124)
                    : BuildDialogueFooter(w, actions, ctx.ExitLabel ?? "结束对话");
                w.Content.ForceUpdateRectTransforms();
                LayoutRebuilder.ForceRebuildLayoutImmediate(w.Content);
                LayoutRebuilder.ForceRebuildLayoutImmediate(reading);
                var textSize = line.rectTransform.rect.size;
                if (DialogueTextHeight(line, text, textSize.x) > textSize.y)
                {
                    line.rectTransform.Anchor(0, 0, 1, 1, 18, textBottom + DialoguePageBarHeight, 18, 18);
                    textSize.y -= DialoguePageBarHeight;
                }
                if (!ShowDialoguePage(w, ctx, speakerId, line, text, textSize.x, textSize.y, speech.transform, textBottom, 18))
                {
                    HideDialogueControls(mainlineControls);
                    HideDialogueControls(footer);
                }
            }, true, true, () =>
            {
                if (_sceneConversation is { } bubble && bubble.Window == ctx.W) bubble.ClosedAt = Time.unscaledTime;
                onClosed?.Invoke();
            }, scrollContent: false, showTitleBar: false, bottomDocked: !illustratedScene);
            if (!remote && ctx.W == dialogue && !dialogue.Closed && !string.IsNullOrEmpty(portraitId) && S.CitySamePlace(portraitId))
                _sceneConversation = new SceneConversation
                {
                    Window = dialogue, Session = S, OpenedAt = Time.unscaledTime,
                    Speaker = () => ctx.SpeakerId ?? portraitId, Reaction = () => ctx.ShowRelationshipReaction
                };
            else _sceneConversation = null;
            return dialogue;
        }

        private static RectTransform BuildDialogueMainline(Transform speech, TalkOpt[] options, int height)
        {
            var strip = Ui.Rect(speech, "DialogueMainline").Anchor(0, 0, 1, 0, 18, 14, 18, -14 - height);
            var layout = Ui.Row(strip, -1, 10).Fill();
            var mainline = Ui.Label(layout, GameText.Translate("主线"), 16, color: Ui.Accent);
            Ui.Size(mainline, Mathf.Max(44, mainline.preferredWidth + 4));
            RectTransform actions;
            if (options.Length > 4)
            {
                actions = Ui.Scroll(layout);
                Ui.Size(actions.GetComponentInParent<ScrollRect>().GetComponent<Image>(), 0, -1, 1);
            }
            else
            {
                actions = Ui.Size(Ui.Rect(layout, "MainlineActions"), 0, -1, 1);
                Ui.VList(actions, 6);
            }
            var list = actions.GetComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset();
            list.spacing = 6;
            for (int i = 0; i < options.Length; i += 2)
            {
                var row = Ui.Row(actions, 48);
                BuildTalkOption(row, options[i], 280, 48);
                if (i + 1 < options.Length) BuildTalkOption(row, options[i + 1], 280, 48);
            }
            return strip;
        }

        private static RectTransform BuildDialogueReplies(Window w, TalkOpt[] options, int dialogueHeight, int readingHeight)
        {
            const int gap = 6;
            const int rowHeight = 40;
            var footer = Ui.Rect(w.Content, "DialogueFooter");
            var actions = Ui.Rect(footer, "DialogueOptions");
            Ui.VList(actions, gap, 0);
            var buttons = options.Select(option => BuildTalkOption(actions, option, -1, rowHeight, fullRow: true)).ToArray();

            var layout = w.Content.GetComponent<VerticalLayoutGroup>();
            float width = w.Content.rect.width - layout.padding.horizontal;
            float listHeight = MeasureRows(width);
            float footerHeight = Mathf.Max(2 * rowHeight + gap, listHeight);
            float reservedHeight = readingHeight + layout.padding.vertical + layout.spacing;
            var panel = (RectTransform)w.Content.parent;
            float maxHeight = w.Root.rect.height - 32 - 2 * Mathf.Abs(panel.anchoredPosition.y);
            float height = Mathf.Clamp(reservedHeight + footerHeight, dialogueHeight, Mathf.Max(dialogueHeight, maxHeight));
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            float availableHeight = height - reservedHeight;
            Ui.Size(footer, -1, Mathf.Min(footerHeight, availableHeight));

            if (listHeight <= availableHeight)
                actions.Anchor(0, 0, 1, 0, 0, 0, 0, -listHeight);
            else
            {
                var content = Ui.Scroll(footer);
                content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset();
                var scroll = content.GetComponentInParent<ScrollRect>();
                ((RectTransform)scroll.transform).Fill();
                actions.SetParent(content, false);
                MeasureRows(width + scroll.viewport.offsetMax.x);
            }
            return footer;

            float MeasureRows(float listWidth)
            {
                float total = Mathf.Max(0, buttons.Length - 1) * gap;
                foreach (var button in buttons)
                {
                    var caption = button.GetComponentInChildren<Text>();
                    var rect = caption.rectTransform;
                    float textWidth = listWidth - rect.offsetMin.x + rect.offsetMax.x;
                    var settings = caption.GetGenerationSettings(new Vector2(textWidth, 0));
                    float textHeight = caption.cachedTextGeneratorForLayout.GetPreferredHeight(caption.text, settings) / caption.pixelsPerUnit;
                    float buttonHeight = Mathf.Max(rowHeight, Mathf.Ceil(textHeight) + rect.offsetMin.y - rect.offsetMax.y);
                    Ui.Size(button, -1, buttonHeight);
                    total += buttonHeight;
                }
                return total;
            }
        }

        private static RectTransform BuildDialogueFooter(Window w, IReadOnlyList<TalkOpt> options, string exitLabel)
        {
            const int columns = 5;
            const int optionWidth = 140;
            const int rowHeight = 40;
            const int gap = 6;
            const int endWidth = 146;
            const int visibleRows = 2;
            var invitation = options?.FirstOrDefault(opt => opt.Id == DialogueInviteActivity);
            if (invitation != null)
                options = options.Where(opt => opt.Id != DialogueInviteActivity).ToArray();

            int count = options?.Count ?? 0;
            int rows = (count + columns - 1) / columns;
            bool sharesBottomRow = invitation != null && rows == visibleRows && count < columns * visibleRows;
            int reservedBottom = invitation != null && !sharesBottomRow ? rowHeight + gap : 0;
            int footerRows = reservedBottom > 0 && rows >= visibleRows ? visibleRows + 1 : visibleRows;
            int footerHeight = footerRows * rowHeight + (footerRows - 1) * gap;
            var footer = Ui.Size(Ui.Rect(w.Content, "DialogueFooter"), -1, footerHeight);
            if (exitLabel != null)
            {
                var end = Ui.Button(footer, GameText.Translate(exitLabel), w.Close, 17, Ui.ButtonDanger);
                end.name = "DialogueEnd";
                ((RectTransform)end.transform).Anchor(1, 0, 1, 0, -endWidth, 0, 0, -rowHeight);
            }
            if (invitation != null)
                BuildTalkOption(footer, invitation, optionWidth, rowHeight).Anchor(0, 0, 0, 0, 0, 0, -optionWidth, -rowHeight);
            if (count == 0) return footer;

            RectTransform actions;
            RectTransform optionsArea;
            if (rows > visibleRows)
            {
                actions = Ui.Scroll(footer);
                optionsArea = (RectTransform)actions.GetComponentInParent<ScrollRect>().transform;
            }
            else
            {
                optionsArea = actions = Ui.Rect(footer, "DialogueOptions");
                Ui.VList(actions);
            }
            optionsArea.name = "DialogueOptions";
            int reservedTop = invitation == null && rows == 1 ? rowHeight + gap : 0;
            optionsArea.Anchor(0, 0, 1, 1, 0, reservedBottom, exitLabel != null ? endWidth + gap : 0, reservedTop);
            var list = actions.GetComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset();
            list.spacing = gap;

            for (int i = 0; i < count; i += columns)
            {
                var row = Ui.Row(actions, rowHeight, gap);
                row.name = "DialogueOptionRow";
                if (sharesBottomRow && i == columns)
                    row.GetComponent<HorizontalLayoutGroup>().padding.left = optionWidth + gap;
                for (int j = i; j < Mathf.Min(i + columns, count); j++)
                    BuildTalkOption(row, options[j], optionWidth, rowHeight);
            }
            return footer;
        }

        private static RectTransform BuildTalkOption(Transform row, TalkOpt opt, int width, int height, bool fullRow = false)
        {
            string captionText = GameText.Translate(opt.Label);
            string note = TalkOptionNote(opt);
            string label = opt.Invitation ? "＋ " + captionText : captionText;
            if (note != null && !opt.SeparateBlocker
                && (fullRow || (label.Length * 17 <= width - 28 && note.Length * 15 <= width - 28)))
                label += "\n<size=15><color=#7A7268>" + note + "</color></size>";
            Color fill = opt.Mainline || opt.Invitation ? Ui.ButtonHot : Ui.ButtonBg;
            var button = Ui.Size(Ui.Button(row, label, opt.Act, 16, fill, opt.Blocker == null), width, height, 0);
            var caption = button.GetComponentInChildren<Text>();
            caption.rectTransform.Anchor(0, 0, 1, 1, 14, 6, 14, 6);
            caption.lineSpacing = .92f;
            if (fullRow) caption.alignment = TextAnchor.MiddleLeft;
            else caption.verticalOverflow = VerticalWrapMode.Truncate;
            if (opt.Id != null) button.name = opt.Id;
            if (note != null) button.Tip(captionText + "\n" + note);
            else if (!fullRow && label.Length * 16 > width - 8) button.Tip(captionText);
            return (RectTransform)button.transform;
        }

        private static string TalkOptionNote(TalkOpt option)
        {
            string blocker = GameText.Translate(option.Blocker);
            if (option.Detail == null) return blocker;
            return blocker == null ? option.Detail : option.Detail + " · " + blocker;
        }

        public void OpenPersonDialogue(string personId,Place place=null,Window parent=null,string firstReply=null,StaffDef staff=null,PlaceRoster roster=null,System.Action onClosed=null,int initialPage=0,bool remote=false,string badge=null)
        {
            var definition=S.CityPerson(personId);var npc=Npcs.All.FirstOrDefault(n=>n.Id==personId);
            staff=staff??Rosters.Get(personId)??Residents.Get(personId)?.Person;
            if(staff==null&&Npcs.Get(personId)==null&&definition!=null)staff=definition.Staff;
            if(definition==null&&npc==null&&staff==null){Toast("暂时找不到这个人物。");return;}
            if (!remote && _ctrl.InVisit && _ctrl.VisitRoom?.CanReachResident(personId) != true)
            {
                Toast("请走到住户身边再交谈。");
                return;
            }
            if(remote){string why=S.RemoteConversationBlocker(personId);if(why!=null){Toast(why);return;}}
            else if(definition!=null&&!S.CitySamePlace(personId)){OpenCityPersonProfile(personId,onClosed);return;}
            if (!remote && !RequireBarSeat()) return;
            if (!remote) _ctrl.GreetScenePerson(personId);
            string name=definition?.Name??npc?.Name??staff.Name;
            string role=definition!=null?S.CityPersonRole(personId):npc?.Role??staff.Role;
            string greeting = S.HasGreeted(personId)
                ? npc?.Intro ?? staff?.LineFor(S.Clock.Today.TotalDays) ?? "找我有事？"
                : name + "抬起头。";
            if (firstReply == null && S.FriendOpener(personId) is string opener)
                greeting = opener;
            if (remote) S.ReadFriendMessage(personId);
            bool creatorChoice = initialPage == 3;
            bool discussingPeople = false;
            bool confirmingBreakup = false;
            var dialogue = OpenDialogue(personId, name, role + (remote ? " · 电话" : ""), greeting, ctx =>
            {
                var options = new List<TalkOpt>();
                bool near = !remote && (definition == null || S.CitySamePlace(personId));
                bool canTalk = remote || near;
                void Reply(string text)
                {
                    ctx.Illustration = null;
                    ctx.ShowRelationshipReaction = false;
                    ctx.Show(text);
                    parent?.RequestRebuild();
                }
                void ReplyReaction(string text)
                {
                    ctx.Illustration = null;
                    ctx.ShowRelationshipReaction = true;
                    ctx.AlternateRelationshipReaction = true;
                    ctx.Show(text);
                    parent?.RequestRebuild();
                }
                if (confirmingBreakup)
                {
                    ctx.AwaitingDecision = true;
                    options.Add(new TalkOpt { Label = "继续相处", Act = () =>
                    {
                        confirmingBreakup = false;
                        Reply(S.PartnerConversation(personId));
                    } });
                    options.Add(new TalkOpt { Label = "确认分手", Blocker = near ? null : "需要当面交谈", Act = () =>
                    {
                        confirmingBreakup = false;
                        if (S.IsPlayerPartner(personId) && S.EndRomance())
                            Reply("我明白了。以后见面，还是可以像朋友一样聊聊。");
                        else ctx.W.Rebuild();
                    } });
                    return options;
                }
                if (!creatorChoice && !discussingPeople)
                {
                    if (S.KolAmbassadorAccessBlocker == null && KolMarket.Get(personId) != null && S.IsMet(personId))
                        options.Add(new TalkOpt { Label = "谈品牌代言与直播", Blocker = canTalk ? null : "对方已离开",
                            Act = () => OpenKolNegotiation(personId, ctx.W, remote) });
                    if (Creators.Get(personId) != null && S.IsMet(personId) && S.HasMcn)
                        options.Add(new TalkOpt { Label = "谈MCN合作", Blocker = canTalk ? null : "对方已离开",
                            Act = () => OpenCreatorRelations(personId, ctx.W) });
                }
                AddDistrictDialogue(options,personId,remote,near,ctx,Reply);
                if(S.CommunitySearchActive)
                    for(int i=0;i<3;i++)
                        if(GameSession.CommunityLeadPerson(i)==personId&&!S.CommunityHasClue(i))
                        {
                            int lead=i;
                            if (S.CommunityLeadAppointment(lead) is CityActivity scheduled)
                                options.Add(new TalkOpt { Label = "查看已约活动", Mainline = true, Hot = true,
                                    Act = () => OpenCityActivityDetail(scheduled.Id) });
                            else if (!S.CommunityHasOuting(lead))
                            {
                                string activityId = GameSession.CommunityLeadActivity(lead);
                                options.Add(new TalkOpt { Label = "邀约 · " + CityLifeCatalog.Activity(activityId).Name,
                                    Mainline = true, Invitation = true, Blocker = canTalk ? S.CityActivityContactBlocker(activityId, personId) : "对方已离开",
                                    Act = () => OpenCityActivityOffer(activityId, personId) });
                            }
                            else options.Add(new TalkOpt {Label="打听旧街图页",Mainline=true,Hot=true,Blocker=canTalk?null:"对方已离开",
                                Act=()=>Reply(S.AskCommunityLead(lead,remote))});
                        }
                if (creatorChoice)
                {
                    ctx.AwaitingDecision = true;
                    foreach (bool support in new[] { true, false })
                    {
                        bool choice = support;
                        options.Add(new TalkOpt {
                            Label = choice ? "先听清顾虑，支持对方自己决定" : "优先抓住增长机会，其他问题以后再说",
                            Blocker = near ? null : "需要当面交谈",
                            Act = () => { if (S.ResolveCreatorStory(personId, choice)) { creatorChoice = false; Reply(choice ? "谢谢你愿意先听我说。" : "我会记住你的想法，也想保留自己的选择。"); } }
                        });
                    }
                    options.Add(new TalkOpt { Label = "我再想想", Act = () => { creatorChoice = false; Reply("好，等你想好了，我们再聊这件事。"); } });
                    return options;
                }
                if (discussingPeople)
                {
                    foreach (var person in S.PersonCircle(personId, GameText.Render))
                    {
                        string targetId = person.PersonId;
                        options.Add(new TalkOpt {
                            Label = "谈谈" + person.Name,
                            Blocker = S.AskAboutOthersBlocker(personId, targetId, remote),
                            Act = () =>
                            {
                                if (S.FriendToIntroduce(personId) is { } contact && contact.PersonId == targetId)
                                {
                                    discussingPeople = false;
                                    OfferIntroduction(ctx, personId, contact, Reply);
                                }
                                else Reply(S.AskAboutPerson(personId, targetId, remote, GameText.Render));
                            }
                        });
                    }
                    options.Add(new TalkOpt { Label = "返回聊天", Act = () => { discussingPeople = false; ctx.W.ResetScrollOnRebuild = true; ctx.W.Rebuild(); } });
                    return options;
                }
                if (near && _ctrl.InPachinkoRoom && S.IsLeisureVenueWorker(S.CityPersonState(personId)))
                    options.Add(new TalkOpt { Label = "买卖弹珠", Blocker = S.PachinkoTradeBlocker, Act = () => OpenPachinkoExchange() });
                options.Add(new TalkOpt { Label = "聊一聊", Hot = true, Blocker = canTalk ? null : "对方已离开",
                    Id = personId == GameSession.VenueSponsorGuidePersonId ? SponsorGuideChatControl : null,
                    Act = () => StartCasualDialogue(ctx, personId, remote, Reply) });
                AddRelationshipStoryOption(options, ctx, personId, remote, Reply, ReplyReaction);
                string topic = S.MarketTalkTopic(personId, place);
                options.Add(new TalkOpt { Label = "交流物价",
                    Blocker = canTalk ? S.MarketTalkBlocker(personId, remote) : "对方已离开",
                    Detail = GameText.Translate(topic ?? "街头传闻") + (S.WillDiscussPrices(personId) ? " · 愿意细聊" : " · 只聊大概"),
                    Act = () => Reply(S.ExchangeMarketTalk(personId, remote, place, text => Ui.Emphasize(text))) });
                options.Add(new TalkOpt { Label = "谈论别人", Blocker = S.AskAboutOthersBlocker(personId,remote:remote), Act = () =>
                {
                    discussingPeople = true;
                    ctx.W.ResetScrollOnRebuild = true;
                    ctx.W.Rebuild();
                } });
                options.Add(new TalkOpt { Label = "送礼", Blocker = !near ? "需要当面送礼" : S.PersonGiftBlocker(personId), Act = () => OpenPersonGiftGrid(personId, name, ctx) });
                if (definition != null)
                    options.Add(new TalkOpt { Id = DialogueInviteActivity, Label = "邀请活动", Invitation = true,
                        Blocker = canTalk ? InvitePanelBlocker(personId) : "对方已离开", Act = () => OpenCityActivityChooser(personId, null, ctx.W) });
                if (S.IsPlayerPartner(personId))
                {
                    options.Add(new TalkOpt { Label = "聊聊心事", Blocker = canTalk ? null : "对方已离开", Act = () => Reply(S.PartnerConversation(personId)) });
                    options.Add(new TalkOpt { Label = "谈谈分手", Blocker = near ? null : "需要当面交谈", Act = () =>
                    {
                        confirmingBreakup = true;
                        ctx.W.ResetScrollOnRebuild = true;
                        Reply("我们要分开吗？");
                    } });
                }
                else if (GameSession.IsRomanceCandidate(personId) && !GameSession.HasRelationshipStory(personId)
                    && S.Relation(personId) >= GameSession.ConfessionMinFamiliarity)
                    options.Add(new TalkOpt { Label = "表白", Hot = true,
                        Blocker = remote ? "需要当面表白" : S.ConfessionBlocker(personId),
                        Act = () =>
                        {
                            string answer = S.ConfessToPerson(personId);
                            if (S.IsPlayerPartner(personId)) ReplyReaction(answer);
                            else Reply(answer);
                        } });
                if (!remote && npc != null && place?.Kind == PlaceKind.Wholesaler)
                    options.Add(BargainAction(npc, place, parent, ctx));
                var creator = S.Creator(personId);
                if (creator != null && S.CreatorStory(creator) != null)
                    options.Add(new TalkOpt { Label = "聊聊最近的心事", Blocker = remote ? "需要当面交谈" : near ? null : "对方已离开", Act = () =>
                    {
                        creatorChoice = true;
                        ctx.W.ResetScrollOnRebuild = true;
                        Reply(S.CreatorStory(creator));
                    } });
                return options;
            }, firstReply, () => { parent?.RequestRebuild(); onClosed?.Invoke(); }, remote: remote, badge: badge,
                start: ctx =>
                {
                    if (remote && initialPage == 0 && firstReply == null && S.IncomingQuestion(personId) is { } chapter)
                        ShowFriendQuestion(ctx, personId, chapter, true, line => { ctx.Show(line); parent?.RequestRebuild(); });
                });
            if (!remote && personId == GameSession.VenueSponsorGuidePersonId && S.VenueSponsorGuidePaused)
                _venueSponsorGuideDialogue = dialogue;
        }

        private string ConversationViewKey(string id) => S.Clock.Today.TotalDays + "|" + S.CitySamePlace(id) + "|" + S.Relation(id)
            + "|" + S.HasGreeted(id) + "|" + S.IsMet(id) + "|" + S.RomanceId + "|" + S.CarriedKg.ToString("R")
            + "|" + S.DistrictAccessTier;

        private void StartCasualDialogue(TalkCtx ctx, string personId, bool remote, System.Action<string> reply)
        {
            var session = S;
            const string photoShopStory = "conversation:landlady-photo-shop";
            if (personId == "landlady" && session.HasGreeted(personId) && !session.Flags.Contains(photoShopStory))
            {
                session.CasualConversation(personId, remote, out _, GameText.Render);
                void Finish(string line)
                {
                    session.Flags.Add(photoShopStory);
                    reply(line);
                }
                ctx.Show("今天路过旧居街，才发现那家老照相馆换招牌了。以前的老板还在门口认出我了。",
                    new TalkOpt { Label = "你以前常去吗？", Act = () =>
                        Finish("你搬来之前，我每年都在那里拍全家福。老板知道我爸坐不久，总把椅子先留给他。"
                            + "\n\n后来人凑不齐，照片也就没再拍了。今天看到他拿着老相机，倒想把家里那几张翻出来看看。") },
                    new TalkOpt { Label = "现在开了家什么店？", Act = () =>
                        Finish("还是照相馆。现在是他女儿看店，顺便帮人把老照片扫进手机里。我的那几张，改日也拿过去试试。") });
                return;
            }
            var line = session.CasualConversation(personId, remote, out var followUp, out var chapter, GameText.Render);
            if (chapter != null)
            {
                ShowFriendQuestion(ctx, personId, chapter, remote, reply);
                return;
            }
            // 人物剧情优先。闲聊里每对熟人只主动提一次，日后仍可通过「谈论别人」问起。
            if (followUp == null && session.FriendToIntroduce(personId) is { } contact &&
                session.Flags.Add($"talk:intro:{personId}:{contact.PersonId}"))
            {
                OfferIntroduction(ctx, personId, contact, reply);
                return;
            }
            string extra = followUp?.Invoke();
            reply(string.IsNullOrEmpty(extra) ? line : GameText.Dialogue(line) + "\n\n" + GameText.Dialogue(extra));
        }

        private void OpenPersonGiftGrid(string personId, string name, TalkCtx ctx)
        {
            string selected = null;
            OpenWindow("送礼给" + name, 760, 650, w =>
            {
                w.LiveConversation = true;
                w.LiveKey = () => ConversationViewKey(personId); w.LiveStamp = w.LiveKey();
                Para(w.Content, "从背包点选一件礼物，再确认赠送。每次送出一件；大米每次送出 0.5 千克。", 17, Ui.Dim);
                var stacks = CollectBag();
                foreach (var stack in stacks)
                    if (S.PersonGiftItemBlocker(personId, stack.Key) != null) stack.Color = new Color(.23f, .25f, .26f);
                BagGrid(w.Content, stacks, Mathf.CeilToInt((float)S.CurrentVehicle.CargoCapacity), selected, key => { selected = key; w.Rebuild(); }, 360);
                var item = stacks.FirstOrDefault(stack => stack.Key == selected);
                string why = S.PersonGiftItemBlocker(personId, selected);
                Para(w.Content, item == null ? "点选背包中的一格。礼品、鲜花和未过期的食物可以赠送。" : item.Name + " ×" + item.Count + (why == null ? "\n送出一件" : "\n" + why), 18, why == null ? Ui.Good : Ui.Dim);
                Ui.Size(Ui.Button(w.Content, item == null ? "先选一件礼物" : "送出「" + item.Name + "」", () =>
                {
                    if (!S.GivePersonGift(personId, selected)) { w.Rebuild(); return; }
                    ctx.Reply = name + "收下了「" + item.Name + "」：“谢谢你想着我。”";
                    w.Close(); ctx.W.RequestRebuild();
                }, 19, Ui.ButtonHot, why == null), -1, 44);
            }, false);
        }

        /// <summary>打开这家店接待的人的对话框（没有人则什么也不做）。</summary>
        public void OpenGreeterDialogue(Place p, Window parent = null)
        {
            PlaceRoster r = Rosters.For(p);
            if (r != null) OpenStaffDialogue(r.Greeter, r, p, parent);
        }

        /// <summary>和店员（或直接接待的小店老板）说话。</summary>
        private void OpenStaffDialogue(StaffDef staff, PlaceRoster roster, Place place, Window parent)
        {
            if(staff!=null)OpenPersonDialogue(staff.Id,place,parent,null,staff,roster);
        }
        private List<TalkOpt> StaffDialogueActions(StaffDef staff,PlaceRoster roster,Place place,Window parent,TalkCtx ctx)
        {
            bool asksBoss=roster!=null&&roster.BossNpcId!=null&&staff==roster.Greeter;
                var list = new List<TalkOpt>();
                list.Add(new TalkOpt
                {
                    Label = "随便聊聊",
                    Blocker = S.StaffChatBlocker(staff.Id),
                    Act = () =>
                    {
                        string r = S.StaffChat(staff);
                        if (r != null) ctx.Reply = r;
                        ctx.W.Rebuild();
                    },
                });
                list.Add(new TalkOpt
                {
                    Label = "送他点东西（从背包里挑）",
                    Blocker = S.StaffGiftBlocker(staff.Id),
                    Hot = true,
                    Act = () => OpenStaffGiftPicker(staff, ctx),
                });
                list.Add(new TalkOpt
                {
                    Label = "听他讲讲自己的事",
                    Blocker = S.StaffStoryBlocker(staff.Id),
                    Act = () =>
                    {
                        string r = S.StaffStory(staff);
                        if (r != null) ctx.Reply = r;
                        ctx.W.Rebuild();
                    },
                });
                if (asksBoss)
                {
                    list.Add(new TalkOpt
                    {
                        Label = "打听老板的事",
                        Blocker = S.StaffBossBlocker(roster),
                        Act = () =>
                        {
                            string r = S.AskStaffAboutBoss(roster);
                            if (r != null) ctx.Reply = r;
                            ctx.W.Rebuild();
                            parent?.Rebuild();
                        },
                    });
                }
                list.Add(new TalkOpt { Label = place?.Kind == PlaceKind.Agency ? "继续看房" : "看看货", Hot = true, Act = () => ctx.W.Close() });
                return list;
        }

        /// <summary>从背包里挑一份礼品送给店员（一瓶饮料就够意思，贵的东西涨得多）。</summary>
        private void OpenStaffGiftPicker(StaffDef staff, TalkCtx ctx) => OpenPersonGiftGrid(staff.Id, staff.Name, ctx);

        /// <summary>和某个有交情的人交谈（档口老板、唐俊杰、熟人）。stall 不为空表示正在这个档口里，可以砍价；parent 是背后的窗口，操作后要刷新。</summary>
        public void OpenNpcWindow(NpcDef n, Place stall = null, Window parent = null, string firstReply = null)
        {
            if(n!=null)OpenPersonDialogue(n.Id,stall,parent,firstReply);
        }

        private TalkOpt BargainAction(NpcDef n, Place stall, Window parent, TalkCtx ctx)
        {
            bool open = S.IsWholesalerOpen;
            bool tried = S.HasBargainedToday(stall);
            return new TalkOpt
            {
                Id = DialogueBargain,
                Label = GameText.Format("砍价 · 魅力判定（{0:0.#}）", S.EffectiveCharm),
                Blocker = !open ? "没开门" : tried ? "今天砍过价了" : null,
                Act = () =>
                {
                    BargainResult r = S.Bargain(stall);
                    if (r == BargainResult.Success) ctx.Reply = n.Name + "：“行行行，今天给你便宜几个点。”";
                    else if (r == BargainResult.Failed) ctx.Reply = n.Name + "：“爱买不买。”（今天还涨了 1%）";
                    ctx.W.Rebuild();
                    parent?.Rebuild();
                },
            };
        }
    }
}
