using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private DistrictProgress _district = new DistrictProgress { FogSeenTier = 0 };
        private IReadOnlyList<DistrictRoadGate> _districtRoadGates;
        private int _lastDistrictGate;
        private long _lastDistrictGateMinute = -100;
        public IReadOnlyList<DistrictRoadGate> DistrictRoadGates => _districtRoadGates ?? (_districtRoadGates = DistrictRoadGate.ForCity(City));
        public static bool FirstChapterTrial
        {
            get
            {
#if PCSHOP_FIRST_CHAPTER_TRIAL
                return true;
#else
                return false;
#endif
            }
        }
        private const string FirstChapterTrialCompletedFlag = "trial:first-chapter-completed";
        private const string CommunityIntroCallShownFlag = "district:community-intro-call-shown";
        public bool FirstChapterTrialCompleted => FirstChapterTrial && Flags.Contains(FirstChapterTrialCompletedFlag);
        public event Action<int> DistrictUnlocked;
        public int DistrictAccessTier => FirstChapterTrial ? 0 : _district.UnlockedTier;
        public int MapFogSeenTier => Math.Max(0, Math.Min(DistrictAccessTier, _district.FogSeenTier));
        public void AcknowledgeMapFog(int tier = 3) =>
            _district.FogSeenTier = Math.Max(MapFogSeenTier, Math.Min(tier, DistrictAccessTier));
        public DistrictProgress DistrictStoryState => _district.Copy();
        public static string DistrictName(int tier) => new[] { "旧塔", "桥东", "林荫里", "云庭" }[Math.Max(0,Math.Min(3,tier))];
        public int DistrictTierOf(Place place)
        {
            string id = City.AgencyDistrictFor(place?.StreetId)?.id;
            return id == "community" ? 1 : id == "park" ? 2 : id == "garden" ? 3 : 0;
        }
        public string PlaceAddressCode(Place place) => City.PlaceAddressCode(place);
        public int PlaceTierOf(Place place) => DistrictTierOf(place) + 1;

        public PlaceCategory PlaceCategoryOf(Place place)
        {
            if (place == null) return PlaceCategory.None;
            return place.Kind switch
            {
                PlaceKind.Agency => PlaceCategory.Agency,
                PlaceKind.Station => PlaceCategory.Station,
                PlaceKind.Garage or PlaceKind.Dealer => PlaceCategory.Garage,
                PlaceKind.Home => PlaceCategory.Home,
                _ when IsMyShop(place) || VentureAt(place.Id) != null => PlaceCategory.Shop,
                _ when place.Kind == PlaceKind.Wholesaler || HasRetailWholesale(place)
                    || place.Business is MallBusiness or FarmBusiness => PlaceCategory.Wholesale,
                _ when IsDedicatedVenue(place) || RaceTracks.Get(place.Id) != null => PlaceCategory.Leisure,
                _ when place.Business is BankBusiness or HospitalBusiness => PlaceCategory.Service,
                _ when place.Business is "商务办公" or "企业服务" || place.Id == CommunityMcnId => PlaceCategory.Office,
                PlaceKind.Shop => PlaceCategory.Retail,
                _ => PlaceCategory.None
            };
        }

        public bool DistrictRoadOpen(int tier) => !City.IsLakeCity || tier <= DistrictAccessTier;
        public string DistrictAccessBlocker(Place place) => place == null ? null : DistrictAccessBlocker(DistrictTierOf(place));
        public string DistrictAccessBlocker(int tier) => !DistrictRoadOpen(tier)
            ? FirstChapterTrial ? "试玩版开放旧塔片区。" : $"{DistrictName(tier)}尚未开放。到「任务」查看主线引荐。" : null;
        public bool TryDistrictRoadStop(MapPoint from, MapPoint to, out MapPoint stop, out int tier)
        {
            stop = to; tier = 0;
            foreach (var gate in DistrictRoadGates)
                if (!DistrictRoadOpen(gate.Tier) && gate.Crosses(from,to,out stop)) { tier = gate.Tier; return true; }
            stop = to; return false;
        }
        private void NotifyDistrictRoadStop(int tier)
        {
            if (_lastDistrictGate == tier && Clock.Now.TotalMinutes-_lastDistrictGateMinute < 10) return;
            _lastDistrictGate = tier; _lastDistrictGateMinute = Clock.Now.TotalMinutes;
            if (FirstChapterTrial) { Show("试玩区域边界", "试玩范围为旧塔。返回旧塔继续经营。"); return; }
            Show("前方暂不通行", "通往" + DistrictName(tier) + "的道路尚未开放。\n完成“" + DistrictName(tier-1) + " → " + DistrictName(tier) + "”主线引荐后放行。\n请在任务界面查看主线；满足资金条件不会直接开路。");
        }
        private int BlockedDistrictOnTrip(Trip trip)
        {
            // 全片区已开放时，不必为底栏每个目的地重复扫描整条折线路线。
            bool anyClosed = false;
            foreach (var gate in DistrictRoadGates)
                if (!DistrictRoadOpen(gate.Tier)) { anyClosed = true; break; }
            if (!anyClosed) return 0;
            for(int i=1;i<trip.Points.Count;i++)
                if(TryDistrictRoadStop(trip.Points[i-1],trip.Points[i],out _,out int tier))return tier;
            return 0;
        }

        private static readonly string[] ExpoStoryChain={"expo.invitation","expo.prepare","expo.reception","expo.delivery","expo.review"};
        private static readonly string[] CapitalStoryChain = { "capital.invitation", "capital.holdings", "capital.review" };
        private static readonly string[][] DistrictNodeChains = {
            new[] { "community.intro", "community.meeting", "community.clue", "community.search", "community.trial" },
            ExpoStoryChain,
            CapitalStoryChain
        };
        public DistrictNarrativeNode CurrentDistrictNode => DistrictNarrativeCatalog.Nodes.FirstOrDefault(n => n.Id == _district.NodeId);
        public bool CommunityIntroAwaitingReply => _district.NodeId == "community.intro";
        public bool CommunityIntroCallWaiting => CommunityIntroAwaitingReply && !Flags.Contains(CommunityIntroCallShownFlag);
        public void MarkCommunityIntroCallShown()
        {
            if (CommunityIntroAwaitingReply) Flags.Add(CommunityIntroCallShownFlag);
        }

        public string DistrictInvitationStatus => DistrictInvitationText();

        public string DistrictInvitationText(Func<string, object[], string> format = null)
        {
            if (_district.PendingChapter <= 0 || CurrentDistrictNode != null) return null;
            if (_district.InvitationWaitingForWake)
                return DistrictCopy(format, "主线邀请已到期，将在醒来2小时后联系。");
            long due = _district.InvitationDueAt;
            long remaining = Math.Max(0, due - Clock.Now.TotalMinutes);
            return DistrictCopy(format, "预计第{0}天 {1}主动联系，还需{2}小时{3}分钟。",
                due / 1440 + 1, Hm((int)(due % 1440)), remaining / 60, remaining % 60);
        }

        private static string DistrictCopy(Func<string, object[], string> format, string source, params object[] values) =>
            source == null ? null : format?.Invoke(source, values) ?? (values.Length == 0 ? source : string.Format(source, values));
        private string[] ActiveDistrictChain(int chapter) => DistrictNodeChains[chapter-1];
        internal bool CommunityInvitationScheduledOrStarted =>
            _district.PendingChapter == 1 || _district.Chapter >= 1 || DistrictAccessTier >= 1;
        public bool DistrictNodeCompleted(string id) => _district.Completed.Contains(id);
        private bool ShopReadyForOperation(OwnedShop shop) => shop.Rented
            && shop.RenovationDay < Clock.Today.TotalDays && !Flags.Contains(OpeningChoicePrefix + shop.Place.Id);

        public IEnumerable<OwnedShop> OperatingStorefronts => _shops.Where(shop => ShopReadyForOperation(shop)
            && !IsDedicatedVenue(shop.Place) && !shop.Sim.NotFitted);

        public int OperatingStorefrontCount => OperatingStorefronts.Count();

        public int DistrictOperatingShops(int tier) => _shops.Count(shop => ShopReadyForOperation(shop)
            && DistrictTierOf(shop.Place) == tier
            && (IsDedicatedVenue(shop.Place) ? VenueOperation(shop.Place.Id)?.Accepting == true : !shop.Sim.NotFitted));
        public Money CommunityOwnCash => Ledger.Balance - Money.FromCents(_appLoans.Where(loan => !loan.Repaid).Sum(loan => loan.PrincipalCents));

        public string DistrictPrerequisiteBlocker(int chapter, Func<string, object[], string> format = null)
        {
            if (chapter < 1 || chapter > 3) return DistrictCopy(format, "未知阶段");
            if (FirstChapterTrial && chapter > 1) return DistrictCopy(format, "已到达试玩主线结尾");
            if (!City.IsLakeCity) return DistrictCopy(format, "主线验收需要当前青湾地图");
            if (DistrictAccessTier < chapter-1)
                return DistrictCopy(format, "请先完成上一段主线，开放{0}道路", DistrictCopy(format, DistrictName(chapter-1)));
            if (chapter==1)
            {
                int shops = DistrictOperatingShops(0);
                if (shops < DistrictNarrativeCatalog.CommunityShopMinimum)
                    return DistrictCopy(format, "旧塔已开业的门店 {0}/{1}", shops,DistrictNarrativeCatalog.CommunityShopMinimum);
                if (CommunityOwnCash < Money.FromYuan(DistrictNarrativeCatalog.CommunityCashMinimumYuan))
                    return DistrictCopy(format, "自有现金尚未达到 {0} 万元", DistrictNarrativeCatalog.CommunityCashMinimumYuan / 10_000);
                if (HasOutstandingLoans) return DistrictCopy(format, "请先结清所有贷款");
            }
            if (chapter==2)
            {
                if (DistrictOperatingShops(1)<6) return DistrictCopy(format, "桥东已开业的门店 {0}/6", DistrictOperatingShops(1));
                if (NetWorth()<Money.FromYuan(30000000)) return DistrictCopy(format, "净资产尚未达到3000万元");
                if (!_brands.Brands.Any()) return DistrictCopy(format, "请先创立自己的行业品牌");
            }
            if(chapter==3 && !_brands.Brands.Any(DistrictBrandRevenueQualified))
                return DistrictCopy(format, "需要一个品牌所属行业上个完整月营业额达到1亿元");
            return null;
        }
        public void RefreshDistrictNarrative()
        {
            if (!City.IsLakeCity || IsGameOver) return;
            if (FirstChapterTrial)
            {
                if (FirstChapterTrialCompleted || DistrictPrerequisiteBlocker(1) != null) return;
                Flags.Add(FirstChapterTrialCompletedFlag);
                Show("试玩主线已完成", $"你在旧塔开业了 {DistrictOperatingShops(0)} 家店，自有现金达到了 {Money.FromYuan(DistrictNarrativeCatalog.CommunityCashMinimumYuan)}，也已结清贷款。\n\n感谢试玩！你可以留在旧塔继续经营。");
                return;
            }
            if(CommunitySearchActive && _district.CommunityPieces==7)CompleteDistrictNode();
            if(_district.NodeId=="community.trial" && _district.MeetingNodeId!=_district.NodeId
                && CanDeliverCommunityPages && CityPersonState(CityLifeCatalog.TangWei) is CityPersonState receiver
                && string.IsNullOrEmpty(receiver.ActivityId) && string.IsNullOrEmpty(receiver.VisitId))
                BeginDistrictMeeting("community.trial");
            RefreshDistrictCommerce();
            if(CurrentDistrictNode!=null)return;
            int chapter = _district.Chapter+1;
            if (chapter > 3) return;
            if (_district.PendingChapter!=chapter)
            {
                if (DistrictPrerequisiteBlocker(chapter)!=null) return;
                _district.CommerceBrandId=_brands.Brands.Where(b=>chapter!=3||DistrictBrandRevenueQualified(b)).OrderByDescending(b=>b.Influence).FirstOrDefault()?.Id;
                _district.PendingChapter=chapter;
                _district.InvitationDueAt=Clock.Now.TotalMinutes+DistrictNarrativeCatalog.InvitationDelayDays*1440;
            }
            if (Clock.Now.TotalMinutes<_district.InvitationDueAt) return;
            if (_sleeping) { _district.InvitationWaitingForWake=true; return; }
            if (_district.InvitationWaitingForWake)
            {
                _district.InvitationWaitingForWake=false;
                _district.InvitationDueAt=Clock.Now.TotalMinutes+120;
                return;
            }
            _district.PendingChapter=0;
            _district.InvitationDueAt=0;
            _district.Chapter = chapter;
            if(chapter>1)StartDistrictCommerce();
            _district.NodeId = ActiveDistrictChain(chapter)[0];
            string sender=chapter==1?"李秀兰":chapter==2?"任帆":"沈远";
            Say(sender+"主动联系了你：“"+CurrentDistrictNode.Title+"”。");
            if (chapter > 1)
                Show(sender+"发来主线邀请",CurrentDistrictNode.Title+"\n\n打开任务界面的「主线消息」查看会面安排。");
        }
        public string DistrictMeetingContact
        {
            get
            {
                bool booked=_district.MeetingNodeId==_district.NodeId;
                switch(_district.NodeId)
                {
                    case "community.meeting": return booked?CityLifeCatalog.TangWei:"keeper_agent";
                    case "community.trial": return CityLifeCatalog.TangWei;
                    case "expo.invitation": case "expo.review": return "life_curator";
                    case "capital.invitation": case "capital.review": return "life_enterprise";
                    default: return CurrentDistrictNode?.People.FirstOrDefault();
                }
            }
        }
        public string DistrictPersonObjective(string personId)
        {
            var node=CurrentDistrictNode;if(node==null)return null;

            if(node.Id=="community.search")
            {
                for(int i=0;i<3;i++)if(CommunityLeadPerson(i)==personId && !CommunityHasClue(i))
                    return "主线 · 打听图页";
                return null;
            }
            if (DistrictCommerceGameplay || !DistrictCapitalActive && personId != DistrictMeetingContact) return null;
            if(personId!=DistrictMeetingContact&&!node.People.Contains(personId)&&!_district.MeetingPeople.Contains(personId))return null;
            if(_district.MeetingNodeId!=node.Id)return "主线 · 待约见";
            if(CityPersonState(personId)?.Route!=null)return "主线 · 正在赴约";
            if(DistrictMeetingBlocker!=null)return AtCurrentDistrictMeeting?"主线 · 等待会面条件":"主线 · 前往会面点";
            return personId==DistrictMeetingContact?"主线 · 可以确认":"主线 · 找"+(CityPerson(DistrictMeetingContact)?.Name??"联系人")+"确认";
        }

        public string DistrictNodePlaceId => CurrentDistrictNode?.PlaceId;
        public bool DistrictMeetingOutdoors => City.IsLakeCity && !CommunitySearchActive
            && (_district.Chapter == 1 || StreetServicePlace(DistrictNodePlaceId));
        public string DistrictMeetingStreetNode => DistrictMeetingOutdoors && City.HasPlace(DistrictNodePlaceId)
            ? CommunityStreetNode(City.GetPlace(DistrictNodePlaceId)) : null;
        public bool AtCurrentDistrictMeeting => CurrentDistrictNode != null
            && _district.MeetingNodeId == _district.NodeId && AtDistrictMeeting();
        public string DistrictCurrentGoal
        {
            get
            {
                var node=CurrentDistrictNode;if(node==null)return "暂无进行中的区域主线。";
                string purpose=_district.Chapter==1?"这一段要做什么：找齐三页旧街商铺图，当面交给唐蔚，获得桥东引荐。"
                    :_district.Chapter==2?"这一段要做什么：用自己的品牌参加季度展会，完成展会采购订单，并让同一品牌知名度达到100，获得林荫里引荐。"
                    :"这一段要做什么：同时持有 4 家城市上市公司各至少 20% 的股份，当面复核后获得云庭引荐。";
                string step="当前步骤："+node.Objective;
                return purpose+"\n\n"+step;
            }
        }
        public string DistrictNextAction => GetDistrictNextAction();

        private string GetDistrictNextAction(Func<string, object[], string> format = null)
        {
            string Copy(string source, params object[] values) => DistrictCopy(format, source, values);
            if (CurrentDistrictNode == null) return DistrictInvitationText(format);
            if (_district.NodeId == "capital.holdings") return GetDistrictCommerceStatus(format);
            string contact = Copy(CityPerson(DistrictMeetingContact)?.Name ?? "主线联系人");
            if (_district.MeetingNodeId != _district.NodeId)
                return Copy("当前：{0}\n联系：{1}", Copy(CurrentDistrictNode.Objective), contact);
            if (!AtCurrentDistrictMeeting)
            {
                string place = Copy(City.GetPlace(_district.MeetingPlaceId).Name);
                return Copy("前往{0}，找{1}。", Copy(DistrictMeetingOutdoors ? "{0}旁街边会面点" : "{0}门前", place), contact);
            }
            return GetDistrictMeetingBlocker(format) ?? Copy("与{0}交谈，确认“{1}”。", contact, Copy(CurrentDistrictNode.Title));
        }
        public Place DistrictPersonCurrentPlace(CityPersonState person)
        {
            if (person == null || person.Route != null || !City.HasPlace(person.LocationPlaceId)) return null;
            return City.GetPlace(person.LocationPlaceId);
        }

        public MapPoint DistrictPersonPosition(CityPersonState person) =>
            person.Route?.Position(Clock.Now.TotalMinutes + Time.FractionalMinute) ?? new MapPoint(person.X, person.Y);

        public bool GoToDistrictPerson(string id) => GoToDistrictPerson(id, false);

        public bool GoToDistrictMeetingContact()
        {
            string contact = DistrictMeetingContact;
            if (contact == null || _district.MeetingNodeId != _district.NodeId || GetDistrictMeetingWaitBlocker() != null) return false;
            return GoToDistrictPerson(contact, true);
        }

        private bool GoToDistrictPerson(string id, bool approachOnStreet)
        {
            var person = CityPersonState(id);
            if (person == null) return false;
            if (CitySamePlace(id) && (!approachOnStreet || CityPersonInside(person))) return true;
            var place = DistrictPersonCurrentPlace(person);
            if (DistrictAccessBlocker(place) is string blocked) return Fail(blocked);
            if (place != null && CityPersonInside(person))
            {
                if (CityDestinationTravelBlocker(place, out _, out _) is string travelBlocker) return Fail(travelBlocker);
                return BeginCityTravel(place.Id, enter: false);
            }

            var point = DistrictPersonPosition(person);
            string node = City.NearestNode(point.X, point.Y);
            if (!GoTo(node, point, requireUnlockedRoute: true)) return false;
            CancelCityTravel();
            return true;
        }

        public string DistrictMeetingDescription => GetDistrictMeetingDescription();

        public string GetDistrictMeetingDescription(Func<string, object[], string> format = null)
        {
            string Copy(string source, params object[] values) => DistrictCopy(format, source, values);
            if (CurrentDistrictNode == null) return Copy("暂无待处理主线消息");
            if (_district.NodeId == "community.search") return Copy("三位保管人分别交往、打听；取得对应线索后再去藏点找图页。");
            string place = City.HasPlace(DistrictNodePlaceId) ? City.GetPlace(DistrictNodePlaceId).Name : DistrictNodePlaceId;
            string site = Copy(DistrictMeetingOutdoors ? "{0}附近的街边空地" : "{0}门前", Copy(place));
            if (_district.MeetingNodeId != _district.NodeId)
                return Copy("约见地点：{0}。确认后人物沿实际道路赴约，玩家自行前往。", site);

            var now = Clock.Now;
            var waiting = _district.MeetingPeople.Where(id => CityPersonState(id)?.Route != null
                || CityPersonState(id)?.LocationPlaceId != _district.MeetingPlaceId)
                .Select(id => Copy(CityPerson(id)?.Name ?? id)).ToArray();
            return string.Join("\n",
                Copy("地点：{0}", site),
                Copy("玩家位置：{0}", Copy(AtCurrentDistrictMeeting ? "已到达" : "尚未到达，请点击前往会面点")),
                Copy("约定时间：{0}", DistrictDateTime(_district.MeetingAt, format)),
                Copy("现在时间：{0}", DistrictDateTime(now.TotalMinutes, format)),
                Copy("时间状态：{0}", now.TotalMinutes >= _district.MeetingAt
                    ? Copy("已到约定时间，可晚到，不会失约") : Copy("尚未到时间，还需{0}", DistrictMeetingWait(format))),
                Copy("参与人物：{0}", waiting.Length == 0 ? Copy("已全部到场") : Copy("{0}仍在赴约", string.Join(Copy("、"), waiting))),
                Copy("下一步：{0}", GetDistrictNextAction(format)));
        }
        public string DistrictMeetingTime => new PCShopSell.Core.Time.GameDate((int)(_district.MeetingAt/1440))
            +" "+Hm((int)(_district.MeetingAt%1440));
        private static string DistrictDateTime(long minute, Func<string, object[], string> format)
        {
            var time = new PCShopSell.Core.Time.GameTimestamp(minute);
            return DistrictCopy(format, "第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day, Hm(time.MinuteOfDay));
        }

        private string DistrictMeetingWait(Func<string, object[], string> format)
        {
            long minutes = Math.Max(0, _district.MeetingAt - Clock.Now.TotalMinutes);
            return minutes >= 60 ? DistrictCopy(format, "{0}小时{1}分钟", minutes / 60, minutes % 60)
                : DistrictCopy(format, "{0}分钟", minutes % 60);
        }
        public string DistrictNodeTerms
        {
            get
            {
                switch(_district.NodeId)
                {
                    case "expo.invitation": return "每季度一届、连续4天；在品牌页选择摊位，每种展品100件，邀请本品牌签约代言人。费用以报名页报价为准，展前7天截止。";
                    case "expo.review": return "认可接任务前的历史成绩：同一品牌曾达成知名度100并完成真实展会采购订单后，只需当面确认，无需再参展。";
                    case "capital.invitation": return "在股市挑选四家城市上市公司，各持股至少 20%。";
                    case "capital.review": return "在约定的时间到场，确认仍持有四家城市上市公司各至少 20% 的股份。";
                    case "community.meeting": return "唐蔚筹备街区介绍会，需要找回搬家时寄存的旧街手绘商铺图。先接受寻物委托，再向李秀兰问清箱子去向。没有营业额或交钱要求。";
                    case "community.clue": return "到旧塔街居民住宅附近的街边空地约见李秀兰，问清三页图的保管人。之后分别交往、打听具体藏点。";
                    case "community.search": return "和李秀兰散步一次、和林远航吃一次饭、陪周维成去青湾旧物市场挑一件旧物送给他。可以用通讯录约时间。找齐三页后交给唐蔚。";
                    case "community.trial": return "把收集到的图页交给唐蔚。她会到安居房产·旧塔店旁的街边会面点，无需进入中介。交付后开放通往桥东的道路。";
                    default: return "完成实际会面后推进；打开消息或目录不会完成任务。";
                }
            }
        }
        private bool AtDistrictMeeting()
        {
            if(string.IsNullOrEmpty(_district.MeetingPlaceId)||!City.HasPlace(_district.MeetingPlaceId)||Trip!=null)return false;
            var place=City.GetPlace(_district.MeetingPlaceId);
            if (DistrictMeetingStreetNode is string node)
            {
                if(CurrentPlace!=null)return false;
                var anchor=City.ViewPosition(node);
                if(DistanceCity(PlayerPosition,anchor)<=4)return true;
                // Participants stand in a small circle around the anchor; speaking beside one counts as arrival.
                return _district.MeetingPeople.Any(id=>
                {
                    var person=CityPersonState(id);
                    return person!=null&&person.Route==null&&person.LocationPlaceId==_district.MeetingPlaceId
                        &&DistanceCity(new MapPoint(person.X,person.Y),anchor)<=4&&CitySamePlace(id);
                });
            }
            return CurrentPlace==place || CurrentPlace==null && DistanceCity(PlayerPosition,StandOf(place))<=5;
        }
        public string DistrictMeetingBlocker => GetDistrictMeetingBlocker();

        public string GetDistrictMeetingBlocker(Func<string, object[], string> format = null)
        {
            string Copy(string source, params object[] values) => DistrictCopy(format, source, values);
            if (IsGameOver || IsWorking || CityActivityExclusive) return Copy("请先结束当前工作或活动");
            if (CurrentDistrictNode == null) return Copy("暂无主线");
            if (_district.NodeId == "capital.holdings") return GetCapitalStakeBlocker(format);
            if (_district.NodeId == "capital.review" && GetCapitalStakeBlocker(format) is string capitalBlocker) return capitalBlocker;
            if (DistrictCommerceGameplay) return Copy(DistrictCommerceBlocker);
            if (_district.MeetingNodeId != _district.NodeId) return Copy("请先在任务界面确认约见");
            if (!AtDistrictMeeting())
            {
                string place = Copy(City.GetPlace(_district.MeetingPlaceId).Name);
                return Copy("请自行前往{0}", Copy(DistrictMeetingOutdoors ? "{0}附近的街边会面点" : "{0}门前", place));
            }
            return GetDistrictMeetingWaitBlocker(format);
        }

        public string GetDistrictMeetingWaitBlocker(Func<string, object[], string> format = null)
        {
            string Copy(string source, params object[] values) => DistrictCopy(format, source, values);
            if (Clock.Now.TotalMinutes < _district.MeetingAt)
                return Copy("约定 {0}，还需等待{1}。关闭窗口后时间才会继续。", DistrictDateTime(_district.MeetingAt, format), DistrictMeetingWait(format));
            if (_district.MeetingPeople.Any(id => CityPersonState(id)?.Route != null || CityPersonState(id)?.LocationPlaceId != _district.MeetingPlaceId))
                return Copy("同行人物仍在赴约，请关闭窗口等待");
            if (DistrictMeetingStreetNode is string streetNode)
            {
                var meetingPoint = City.ViewPosition(streetNode);
                if (_district.MeetingPeople.Any(id =>
                {
                    var person = CityPersonState(id);
                    return person == null || DistanceCity(new MapPoint(person.X, person.Y), meetingPoint) > 4;
                })) return Copy("人物正在前往街边会面点，请关闭窗口等待");
            }
            return null;
        }
        public bool BeginDistrictMeeting(string nodeId, string choice = null)
        {
            var node=CurrentDistrictNode;
            if(node==null||node.Id!=nodeId)return false;
            if (nodeId == "capital.holdings") return Fail(GetCapitalStakeBlocker() ?? "查看大股东进度");
            if (nodeId == "capital.review" && GetCapitalStakeBlocker() is string capitalBlocker) return Fail(capitalBlocker);
            if(DistrictCommerceGameplay)return Fail("这一阶段直接完成品牌经营任务，无需另约会面");
            if(nodeId=="community.search")return Fail("请分别向三位保管人打听，取得线索后前往各自藏点按 F 调查。");
            if(nodeId=="community.trial" && !CanDeliverCommunityPages)return Fail("请先找回旧街手绘商铺图。");
            if(node.Choices.Length>0 && !node.Choices.Any(c=>c.Id==choice))return Fail("请选择一种处理方式。");
            if(choice=="later")return true;
            if(_district.MeetingNodeId==nodeId)return true;
            if(nodeId=="community.intro")
            {
                Meet("keeper_agent", 0);
                RememberDistrictChoice(nodeId,choice); CompleteDistrictNode();
                return true;
            }
            string placeId=DistrictNodePlaceId;
            if(!City.HasPlace(placeId)||DistrictAccessBlocker(City.GetPlace(placeId))!=null)return Fail("会面地点尚未开放。");
            var people=node.People.Where(id=>CityPersonState(id)!=null).ToArray();
            if(people.Length==0)return Fail("未找到会面人物。");
            // Reserve everyone together only after all routes and concurrent commitments validate.
            var routes=new Dictionary<string,CityRoute>();
            foreach(string id in people)
            {
                var person=CityPersonState(id);
                if(!string.IsNullOrEmpty(person.ActivityId)||!string.IsNullOrEmpty(person.VisitId)||Employees.Any(e=>PersonIdOf(e.Person)==id))
                    return Fail((CityPerson(id)?.Name??id)+"正在活动或任职，请结束安排后再约。");
                var route=PlanCityRouteToNode(person,placeId,Clock.Now.TotalMinutes,DistrictMeetingStreetNode);
                if(route==null)return Fail("人物暂时无法到达约见地点。");
                routes[id]=route;
            }
            _district.MeetingNodeId=nodeId; _district.MeetingPlaceId=placeId; _district.MeetingPeople=people;
            _district.MeetingAt=Math.Max(Clock.Now.TotalMinutes+10,routes.Values.Max(r=>r.ArriveMinute)+5);
            RememberDistrictChoice(nodeId,choice);
            foreach(var entry in routes)
            {
                var person=CityPersonState(entry.Key);
                person.Route=entry.Value;person.LocationPlaceId=null;person.Task=CityPersonTask.Travelling;person.TaskLabel="赴主线会面";
                if (nodeId != "expo.review" || entry.Key != LuZhi) Meet(entry.Key,0);
            }
            Say(DistrictMeetingDescription); return true;
        }
        private void RememberDistrictChoice(string id,string choice)
        {
            _district.Choices=_district.Choices.Where(x=>!x.StartsWith(id+":",StringComparison.Ordinal)).Concat(new[]{id+":"+(choice??"confirm")}).ToArray();
        }
        private bool TickDistrictMeetingPerson(CityPersonState person,long now)
        {
            if(_district.MeetingNodeId!=_district.NodeId || !_district.MeetingPeople.Contains(person.PersonId))return false;
            if(person.LocationPlaceId!=_district.MeetingPlaceId)
            {
                person.Route=PlanCityRouteToNode(person,_district.MeetingPlaceId,now,DistrictMeetingStreetNode);person.LocationPlaceId=null;
                person.Task=CityPersonTask.Travelling;
            }
            else
            {
                // Existing appointments keep their time and participants after an older save is loaded.
                if (DistrictMeetingStreetNode is string node)
                {
                    var point = City.ViewPosition(node);
                    person.X = point.X;
                    person.Y = point.Y;
                }
                person.Task = CityPersonTask.Waiting;
            }
            person.TaskLabel="主线会面："+CurrentDistrictNode?.Title;return true;
        }
        private void TickDistrictNarrative(long from,long now) => RefreshDistrictNarrative();
        public bool ActDistrictNode(string id)
        {
            if(CurrentDistrictNode==null||CurrentDistrictNode.Id!=id)return false;
            string why=DistrictMeetingBlocker;if(why!=null)return Fail(why);
            if(DistrictCommerceActive&&DistrictCommerceBlocker!=null)return Fail(DistrictCommerceBlocker);
            if (id == "capital.review" && !DistrictNodeCompleted("capital.holdings"))
                _district.Completed = _district.Completed.Append("capital.holdings").ToArray();
            if(id=="community.meeting")AcceptCommunitySearch();
            if (id == "community.clue") RegisterCommunityLeadContacts();
            if(id=="community.search")return Fail("请在藏箱旁按 F 调查，再当面交付图页。");
            if(id=="community.trial")
            {
                if(!CanDeliverCommunityPages)return Fail("还没有找到全部三页图，无法交付。");
                _district.CommunityPieces=0;_district.CommunityMapDelivered=true;
            }
            CompleteDistrictNode();RefreshDistrictCommerce();return true;
        }
        private void CompleteDistrictNode()
        {
            var node=CurrentDistrictNode;if(node==null||DistrictNodeCompleted(node.Id))return;
            _district.Completed=_district.Completed.Concat(new[]{node.Id}).ToArray();
            CreditQuestReward(node.Id, node.Title);
            foreach(var id in _district.MeetingPeople)RememberSocial(id,node.Title+"："+node.Result);
            if(node.Id=="community.trial" && !FirstChapterTrial)GrantDistrictAccess(1);
            if(node.Id=="expo.review")
            {
                if (_district.MeetingPeople.Contains(LuZhi)) BeginLuPersonalStory();
                GrantDistrictAccess(2);
            }
            if(node.Id=="capital.review")GrantDistrictAccess(3);
            ClearDistrictMeeting();
            var chain=ActiveDistrictChain(_district.Chapter);int index=Array.IndexOf(chain,node.Id)+1;
            _district.NodeId=index<chain.Length?chain[index]:null;
            Say($"主线完成「{node.Title}」，奖励现金 {Quests.CompletionCashReward}。"
                + (CurrentDistrictNode == null ? "" : $"下一条消息「{CurrentDistrictNode.Title}」。"));
        }
        private void ClearDistrictMeeting()
        {
            _district.MeetingPeople = Array.Empty<string>();
            _district.MeetingPlaceId = _district.MeetingNodeId = null;
            _district.MeetingAt = 0;
        }

        private void GrantDistrictAccess(int tier)
        {
            if (tier <= _district.UnlockedTier) return;
            _district.UnlockedTier = tier;
            if (DistrictUnlocked != null) DistrictUnlocked.Invoke(tier);
            else Show("道路已开放", "你完成了引荐与合作，通往"+DistrictName(tier)+"的道路已经放行。");
            if (tier == 2 && Flags.Add("district:introduced-lu"))
            {
                IntroduceCityPerson("life_curator", LuZhi);
                Say("陆栀在林荫里片区的纸风车原创工作室，有空可以去找她聊聊。");
            }
        }

        public string DebugDistrictAcceptanceBlocker(int chapter)
        {
            if(chapter<1||chapter>3||!City.IsLakeCity)return "需要青湾地图";
            if(IsGameOver||IsWorking||_sleeping||Racing||CityActivityExclusive||PendingEvent!=null)
                return "请先结束当前活动或处理事件";
            if(DistrictAccessTier>=chapter || _district.Chapter>chapter)return "该段主线已完成";
            return null;
        }
        public bool DebugEnterDistrictAcceptance(int chapter)
        {
#if UNITY_EDITOR
            string why=DebugDistrictAcceptanceBlocker(chapter);if(why!=null)return Fail(why);
            int tier=chapter-1, count=chapter==1?5:chapter==2?6:1;
            int available=RentableUnits().Count(p=>DistrictTierOf(p)==tier
                && ShopAt(p)==null && PropertyAt(p.Id)==null && VentureAt(p.Id)==null);
            if(DistrictOperatingShops(tier)+available<count)return Fail("没有足够的可用铺位生成验收门店，未修改进度。");
            if(_district.Chapter<chapter || CurrentDistrictNode==null && DistrictAccessTier<chapter)
            {
                // Acceptance shortcuts complete earlier chapters only; the chosen chapter remains playable.
                var completed=new HashSet<string>(_district.Completed);
                for(int previous=1;previous<chapter;previous++)
                {
                    foreach(string id in DistrictNodeChains[previous-1])completed.Add(id);
                }
                _district.Completed=completed.ToArray();
                _district.UnlockedTier=Math.Max(_district.UnlockedTier,tier);
                _district.Chapter=tier;
                _district.NodeId=null;
                _district.MeetingPeople=Array.Empty<string>();
                _district.MeetingNodeId=null;_district.MeetingPlaceId=null;_district.MeetingAt=0;
                _district.PendingChapter=0;_district.InvitationDueAt=0;_district.InvitationWaitingForWake=false;
                _district.CommerceBrandId=null;
                if(chapter>1)
                {
                    _district.CommunityMapQuest=true;_district.CommunityPieces=7;
                    _district.CommunityMapDelivered=true;
                }
            }
            if(!DebugPrepareDistrictPrerequisites(chapter))return false;
            if(CurrentDistrictNode==null)
            {
                // No three-day wait in acceptance; keep the normal invitation and response flow.
                if(Brand(_district.CommerceBrandId)==null)StartDistrictCommerce();
                _district.PendingChapter=chapter;
                _district.InvitationDueAt=Clock.Now.TotalMinutes;
                _district.InvitationWaitingForWake=false;
                RefreshDistrictNarrative();
            }
            Say("已进入“"+DistrictName(tier)+" → "+DistrictName(chapter)+"”验收。此前主线与道路已开放，请在任务界面回复当前主线邀请；重复进入保留本段进度。");
            return true;
#else
            return false;
#endif
        }
        public string DebugDistrictPrerequisitesBlocker(int chapter)
        {
            if(chapter<1||chapter>3||!City.IsLakeCity)return "需要青湾地图";
            if(DistrictAccessTier<chapter-1)return "先完成上一段主线";
            if(DistrictAccessTier>=chapter || _district.Chapter>chapter)return "该段主线已完成";
            return null;
        }
        public bool DebugPrepareDistrictPrerequisites(int chapter)
        {
#if UNITY_EDITOR
            string why=DebugDistrictPrerequisitesBlocker(chapter);if(why!=null)return Fail(why);
            // Actual shops/cash, not a counterfeit shop-count displayed only in the quest window.
            int tier=chapter-1, count=chapter==1?5:chapter==2?6:1;
            var candidates=RentableUnits().Where(p=>DistrictTierOf(p)==tier
                && ShopAt(p)==null && PropertyAt(p.Id)==null && VentureAt(p.Id)==null)
                .OrderByDescending(p=>p==MainShop.Place).ToArray();
            if(DistrictOperatingShops(tier)+candidates.Length<count)return Fail("没有足够的可用铺位生成验收门店，未修改条件。");
            var previous=_focus;
            try
            {
                foreach(var place in candidates)
                {
                    if(DistrictOperatingShops(tier)>=count)break;
                    if(!MainShop.Rented && place==MainShop.Place)MoveInto(place,ShopRentQuote(place),Money.Zero);
                    else OpenNewShop(place,ShopRentQuote(place),Money.Zero);
                    SetOpeningShopKind("computer");
                    FitStarterShop();
                    PlayerShop.Stock.ForceAdd(PartCatalog.Get("cpu0"),8);
                    PlayerShop.Stock.ForceAdd(PartCatalog.Get("gpu0"),8);
                    CurrentShop.RenovationDay=-1;
                    Flags.Remove(OpeningChoicePrefix+place.Id);
                    UpdateShopFit();
                }
            }
            finally{SetFocus(previous);}
            if (chapter == 1)
            {
                long gap = Money.FromYuan(DistrictNarrativeCatalog.CommunityCashMinimumYuan).Cents - CommunityOwnCash.Cents;
                if (gap > 0) DebugAddCash((gap + 99) / 100);
            }
            if(chapter==2)
            {
                long gap=3000000000L-NetWorth().Cents;if(gap>0)DebugAddCash((gap+99)/100);
            }
            if(chapter==3)
            {
                if(Ledger.Balance<Money.FromYuan(100000))DebugAddCash((10000000-Ledger.Balance.Cents+99)/100);
            }
            if(chapter>1)
            {
                var shops=MyShops.Where(shop=>shop.RetailKind=="computer"&&!shop.Sim.NotFitted).ToArray();
                var brand=_brands.Brands.FirstOrDefault(b=>b.Kind=="computer");
                if(brand==null)
                {
                    brand=new BrandRecord{Id="acceptance-mainline",Name="主线验收科技",Kind="computer",Position="value",Founded=BrandDay};
                    _brands.Brands=_brands.Brands.Concat(new[]{brand}).ToArray();
                }
                brand.ShopIds=brand.ShopIds.Union(shops.Select(shop=>shop.Place.Id)).ToArray();
                foreach(var shop in shops)foreach(string id in new[]{"cpu0","gpu0","ram0"})
                {
                    var part=PartCatalog.Get(id);shop.Sim.Stock.ForceAdd(part,Math.Max(0,150-shop.Sim.Stock.Count(part)));
                }
                if(chapter==3)brand.Influence=Math.Max(100,brand.Influence);
                if(CurrentDistrictNode==null)
                {
                    _district.CommerceBrandId=brand.Id;
                    // Explicit editor fixture skips only the entry gate; no invented sales or fulfilled orders.
                    if(_district.PendingChapter!=chapter){_district.PendingChapter=chapter;_district.InvitationDueAt=Clock.Now.TotalMinutes+DistrictNarrativeCatalog.InvitationDelayDays*1440;}
                }
                RefreshBrandTraffic();
            }
            SetSmartphone(true);RefreshDistrictNarrative();
            Say("已准备第"+chapter+"段前置条件。首次达标3个游戏日后，对方会主动发来邀请；重复点击不会重置等待时间。道路仍需完成剧情后开放。");return true;
#else
            return false;
#endif
        }
        private void LoadDistrictProgress(SaveData data)
        {
            _district=data.districtProgress?.Copy()??new DistrictProgress();
            MigrateLegacyCapitalMainline();
            if (FirstChapterTrial)
            {
                // Earlier trial saves could start the introduction only after meeting the same business goals.
                if (_district.PendingChapter == 1 || _district.Chapter >= 1)
                    Flags.Add(FirstChapterTrialCompletedFlag);
                _district = new DistrictProgress();
                return;
            }
            _district.UnlockedTier=Math.Max(0,Math.Min(3,_district.UnlockedTier));
            if (data.districtProgress == null || _district.Version < 2 || _district.FogSeenTier < 0)
                _district.FogSeenTier = _district.UnlockedTier;
            else _district.FogSeenTier = Math.Min(_district.FogSeenTier, _district.UnlockedTier);
            _district.Version = 2;
            _district.Chapter=Math.Max(0,Math.Min(3,_district.Chapter));
            if(CurrentDistrictNode==null)
            {
                if(!string.IsNullOrEmpty(_district.NodeId)){_district.Chapter=_district.UnlockedTier;_district.PendingChapter=0;_district.InvitationDueAt=0;}
                _district.NodeId=null;_district.MeetingPeople=Array.Empty<string>();_district.MeetingNodeId=null;
            }
            _district.Completed=_district.Completed.Where(id=>DistrictNarrativeCatalog.Nodes.Any(n=>n.Id==id)).ToArray();
            if (_district.NodeId == "community.meeting") Meet("keeper_agent", 0);
            if (CommunitySearchActive) RegisterCommunityLeadContacts();
            // Legacy saves keep assets and location. Returning through a checkpoint is always allowed.
        }
    }
}
