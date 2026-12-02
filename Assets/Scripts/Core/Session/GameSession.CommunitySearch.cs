using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public const int CommunityLeadRelation = 30;
        public bool CommunitySearchActive => _district.NodeId=="community.search";
        public static string CommunityLeadPerson(int index) => new[]{"landlady","lin","zhou"}[index];
        public static string CommunityLeadActivity(int index) => new[]{"hike","dinner","oldmarket_visit"}[index];
        public static string CommunityLeadVenue(int index) => new[]{"life_hike","life_restaurant",OldMarketVenueId}[index];
        private const string CommunityMarketGift = "community-market-gift";
        private const string LakesideSuburbanParkNode = "lake_gap1_14";
        public bool IsCommunityLeadInvitation(string definitionId, string personId) => CommunitySearchActive
            && Enumerable.Range(0, 3).Any(i => !CommunityHasOuting(i)
                && CommunityLeadPerson(i) == personId && CommunityLeadActivity(i) == definitionId);
        public static bool IsCommunityMarketOuting(CityActivity activity) => IsOldMarketVisit(activity)
            && activity.SourceId?.StartsWith("community-lead:", StringComparison.Ordinal) == true;
        public static bool IsCommunityLeadDinner(CityActivity activity) => activity?.DefinitionId == "dinner"
            && activity.SourceId?.StartsWith("community-lead:", StringComparison.Ordinal) == true;
        public CityActivity CommunityLeadAppointment(int index) => _cityActivities.FirstOrDefault(a => a.Active
            && a.VenueId == CommunityLeadVenue(index) && CityActivityService(a)?.Id == CommunityLeadActivity(index)
            && a.Participants.Any(p => p.PersonId == CommunityLeadPerson(index)));

        public static bool CommunityMarketGiftDelivered(CityActivity activity) =>
            activity?.Choices.Contains(CommunityMarketGift) == true;

        private static void RecordCommunityMarketGift(CityActivity activity, string personId)
        {
            if (IsCommunityMarketOuting(activity) && personId == CommunityLeadPerson(2) && !CommunityMarketGiftDelivered(activity))
                activity.Choices = activity.Choices.Append(CommunityMarketGift).ToArray();
        }
        public static string CommunityBoxPlace(int index) => new[]{"life_hike","life_court","metro_b"}[index];
        public static string CommunityBoxName(int index) => new[]{"绿绳旧居资料箱","蓝绳街铺资料箱","红绳市场资料箱"}[index];
        public static string CommunityPieceName(int index) => new[]{"旧居街图页","商业街图页","批发市场图页"}[index];
        public static string CommunityLeadHint(int index) => new[]{
            "我把旧塔街那一页放进绿绳箱了，就在旧塔小公园附近的街边空地。",
            "兴业街那一页在蓝绳箱里，我托人放在旧塔点球场旁边的空地了。还记得小时候一起打球吗？图上画着球场附近的老铺子。",
            "市场那一页在红绳箱里，我已经送到批发市场站附近的街边空地。纸上有那座旧水塔。"}[index];
        public bool CommunityHasClue(int index) => index>=0&&index<3&&(_district.CommunityClues&(1<<index))!=0;
        public bool CommunityHasPiece(int index) => index>=0&&index<3&&(_district.CommunityPieces&(1<<index))!=0;
        public bool CommunityHasOuting(int index) => index>=0&&index<3&&(_district.CommunityOutings&(1<<index))!=0;
        public bool CommunityBoxAvailable(int index) => CommunitySearchActive&&CommunityHasClue(index)&&!CommunityHasPiece(index);
#if UNITY_EDITOR
        public string DebugCommunityConditionsBlocker => !CommunitySearchActive
            ? "请先接受陈启明的寻物委托，并完成李秀兰对三位保管人的介绍。" : null;
        public bool DebugPrepareCommunityConditions()
        {
            string why=DebugCommunityConditionsBlocker;if(why!=null)return Fail(why);
            for(int i=0;i<3;i++)Meet(CommunityLeadPerson(i),CommunityLeadRelation);
            // Explicit acceptance fixture: satisfy quest evidence without inventing activity history.
            _district.CommunityOutings|=7;
            SetSmartphone(true);
            Say("已补齐李秀兰、林远航、周维成的好感与娱乐条件，并加入通讯录。请在主线消息中分别找他们打听，再去找箱子、拼图和交付。");
            return true;
        }
#endif
        private void AcceptCommunitySearch()
        {
            _district.CommunityMapQuest=true;_district.CommunitySearchVersion=2;
            _district.CommunityAcceptedAt=Clock.Now.TotalMinutes;
        }
        private void RegisterCommunityLeadContacts()
        {
            if (!Flags.Add("community:lead-contacts")) return;
            for (int i = 0; i < 3; i++) Meet(CommunityLeadPerson(i), 0);
        }
        private void RecordCommunityOuting(CityActivity activity)
        {
            if(!_district.CommunityMapQuest||_district.CommunitySearchVersion!=2||_district.CommunityMapDelivered
                ||activity.State!=CityActivityPhase.Completed||!activity.RewardApplied||!activity.EntryPaid
                ||activity.ActualStart<_district.CommunityAcceptedAt)return;
            for(int i=0;i<3;i++)
                if(CityActivityService(activity)?.Id==CommunityLeadActivity(i)&&activity.VenueId==CommunityLeadVenue(i)
                    &&activity.Participants.Any(p=>p.PersonId==CommunityLeadPerson(i))
                    && (i != 2 || CommunityMarketGiftDelivered(activity)))
                {
                    _district.CommunityOutings|=1<<i;
                    if(CommunitySearchActive && !CommunityHasClue(i))
                    {
                        _district.CommunityClues|=1<<i;
                        activity.CommunityClueMask|=1<<i;
                        RememberSocial(CommunityLeadPerson(i),"活动结束时告诉了你旧街图页的藏箱线索。");
                    }
                }
        }
        public int PendingCommunityActivityClue(string activityId) => CommunityActivityClue(activityId, markShown: false);

        public int TakeCommunityActivityClue(string activityId) => CommunityActivityClue(activityId, markShown: true);

        private int CommunityActivityClue(string activityId, bool markShown)
        {
            var activity=_cityActivities.FirstOrDefault(a=>a.Id==activityId);
            if(activity==null)return -1;
            // Also allow an existing completed settlement to reveal its eligible clue.
            RecordCommunityOuting(activity);
            for(int i=0;i<3;i++)
                if((activity.CommunityClueMask&(1<<i))!=0&&(activity.CommunityClueShownMask&(1<<i))==0)
                {
                    if (markShown) activity.CommunityClueShownMask|=1<<i;
                    return i;
                }
            return -1;
        }
        public CityActivity CommunityLeadCompletedActivity(int index) => _cityActivities.LastOrDefault(a=>
            a.State==CityActivityPhase.Completed&&a.RewardApplied&&a.EntryPaid&&a.ActualStart>=_district.CommunityAcceptedAt
            &&a.VenueId==CommunityLeadVenue(index)&&CityActivityService(a)?.Id==CommunityLeadActivity(index)
            &&a.Participants.Any(p=>p.PersonId==CommunityLeadPerson(index))
            && (index != 2 || CommunityMarketGiftDelivered(a)));
        public string CommunityLeadStatus(int index, Func<string, object[], string> format = null)
        {
            if(CommunityHasPiece(index))return DistrictCopy(format,"已找到：{0}",DistrictCopy(format, CommunityPieceName(index)));
            if(CommunityHasClue(index))return DistrictCopy(format,"线索：{0}",DistrictCopy(format, CommunityLeadHint(index)));
            if (CommunityHasOuting(index)) return DistrictCopy(format,"联系对方打听图页线索。");
            return index == 2 ? DistrictCopy(format,"约周维成去青湾旧物市场，淘到一件旧物后送给他。")
                : DistrictCopy(format,"一起完成一次{0}，结束后对方会告诉你藏箱线索。",
                    DistrictCopy(format,CityLifeCatalog.Activity(CommunityLeadActivity(index)).Name));
        }
        public string AskCommunityLead(int index,bool remote=false)
        {
            if(index<0||index>2||!CommunitySearchActive)return "请先接受委托，向李秀兰问清三位保管人。";
            string id=CommunityLeadPerson(index);
            string blocker = remote ? RemoteConversationBlocker(id) : CitySamePlace(id) ? null : "请联系这位保管人。";
            if(blocker!=null)return blocker;
            if(CommunityHasClue(index))return CommunityLeadHint(index);
            if(!CommunityHasOuting(index)) return CommunityLeadStatus(index);
            _district.CommunityClues|=1<<index;
            RememberSocial(id,"交代了旧街图页的藏箱线索。");
            return CommunityLeadHint(index)+"\n已记录线索，对应资料箱现在可以现场调查。";
        }
        private readonly Dictionary<string, string> _communityStreetNodes = new Dictionary<string, string>();
        private readonly Dictionary<(int x, int y), List<MapPoint>> _communityDoorCells = new();
        private int _communityDoorCount = -1, _communityMapRevision = -1;

        private string CommunityStreetNode(Place landmark)
        {
            const double clearance = EnterRadius + 6;
            (int x, int y) Cell(MapPoint p) => ((int)Math.Floor(p.X / clearance), (int)Math.Floor(p.Y / clearance));
            if (_communityDoorCount != City.Places.Count || _communityMapRevision != City.Map.Revision)
            {
                _communityStreetNodes.Clear();
                _communityDoorCells.Clear();
                foreach (var place in City.Places)
                {
                    var door = DoorOf(place);
                    var key = Cell(door);
                    if (!_communityDoorCells.TryGetValue(key, out var doors))
                        _communityDoorCells[key] = doors = new List<MapPoint>();
                    doors.Add(door);
                }
                _communityDoorCount = City.Places.Count;
                _communityMapRevision = City.Map.Revision;
            }
            if (_communityStreetNodes.TryGetValue(landmark.Id, out var nodeId)) return nodeId;
            var origin = City.ViewPosition(landmark.NodeId);
            bool Clear(MapPoint point)
            {
                var cell = Cell(point);
                for (int x = cell.x - 1; x <= cell.x + 1; x++)
                    for (int y = cell.y - 1; y <= cell.y + 1; y++)
                        if (_communityDoorCells.TryGetValue((x, y), out var doors))
                            foreach (var door in doors)
                                if (DistanceCity(point, door) < clearance) return false;
                return true;
            }
            // Leave room for the interaction radius and for a player approaching from either side.
            nodeId = City.Map.Nodes.OrderBy(node => DistanceCity(City.ViewPosition(node.Id), origin))
                .First(node => Clear(City.ViewPosition(node.Id))).Id;
            _communityStreetNodes[landmark.Id] = nodeId;
            return nodeId;
        }

        public string CommunityBoxNode(int index) => CommunityStreetNode(City.GetPlace(CommunityBoxPlace(index)));
        public MapPoint CommunityBoxPosition(int index)
        {
            var road = City.ViewPosition(CommunityBoxNode(index));
            if (index != 0) return road;
            var park = City.GetPlace(CommunityBoxPlace(index));
            if (park.NodeId != LakesideSuburbanParkNode) return road;

            var entrance = DoorOf(park);
            double dx = entrance.X - road.X, dy = entrance.Y - road.Y;
            double length = DistanceCity(road, entrance);
            if (length < .1) return road;
            const double fractionAlongPath = .52, sideOffset = 1.15;
            return new MapPoint(road.X + dx * fractionAlongPath - dy / length * sideOffset,
                road.Y + dy * fractionAlongPath + dx / length * sideOffset);
        }

        public bool GoToCommunityBox(int index)
        {
            if (!CommunityBoxAvailable(index) || !GoTo(CommunityBoxNode(index), CommunityBoxPosition(index), requireUnlockedRoute: true))
                return false;
            CancelCityTravel();
            return true;
        }
        public int NearbyCommunityBox
        {
            get
            {
                if(!CommunitySearchActive||CurrentPlace!=null||Trip!=null||IsWorking||CityActivityExclusive||IsGameOver)return -1;
                int best=-1;double distance=2.2;
                for(int i=0;i<3;i++)
                {
                    if(!CommunityBoxAvailable(i))continue;
                    double d=DistanceCity(PlayerPosition,CommunityBoxPosition(i));
                    if(d<distance){distance=d;best=i;}
                }
                return best;
            }
        }
        public bool SearchCommunityBox(int index)
        {
            if(index<0||index>2||NearbyCommunityBox!=index)return Fail("请先向对应保管人取得线索，再到藏点走近纸箱调查。");
            _district.CommunityBoxesInspected|=1<<index;_district.CommunityPieces|=1<<index;
            RefreshDistrictNarrative();
            Show("找到图页", "已获得任务物品："+CommunityPieceName(index)+"。\n"+(_district.CommunityPieces==7?
                "三页已经找齐。唐蔚会到安居房产·旧塔店旁收取图页，请在主线查看约见。":"其他图页可按任意顺序寻找。"));
            return true;
        }
        private bool CanDeliverCommunityPages => !_district.CommunityMapDelivered
            && _district.CommunityPieces==7;
    }
}
