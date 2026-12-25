using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _karaokeWindow;
        private Window _karaokePicker;
        public bool KaraokeInputActive => _karaokeWindow != null && !_karaokeWindow.Closed;

        private static bool BuildLeisureBackdrop(Transform parent, string resource, bool fill = true)
        {
            var texture = Resources.Load<Texture2D>("EventCg/" + resource);
            if (texture == null) return false;
            var backdrop = Ui.Rect(parent, "VenueBackdrop").Fill();
            if (fill)
            {
                backdrop.gameObject.AddComponent<RectMask2D>();
                EventCgImage(backdrop, "Room", texture, true);
            }
            else
            {
                var image = backdrop.gameObject.AddComponent<RawImage>();
                image.texture = texture;
                image.raycastTarget = false;
            }
            return true;
        }

        private RectTransform BuildLeisureHeader(Window w, string title, string action, Action close)
        {
            var bar = Ui.Rect(w.Content, "VenueHeader").Anchor(0,.907f,1,.995f);
            var card = Ui.FlatPanel(bar,"VenueSign",Ui.FlatWell,Ui.FlatButtonEdge).rectTransform
                .Anchor(0,0,0,1,26,5,-498,6);
            var booking = S.RunningCityActivity;
            var service = booking == null ? null : S.CityActivityService(booking);
            if (service != null)
                AddVenueServiceIcon(card,service,Mathf.Max(0,booking.ServiceChoice),64)
                    .Anchor(0,.5f,0,.5f,12,-32,-76,-32);
            var name = Ui.Label(card, $"<b>{title}</b>", 22);
            name.rectTransform.Anchor(0,.46f,1,1,90,0,12,4);
            FitText(name,16,22);
            Ui.Artwork(card,UiIcon.Clock)?.rectTransform.Anchor(0,0,0,0,90,7,-119,-36);
            var clock = Ui.Label(card, Ui.Hm(S.Clock.MinuteOfDay),18,color:Ui.Dim);
            clock.name = "VenueClock";
            clock.rectTransform.Anchor(0,0,1,.48f,128,3,10,0);
            WithArt(Ui.Button(bar, action, close, 19),UiIcon.Door,32)
                .GetComponent<RectTransform>().Anchor(1,0,1,1,-234,16,26,12);
            return bar;
        }

        private Text BuildLeisureReply(Transform parent, string personId, string words)
        {
            var person = S.CityPerson(personId);
            var line = Ui.Row(parent, 67, 12);
            if (person != null)
            {
                var portrait = Ui.Size(Ui.Rect(line, "Speaker"), 54, 64);
                FitPortrait(portrait, personId).raycastTarget = false;
            }
            return Ui.Size(ProductText(line, person == null ? words : $"<b>{person.Name}</b>\n{words}", 17), 0, 66, 1);
        }

        private Window _barCounterWindow;

        private void BuildBarVisitors(Window w, Place place, string bartenderId, CityActivity booking)
        {
            var participants = booking?.Participants.Select(person => person.PersonId).ToArray() ?? Array.Empty<string>();
            var visitors = S.PeopleInPlace(place.Id).Where(person => person.PersonId != bartenderId && S.CityPerson(person.PersonId) != null)
                .Where(person => ShowVenueOrderRosterPerson(w, person))
                .Where(person => booking?.State != CityActivityPhase.Running || !participants.Contains(person.PersonId))
                .OrderByDescending(person => participants.Contains(person.PersonId))
                .ThenBy(person => person.Task == CityPersonTask.Working).ToArray();
            if (visitors.Length == 0) return;

            const int columns = 3, rowHeight = 46, rowGap = 5;
            int visibleRows = Mathf.Min(2, (visitors.Length + columns - 1) / columns);
            float rosterHeight = visibleRows * rowHeight + (visibleRows - 1) * rowGap;
            var panel = Ui.FlatPanel(w.Content, "BarVisitors", Ui.PanelBg).rectTransform
                .Anchor(.58f, .608f, .97f, .608f, top: -(rosterHeight + 55));
            Ui.VList(panel, rowGap, 12);
            Line(panel, "在场人物", 18, Ui.Accent);
            var list = visitors.Length > columns * visibleRows ? Ui.Scroll(panel, rosterHeight) : panel;
            for (int start = 0; start < visitors.Length; start += columns)
            {
                var row = Ui.Row(list, rowHeight, 8);
                for (int column = 0; column < columns; column++)
                {
                    var cell = Ui.Size(Ui.Rect(row, "BarVisitor"), 0, rowHeight, 1);
                    if (start + column >= visitors.Length) continue;
                    var visitor = visitors[start + column];
                    string role = participants.Contains(visitor.PersonId) ? "本次同行"
                        : visitor.Task == CityPersonTask.Working ? "值班" : SocialPlan(visitor.PersonId)
                            ?? S.MarketTalkTopic(visitor.PersonId) ?? SocialInterest(visitor.PersonId) ?? "打个招呼";
                    Ui.VList(cell, 0, 0);
                    PersonSummary(cell, visitor.PersonId, S.CityPerson(visitor.PersonId).Name, role, rowHeight,
                        () => OpenCityPerson(visitor.PersonId));
                }
            }
        }

        private void OpenBarCounter(Place place, string activityId = null)
        {
            if (S.CurrentPlace != place || _barCounterWindow is { Closed: false }) return;
            var session = S;
            session.PrepareVenueCompanions(place, activityId);
            var running = session.RunningCityActivity;
            var booking = running?.VenueId == place.Id && GameSession.IsBarVisit(running)
                ? running : session.PendingVenueActivity(place, activityId);
            bool drinking = booking?.State == CityActivityPhase.Running;
            bool confirmed = booking?.ServiceConfirmed == true;
            var definitions = confirmed ? new[] { session.CityActivityService(booking) }
                : CityLifeCatalog.Activities.Where(def => !def.EventOnly && def.VenueId == place.Id).ToArray();
            var drinks = definitions.Where(def => def != null)
                .SelectMany(def => Enumerable.Range(0, def.ServiceCount)
                    .Where(option => !confirmed || option == Mathf.Clamp(booking.ServiceChoice, 0, def.ServiceCount - 1))
                    .Select(option => (Definition: def, Choice: option)))
                .OrderByDescending(item => GameSession.IsBarDrinkService(item.Definition)).ToArray();
            if (drinks.Length == 0) return;
            int drinkCount = drinks.Count(item => GameSession.IsBarDrinkService(item.Definition));
            int selected = 0;
            bool honey = booking?.BarHoneyAdded ?? false;
            float playback = 0;
            bool finishDrink = false;

            var sponsor = new VenueSponsorView();
            _barCounterWindow = OpenWindow(place.Name, 1920, 1080, w =>
            {
                BuildLeisureBackdrop(w.Content, "event_lighthouse_bar");
                var header = Ui.Rect(w.Content, "BarHeader").Anchor(0,.907f,1,.993f);
                w.Closable = !drinking;
                if (!drinking)
                {
                    var leave = Ui.Button(header, "返回街上", () =>
                    {
                        if (drinking) return;
                        w.Close();
                        _ctrl.LeaveCurrentPlace();
                    }, 19);
                    leave.GetComponent<RectTransform>().Anchor(.85f,.15f,.985f,.85f);
                    Ui.ButtonArtwork(leave, UiIcon.Door, size: 36);
                    BuildVenueSponsorHeader(w, place, sponsor, header);
                    if (sponsor.Events != null) Ui.ButtonArtwork(sponsor.Events, UiIcon.Calendar, size: 32);
                }

                var (definition, choice) = drinks[selected];
                var sign = Ui.FlatPanel(header, "BarSign", Ui.FlatWell, Ui.FlatButtonEdge)
                    .rectTransform.Anchor(0,1,0,1,26,-116,-362,16);
                Ui.Artwork(sign, UiIcon.Leisure)?.rectTransform.Anchor(0,.5f,0,.5f,13,-35,-83,-35);
                Ui.Label(sign, $"<b>{place.Name}</b>", 23).rectTransform.Anchor(0,.47f,1,1,99,0,6,6);
                Ui.Artwork(sign,UiIcon.Clock)?.rectTransform.Anchor(0,0,0,0,98,10,-130,-42);
                Ui.Label(sign, $"{session.Clock.MinuteOfDay / 60:00}:{session.Clock.MinuteOfDay % 60:00}", 20)
                    .rectTransform.Anchor(0,0,1,.5f,140,6,6,0);
                var service = definition.Service(choice);
                bool basic = service.BarDrink != BarDrinkStyle.None;
                string name = GameSession.VenueServiceName(definition, choice);
                VenueDrinkGraphic cup = null;
                if (basic)
                {
                    cup = Ui.Rect(w.Content, "PreparedDrink").Anchor(.355f, .398f, .456f, .571f)
                        .gameObject.AddComponent<VenueDrinkGraphic>();
                    cup.Drink = service.BarDrink;
                    cup.Honey = honey;
                    cup.raycastTarget = false;
                }

                var box = Ui.FlatPanel(w.Content, "BarCounter", Ui.PanelBg).rectTransform
                    .Anchor(.58f, .08f, .97f, .59f);
                // Once served, size the card to the actual group, leaving the counter visible.
                var details = drinking ? box : Ui.Rect(box, "Order").Fill(22);
                Ui.VList(details, drinking ? 10 : 6, drinking ? 20 : 0);
                if (drinking)
                {
                    box.pivot = new Vector2(1,0);
                    box.Anchor(.58f,.05f,.97f,.05f);
                    box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }
                var bartender = session.BartenderAt(place);
                BuildBarVisitors(w, place, bartender?.PersonId, booking);
                if (!drinking && BuildVenueSponsorPage(w, place, sponsor, details)) return;
                if (bartender != null)
                {
                    var worker = session.CityPerson(bartender.PersonId);
                    var row = Ui.Row(details, 48, 8);
                    PortraitThumb(row, worker.Id, 44, null);
                    Ui.Size(Ui.Label(row, worker.Name + " · 当班调酒师", 20, color: Ui.Accent), 0, 46, 1);
                    if (!drinking)
                        Ui.Size(Ui.Button(row, GameText.Translate("交谈"), () => OpenCityPerson(worker.Id), 16), 82, 36);
                }
                if (drinking)
                {
                    var drinkRow = Ui.Row(details, 43, 8);
                    Ui.Size(Ui.Label(drinkRow, $"<b>{name}</b>", 23, color: Ui.Accent), 0, 43, 1);
                    var status = Ui.Size(Ui.Label(drinkRow, "", 17, TextAnchor.MiddleRight, Ui.Dim), 0, 43, 1);
                    if (booking.Participants.Length == 1)
                        Line(details, session.CoasterPreview(booking.Participants[0].PersonId), 17, Ui.Good);
                    foreach (var participant in booking.Participants)
                    {
                        string id = participant.PersonId;
                        var row = Ui.Row(details, 62, 7);
                        var chat = Ui.Size(Ui.Button(row, "", () => OpenPersonDialogue(id, parent: w),
                            17, Ui.ButtonBg, session.CitySamePlace(id)), 0, 60, 1);
                        SocialFace(Ui.Rect(chat.transform, "Face").Anchor(0,.5f,0,.5f,7,-24,-55,-24),id);
                        var who = Ui.Label(chat.transform, BarName(id) + (session.PersonBarBuzzed(id) ? " · 微醺" : "") + "  ›", 18);
                        who.rectTransform.Anchor(0,.46f,1,1,64,0,5,2);
                        var hobby = SocialInterest(id);
                        var detail = Ui.Label(chat.transform,(S.MarketTalkTopic(id) ?? ProfileRoleText(S.CityPersonRole(id))) +
                            (hobby == null ? "" : " · 喜欢" + hobby),15,color:Ui.Dim);
                        detail.rectTransform.Anchor(0,0,1,.48f,64,3,5,0);
                        FitText(detail,12,15);
                        chat.Tip("和" + BarName(id) + "聊天");
                        var coasters = Ui.Size(Ui.Button(row, session.NextCoasterRule(id) == CoasterRule.Closest
                            ? "推杯垫" : "杯垫·" + CoasterMatch.Title(session.NextCoasterRule(id)),
                            () => OpenCoasters(id), 17, Ui.ButtonHot, session.CanPlayCoasters(id)), 162, 56);
                        var disc = Ui.Rect(coasters.transform,"Coaster").Anchor(0,.5f,0,.5f,6,-21,-48,-21);
                        int print = session.NextCoasterRule(id) == CoasterRule.Closest ? 397 : 761;
                        MarketArtLayer.Create(disc, "outing_meal", art =>
                            art.Place(new Rect(print,638,359,358),new Vector2(21,21),40,40),42);
                        coasters.GetComponentInChildren<Text>().rectTransform.Anchor(0,0,1,1,50,0,6,0);
                        coasters.Tip(session.CoasterPreview(id));
                        string why = session.BarTreatBlocker(place, id);
                        var treat = Ui.Size(Ui.Button(row, why ?? $"请喝一杯 · {GameSession.BarTreatPrice}", () =>
                        {
                            if (!session.TreatBarPatron(place, id, out string reply, out double gain)) { w.RequestRebuild(); return; }
                            w.RequestRebuild();
                            OpenPersonDialogue(id, parent: w, firstReply: reply,
                                badge: $"请喝一杯 −{GameSession.BarTreatPrice}" + (gain > 0 ? $" · 熟悉度 +{gain:0.#}" : ""));
                        }, 17, Ui.ButtonBg, why == null), 192, 56);
                        if (why == null) AddVenueButtonIcon(treat, definition, choice, 34);
                    }
                    var topics = ActivityTopicIndices(booking, definition);
                    var conversation = topics.Length == 0 && booking.Participants.Length == 0 ? null : Ui.Row(details, 60, 8);
                    if (conversation != null)
                    {
                        foreach (int topic in topics)
                        {
                            Button button = null;
                            button = Ui.Size(Ui.Button(conversation, definition.Choices[topic], () =>
                            {
                                if (SelectCityActivityOption(booking, definition, topic, "回到吧台")) button.interactable = false;
                            }, 18, Ui.ButtonBg, !booking.Choices.Contains(topic.ToString())), 0, 56, 1);
                            Ui.ButtonArtwork(button, topic == topics[0] ? UiIcon.Contacts : UiIcon.Relations, size: 36);
                        }
                        var settle = Ui.Size(Ui.Button(conversation, "喝完结算", () => finishDrink = true, 18, Ui.ButtonHot), 0, 56, 1);
                        Ui.ButtonArtwork(settle, UiIcon.Ledger, size: 36);
                        conversation.gameObject.SetActive(playback >= .8f);
                    }
                    if (cup != null) cup.enabled = false;
                    w.AnimateContent = dt =>
                    {
                        if (S != session || session.RunningCityActivity?.Id != booking.Id || session.CurrentPlace != place)
                        { w.Close(); return; }
                        if (_windows.LastOrDefault() != w || dt <= 0) return;
                        playback += dt;
                        if (cup != null) cup.enabled = playback >= .8f;
                        if (conversation != null) conversation.gameObject.SetActive(playback >= .8f);
                        status.text = playback < .8f && bartender != null ? "调饮中…" : basic ? "饮品已上桌" : "套餐已上桌";
                        if (playback < 1.8f || conversation != null && !finishDrink || !session.FinishManualCityActivity(booking.Id)) return;
                        w.Close();
                    };
                    return;
                }
                if (BuildVenueWalkIn(w, details)) return;

                BuildOptions(0, drinkCount, "饮品");
                BuildOptions(drinkCount, drinks.Length - drinkCount, "套餐");

                void BuildOptions(int first, int count, string heading)
                {
                    if (count == 0) return;
                    Ui.Size(Ui.Label(details, heading, 17, color: Ui.Accent), -1, 24);
                    for (int start = first; start < first + count; start += 2)
                    {
                        var row = Ui.Row(details, 40, 8);
                        for (int i = start; i < Math.Min(start + 2, first + count); i++)
                        {
                            int option = i;
                            var drink = drinks[i];
                            var alcohol = drink.Definition.Service(drink.Choice).Alcohol > 0 ? "（含酒精）" : "";
                            string caption = $"{GameSession.VenueServiceName(drink.Definition, drink.Choice)}{alcohol} · {session.CityActivityEntryPrice(drink.Definition, drink.Choice, booking)}";
                            var button = Ui.Size(Ui.Button(row, caption, () => { selected = option; w.RequestRebuild(); }, 17,
                                Ui.SelectedButton(selected == i)), 0, 40, 1);
                            AddVenueButtonIcon(button, drink.Definition, drink.Choice, 30);
                        }
                    }
                }
                bool canInvite = booking == null && definition.WalkInCapacity(choice) > 1;
                BuildVenueEffectPreview(details, service, canInvite || booking?.Participants.Length > 0);
                if (basic)
                {
                    var flavors = Ui.Row(details, 42, 8);
                    Ui.Size(Ui.Button(flavors, service.BarDrink == BarDrinkStyle.LemonSoda ? "保留柠檬酸味" : "原味", () =>
                    { honey = false; w.RequestRebuild(); }, 17, Ui.SelectedButton(!honey)), 0, 42, 1);
                    Ui.Size(Ui.Button(flavors, "加一点蜂蜜", () =>
                    { honey = true; w.RequestRebuild(); }, 17, Ui.SelectedButton(honey)), 0, 42, 1);
                }

                string blocker = confirmed ? session.VenueAppointmentStartBlocker(booking)
                    : session.VenueServiceBlocker(definition.Id, choice, booking?.Id,
                        walkInCompanions: canInvite ? Array.Empty<string>() : null, checkPrice: !canInvite);
                if (blocker != null) Para(details, blocker, 16, Ui.Warn);
                string action = canInvite ? "下一步 · 选择同行" : basic ? "点这杯" : "点这份套餐";
                Ui.Size(Ui.Button(details, $"{action} · {definition.Minutes} 分钟", () =>
                {
                    if (drinking) return;
                    if (canInvite)
                    {
                        SelectVenueWalkIn(w, definition, choice, OrderStarted, basic && honey);
                        return;
                    }
                    bool started = confirmed ? session.StartVenueAppointment(booking.Id, basic && honey)
                        : session.SelectVenueService(definition.Id, choice, booking?.Id, basic && honey);
                    if (started) OrderStarted();
                    else w.RequestRebuild();
                }, 20, Ui.ButtonHot, blocker == null), -1, 47);

                void OrderStarted()
                {
                    if (session.RunningCityActivity is CityActivity order && order.VenueId == place.Id)
                    {
                        booking = order;
                        drinking = true;
                        w.Closable = false;
                    }
                    w.RequestRebuild();
                }
            }, onClosed: () => _barCounterWindow = null, scrollContent: false, showTitleBar: false, fullScreen: true);
        }

        // The two banks of bulbs belong to the microphone screen. They are
        // decorative on the picker, and follow the current turn during the duet.
        private static void DuetLights(Transform room, Func<bool> partnerTurn, bool preview)
        {
            var panel=Ui.Rect(room, "BoothLights");
            if (preview) panel.Anchor(.174f,.416f,.382f,.56f);
            else panel.Anchor(.170f,.694f,.383f,.758f);
            for (int i=0;i<15;i++)
            {
                int index=i;
                var bar=Ui.FlatPanel(panel,"Lamp",Ui.ButtonHot).rectTransform;
                bar.Anchor(i/15f,0,(i+.66f)/15f,1);
                bar.pivot=new Vector2(.5f,0);
                var glow=bar.GetComponent<Image>();
                glow.raycastTarget=false;
                void Illuminate(float t)
                {
                    float f=.22f+.53f*Mathf.Abs(Mathf.Sin(2.6f*t+index*.48f)*Mathf.Cos(t*3.5f-index*.34f));
                    bar.localScale=new Vector3(1,f,1);
                    glow.color=partnerTurn() ? new Color(1,.77f,.44f,.81f) : new Color(.60f,.92f,.87f,.76f);
                }
                Illuminate(0);
                UiFx.Loop(glow,Illuminate);
            }
        }

        private void OpenKaraokeRoom()
        {
            var session = S;
            var activity = session.RunningCityActivity;
            var place = session.CurrentPlace;
            if (KaraokeInputActive || _karaokePicker is { Closed: false } || !GameSession.IsKaraokeActivity(activity) || place?.Business != "venue_ktv"
                || place.Id != activity.VenueId) return;

            var partnerId = activity.Participants.FirstOrDefault(p => p.Phase == CityParticipantPhase.Participating)?.PersonId;
            int song = partnerId != null && activity.ServiceChoice == 0 && !activity.KaraokeSang
                ? session.RequestedSong(partnerId) : Mathf.Clamp(activity.KaraokeSongIndex, 0, GameSession.KaraokeSongs.Length - 1);
            int difficulty = Mathf.Clamp(activity.KaraokeDifficulty, 0, 2);
            bool ready = false;
            _karaokePicker = OpenWindow(place.Name + " · 选曲", partnerId==null ? 820 : 980, partnerId==null ? 440 : 744, w =>
            {
                if (partnerId!=null)
                {
                    var room=Ui.Size(Ui.Rect(w.Content, "DuetRoom"),-1,308);
                    BuildLeisureBackdrop(room,"event_karaoke");
                    bool theirSong=song==session.RequestedSong(partnerId);
                    DuetLights(room,()=>theirSong,true);
                    var speaker=Ui.FlatPanel(room,"DuetRequest",Ui.FlatWindow).rectTransform.Anchor(.51f,.48f,.973f,.931f);
                    var face=PortraitThumb(speaker,partnerId,96,null);
                    ((RectTransform)face.transform.parent).Anchor(0,.5f,0,.5f,14,-48,-110,-48);
                    var name=Ui.Label(speaker,S.CityPerson(partnerId).Name,21,color:Ui.Accent);
                    name.rectTransform.Anchor(0,.60f,1,.93f,125,0,10,0);
                    name.fontStyle=FontStyle.Bold;
                    string words=activity.ServiceChoice==0 ? KaraokeChorus.Preview(partnerId,session.DuetVisits(partnerId))
                        : "我来听你唱。选一首喜欢的吧。";
                    var line=Ui.Label(speaker,words,20);
                    line.rectTransform.Anchor(0,.05f,1,.62f,125,0,10,0);
                    FitText(line,16,20);
                }
                BuildRelationshipOutingButton(w.Content, activity, w.RequestRebuild, "回到选曲");
                var difficulties = Ui.Row(w.Content, 42, 6);
                string[] difficultyLabels = { "简单", "标准", "困难" };
                for (int i = 0; i < difficultyLabels.Length; i++)
                {
                    int option = i;
                    Ui.Size(Ui.Button(difficulties, difficultyLabels[i],
                        () => { difficulty = option; w.RequestRebuild(); }, 18, Ui.SelectedButton(difficulty == i)), 0, 42, 1);
                }

                var songs = GameSession.KaraokeSongs;
                var singer = activity.Participants.FirstOrDefault()?.PersonId;
                int request = singer == null ? -1 : S.RequestedSong(singer);
                for (int i = 0; i < songs.Length; i++)
                {
                    int option = i;
                    var reward = GameSession.KaraokeSongRewards(i, difficulty);
                    string bonus = reward.Mood > 0 ? $"心情 +{reward.Mood}"
                        : reward.Charm > 0 ? $"魅力 +{reward.Charm}" : $"见识 +{reward.Intelligence}";
                    Ui.Size(Ui.Button(w.Content, $"《{songs[i].Title}》　{ActivityDescriptionText(songs[i].Genre)}　·　{Ui.Emphasize("最高 " + bonus, Ui.Good)}"
                        + (i == request ? $"  ·  {S.CityPerson(singer).Name}点的" : ""),
                        () => { song = option; w.RequestRebuild(); }, 18, Ui.SelectedButton(song == i)), -1, 42);
                }
                if (partnerId==null) Line(w.Content, "每首约 18 秒 · 命中越多，歌曲加成越高。", 16, Ui.Dim);
                var actions = Ui.Row(w.Content, 45, 8);
                Ui.Size(Ui.Button(actions, "听伴奏", () => Play(false), 17), 0, 44, 1);
                Ui.Size(Ui.Button(actions, "开始接唱", () => Play(true), 20, Ui.ButtonHot), 0, 44, 2);

                void Play(bool singing)
                {
                    if (!session.SelectKaraokeSong(activity.Id, song, difficulty)) return;
                    ready = true;
                    w.Close();
                    PlayKaraokeSong(session, activity, singing);
                }
            }, onClosed: () =>
            {
                _karaokePicker = null;
                if (!ready && S == session && session.RunningCityActivity?.Id == activity.Id)
                    session.CancelCityActivity(activity.Id, early: true);
            }, fitContent: true);
        }

        private void PlayKaraokeSong(GameSession session, CityActivity activity, bool singing)
        {
            var place = session.CurrentPlace;
            var partner = activity.Participants.FirstOrDefault(p => p.Phase == CityParticipantPhase.Participating);
            var service = S.CityActivityService(activity);
            string serviceName = GameSession.VenueServiceName(service, Math.Max(0, activity.ServiceChoice));
            bool duet = partner != null && !serviceName.Contains("独唱") && !serviceName.Contains("录音指导");
            var song = new KaraokeChorus(duet, activity.KaraokeSongIndex, activity.KaraokeDifficulty, singing, partner?.PersonId, partner == null ? 0 : session.DuetVisits(partner.PersonId));
            string title = GameSession.KaraokeSongs[activity.KaraokeSongIndex].Title;
            bool offeredDuet = false;
            _karaokeWindow = OpenWindow(place.Name, 1920, 1080, w =>
            {
                BuildLeisureBackdrop(w.Content, "event_karaoke");
                if (duet) DuetLights(w.Content,()=>song.PartnerTurn,false);
                var header = BuildLeisureHeader(w, place.Name + " · 包间", "结束包间", w.Close);
                var clock = header.Find("VenueSign/VenueClock").GetComponent<Text>();
                var topics = ActivityTopicIndices(activity, service);
                bool hasChoices = topics.Length > 0;
                float top = hasChoices ? .66f : partner != null ? .61f : .55f;
                var sheet = Ui.Panel(w.Content, "KaraokeControls", Ui.PanelBg).rectTransform.Anchor(
                    singing ? .16f : .535f, duet && singing ? .168f : .065f, singing ? .84f : .97f, singing ? top : top - .17f);
                var box = Ui.Rect(sheet, "Song").Fill(23);
                Ui.VList(box, 8, 0);
                var heading = Ui.Row(box, 40, 8);
                Ui.Size(Ui.Label(heading, $"《{title}》", 28), 0, 38, 1);
                var score = singing ? Ui.Size(Ui.Label(heading, "", 21, TextAnchor.MiddleRight, Ui.Accent), 320, 38) : null;
                var progress = Ui.Size(Ui.Label(heading, "", 17, TextAnchor.MiddleRight, Ui.Dim), 145, 38);
                var lyric = Ui.Size(Ui.Label(box, "", 31, color: Ui.Accent), -1, 46);
                var next = Ui.Size(Ui.Label(box, "", 18, color: Ui.Dim), -1, 33);
                var tracks = new RectTransform[KaraokeChorus.Arrows.Length];
                var hitMarkers = new Image[tracks.Length];
                var notes = new (Image Head, Image Tail)[song.Notes.Length];
                Color trackColor = ArtDirection.Hex("292839");
                Color markerColor = ArtDirection.Hex("E8D9B4");
                Color hitColor = ArtDirection.Hex("FFF3C4");
                Color[] laneColors = { ArtDirection.Hex("D6B7F1"), ArtDirection.Hex("9FCBC6"),
                    ArtDirection.Hex("F5C998"), ArtDirection.Hex("A7BFF0") };
                if (singing)
                {
                    for (int i = 0; i < tracks.Length; i++)
                    {
                        var row = Ui.Size(Ui.Panel(box, "KaraokeLane", trackColor), -1, 43).rectTransform;
                        var key = Ui.Label(row, $"{KaraokeChorus.Arrows[i]}   {KaraokeChorus.Letters[i]}", 21,
                            TextAnchor.MiddleCenter, laneColors[i]);
                        key.rectTransform.Anchor(0, 0, .105f, 1);
                        key.raycastTarget = false;
                        var track = tracks[i] = Ui.Rect(row, "Track").Anchor(.105f, 0, 1, 1, 0, 0, 8);
                        track.gameObject.AddComponent<RectMask2D>();
                        var guide = Ui.Panel(track, "TrackGuide", ArtDirection.Hex("484657"));
                        guide.rectTransform.Anchor(0, .5f, 1, .5f, 0, -1, 0, -1);
                        guide.raycastTarget = false;
                        var marker = hitMarkers[i] = Ui.Panel(track, "HitLine", markerColor);
                        marker.rectTransform.Anchor(KaraokeChorus.HitLine, .10f, KaraokeChorus.HitLine, .90f, -2, 0, -2);
                        marker.raycastTarget = false;
                    }
                    for (int i = 0; i < notes.Length; i++)
                    {
                        var note = song.Notes[i];
                        var track = tracks[note.Lane];
                        var color = laneColors[note.Lane];
                        Image tail = note.Length > 0 ? Ui.Panel(track, "HoldTail", color) : null;
                        if (tail != null) tail.raycastTarget = false;
                        var head = Ui.Panel(track, "KaraokeNote", color);
                        head.raycastTarget = false;
                        var arrow = Ui.Label(head.transform, KaraokeChorus.Arrows[note.Lane], 21,
                            TextAnchor.MiddleCenter, trackColor);
                        arrow.rectTransform.Fill();
                        arrow.raycastTarget = false;
                        notes[i] = (head, tail);
                    }
                    Ui.Size(Ui.Label(box, "方向键 / WASD · 音符到亮线时按键，尾巴过线再松开", 17, color: Ui.Dim), -1, 28);
                }
                var feedback = Ui.Size(Ui.Label(box, "", 18, color: Ui.Good), -1, 32);
                Text reply = null;
                if (partner != null)
                {
                    var turn=Ui.FlatPanel(w.Content, "DuetPartner",Ui.FlatWindow).rectTransform.Anchor(.525f,.712f,.837f,.865f);
                    var avatar=PortraitThumb(turn,partner.PersonId,112,null);
                    ((RectTransform)avatar.transform.parent).Anchor(0,.5f,0,.5f,14,-56,-126,-56);
                    reply=Ui.Label(turn,"",23);
                    reply.rectTransform.Anchor(0,0,1,1,141,8,16,8);
                    FitText(reply,17,23);
                    bool previous=false;
                    UiFx.Loop(avatar,t=>{
                        if (previous==song.PartnerTurn) return;
                        previous=song.PartnerTurn;
                        UiFx.Pop(avatar.transform,.08f,.23f);
                    });
                }
                string partnerName = partner == null ? null : S.CityPerson(partner.PersonId)?.Name;

                if (hasChoices)
                {
                    var checks = Ui.Row(box, 42, 8);
                    foreach (int index in topics)
                    {
                        Button check = null;
                        check = Ui.Size(Ui.Button(checks, OutingStoryLabel(session, activity, service, index) ?? S.EventActivityChoiceLabel(service, index, GameText.Render), () =>
                        {
                            if (SelectCityActivityOption(activity, service, index, "回到包间")) check.interactable = false;
                        }, 16, Ui.ButtonBg, !activity.Choices.Contains(index.ToString())), 0, 40, 1);
                    }
                }

                w.RefreshContent = () =>
                {
                    if (S != session || session.RunningCityActivity?.Id != activity.Id || session.CurrentPlace?.Id != place.Id)
                    { w.Close(); return; }
                    bool active = _windows.LastOrDefault() == w && Application.isFocused;
                    song.Advance(Time.unscaledDeltaTime, active);
                    if (active) song.JudgeInput();
                    if (active && (song.Playing || song.Ended))
                    {
                        if (song.Ended && !offeredDuet && singing && duet && song.Score > 0)
                        {
                            offeredDuet = true;
                            var cut = partner.PersonId == "life_singer" && !session.HasDateMemory(DateScene.Melody, partner.PersonId, title)
                                ? DateScene.Melody : DateScene.Duet;
                            if (TryActivityDate(activity, cut, title)) return;
                        }
                        string result = song.Ended
                            ? singing ? $"唱完了《{title}》。{song.Result}。" : $"听完了《{title}》。"
                            : null;
                        if (session.AdvanceKaraokePlayback(activity.Id, song.Position / song.Duration, result, singing, song.Accuracy))
                        {
                            w.Close();
                            return;
                        }
                        if (w.Closed || session.RunningCityActivity?.Id != activity.Id) { w.Close(); return; }
                    }
                    clock.text = Ui.Hm(session.Clock.MinuteOfDay);
                    progress.text = $"{song.Position:0.0} / {song.Duration:0.0} 秒";
                    lyric.text = song.Lyric;
                    next.text = song.NextLine;
                    feedback.text = song.Feedback;
                    if (reply != null)
                    {
                        reply.text = $"<b>{partnerName}</b>\n{song.PartnerLine}";
                        reply.color = song.PartnerTurn ? Ui.Accent : Ui.TextColor;
                    }
                    if (score != null) score.text = $"得分 {song.Score}　连击 {song.Combo}";
                    if (singing)
                        for (int i = 0; i < hitMarkers.Length; i++)
                        {
                            bool cue = i == song.CueLane;
                            float pulse = song.Pulse(i);
                            var tint = active && KaraokeChorus.LaneHeld(i) ? laneColors[i] : markerColor;
                            hitMarkers[i].color = Color.Lerp(tint,hitColor,cue ? 1 : pulse);
                            hitMarkers[i].rectTransform.localScale = new Vector3((cue ? 2.2f : 1) + pulse*2,1+.12f*pulse,1);
                        }
                    for (int i = 0; i < notes.Length; i++)
                    {
                        var note = song.Notes[i];
                        var (head, tail) = notes[i];
                        bool holding = note.State == KaraokeChorus.NoteState.Holding;
                        float x = holding ? KaraokeChorus.HitLine : TrackPosition(note.Start);
                        bool visible = song.Playing && (holding || note.State == KaraokeChorus.NoteState.Waiting)
                            && x > -.06f && x < 1.06f;
                        if (head.gameObject.activeSelf != visible) head.gameObject.SetActive(visible);
                        if (tail != null && tail.gameObject.activeSelf != visible) tail.gameObject.SetActive(visible);
                        if (!visible) continue;
                        bool lit = holding || song.InHitWindow(note);
                        head.color = lit ? hitColor : laneColors[note.Lane];
                        head.rectTransform.Anchor(x, .5f, x, .5f, -17, -15, -17, -15);
                        if (tail != null)
                        {
                            tail.color = head.color;
                            tail.rectTransform.Anchor(x, .5f, Mathf.Max(x, TrackPosition(note.End)), .5f, 0, -6, 0, -6);
                        }
                    }

                    float TrackPosition(float time) => KaraokeChorus.HitLine + (time - song.Position) / KaraokeChorus.PreviewSpan;
                };
                song.Start(w.Root, singing);
                w.RefreshContent();
            }, onClosed: () =>
            {
                song.Dispose();
                _karaokeWindow = null;
                if (S == session && session.RunningCityActivity?.Id == activity.Id)
                    session.CancelCityActivity(activity.Id, early: true);
            }, scrollContent: false,
                showTitleBar: false, fullScreen: true);
        }

        private sealed class KaraokeChorus
        {
            public enum NoteState { Waiting, Holding, Hit, Missed }

            public sealed class Note
            {
                public int Lane;
                public float Start, Length;
                public float End => Start + Length;
                public NoteState State;
                public int Points;
            }

            public const float HitLine = .17f, PreviewSpan = 2.75f;
            public static readonly string[] Arrows = { "←", "↓", "↑", "→" };
            public static readonly string[] Letters = { "A", "S", "W", "D" };
            private const float Beat = .625f;
            private const int IntroBeats = 4, BeatsPerPhrase = 5, ShortPhraseCount = 5;
            private const int Rate = 22050;
            private static readonly string[][] Lyrics =
            {
                new[] { "晚风慢一点，等灯亮起来", "我们就沿着湖边走", "窗里的歌，唱到这一句", "别急着把灯关掉",
                    "走过旧街口，雨就停了", "风吹过空空的站台", "等下一趟晚班车开走", "我们再唱一遍" },
                new[] { "绿灯亮起来，出门正是时候", "跟着鞋底敲的节拍", "店门口有人笑着招手", "喊我再走快一点",
                    "绕过街角，风追上来", "今天还有大把时间", "把没说完的话唱出来", "下一拍我们一起唱" },
                new[] { "石桥下面，水推着小船", "沿街的店收了遮阳伞", "修钟的人把门窗擦亮", "老树下还有人聊天",
                    "每次回来都认得这条路", "口袋里装着一张旧车票", "等屋檐下一盏盏灯亮了", "我就慢慢走回家" }
            };
            private static readonly int[][] Melodies =
            {
                new[] { 60, 64, 67, 64, 67, 69, 67, 64, 62, 64, 67, 72, 69, 67,
                    69, 72, 69, 67, 64, 65, 67, 65, 64, 62, 67, 69, 67, 64, 62,
                    64, 67, 69, 67, 64, 69, 67, 64, 62, 60, 65, 64, 62, 60, 60 },
                new[] { 72, 72, 76, 79, 76, 76, 79, 81, 79, 74, 74, 79, 83, 79,
                    76, 76, 81, 84, 81, 77, 77, 81, 84, 81, 76, 79, 81, 79, 76,
                    74, 76, 79, 83, 79, 76, 79, 81, 79, 76, 77, 76, 74, 72, 72 },
                new[] { 55, 60, 62, 64, 60, 60, 62, 67, 64, 62, 62, 67, 69, 67,
                    64, 64, 67, 69, 67, 60, 64, 67, 64, 62, 60, 60, 64, 67, 69,
                    67, 64, 62, 67, 64, 60, 62, 64, 62, 60, 55, 57, 60, 60, 60 }
            };
            private static readonly int[] Roots = { 48, 43, 45, 41, 48, 43, 45, 41 };
            private static readonly int[][] PhraseBeats = { new[] { 0, 3 }, new[] { 0, 2, 4 }, new[] { 0, 1, 3, 4 } };
            private readonly bool _duet, _cover, _echo, _guide;
            private int _lastLane = -1;
            private float _lastHit;
            private readonly string _partner;
            private bool _covered;
            public float Pulse(int lane)
            {
                float hit = _lastLane == lane ? Mathf.Clamp01(1-(Position-_lastHit)/.29f) : 0;
                if (!Playing || !_duet) return hit;
                float beat = Mathf.Pow(1-Mathf.Repeat(Position/Beat,1),3);
                return Mathf.Max(hit, CueLane == lane ? beat : _partner == "life_ming" ? .45f*beat : 0);
            }
            private float _coverUntil;
            public bool PartnerTurn => _duet && Singing && Position >= IntroBeats*Beat && Phrase % 2 == 1;
            public int CueLane
            {
                get
                {
                    if (!_guide && !_echo) return -1;
                    float lead = _partner == "resident_luoya" || _partner == "qiao" ? Beat*1.5f : Beat;
                    if (_echo && PartnerTurn)
                    {
                        float offset = Position - (IntroBeats + Phrase * BeatsPerPhrase) * Beat;
                        foreach (var note in Notes)
                        {
                            float pulse = note.Start - (IntroBeats + (Phrase + 1) * BeatsPerPhrase) * Beat;
                            if (offset >= pulse && offset <= pulse + .32f) return note.Lane;
                        }
                        return -1;
                    }
                    foreach (var note in Notes)
                        if (note.State == NoteState.Waiting && note.Start - Position <= lead)
                            return note.Lane;
                    return -1;
                }
            }
            public string PartnerLine
            {
                get
                {
                    if (!Singing) return "先听听前奏，别急着进。";
                    if (!_duet) return Combo > 2 ? "这句唱得好。" : "你先唱，我在这儿听。";
                    if (Position < _coverUntil) return "接住了！连击还在，下一句你来。";
                    if (PartnerTurn)
                    {
                        if (!_echo && CueLane >= 0) return $"换你了，从 {Arrows[CueLane]} 接。";
                        return _echo ? "听我这句，下一句照着我的节奏来。" : "这句我来，你先歇口气。";
                    }
                    if (_partner == "life_singer" && Notes.Any(n => n.State == NoteState.Holding)) return "尾音我来接，松一点也没事。";
                    if (_partner == "life_ming" && _guide) return "我敲一下，你看亮起来的那条线。";
                    if (_cover && !_covered) return "漏了拍子我帮你接，能保一次连击。";
                    if (_guide) return "看我打拍子，亮起来的那条是下一个音。";
                    if (_echo) return "我唱一遍，你再跟一遍。";
                    return Combo >= 3 ? "就是这个调，别停！" : "轮到你了。";
                }
            }
            private readonly int _songIndex, _phraseCount;
            private int TrackBeats => IntroBeats + _phraseCount * BeatsPerPhrase;
            public float Duration => TrackBeats * Beat;
            private float Tolerance { get; }
            private AudioSource _source;
            private AudioClip _clip;
            private bool _suspended;
            private int _hits;
            private float _feedbackUntil;
            private string _feedback;
            public Note[] Notes { get; }
            public int Score { get; private set; }
            public int Combo { get; private set; }
            public int BestCombo { get; private set; }
            public double Accuracy => Notes.Length == 0 ? 0 : (double)_hits / Notes.Length;
            public string Result => $"得分 {Score} · 命中 {_hits}/{Notes.Length} · 最长连击 {BestCombo}";
            public bool InHitWindow(Note note) => Mathf.Abs(note.Start - Position) <= Tolerance;
            public bool Playing { get; private set; }
            public bool Singing { get; private set; }
            public bool Ended { get; private set; }
            public float Position { get; private set; }
            private string[] Lines => Lyrics[_songIndex];
            private int Phrase => Mathf.Clamp(Mathf.FloorToInt((Position / Beat - IntroBeats) / BeatsPerPhrase), 0, _phraseCount - 1);
            // The short arrangement keeps the song's closing phrase and the original tempo.
            private int SourcePhrase(int phrase) => phrase == _phraseCount - 1 ? Lines.Length - 1 : phrase;
            public string Lyric => Position < IntroBeats * Beat ? "前奏" : Lines[SourcePhrase(Phrase)];
            public string NextLine => Position < IntroBeats * Beat ? Lines[0]
                : Phrase < _phraseCount - 1 ? "下一句　" + Lines[SourcePhrase(Phrase + 1)] : "";
            public string Feedback => !Singing ? "听伴奏" : Notes.Any(note => note.State == NoteState.Holding) ? "继续按住"
                : Position < _feedbackUntil ? _feedback
                : PartnerTurn ? "接唱中" : "";

            private static bool CanCover(string id) => id is "life_singer" or "resident_zhaoyu";
            private static bool LeadsEcho(string id) => id is "life_coach" or "lin" or "resident_zengyu" or "racer_0" or "life_golfer";
            private static int Support(string id, int visits) => ((CanCover(id) ? 0 : LeadsEcho(id) ? 1 : 2) + visits) % 3;
            public static string Preview(string id, int visits) => Support(id, visits) == 0 ? "轮流接唱。漏了一拍，搭档能帮你保住一次连击。"
                : Support(id, visits) == 1 ? "搭档先唱，跟着亮起来的节拍唱下一句。" : "轮流接唱。搭档帮你打拍子，亮线会提前告诉你该按哪个键。";

            public KaraokeChorus(bool duet, int song, int difficulty, bool singing, string partner, int visits)
            {
                _partner = duet ? partner : null;
                _duet = duet;
                _cover = duet && Support(partner, visits) == 0;
                _echo = duet && Support(partner, visits) == 1;
                _guide = duet && !_cover && !_echo;
                _songIndex = song;
                _phraseCount = Math.Min(ShortPhraseCount, Lines.Length);
                int level = Mathf.Clamp(difficulty, 0, PhraseBeats.Length - 1);
                Tolerance = level switch { 0 => .27f, 1 => .23f, _ => .19f };
                Notes = singing ? Enumerable.Range(0, _phraseCount)
                    .Where(phrase => !duet || phrase % 2 == 0)
                    .SelectMany(phrase => PhraseBeats[level].Select(beat =>
                    {
                        int melody = Melodies[_songIndex][IntroBeats + SourcePhrase(phrase) * BeatsPerPhrase + beat];
                        bool hold = level switch
                        {
                            0 => phrase == 2 && beat == 3,
                            1 => phrase % 2 == 0 && beat == 2,
                            _ => phrase != 0 && beat == 1
                        };
                        return new Note
                        {
                            Lane = (melody + phrase + beat + _songIndex) % Arrows.Length,
                            Start = (IntroBeats + BeatsPerPhrase * phrase + beat) * Beat,
                            Length = hold ? Beat : 0
                        };
                    })).ToArray() : Array.Empty<Note>();
            }

            public void Start(RectTransform parent, bool singing)
            {
                Position = _feedbackUntil = _coverUntil = 0;
                _covered = false;
                _hits = Score = Combo = BestCombo = 0;
                foreach (var note in Notes) note.State = NoteState.Waiting;
                Playing = true;
                Singing = singing;
                Ended = _suspended = false;
                var events = EventSystem.current;
                if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(null);
                if (!Application.isPlaying || Application.isBatchMode) return;
                if (_source == null)
                {
                    _clip = CreateTrack();
                    _source = parent.gameObject.AddComponent<AudioSource>();
                    _source.playOnAwake = false;
                    _source.spatialBlend = 0;
                    _source.clip = _clip;
                }
                _source.volume = GameController.MusicVolume * .63f;
                _source.Play();
            }

            public void Advance(float deltaTime, bool active)
            {
                if (!Playing) return;
                if (!active)
                {
                    if (!_suspended) _source?.Pause();
                    _suspended = true;
                    return;
                }
                if (_source != null)
                {
                    _source.volume = GameController.MusicVolume * .63f;
                    if (_suspended) _source.UnPause();
                    else if (_source.isPlaying) Position = Mathf.Max(Position, (float)_source.timeSamples / Rate);
                    else Position += deltaTime;
                }
                else Position += deltaTime;
                _suspended = false;
                if (Position < Duration) return;
                Position = Duration;
                Ended = true;
                Stop();
            }

            public static bool LaneHeld(int lane) => lane switch
            {
                0 => DirectionalInput.LeftHeld,
                1 => DirectionalInput.DownHeld,
                2 => DirectionalInput.UpHeld,
                _ => DirectionalInput.RightHeld
            };

            private static bool LanePressed(int lane) => lane switch
            {
                0 => DirectionalInput.LeftPressed,
                1 => DirectionalInput.DownPressed,
                2 => DirectionalInput.UpPressed,
                _ => DirectionalInput.RightPressed
            };

            public void JudgeInput()
            {
                if (!Playing || !Singing) return;
                foreach (var note in Notes)
                {
                    if (note.State == NoteState.Holding)
                    {
                        bool held = LaneHeld(note.Lane);
                        float release = _partner == "life_singer" ? .23f : .13f;
                        if (Position >= note.End || !held && Position >= note.End - release) Hit(note, "长音完成");
                        else if (!held) Miss(note, "松得早了");
                        continue;
                    }
                    if (note.State != NoteState.Waiting) continue;
                    float delay = Position - note.Start;
                    if (delay > Tolerance) { Miss(note, "漏了一拍"); continue; }
                    if (delay < -Tolerance || !LanePressed(note.Lane)) continue;
                    bool precise = Mathf.Abs(delay) <= .115f;
                    note.Points = precise ? 100 : 75;
                    if (note.Length > 0)
                    {
                        note.State = NoteState.Holding;
                    }
                    else Hit(note, precise ? "精准" : "接上了");
                }
            }

            private void Hit(Note note, string label)
            {
                _lastHit = Position;
                _lastLane = note.Lane;
                note.State = NoteState.Hit;
                _hits++;
                Score += note.Points;
                Combo++;
                BestCombo = Math.Max(BestCombo, Combo);
                ShowJudgment($"{label}　+{note.Points}");
            }

            private void Miss(Note note, string label)
            {
                note.State = NoteState.Missed;
                if (_cover && !_covered && Combo > 0)
                {
                    _covered = true;
                    _coverUntil = Position + 1.6f;
                    ShowJudgment("搭档补唱 · 保住连击");
                    return;
                }
                Combo = 0;
                ShowJudgment(label);
            }

            private void ShowJudgment(string text)
            {
                _feedback = text;
                _feedbackUntil = Position + .56f;
            }

            public void Stop()
            {
                Playing = Singing = false;
                if (_source != null) _source.Stop();
            }

            public void Dispose()
            {
                Stop();
                if (_clip != null) UnityEngine.Object.Destroy(_clip);
            }

            private AudioClip CreateTrack()
            {
                var samples = new float[(int)(Duration * Rate)];
                var melodyNotes = Melodies[_songIndex];
                for (int beatIndex = 0; beatIndex < TrackBeats; beatIndex++)
                {
                    int offset = beatIndex - IntroBeats;
                    int phrase = SourcePhrase(Math.Max(0, offset / BeatsPerPhrase));
                    int melodyIndex = offset < 0 ? beatIndex : IntroBeats + phrase * BeatsPerPhrase + offset % BeatsPerPhrase;
                    double melodyHz = Frequency(melodyNotes[melodyIndex]);
                    int root = Roots[phrase];
                    double rootHz = Frequency(root);
                    double chordHz = Frequency(root + 7);
                    int start = Mathf.RoundToInt(beatIndex * Beat * Rate);
                    int end = Mathf.Min(samples.Length, Mathf.RoundToInt((beatIndex + 1) * Beat * Rate));
                    for (int i = start; i < end; i++)
                    {
                        double t = (double)(i - start) / Rate;
                        double envelope = Math.Min(1, t * 100) * Math.Min(1, (Beat - t) * 55);
                        double melody = (Math.Sin(melodyHz * t) + .22 * Math.Sin(2 * melodyHz * t)) * Math.Exp(-t * 4);
                        double chord = (Math.Sin(rootHz * t) + .45 * Math.Sin(chordHz * t)) * Math.Exp(-t * 2.3);
                        samples[i] = (float)(envelope * (.30 * melody + .16 * chord));
                    }
                }
                var clip = AudioClip.Create(GameSession.KaraokeSongs[_songIndex].Title, samples.Length, 1, Rate, false);
                clip.SetData(samples, 0);
                return clip;
            }

            private static double Frequency(int midi) => 2 * Math.PI * 440 * Math.Pow(2, (midi - 69) / 12.0);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VenueDrinkGraphic : MaskableGraphic
    {
        public BarDrinkStyle Drink;
        public bool Honey;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Polygon(Color color, params Vector2[] points)
            {
                int start = mesh.currentVertCount;
                foreach (var point in points)
                    mesh.AddVert(rectTransform.rect.min + Vector2.Scale(point, rectTransform.rect.size), color, Vector2.zero);
                for (int i = 2; i < points.Length; i++) mesh.AddTriangle(start, start + i - 1, start + i);
            }
            void Ellipse(float x, float y, float rx, float ry, Color color)
            {
                var points = new Vector2[28];
                for (int i = 0; i < points.Length; i++)
                {
                    float angle = i * 2 * Mathf.PI / points.Length;
                    points[i] = new Vector2(x + rx * Mathf.Cos(angle), y + ry * Mathf.Sin(angle));
                }
                Polygon(color, points);
            }
            Ellipse(.51f, .09f, .46f, .075f, new Color(.11f, .08f, .07f, .53f));
            if (Drink >= BarDrinkStyle.Beer)
            {
                Color tone = ArtDirection.Hex(Drink switch
                {
                    BarDrinkStyle.Beer => "C69A48",
                    BarDrinkStyle.Whisky => "AA663B",
                    BarDrinkStyle.Mojito => "92A770",
                    BarDrinkStyle.GinTonic => "C7C9A8",
                    BarDrinkStyle.RedWine => "824555",
                    BarDrinkStyle.Sake => "D5C4A0",
                    BarDrinkStyle.Umeshu => "B87551",
                    _ => "B2AD78"
                });
                Color glass = ArtDirection.Hex("C4C3AE");
                bool stem = Drink is BarDrinkStyle.RedWine or BarDrinkStyle.Martini;
                bool wide = Drink is BarDrinkStyle.Whisky or BarDrinkStyle.Sake or BarDrinkStyle.Umeshu;
                float lip = wide ? .68f : .88f;
                float foot = stem ? .40f : .16f;
                float radius = wide ? .32f : .27f;
                if (Drink == BarDrinkStyle.Martini) radius = .39f;
                float baseRadius = Drink == BarDrinkStyle.Martini ? .048f : stem ? .16f : radius * .78f;
                if (stem)
                {
                    Polygon(glass, new(.474f, .14f), new(.526f, .14f), new(.526f, .44f), new(.474f, .44f));
                    Ellipse(.5f, .14f, .19f, .043f, glass);
                }
                Polygon(glass, new(.5f-radius, lip), new(.5f+radius, lip), new(.5f+baseRadius, foot), new(.5f-baseRadius, foot));
                Ellipse(.5f, foot, baseRadius, .045f, glass);
                float fillTop = lip - .12f;
                float fillRadius = Mathf.Lerp(baseRadius, radius, (fillTop - foot) / (lip - foot)) * .89f;
                Polygon(tone, new(.5f-fillRadius, fillTop), new(.5f+fillRadius, fillTop),
                    new(.5f+baseRadius*.84f, foot+.018f), new(.5f-baseRadius*.84f, foot+.018f));
                Ellipse(.5f, fillTop, fillRadius, .052f, Color.Lerp(tone, Color.white, .24f));
                Ellipse(.5f, lip, radius, .051f, Color.Lerp(glass, Color.white, .35f));
                Ellipse(.5f, lip, radius * .86f, .036f, Color.Lerp(tone, glass, .54f));
                if (Drink == BarDrinkStyle.Beer)
                    Ellipse(.5f, lip, radius * .86f, .046f, ArtDirection.Hex("E9D8A9"));
                if (Drink is BarDrinkStyle.Mojito or BarDrinkStyle.GinTonic)
                {
                    Ellipse(.71f, lip-.02f, .09f, .062f, ArtDirection.Hex("738747"));
                    Ellipse(.74f, lip+.04f, .07f, .035f, ArtDirection.Hex("A0AD62"));
                }
                if (Drink == BarDrinkStyle.Whisky)
                    Polygon(new Color(1f, .94f, .80f, .58f), new(.53f,.40f), new(.65f,.43f), new(.69f,.54f), new(.55f,.56f));
                if (Drink == BarDrinkStyle.Martini)
                    Ellipse(.56f, lip, .071f, .046f, ArtDirection.Hex("7A824E"));
                return;
            }
            bool hot = Drink == BarDrinkStyle.HotOolong;
            bool sparkling = Drink is BarDrinkStyle.LemonSoda or BarDrinkStyle.BerrySoda or BarDrinkStyle.MintAppleSoda;
            Color body = hot ? ArtDirection.Hex("B97C50") : new Color(.91f, .9f, .75f, .6f);
            Color liquid = ArtDirection.Hex(Drink switch
            {
                BarDrinkStyle.HotOolong => "92522D",
                BarDrinkStyle.BerrySoda => "BC546B",
                BarDrinkStyle.MintAppleSoda => "96B96A",
                BarDrinkStyle.JasmineColdBrew => "D2BD65",
                BarDrinkStyle.PeachBlackTea => "C47F53",
                _ => "ECC769"
            });
            if (Honey) liquid = Color.Lerp(liquid, ArtDirection.Hex("C17D38"), .32f);
            float bottom = .15f;
            float rim = hot ? .68f : .87f;
            if (hot)
            {
                Ellipse(.79f, .43f, .16f, .13f, ArtDirection.Hex("9C6347"));
                Ellipse(.8f, .44f, .092f, .072f, ArtDirection.Hex("3B322A"));
            }
            Polygon(body, new(.19f, rim), new(.79f, rim), new(.70f, bottom), new(.27f, bottom));
            Ellipse(.485f, bottom, .216f, .059f, body);
            if (!hot)
            {
                Polygon(liquid, new(.222f, .73f), new(.757f, .73f), new(.667f, bottom + .02f), new(.303f, bottom + .02f));
                Ellipse(.485f, .73f, .268f, .055f, Color.Lerp(liquid, Color.white, .34f));
                if (Honey) Ellipse(.485f, bottom + .026f, .18f, .025f, ArtDirection.Hex("BA782E"));
                for (int i = 0; sparkling && i < 8; i++)
                {
                    float x = .33f + (i * .111f) % .32f;
                    float y = .25f + (i * .141f) % .43f;
                    Ellipse(x, y, .009f + i % 2 * .005f, .012f, new Color(1f, .94f, .75f, .73f));
                }
                if (Drink == BarDrinkStyle.LemonSoda)
                {
                    Ellipse(.78f, .80f, .155f, .13f, ArtDirection.Hex("F3BE51"));
                    Ellipse(.78f, .80f, .125f, .103f, ArtDirection.Hex("FFF2B5"));
                    Ellipse(.78f, .80f, .108f, .088f, ArtDirection.Hex("F7D078"));
                }
            }
            Ellipse(.49f, rim, .30f, .055f, hot ? ArtDirection.Hex("D49E76") : new Color(1, .97f, .87f, .65f));
            Ellipse(.49f, rim, .258f, .039f, hot ? liquid : new Color(liquid.r, liquid.g, liquid.b, .52f));
            Polygon(new Color(1, .96f, .88f, .31f), new(.23f, rim - .04f), new(.26f, rim - .04f),
                new(.337f, bottom + .04f), new(.315f, bottom + .04f));
        }
    }
}
