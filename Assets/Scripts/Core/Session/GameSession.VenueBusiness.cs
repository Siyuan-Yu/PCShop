using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class VenueCustomer
    {
        public string PersonId, ReservationId;
        public long Started=-1, Until, PriceCents;
        public VenueCustomer Copy()=>(VenueCustomer)MemberwiseClone();
    }
    [Serializable] public sealed class VenueBusiness
    {
        public string PlaceId;
        public bool Accepting;
        public int Open=540, Close=1260, Day, Customers, MaintenanceDay;
        public long PriceCents=3000, RevenueCents, TotalRevenueCents, LastPulse=-1;
        public VenueCustomer[] CustomersHere=Array.Empty<VenueCustomer>();
        public int[] PachinkoPayouts = { 7, 7, 7 };
        public long PachinkoPaidCents;
        public VenueBusiness Copy(){var copy=(VenueBusiness)MemberwiseClone();copy.CustomersHere=CustomersHere.Select(c=>c.Copy()).ToArray();copy.PachinkoPayouts=PachinkoPayouts?.ToArray();return copy;}
    }
    public sealed partial class SaveData { public VenueBusiness[] venueBusinesses; }
    public sealed partial class GameSession
    {
        private readonly Dictionary<string,VenueBusiness> _venueBusinesses=new Dictionary<string,VenueBusiness>();
        public bool IsDedicatedVenue(Place p)=>(p?.Business??"").StartsWith("venue_",StringComparison.Ordinal);
        public bool IsOwnedVenue(Place p)=>IsDedicatedVenue(p)&&ShopAt(p)!=null;

        private bool UsesNpcVenueRoster(Place place) => place != null && !IsOwnedVenue(place)
            && (place.Id == CityLifeCatalog.FiveAsideVenueId || !CityLifeCatalog.IsFiveAsideVenue(place.Id))
            && (place.Id == FishingVenueId || place.Business is "venue_restaurant" or "venue_bar" or "venue_ktv"
                or "venue_court" or "venue_golf" or "venue_expo" or "venue_oldmarket" or "venue_ferris" or "venue_amusement"
                || CityLifeCatalog.LeisureAt(place.Id) != LeisureGame.None);

        public bool IsOnDutyVenueNpc(Place place, CityPersonState person) => place != null && person?.Task == CityPersonTask.Working
            && person.WorkPlaceId == place.Id && person.LocationPlaceId == place.Id && person.Route == null
            && string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId)
            && AuthoredCityWorkAt(person, Clock.Now.TotalMinutes);

        private bool VenueHasNpcOnDuty(Place place) => place.Business == "venue_bar" ? BartenderAt(place) != null
            : PeopleInPlace(place.Id).Any(person => IsOnDutyVenueNpc(place, person));

        // 到场并正在等候这次预约的主持人，可以提供本场服务。
        // 预约服务和常规值班独立，同场的其他服务仍需要值班人员。
        private bool AppointmentServiceHostPresent(Place place, CityActivity activity)
        {
            int number=OnsiteNumber(activity?.DefinitionId);
            bool audio=activity?.DefinitionId=="social_49";
            // The same instructor can also lead a booked practice session for two.
            bool practice = place?.Id == CityLifeCatalog.GolfVenueId && VenueSport(activity) == "golf"
                && activity.Participants.Length == 1 && CityPersonState("life_golfer")?.WorkPlaceId == place.Id;
            if (activity==null || !activity.Active || activity.VenueId!=place?.Id || !audio && !practice && number is not (54 or 57)) return false;
            string instructor=audio?"resident_fuzhi":number==54?"life_coach":"life_golfer";
            var person=CityPersonState(instructor);
            return activity.Participants.Any(p=>p.PersonId==instructor && p.Phase is CityParticipantPhase.Waiting or CityParticipantPhase.Participating)
                && person!=null && person.LocationPlaceId==place.Id && (!audio || person.WorkPlaceId==place.Id)
                && person.Route==null && person.ActivityId==activity.Id && string.IsNullOrEmpty(person.VisitId);
        }

        public string NpcVenueStaffingBlocker(Place place, CityActivity activity=null) => UsesNpcVenueRoster(place)
            && CityVenueFits(place, Clock.Now.TotalMinutes, 1) && !VenueHasNpcOnDuty(place) && !AppointmentServiceHostPresent(place,activity)
                ? "暂时没有店员在岗，暂停营业。" : null;

        public string VenueBusinessName(Place p)
        {
            switch(p?.Business)
            {
                case "venue_court":return p.Name;
                case "venue_golf":return p.Name;
                case "venue_ktv":return "练歌房";
                case "venue_restaurant":return "家常餐馆";
                case "venue_bar":return "休闲吧";
                default:return p?.Name??"场馆";
            }
        }
        public int VenueCapacity(Place p)=>p?.Business=="venue_court"?6:p?.Business=="venue_golf"?3:12;
        public int VenueMaintenanceYuan(Place p)=>p?.Business=="venue_golf"?40:20;
        private static long VenueCustomerBasePriceCents(string id) => id == CityLifeCatalog.PachinkoVenue
            ? PachinkoCustomerVisitPriceYuan * 100L
            : (CityLifeCatalog.Activities.FirstOrDefault(a => !a.EventOnly && a.VenueId == id)?.PriceYuan ?? 30) * 100L;
        public VenueBusiness VenueOperation(string id)
        {
            var shop=ShopAt(id);if(shop==null||!IsDedicatedVenue(shop.Place))return null;
            if(!_venueBusinesses.TryGetValue(id,out var state))
            {
                state=new VenueBusiness{PlaceId=id,Open=shop.Place.OpenMinute,Close=shop.Place.CloseMinute,
                    PriceCents=VenueCustomerBasePriceCents(id),Day=Clock.Today.TotalDays,MaintenanceDay=Clock.Today.TotalDays};
                _venueBusinesses[id]=state;
            }
            return state;
        }
        private void ResetVenueLease(string id)
        {
            if(_venueBusinesses.TryGetValue(id,out var previous))foreach(var c in previous.CustomersHere)ReleaseVenueCustomer(c);
            _venueBusinesses.Remove(id);
        }
        public bool ConfigureVenue(string id,bool accepting,int open,int close,long priceCents)
        {
            var state=VenueOperation(id);
            if(state==null||IsGameOver||CurrentPlace?.Id!=id)return Fail("请到自己的场馆管理。");
            if(open<0||open>=1440||close<0||close>1440||priceCents<100||priceCents>100000)return Fail("请设置有效的营业时间和 ¥1—1,000 的单次价格。");
            state.Accepting=accepting;state.Open=open;state.Close=close;state.PriceCents=priceCents;return true;
        }
        public bool VenueHasAttendant(OwnedShop shop) => VenueHasAttendant(shop, true);
        private bool VenueHasAttendant(OwnedShop shop, bool includePlayer) => shop != null && (
            includePlayer && CityPlayerCanWork(shop) || ShopStaff(shop, EmployeeRole.Cashier).Any(e => CityEmployeeAvailable(e, shop)));
        public bool VenueOpen(Place place) => VenueOpen(place, true);
        private bool VenueOpen(Place place, bool includePlayer)
        {
            var state=VenueOperation(place?.Id);
            return state!=null&&state.Accepting&&!IsGameOver&&CityWithinHours(Clock.MinuteOfDay,state.Open,state.Close)
                && ShopAt(place) is OwnedShop shop && ShopPowerTraffic(shop, Clock.Now) > 0 && VenueHasAttendant(shop,includePlayer);
        }
        public Money VenuePlayerPrice(CityActivityDefinition def, int choice = -1) => def == null ? Money.Zero :
            IsOwnedVenue(City.GetPlace(def.VenueId)) ? Money.Zero : Money.FromYuan(def.ServicePriceYuan(choice));
        private void ReleaseVenueCustomer(VenueCustomer customer)
        {
            var person=CityPersonState(customer.PersonId);
            if(person==null||person.ActivityId!=customer.ReservationId)return;
            if(person.Route!=null){var at=person.Route.Position(Clock.Now.TotalMinutes);person.X=at.X;person.Y=at.Y;person.Route=null;person.LocationPlaceId=null;}
            person.ActivityId=null;person.Task=CityPersonTask.Leisure;person.TaskLabel="场馆体验结束";
        }
        private void TickVenueBusinesses(long now)
        {
            foreach(var removed in _venueBusinesses.Keys.Where(id=>ShopAt(id)==null).ToArray())
            {foreach(var c in _venueBusinesses[removed].CustomersHere)ReleaseVenueCustomer(c);_venueBusinesses.Remove(removed);}
            foreach(var shop in MyShops.Where(s=>IsDedicatedVenue(s.Place)))
            {
                var state=VenueOperation(shop.Place.Id);int today=Clock.Today.TotalDays;
                if(state.Day!=today){state.Day=today;state.Customers=0;state.RevenueCents=0;state.PachinkoPaidCents=0;}
                while(state.MaintenanceDay<today)
                {
                    state.MaintenanceDay++;
                    Ledger.ForceDebit(Clock.Today,"场馆维护",Money.FromYuan(VenueMaintenanceYuan(shop.Place)),ShopTitle(shop)+" 日常维护",
                        LedgerAttribution.ForShop(shop.Place.Id,"venue-maintenance:"+shop.Place.Id+":"+state.MaintenanceDay,"场馆维护"));
                }
                if (shop.Place.Business == "venue_bar")
                {
                    foreach (var old in state.CustomersHere) ReleaseVenueCustomer(old);
                    state.CustomersHere = Array.Empty<VenueCustomer>();
                    if (!VenueOpen(shop.Place)) continue;
                    foreach (var patron in BarPatrons(shop.Place))
                    {
                        var person = CityPerson(patron.PersonId);
                        string source = $"bar-patron:{shop.Place.Id}:{patron.PersonId}:{patron.Leaves}";
                        if (Ledger.HasSource(source)) continue;
                        Ledger.Credit(Clock.Today, "场馆服务", Money.FromCents(state.PriceCents), person.Name + " 在吧台消费",
                            LedgerAttribution.ForShop(shop.Place.Id, source, "场馆服务"));
                        state.Customers++;
                        state.RevenueCents += state.PriceCents;
                        state.TotalRevenueCents += state.PriceCents;
                    }
                    continue;
                }
                var remaining=new List<VenueCustomer>();
                foreach(var customer in state.CustomersHere)
                {
                    var person=CityPersonState(customer.PersonId);
                    if(person==null||person.ActivityId!=customer.ReservationId||customer.Started>=0&&now>=customer.Until)
                    {ReleaseVenueCustomer(customer);continue;}
                    if(customer.Started<0&&person.Route==null&&person.LocationPlaceId==shop.Place.Id)
                    {
                        if(!VenueOpen(shop.Place)){ReleaseVenueCustomer(customer);continue;}
                        customer.Started=now;customer.Until=now+VenueDuration(shop.Place);
                        Ledger.Credit(Clock.Today,"场馆服务",Money.FromCents(customer.PriceCents),CityPerson(customer.PersonId).Name+" 使用"+VenueBusinessName(shop.Place),
                            LedgerAttribution.ForShop(shop.Place.Id,customer.ReservationId,"场馆服务"));
                        state.Customers++;state.RevenueCents+=customer.PriceCents;state.TotalRevenueCents+=customer.PriceCents;
                        if (shop.Place.Id == CityLifeCatalog.PachinkoVenue) PayPachinkoCustomer(state, customer);
                        var at=CityActivityAnchor(shop.Place,remaining.Count+1);person.X=at.X;person.Y=at.Y;
                        person.Task=CityPersonTask.Participating;person.TaskLabel="付费使用"+VenueBusinessName(shop.Place);
                    }
                    remaining.Add(customer);
                }
                state.CustomersHere=remaining.ToArray();
                if(!VenueOpen(shop.Place)||state.LastPulse==now/10)continue;
                state.LastPulse=now/10;
                int ownerSeats=_cityActivities.Where(a=>a.Active&&a.VenueId==shop.Place.Id&&a.RendezvousReady).Sum(a=>1+a.Participants.Length);
                if(state.CustomersHere.Length+ownerSeats>=VenueCapacity(shop.Place))continue;
                double basePrice=VenueCustomerBasePriceCents(shop.Place.Id);
                double appeal = shop.Place.Id == CityLifeCatalog.PachinkoVenue ? PachinkoCustomerInterest(state) : 1;
                double interest = .45 * appeal * basePrice / state.PriceCents * FootfallOf(shop.Place).DailyPassers / 300.0;
                double demand = Math.Clamp(interest + shop.Sim.ReputationPurchaseIntentBonus, 0, .8)
                    * shop.Sim.StandingArrivalMultiplier * ShopPowerTraffic(shop, Clock.Now);
                if (!Random.Chance(Math.Min(1, demand))) continue;
                var people=_cityPeople.Values.Where(p=>p.Route==null&&p.ActivityId==null&&p.VisitId==null&&p.Task!=CityPersonTask.Working
                    &&!Employees.Any(e=>PersonIdOf(e.Person)==p.PersonId)
                    &&!_cityActivities.Any(a=>a.Active&&a.Participants.Any(c=>c.PersonId==p.PersonId))).ToArray();
                if(people.Length==0)continue;
                var visitor=people[Random.Next(0,people.Length)];
                var route=PlanCityRoute(visitor,shop.Place.Id,now);
                if(route==null||route.ArriveMinute-now>120||!CityWithinHours((int)((route.ArriveMinute+VenueDuration(shop.Place)-1)%1440),state.Open,state.Close))continue;
                var definition=CityPerson(visitor.PersonId);
                if(visitor.WorkPlaceId!=null&&AuthoredCityWorkOverlaps(visitor,now,route.ArriveMinute+VenueDuration(shop.Place)))continue;
                string reservation="venue-customer:"+shop.Place.Id+":"+now+":"+visitor.PersonId;
                visitor.Route=route;visitor.LocationPlaceId=null;visitor.ActivityId=reservation;visitor.Task=CityPersonTask.Travelling;visitor.TaskLabel="前往"+VenueBusinessName(shop.Place);
                remaining.Add(new VenueCustomer{PersonId=visitor.PersonId,ReservationId=reservation,PriceCents=state.PriceCents});state.CustomersHere=remaining.ToArray();
            }
        }
        private int VenueDuration(Place p)=>CityLifeCatalog.Activities.FirstOrDefault(a=>!a.EventOnly&&a.VenueId==p.Id)?.Minutes??60;
        public bool RecoverVenueFurniture(string id,int index)
        {
            var shop=ShopAt(id);
            if(!IsOwnedVenue(shop?.Place)||CurrentPlace!=shop.Place||index<0||index>=shop.Layout.Count)return false;
            if(!shop.Locker.IsEmpty||!shop.Fridge.IsEmpty||shop.Sim.DisplayPcs.Count>0)return Fail("请先转出纸箱、冰箱内物品并拆回展示整机，再收回旧家具。");
            AddFurniture(shop.Layout[index].Id,1);shop.Layout.RemoveAt(index);return true;
        }
        private void ShowVenueHandover(Place place)
        {
            VenueOperation(place.Id);ShopAt(place).Sim.TradingEnabled=false;
            Show("场馆接手完成","已接手"+VenueBusinessName(place)+"，保留原用途与场地设施，不能改为零售店。\n租约、押金照常记录，每月交租，每日维护费 ¥"+VenueMaintenanceYuan(place)+"。\n原教练不自动受雇。可自己值守，或另行招聘值守员，按实际员工排班发工资。进入场地设置营业时间和价格，再开启接客；老板自用不收费。");
        }
        private void LoadVenueBusinesses(SaveData data)
        {
            _venueBusinesses.Clear();
            foreach(var state in data.venueBusinesses??Array.Empty<VenueBusiness>())
                if(state!=null&&ShopAt(state.PlaceId)!=null&&IsDedicatedVenue(ShopAt(state.PlaceId).Place))
                {
                    var restored = state.Copy();
                    if (state.PlaceId == CityLifeCatalog.PachinkoVenue && City.LayoutVersion >= RelocatedLeisureLayoutVersion
                        && data.cityLayoutVersion < RelocatedLeisureLayoutVersion && state.Open == 600 && state.Close == 1380)
                    {
                        var place = City.GetPlace(state.PlaceId);
                        restored.Open = place.OpenMinute;
                        restored.Close = place.CloseMinute;
                    }
                    _venueBusinesses[state.PlaceId] = restored;
                }
            foreach(var shop in MyShops.Where(s=>IsDedicatedVenue(s.Place)))
            {
                VenueOperation(shop.Place.Id);shop.Sim.TradingEnabled=false;shop.Sim.ClearCustomers();
            }
        }
    }
}
