using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // Shared with the normal invitation, map and shop contract. There is no separate mission timer.
        private sealed class Project
        {
            public readonly string Kind, Title, Game, Ask, FirstDay;
            public Project(string kind, string title, string game, string ask, string firstDay)
            {
                Kind = kind; Title = title; Game = game; Ask = ask; FirstDay = firstDay;
            }
        }

        private static readonly Dictionary<string, Project> Projects = new()
        {
            ["res_coder"] = new("branch","周末自修电脑铺","oldmarket_visit","去旧货摊找张长桌？我想开间能坐下来自己修电脑的店。","今天有人自己换好了风扇，走到门口又回来，问能不能教下一个人。"),
            ["lin"] = new("cafe","续币网吧","leisure_billiards","来打局球？我想给网吧留张手写的榜，跟从前街机厅一样。","榜首的名字很眼熟。那家街机厅的老板来了。"),
            ["life_ming"] = new("branch","磁带电脑行","ktv","去唱两句吧。要是开店，想让大家把老录音转进电脑里。","第一盒带子里全是风声。客人说是海，我又倒回去听了一遍。"),
            ["life_singer"] = new("food","温音的甜品店","dinner","陪我尝尝餐后的布丁？想开家甜品店，等一首歌放完再收盘子。","我把那首歌完整放了一遍。窗边那桌吃完布丁，一直坐到最后四拍。"),
            ["keeper_agent"] = new("stay","藤椅小院","park_walk","陪我走走？我在找一条推着轮椅也能去住的巷子。","第一位客人带来了一张藤椅。你猜怎么着，进门不用横过来了。"),
            ["keeper_phone"] = new("flowers","七点花店","park_walk","去公园认认花吧。我想开一家上早班也能赶上的花店。","七点零一分就卖掉一束。客人说赶得上那班车。"),
            ["resident_dengyue"] = new("flowers","歪招牌花铺","park_walk","陪我看看树影？给花店画的招牌还差点什么。","风一吹，招牌就正了那么一秒。有人站在门口等了第二回。"),
            ["life_coach"] = new("food","加时饭堂","dinner","陪我吃碗面？我想找一种全队到齐还不会坨的。","替补席的几个孩子来拼桌了，坐下就喊我把菜单拿来。"),
            ["racer_0"] = new("food","慢车道小馆","leisure_billiards","打局慢球吧。想开间车友歇脚的小馆，桌上不放计时器。","屋里最安静的车手，给大家讲了半小时怎么烤吐司。"),
            ["res_student"] = new("cafe","暑假存档网吧","oldmarket_visit","陪我去淘只旧手柄？想给网吧留个双人位。","第一对客人只用了一个手柄。每过一关换一次人。"),
            ["momo"] = new("stay","观鸟小屋","hike","陪我爬趟山吧。我在找清早能听见鸟叫的客房朝向。","客人把闹钟取消了。五点半，窗外准时叫醒了整栋楼。"),
            ["ake"] = new("esports","双排电竞馆","leisure_billiards","打一局吧。想试试给独自来店里的人找个搭档。","门口的搭档留言板，第一行刚写完就有人回了。"),
            ["qiao"] = new("branch","试键电脑行","oldmarket_visit","一起找把旧键盘？想开家能把一篇稿子打完再买的店。","有人试了三把键盘，走前给我们留了篇开业小记。"),
            ["resident_baiming"] = new("stay","纸街旅舍","park_walk","跟我走一趟老街？想把旅舍窗外那排房子折给客人。","第一位客人用房间里的纸折了栋楼，正好补上缺的那间。"),
            ["life_curator"] = new("flowers","留白花廊","park_walk","陪我去看看野花吧。想在花店里给街坊留一格展台。","有人拿一只磕了边的茶杯来插花。展签上写着外婆。"),
            ["life_ning"] = new("food","下课小饭桌","dinner","一起吃晚饭？我想把夜校下课还能吃到的套餐算出来。","第一桌人边吃边对账。我没忍住，也凑了过去。"),
            ["resident_zengyu"] = new("food","半糖小馆","dinner","陪我去试杯饮料？想把甜度交给客人自己调。","我爸自己加了两勺糖。喝完看见我，偷偷把勺子藏了。"),
            ["life_creator"] = new("branch","发条电脑铺","oldmarket_visit","去翻点小零件吧。我想让店里的旧电脑也能带着兔子跑。","小兔子沿着柜台拐弯，正停在第一位客人手边。"),
            ["life_designer"] = new("flowers","口袋花铺","park_walk","来公园挑片叶子？我在想，能别在衣兜上的花会有人买吗？","客人把花别在工装上，走出两步又回来照镜子。"),
            ["resident_ningxi"] = new("stay","暗房旅舍","hike","去山上走走吧。想给住店的客人画张日落拍照地图。","有人顺着地图拍到旅舍亮灯，回来把照片贴在前台。"),
            ["resident_zhaoyu"] = new("food","晚声食堂","ktv","去歌房听听伴奏？想给夜宵店剪一段收摊的音乐。","打烊时有人跟着敲碗。我把那两声也录下来了。"),
            ["life_golfer"] = new("stay","第五杆客栈","fishing","陪我钓会儿鱼？想找个地方，让住店的人发一下午呆。","客人问能不能把行程表背面借他画画。正面他还没看。"),
            ["resident_jiyun"] = new("food","一人小灶","dinner","一起吃饭吧，分开点。我在试一个人也能点齐的小份菜。","一个人来的客人点了三样，碟子都空了。"),
            ["racer_3"] = new("food","车库便当铺","dinner","来试试哪种饭方便单手吃？想给修车的师傅留一份热的。","师傅还回来的饭盒里多了一把小扳手，说是替咱们修门。"),
            ["resident_luoya"] = new("food","合唱小馆","ktv","来唱两句？我想开间吃饱了谁都能领唱的小馆。","第一首是后厨起的头。端菜出来时已经唱到第二段了。")
        };

        private void InviteLeagueFans(bool football)
        {
            // A podium or a win brings shoppers, not guaranteed revenue. No trace is left for a forfeit.
            var store = MyShops.Where(s => PlayerManagesShop(s) && IsCompetingRetailShop(s,false)
                    && !_eventReferrals.Any(v => v.ShopId == s.Place.Id))
                .Select(s => (shop: s, goods: FriendVisitProducts(s))).FirstOrDefault(p => p.goods.Length > 0);
            if (store.shop == null) return;
            var item = store.goods[0];
            var group = football ? "联赛球迷" : "赛道车友";
            long at = (Clock.Today.TotalDays + 1L)*1440 + 540;
            var reference = item.Part?.BasePrice ?? Gifts.Get(item.Id).Price;
            _eventReferrals.Add(new EventReferral { ShopId = store.shop.Place.Id, RetailKind = store.shop.RetailKind,
                FanGroup = group, Product = item, Remaining = 2, Earliest = at, Expires = at + 2880,
                BudgetCents = Math.Min(reference.Scale(1.35).Cents,EventPrice(store.shop,item).Scale(1.05).Cents) });
            Say($"两位{group}打听了{ShopTitle(store.shop)}的地址，明天想看看{item.Name}。");
        }

        public string ProjectInvitation(string id) => NextProject(id)?.Ask;

        private void AddTownOpportunities(List<ScheduleEntry> entries)
        {
            int today = Clock.Today.TotalDays;
            foreach (var visit in _eventReferrals)
            {
                if ((string.IsNullOrEmpty(visit.FriendId) && string.IsNullOrEmpty(visit.FanGroup)) || visit.Product == null || visit.Remaining <= visit.Reserved
                    || visit.Expires <= Clock.Now.TotalMinutes || ShopAt(visit.ShopId) is not OwnedShop shop
                    || !PlayerManagesShop(shop)) continue;
                int day = Math.Max(today,(int)(visit.Earliest/1440));
                string visitor = string.IsNullOrEmpty(visit.FanGroup) ? CityPerson(visit.FriendId)?.Name + "介绍的客人" : visit.FanGroup;
                entries.Add(new ScheduleEntry { Kind = "friend_shelf", ReferringFriendId = visit.FriendId, HasTime = false, Day = DescribeDay(day),
                    Minute = Math.Max(Clock.Now.TotalMinutes,visit.Earliest), DestinationId = visit.ShopId,
                    Text = $"{visitor}想看{visit.Product.Name} · 9 点后营业时到店 · 预算 {Money.FromCents(visit.BudgetCents)} · {ShopTitle(shop)}" });
            }
            if (!HasShop || !QuestCompleted("hire") || PendingLease != null || _listings.Count == 0) return;
            bool tipped = FriendOf("keeper_agent")?.Outings > 0 && IsMet("keeper_agent");
            var pick = _listings.Where(l => l.OpenDay > 0 && l.OpenDay >= today && l.OpenDay <= today + (tipped ? 7 : 3) && l.OpenDay <= l.CloseDay
                && !IsDedicatedVenue(ListingPlace(l)) && DistrictAccessBlocker(ListingPlace(l)) == null
                && Ledger.CanAfford(LeaseCost(l,true)) && LeaseTermsBlocker(l,true,null) == null)
                .OrderBy(l => l.Rent.Cents).FirstOrDefault();
            if (pick == null || AgencyFor(ListingPlace(pick)) is not { } agency || DistrictAccessBlocker(agency) != null) return;
            entries.Add(new ScheduleEntry { Kind = "vacancy", HasTime = false, Day = DescribeDay(pick.OpenDay),
                Minute = Math.Max(Clock.Now.TotalMinutes, pick.OpenDay * 1440L), DestinationId = pick.PlaceId,
                Text = (tipped ? CityPerson("keeper_agent").Name + "看过的铺面 · " : "") + $"{ListingPlace(pick).Name}可交房 · 周租 {pick.Rent} · {agency.Name}，未预订" });
        }

        private Project NextProject(string id)
        {
            var f = FriendOf(id);
            if (f is not { ChapterLaterDay: > 0, HelpedProject: false } || Clock.Today.TotalDays < f.ChapterLaterDay
                || Flags.Contains("venture:partner:" + id) || !Projects.TryGetValue(id, out var p)) return null;
            if (PickedScene(f) is { } scene)
                return new Project(p.Kind, p.Title, scene.Game, scene.Label + "，今天有空吗？", p.FirstDay);
            return p;
        }

        private bool HelpWithProject(TownFriend f, string game, CityActivity activity)
        {
            if (activity == null || activity.HasPartialSettlement && activity.PartialSettlementProgress < 1
                || NextProject(f.Person) is not Project p || game != p.Game) return false;
            if (PickedScene(f) is { } scene)
            {
                if (activity.Id == f.ProjectStartedDuring || activity.Participants.Length != 1
                    || activity.State != CityActivityPhase.Completed || !PlayedScene(activity, f.Person, scene))
                {
                    if (activity.Participants.Length == 1 && !activity.HasPartialSettlement)
                        OutingLine(activity, $"{CityPerson(f.Person).Name}：“没事，下回再试。”");
                    return true;
                }
                f.ProjectReplyDay = Clock.Today.TotalDays + 1;
                f.ProjectStartedDuring = null;
                f.Memory = p.Title + " · " + scene.Label;
                RememberSocial(f.Person, f.Memory);
            }
            f.HelpedProject = true;
            f.PartnerIdea = p.Kind;
            Flags.Remove("venture:seen:" + f.Person);
            f.LastVisit = $"店名我想好了，叫「{p.Title}」。" + (Relation(f.Person) >= 30
                ? $"要一起开的话，我能拿出 {PartnerContribution(Ventures.Get(p.Kind))}。"
                : "等咱们再熟一点，一起开怎么样？");
            RememberSocial(f.Person,f.LastVisit);
            return true;
        }

        public string ProjectName(string person, string kind) => person != null && FriendOf(person)?.HelpedProject == true
            && Projects.TryGetValue(person, out var p) && p.Kind == kind ? p.Title : Ventures.Get(kind).Name;

        public string VentureTitle(ManagedVenture v) => ProjectName(v.PartnerId,v.Kind);

        private void FirstCustomers(ManagedVenture v, long sales)
        {
            if (sales <= 0 || v.PartnerId == null || FriendOf(v.PartnerId) is not { HelpedProject: true } f
                || !Projects.TryGetValue(v.PartnerId,out var p) || !Flags.Add("venture:first:" + v.PartnerId)) return;
            f.LastVisit = $"{p.Title} · 首日营业额 {Money.FromCents(sales)}。{p.FirstDay}";
            RememberSocial(v.PartnerId, f.LastVisit);
            if (IncomingInvitations != InvitationMode.DoNotDisturb) Say($"{CityPerson(f.Person)?.Name}：“{f.LastVisit}”");
        }
    }
}
