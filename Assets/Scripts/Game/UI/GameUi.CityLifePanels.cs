using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _cityActivityHud;
        private Text _cityActivityHudText;
        private Button _cityActivityGo, _cityActivityDetails, _cityActivityEnd;
        private string _cityHudActivityId;
        private float _cityHudRefresh;
        private GameSession _cityHudSession;
        private readonly HashSet<string> _dismissedCityActivityHud = new HashSet<string>();

        private static string CityTime(long minute)
        {
            var time = new GameTimestamp(Math.Max(0, minute));
            return GameText.Format("第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day,
                $"{time.Hour:00}:{time.Minute:00}");
        }
        private string CityPlaceHours(Place p)
        {
            if (S.IsOwnedVenue(p))
            {
                var venue = S.VenueOperation(p.Id);
                return venue.Open == venue.Close || venue.Open == 0 && venue.Close == GameTimestamp.MinutesPerDay
                    ? GameText.Translate("全天开放") : $"{venue.Open / 60:00}:{venue.Open % 60:00}—{venue.Close / 60:00}:{venue.Close % 60:00}";
            }
            var shop = S.ShopAt(p);
            if (shop == null && GameSession.SupplierClosesOnWeekend(p)) return S.OpeningHoursText(p);
            int open = shop?.Sim.OpenMinute ?? (p.ExplicitEntrance ? p.OpenMinute : 0);
            int close = shop?.Sim.CloseMinute ?? (p.ExplicitEntrance ? p.CloseMinute : 0);
            if (open == close || open == 0 && close == GameTimestamp.MinutesPerDay)
                return p.Business is "venue_hike" or "venue_park" ? GameText.Translate("全天开放") : GameText.Translate("24小时营业");
            return $"{open / 60:00}:{open % 60:00}—{(close < open ? GameText.Translate("次日") + " " : "")}{close / 60:00}:{close % 60:00}";
        }
        public void OpenCityPeople() => OpenContactsPanel();

        /// <summary>名望一行字：数值 + 档位；看别人时再和玩家自己比一比。</summary>
        private string StandingText(double value, bool compareWithPlayer)
        {
            string text = GameText.Format("名望 {0:0} · {1}", value, GameText.Translate(PersonStanding.Label(value)));
            if (!compareWithPlayer || !S.HasShop) return text;
            double mine = S.PlayerShop.Reputation;
            return text + " · " + GameText.Translate(value > mine + 2 ? "比你高" : value < mine - 2 ? "比你低" : "和你相当");
        }
        private bool CanTalkToScenePerson(string personId) => S.CitySamePlace(personId)
            && (!_ctrl.InVisit || _ctrl.VisitRoom?.CanReachResident(personId) == true);

        private static string ProfileRoleText(string role)
        {
            const string employed = "（受聘）";
            if (role != null && role.EndsWith(employed, StringComparison.Ordinal))
                return GameText.Format("{0}（受聘）", GameText.Translate(role.Substring(0, role.Length - employed.Length)));
            return GameText.Translate(role);
        }

        public void OpenCityPerson(string personId)
        {
            if (TryOpenBarPerson(personId)) return;
            if (CanTalkToScenePerson(personId)) OpenPersonDialogue(personId);
            else OpenCityPersonProfile(personId);
        }
        public void OpenCityPersonProfile(string personId, Action onClosed = null, bool fromConversation = false)
        {
            var definition = S.CityPerson(personId);
            var npc = Npcs.Get(personId);
            var staff = Rosters.Get(personId) ?? Residents.Get(personId)?.Person;
            string name = definition?.Name ?? npc?.Name ?? staff?.Name;
            if (name == null) { Toast(GameText.Translate("人物资料暂不可用。")); return; }
            int memoryPage = 0;
            OpenWindow(name + " · 人物资料", 800, 800, w =>
            {
                string displayName = GameText.Translate(name);
                w.TitleText.text = GameText.Format("{0} · 人物资料", displayName);
                var state = S.CityPersonState(personId);
                string[] topics = state?.KnownTopics ?? Array.Empty<string>();
                if (fromConversation)
                {
                    w.LiveConversation = true;
                    w.LiveKey = () => ConversationViewKey(personId) + "|" + S.MemoriesOf(personId).Count() + "|" + S.LearnedPersonStories(personId).Length;
                    w.LiveStamp = w.LiveKey();
                }
                var top = Ui.Row(w.Content, 270, 16);
                PortraitCard(top, personId, displayName, "", 145, null);
                var info = Ui.Rect(top, "PersonDetails"); Ui.VList(info, 6, 0); Ui.Size(info, -1, -1, 1);
                Line(info, PersonNameWithKolBadge(personId, displayName), 25, Ui.Accent);
                if (NpcNames.Alias(personId) is string alias)
                    Line(info, personId == "res_tea" ? GameText.Translate("熟人称呼：小雨")
                        : GameText.Format("熟人称呼：{0}", GameText.Translate(alias)), 15, Ui.Dim);
                Para(info, ProfileRoleText(definition != null ? S.CityPersonRole(personId) : npc?.Role ?? staff?.Role), 18);
                Line(info, GameText.Format("熟悉度 {0}", S.Relation(personId)), 17, Ui.Good);
                Line(info, StandingText(S.PersonStandingOf(personId), true), 17, Ui.Accent).name = "PersonStanding";
                Ui.Size(Ui.Bar(info, S.Relation(personId) / 100f, Ui.Accent), -1, 8);
                Para(info, GameText.Translate(S.IsMet(personId) ? "已存入通讯录" : S.Flags.Contains("heard:" + personId)
                    ? "从熟人口中听说过 · 尚未与本人交谈" : "首次交谈后加入通讯录"), 16, Ui.Dim);
                BuildWorkAttributeRow(info, S.CityPersonAttributes(personId));
                if (!fromConversation)
                {
                    var actions=Ui.Row(w.Content,38,6);
                    bool samePlace = S.CitySamePlace(personId);
                    bool needsSeat = samePlace && _ctrl.InBarRoom && !_ctrl.BarPlayerSeated;
                    bool nearby = CanTalkToScenePerson(personId) && !needsSeat;
                    var location = S.DistrictPersonCurrentPlace(state);
                    string findBlocker = state == null ? "暂时没有位置可导航" : S.DistrictAccessBlocker(location);
                    if (nearby || samePlace || state != null)
                    {
                        string label = nearby ? "现场交谈" : needsSeat ? "去吧台坐下" : samePlace ? "走到对方身边" : "前往找人";
                        string hint = nearby ? "可以送礼，或办理需要见面的任务"
                            : needsSeat ? "请走到吧台空座，按 F 坐下。"
                            : samePlace ? "走到本人身边按 F 交谈。"
                            : findBlocker ?? (state.Route != null ? "对方仍在移动，导航使用出发时的位置。" : "前往对方当前所在的位置");
                        Ui.Size(Ui.Button(actions, GameText.Translate(label), () => ApproachProfilePerson(personId), 17, Ui.ButtonHot,
                            samePlace || findBlocker == null), -1, 38, 1).Tip(GameText.Translate(hint)).name = "PersonProfileApproach";
                    }
                    string callBlocker = S.RemoteConversationBlocker(personId);
                    bool saved = callBlocker == null && S.SavedConversationContacts().Any(c => c.Id == personId);
                    Ui.Size(Ui.Button(actions, GameText.Translate("打电话"), () => OpenPersonDialogue(personId, parent:w, remote:true), 17, Ui.ButtonBg, saved), -1, 38, 1)
                        .Tip(GameText.Translate(saved ? "远程闲聊、打听消息，也可以发起支持电话办理的邀约" : callBlocker ?? "先当面聊一聊"));
                    string inviteBlocker = S.CityInviteBlocker(personId);
                    Ui.Size(Ui.Button(actions, GameText.Translate(inviteBlocker ?? "邀约"), () => OpenInvitePanel(personId), 17, Ui.ButtonSecondary, inviteBlocker == null), -1, 38, 1);
                    string outing = state?.LeisureTargetId;
                    bool showLocation = !samePlace && state != null;
                    if (saved && state != null && S.City.HasPlace(outing) && state.ActivityId == null && state.VisitId == null
                        && S.DistrictAccessBlocker(S.City.GetPlace(outing)) == null)
                    {
                        var place = S.City.GetPlace(outing);
                        if (state.Route?.TargetPlaceId == outing)
                            Line(w.Content, GameText.Format("正前往{0} · 预计 {1} 到达", GameText.Translate(place.Name),
                                Ui.Hm((int)(state.Route.ArriveMinute % 1440))), 16, Ui.Dim);
                        else if (state.Route == null && state.LocationPlaceId == outing && state.LeisureNextMove > S.Clock.Now.TotalMinutes)
                        {
                            Line(w.Content, GameText.Format("在{0} · 预计停留到 {1}", GameText.Translate(place.Name),
                                Ui.Hm((int)(state.LeisureNextMove % 1440))), 16, Ui.Dim);
                            showLocation = false;
                        }
                    }
                    if (showLocation)
                        Line(w.Content, PersonCurrentLocationText(state, displayName, topics.Contains("life")), 16, Ui.Dim);
                    if (!samePlace && findBlocker != null) Line(w.Content, GameText.Translate(findBlocker), 15, Ui.Dim);
                }
                Line(w.Content, GameText.Translate("关于这个人"), 20, Ui.Accent);
                var traits = S.ConversationTraits(personId);
                for (int i = 0; i < traits.Length; i++)
                {
                    if (!traits[i].Known) continue;
                    string detail = i == 1 && personId != "res_cook" && npc?.GiftName is string gift
                        ? GameText.Format("喜欢收到：{0}。", GameText.Translate(gift))
                        : GameText.Dialogue(S.ConversationTraitText(personId, i));
                    Para(w.Content, i == 0 || personId == "res_cook" ? GameText.Format("兴趣 · {0}", detail) : detail, 17);
                }
                if (S.PersonRelationshipText(personId) is string relationship)
                    Line(w.Content, GameText.Format("感情状态 · {0}", GameText.Dialogue(relationship)), 17, S.IsPlayerPartner(personId) ? Ui.Accent : Ui.Dim);
                if (S.NextPartnerDateHint(personId, (title, activity) => GameText.Format("{0} · {1}",
                    GameText.Translate(title), GameText.Translate(activity))) is string nextDate)
                    Para(w.Content, GameText.Format("下次约会 · {0}", nextDate), 17, Ui.Accent);
                if (NpcPerks.Describe(personId) is string perk && !string.IsNullOrEmpty(perk))
                {
                    Para(w.Content, GameText.Format("交情好处 · {0}", GameText.Dialogue(perk)), 16, Ui.Dim);
                    if (npc?.IsTipster == true) Para(w.Content, GameText.Dialogue(TrustText(npc)), 16, Ui.Dim);
                }
                if (definition != null)
                    Line(w.Content, topics.Contains("life") ? GameText.Format("年龄：{0} 岁", definition.Age)
                        : GameText.Translate("年龄：尚未聊起"), 17);
                bool publicWork = state != null && S.CurrentPlace != null && state.LocationPlaceId == state.WorkPlaceId && state.LocationPlaceId == S.CurrentPlace.Id;
                string workplace = topics.Contains("work") || publicWork
                    ? state?.WorkPlaceId != null && S.City.HasPlace(state.WorkPlaceId)
                        ? LocalizedCityPlaceName(S.City.GetPlace(state.WorkPlaceId)) : GameText.Translate("目前没有固定工作地点")
                    : GameText.Translate("尚未聊起");
                Para(w.Content, GameText.Format("工作地点：{0}", workplace), 17);
                string address = GameText.Translate("尚未聊起");
                if (topics.Contains("life") && state != null)
                {
                    var residence = S.City.HasPlace(state.HomePlaceId) ? S.City.GetPlace(state.HomePlaceId) : null;
                    address = LocalizedPersonAddress(residence, state.Address);
                }
                Para(w.Content, GameText.Format("生活与住处：{0}", address), 17, Ui.Dim);
                if (topics.Contains("life") && state != null && S.City.HasPlace(state.HomePlaceId))
                {
                    var home = S.City.GetPlace(state.HomePlaceId);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("前往住址"), () => { CloseAllWindows(); _ctrl.GoToPlace(home); },
                        17, Ui.ButtonBg, S.DistrictAccessBlocker(home) == null), -1, 38);
                }

                Line(w.Content, GameText.Translate("生平与故事"), 20, Ui.Accent);
                var stories = S.LearnedPersonStories(personId);
                if (stories.Length == 0) Para(w.Content, GameText.Translate("还没有听对方讲过自己的经历。以后随便聊聊时，慢慢了解。"), 17, Ui.Dim);
                else
                {
                    foreach (var story in stories) Para(w.Content, GameText.Dialogue(story), 18);
                    Para(w.Content, GameText.Translate("这里只整理已经亲口听过的经历；尚未讲述的故事不会提前展开。"), 15, Ui.Dim);
                }
                var relations = S.PersonCircle(personId, GameText.Render).Where(relation => (state?.KnownRelations ?? Array.Empty<string>()).Contains(relation.PersonId)).ToArray();
                if (relations.Length > 0)
                {
                    Line(w.Content, GameText.Translate("提起过的人"), 20, Ui.Accent);
                    foreach (var relation in relations) Para(w.Content, GameText.Translate(relation.Name) + " · "
                        + GameText.Dialogue(relation.Relationship), 17, Ui.Dim);
                }
                Line(w.Content, GameText.Translate("与你的相处记录"), 20, Ui.Accent);
                if (S.RelationshipIllustrationTitle(personId) is string illustrationTitle)
                    Ui.Size(Ui.Button(w.Content, GameText.Format("回看 · {0}", GameText.Translate(illustrationTitle)),
                        () => OpenRelationshipMemory(personId, illustrationTitle), 17, Ui.ButtonSecondary), -1, 38);
                BuildDateSceneMemories(w.Content, personId);
                var memories = S.MemoriesOf(personId).ToArray();
                const int pageSize = 8;
                int pages = Math.Max(1, (memories.Length + pageSize - 1) / pageSize);
                memoryPage = Math.Min(memoryPage, pages - 1);
                if (memories.Length == 0) Para(w.Content, GameText.Translate("还没有实际相处记录。"), 17, Ui.Dim);
                else
                {
                    foreach (var memory in memories.Skip(memoryPage * pageSize).Take(pageSize))
                    {
                        Line(w.Content, CityTime(memory.Minute), 15, Ui.Dim);
                        Para(w.Content, LocalizedSocialMemory(memory.Text), 17);
                    }
                    if (pages > 1)
                    {
                        var nav = Ui.Row(w.Content, 38);
                        Ui.Size(Ui.Button(nav, GameText.Translate("上一页"), () => { memoryPage--; w.Rebuild(); }, 16, Ui.ButtonBg, memoryPage > 0), 100);
                        Ui.Size(Ui.Label(nav, GameText.Format("第 {0}/{1} 页 · 共 {2} 条", memoryPage + 1, pages, memories.Length), 16, TextAnchor.MiddleCenter), -1, 38, 1);
                        Ui.Size(Ui.Button(nav, GameText.Translate("下一页"), () => { memoryPage++; w.Rebuild(); }, 16, Ui.ButtonBg, memoryPage + 1 < pages), 100);
                    }
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate(fromConversation ? "返回对话" : "关闭资料"), w.Close, 19, Ui.ButtonSecondary), -1, 44);
            }, !fromConversation, true, onClosed);
        }

        private void ApproachProfilePerson(string personId)
        {
            if (!S.CitySamePlace(personId))
            {
                if (S.CityPersonState(personId) == null)
                {
                    Toast(GameText.Translate("暂时没有位置可导航"));
                    return;
                }
                NavigateToDistrictPerson(personId);
                return;
            }
            if (!CanTalkToScenePerson(personId))
            {
                CloseAllWindows();
                Toast(GameText.Translate("走到本人身边按 F 交谈。"));
                return;
            }
            if (_ctrl.InBarRoom && !_ctrl.BarPlayerSeated)
            {
                CloseAllWindows();
                RequireBarSeat();
                return;
            }
            OpenPersonDialogue(personId);
        }

        private string LocalizedPersonAddress(Place residence, string address)
        {
            if (residence == null || string.IsNullOrEmpty(address)) return GameText.Translate(address);
            if (address == residence.Name) return LocalizedCityPlaceName(residence);
            if (!address.StartsWith(residence.Name + " ", StringComparison.Ordinal)) return GameText.Translate(address);
            var unit = Regex.Match(address.Substring(residence.Name.Length + 1), @"^(\d+)栋(\d+)室$");
            return unit.Success ? GameText.Format("{0} {1}栋{2}室", LocalizedCityPlaceName(residence),
                unit.Groups[1].Value, unit.Groups[2].Value) : GameText.Translate(address);
        }

        private string LocalizedSocialMemory(string saved)
        {
            if (MenuLocalization.Current == GameLanguage.Chinese || string.IsNullOrEmpty(saved)) return saved;
            string copy = GameText.Translate(saved);
            if (copy != saved) return copy;
            var heading = "";
            foreach (string prefix in new[] { "通过电话，", "聊了新话题：", "再次聊起：" })
            {
                if (!copy.StartsWith(prefix, StringComparison.Ordinal)) continue;
                heading += GameText.Translate(prefix);
                copy = copy.Substring(prefix.Length);
            }
            var lines = copy.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                var match = Regex.Match(line, @"^我现在的工作在(.+)。$");
                if (match.Success)
                {
                    string workplace = match.Groups[1].Value;
                    var place = S.City.Places.FirstOrDefault(p => p.Name == workplace);
                    lines[i] = GameText.Format("我现在的工作在{0}。", place == null
                        ? GameText.Translate(workplace) : LocalizedPlaceTitle(place.Id));
                    continue;
                }
                match = Regex.Match(line, @"^(.+)啊，我认识。我们是(.+)。$");
                if (match.Success)
                {
                    string relations = string.Join(GameText.Translate("；"), match.Groups[2].Value.Split('；').Select(GameText.Translate));
                    lines[i] = GameText.Format("{0}啊，我认识。我们是{1}。", GameText.Translate(match.Groups[1].Value), relations);
                    continue;
                }
                match = Regex.Match(line, @"^对方在「(.+)」工作，做的是(.+)。$");
                if (match.Success)
                {
                    string workplace = match.Groups[1].Value;
                    var place = S.City.Places.FirstOrDefault(p => p.Name == workplace);
                    lines[i] = GameText.Format("对方在「{0}」工作，做的是{1}。", place == null
                        ? GameText.Translate(workplace) : LocalizedPlaceTitle(place.Id), GameText.Translate(match.Groups[2].Value));
                    continue;
                }
                match = Regex.Match(line, @"^向(.+)打听了(.+)。$");
                if (match.Success)
                {
                    lines[i] = GameText.Format("向{0}打听了{1}。", GameText.Translate(match.Groups[1].Value), GameText.Translate(match.Groups[2].Value));
                    continue;
                }
                match = Regex.Match(line, @"^我平时喜欢(.+)。有空的时候，也想给自己放个假。$");
                if (match.Success)
                {
                    lines[i] = GameText.Format("我平时喜欢{0}。有空的时候，也想给自己放个假。", GameText.Translate(match.Groups[1].Value));
                    continue;
                }
                match = Regex.Match(line, @"^对方平时喜欢(.+)，有机会你们可以自己聊聊。$");
                if (match.Success)
                {
                    lines[i] = GameText.Format("对方平时喜欢{0}，有机会你们可以自己聊聊。", GameText.Translate(match.Groups[1].Value));
                    continue;
                }
                match = Regex.Match(line, @"^试吃(.+)时，你说「(.+)」。(.*)$");
                if (match.Success)
                {
                    lines[i] = GameText.Format("试吃{0}时，你说「{1}」。{2}", GameText.Translate(match.Groups[1].Value),
                        GameText.Translate(match.Groups[2].Value), GameText.Dialogue(match.Groups[3].Value));
                    continue;
                }
                match = Regex.Match(line, @"^对方平时是(.+)。$");
                lines[i] = match.Success ? GameText.Format("对方平时是{0}。", GameText.Translate(match.Groups[1].Value))
                    : GameText.Translate(line);
            }
            return heading + string.Join("\n", lines);
        }

        public void OpenCityVenue(Place place, string activityId = null)
        {
            if (place == null) return;
            if (S.CurrentPlace == place && ShowActivityArrivalNotice(place, activityId)) return;
            if (TryOpenLeisureVenue(place, activityId)) return;
            if (S.AutomaticMealAt(place, activityId)) return;
            if (TryOpenSignHelp(place, activityId)) return;
            if (place.Id == GameSession.FishingVenueId) { OpenFishingVenue(place, activityId); return; }
            if (S.CurrentPlace == place && place.Business == GameSession.HospitalBusiness)
            {
                if (S.RaceAidAt(place) != null)
                {
                    CloseAllWindows();
                    S.Time.SetPaused(false);
                }
                else OnEnteredPlace(place);
                return;
            }
            var running = S.RunningCityActivity;
            bool here = S.CurrentPlace?.Id == place.Id;
            if (TryOpenCookTasting(place, activityId)) return;
            if (here && running?.VenueId == place.Id && TryOpenAmusementRide(running)) return;
            if (here && running?.VenueId == place.Id && TryOpenVenueActivityCg(running)) return;
            if (here && running?.VenueId == place.Id && GameSession.IsKaraokeActivity(running))
            {
                OpenKaraokeRoom();
                return;
            }
            if (here && S.ParkRowingActive)
            {
                OpenParkRowing();
                return;
            }
            if (here && running?.VenueId == place.Id && GameSession.IsOutdoorMarketVisit(running))
            {
                OpenOutdoorMarketVisit(running);
                return;
            }
            if (here && running?.VenueId == place.Id && S.CurrentOnsite != null)
            {
                OpenOnsitePlay();
                return;
            }
            if (here && place.Business == "venue_bar" && S.OnsiteActivityAt(place, activityId) == null
                && S.OnsiteActivityAt(place) == null)
            {
                if (BarRoomAvailable(place)) OpenBarRoom(place);
                else OpenBarCounter(place, activityId);
                return;
            }
            if (CityLifeCatalog.IsFiveAsideVenue(place.Id))
            {
                OpenFiveAsideRegistration(place);
                return;
            }
            if (place.Business is "venue_court" or "venue_golf")
            {
                var appointment = !here ? null : running?.VenueId == place.Id ? running : S.PendingVenueActivity(place, activityId);
                if (appointment == null || GameSession.IsOnsiteSport(appointment))
                {
                    OpenSportVenue(place, activityId);
                    return;
                }
            }
            if (place.Id == GameSession.OldMarketVenueId)
            {
                OpenOldMarket(place, activityId);
                return;
            }
            if (place.Id == "life_expo") { OpenExpoReceptionForActivity(activityId); return; }
            if (place.Id == GameSession.CommunityMcnId) { OpenCommunityMcn(); return; }
            if (S.CurrentPlace != place)
            {
                OpenWindow(GameText.Format("{0} · 服务价目表", LocalizedPlaceTitle(place.Id)), 950, 740, w => BuildCityVenue(w, place));
                return;
            }
            OpenCityVenueMenu(place, activityId);
        }

        private void OpenCityVenueMenu(Place place, string activityId = null)
        {
            // Browsing a venue menu uses the same pause hold as other shop menus.
            // Closing releases only this hold and keeps the player at the venue.
            S.PrepareVenueCompanions(place, activityId);
            if (_cityVenueMenu is { Closed: false }) _cityVenueMenu.Close();
            _cityVenueMenuPlace = place;
            _cityVenueMenu = OpenPlaceWindow(place, (w, p) => BuildCityVenue(w, p, activityId), 1140, 900,
                holds: true, leaveOnClose: false, sponsor: S.HasVenueSponsorship(place) ? new VenueSponsorView() : null);
        }

        private static readonly string[] InvitationCategories = { "全部", "餐饮", "休闲", "运动户外", "逛市场与展会" };
        private static readonly (string Label, Func<CityVenueService, int> Value)[] InvitationAttributes =
        {
            ("熟悉度上限", service => service.Relation > 0 ? GameSession.CityActivityRelationLimit(service) : 0), ("心情", service => service.Mood),
            ("精力", service => service.Energy), ("健康", service => service.Health),
            ("饱腹", service => service.Hunger), ("营养", service => service.Nutrition),
            ("见识", service => service.Intelligence), ("魅力", service => service.Charm),
        };

        private static int InvitationCategory(CityActivityDefinition activity)
        {
            if (activity == null) return 3;
            switch (activity.Id.Split('_')[0])
            {
                case "dinner": case "bar": case "hotpot": case "snack": return 1;
                case "ktv": return 2;
                case "football": case "golf": case "hike": case "fishing": case "boat": case "park": return 3;
                case "leisure": return CityLifeCatalog.LeisureAt(activity.VenueId) == LeisureGame.Billiards ? 3 : 2;
                case "market": case "old": case "oldmarket": case "expo": return 4;
                default: return 2;
            }
        }

        private static string InvitationInterest(CityActivityDefinition activity, CityPersonDefinition person, string personId)
        {
            if (activity == null) return "赛车";
            if (GameSession.LikesPersonalActivity(personId, activity.Id)) return GameSession.PersonalInterest(personId);
            if (personId == Npcs.Zhou && activity.Id == "oldmarket_visit") return "在青湾旧物市场淘旧电子";
            string interest = person?.Interest ?? "";
            if (activity.Id == interest)
                return activity.Id == "dinner" ? "吃家常饭" : activity.Name;
            string[] keywords;
            switch (activity.Id)
            {
                case "dinner": keywords = new[] { "美食", "家常菜", "聚餐" }; break;
                case "bar": keywords = new[] { "饮品", "调酒" }; break;
                case "ktv": keywords = new[] { "唱歌", "歌唱", "合唱", "旋律" }; break;
                case "football": keywords = new[] { "足球", "踢球", "一对一", "点球", "社区运动" }; break;
                case "golf": keywords = new[] { "高尔夫" }; break;
                case "hike": case "park_walk": keywords = new[] { "徒步", "散步", "户外", "生态" }; break;
                case "boat": keywords = new[] { "划船", "沿河", "湖边", "户外" }; break;
                case "fishing": keywords = new[] { "钓鱼", "垂钓" }; break;
                case "oldmarket_visit": keywords = new[] { "旧收音机", "老唱片", "淘旧物", "淘旧电子" }; break;
                case "expo_comic": keywords = new[] { "原创模型", "潮玩" }; break;
                case "expo_electronics": keywords = new[] { "布展", "展览" }; break;
                default: return null;
            }
            return keywords.FirstOrDefault(keyword => interest.Contains(keyword));
        }

        private static string LeisurePrice(string id) => id switch
        {
            "leisure_claw" => GameText.Format("投币 {0}/次", Money.FromYuan(GameSession.ClawPriceYuan)),
            "leisure_poker" => GameText.Format("换筹码 {0}", Money.FromYuan(GameSession.PokerBuyInYuan)),
            "leisure_pachinko" => GameText.Translate("弹珠另购"),
            _ => null
        };

        private void InvitationPostcard(Transform parent, CityActivityDefinition activity, string title, bool compact)
        {
            string scene = (activity.LogicalId ?? activity.Id) switch
            {
                "dinner" or "hotpot" => "friend_meal",
                "bar" => "event_lighthouse_bar",
                "ktv" => "event_karaoke",
                "fishing" => "event_fishing_pond_play",
                GameSession.ParkRowingActivityId => "community_park_rowing",
                "park_walk" or "hike" => "event_park_trail",
                "oldmarket_visit" => "event_oldmarket",
                "market" => "event_electronics_market",
                _ => null
            };
            if (scene != null && Resources.Load<Texture2D>("EventCg/" + scene) is Texture2D room)
            {
                var place = Ui.Size(Ui.Rect(parent, "InvitationView"), -1, compact ? 92 : 148);
                place.gameObject.AddComponent<RectMask2D>();
                EventCgImage(place, "Room", room, true);
            }
            var row = Ui.Row(parent, 52, 9);
            AddVenueServiceIcon(row, activity, 0, 49);
            var label = Ui.Size(Ui.Label(row, $"<b>{title}</b>", 22, TextAnchor.MiddleLeft, Ui.Accent), 0, 52, 1);
            FitText(label,16,22);
            Ui.Size(Ui.Artwork(row, UiIcon.Clock), 26, 26);
            Ui.Size(Ui.Label(row, GameText.Format("{0} 分钟",activity.Minutes), 17, TextAnchor.MiddleLeft, Ui.Dim), 90, 52);
        }

        private string InvitationActivityInfo(CityActivityDefinition activity, Place venue)
        {
            if (activity == null) return GameText.Translate("正式比赛 · 场次和费用按赛场显示");
            string price = S.VenuePriceRange(activity);
            if (Enumerable.Range(0, activity.ServiceCount).All(i => S.VenuePlayerPrice(activity, i) == Money.Zero))
                price = LeisurePrice(activity.Id) ?? GameText.Translate("免费");
            else if (activity.FixedGroupPrice)
                price = GameText.Format("{0}／整场", price);
            return GameText.Format("{0} · {1} 分钟 · {2}", LocalizedPlaceTitle(venue.Id), activity.Minutes, price);
        }

        private string CompanionPreview(string person, string game)
        {
            if (game is "hike" or "park_walk")
            {
                var moment = S.NextWalk(person);
                if (moment.Prompt != null) return $"{S.CityPerson(person).Name}：“{moment.Prompt}”";
                return moment.Game switch
                {
                    GameSession.WalkGame.Pass => "看准落点，来回传几脚。",
                    GameSession.WalkGame.Plane => "你来控制高度，试试能穿几个环。",
                    GameSession.WalkGame.Bird => "去湖边拍一张飞鸟的照片。",
                    GameSession.WalkGame.Skim => "找块扁石头，试试能不能打进水圈。",
                    _ => "去花丛找蝴蝶，趁它张开翅膀拍张照。"
                };
            }
            if (game == "oldmarket_visit" && S.VenueSpecialty(person,game) is { Play: not GameSession.ParkPlay.None } stall)
                return $"{S.CityPerson(person).Name}：“{stall.Prompt}”";
            if (game == "oldmarket_visit" && S.CanBringTools(person))
                return S.PastRepairs(person) % 2 == 1 ? "一个人慢慢转扇叶，一个人顺着刷灰，试试这台机子。" : "一起清灰试机，看看摊上的余货值不值得带回店。";
            if (game == "leisure_claw") return "一起挑奖品，搭档在侧面帮你看落爪时机。";
            if (game == CityLifeCatalog.FootballPenaltyId && S.VenueSpecialty(person,game).Play != GameSession.ParkPlay.None)
                return $"{S.CityPerson(person).Name}：“{S.VenueSpecialty(person,game).Prompt}”";
            if (game == "golf_pass_2h" && person == "life_golfer") return "和陶川去练习场，打一杆看看落点。";
            if (game is "dinner" or "snack" or "hotpot")
            {
                var plan = S.NextTable(person, game);
                if (plan.Rule != GameSession.OutingRule.Classic || S.RecentOutingTopic(person, game) != null) return $"{S.CityPerson(person).Name}：“{plan.Ask}”";
                return plan.Game switch
                {
                    GameSession.TablePlay.Pour => $"{S.CityPerson(person).Name}：“{plan.Ask}”",
                    GameSession.TablePlay.Toast => $"{S.CityPerson(person).Name}：“{plan.Ask}”",
                    GameSession.TablePlay.Hotpot => "等豆腐浮起来，帮忙捞一块。",
                    GameSession.TablePlay.Snapshot => "开吃前一起给这顿饭拍张照。",
                    _ => "一起吃饭，把菜递到对方手边。"
                };
            }
            if (game == "bar") return S.CoasterPreview(person);
            if (game == "ktv") return KaraokeChorus.Preview(person, S.DuetVisits(person));
            if (game == CityLifeCatalog.FootballPenaltyId && person == "life_coach")
                return "郑禾会记住你上次从哪边突破。试试突然换边。";
            if (game != "fishing") return null;
            return S.DockRole(person) switch
            {
                "reel" => "线绷得太紧时，" + S.CityPerson(person).Name + "能帮你松一次线轮。",
                "net" => "鱼快跑掉时，" + S.CityPerson(person).Name + "会帮你兜一次。",
                "watch" => "跟着水面的动静，" + S.CityPerson(person).Name + "能提前看出鱼往哪儿游。",
                _ => "各钓各的，比比谁能钓到今天最重的一条。"
            };
        }

        public void OpenCityActivityChooser(string personId = null) => OpenCityActivityChooser(personId, null);

        private void OpenCityActivityChooser(string personId, string[] group, Window dialogue = null)
        {
            if (InvitePanelBlocker(personId) is string reason) { Toast(reason); return; }
            var people = group ?? new[] { personId };
            bool immediateOnly = group != null || S.CityInviteBlocker(personId) != null;
            var current = S.QuickOutings(people).Where(q => q.Blocker == null).ToDictionary(q => q.Game.Id);
            if (immediateOnly && group == null && (S.ChapterRoute(personId)?.Game ?? S.InvitedGame(personId)) is string agreed
                && CityLifeCatalog.Activity(agreed) != null && S.CityActivityContactBlocker(agreed, personId) == null
                && (!current.ContainsKey(agreed) || S.OutingGuest(personId, agreed) != null))
            {
                dialogue?.Close();
                OpenCityActivityOffer(agreed, personId);
                return;
            }
            if (immediateOnly && current.Count == 0)
            {
                Toast(group != null ? "大家现在凑不到一起，改天再约吧。" : S.CityInviteBlocker(personId));
                return;
            }
            dialogue?.Close();
            var person = S.CityPerson(personId);
            string name = string.Join("、", people.Select(id => GameText.Translate(S.CityPerson(id)?.Name ?? "朋友")));
            string invited = group == null ? S.InvitedGame(personId) : null;
            var story = group == null ? S.ChapterRoute(personId) : null;
            string suggested = invited ?? S.FriendOutingPreference(personId);
            string lately = group == null && suggested != null ? S.RecentOutingTopic(personId, suggested) : null;
            if (group == null) S.ReadFriendMessage(personId);
            var raceInvite = group == null ? S.FriendRace(personId) : null;
            bool choosingRace = raceInvite != null;
            string raceTrack = raceInvite?.TrackId ?? RaceTracks.Get(S.CurrentPlace?.Id)?.Id;
            bool personal = group == null && !immediateOnly;
            int category = personal ? -1 : 0, attribute = 0, sort = 0, page = 0;
            const int pageSize = 5;
            string selectedId = null;
            OpenWindow(immediateOnly ? "现在能去的地方" : "邀请活动", 1100, immediateOnly ? 558 : 690, w =>
            {
                PersonSummary(w.Content, personId, name, group != null ? "一起出发，到场各付各的。"
                    : S.FriendInvitation(personId) ?? story?.Plan ?? S.ProjectInvitation(personId) ??
                        GameText.Format("{0} · 熟悉度 {1}", GameText.Translate(S.CityPersonRole(personId)), S.Relation(personId)), 62);
                if (choosingRace)
                {
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("‹ 返回活动列表"), () =>
                    { choosingRace = false; w.ResetScrollOnRebuild = true; w.Rebuild(); }, 17, Ui.ButtonSecondary), -1, 38);
                    BuildRaceInvitationChoices(w, personId, raceTrack, track => raceTrack = track);
                    return;
                }
                void ResetList() { page = 0; selectedId = null; w.ResetScrollOnRebuild = true; w.RequestRebuild(); }
                if (!immediateOnly)
                {
                    var tabs = Ui.Row(w.Content, 40);
                    if (personal)
                        Ui.Size(Ui.Button(tabs, "推荐", () => { category = -1; attribute = sort = 0; ResetList(); },
                            18, Ui.SelectedButton(category == -1)), 120);
                    for (int i = 0; i < InvitationCategories.Length; i++)
                    {
                        int index = i;
                        Ui.Size(Ui.Button(tabs, GameText.Translate(InvitationCategories[i]), () => { category = index; ResetList(); },
                            18, Ui.SelectedButton(category == i)), i == 4 ? 230 : i == 3 ? 158 : 128);
                    }
                    if (category >= 0)
                    {
                        var filters = Ui.Row(w.Content, 40);
                        Ui.Size(Ui.Label(filters, GameText.Translate("提升属性"), 17), 126);
                        Ui.Size(Ui.Choice(filters, new[] { "不限" }.Concat(InvitationAttributes.Select(a => a.Label)).Select(GameText.Translate),
                            attribute, value => { attribute = value; ResetList(); }), 145, 40);
                        Ui.Size(Ui.Rect(filters, "FilterSpacer"), -1, -1, 1);
                        Ui.Size(Ui.Label(filters, GameText.Translate("排序"), 17), 92);
                        Ui.Size(Ui.Choice(filters, new[] { GameText.Format("按{0}喜好", name), GameText.Translate("费用从低到高"), GameText.Translate("时长从短到长") },
                            sort, value => { sort = value; ResetList(); }), 230, 40);
                    }

                }
                var activities = CityLifeCatalog.Activities.Where(activity => !activity.EventOnly && activity.Id is not ("snack" or "old_market")
                    && (!immediateOnly || current.ContainsKey(activity.Id))
                    && (activity.IsSportPass || (activity.LogicalId ?? activity.Id) is not ("court" or "golf"))
                    && S.City.HasPlace(activity.VenueId)
                    && S.DistrictAccessBlocker(S.City.GetPlace(activity.VenueId)) == null).ToList();
                if (!immediateOnly && GameSession.LikesRacing(personId)) activities.Add(null);

                var results = activities
                    .Where(activity => category <= 0 || InvitationCategory(activity) == category)
                    .Select(activity =>
                    {
                        var services = activity == null ? Array.Empty<CityVenueService>()
                            : Enumerable.Range(0, activity.ServiceCount).Select(activity.Service).ToArray();
                        var venue = activity == null ? null : S.PurchaseDestination(S.City.GetPlace(activity.VenueId));
                        return (Activity: activity, Id: activity?.Id ?? "racing", Title: GameText.Translate(activity?.Name ?? "一起参赛"),
                            Interest: InvitationInterest(activity, person, personId), Services: services,
                            Info: InvitationActivityInfo(activity, venue));
                    })
                    .Where(item => attribute == 0 || item.Services.Any(service => InvitationAttributes[attribute - 1].Value(service) > 0));
                // 只推荐一条步道，能马上出发的优先。保留原有邀约、个人剧情和偏好。
                var walk = group == null && (category < 0 || immediateOnly)
                    ? activities.Where(GameSession.IsParkWalk)
                        .OrderByDescending(a => current.ContainsKey(a.Id)).ThenBy(a => a.Minutes).FirstOrDefault()
                    : null;
                var ordered = sort == 1 ? results.OrderBy(item => item.Activity == null ? long.MaxValue
                        : Enumerable.Range(0, item.Activity.ServiceCount).Min(i => S.VenuePlayerPrice(item.Activity, i).Cents))
                    : sort == 2 ? results.OrderBy(item => item.Activity?.Minutes ?? int.MaxValue)
                    : results.OrderByDescending(item => personId == Npcs.Zhou && item.Id == "oldmarket_visit" ? 5 :
                        item.Id == suggested ? 4 : item.Id == story?.Game ? 3 :
                        GameSession.LikesPersonalActivity(personId, item.Id) ? 2 :
                        walk != null && item.Id == walk.Id ? 1.5 : item.Interest != null ? 1 : 0);
                var filtered = category < 0 ? ordered.Take(pageSize).ToArray() : ordered.ToArray();
                int pages = Math.Max(1, (filtered.Length + pageSize - 1) / pageSize);
                const float split = .51f, halfGap = 6f, pagerHeight = 38f;
                const float detailInset = 14f, detailActionHeight = 44f;
                var columns = Ui.Size(Ui.Rect(w.Content, "InviteActivityColumns"), -1, 382);
                var left = Ui.Rect(columns, "InviteActivityPicker").Anchor(0, 0, split, 1, 0, 0, halfGap, 0);
                var list = Ui.Rect(left, "InviteActivityList").Anchor(0, 0, 1, 1, 0, pagerHeight + 6, 0, 0);
                Ui.VList(list, 5, 0);
                var pager = Ui.Row(left, pagerHeight).Anchor(0, 0, 1, 0, 0, 0, 0, -pagerHeight);
                pager.gameObject.SetActive(pages > 1);
                var previous = Ui.Size(Ui.Button(pager, GameText.Translate("上一页"), null, 16), 95, pagerHeight);
                previous.name = "InviteActivityPreviousPage";
                var pageNumber = Ui.Size(Ui.Label(pager, "", 16, TextAnchor.MiddleCenter), 0, pagerHeight, 1);
                var next = Ui.Size(Ui.Button(pager, GameText.Translate("下一页"), null, 16), 95, pagerHeight);
                next.name = "InviteActivityNextPage";

                var detail = Ui.Panel(columns, "InviteActivityDetails", Ui.PanelBg2).rectTransform
                    .Anchor(split, 0, 1, 1, halfGap);
                var body = Ui.Scroll(detail);
                var scroll = body.parent.parent.GetComponent<ScrollRect>();
                ((RectTransform)scroll.transform).Anchor(0, 0, 1, 1, detailInset, detailInset + detailActionHeight + 8, detailInset, detailInset);
                var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
                bodyLayout.spacing = 8;
                bodyLayout.padding = new RectOffset();
                var action = Ui.Button(detail, "", () =>
                {
                    if (selectedId == null) return;
                    if (selectedId != "racing")
                    {
                        if (CurrentTrip() is { } trip) LeaveForOuting(trip, people, w);
                        else { w.Close(); OpenCityActivityOffer(selectedId, personId); }
                        return;
                    }
                    choosingRace = true;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 19, Ui.ButtonHot);
                action.name = "InviteActivityChooseTime";
                GameSession.QuickOuting CurrentTrip()
                {
                    if (selectedId == null || selectedId == "racing" || !current.TryGetValue(selectedId, out var plan)) return null;
                    if (group != null) return plan;
                    if (S.IsCommunityLeadInvitation(selectedId, personId)) return null;
                    return S.OutingGuest(personId, selectedId) == null ? plan : S.QuickOutingNow(personId, selectedId);
                }
                var later = Ui.Button(detail,"约时间", () =>
                {
                    w.Close();
                    OpenCityActivityOffer(selectedId, personId, preferLater: true);
                },16,Ui.ButtonSecondary);
                ((RectTransform)later.transform).Anchor(1,0,1,0,-106,detailInset,detailInset,-detailInset-detailActionHeight);
                ((RectTransform)action.transform).Anchor(0, 0, 1, 0, detailInset, detailInset, detailInset, -detailInset - detailActionHeight);
                var actionCaption = action.GetComponentInChildren<Text>();
                previous.onClick.AddListener(() => TurnPage(-1));
                next.onClick.AddListener(() => TurnPage(1));
                ShowPage();

                void TurnPage(int direction)
                {
                    int target = Mathf.Clamp(page + direction, 0, pages - 1);
                    if (target == page) return;
                    page = target;
                    selectedId = null;
                    ShowPage();
                }

                void ShowPage()
                {
                    page = Mathf.Clamp(page, 0, pages - 1);
                    previous.interactable = page > 0;
                    next.interactable = page + 1 < pages;
                    pageNumber.text = $"{page + 1} / {pages}";
                    Ui.Clear(list);
                    Ui.Clear(body);
                    scroll.StopMovement();
                    body.anchoredPosition = Vector2.zero;

                    var items = filtered.Skip(page * pageSize).Take(pageSize).ToArray();
                    action.gameObject.SetActive(items.Length > 0);
                    later.gameObject.SetActive(false);
                    if (items.Length == 0)
                    {
                        selectedId = null;
                        Line(list, GameText.Translate("没有符合筛选条件的活动。"), 18, Ui.Dim);
                        return;
                    }

                    int selectedIndex = Array.FindIndex(items, item => item.Id == selectedId);
                    var selected = items[Math.Max(0, selectedIndex)];
                    selectedId = selected.Id;
                    foreach (var item in items)
                    {
                        string liked = item.Id == suggested ? (item.Id == invited ? "  <color=#80551F>· 对方提议</color>" : "  <color=#80551F>· 感兴趣</color>")
                            : item.Interest == null ? "" : "  <color=#80551F>· " + GameText.Translate("对方喜欢") + "</color>";
                        if (group == null && item.Id is "park_walk" or "hike")
                        {
                            string play = S.NextWalk(personId).Title;
                            liked = $"  <color=#80551F>· {play}</color>" + (item.Id == invited ? liked : "");
                        }
                        if (group == null && item.Id is "oldmarket_visit" or "dinner"
                            && S.VenueSpecialty(personId, item.Id) is { Play: not GameSession.ParkPlay.None } special)
                            liked = $"  <color=#80551F>· {special.Title}</color>";
                        if (item.Id == suggested && lately != null)
                            liked = $"  <color=#80551F>· {lately}</color>";
                        var button = Ui.Size(Ui.Button(list, $"<b>{item.Title}</b>{liked}\n{ActivityDescriptionText(item.Info)}", () =>
                        {
                            if (selectedId == item.Id) return;
                            selectedId = item.Id;
                            ShowPage();
                        }, 17, Ui.SelectedButton(selected.Id == item.Id)), -1, 59);
                        AddVenueButtonIcon(button, item.Activity, null, 42);
                        button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                        button.name = "CityActivityOffer_" + item.Id;
                    }

                    if (selected.Activity != null)
                        InvitationPostcard(body, selected.Activity, selected.Title, !immediateOnly && category >= 0);
                    else Para(body, selected.Title, 24, Ui.Accent).fontStyle = FontStyle.Bold;

                    if (group == null && S.FriendPlanAt(personId, selected.Id) is { } plan)
                        Para(body, plan.Game == story?.Game ? FriendChapter.For(personId).Title + " · " + plan.Answer
                            : "改约这里 · " + plan.Answer, 17, Ui.Accent);
                    string tip = group == null ? CompanionPreview(personId, selectedId) : null;
                    Para(body, tip ?? GameText.Translate(selected.Activity?.MidText ?? "邀请对方参加同一场比赛。"), 18, Ui.Dim);
                    if (tip == null && selected.Interest != null) Para(body, GameText.Format("{0}喜欢 · {1}", name, GameText.Translate(selected.Interest)), 16, Ui.Accent);
                    var benefits = InvitationAttributes.Select(entry =>
                    {
                        var values = selected.Services.Select(entry.Value).DefaultIfEmpty().ToArray();
                        int low = values.Min(), high = values.Max();
                        if (high <= 0) return null;
                        string change = low == high ? $"+{high}" : low > 0 ? $"+{low}～{high}" : GameText.Format("最高 +{0}", high);
                        return Ui.Emphasize(GameText.Translate(entry.Label) + " " + change, Ui.Good);
                    }).Where(value => value != null).ToArray();
                    if (!immediateOnly && category >= 0 && benefits.Length > 0) Para(body, string.Join("　", benefits), 17, Ui.Dim);
                    if (!immediateOnly && category >= 0 && selected.Services.Length > 1) Para(body, GameText.Translate("效果随到场选择的服务而变化。"), 15, Ui.Dim);
                    var trip = CurrentTrip();
                    bool canSchedule = trip != null && !immediateOnly;
                    later.gameObject.SetActive(canSchedule);
                    ((RectTransform)action.transform).offsetMax = new Vector2(canSchedule ? -114 : -detailInset, detailInset + detailActionHeight);
                    if (trip != null && S.OutingGuest(personId,selectedId) is string guestId && group == null)
                        Para(body, S.CityPerson(guestId).Name + "也会一起去。",17,Ui.Accent);
                    actionCaption.text = trip != null ? OutingDepartureLabel(trip)
                        : selected.Activity == null ? GameText.Translate("选赛场和场次 ›")
                        : category < 0 ? $"选时间 · {selected.Title}" : GameText.Translate("选时间 ›");
                }
            });
        }

        public void OpenCityActivityOffer(string definitionId, string personId = null, bool preferLater = false)
        {
            var def = CityLifeCatalog.Activity(definitionId); if (def == null) return;
            if (S.CityActivityContactBlocker(definitionId, personId) is string reason) { Toast(reason); return; }
            string guest = S.OutingGuest(personId, definitionId);
            long proposed = S.SuggestedMeetingTime(definitionId, personId); bool approveEmployee = false;
            var instant = S.IsCommunityLeadInvitation(definitionId, personId) ? null : S.QuickOutingNow(personId, definitionId);
            bool now = instant != null && !preferLater;
            OpenWindow(GameText.Format("安排：{0}", GameText.Translate(def.Name)), 950, 770, w =>
            {
                w.Content.GetComponent<VerticalLayoutGroup>().enabled = false;
                var body = Ui.Scroll(w.Content);
                ((RectTransform)body.parent.parent).Anchor(0, 0, 1, 1, 14, 70, 14, 12);
                body.GetComponent<VerticalLayoutGroup>().spacing = 8;
                if (!S.City.HasPlace(def.VenueId)) { Line(body, GameText.Translate("实际场所暂不可用。"), 18, Ui.Warn); return; }
                // Always choose a future quarter-hour; crossing midnight also advances the date.
                long earliestStart=(S.Clock.Now.TotalMinutes/15+1)*15;
                proposed=Math.Max((proposed+14)/15*15,earliestStart);
                var venue = S.City.GetPlace(def.VenueId);
                Line(body, LocalizedPlaceTitle(venue.Id) + " · " + GameText.Translate(S.City.StreetName(venue.StreetId)) + " · " + CityPlaceHours(venue), 20, Ui.Accent);
                bool free = Enumerable.Range(0, def.ServiceCount).All(i => S.VenuePlayerPrice(def, i) == Money.Zero);
                Line(body, free ? $"{def.Minutes} 分钟 · {LeisurePrice(def.Id) ?? "活动免费"}" : GameText.Format("{0} 分钟 · 参考价 {1}", def.Minutes, GameText.Translate(S.VenuePriceRange(def))), 18);
                int journey = S.CityTravelMinutes(venue);
                Line(body, now ? $"到场各付各的 · 预计 {BarClock(instant.Start)} 开始，{BarClock(instant.Start + def.Minutes)} 结束"
                    : journey >= int.MaxValue / 8 ? GameText.Translate("当前路线不可达")
                    : GameText.Format("路程约 {0}", Ui.Emphasize(GameText.Format("{0} 分钟", journey)))
                        + (free ? "" : " · 到场后付费"), 16, Ui.Dim);
                var date=Ui.Row(body,42,8);Ui.Size(Ui.Label(date,GameText.Translate("日期"),18),65);
                int today=(int)(earliestStart/1440);
                int days=Math.Max(36,(int)(proposed/1440)-today+1);
                var dates = Enumerable.Range(0, days).Select(offset => GameText.Translate(S.DescribeDay(today + offset)) + " · " + LocalizedDate(new GameDate(today + offset))).ToList();
                if (instant != null) dates.Insert(0, "现在出发");
                Ui.Size(Ui.Choice(date, dates, now ? 0 : (int)(proposed / 1440) - today + (instant == null ? 0 : 1), value =>
                {
                    now = instant != null && value == 0;
                    if (!now) proposed = (long)(today + value - (instant == null ? 0 : 1)) * 1440 + proposed % 1440;
                    w.RequestRebuild();
                }), -1, 42, 1);
                var actions = Ui.Row(w.Content, 48, 8).Anchor(0, 0, 1, 0, 14, 12, 14, -60);
                void ShowCompany()
                {
                    var company = Ui.Row(body, 58, 12);
                    foreach (string person in new[] { personId, guest })
                    {
                        PortraitThumb(company, person, 48, null);
                        Ui.Size(Ui.Label(company, GameText.Translate(S.CityPerson(person)?.Name ?? "朋友"), 18), 118, 54);
                    }
                    Ui.Size(Ui.Label(company, "一起赴约 · 各付各的", 16, color: Ui.Dim), 0, 54, 1);
                }
                if (now)
                {
                    if (guest != null) ShowCompany();
                    else PersonSummary(body, personId, GameText.Translate(S.CityPerson(personId)?.Name ?? "朋友"),
                        S.FriendInvitation(personId) is string offer && S.InvitedGame(personId) == def.Id ? offer :
                            S.ChapterRoute(personId)?.Game == def.Id ? S.ChapterRoute(personId).Plan : def.MidText);
                    Ui.Size(Ui.Button(actions, OutingDepartureLabel(instant), () =>
                        LeaveForOuting(instant, new[] { personId }, w), 19, Ui.ButtonHot), -1, 48, 1);
                    return;
                }
                ClockSelector(body,GameText.Translate("开始"),(int)(proposed%1440),value=>{proposed=proposed/1440*1440+value;w.RequestRebuild();},
                    proposed/1440==earliestStart/1440?(int)(earliestStart%1440):0);
                Ui.Size(Ui.Button(body,GameText.Translate("推荐可赴约时间"),()=>{proposed=S.SuggestedMeetingTime(definitionId,personId);w.Rebuild();},17),-1,40);
                if (guest == null)
                {
                    string arrival = "约定时间前后 1 小时内到场";
                    if (def.Id == "oldmarket_visit" && proposed % 1440 + 60 > S.LastMarketVisitStart)
                    {
                        int last = S.LastMarketVisitStart;
                        arrival = $"请提前到场，最晚 {last / 60:00}:{last % 60:00} 开始";
                    }
                    PersonSummary(body, personId, GameText.Translate(S.CityPerson(personId)?.Name ?? "朋友"), GameText.Translate(arrival));
                }
                else
                {
                    ShowCompany();
                }
                bool employee = S.Employees.Any(e => S.PersonIdOf(e.Person) == personId);
                if (employee) Ui.Size(Ui.Button(body, GameText.Translate(approveEmployee ? "✓ 已批准所选员工在活动出发/参加期间离岗" : "明确批准所选员工在活动出发/参加期间离岗"), () => { approveEmployee = !approveEmployee; w.Rebuild(); }, 18, Ui.SelectedButton(approveEmployee)), -1, 48);
                if (employee) Para(body, GameText.Translate("受邀员工出发后将暂时离岗。"), 16, Ui.Warn);
                string blocker = S.CityActivityInvitationBlocker(def.Id, personId, proposed, approveEmployee, GameText.Render);
                if (blocker != null) Ui.Notice(body, GameText.Translate(blocker));
                void ConfirmSchedule()
                {
                    long start = proposed; bool approval = approveEmployee;
                    void Book()
                    {
                        var activity = S.ScheduleCityActivityInvitation(def.Id, personId, start, approval);
                        if (activity == null) return;
                        SoundFx.Play(Sfx.MessageOut);
                        CloseAllWindows();
                    }
                    if (!approval && !S.IsCommunityLeadInvitation(def.Id, personId)) { Book(); return; }
                    string arrival = S.IsCommunityLeadInvitation(def.Id, personId) && def.Id == "dinner" ? "到场后先选套餐，再一起用餐。"
                        : S.IsCommunityLeadInvitation(def.Id, personId) && def.Id == "oldmarket_visit" ? "到场后和周维成一起淘旧物，淘到后送给他。"
                        : "到场后选择菜单或服务。";
                    ConfirmBusiness("确认邀约", GameText.Format("{0} · 与{1}见面\n{2}，预留 {3} 分钟。\n{4}",
                        LocalizedPlaceTitle(venue.Id), GameText.Translate(S.CityPerson(personId)?.Name ?? "朋友"), CityTime(start),
                        def.Minutes, GameText.Translate(arrival)), Book);
                }
                Ui.Size(Ui.Button(actions, GameText.Translate("确认邀约，加入日程"), () => ConfirmSchedule(), 19, Ui.ButtonHot, blocker == null), -1, 48, 1);
            }, scrollContent: false);
        }

        private readonly HashSet<string> _openCityActivitySettlements = new HashSet<string>();

        public void OpenCityActivitySettlement(string activityId)
        {
            if (OpeningMealRestricted || activityId == _deferredActivitySettlementId) return;
            var activity = S.CityActivities.FirstOrDefault(a => a.Id == activityId);
            if (string.IsNullOrEmpty(activity?.SettlementSummary) || _openCityActivitySettlements.Contains(activity.Id)) return;
            _openCityActivitySettlements.Add(activity.Id);
            if (activity.State == CityActivityPhase.NoShow)
            {
                OpenCityActivityNoShow(activity);
                return;
            }
            bool solo = activity.Participants.Length == 0;
            bool soloMeal = solo && GameSession.IsRestaurantMeal(activity);
            var definition = S.CityActivityService(activity);
            int choice = Math.Max(0, activity.ServiceChoice);
            string service = GameText.Render(GameSession.VenueServiceName(definition, choice), GameSession.VenueServiceNameCopy(definition));
            EventCgFrame illustration = null;
            if (activity.State == CityActivityPhase.Completed && activity.DefinitionId == GameSession.SignHelpActivityId)
                illustration = SignHelpScene();
            else if (activity.State == CityActivityPhase.Completed && activity.MealApplied
                && activity.HostId != null && activity.Participants.Any(p => p.PersonId == activity.HostId)
                && (activity.SourceId?.StartsWith("friend_meal:", StringComparison.Ordinal) == true
                    || activity.SourceId?.StartsWith("classmate_help:", StringComparison.Ordinal) == true))
            {
                var dishProp = definition?.Id == "dinner" ? (choice == 0 ? EventCgProp.Meal : EventCgProp.Stew) : EventCgProp.None;
                illustration = new EventCgFrame("friend_meal", dishProp, activity.HostId, service, seated: true);
            }
            OpenActivitySettlementWindow(solo ? "活动结算" : "相处结算", illustration != null ? 1180 : solo ? 780 : 960,
                (w, reveal) =>
            {
                var overview = Ui.Row(w.Content, illustration != null ? 84 : 98, 14);
                var heading = SettlementCard(overview, "ActivityOverview", 2);
                reveal?.Fade(heading, 0f);
                string venue = S.City.HasPlace(activity.VenueId) ? LocalizedPlaceTitle(activity.VenueId) : activity.VenueId;
                Line(heading, soloMeal ? service : GameText.Render(definition?.Name ?? "活动", GameSession.VenueActivityNameCopy(definition)), 24);
                Para(heading, soloMeal ? venue : venue + " · " + service, 16, Ui.Dim);

                if (!GameSession.IsParkWalk(definition) || activity.EntryCostCents > 0)
                {
                    var cost = SettlementCard(overview, "ActivityCost");
                    reveal?.Fade(cost, .04f);
                    Line(cost, GameText.Translate(activity.EntryCostRecorded ? "本次支出" : "参考费用"), 15, Ui.Dim);
                    var amount = activity.EntryCostRecorded ? Money.FromCents(activity.EntryCostCents)
                        : Money.FromYuan(definition?.PriceYuan ?? 0) * (activity.PlayerTreat ? activity.Participants.Length + 1 : 1);
                    var amountLabel = Line(cost, amount.ToString(), 24, Ui.Accent);
                    reveal?.CountMoney(amountLabel, amount, value => value.ToString(), .10f);
                }

                var duration = SettlementCard(overview, "ActivityDuration");
                reveal?.Fade(duration, .08f);
                Line(duration, GameText.Translate("体验时长"), 15, Ui.Dim);
                string minutes = activity.ActualStart >= 0 && activity.ActualEnd >= activity.ActualStart
                    ? GameText.Format("{0} 分钟", activity.ActualEnd - activity.ActualStart) : "—";
                Line(duration, minutes, 24);

                var (memoryColumn, details) = illustration != null
                    ? BuildActivitySettlementColumns(w, illustration, 320)
                    : (w.Content, w.Content);

                if (activity.PlayerStatsAfter == null || activity.PlayerStatsAfter.Length == 0)
                {
                    var summary = Para(details, GameText.Dialogue(activity.SettlementSummary), 17);
                    reveal?.Fade(summary.transform, .12f);
                }
                else
                {
                    var results = details;
                    if (illustration == null)
                    {
                        results = Ui.Row(details, -1, 12);
                        var layout = results.GetComponent<HorizontalLayoutGroup>();
                        layout.childAlignment = TextAnchor.UpperLeft;
                        layout.childForceExpandHeight = false;
                    }
                    if (!solo) BuildActivityRelationshipResults(results, activity, reveal, portraitWidth: illustration != null ? 76 : 104);
                    BuildActivityPersonalResults(results, activity, reveal);

                    var memory = SettlementCard(memoryColumn, "ActivityMemory");
                    reveal?.Fade(memory, .28f);
                    string[] interactions = (activity.Choices ?? Array.Empty<string>())
                        .Select(key => GameSession.CityActivityChoiceText(definition, key, activity.MarketStorySpeaker)).Where(choice => choice != null).ToArray();
                    if (interactions.Length > 0)
                    {
                        Line(memory, GameText.Translate(solo ? "体验内容" : "一起做过"), 18, Ui.Accent);
                        Para(memory, string.Join(GameText.Translate("、"), interactions.Select(GameText.Dialogue)), 17);
                    }
                    string eventNote = activity.EventSettlementNote?.Trim();
                    if (!string.IsNullOrEmpty(eventNote))
                    {
                        var fishingSummary = activity.FishingSummaryCopy;
                        string sourceSummary = fishingSummary?.ToString();
                        if (sourceSummary != null && eventNote.EndsWith(sourceSummary, StringComparison.Ordinal))
                        {
                            string earlier = eventNote.Substring(0, eventNote.Length - sourceSummary.Length).TrimEnd();
                            if (earlier.Length > 0) Para(memory, GameText.Dialogue(earlier), 17);
                            var totals = activity.FishingTotals;
                            Para(memory, GameText.Format("钓获 {0} 条   ·   带走 {1}   放生 {2}   赠送 {3}", totals[1], totals[2], totals[3], totals[4]), 16, Ui.Dim);
                        }
                        else if (GameSession.IsCookTasting(activity) && MenuLocalization.Current != GameLanguage.Chinese)
                            Para(memory, CookTastingSettlementText(activity), 17);
                        else if (CityLifeCatalog.LeisureService(activity) != LeisureGame.None)
                            Para(memory, LocalizedLeisureRecap(eventNote), 17);
                        else if (GameSession.IsOnsiteActivity(activity) || GameSession.IsVenueSport(activity))
                            Para(memory, LocalizedOnsiteRecap(eventNote), 17);
                        else if (GameSession.IsOutdoorBatchActivity(activity))
                            Para(memory, LocalizedOutdoorRecap(eventNote), 17);
                        else Para(memory, GameText.Dialogue(eventNote), 17);
                    }
                    if (activity.FishingSummaryCopy == null && !(soloMeal && activity.State == CityActivityPhase.Completed) && !string.IsNullOrWhiteSpace(activity.EndReason)
                        && !(eventNote ?? "").TrimEnd().EndsWith(activity.EndReason, StringComparison.Ordinal))
                        Para(memory, GameText.Translate(activity.EndReason), 16, Ui.Dim);
                }

                bool completed = activity.State == CityActivityPhase.Completed && !activity.HasPartialSettlement;
                string status = activity.HasPartialSettlement ? "已提前结算"
                    : completed && !solo ? "已记入人脉记录" : GameSession.CityPhaseText(activity.State);
                bool storyContinues = S.PendingCommunityActivityClue(activity.Id) >= 0;
                string doneLabel = storyContinues ? "询问线索" : solo ? "完成" : "继续游戏";
                BuildActivitySettlementFooter(w, status, completed, doneLabel, () =>
                {
                    w.Close();
                    if (storyContinues) OpenActivityFarewell(activity);
                }, !storyContinues && HasActivityFarewell(activity) ? () =>
                {
                    w.Close();
                    OpenActivityFarewell(activity);
                } : null);
            }, () => _openCityActivitySettlements.Remove(activityId));
        }

        private void OpenActivitySettlementWindow(string title, float width, Action<Window, UiReveal> build, Action onClosed)
        {
            bool animateOnOpen = true;
            OpenWindow(title, width, 650, w =>
            {
                var reveal = animateOnOpen ? NewUiReveal() : null;
                animateOnOpen = false;
                build(w, reveal);
                PlayUiReveal(reveal);
            }, onClosed: onClosed, fitContent: true);
        }

        private (RectTransform Illustration, RectTransform Results) BuildActivitySettlementColumns(Window w,
            EventCgFrame illustration, float height)
        {
            var spread = Ui.Row(w.Content, -1, 12);
            var layout = spread.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childForceExpandHeight = false;
            var memory = Ui.Size(Ui.Rect(spread, "ActivityIllustrationColumn"), 0, -1, 1.2f);
            Ui.VList(memory, 8, 0);
            if (illustration != null) w.DialogIllustration = BuildEventCg(memory, illustration, height);
            var details = Ui.Size(Ui.Rect(spread, "ActivityResultsColumn"), 0, -1, 1);
            Ui.VList(details, 8, 0);
            return (memory, details);
        }

        private static void BuildActivitySettlementFooter(Window w, string status, bool completed, string doneLabel, Action done,
            Action farewell = null)
        {
            var footer = Ui.Row(w.Content, 44, 10);
            Ui.Size(Ui.Label(footer, GameText.Translate(status), 16, TextAnchor.MiddleLeft, completed ? Ui.Good : Ui.FlatDown), 0, -1, 1);
            if (farewell != null)
                Ui.FitButtonWidth(Ui.Button(footer, GameText.Translate("和同行者道别"), farewell, 18, Ui.ButtonHot), 44);
            Ui.Size(Ui.Button(footer, GameText.Translate(doneLabel), done, 18, farewell == null ? Ui.ButtonHot : Ui.ButtonBg), 200, 44);
        }

        private void OpenCityActivityNoShow(CityActivity activity)
        {
            OpenWindow("未赴约", 700, 545, w =>
            {
                Line(w.Content, GameText.Translate(S.CityActivityService(activity)?.Name ?? "预约活动"), 23, Ui.Accent);
                string venue = S.City.HasPlace(activity.VenueId) ? LocalizedPlaceTitle(activity.VenueId) : activity.VenueId;
                Line(w.Content, $"{CityTime(activity.ScheduledStart)} · {venue}", 17, Ui.Dim);
                Para(w.Content, GameText.Dialogue(activity.SettlementSummary), 18);
                if (activity.Participants.Length > 0)
                    BuildActivityRelationshipResults(w.Content, activity, portraitWidth: 164);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("知道了"), w.Close, 19, Ui.ButtonHot), -1, 44);
            }, onClosed: () =>
            {
                _openCityActivitySettlements.Remove(activity.Id);
                activity.NoShowNoticeRead = true;
            }, fitContent: true);
        }

        private static RectTransform SettlementCard(Transform parent, string name, float flexWidth = 1)
        {
            var card = Ui.FlatPanel(parent, name).rectTransform;
            Ui.VList(card, 3, 10);
            var size = Ui.Size(card, 0, -1, flexWidth).GetComponent<LayoutElement>();
            size.minWidth = 0;
            return card;
        }

        private void BuildActivityRelationshipResults(Transform parent, CityActivity activity, UiReveal reveal = null,
            float portraitWidth = 104)
        {
            var card = SettlementCard(parent, "ActivityRelationships", 1.2f);
            reveal?.Fade(card, .12f);
            Line(card, GameText.Translate("关系变化"), 20, Ui.Accent);
            if (activity.HasPartialSettlement)
                Para(card, GameText.Format("活动进度 {0:P0} · 基础好感按进度结算", activity.PartialSettlementProgress), 15, Ui.Dim);
            foreach (var participant in activity.Participants)
            {
                var person = SettlementCard(card, "ActivityCompanion");
                person.GetComponent<Image>().color = Ui.FlatBand;
                var row = Ui.Row(person, -1, 14);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var portrait = Ui.FlatPanel(row, "CompanionPortrait");
                Ui.Size(portrait, portraitWidth, portraitWidth * 1.3f);
                FitPortrait(portrait.rectTransform, participant.PersonId, 2);
                var details = Ui.Rect(row, "CompanionDetails");
                Ui.Size(details, 0, -1, 1);
                var layout = Ui.VList(details, 6, 0);
                layout.childAlignment = TextAnchor.MiddleLeft;
                Line(details, $"<b>{GameText.Translate(S.CityPerson(participant.PersonId)?.Name ?? "同行者")}</b>", 23);
                SettlementChange(details, "交情", participant.ResultCaptured ? participant.RelationBefore : (double?)null, participant.RelationAfter, reveal, .18f);
                if (participant.ResultCaptured && participant.RelationAfter > participant.RelationBefore)
                    Ui.Bar(details, Mathf.Clamp01((float)participant.RelationAfter / 100f), Ui.Good, 148, 8);
                if (!participant.ResultCaptured || participant.TrustAfter != participant.TrustBefore)
                    SettlementChange(details, "履约信任", participant.ResultCaptured ? participant.TrustBefore : (double?)null, participant.TrustAfter, reveal, .18f);
                if (activity.State == CityActivityPhase.Completed && S.UpcomingFriend(person: participant.PersonId) is { } visitor
                    && visitor.SourceActivityId == activity.Id)
                {
                    var product = Ui.Row(details,44,6);
                    ItemPortrait(product,visitor.Product.Id,40);
                    var caption = Ui.Size(Ui.Label(product,visitor.Product.Name + " · 介绍来客\n预算 " + visitor.Budget + " · 已记入日程",16,color:Ui.Good),0,44,1);
                    FitText(caption,13,16);
                }
                else if (activity.State == CityActivityPhase.Completed && activity.DefinitionId == "dinner" && S.IsMet(participant.PersonId))
                    Para(details, GameText.Translate("可在手机通讯录联系"), 14, Ui.Dim);
            }
        }

        private static void BuildActivityPersonalResults(Transform parent, CityActivity activity, UiReveal reveal)
        {
            var card = SettlementCard(parent, "ActivityPersonalChanges");
            float delay = activity.Participants.Length == 0 ? .12f : .19f;
            reveal?.Fade(card, delay);
            Line(card, GameText.Translate("个人状态"), 20, Ui.Accent);
            Para(card, GameText.Translate("含活动期间的日常消耗"), 14, Ui.Dim);
            var names = GameSession.CityActivityStatNames;
            bool any = false;
            for (int i = 0; i < Math.Min(names.Count, activity.PlayerStatsAfter.Length); i++)
            {
                double after = activity.PlayerStatsAfter[i];
                double? before = i < (activity.PlayerStatsBefore?.Length ?? 0) ? activity.PlayerStatsBefore[i] : (double?)null;
                if (before.HasValue && Math.Round(after - before.Value, 1) == 0) continue;
                SettlementChange(card, names[i], before, after, reveal, delay + .06f);
                any = true;
            }
            if (!any) Para(card, GameText.Translate("本次没有数值变化"), 16, Ui.Dim);
        }

        private static void SettlementChange(Transform parent, string label, double? before, double after,
            UiReveal reveal, float delay)
        {
            var row = Ui.Row(parent, 30, 6);
            Ui.Size(Ui.Label(row, GameText.Translate(label), 16), 120);
            string values = before.HasValue ? $"{before.Value:0.#} → {after:0.#}" : $"{after:0.#}";
            var valueText = Ui.Size(Ui.Label(row, values, 16, TextAnchor.MiddleLeft, Ui.Dim), 0, -1, 1);
            if (!before.HasValue) return;
            BuildSettlementDelta(row, after - before.Value, reveal, delay,
                current => valueText.text = $"{before.Value:0.#} → {before.Value + current:0.#}");
        }

        private static void SettlementDelta(Transform parent, string label, double delta, UiReveal reveal, float delay)
        {
            var row = Ui.Row(parent, 30, 6);
            Ui.Size(Ui.Label(row, label, 16), 0, -1, 1);
            BuildSettlementDelta(row, delta, reveal, delay);
        }

        private static void BuildSettlementDelta(Transform row, double change, UiReveal reveal, float delay,
            Action<double> updateValue = null)
        {
            double delta = Math.Round(change, 1);
            var color = delta > 0 ? Ui.Good : delta < 0 ? Ui.FlatDown : Ui.Dim;
            var label = Ui.Size(Ui.Label(row, $"<b>{delta:+0.#;-0.#;0}</b>", 22, TextAnchor.MiddleRight, color), 68);
            if (reveal == null || delta == 0) return;
            reveal.Add(label.transform, delay, .34f, progress =>
            {
                double current = change * progress;
                updateValue?.Invoke(current);
                label.text = $"<b>{Math.Round(current, 1):+0.#;-0.#;0}</b>";
            });
        }

        private static bool HasActivityFarewell(CityActivity activity) =>
            !activity.FarewellRead && activity.Participants.Any(p => !string.IsNullOrWhiteSpace(p.FarewellLine));

        private void OpenActivityFarewell(CityActivity activity)
        {
            if (OpeningMealRestricted || S.IsGameOver) return;
            var session = S;
            int lead = session.PendingCommunityActivityClue(activity.Id);
            string leadId = lead < 0 ? null : GameSession.CommunityLeadPerson(lead);
            var lines = activity.Participants
                .Where(p => !activity.FarewellRead && p.PersonId != leadId && !string.IsNullOrWhiteSpace(p.FarewellLine))
                .Select(p => (p.PersonId, Line: p.FarewellLine)).ToList();
            if (lead >= 0)
            {
                string intro = lead switch
                {
                    0 => "这一圈走得挺舒服。差点忘了，出门前你还问过我旧居街那页图。",
                    1 => "这顿饭吃得真踏实。对了，你问过的商业街那一页，我想起来放哪儿了。",
                    _ => "刚才挑的那件我很喜欢。你来这一趟还为了那张图吧？我知道该去哪里找。"
                };
                lines.Add((leadId, GameText.Dialogue(intro) + "\n" + GameText.Dialogue(GameSession.CommunityLeadHint(lead))));
            }
            if (lines.Count == 0) return;
            if (leadId != null) lines.Reverse();
            string first = lines[0].PersonId;
            int speaking = 0;
            string text = lines[0].Line;
            List<TalkOpt> FarewellOptions(TalkCtx ctx)
            {
                var options = new List<TalkOpt>();
                if (speaking + 1 < lines.Count)
                {
                    var next = lines[speaking + 1];
                    options.Add(new TalkOpt { Label = "听" + session.CityPerson(next.PersonId)?.Name + "说说", Hot = true,
                        Act = () => { speaking++; ctx.SpeakerId = next.PersonId; ctx.Show(next.Line); } });
                }
                foreach (var participant in session.ActivityMarketTalkParticipants(activity))
                {
                    string personId = participant.PersonId;
                    string name = session.CityPerson(personId)?.Name ?? personId;
                    options.Add(new TalkOpt
                    {
                        Label = GameText.Translate("交流物价") + " · " + GameText.Translate(name),
                        Act = () =>
                        {
                            var answer = session.OpenMarketTalkFromActivity(activity, personId, value => Ui.Emphasize(value));
                            if (answer == null) { ctx.W.Rebuild(); return; }
                            ctx.SpeakerId = personId;
                            ctx.Show(answer);
                        }
                    });
                }

                if (!activity.FarewellRead)
                    foreach (var topic in session.CompetitionOutingTopics(activity))
                        options.Add(new TalkOpt
                        {
                            Label = topic.Kind == "rent" ? GameText.Translate("谈谈租金")
                                : GameText.Format("谈{0}的事", GameText.Translate(session.CityCompetitionTitle(topic))),
                            Act = () => OpenCompetitionOuting(activity, topic, ctx.W.RequestRebuild)
                        });

                if (lead >= 0)
                    options.Add(new TalkOpt { Label = "记下线索", Hot = true, Act = () =>
                    {
                        session.TakeCommunityActivityClue(activity.Id);
                        ctx.W.Close();
                    } });
                return options;
            }

            OpenDialogue(first, session.CityPerson(first)?.Name ?? first, session.CityPersonRole(first), "", FarewellOptions,
                firstReply: text, onClosed: () =>
                {
                    if (!activity.FarewellRead && session.CompetitionOutingTopics(activity).FirstOrDefault() is CityCompetition skipped)
                        session.FinishCompetitionOuting(activity, skipped, false);
                    if (lead < 0 || session.PendingCommunityActivityClue(activity.Id) < 0)
                        activity.FarewellRead = true;
                });
        }

        private void OpenCityActivityDetail(string activityId)
        {
            var running = S.RunningCityActivity;
            if (running?.Id == activityId && running.DefinitionId == GameSession.SignHelpActivityId
                && TryOpenSignHelp(S.CurrentPlace, activityId)) return;
            if (running?.Id == activityId && TryOpenAmusementRide(running)) return;
            if (running?.Id == activityId && TryOpenVenueActivityCg(running)) return;
            if (running?.Id == activityId && GameSession.IsOldMarketVisit(running))
            {
                OpenCityVenue(S.City.GetPlace(running.VenueId), activityId);
                return;
            }
            if (running?.Id == activityId && GameSession.IsCookTasting(running))
            {
                OpenCookTasting(activityId);
                return;
            }
            if (running?.Id == activityId && GameSession.IsOutdoorMarketVisit(running))
            {
                OpenOutdoorMarketVisit(running);
                return;
            }
            if (running?.Id == activityId && S.ParkRowingActive)
            {
                OpenParkRowing();
                return;
            }
            if (running?.Id == activityId && S.FishingActive)
            {
                OpenFishing();
                return;
            }
            if (running?.Id == activityId && S.CurrentOnsite != null)
            {
                OpenOnsitePlay();
                return;
            }
            var window = OpenWindow(GameText.Translate("活动详情"), 860, 710, w =>
            {
                var a = S.CityActivities.FirstOrDefault(x => x.Id == activityId); if (a == null) { Line(w.Content, GameText.Translate("记录暂不可用。"), 18); return; }
                var def = S.CityActivityService(a);
                if (GameSession.IsAutomaticMeal(a) && a.State == CityActivityPhase.Running)
                {
                    Line(w.Content, GameText.Render(def.Name, GameSession.VenueActivityNameCopy(def)), 22, Ui.Accent);
                    Line(w.Content, GameText.Translate("已入座，正在用餐。"), 18);
                    return;
                }
                Line(w.Content, GameText.Render(def?.Name ?? a.DefinitionId, GameSession.VenueActivityNameCopy(def)) + " · " + GameText.Translate(GameSession.CityPhaseText(a.State)), 22, Ui.Accent);
                Line(w.Content, GameText.Format("地点：{0}\n预约：{1}", S.City.HasPlace(a.VenueId) ? LocalizedPlaceTitle(a.VenueId) : a.VenueId, CityTime(a.ScheduledStart)), 18);
                if(a.HostId!="player"&&S.CityPerson(a.HostId)!=null)
                    Line(w.Content,GameText.Format("邀请人：{0}", GameText.Translate(S.CityPerson(a.HostId).Name)),18,Ui.Accent);
                foreach (var p in a.Participants) Line(w.Content, GameText.Translate(S.CityPerson(p.PersonId)?.Name ?? "同行者") + " · " + GameText.Translate(CityParticipantText(p.Phase)), 18);
                bool signHelp = a.DefinitionId == GameSession.SignHelpActivityId;
                bool parkWalk = GameSession.IsParkWalk(def);
                bool freeWalk = parkWalk && a.EntryCostCents == 0;
                string payment = GameText.Translate(a.HostPays ? "邀请人请客" : a.EntryPaid ? "费用已支付" : a.PlayerTreat ? "你请客 · 到场点单后支付" : "费用尚未支付");
                if (def?.EventOnly == true && !a.EntryPaid)
                    payment = a.HostPays ? GameText.Translate("邀请人承担，本人免费")
                        : GameText.Format("到场支付 {0}", S.CityActivityEntryPrice(def, Math.Max(0,a.ServiceChoice), a));
                if (GameSession.OnsiteNumber(a.DefinitionId) == 56 && !a.EntryPaid) payment = GameText.Translate("到球场后选择付款方式");
                if (!string.IsNullOrEmpty(a.EventGiftId)) payment += " · " + GameText.Translate(a.EventGiftDelivered ? "伴手礼已送达" : "请带上已购买的伴手礼");
                if (signHelp) payment = GameText.Format("义务帮忙 · {0} 分钟", a.Duration);
                if (freeWalk)
                {
                    if (a.State != CityActivityPhase.Running) Para(w.Content, GameText.Translate("免费散步"), 18);
                }
                else Para(w.Content, GameText.Format("阶段 {0}/3 · {1} · 完成奖励 {2}", a.Stage + 1, payment,
                    GameText.Translate(a.RewardApplied ? "已结算" : "尚未结算")), 18);
                if (a.State == CityActivityPhase.Running)
                {
                    long remaining = Math.Max(0, a.ActualStart + a.Duration - S.Clock.Now.TotalMinutes);
                    bool manual = GameSession.IsManualPlayActivity(a);
                    bool karaoke = GameSession.IsKaraokeActivity(a);
                    Line(w.Content, karaoke ? GameText.Format("包间还剩 {0} 分钟", remaining)
                        : manual ? GameText.Format("游戏时间暂停 · 完成后结算 {0}", Ui.Emphasize(GameText.Format("{0} 分钟", a.Duration)))
                        : GameText.Format("预计剩余 {0} 游戏分钟；世界时间按原倍速推进。", remaining), 19);
                    if (a.ServiceConfirmed)
                        Line(w.Content, GameText.Format(parkWalk ? "散步路线 · {0}" : "已选项目 · {0}",
                            GameText.Render(GameSession.VenueServiceName(def, a.ServiceChoice), GameSession.VenueServiceNameCopy(def))), 18, Ui.Good);
                    Para(w.Content, GameText.Dialogue(a.DefinitionId == "dinner" ? DinnerActivityProgress(a)
                        : a.Stage == 0 ? def?.StartText : S.CityActivityMidText(a)), 19, Ui.Dim);
                    BuildPartnerActivityChoices(w, a);
                    BuildOutdoorBatchStatus(w, a);
                    if (!parkWalk)
                        Ui.Size(Ui.Button(w.Content, GameText.Translate(karaoke ? "回包间" : signHelp ? "查看帮忙进度" : "打开场所菜单"), () => GoToScheduledCityActivity(activityId), 18, Ui.ButtonBg,
                            CityActivityMenuOrTravelBlocker(activityId) == null), -1, 44);
                    if (def != null && (!parkWalk || a.Participants.Length > 0))
                    for (int i = a.ServiceConfirmed ? def.ServiceCount : 0; i < def.Choices.Length; i++)
                    {
                        int index = i; bool done = a.Choices.Contains(index.ToString()) && !S.OutdoorRepeatChoice(a, index);
                        var outdoor = S.OutdoorActivityState(a.Id);
                        bool available = outdoor?.Pending == null;
                        if (IsActivityTopic(def, index)) available &= !done && ActivitySpeakers(a, def.Choices[index]).Length > 0;
                        if (outdoor?.Number == 69 && index >= 2 && index <= 4)
                            available &= outdoor.Visited >= 3 && index - 2 < outdoor.QuoteCents.Length;
                        Ui.Size(Ui.Button(w.Content, (done ? "✓ " : "") + S.EventActivityChoiceLabel(def, index, GameText.Render), () =>
                        {
                            if (SelectCityActivityOption(a, def, index, beforeOtherChoice: manual ? null : CloseAllWindows) && !w.Closed)
                                w.RequestRebuild();
                        }, 18, Ui.SelectedButton(done), available), -1, 44);
                    }
                    BuildLifeActivityInteraction(w, a);
                    BuildExhibitionActivity(w, a);
                    BuildOutdoorBatchProcurement(w, a);
                    if (manual && !karaoke) BuildManualActivityFinish(w, a);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate(manual ? "收起活动面板" : parkWalk ? "继续散步" : "收起面板 / 继续活动"), CloseAllWindows, 19, Ui.ButtonSecondary), -1, 46);
                }
                else if (a.Active)
                {
                    string why = CityActivityMenuOrTravelBlocker(activityId);
                    bool here = S.CurrentPlace?.Id == a.VenueId;
                    string early = !here && why == null ? S.CityActivityEarlyDepartureHint(a) : null;
                    string action = signHelp ? here ? "打开帮忙页面" : "前往手机店"
                        : !here ? "前往赴约"
                        : GameSession.IsCookTasting(a) ? "查看试吃预约"
                        : parkWalk && !a.ServiceConfirmed ? "选择散步路线"
                        : GameSession.IsOnsiteActivity(a) || a.ServiceConfirmed ? "打开现场预约" : "打开菜单 / 选择服务";
                    if (here && GameSession.IsAutomaticMeal(a))
                        Line(w.Content, GameText.Translate(S.AutomaticMealAt(S.CurrentPlace, a.Id)
                            ? "同行者到齐后直接开饭。" : "请在约定时间前后 1 小时到场。"), 18);
                    else
                        Ui.Size(Ui.Button(w.Content, GameText.Translate(action), () => GoToScheduledCityActivity(activityId), 19,
                            early == null ? Ui.ButtonHot : Ui.ButtonSecondary, why == null), -1, 46).Tip(GameText.Dialogue(early));
                    if (why != null) Para(w.Content, GameText.Dialogue(why), 16, Ui.Dim);
                }
                if (GameSession.CanEndCityActivity(a))
                {
                    bool runningNow = a.State == CityActivityPhase.Running;
                    string end = runningNow ? parkWalk ? "结束散步" : "提前离开" : "取消预约";
                    Ui.Size(Ui.Button(w.Content, GameText.Translate(end), () => ConfirmEndCityActivity(a, freeWalk), 18, freeWalk ? Ui.ButtonSecondary : Ui.ButtonDanger), -1, 44);
                }
                if(a.State==CityActivityPhase.Scheduled&&a.DefinitionId.StartsWith("expo_",StringComparison.Ordinal))
                    foreach(var participant in a.Participants)
                    {
                        var worker=S.Employees.FirstOrDefault(e=>S.PersonIdOf(e.Person)==participant.PersonId);if(worker?.Shop==null)continue;
                        string employeeId=worker.Person.Id;bool work=participant.WorkForEmployer;
                        Ui.Size(Ui.Button(w.Content,GameText.Format(work ? "{0}：展位工作（含路程计工时）" : "{0}：私人同行，改为展位工作", GameText.Translate(worker.Person.Name)),()=>{S.SetEmployeeExhibitionWork(activityId,employeeId,!work);w.Rebuild();},17),-1,42);
                    }
                if (!string.IsNullOrEmpty(a.SettlementSummary))
                {
                    string settlement = a.State == CityActivityPhase.NoShow ? "查看未赴约记录"
                        : a.Participants.Length == 0 ? "查看活动结算" : "查看相处结算";
                    Ui.Size(Ui.Button(w.Content, GameText.Translate(settlement), () => OpenCityActivitySettlement(activityId), 19, Ui.ButtonBg), -1, 44);
                }
                if (a.EndReason != null) Para(w.Content, GameText.Dialogue(a.EndReason), 18, Ui.Dim);
            }, fitContent: true);
            if (window != null && running?.Id == activityId && GameSession.IsManualPlayActivity(running))
            {
                window.LiveConversation = true;
                window.LiveKey = () =>
                {
                    if (window.HasFocusedInput()) return window.LiveStamp;
                    var outdoor = S.OutdoorActivityState(activityId);
                    return $"{running.State}:{outdoor?.Pending}:{outdoor?.Visited}:{S.CanFinishManualCityActivity(activityId)}";
                };
                window.LiveStamp = window.LiveKey();
            }
        }

        private void ConfirmEndCityActivity(CityActivity activity, bool freeWalk)
        {
            if (!GameSession.CanEndCityActivity(activity)) return;
            bool running = activity.State == CityActivityPhase.Running;
            string explanation = freeWalk
                ? running ? "保留已有的阶段效果。" : "取消这次散步预约。"
                : activity.EntryPaid ? "保留已发生费用和阶段效果。你仍留在当前场所。"
                : "尚未发生的活动费不扣除。取消预约与中途离开分别记录。";
            explanation = GameText.Translate(explanation);
            if (running && GameSession.IsOldMarketVisit(activity))
                explanation = GameText.Translate("现在就离开旧物市场，已发生的消费保留。");
            if (running && activity.Participants.Length > 0) explanation += "\n" + GameText.Translate("基础好感按实际完成进度结算。");
            ConfirmBusiness(GameText.Translate("结束本次安排"), explanation, () =>
            {
                if (!GameSession.CanEndCityActivity(activity)) return;
                CloseAllWindows();
                S.CancelCityActivity(activity.Id, true);
            },
                danger: !freeWalk && activity.EntryPaid);
        }

        private static string CityParticipantText(CityParticipantPhase p) => p == CityParticipantPhase.NotDeparted ? "尚未出发" : p == CityParticipantPhase.Travelling ? "正在赴约" : p == CityParticipantPhase.Waiting ? "已到场等候" : p == CityParticipantPhase.Participating ? "正在参加" : "已离场";

        private static string DinnerActivityProgress(CityActivity activity) =>
            activity.MealApplied ? "菜已上桌，正在用餐。" : "已入座，正在等上菜。";

        private RectTransform _appointmentFace;
        private string _appointmentPerson;
        private void BuildCityLifeHud()
        {
            _cityActivityHud = Ui.Panel(_invitationCanvas.transform, "CityActivityHud", Ui.PanelBg).rectTransform;
            _cityActivityHud.Anchor(.28f, 0, .78f, 0, 0, 128, 0, -238);
            Ui.VList(_cityActivityHud, 4, 8);
            var summary = Ui.Row(_cityActivityHud, 48, 10);
            _appointmentFace = Ui.Size(Ui.Rect(summary, "Companion"), 46, 46);
            _appointmentPerson = null;
            _cityActivityHudText = Ui.Size(Ui.Label(summary, "", 18), 0, 48, 1);
            FitText(_cityActivityHudText, 14, 18);
            var row = Ui.Row(_cityActivityHud, 40, 7);
            _cityActivityDetails = Ui.Size(Ui.Button(row, GameText.Translate("日程详情"), () => { if (_cityHudActivityId != null) OpenCityActivityDetail(_cityHudActivityId); }, 18), -1, 40, 1);
            _cityActivityGo = Ui.Size(Ui.Button(row, GameText.Translate("前往赴约"), () =>
            {
                var active = S.RunningCityActivity;
                if (_cityHudActivityId == null) return;
                if (active?.Id == _cityHudActivityId && GameSession.IsKaraokeActivity(active)) OpenKaraokeRoom();
                else if (active?.Id == _cityHudActivityId && GameSession.IsManualPlayActivity(active)) OpenCityActivityDetail(active.Id);
                else GoToScheduledCityActivity(_cityHudActivityId);
            }, 18, Ui.ButtonHot), -1, 40, 1);
            _cityActivityEnd = Ui.Size(Ui.Button(row, GameText.Translate("取消预约"), () =>
            {
                if (_cityHudActivityId == null) return;
                var active = S.RunningCityActivity;
                if (active?.Id == _cityHudActivityId && GameSession.IsOldMarketVisit(active))
                    ConfirmEndCityActivity(active, false);
                else OpenCityActivityDetail(_cityHudActivityId);
            }, 18, Ui.ButtonDanger), -1, 40, 1);
            var hide = Ui.Size(Ui.Button(row, GameText.Translate("收起"), () =>
            {
                if (_cityHudActivityId != null) _dismissedCityActivityHud.Add(_cityHudActivityId);
                _cityActivityHud.gameObject.SetActive(false);
                RefreshWorldHintVisibility();
            }, 16, Ui.ButtonSecondary), 100, 40);
            hide.Tip(() => GameText.Translate("只隐藏这条提醒；导航和邀约保留，仍可从日程查看。"));
            _hudPanelCaptions[hide.GetComponentInChildren<Text>()] = "收起";
            _cityActivityHud.gameObject.SetActive(false);
        }
        public void UpdateCityLifeHud(float dt)
        {
            if (_cityActivityHud == null || S == null) return;
            _cityHudRefresh -= dt; if (_cityHudRefresh > 0) return; _cityHudRefresh = .2f;
            if (_cityHudSession != S) { _cityHudSession = S; _dismissedCityActivityHud.Clear(); }
            CheckQuickOutingArrival();
            var runningActivity = S.RunningCityActivity;
            bool activityCg = HasVenueActivityCg(runningActivity) || GameSession.RideAt(runningActivity) != AmusementRide.None;
            if (S.IsGameOver || ExpoHudOpen || OpeningMealRestricted || _ctrl.PetFocusActive
                || activityCg || GameSession.IsBarWalkIn(runningActivity)
                || S.FishingActive || OnsiteInputActive || KaraokeInputActive || GameSession.IsOnsiteSport(runningActivity))
            {
                _cityHudActivityId = null;
                _cityActivityHud.gameObject.SetActive(false);
                RefreshWorldHintVisibility();
                if (activityCg && !AnyModalOpen && !OpeningMealRestricted && !S.RequiredTutorialPaused && !_ctrl.PetFocusActive)
                {
                    if (!TryOpenAmusementRide(runningActivity)) TryOpenVenueActivityCg(runningActivity);
                }
                return;
            }
            if (!AnyModalOpen && !S.Racing && !S.CityActivityExclusive)
            {
                var missed = S.CityActivities.FirstOrDefault(x => x.State == CityActivityPhase.NoShow
                    && !x.NoShowNoticeRead && !string.IsNullOrEmpty(x.SettlementSummary));
                if (missed != null) OpenCityActivitySettlement(missed.Id);
            }
            string routeActivityId = S.CityIntent is { Cancelled: false } intent ? intent.ActivityId : null;
            var a = runningActivity;
            if (a != null && _dismissedCityActivityHud.Contains(a.Id)) a = null;
            if (a == null) a = S.CityActivities.Where(x => x.Active && !_dismissedCityActivityHud.Contains(x.Id)
                && (x.Reminder || !string.IsNullOrEmpty(x.PlayerIntentId) || S.CurrentPlace?.Id == x.VenueId))
                .OrderByDescending(x => x.Id == routeActivityId).ThenBy(x => x.ScheduledStart).FirstOrDefault();
            _cityActivityHud.gameObject.SetActive(a != null);
            _cityHudActivityId = a?.Id;
            RefreshWorldHintVisibility();
            if (a == null) return;
            var def = S.CityActivityService(a);
            bool parkWalk = GameSession.IsParkWalk(def);
            bool running = a.State == CityActivityPhase.Running;
            bool onsite = GameSession.IsOnsiteActivity(a) || GameSession.IsVenueSport(a);
            bool raceAid = GameSession.IsRaceAidActivity(a);
            _cityActivityDetails.GetComponentInChildren<Text>().text = GameText.Translate(onsite && running ? "继续现场活动"
                : running && a.DefinitionId == "dinner" ? "用餐详情"
                : S.ActivityPartnerId(a) != null ? "约会详情"
                : a.State == CityActivityPhase.Running ? a.HostPays ? "活动详情" : "本次消费" : "日程详情");
            _cityActivityEnd.GetComponentInChildren<Text>().text = GameText.Translate(running ? "提前离开" : "取消预约");
            bool here = S.CurrentPlace?.Id == a.VenueId;
            bool automaticMeal = GameSession.IsAutomaticMeal(a);
            bool signHelp = a.DefinitionId == GameSession.SignHelpActivityId;
            bool travelling = !here && routeActivityId == a.Id;
            bool early = a.State != CityActivityPhase.Running && !travelling && S.CityActivityEarlyDepartureHint(a) != null;
            _cityActivityGo.gameObject.SetActive(!(automaticMeal && here) && a != _waitingForQuickOuting);
            _cityActivityEnd.gameObject.SetActive(GameSession.CanEndCityActivity(a) && (!automaticMeal || !running));
            _cityActivityGo.interactable = !travelling && CityActivityMenuOrTravelBlocker(a.Id) == null && !_ctrl.Placing;
            Ui.SetButtonFill(_cityActivityGo, early && !here ? Ui.ButtonSecondary : Ui.ButtonHot);
            _cityActivityGo.GetComponentInChildren<Text>().text = GameText.Translate(travelling ? "正在前往"
                : signHelp ? here ? "打开帮忙页面" : "前往手机店"
                : running && GameSession.IsCookTasting(a) ? "继续新菜试吃"
                : running && GameSession.IsManualPlayActivity(a) ? "继续活动"
                : raceAid ? here ? "继续陪诊" : "前往医院"
                : here ? onsite ? "进入现场" : GameSession.IsCookTasting(a) ? "查看试吃预约"
                    : a.ServiceConfirmed && !running ? "查看现场预约" : parkWalk ? "选择散步路线" : "打开菜单 / 服务" : "前往赴约");
            if (signHelp && a.State == CityActivityPhase.Running) _cityActivityDetails.GetComponentInChildren<Text>().text = GameText.Translate("帮忙进度");
            string phase = GameText.Translate(travelling ? "正在赴约" : GameSession.CityPhaseText(a.State));
            bool manual = GameSession.IsManualPlayActivity(a);
            string time = a.State == CityActivityPhase.Running
                ? manual ? GameText.Translate("时间暂停") : GameText.Format("剩余 {0} 分钟", Math.Max(0, a.ActualStart + a.Duration - S.Clock.Now.TotalMinutes))
                : GameText.Format("预约 {0}", CityTime(a.ScheduledStart));
            string title = a.ServiceConfirmed && !raceAid
                ? GameText.Render(GameSession.VenueServiceName(def, a.ServiceChoice), GameSession.VenueServiceNameCopy(def))
                : GameText.Render(def?.Name ?? a.DefinitionId, GameSession.VenueActivityNameCopy(def));
            string hint;
            if (a == _waitingForQuickOuting) hint = "同行者还在路上，留在这里，到齐后自动入场。";
            else if (automaticMeal && here) hint = running ? "正在用餐。" : S.AutomaticMealAt(S.CurrentPlace, a.Id)
                ? "同行者到齐后直接开饭。" : "请在约定时间前后 1 小时到场。";
            else if (running && a.DefinitionId == "dinner") hint = DinnerActivityProgress(a);
            else if (a.State == CityActivityPhase.Running) hint = manual ? "完成现场操作后结算时间。" : a.Stage == 0 ? def?.StartText : S.CityActivityMidText(a);
            else if (travelling) hint = S.Trip is Trip trip
                ? GameText.Format("约 {0} 分钟到达 · 按 WASD 随时接管", trip.EstimateRemainingMinutes(S.Time.SecondsPerMinuteAt1x))
                : "正在沿路线前往约定场所。";
            else if (here && raceAid)
                hint = a.Participants.All(p => p.Phase == CityParticipantPhase.Waiting || p.Phase == CityParticipantPhase.Participating)
                    ? "双方已到场，时间继续后开始陪诊。" : "已到医院，同行者到齐后自动开始陪诊。";
            else if (early) hint = here ? signHelp ? "预约时间还早，临近约定时间再开始帮忙。" : onsite ? "请在约定时间到场开始。"
                : parkWalk ? "预约时间还早，可以先看看步道。" : "预约时间还早，可以先查看场所菜单。" : "离约定时间还早，临近出发时间再前往。";
            else if (here && a.DefinitionId == "oldmarket_visit" && S.Clock.MinuteOfDay > S.LastMarketVisitStart)
                hint = "快打烊了，今天来不及逛完。";
            else if (here) hint = signHelp ? "已经到店，点「打开帮忙页面」开始换招牌。" : onsite ? "已到场，点「进入现场」开始。"
                : a.ServiceConfirmed ? "已到场，从现场预约开始。" : parkWalk ? "已到公园，可以选择散步路线。"
                : "已经到场。在菜单里选择服务，与同行者一起开始活动。";
            else hint = S.Trip != null || S.CityIntent != null ? "前往赴约会切换路线。"
                : LocalizedPlaceTitle(a.VenueId);
            string person = a.Participants?.Length == 1 ? a.Participants[0].PersonId : null;
            var companion = string.IsNullOrEmpty(person) ? null : S.CityPerson(person);
            if (_appointmentFace.gameObject.activeSelf != (companion != null)) _appointmentFace.gameObject.SetActive(companion != null);
            if (companion != null && _appointmentPerson != person)
            {
                Ui.Clear(_appointmentFace);
                SocialFace(_appointmentFace, person);
                _appointmentPerson = person;
            }
            string heading = companion == null ? title + " · " + phase : GameText.Translate(companion.Name) + " · " + title;
            _cityActivityHudText.text = heading + " · " + time + "\n" + GameText.Dialogue(hint);
        }

        public void OpenCityAcceptance()
        {
            OpenWindow("城市生活验收预置 · 独立测试档", 900, 670, w =>
            {
                var content=Ui.Scroll(w.Content,480);
                Para(content, "此入口创建独立测试进度，不覆盖正式存档。预置只准备资金、日期、人物与资产；赴约、行走、活动和交易仍走正常规则。", 19, Ui.Warn);
                void Preset(string title, string key, string description)
                {
                    Para(content, description, 17);
                    Ui.Size(Ui.Button(content, title, () => { CloseAllWindows(); _ctrl.StartCityLifePreset(key); }, 19), -1, 48);
                }
                Preset("单人守店与真实赴约", "solo", "从单人店出发，检查离店暂停服务、路上接管、到场用餐。 ");
                Preset("员工、多店与共享预算", "staff", "查看实际当班、采购与后台经营；邀请唯一员工离岗再看服务。 ");
                Preset("展会、人物与故事路线", "expo", "准备展期与已认识的人，从正常活动入口体验展位及原创模型。 ");
#if UNITY_EDITOR
                Ui.Size(Ui.Button(content, "品牌展会验收：桥东资格、报名、接待与交付", OpenExpoAcceptance, 19, Ui.ButtonHot), -1, 48);
#endif
                Preset("自有物业与每周房产行情", "assets", "准备4处商铺、1套自住房和1套带NPC住户住宅，覆盖自用、出租与空置；全款购入，并提供8日报价样本，可直接查看住宅和商铺的售价及周租涨跌。 ");
                Preset("夜班精力、自由排班与加班费", "night", "20:00开局，员工日薪200、12小时夜班预计280。玩家精力归零但仍能行动；测试四小时提醒、实际睡眠、跨午夜工时与读档。 ");
                Preset("服装与冷暖", "clothing", "独立冬季测试档，准备四档服装库存、真实衣架/折叠架/镜子。试穿、更衣、库存转自用和冷暖设备均走正常入口；不快进正式档。 ");
                var seasons=Ui.Row(content,40,6);
                foreach(var choice in new[]{new[]{"春季起点","clothing_spring"},new[]{"夏季起点","clothing_summer"},new[]{"秋季起点","clothing_autumn"},new[]{"冬季起点","clothing"}})
                {string key=choice[1];Ui.Size(Ui.Button(seasons,choice[0],()=>{CloseAllWindows();_ctrl.StartCityLifePreset(key);},17),-1,40,1);}

                Ui.Size(Ui.Button(content, "加载已保存的城市生活测试档", () => { CloseAllWindows(); _ctrl.LoadCityLifeTestPreset(); }, 18), -1, 44);
                if (S.IsCityLifeTest)
                {
                    Ui.Size(Ui.Button(content, "保存当前测试档（独立槽）", () => Toast(_ctrl.SaveGame() ? "测试档已保存。" : "当前状态暂不能保存测试档。"), 18), -1, 44);
                    Ui.Size(Ui.Button(content, "返回进入测试前的正式进度", () => { CloseAllWindows(); _ctrl.ReturnFromCityLifePreset(); }, 19, Ui.ButtonHot), -1, 48);
                }
            });
        }
    }
}
