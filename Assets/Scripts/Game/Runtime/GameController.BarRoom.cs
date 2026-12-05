using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private BarRoomWalk _barRoomWalk;

        private PlaceVisual BarRoomSite
        {
            get
            {
                var place = Session?.CurrentPlace;
                return place?.Business == "venue_bar" && Ui?.BarRoomAvailable(place) == true && World != null
                    && World.Places.TryGetValue(place.Id, out var site) && site.VenueInterior != null ? site : null;
            }
        }

        internal bool InBarRoom => BarRoomSite != null;
        private bool DrinkingAtBar => GameSession.IsBarWalkIn(Session.RunningCityActivity);
        internal bool BarPlayerSeated => InBarRoom && (_barRoomWalk?.Seated == true || DrinkingAtBar);

        private BarRoomWalk SyncBarRoomWalk()
        {
            var site = BarRoomSite;
            if (site == _barRoomWalk?.Site) return _barRoomWalk;
            ClearBarRoomWalk();
            if (site != null) _barRoomWalk = new BarRoomWalk(site, DrinkingAtBar);
            return _barRoomWalk;
        }

        private void ClearBarRoomWalk()
        {
            _barRoomWalk?.Dispose();
            _barRoomWalk = null;
        }

        internal bool TryGetBarSeatCue(out Vector3 world)
        {
            var room = SyncBarRoomWalk();
            world = room?.SeatWorld ?? default;
            return room != null && !room.Seated && !room.NearSeat;
        }

        private void InteractBarRoom()
        {
            var room = SyncBarRoomWalk();
            if (room == null || DrinkingAtBar) return;
            if (room.Seated) room.Stand();
            else if (room.NearSeat)
            {
                Session.CancelCityTravel();
                _cityExitIntent = null;
                room.Sit();
            }
            else if (room.NearDoor) LeaveCurrentPlace();
        }

        private bool TryGetBarInteract(out Vector3 world, out string label)
        {
            world = default;
            label = null;
            var room = SyncBarRoomWalk();
            if (room == null || DrinkingAtBar) return false;
            if (room.NearSeat || room.Seated)
            {
                world = room.SeatWorld;
                label = GameText.Translate(room.Seated ? "起身" : "在吧台坐下");
                return true;
            }
            if (!room.NearDoor) return false;
            world = room.DoorWorld;
            label = GameText.Translate("返回街上");
            return true;
        }

        private sealed class BarRoomWalk
        {
            private const float WalkSpeed = 2.9f;
            private static readonly Vector3 Door = new Vector3(0, 0, .55f);
            private readonly Transform _owner;
            private readonly Vector3 _seat, _approach;
            private readonly Rect _walkArea;
            private readonly List<Rect> _tables = new List<Rect>();
            private List<Vector3> _doorPath;
            private int _doorStep;

            public PlaceVisual Site { get; }
            private Transform Root => Site.VenueInterior.transform;
            public bool Seated { get; private set; }
            public Vector3 OwnerWorld => Root.TransformPoint(_owner.localPosition + Vector3.up * .09f);
            public Vector3 OwnerFacing => _owner.forward;
            public Vector3 SeatWorld => Root.TransformPoint(_seat + Vector3.up * 1.08f);
            public Vector3 DoorWorld => Root.TransformPoint(Door + Vector3.up * 1.15f);
            public bool NearSeat => (_owner.localPosition - _approach).sqrMagnitude <= .64f * .64f;
            public bool NearDoor => AtDoor(_owner.localPosition);

            public BarRoomWalk(PlaceVisual site, bool seated)
            {
                Site = site;
                var place = site.Place;
                LeisureRoomLayout.TrySpot(place, LeisureRoomLayout.BarPlayerSeat, out var seat);
                _seat = new Vector3(seat.X, 0, seat.Z);
                _approach = _seat - Vector3.forward * .78f;
                float halfWidth = (float)place.Width * .5f - .45f;
                _walkArea = Rect.MinMaxRect(-halfWidth, .45f, halfWidth, _seat.z - .58f);
                for (int i = 0; i < LeisureRoomLayout.BarTableCount(place); i++)
                {
                    var (x, z) = LeisureRoomLayout.BarTable(place, i);
                    const float tableAndChairs = 1.75f;
                    _tables.Add(Rect.MinMaxRect(x - tableAndChairs, z - tableAndChairs, x + tableAndChairs, z + tableAndChairs));
                }

                _owner = new GameObject("BarPlayerPosition").transform;
                _owner.SetParent(Root, false);
                _owner.localPosition = seated ? _seat : new Vector3(0, 0, 1.15f);
                Seated = seated;
            }

            public void Sit()
            {
                Seated = true;
                _owner.localPosition = _seat;
                _owner.localRotation = Quaternion.identity;
                CancelDoorWalk();
            }

            public void Stand()
            {
                if (!Seated) return;
                Seated = false;
                _owner.localPosition = _approach;
            }

            public void MoveOwner(Vector3 direction, float dt)
            {
                if (Seated) return;
                CancelDoorWalk();
                MoveLocal(Root.InverseTransformDirection(direction), dt);
            }

            private void MoveLocal(Vector3 direction, float dt)
            {
                direction.y = 0;
                if (dt <= 0 || direction.sqrMagnitude < .0001f) return;
                direction.Normalize();
                var current = _owner.localPosition;
                var step = direction * (WalkSpeed * dt);
                var x = new Vector3(Mathf.Clamp(current.x + step.x, _walkArea.xMin, _walkArea.xMax), 0, current.z);
                if (CityRoomRoute.CanTraverse(current, x, _tables)) current = x;
                var z = new Vector3(current.x, 0, Mathf.Clamp(current.z + step.z, _walkArea.yMin, _walkArea.yMax));
                if (CityRoomRoute.CanTraverse(current, z, _tables)) current = z;
                _owner.localPosition = current;
                _owner.localRotation = Quaternion.LookRotation(direction);
            }

            private static bool AtDoor(Vector3 position) => (position - Door).sqrMagnitude <= 1.12f * 1.12f;

            public void CancelDoorWalk()
            {
                _doorPath = null;
                _doorStep = 0;
            }

            public int WalkToDoor(float dt)
            {
                Stand();
                if (NearDoor) return 1;
                _doorPath ??= CityRoomRoute.Find(_owner.localPosition, _walkArea, AtDoor, _tables);
                if (_doorPath == null || !CityRoomRoute.Advance(_doorPath, ref _doorStep, _owner, dt, WalkSpeed, MoveLocal)) return -1;
                return NearDoor ? 1 : _doorStep < _doorPath.Count ? 0 : -1;
            }

            public void Dispose() => Kill.It(_owner.gameObject);
        }
    }
}
