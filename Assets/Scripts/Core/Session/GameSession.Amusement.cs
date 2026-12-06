using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public enum AmusementRide { None, FerrisWheel, RollerCoaster, Carousel, RingToss }

    public sealed partial class GameSession
    {
        private string _gardenPartyActivityId;
        public static AmusementRide RideAt(CityActivity activity) =>
            RideFor(string.IsNullOrEmpty(activity?.ServiceDefinitionId) ? activity?.DefinitionId : activity.ServiceDefinitionId);

        public static AmusementRide RideFor(string serviceId) => serviceId switch
        {
            "community_ferris" or "garden_ferris" => AmusementRide.FerrisWheel,
            "garden_coaster" => AmusementRide.RollerCoaster,
            "garden_carousel" => AmusementRide.Carousel,
            "garden_ringtoss" => AmusementRide.RingToss,
            _ => AmusementRide.None
        };

        public string[] GardenParty => CurrentPlace?.Id == CityLifeCatalog.GardenAmusementVenue
            ? _cityActivities.FirstOrDefault(a => a.Id == _gardenPartyActivityId)?.Participants.Select(p => p.PersonId).ToArray()
                ?? Array.Empty<string>()
            : Array.Empty<string>();

        private void RememberGardenParty(CityActivity activity, CityActivityPhase phase)
        {
            if (phase != CityActivityPhase.Completed || activity.VenueId != CityLifeCatalog.GardenAmusementVenue
                || CurrentPlace?.Id != activity.VenueId || RideAt(activity) == AmusementRide.None) return;
            _gardenPartyActivityId = activity.Participants.Length == 0 ? null : activity.Id;
            foreach (var participant in activity.Participants)
            {
                var person = CityPersonState(participant.PersonId);
                if (person == null || person.ActivityId != null || person.LocationPlaceId != activity.VenueId) continue;
                person.Task = CityPersonTask.Leisure;
                person.TaskLabel = "在游乐园等同行者";
            }
        }

    }

    public sealed partial class SaveData { public string gardenPartyActivityId; }
}
