using System;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private PlaceVisual CityCloseView
        {
            get
            {
                if(Session==null||World==null)return null;
                Place place=Session.CurrentPlace;
                // Waiting at a closed activity entrance is a real arrival, too. Cancelling the route
                // or walking away immediately restores the player's street camera.
                if(place==null && Session.Trip==null && Session.CityIntent!=null && !Session.CityIntent.Cancelled
                    && Session.CityIntent.EnterOnArrival && Session.City.HasPlace(Session.CityIntent.TargetPlaceId))
                {
                    var target=Session.City.GetPlace(Session.CityIntent.TargetPlaceId);
                    if(World.Places.TryGetValue(target.Id,out var waiting))
                    {
                        Vector3 delta=waiting.Entrance-StreetWorldBuilder.ToWorld(Session.PlayerPosition);delta.y=0;
                        if(delta.sqrMagnitude<=16 && waiting.Exterior==null)place=target;
                    }
                }
                if(place==null || !((place.Business??"").StartsWith("venue_",StringComparison.Ordinal)||place.Model=="office_tower"||place.Model=="motor_showroom"||place.Business=="服装"||Session.IsCityActivityVenue(place)||place.Id==GameSession.LifeServicePlace||place.Id==GameSession.LifeFairPlace))return null;
                return World.Places.TryGetValue(place.Id,out var visual)?visual:null;
            }
        }
        private Vector3 CityCloseFocus(PlaceVisual visual, float overview)
        {
            if(visual.Place.Id==GameSession.LifeServicePlace||visual.Place.Id==GameSession.LifeFairPlace)
                return visual.Root.transform.TransformPoint(new Vector3(0,.8f,-2));
            float depth=visual.Place.ExplicitEntrance?Mathf.Max(6,(float)visual.Place.Depth):8;
            if (visual.Place.Business == "venue_bar" && visual.VenueInterior != null)
                return visual.VenueInterior.transform.TransformPoint(new Vector3(0, 1.10f, depth * .62f))
                    + CameraRig.Rotation * Vector3.right * (_rig.Size * Cam.aspect * .11f);
            if (visual.Place.Model == "office_tower") return visual.Root.transform.TransformPoint(new Vector3(0,1,depth*.5f));
            if (visual.Place.Model == "motor_showroom") return visual.Root.transform.TransformPoint(new Vector3(0, .9f, depth * .5f));
            if (visual.Place.Id == CityLifeCatalog.PachinkoVenue)
            {
                var center = visual.Root.transform.TransformPoint(new Vector3(0, .8f, depth * .5f));
                return _pachinkoRoom == null ? center
                    : Vector3.Lerp(_pachinkoRoom.OwnerWorld + Vector3.up * .8f, center, overview);
            }
            // The forecourt holds participants, while tables, rails and counters remain in frame.
            if(!visual.Place.ExplicitEntrance&&Session.IsCityActivityVenue(visual.Place))return StreetWorldBuilder.ToWorld(Session.PlayerPosition)+Vector3.up*.8f;
            if(!visual.Place.ExplicitEntrance)return new Vector3(visual.Entrance.x,.8f,StreetWorldBuilder.FrontZAt(visual.Entrance.x)+depth*.24f);
            return visual.Root.transform.TransformPoint(new Vector3(0,.8f,Mathf.Clamp(depth*.24f,1.5f,3)));
        }
    }
}
