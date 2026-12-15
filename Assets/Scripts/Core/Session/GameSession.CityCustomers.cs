using System;
using System.Linq;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private long _nextCityVisit=1;
        private void BindCityCustomer(OwnedShop shop,ShopCustomer customer)
        {
            // All purchases use normal shop demand. Identity is optional, never a limit on arrivals.
            customer.VisitId = shop.Place.Id + ":visit:" + _nextCityVisit++;
            if (customer.PersonId != null)
            {
                var returning = CityPersonState(customer.PersonId);
                if (returning != null)
                {
                    var backRoute = PlanCityRoute(returning, shop.Place.Id, Clock.Now.TotalMinutes);
                    returning.VisitId = customer.VisitId; returning.Task = CityPersonTask.Shopping; returning.Route = backRoute; returning.LocationPlaceId = backRoute == null ? shop.Place.Id : null;
                }
                return;
            }
            // A staffed counter never depends on finding a resident. Give owners more chances
            // to recognize locals during their own shift, without adding artificial shoppers.
            bool allowOrdinaryIdentity = Random.Chance(shop.Sim.PlayerPresent ? .45 : .25);
            int today = Clock.Today.TotalDays;
            var returningMembers = HasEventMembership(shop) && customer.Intent is CustomerIntent.Retail or CustomerIntent.Goods
                ? _eventMembers.Where(m => MemberBelongsToShop(m, shop) && m.Points >= MemberRewardPoints - 2
                    && today - m.LastMemberVisitDay >= 2).ToArray()
                : Array.Empty<EventMember>();
            bool hasRelevantStock = returningMembers.Length != 0 && (customer.Intent == CustomerIntent.Retail
                ? shop.Sim.ShelfFillOf(customer.DesiredCategory).Total > 0
                : EventShelfProducts(shop).Any(item => item.Part == null));
            bool preferMember = hasRelevantStock && shop.Sim.IsOpen && Random.Chance(.35);
            if (!allowOrdinaryIdentity && !preferMember) return;
            EventMember PreferredMember(string id) => preferMember ? Array.Find(returningMembers, member => member.PersonId == id) : null;
            InitializeCityPeople();
            var person = _cityPeople.Values.Where(p => p.PersonId != CityLifeCatalog.InvitationTestPersonId && p.Route == null && p.ActivityId == null && p.VisitId == null
                && Workshop.Usable(p.PersonId)
                && (allowOrdinaryIdentity || PreferredMember(p.PersonId) != null)
                && !(p.LeisureTargetId != null && p.LeisureTargetId == p.LocationPlaceId && p.LeisureNextMove > Clock.Now.TotalMinutes)
                && p.Task != CityPersonTask.Working && p.Task != CityPersonTask.Waiting
                && !Employees.Any(e => e.Person.PersonId == p.PersonId)
                && !_candidates.Any(e => e.PersonId == p.PersonId)
                && !_cityActivities.Any(activity => activity.Active && activity.Participants.Any(participant => participant.PersonId == p.PersonId))
                && (p.Task == CityPersonTask.Leisure || p.Task == CityPersonTask.Home && p.WorkPlaceId == null)
                && DistanceCity(new MapPoint(p.X, p.Y), StandOf(shop.Place)) <= 65)
                .OrderBy(p => PreferredMember(p.PersonId) != null ? 0 : 1)
                .ThenBy(p => p.LocationPlaceId == shop.Place.Id ? 0 : 1)
                .ThenBy(p => DistanceCity(new MapPoint(p.X, p.Y), StandOf(shop.Place))
                    - (SharedMemory(p.PersonId) == null ? 0 : 8)).FirstOrDefault();
            if (person == null) return; // Fall back to an ordinary customer; do not manufacture a permanent contact.
            var route = PlanCityRoute(person, shop.Place.Id, Clock.Now.TotalMinutes);
            if (route == null) return;
            customer.PersonId = person.PersonId;
            var memberVisit = PreferredMember(person.PersonId);
            if (memberVisit != null) memberVisit.LastMemberVisitDay = today;
            person.VisitId = customer.VisitId; person.Task = CityPersonTask.Shopping; person.TaskLabel = "到" + ShopTitle(shop) + "购物";
            person.Route = route; person.LocationPlaceId = null;

        }
        private void ReleaseCityCustomer(ShopCustomer customer)
        {
            var person=CityPersonState(customer.PersonId);
            if(person==null||person.VisitId!=customer.VisitId)return;
            person.VisitId=null;person.Task=CityPersonTask.Returning;person.TaskLabel="购物后返程";
        }
        public bool CityCustomerIsInside(ShopCustomer customer,string shopId) => string.IsNullOrEmpty(customer.PersonId)
            || CityPersonState(customer.PersonId) is CityPersonState p && p.Route==null&&p.LocationPlaceId==shopId;

        private void NotifyCityCustomerEntry(CityPersonState person)
        {
            if (person.Task != CityPersonTask.Shopping || string.IsNullOrEmpty(person.VisitId)) return;
            var shop = ShopAt(person.LocationPlaceId);
            if (shop != null && shop.Sim.ActiveCustomers.Any(customer => customer.VisitId == person.VisitId))
                ShopGuestChanged?.Invoke(shop.Place, ShopGuestEvent.Entered);
        }

        private string CityRetailSeriesFor(string personId)
        {
            var person = CityPerson(personId);
            if (person == null) return new[] { "rainbot", "harbor", "garden", "starlight" }[ConversationSeed(personId) % 4];
            string interest=person.Interest??"";
            return interest.Contains("模型")||interest.Contains("机械")?"rainbot":interest.Contains("河")||interest.Contains("户外")?"harbor":interest.Contains("植物")||interest.Contains("生态")||interest.Contains("园艺")?"garden":"starlight";
        }
        private long CityRetailBudgetFor(string personId) => ShopSimulation.ModelRetailBudgetFor(personId);
    }
}
