using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private readonly Dictionary<string, int> _eventRoadDistricts = new Dictionary<string, int>();
        private int _eventRoadRevision = -1;

        private int CurrentEventDistrict() => CurrentPlace != null ? EventDistrictOf(CurrentPlace)
            : EventRoadDistrict(PlayerNodeId) ?? DistrictTierOf(NearbyPlace);

        private int EventDistrictOf(Place place) => EventRoadDistrict(place.NodeId) ?? DistrictTierOf(place);

        private int? EventRoadDistrict(string node)
        {
            if (!City.IsLakeCity || node == null) return null;
            if (_eventRoadRevision != City.Map.Revision)
            {
                _eventRoadRevision = City.Map.Revision;
                _eventRoadDistricts.Clear();
                var gates = DistrictRoadGates;
                var pending = new Queue<string>();
                // Split the actual road graph at the district crossings. This also classifies streets
                // between buildings, including venues whose street label differs from their road access.
                foreach (var gate in gates)
                {
                    Add(gate.FromNode, gate.Tier - 1);
                    Add(gate.ToNode, gate.Tier);
                }
                while (pending.Count > 0)
                {
                    string from = pending.Dequeue();
                    foreach (var edge in City.Map.NeighborsOf(from))
                    {
                        if (gates.Any(gate => gate.FromNode == from && gate.ToNode == edge.To
                            || gate.ToNode == from && gate.FromNode == edge.To)) continue;
                        Add(edge.To, _eventRoadDistricts[from]);
                    }
                }

                void Add(string id, int tier)
                {
                    if (_eventRoadDistricts.TryAdd(id, tier)) pending.Enqueue(id);
                }
            }
            return _eventRoadDistricts.TryGetValue(node, out int district) ? district : (int?)null;
        }

        private bool LocalEventPlace(string id, int district) =>
            City.HasPlace(id) && LocalEventPlace(City.GetPlace(id), district);

        private bool LocalEventPlace(Place place, int district) =>
            place != null && EventDistrictOf(place) == district && CityActivityVenueAccessBlocker(place) == null;

        private bool EventActivityIsLocal(string id, int? district) =>
            !district.HasValue || LocalEventPlace(CityLifeCatalog.Activity(id)?.VenueId, district.Value);

        private Place NearestLocalEventDestination(int district, Func<Place, bool> matches)
        {
            Place closest = null;
            double nearestMeters = double.PositiveInfinity;
            foreach (var place in City.PublicPlaces)
            {
                if (!matches(place) || EventDistrictOf(place) != district
                    || CityDestinationTravelBlocker(place, out _, out _, allowCurrentPlace: true) != null) continue;
                if (place == CurrentPlace) return place;
                PreviewDestinationRoute(place, out double meters);
                if (meters >= nearestMeters) continue;
                nearestMeters = meters;
                closest = place;
            }
            return closest;
        }

        // For unsolicited daily events. Direct dialogue, scripted follow-ups and existing appointments
        // have their own timing and travel checks.
        private bool DailyEventFitsLocation(EventDef def, int district)
        {
            bool Local(string id) => LocalEventPlace(id, district);
            bool AtShop(OwnedShop shop) => shop != null && CurrentPlace == shop.Place;
            bool AtShopFront(OwnedShop shop) => AtShop(shop) || shop != null && CurrentPlace == null && NearbyPlace == shop.Place;
            bool LocalRace(string person) => FindEventRace(person, district) != null;

            string id = def.Id;
            int onsite = Array.IndexOf(OnsiteIds, id);
            if (onsite >= 0 || id == "act_comic_ningxi")
                return Local(CityLifeCatalog.Activity("social_" + (onsite >= 0 ? onsite + 51 : 76))?.VenueId);
            int outdoor = Array.IndexOf(OutdoorIds, id);
            if (outdoor >= 0) return Local(OutdoorVenue(outdoor + 61));
            int social = SocialBatchNumber(id);
            if (social is >= 41 and <= 50)
                return Local(social == 42 ? StarterRaceTrackId : SocialBatchVenue(social));

            return id switch
            {
                "wallet" => CurrentPlace == null || CurrentPlace.Kind == PlaceKind.Station
                    || CurrentPlace.Business is "venue_park" or "venue_hike" or "venue_court" or "venue_ferris" or "venue_amusement",
                "cold" => NearestLocalEventDestination(district, place => place.Business == HospitalBusiness) != null,
                "inspection" => AtShop(InspectionShop()),
                "landlady_rent" => LocalEventPlace(RentNegotiationShop()?.Place, district),
                "jie_trade" => LocalEventPlace(JieTradeShop()?.Place, district),
                "blackout" => ShopAt(CurrentPlace) != null && MyShops.Any(shop => EventDistrictOf(shop.Place) == district
                    && !shop.EmergencyLighting.WorksOn(Clock.Today.TotalDays)),
                "regulars" => AtShop(ReferralShop()),
                "thief" => AtShop(DiscrepancyShop()),
                "students" => AtShop(RetailStoryTarget(id)),
                "flyer" => AtShopFront(FlyerShop()),
                "rival" or "shop_price_war_leaflet" => EventPromotion(district) != null,
                "shop_wrong_change" => ChangeDiscrepancyReceipt(CurrentPlace, requireCurrentShop: true) != null,
                "shop_bulk_order" => AtShop(FindReferralShop(10)),
                "shop_student_discount" => AtShop(FindReferralShop(1)),
                ShopCatEventId => AtShopFront(ShopBatchShop()),
                "shop_window_dressing" or "shop_inventory_audit" or "shop_summer_heat" or "life_roof_leak"
                    => AtShop(ShopBatchShop()),
                "shop_delivery_boy" => AtShopFront(ShopBatchShop()),
                "shop_old_customer_return" => AtShop(ReceiptShop(ReturnReceipt())),
                "shop_neighbor_help" => Local(CityPersonState(Npcs.Jie)?.WorkPlaceId),
                "friend_meal" => EventActivityIsLocal("dinner", district),
                "act_fishing_shaoan" or "act_fishing_qiaosong" => Local(FishingVenueId),
                "act_expo_curator" or "act_expo_hanzheng" or "act_comic_creator" or "act_comic_shenxiao" => Local("life_expo"),
                "act_oldmarket_guwen" or "act_oldmarket_leiming" or "money_second_hand" => Local(OldMarketVenueId),
                "money_bank_manager" => Local(BankPlaceId),
                "money_charity_box" or "life_pet_adopt" or "life_street_music" or "life_book_swap"
                    or "life_night_class" or "life_blood_donation" or "life_festival_lantern" => Local(LifeServicePlace),
                "life_lost_child" => Local(LifeFairPlace) && Local(LifeServicePlace) && ChildParentCandidate(district) != null,
                "life_street_fair" => Local(LifeFairPlace),
                "life_gym_trial" => Local(LifeFitnessPlace),
                "life_neighbor_noise" => Local(_noisePlace),
                "life_flu_season" => LocalEventPlace(ShopBatchShop()?.Place, district),
                "race_xinglan_invite" => LocalRace("racer_0"),
                "race_ming_lunch" => LocalRace(Ming),
                "race_rider_bet" => LocalRace(Rider),
                "race_charity" => LocalRace(Zhixia),
                "race_rematch" => _lastEventRaceOpponents.Where(IsMet).Any(LocalRace),
                "race_zhixia_club" => ClubGatheringOptions(district).Any() || LocalRace(Zhixia),
                "race_ruoning_rare" => Local(CollectorTrack),
                "race_spectator" or "race_night_ride" => Local(StarterRaceTrackId),
                "race_battery_old" => Local("motor_scooter_mod"),
                "race_crash_help" => AtRaceAidSite(),
                "race_jingxing_tuning" => CurrentPlace?.Kind == PlaceKind.Garage || CurrentPlace?.Business == "motor",
                // Calls, account notices, remote store orders and encounters with an NPC already
                // on site use their existing conditions, without a local destination.
                _ => true
            };
        }
    }
}
