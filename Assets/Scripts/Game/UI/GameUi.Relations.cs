using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static string SocialMemoryTime(long minute) => CityTime(minute);

        private void OpenSocialMemories(ContactInfo contact)
        {
            int page = 0;
            OpenWindow("与" + contact.Name + "的相处记录", 840, 760, w =>
            {
                w.TitleText.text = GameText.Format("与{0}的相处记录", GameText.Translate(contact.Name));
                var memories = S.MemoriesOf(contact.Id).ToList();
                const int pageSize = 30;
                int pages = System.Math.Max(1, (memories.Count + pageSize - 1) / pageSize);
                page = System.Math.Min(page, pages - 1);
                var nav = Ui.Row(w.Content, 40);
                Ui.Size(Ui.Button(nav, GameText.Translate("上一页"), () => { page--; w.Rebuild(); }, 17, Ui.ButtonBg, page > 0), 110);
                Ui.Size(Ui.Label(nav, GameText.Format("共 {0} 条 · 第 {1}/{2} 页 · 最近的在前", memories.Count, page + 1, pages),
                    17, TextAnchor.MiddleCenter), -1, -1, 1);
                Ui.Size(Ui.Button(nav, GameText.Translate("下一页"), () => { page++; w.Rebuild(); }, 17, Ui.ButtonBg, page + 1 < pages), 110);
                var list = Ui.Scroll(w.Content, 610);
                if (memories.Count == 0) Para(list, GameText.Translate("还没有相处记录。"), 18, Ui.Dim);
                foreach (var memory in memories.Skip(page * pageSize).Take(pageSize))
                {
                    Line(list, SocialMemoryTime(memory.Minute), 17, Ui.Accent);
                    Para(list, LocalizedSocialMemory(memory.Text), 18);
                }
            });
        }


        private string _contactSel;
        private string _contactSearch = "";
        private int _contactGroup, _contactSort;
        private static readonly string[] ContactGroups = { "全部圈子", "朋友熟客", "电子市场", "商业街店铺", "街坊" };

        private static RectTransform SocialBody(Window w, string name)
        {
            var body = Ui.Rect(w.Content, name);
            body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            return body;
        }

        private static RectTransform SocialCard(Transform parent, string name) =>
            Ui.FlatPanel(parent, name, Ui.PaperStock, Ui.FlatCardEdge).rectTransform;

        private static RectTransform SocialHeader(Transform parent, string title)
        {
            var band = Ui.FlatPanel(parent, "Header", Ui.FlatBand).rectTransform;
            var label = Ui.Label(band, GameText.Translate(title), 21);
            label.fontStyle = FontStyle.Bold;
            Ui.Artwork(band, title == "相处记录" ? UiIcon.Calendar : title == "共同熟人" ? UiIcon.Relations : UiIcon.Contacts)
                ?.rectTransform.Anchor(0,.5f,0,.5f,10,-15,-40,-15);
            label.rectTransform.Anchor(0, 0, 1, 1, 50, 0, 10, 0);
            return band;
        }

        private static Button SocialAction(Transform parent, string name, UiIcon icon, Action click, bool hot = false, bool enabled = true)
        {
            var b = Ui.Button(parent, GameText.Translate(name), click, 18, hot ? Ui.ButtonHot : Ui.ButtonBg, enabled);
            Ui.ButtonArtwork(b, icon, size: 28);
            return b;
        }

        private static RectTransform SocialScroll(RectTransform parent, float top, float bottom = 0)
        {
            var list = Ui.Scroll(parent);
            ((RectTransform)list.parent.parent).Anchor(0, 0, 1, 1, 8, bottom + 5, 8, top);
            return list;
        }

        private void SocialFace(RectTransform frame, string id)
        {
            var image = FitPortrait(frame, id);
            CropPortraitToSquare(image);
            image.GetComponent<AspectRatioFitter>().aspectRatio = 1;
        }

        private void BuildContactsContent(Window w, bool closeOnDriverCall = true)
        {
            var contacts = S.SavedConversationContacts().ToArray();
            var body = SocialBody(w, "AddressBook");
            var roster = SocialCard(body, "Roster").Anchor(0, 0, 0, 1, 0, 0, -314, 0);
            var detail = Ui.Rect(body, "Details").Anchor(0, 0, 1, 1, 326, 0, 0, 0);
            var header = SocialHeader(roster, "联系人").Anchor(0, 1, 1, 1, 0, -44, 0, 0);
            Ui.Label(header, GameText.Format("{0} 人", contacts.Length), 17, TextAnchor.MiddleRight, Ui.Dim).rectTransform.Fill(12);
            var topics = contacts.ToDictionary(c => c.Id, c => S.MarketTalkTopic(c.Id));
            var search = Ui.TextInput(roster, _contactSearch, GameText.Translate("搜索姓名、身份或行情"), null);
            search.GetComponent<RectTransform>().Anchor(0, 1, 1, 1, 10, -93, 10, 53);
            var list = SocialScroll(roster, 145, 74);
            var group = Ui.Choice(roster, ContactGroups.Select(GameText.Translate).ToArray(), _contactGroup, n => { _contactGroup = n; Refresh(); });
            group.GetComponent<RectTransform>().Anchor(0, 1, .48f, 1, 10, -139, 3, 100);
            var sort = Ui.Choice(roster, new[]{GameText.Translate("最近联系"),GameText.Translate("现在有空"),GameText.Translate("交情降序"),GameText.Translate("按姓名")}, _contactSort, n => { _contactSort = n; Refresh(); });
            sort.GetComponent<RectTransform>().Anchor(.48f, 1, 1, 1, 3, -139, 10, 100);

            var driver = Ui.Rect(roster, "Driver").Anchor(0,0,1,0,10,8,10,-67);
            SocialFace(Ui.Rect(driver,"Portrait").Anchor(0,0,0,1,0,4,-46,4),"truck_driver");
            Ui.Label(driver, GameText.Translate(GameSession.TruckDriverName) + "\n" + GameText.Translate("同城送货"), 16).rectTransform.Anchor(0,0,1,1,53,0,119,0);
            var call = SocialAction(driver, "联系司机", UiIcon.Truck, () => { if(closeOnDriverCall) w.Close(); OpenTruckWindow(); });
            call.name="CallTruck";
            call.GetComponent<RectTransform>().Anchor(1,.5f,1,.5f,-122,-21,0,-21);
            search.onValueChanged.AddListener(value => { _contactSearch = value; Refresh(); });
            Refresh();

            void Refresh()
            {
                var matches = contacts.Where(c => (_contactGroup == 0 || (int)c.Group + 1 == _contactGroup)
                    && (Contains(c.Name) || Contains(c.Role) || topics[c.Id] is string topic && Contains(topic)));
                var shown = (_contactSort switch
                {
                    0 => matches.OrderByDescending(c => S.NewFriendMessage(c.Id)).ThenByDescending(c => S.LastFriendContact(c.Id)).ThenByDescending(c => c.Level),
                    1 => matches.OrderBy(c => S.FriendBusy(c.Id) != null).ThenByDescending(c => S.LastFriendContact(c.Id)),
                    2 => matches.OrderByDescending(c => c.Level).ThenBy(c => c.Name),
                    _ => matches.OrderBy(c => c.Name)
                }).ToArray();
                var person = shown.FirstOrDefault(c => c.Id == _contactSel) ?? shown.FirstOrDefault();
                Ui.Clear(list);
                Ui.Clear(detail);
                if (person == null)
                {
                    Ui.Label(detail, GameText.Translate(contacts.Length == 0 ? "首次当面交谈后，联系人会出现在这里。" : "没有符合条件的联系人。"),
                        20, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Fill();
                    return;
                }
                _contactSel = person.Id;
                foreach(var entry in shown)
                {
                    bool active = person.Id == entry.Id;
                    var row = Ui.Size(Ui.FlatPanel(list, "Contact_" + entry.Id, active ? Ui.SelectionSurface : Ui.FlatWell), -1,82);
                    var rt = row.rectTransform;
                    var b = row.gameObject.AddComponent<Button>(); b.targetGraphic = row;
                    b.onClick.AddListener(() => { _contactSel = entry.Id; Refresh(); });
                    SocialFace(Ui.Rect(rt,"Face").Anchor(0,.5f,0,.5f,5,-24,-53,-24),entry.Id);
                    Ui.Label(rt, PersonNameWithKolBadge(entry.Id,GameText.Translate(entry.Name)), 19).rectTransform.Anchor(0,.56f,1,1,64,0,45,4);
                    bool newMessage = S.NewFriendMessage(entry.Id);
                    var role = Ui.Label(rt, newMessage ? S.IncomingQuestion(entry.Id) != null ? "有新消息" : "有新消息 · 想约你" : S.FriendWhere(entry.Id) ?? ProfileRoleText(entry.Role),
                        16, color: newMessage ? Ui.Good : Ui.Dim);
                    role.rectTransform.Anchor(0,0,1,.56f,64,5,43,0);
                    role.resizeTextForBestFit = true;
                    role.resizeTextMinSize = 14;
                    role.resizeTextMaxSize = 16;
                    role.verticalOverflow = VerticalWrapMode.Truncate;
                    Ui.Label(rt, entry.Level.ToString(), 18, TextAnchor.MiddleRight,active?Ui.Accent:Ui.Dim).rectTransform.Fill(10);
                }
                BuildAddressDetail(detail, person, contacts, w, id => {
                    _contactSearch = ""; _contactGroup = 0; _contactSel = id; w.Rebuild(); RevealContact(w, id);
                });
            }
            bool Contains(string value) => string.IsNullOrWhiteSpace(_contactSearch)
                || (value ?? "").IndexOf(_contactSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0
                || (ProfileRoleText(value) ?? "").IndexOf(_contactSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RevealContact(Window window, string id)
        {
            var row = window.Content.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Contact_" + id);
            if (row == null) return;
            var scroll = row.GetComponentInParent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(window.Content);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.content, row.transform);
            float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
            if (overflow <= 0) return;
            float offset = scroll.content.rect.yMax - bounds.center.y - scroll.viewport.rect.height * .5f;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(offset / overflow);
        }

        private string SocialInterest(string id)
        {
            string interest = GameSession.PersonalInterest(id) ?? S.CityPerson(id)?.Interest;
            if (string.IsNullOrWhiteSpace(interest)) return null;
            string first = interest.Split('、', '，', '。')[0];
            return first == "dinner" ? "家常菜" : CityLifeCatalog.Activity(first)?.Name ?? (first.Any(c => c > 127) ? first : null);
        }

        private string SocialPlan(string id)
        {
            string activity = S.InvitedGame(id) ?? S.FriendOutingPreference(id);
            return activity switch
            {
                "race" => "想去赛车",
                "fishing" => "想去钓鱼",
                "hike" or "park_walk" => "想去散步",
                "ktv" => "想去唱歌",
                "bar" => "想去酒吧",
                "dinner" => "想一起吃饭",
                _ => activity != null && CityLifeCatalog.Activity(activity) is { } plan ? "想约你 · " + plan.Name : null
            };
        }

        private void BuildAddressDetail(RectTransform root, ContactInfo person, ContactInfo[] contacts, Window w, Action<string> select)
        {
            var hero = SocialCard(root,"Person").Anchor(0,1,1,1,0,-243,0,0);
            FitPortrait(Ui.Rect(hero,"Portrait").Anchor(0,0,0,1,12,12,-165,12), person.Id);
            var info=Ui.Rect(hero,"Profile").Anchor(0,0,.67f,1,179,10,7,10);
            var name=Ui.Label(info,PersonNameWithKolBadge(person.Id,GameText.Translate(person.Name)),32);name.fontStyle=FontStyle.Bold;
            name.rectTransform.Anchor(0,1,1,1,0,-49,0,0);
            string field = S.MarketTalkTopic(person.Id);
            string work = ProfileRoleText(person.Role);
            if (field != null && !work.Contains(field)) work += " · " + field;
            string plan = SocialPlan(person.Id);
            if (plan != null) work += "　" + plan;
            else if (SocialInterest(person.Id) is string interest) work += "　喜欢" + interest;
            var job = Ui.Label(info, work, 18, color: Ui.Dim);
            job.rectTransform.Anchor(0,1,1,1,0,-87,0,48);
            FitText(job, 14, 18);
            job.Tip($"交流物价时，交情达到 {NpcTalk.InsiderRelation} 或对方微醺，就能问到具体消息。");
            var npc=Npcs.All.FirstOrDefault(n=>n.Id==person.Id);
            string via = S.IntroducedBy(person.Id);
            string intro = S.FriendInvitation(person.Id) ?? S.FriendChapterHint(person.Id) ?? S.SharedMemory(person.Id) ??
                (!string.IsNullOrEmpty(via) && S.CityPerson(via)?.Name is string sourceName ? sourceName + "介绍你们认识了。" : null) ??
                npc?.Intro ?? S.LearnedPersonStories(person.Id).FirstOrDefault() ?? person.Where;
            string whereabouts = S.FriendWhere(person.Id);
            if (whereabouts != null) intro = whereabouts + (S.FriendBusy(person.Id) == null ? " · 有空" : "") + "\n" + intro;
            // 打开或筛选通讯录会自动选中首行。真正查看邀约、回消息或收起提醒时才标记已读。
            bool question = S.IncomingQuestion(person.Id) != null;
            bool invitation = !question && S.FriendInvitation(person.Id) != null;
            var bio=Ui.Label(info,GameText.Dialogue(intro) ?? "",18);bio.verticalOverflow=VerticalWrapMode.Truncate;
            bio.rectTransform.Anchor(0,0,1,1,0,51,0,89);
            FitText(bio, 15, 18);
            var actions=Ui.Row(info,43,6).Anchor(0,0,1,0,0,0,0,-43);
            Ui.Size(SocialAction(actions,question ? "回消息" : "发消息",UiIcon.Phone,()=>OpenPersonDialogue(person.Id,parent:w,remote:true),question),0,43,1);
            Ui.Size(SocialAction(actions,"找对方",UiIcon.Walk,()=>ApproachProfilePerson(person.Id),false,S.CityPersonState(person.Id)!=null),0,43,1);
            var blocker=InvitePanelBlocker(person.Id);
            Ui.Size(SocialAction(actions,invitation ? "看邀约" : "邀约",UiIcon.Calendar,() =>
            {
                if (!invitation || !TryOpenSuggestedActivity(person.Id, S.InvitedGame(person.Id))) OpenInvitePanel(person.Id);
            },!question,blocker==null),0,43,1)
                .Tip(GameText.Translate(blocker ?? (invitation ? "看邀约" : "发起邀约")));
            Ui.Size(SocialAction(actions,"资料",UiIcon.Contacts,()=>OpenCityPersonProfile(person.Id)),0,43,1);
            var stats=Ui.Rect(hero,"Friendship").Anchor(.67f,0,1,1,10,10,12,10);
            Ui.VList(stats,5,6);
            Line(stats,GameText.Translate("与我的交情"),20);
            Line(stats,$"<b>{person.Level}</b> / 100　{GameText.Translate(Npcs.LevelName(person.Level))}",25,Ui.Accent);
            var bond = Ui.CapacityBar(stats,person.Level/100f, Ui.ButtonHot,-1,14);
            if (field != null)
            {
                // One threshold on the existing friendship scale. Price talk is still a single action.
                float at = NpcTalk.InsiderRelation / 100f;
                var tick = Ui.Panel(bond.transform.parent,"Insider",Ui.Chrome);
                tick.rectTransform.Anchor(at,0,at,1,-2,-3,-2,-3);
                tick.raycastTarget = false;
                var quote = Ui.Row(stats,29,7);
                Ui.Size(Ui.Artwork(quote,UiIcon.Pricing),26,26);
                bool close = person.Level >= NpcTalk.InsiderRelation;
                var hint = close ? "可直接聊行情" : $"交情 {NpcTalk.InsiderRelation} 或微醺时聊行情";
                var tip = Ui.Size(Ui.Label(quote,GameText.Translate(hint),16,color:close ? Ui.Good : Ui.Dim),0,28,1);
                FitText(tip,14,16);
            }
            ShowContactPerk(stats,person);
            if (!string.IsNullOrEmpty(S.SharedMemory(person.Id)) && field == "硬件批发")
                Line(stats, "市场尾货可多验一盒", 15, Ui.Good);
            var ties=SocialCard(root,"Ties").Anchor(0,0,.52f,1,0,0,6,256);
            SocialHeader(ties,"共同熟人").Anchor(0,1,1,1,0,-44,0,0);
            var known=contacts.ToDictionary(c=>c.Id);
            var links=SocialTies.Of(person.Id).Where(t=>known.ContainsKey(t.Key)).ToDictionary(t=>t.Key,t=>t.Value);
            var heard=S.CityPersonState(person.Id)?.KnownRelations ?? Array.Empty<string>();
            foreach(var link in S.PersonCircle(person.Id, GameText.Render))
                if(heard.Contains(link.PersonId) && known.ContainsKey(link.PersonId)) links[link.PersonId]=link.Relationship;
            var related = SocialScroll(ties, 46);
            if (links.Count == 0)
            {
                Para(related, GameText.Translate("暂无已认识的共同熟人。"), 17, Ui.Dim);
            }
            if (links.Count != 0)
            {
                const float rowPitch = 70;
                float treeHeight = Mathf.Max(150, links.Count * rowPitch);
                var tree = Ui.Size(Ui.Rect(related, "Introductions"), -1, treeHeight);
                var source = Ui.Rect(tree, "Source").Anchor(0,.5f,0,.5f,8,-43,-94,-43);
                SocialFace(source, person.Id);
                Ui.Label(source, GameText.Translate(person.Name), 18, TextAnchor.MiddleCenter).rectTransform.Anchor(0,0,1,0,0,-31,0,0);
                void Branch(float x1, float y1, float x2, float y2)
                {
                    var line = Ui.Panel(tree, "Branch", Ui.FlatCardEdge);
                    line.raycastTarget = false;
                    line.rectTransform.Anchor(0,.5f,0,.5f,x1,y1,-x2,-y2);
                }
                Branch(94, -1, 115, 1);
                float firstY = (links.Count - 1) * rowPitch / 2;
                if (links.Count > 1) Branch(113, -firstY, 115, firstY);
                int i = 0;
                foreach (var pair in links)
                {
                    float y = firstY - rowPitch * i++;
                    Branch(113, y - 1, 136, y + 1);
                    var target = known[pair.Key];
                    var row = Ui.FlatPanel(tree, "Tie_" + target.Id, Ui.FlatWell);
                    row.rectTransform.Anchor(0,.5f,1,.5f,135,y-32,2,-y-32);
                    var button = row.gameObject.AddComponent<Button>();
                    button.targetGraphic = row;
                    button.onClick.AddListener(() => select(target.Id));
                    SocialFace(Ui.Rect(row.transform,"Face").Anchor(0,0,0,1,5,5,-59,5), target.Id);
                    Ui.Label(row.transform,GameText.Translate(target.Name),20).rectTransform.Anchor(0,.46f,1,1,68,0,18,0);
                    Ui.Label(row.transform,GameText.Dialogue(pair.Value),16,color:Ui.Dim).rectTransform.Anchor(0,0,1,.52f,68,1,16,0);
                }
            }
            var history=SocialCard(root,"Memories").Anchor(.52f,0,1,1,6,0,0,256);
            var header=SocialHeader(history,"相处记录").Anchor(0,1,1,1,0,-44,0,0);
            var memories=S.MemoriesOf(person.Id).ToArray();
            Ui.Button(header,GameText.Translate("查看全部"),()=>OpenSocialMemories(person),17,interactable:memories.Length>0)
                .GetComponent<RectTransform>().Anchor(1,.5f,1,.5f,-121,-18,7,-18);
            var timeline=SocialScroll(history,50);
            var visitor = S.UpcomingFriend(person: person.Id);
            if (visitor != null)
            {
                LeadProductRow(timeline, visitor);
                bool here = S.InPlayerShop && S.CurrentShop == visitor.Store;
                Ui.Size(Ui.Button(timeline, here ? LeadAction(visitor) : "前往门店 · " + visitor.When,
                    () => HandleFriendLead(visitor), 16, Ui.ButtonSecondary), -1, 38);
            }
            if (S.PartnerProposal(person.Id) is { } venture && S.VenturePartners(venture.Id).Contains(person.Id))
                Para(timeline, GameText.Format("想和你开{0}，愿意出 {1} 装修款。到中介选「委托店长开店」后可以合伙。", S.ProjectName(person.Id,venture.Id), GameSession.PartnerContribution(venture)), 16, Ui.Accent);
            if (S.FriendChapterMemory(person.Id) is string story && !memories.Take(3).Any(m => story.EndsWith(m.Text) || story == m.Text))
                Para(timeline, story, 16, Ui.Accent);
            if (visitor == null && S.FriendVisit(person.Id) is string referral && !memories.Take(3).Any(m => m.Text == referral))
                Para(timeline, referral, 16, Ui.Good);
            foreach (var memory in memories.Where(m => m.Text != null && m.Text != intro && !(intro ?? "").EndsWith("\n" + m.Text, StringComparison.Ordinal)
                && !m.Text.StartsWith("实际完成", StringComparison.Ordinal)
                && (visitor == null || m.Text != S.FriendVisit(person.Id))).Take(3))
            {
                Line(timeline,SocialMemoryTime(memory.Minute),16,Ui.Accent);
                Para(timeline,LocalizedSocialMemory(memory.Text),18);
            }
            if(memories.Length==0) Para(timeline,GameText.Translate("还没有相处记录。"),17,Ui.Dim);
        }
        private static void ShowContactPerk(RectTransform panel, ContactInfo person)
        {
            Func<int,double> amount;
            string benefit;
            switch(person.Id)
            {
                case Npcs.Li: case Npcs.Wang: case Npcs.Qian: case Npcs.Sun:
                    amount=NpcPerks.OwnerDiscount; benefit="进价优惠"; break;
                case Npcs.Zhou: amount=NpcPerks.OnlineDiscount; benefit="网购配件优惠"; break;
                case Npcs.Jie: amount=NpcPerks.StallDiscount; benefit="档口批发优惠"; break;
                case Npcs.Landlady: amount=NpcPerks.RentDiscount; benefit="店租优惠"; break;
                case Npcs.Zhang: amount=v=>NpcPerks.TrafficBonus(v)-1; benefit="客流加成"; break;
                default:
                    string description=NpcPerks.Describe(person.Id);
                    if(!string.IsNullOrEmpty(description)) Para(panel,GameText.Dialogue(description),17,Ui.Good);
                    return;
            }
            double current=amount(person.Level);
            Line(panel,$"当前{benefit}  {current*100:0.##}%",19,Ui.Good);
            for(int score=person.Level+1;score<=100;score++)
            {
                if(amount(score)<=current)continue;
                Para(panel,$"再积累 {score-person.Level} 点交情，{benefit}升至 {amount(score)*100:0.##}%。",17,Ui.Dim);
                break;
            }
        }
    }
}
