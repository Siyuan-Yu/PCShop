using System.Linq;
using System.Collections.Generic;
using UnityEngine.UI;
using PCShopSell.Game.Runtime;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _districtRevealOverlay;
        private CanvasGroup _districtRevealTitle;
        private bool[] _districtRevealCanvasStates;
        private Window _communityIntroCallWindow;

        internal bool HasOpenConversation => _windows.Any(window => window.LiveConversation && !window.Closed);

        private void ShowPendingCommunityIntroCall()
        {
            if (!S.CommunityIntroCallWaiting || AnyModalOpen || S.PendingEvent != null || S.IsWorking
                || S.IsGameOver || S.Racing || S.CityActivityExclusive || S.OpeningAgencyGuidePending
                || OpeningMealRestricted || _ctrl.Placing || _ctrl.PetFocusActive) return;
            OpenCommunityIntroCall(incoming: true);
        }

        private void OpenCommunityIntroCall(bool incoming = false)
        {
            if (!S.CommunityIntroAwaitingReply || _communityIntroCallWindow is { Closed: false }) return;
            if (incoming) SoundFx.Play(Sfx.PhoneRing);
            _communityIntroCallWindow = OpenDialogue("landlady", S.CityPerson("landlady")?.Name ?? "李秀兰",
                GameText.Translate(S.CityPersonRole("landlady")) + " · " + GameText.Translate("电话"), "", null, remote: true,
                start: ctx => StartCommunityIntroDialogue(ctx, endCall: true));
            _popups.Add(_communityIntroCallWindow);
        }

        private void StartCommunityIntroDialogue(TalkCtx ctx, bool endCall)
        {
            var session = S;
            var node = session.CurrentDistrictNode;
            if (node?.Id != "community.intro") return;
            session.MarkCommunityIntroCallShown();
            ctx.Show("你那几家店都开起来了吧？我前两天去问租约，听陈启明提起隔壁街那边在找做生意的人。" + "\n"
                + "他认识那边负责商户事务的唐蔚。你要是想见她，我先跟陈启明打声招呼，你再跟他约个时间。",
                new TalkOpt { Id = "DistrictChoice_accept", Label = node.Choices.First(c => c.Id == "accept").Label, Hot = true, Act = () =>
                {
                    if (S != session || !session.BeginDistrictMeeting(node.Id, "accept")) return;
                    if (endCall) ctx.W.Close();
                    else ctx.Show("好，我跟他说一声。你去找他就行。");
                } },
                new TalkOpt { Id = "DistrictChoice_later", Label = "晚点再聊", Act = () =>
                {
                    if (endCall) ctx.W.Close();
                    else ctx.Show("好，等你有空再说。");
                } });
        }

        public void BeginDistrictReveal(string titleText)
        {
            var canvases = new[] { _hudCanvas, _dockCanvas, _labelCanvas, _invitationCanvas, _toastCanvas };
            _districtRevealCanvasStates = canvases.Select(c => c.enabled).ToArray();
            foreach (var canvas in canvases) canvas.enabled = false;
            _districtRevealOverlay = Ui.Panel(_modalCanvas.transform, "DistrictUnlock", new Color(0, 0, 0, .06f)).rectTransform.Fill();
            var title = Ui.Panel(_districtRevealOverlay, "Title", new Color(.07f, .11f, .10f, .86f)).rectTransform;
            title.Anchor(.19f, .12f, .81f, .32f, 0, 0, 0, 0);
            _districtRevealTitle = title.gameObject.AddComponent<CanvasGroup>();
            _districtRevealTitle.alpha = 0;
            var text = Ui.Label(title, titleText, 56, TextAnchor.MiddleCenter, Color.white);
            text.fontStyle = FontStyle.Bold;
            text.rectTransform.Fill(16);
            var hint = Ui.Label(_districtRevealOverlay, GameText.Translate("Esc 跳过"), 16, TextAnchor.MiddleRight, Color.white);
            hint.rectTransform.Anchor(.78f, 0, 1, 0, 0, 16, 24, -50);
        }

        public void SetDistrictRevealTitle(float alpha)
        {
            _districtRevealTitle.alpha = alpha;
            if (_districtRevealOverlay.GetSiblingIndex() < _modalCanvas.transform.childCount - 1)
                _districtRevealOverlay.SetAsLastSibling();
        }

        public void EndDistrictReveal()
        {
            if (_districtRevealOverlay == null) return;
            Kill.It(_districtRevealOverlay.gameObject);
            _districtRevealOverlay = null;
            _districtRevealTitle = null;
            var canvases = new[] { _hudCanvas, _dockCanvas, _labelCanvas, _invitationCanvas, _toastCanvas };
            for (int i = 0; i < canvases.Length; i++) canvases[i].enabled = _districtRevealCanvasStates[i];
            _districtRevealCanvasStates = null;
        }

        private Window _districtStoryWindow;
        private readonly Dictionary<string, (Button Button, Text Caption)> _districtPersonMarks = new();
        private readonly List<RectTransform> _visibleDistrictPersonMarks = new();
        private void UpdateDistrictPersonMarkers()
        {
            var node = S.CurrentDistrictNode;
            var cam = _ctrl.Cam;
            var visible = _visibleDistrictPersonMarks;
            visible.Clear();
            if (node == null || cam == null || _ctrl.InRoom)
            {
                foreach (var mark in _districtPersonMarks.Values)
                    if (mark.Button.gameObject.activeSelf) mark.Button.gameObject.SetActive(false);
                return;
            }
            foreach(string id in node.People.Concat(new[]{S.DistrictMeetingContact}.Where(id=>id!=null)).Concat(S.DistrictStoryState.MeetingPeople).Distinct())
            {
                string objective=S.DistrictPersonObjective(id);var state=S.CityPersonState(id);
                if(objective==null||state==null)continue;
                bool inside=S.CityPersonInside(state);
                var point = S.DistrictPersonPosition(state);
                if(inside && state.LocationPlaceId!=null && S.City.HasPlace(state.LocationPlaceId))point=S.StandOf(S.City.GetPlace(state.LocationPlaceId));
                Vector3 sp=cam.WorldToViewportPoint(StreetWorldBuilder.ToWorld(point,3.3f));
                if(sp.z<=0||sp.x<0||sp.x>1||sp.y<0||sp.y>1)continue;
                if (!_districtPersonMarks.TryGetValue(id, out var mark))
                {
                    var button = Ui.Button(_hudCanvas.transform,"",()=>
                    {
                        if(S.CitySamePlace(id))OpenPersonDialogue(id);
                        else OpenDistrictStory();
                    },18,new Color(.96f,.71f,.12f,.98f));
                    button.name="DistrictPersonMarker_"+id;
                    var rt=(RectTransform)button.transform;rt.anchorMin=rt.anchorMax=Vector2.zero;rt.pivot=new Vector2(.5f,0);
                    rt.sizeDelta = new Vector2(210, 62);
                    mark = (button, button.GetComponentInChildren<Text>());
                    mark.Caption.color = new Color(.12f, .08f, .01f);
                    _districtPersonMarks.Add(id, mark);
                }
                mark.Caption.font = Ui.Font;
                mark.Caption.text = "!  "+GameText.Translate(S.CityPerson(id)?.Name??id)+"\n"+GameText.Translate(inside?"主线 · 在此建筑内":objective);
                // Viewport anchors remain stable across zoom, camera canvases and capture resolutions.
                var markerRect = (RectTransform)mark.Button.transform;
                markerRect.anchorMin=markerRect.anchorMax=new Vector2(sp.x,sp.y);
                markerRect.anchoredPosition=Vector2.zero;
                if (!markerRect.gameObject.activeSelf) markerRect.gameObject.SetActive(true);
                visible.Add(markerRect);
            }
            foreach (var mark in _districtPersonMarks.Values)
                if (mark.Button.gameObject.activeSelf && !visible.Contains((RectTransform)mark.Button.transform))
                    mark.Button.gameObject.SetActive(false);

            int firstOverlayIndex = _hudCanvas.transform.childCount - visible.Count;
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].GetSiblingIndex() == firstOverlayIndex + i) continue;
                foreach (var marker in visible) marker.SetAsLastSibling();
                break;
            }
        }

        public void OpenDistrictStory()
        {
            S.RefreshDistrictNarrative();
            if (S.CommunityIntroAwaitingReply)
            {
                _districtStoryWindow?.Close();
                OpenCommunityIntroCall();
                return;
            }
            if(_districtStoryWindow!=null){_districtStoryWindow.Rebuild();return;}
            string title = GameSession.FirstChapterTrial ? "旧塔经营目标" : "主线 · 街区引荐";
            _districtStoryWindow=OpenWindow(title,820,700,w=>
            {
                w.TitleText.text = GameText.Translate(title);
                var node=S.CurrentDistrictNode;var state=S.DistrictStoryState;
                Line(w.Content,GameText.Format("道路已开放至：{0}", GameText.Translate(GameSession.DistrictName(S.DistrictAccessTier))),20,Ui.Good);
                if(node==null)
                {
                    if (S.FirstChapterTrialCompleted)
                    {
                        Para(w.Content, GameText.Translate("试玩主线已完成"), 24, Ui.Good);
                        Para(w.Content, GameText.Translate("已达成：旧塔至少 5 家开业门店、自有现金 100 万元、无未偿还贷款。"), 18);
                        Para(w.Content, GameText.Translate("你可以继续在旧塔经营。后续片区在完整版中开放。"), 18);
                        Ui.Size(Ui.Button(w.Content, GameText.Translate("继续经营"), w.Close, 18, Ui.ButtonHot), -1, 42);
                        return;
                    }
                    if(state.PendingChapter>0)
                    {
                        Para(w.Content,S.DistrictInvitationText(GameText.Format)+"\n"+GameText.Format("从首次达标起等待满 {0}；到期时若正在睡觉，会改为醒来 2 小时后主动联系。资金随后减少不会取消邀请。关闭窗口后时间才会继续。",
                            Ui.Emphasize(GameText.Format("{0} 小时", DistrictNarrativeCatalog.InvitationDelayDays * 24))),18);
                        return;
                    }
                    Para(w.Content,GameText.Translate(S.DistrictAccessTier==3?"三段引荐已完成，可以继续经营和人物探索。":S.DistrictPrerequisiteBlocker(state.Chapter+1, GameText.Format)??"继续经营，留意新的主线邀请。"),18);
                    return;
                }
                Line(w.Content,GameText.Translate(node.Title),25,Ui.Accent);
                Para(w.Content, GameText.Format("完成奖励　{0}", GameText.Format("现金 {0}", Quests.CompletionCashReward)), 18, Ui.Good);
                var body=Ui.Scroll(w.Content,430);
                if (node.Id == "capital.holdings") { BuildDistrictCommerceProgress(body,w); return; }
                if(S.DistrictCommerceGameplay){BuildDistrictCommerceGameplay(body,w);return;}
                if(S.DistrictCommerceActive)BuildDistrictCommerceProgress(body,w);
                if (node.Id == "capital.review" && S.GetCapitalStakeBlocker(GameText.Format) is string stakeBlocker)
                {
                    Para(body, stakeBlocker, 17, Ui.Warn);
                    if (state.MeetingNodeId == node.Id)
                        Ui.Size(Ui.Button(body, GameText.Translate("稍后重新约见"), () =>
                        { if (S.ReleaseCapitalReviewAppointment()) w.Rebuild(); }, 17), -1, 40);
                    return;
                }
                var person=S.DistrictMeetingContact ?? (state.MeetingNodeId==node.Id?node.People.FirstOrDefault():DistrictNavigationContact(node.People));
                if(node.Id!="community.search"&&person!=null)PortraitCard(body,person,GameText.Translate(S.CityPerson(person)?.Name??person),"",84,()=>{},tagText:null);
                if(node.Id!="community.search")
                {
                    if (S.AtCurrentDistrictMeeting && S.DistrictMeetingBlocker == null && person != null)
                    {
                        if (S.CitySamePlace(person))
                            Ui.Size(Ui.Button(body, GameText.Format("与{0}交谈", GameText.Translate(S.CityPerson(person)?.Name ?? person)),
                                () => OpenPersonDialogue(person, parent: w), 18, Ui.ButtonHot), -1, 42);
                        else
                            Para(body, GameText.Translate("走到主线联系人身边，再和对方交谈。"), 19);
                    }
                    else Para(body,GameText.Translate(state.MeetingNodeId==node.Id
                        ? (S.AtCurrentDistrictMeeting?"你已到达会面点，请留意下方约定时间。":"已约好见面。请按约定前往，双方到场后再交谈。")
                        : node.Id=="community.trial" ? "唐蔚会到安居房产·旧塔店旁收取图页。若她还在忙，请关闭窗口等待约见安排。" : node.Id=="community.meeting" ? "联系陈启明，请他帮忙约唐蔚出来。" : "联系对方约好时间，再前往会面点。"),19);
                    if(state.MeetingNodeId==node.Id)Para(body,S.GetDistrictMeetingDescription(GameText.Format),17,Ui.Good);
                    if(state.MeetingNodeId==node.Id)Para(body,GameText.Dialogue(S.DistrictNodeTerms),17);
                }
                if(node.Id!="community.search"&&state.MeetingNodeId!=node.Id)
                {
                    var contact=node.Id=="community.trial"?null:S.DistrictMeetingContact ?? DistrictNavigationContact(node.People);
                    if(contact!=null)BuildDistrictPersonNavigation(body,contact, allowPhone: true);
                    if (node.Id == "community.trial" && S.City.HasPlace(node.PlaceId))
                        Ui.Size(Ui.Button(body, GameText.Translate("前往安居房产·旧塔店等候"), () => NavigateToDistrictMeeting(node.PlaceId),
                            18, Ui.ButtonHot), -1, 44);
                }
                if(node.Id!="community.search"&&state.MeetingNodeId==node.Id&&!S.AtCurrentDistrictMeeting)
                {
                    string placeId=state.MeetingPlaceId??node.PlaceId;
                    if(S.City.HasPlace(placeId))
                        Ui.Size(Ui.Button(body,GameText.Format(S.DistrictMeetingOutdoors?"前往街边会面点 · {0}":"前往会面地点门前 · {0}",GameText.Translate(S.City.GetPlace(placeId).Name)),
                            ()=>NavigateToDistrictMeeting(placeId),18,Ui.ButtonHot),-1,44).name="DistrictGoToMeeting";
                }
                if(node.Id=="community.search")
                {
                    for(int i=0;i<3;i++)
                    {
                        if(S.CommunityHasPiece(i))continue;
                        int lead=i;string id=GameSession.CommunityLeadPerson(i);
                        Line(body,GameText.Translate(S.CityPerson(id)?.Name??id)+" · "+GameText.Translate(GameSession.CommunityPieceName(i)),19,Ui.Accent);
                        Para(body,S.CommunityLeadStatus(i, GameText.Format),17);
                        if (S.CommunityBoxAvailable(lead))
                            Ui.Size(Ui.Button(body, GameText.Translate("前往藏箱地点"), () =>
                            {
                                CloseAllWindows();
                                S.GoToCommunityBox(lead);
                            }, 16), -1, 38);
                        if(S.CommunityHasClue(lead))continue;
                        var completedOuting=S.CommunityLeadCompletedActivity(lead);
                        if(completedOuting!=null)
                        {
                            Ui.Size(Ui.Button(body,GameText.Translate("查看活动结算 · 听取藏箱线索"),()=>OpenCityActivitySettlement(completedOuting.Id),16),-1,38);
                            continue;
                        }
                        var outing=S.CommunityLeadAppointment(lead);
                        if(!S.CommunityHasOuting(lead)&&outing!=null&&S.City.HasPlace(outing.VenueId))
                        {
                            string venue=outing.VenueId;
                            Para(body,GameText.Format("已约好：{0} · {1}", GameText.Translate(S.City.GetPlace(venue).Name), CityTime(outing.ScheduledStart)),16,Ui.Good);
                            if(S.CurrentPlace?.Id!=venue)
                                Ui.Size(Ui.Button(body,GameText.Format("前往活动地点 · {0}",GameText.Translate(S.City.GetPlace(venue).Name)),()=>GoToScheduledCityActivity(outing.Id),16),-1,38).name="DistrictGoToActivity_"+id;
                        }
                        else BuildDistrictPersonNavigation(body,id, allowPhone: true);
                    }
                }
                else if(node.Id!="community.trial" || state.MeetingNodeId==node.Id)
                {
                    string who=state.MeetingNodeId!=node.Id?(S.CityPerson(person)?.Name??person):(S.CityPerson(S.DistrictMeetingContact)?.Name??S.DistrictMeetingContact);
                    Para(body,GameText.Format(state.MeetingNodeId!=node.Id
                        ? "联系{0}商量本次会面。"
                        : "到场后与{0}交谈，完成当前事项。任务页不会代替对话或交付。",GameText.Translate(who)),17,Ui.Good);
                    if(S.AtCurrentDistrictMeeting)
                    {
                        string why=S.GetDistrictMeetingBlocker(GameText.Format)??S.DistrictCommerceBlocker;
                        if(why!=null)Para(body,GameText.Translate(why),17,Ui.Warn);
                    }
                }
                Ui.Size(Ui.Button(w.Content,GameText.Translate("刷新进度"),()=>{S.RefreshDistrictNarrative();w.Rebuild();},16),-1,36);
                Para(w.Content,GameText.Translate("会面需自行前往。此窗口打开时暂停时间；等人时请先关闭窗口。"),15,Ui.Dim);
            },onClosed:()=>_districtStoryWindow=null);
        }


        private string DistrictNavigationContact(IEnumerable<string> people) => people.Where(id=>S.CityPersonState(id)!=null).OrderBy(id=>
        {
            var p=S.CityPersonState(id);string location=p.LocationPlaceId??p.Route?.TargetPlaceId;
            return S.City.HasPlace(location)&&S.DistrictAccessBlocker(S.City.GetPlace(location))!=null?1:0;
        }).FirstOrDefault();

        private string DistrictContactHint(string id, string name) => S.IsMet(id)
            ? GameText.Format("可在手机通讯录给{0}发消息，也可以当面聊。", GameText.Translate(name))
            : GameText.Format("先当面找{0}。认识后也可用手机通讯录联系。", GameText.Translate(name));

        private void BuildDistrictPersonNavigation(Transform body,string id,bool allowPhone = false)
        {
            var person=S.CityPersonState(id);if(person==null)return;
            string name=GameText.Translate(S.CityPerson(id)?.Name??id);
            if (allowPhone)
                Para(body, DistrictContactHint(id, name), 17);
            if(S.CitySamePlace(id))
            {
                Para(body,GameText.Format("{0}就在附近。关闭任务窗口，走到本人身边按 F 交谈。", name),16,Ui.Good);return;
            }
            var place = S.DistrictPersonCurrentPlace(person);
            string blocker = S.DistrictAccessBlocker(place);
            Para(body, PersonCurrentLocationText(person, name), 17, Ui.Good);
            if (place != null)
            {
                if (blocker != null) Para(body, GameText.Format("{0}片区尚未开放。", GameText.Translate(GameSession.DistrictName(S.DistrictTierOf(place)))), 16, Ui.Warn);
                else if (place.Kind == PlaceKind.Home && place != S.Home)
                    Para(body, GameText.Translate("到门口按 F，点击在家住户的头像交谈。"), 15, Ui.Dim);
            }
            Ui.Size(Ui.Button(body,GameText.Format("前往寻找 · {0}",name),()=>NavigateToDistrictPerson(id),17,Ui.ButtonHot,blocker == null)
                .Tip(GameText.Translate(blocker)),-1,40).name="DistrictFindPerson_"+id;
            if (person.Route != null)
                Para(body, GameText.Translate("对方仍在移动，导航使用出发时的位置。"), 15, Ui.Dim);
        }

        private string PersonCurrentLocationText(CityPersonState person, string name, bool showHomeAddress = true)
        {
            var place = S.DistrictPersonCurrentPlace(person);
            if (place != null)
                return GameText.Format("{0}目前在{1}。", name, place.Kind == PlaceKind.Home && !showHomeAddress
                    ? GameText.Translate("住处") : LocalizedCityPlaceName(place));
            var position = S.DistrictPersonPosition(person);
            var landmark = S.City.Places.OrderBy(p =>
            {
                var point = S.StandOf(p);
                double x = point.X - position.X, y = point.Y - position.Y;
                return x * x + y * y;
            }).FirstOrDefault();
            return GameText.Format(person.Route != null ? "{0}目前在：{1}附近，正在途中。" : "{0}目前在：{1}附近。",
                name, landmark == null ? GameText.Translate("街道") : LocalizedCityPlaceName(landmark));
        }

        private void NavigateToDistrictMeeting(string placeId)
        {
            CloseAllWindows();
            if (placeId == S.DistrictNodePlaceId && S.DistrictMeetingStreetNode is string streetNode) S.GoTo(streetNode);
            else S.BeginCityTravel(placeId, enter: false);
        }

        private void NavigateToDistrictPerson(string id)
        {
            if (S.GoToDistrictPerson(id)) CloseAllWindows();
        }

        // Main-quest actions belong to the existing character conversation, never the tracker.
        private void BuildQuestItems(Window w)
        {
            var state=S.DistrictStoryState;
        }

        private string DistrictDialogueContext(string personId, bool remote)
        {
            var node = S.CurrentDistrictNode;
            if (node == null || node.Id == "community.intro" || S.CommunitySearchActive || S.DistrictCommerceGameplay)
                return null;

            var state = S.DistrictStoryState;
            bool isBroker = node.Id == "community.meeting" && personId == "keeper_agent";
            if (!isBroker && personId != S.DistrictMeetingContact && !state.MeetingPeople.Contains(personId))
                return null;

            if (state.MeetingNodeId != node.Id)
            {
                return node.Id switch
                {
                    "community.meeting" => "李姐跟我提过你。唐蔚最近在找几页旧街的图，我帮你约她，让她当面跟你说吧。",
                    "community.clue" => "你是来问唐蔚那张图的吧？那天搬家我在场。咱们找个时间，我慢慢跟你说。",
                    "community.trial" => "图都找齐了？我一会儿过去，咱们在中介旁边碰面。",
                    _ => "这事当面说方便些。咱们约个时间吧。"
                };
            }

            string time = DistrictSpeechTime(state.MeetingAt);
            if (!S.AtCurrentDistrictMeeting)
                return isBroker ? DistrictBookedSpeech(node.Id)
                    : GameText.Format("咱们约的是{0}，在{1}碰面。到那儿再细说。", time, DistrictSpeechMeetingPlace(state));
            if (remote)
                return "这事等见面再细聊吧。";

            var waiting = state.MeetingPeople.Where(id => id != personId)
                .Where(id => S.CityPersonState(id)?.Route != null
                    || S.CityPersonState(id)?.LocationPlaceId != state.MeetingPlaceId)
                .Select(id => GameText.Translate(S.CityPerson(id)?.Name ?? "另一位")).ToArray();
            string waitingFor = string.Join(GameText.Translate("、"), waiting);
            if (S.Clock.Now.TotalMinutes < state.MeetingAt)
                return waiting.Length > 0
                    ? GameText.Format("你来得早。我跟{0}约的是{1}，人还在路上，先在这儿等会儿吧。", waitingFor,time)
                    : GameText.Format("你来得早。咱们约的是{0}，先在这儿等会儿吧。", time);
            if (waiting.Length > 0)
                return GameText.Format("{0}还在路上。咱们再等一会儿，人到齐了再聊。", waitingFor);
            if (S.DistrictMeetingBlocker != null)
                return "先在这儿等会儿吧，人到齐了再说。";

            if (isBroker) return "唐蔚到了。你过去跟她聊吧，我就不打扰了。";
            if (personId != S.DistrictMeetingContact)
                return DistrictCharacterLine(node, personId) ?? "人齐了，咱们说正事吧。";
            return node.Id switch
            {
                "community.meeting" => "你好，我是唐蔚。陈启明跟我说你对旧街熟，有件和那边的小店有关的事，想请你帮忙。",
                "community.clue" => "你来了。唐蔚把找图的事跟你说了吧？那天搬家的事，我还记得。",
                "community.trial" => "你把图带来了？拿给我看看，三页都在吗？",
                _ => DistrictCharacterLine(node, personId) ?? "你来了，咱们说正事吧。"
            };
        }

        private string DistrictSpeechTime(long minute)
        {
            var time = new PCShopSell.Core.Time.GameTimestamp(minute);
            int days = time.Date.TotalDays - S.Clock.Today.TotalDays;
            string day = days == 0 ? "今天" : days == 1 ? "明天" : days == 2 ? "后天" : days == -1 ? "昨天" : time.Date.ToString();
            if (MenuLocalization.Current != GameLanguage.Chinese)
                return days >= -1 && days <= 2
                    ? GameText.Translate(day) + " " + Ui.Hm(time.MinuteOfDay)
                    : GameText.Format("第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day, Ui.Hm(time.MinuteOfDay));
            string period = time.Hour < 6 ? "凌晨" : time.Hour < 12 ? "上午" : time.Hour < 13 ? "中午" : time.Hour < 19 ? "下午" : "晚上";
            int hour = (time.Hour + 11) % 12 + 1;
            return day + period + hour + "点" + (time.Minute == 0 ? "" : time.Minute + "分");
        }

        private string DistrictSpeechMeetingPlace(DistrictProgress state)
        {
            if (!S.City.HasPlace(state.MeetingPlaceId)) return GameText.Translate("约好的地方");
            string place = GameText.Translate(S.City.GetPlace(state.MeetingPlaceId).Name);
            return GameText.Format(S.DistrictMeetingOutdoors ? "{0}旁边的空地" : "{0}门口", place);
        }

        private string DistrictBookedSpeech(string nodeId)
        {
            var state = S.DistrictStoryState;
            if (state.MeetingNodeId != nodeId) return "行，那就改天再说。";
            string time = DistrictSpeechTime(state.MeetingAt);
            string place = DistrictSpeechMeetingPlace(state);
            return nodeId == "community.meeting"
                ? GameText.Format("我跟唐蔚说好了，{0}在{1}见。她会过去，你到时候找她就行。", time,place)
                : GameText.Format("那就说定了，{0}在{1}见。", time,place);
        }

        private string DistrictCharacterLine(DistrictNarrativeNode node, string personId)
        {
            string name = S.CityPerson(personId)?.Name;
            if (string.IsNullOrEmpty(name)) return null;
            string speaker = name + "：";
            int start = node.Dialogue.IndexOf(speaker, System.StringComparison.Ordinal);
            if (start < 0) return null;
            start += speaker.Length;
            int end = node.Dialogue.Length;
            foreach (string otherId in node.People.Where(id => id != personId))
            {
                string otherName = S.CityPerson(otherId)?.Name;
                if (string.IsNullOrEmpty(otherName)) continue;
                int next = node.Dialogue.IndexOf(otherName + "：", start, System.StringComparison.Ordinal);
                if (next >= 0 && next < end) end = next;
            }
            return node.Dialogue.Substring(start, end - start).Trim();
        }

        private string DistrictConversationResult(DistrictNarrativeNode node, string personId) => node.Id switch
        {
            "community.meeting" => "那就拜托你了。先去问问李秀兰吧，那几个箱子托给了谁，她最清楚。",
            "community.clue" => "远航和维成的号码给你发过去了。你哪天想去旧塔小公园，叫我一声。",
            "community.trial" => DistrictCharacterLine(node, personId) ?? "三页都齐了。谢谢你，我这就把那些小店补进名册。",
            "capital.invitation" or "capital.review" => DistrictCharacterLine(node, personId) ?? node.Dialogue,
            _ => "好，那就这么定了。"
        };

        private void AddDistrictDialogue(List<TalkOpt> options,string personId,bool remote,bool near,TalkCtx ctx,System.Action<string> reply)
        {
            var node=S.CurrentDistrictNode;var state=S.DistrictStoryState;
            if (S.CommunityIntroAwaitingReply)
            {
                if (personId == "landlady")
                    options.Add(new TalkOpt { Label = "聊聊隔壁街的事", Mainline = true, Hot = true,
                        Blocker = remote || near ? null : "对方已离开。", Act = () => StartCommunityIntroDialogue(ctx, endCall: false) });
                return;
            }
            if (personId == "life_enterprise" && S.DistrictCapitalActive
                && (node?.Id is "capital.holdings" or "capital.review"))
                options.Add(new TalkOpt { Label = "请沈远比较上市公司", Act = OpenCapitalStockComparison });
            if(node==null||S.CommunitySearchActive||S.DistrictCommerceGameplay)return;
            if(personId!=S.DistrictMeetingContact)return;
            string local=remote||!near?"请走到本人身边，当面商谈。":null;
            if(node.Id == "expo.invitation")
                foreach(var brand in S.BrandBusiness.Brands)
                {
                    string id=brand.Id;
                    options.Add(new TalkOpt{Label=GameText.Format("商定参与品牌：{0}",brand.Name),Mainline=true,Blocker=local,
                        Act=()=>reply(S.SelectDistrictCommerceBrand(id)?"已选定本次参与的品牌。":"该品牌尚不满足条件。")});
                }
            if (node.Id == "capital.review" && S.GetCapitalStakeBlocker() != null)
            {
                options.Add(new TalkOpt { Label = "查看大股东进度", Mainline = true, Hot = true,
                    Act = OpenDistrictCapitalGameplay });
                if (state.MeetingNodeId == node.Id)
                    options.Add(new TalkOpt { Label = "稍后重新约见", Mainline = true,
                        Act = () => { if (S.ReleaseCapitalReviewAppointment()) reply(GameText.Translate("持股达标后可以再约。")); } });
                return;
            }
            if(state.MeetingNodeId!=node.Id)
            {
                string bookingBlocker = remote ? S.RemoteConversationBlocker(personId) : near ? null : "对方已离开。";
                if(node.Choices.Length==0)
                    options.Add(new TalkOpt{Label=node.Id=="community.meeting"?"请陈启明约唐蔚":"约见面",Mainline=true,Invitation=true,Blocker=bookingBlocker,
                        Act=()=>reply(S.BeginDistrictMeeting(node.Id) ? DistrictBookedSpeech(node.Id) : "这会儿约不上，咱们晚点再试吧。")});
                foreach(var option in node.Choices)
                {
                    var choice=option;
                    string label=choice.Label;
                    options.Add(new TalkOpt{Label=label,Mainline=true,Hot=true,Blocker=bookingBlocker,
                        Act=()=>reply(S.BeginDistrictMeeting(node.Id, choice.Id) ? DistrictBookedSpeech(node.Id) : "这会儿约不上，咱们晚点再试吧。")});
                }
                return;
            }
            if(!S.AtCurrentDistrictMeeting && S.City.HasPlace(state.MeetingPlaceId))
            {
                string placeId=state.MeetingPlaceId;
                options.Add(new TalkOpt{Label=GameText.Format("前往约定会面点 · {0}",GameText.Translate(S.City.GetPlace(placeId).Name)),Mainline=true,Hot=true,Act=()=>
                {
                    CloseAllWindows();
                    if(S.DistrictMeetingStreetNode is string streetNode)S.GoTo(streetNode);
                    else S.BeginCityTravel(placeId,enter:false);
                }});
                return;
            }
            string action=node.Id=="community.meeting"?"听听唐蔚找这张图做什么"
                :node.Id=="community.clue"?"询问三页图分别由谁保管"
                :node.Id=="community.trial"?"交付三份图页，完成引荐"
                :node.Id=="capital.review"?"核对持股，完成引荐"
                :node.Id.EndsWith(".invitation")?"接受邀请，开始准备"
                :"确认履约记录，完成引荐";
            string meetingBlocker = S.GetDistrictMeetingBlocker(GameText.Format);
            string unavailable = meetingBlocker == null ? S.DistrictCommerceBlocker
                : S.Clock.Now.TotalMinutes < state.MeetingAt ? "会面时间还没到" : "会面条件还没满足";
            void FinishMeeting()
            {
                if (S.ActDistrictNode(node.Id)) reply(DistrictConversationResult(node, personId));
                else reply("这事还没办妥，咱们一会儿再说。");
            }
            options.Add(new TalkOpt { Label = action, Mainline = true, Hot = true, SeparateBlocker = true, Blocker = local ?? unavailable,
                Act = () =>
                {
                    if (node.Id is "community.meeting" or "community.clue")
                        StartCommunityMeetingDialogue(ctx, node.Id, FinishMeeting);
                    else
                        FinishMeeting();
                } });
        }

        private static void StartCommunityMeetingDialogue(TalkCtx ctx, string nodeId, System.Action finish)
        {
            if (nodeId == "community.meeting")
            {
                ctx.Show("我在准备街区介绍会。新名册上漏了几家还在做生意的老铺子，有的连门牌都换过，照着新名册去找根本找不着。" + "\n"
                    + "以前有人沿街走了一遍，把店名和出入口画在三张纸上。搬家那天图拆开装箱了，我只知道李秀兰在场。" + "\n"
                    + "我走不开，你愿意替我去问问李秀兰，把那三页找齐吗？",
                    new TalkOpt { Label = "接受寻找三页商铺图的委托", Hot = true, Act = finish },
                    new TalkOpt { Label = "我再想想", Act = () => ctx.Show("好。你想清楚了，再过来找我。") });
                return;
            }

            const string plans = "我想去旧塔小公园走走，远航想约你在街坊餐厅吃顿饭。维成爱淘旧物，你陪他去青湾旧物市场逛一趟，挑件合他心意的东西送他。";
            void SharePlans(string text) => ctx.Show(text,
                new TalkOpt { Label = "记下联系方式", Hot = true, Act = finish });
            ctx.Show("那天要清空屋子，东西太多，人又都往不同地方走。三张图后来我、林远航、周维成各收了一张。",
                new TalkOpt { Label = "为什么分开保管？", Act = () =>
                    SharePlans("那三张当时已经拆开了，又赶上下雨。我们就各把一张夹进手边的资料箱，想着等安顿好了再拼回去。" + "\n" + plans) },
                new TalkOpt { Label = "我怎么联系他们？", Hot = true, Act = () => SharePlans(plans) });
        }

#if UNITY_EDITOR
        private void BuildCommunityConditionsCheat(Transform content,System.Action rebuild)
        {
            string why=S.DebugCommunityConditionsBlocker;
            Ui.Size(Ui.Button(content,"三人寻物：一键满足好感和娱乐条件",()=>{S.DebugPrepareCommunityConditions();rebuild();},17,Ui.ButtonHot,why==null),-1,48)
                .name="CheatCommunityConditions";
            Para(content,why??"仅补齐三人的好感与娱乐条件、通讯录；需自己打听线索、找箱子、拼图和交付。",15,Ui.Dim);
        }

        private void OpenDistrictAcceptance()
        {
            OpenWindow("区域主线 · 直接进入验收",780,660,w=>
            {
                var body=Ui.Scroll(w.Content,560);
                Para(body,"可直接选择任意一段：自动完成此前主线、开放此前区域、补齐本段门店与资金，并立即收到邀请。回复消息后亲自验收本段任务，完成后才开放下一区域。",18);
                string[] labels={"① 旧塔 → 桥东：5家店＋自有现金100万","② 桥东 → 林荫里：品牌展会与订单交付","③ 林荫里 → 云庭：4 家公司持股 20%"};
                for(int stage=1;stage<=3;stage++)
                {
                    int chapter=stage;string why=S.DebugDistrictAcceptanceBlocker(stage);
                    Ui.Size(Ui.Button(body,labels[stage-1],()=>{S.DebugEnterDistrictAcceptance(chapter);w.Rebuild();},17,Ui.ButtonHot,why==null),-1,58).name="DistrictPrerequisites_"+stage;
                    if(why!=null)Line(body,why,15,Ui.Dim);
                }
                Para(body,"第一段准备5家旧塔的店和100万元自有现金；第二段准备6家桥东的店、3000万元净资产和真实品牌；第三段准备林荫里的供货门店、知名度100的品牌和10万元周转金。重复点击只补缺口，不重复创建门店，也不重置当前任务进度。",16);
                Para(body,"后两段验收会准备3种商品各至少150件。第三段仅跳过行业月营收的入场门槛，不生成虚构营业收入；参展、签约代言人、持股与会面仍由玩家完成。",16,Ui.Warn);
                BuildCommunityConditionsCheat(body,w.Rebuild);
                Line(body,"当前通行："+GameSession.DistrictName(S.DistrictAccessTier),18,Ui.Good);
                Ui.Size(Ui.Button(body,"查看主线邀请",()=>{w.Close();OpenDistrictStory();},18),-1,44);
                Para(body,"在当前档准备验收场景：保留已有资产与关系，跳过此前任务；不会替你完成选中的这一段。",15,Ui.Dim);
            });
        }
#endif
    }
}
