using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class AmusementRideCamera
    {
        private readonly Dictionary<string, FigureMotion> _passengers = new(StringComparer.Ordinal);
        private readonly List<(FigureMotion Figure, Transform Seat, float Height)> _riders = new();
        private readonly List<Transform> _temporarySeats = new();
        private readonly Transform[] _trainCars = new Transform[6], _carouselSeats = new Transform[10];
        private readonly RaycastHit[] _cameraObstacles = new RaycastHit[16];
        private readonly float[] _raisedHands = new float[12];
        private Transform _train;
        private FigureMotion _playerRider;
        private bool _temporaryDateRider, _cameraInitialized, _transition, _snap, _descending;
        private int _carCount;
        private float _dive, _diveChangedAt, _fovFrom, _transitionStarted;
        private Vector3 _followPosition, _followVelocity, _transitionFrom;
        private Quaternion _followRotation, _rotationFrom;
        internal bool ThirdPerson { get; private set; }
        internal bool HasPlayer => _playerRider != null || RingStage?.HasPlayer == true;
        internal bool DateShotActive => _dateCompanion != null;
        internal bool HasPassenger(string id) => _passengers.ContainsKey(id) || RingStage?.HasGuest(id) == true;
        private float FirstPersonFov => _ride == AmusementRide.FerrisWheel ? 54 : _ride == AmusementRide.RingToss ? 47 : 52;

        internal void SetThirdPerson(bool enabled, bool instant = false)
        {
            if (_ride == AmusementRide.RingToss || DateShotActive || ThirdPerson == enabled) return;
            ThirdPerson = enabled;
            _transition = !instant && _cameraInitialized;
            _snap = instant;
            _transitionStarted = Time.unscaledTime;
            _transitionFrom = _camera.transform.position;
            _rotationFrom = _camera.transform.rotation;
            _fovFrom = _camera.fieldOfView;
            ResetLook();
        }

        private FigureMotion FindRider(string id) => id != null && _passengers.TryGetValue(id, out var motion) ? motion : null;

        private void BuildRiders(GameSession session, string[] participants)
        {
            var people = participants.Where(id => !string.IsNullOrEmpty(id) && session.CityPerson(id) != null)
                .Distinct(StringComparer.Ordinal).ToArray();
            string closest = people.OrderByDescending(session.Relation).FirstOrDefault();
            var party = closest == null ? new[] { (string)null }
                : new[] { null, closest }.Concat(people.Where(id => id != closest)).ToArray();
            var slots = new List<(Transform Seat, float Height)>(12);
            if (_ride == AmusementRide.RollerCoaster)
            {
                _train = _venue.Find("CoasterTrain");
                if (_train == null) return;
                _carCount = Mathf.Clamp((party.Length + 1) / 2, 2, 6);
                for (int i = 0; i < 6; i++)
                {
                    _trainCars[i] = _train.Find("Car" + i);
                    _trainCars[i].gameObject.SetActive(i < _carCount);
                    _trainCars[i].Find("Coupler").gameObject.SetActive(i < _carCount - 1);
                }
                for (int i = 0; i < _carCount; i++)
                {
                    var car = _trainCars[_seat == 0 ? i : _carCount - 1 - i];
                    slots.Add((car.Find("LeftSeat"), .42f));
                    slots.Add((car.Find("RightSeat"), .42f));
                }
                _train.gameObject.SetActive(true);
            }
            else if (_ride == AmusementRide.Carousel && _carousel != null)
            {
                int start = _seat == 0 ? 1 : 0;
                for (int i = 0; i < 10; i++) _carouselSeats[i] = _carousel.Find("Seat" + i);
                AddCarouselSeat(start);
                for (int offset = 1; offset <= 5; offset++)
                {
                    AddCarouselSeat((start + offset) % 10);
                    if (offset < 5) AddCarouselSeat((start - offset + 10) % 10);
                }

                void AddCarouselSeat(int index)
                {
                    var frame = _carouselSeats[index];
                    bool carriage = index % 5 == 0;
                    slots.Add((frame?.Find("SitPoint"), carriage ? .45f : .55f));
                    if (carriage) slots.Add((frame?.Find("SitPointRight"), .45f));
                }
            }
            else if (_wheelSeat != null)
            {
                foreach (int cabin in new[] { 0, 1, 11 })
                {
                    var body = _wheel.Find($"Cabin{cabin}/PassengerCabin");
                    foreach (float x in new[] { -.70f, .76f, .02f })
                    {
                        var seat = new GameObject("Bench rider position").transform;
                        seat.SetParent(body, false);
                        seat.localPosition = new Vector3(x, -.49f, -.68f);
                        _temporarySeats.Add(seat);
                        slots.Add((seat, .45f));
                    }
                }
            }
            for (int i = 0; i < Mathf.Min(party.Length, slots.Count); i++)
            {
                var (seat, height) = slots[i];
                if (seat == null) continue;
                string id = party[i];
                GameObject figure;
                if (id == null)
                {
                    figure = Prims.Figure(seat, "Riding player", ArtDirection.Clay, new Color(.95f, .80f, .65f), 1.1f, FigureAppearance.Player);
                    Prims.Dress(figure, session.EquippedOutfit);
                }
                else
                {
                    var person = session.CityPerson(id);
                    figure = CrowdView.CityPersonFigure(seat, person.Name, id, person.RecruitAppearance);
                    CityNpcClothing.Apply(figure, session, id);
                }
                var motion = figure.GetComponent<FigureMotion>();
                motion.LocomotionEnabled = false;
                motion.SetFurnitureSeatPose(height, 1f);
                _riders.Add((motion, seat, height));
                if (i == 0) _playerRider = motion;
                else _passengers[id] = motion;
            }
            if (_playerRider != null) _playerRider.gameObject.SetActive(ThirdPerson);
        }

        private void UpdateRideGeometry(float progress)
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0, .10f);
            if (_carCount > 0)
            {
                for (int i = 0; i < _carCount; i++)
                {
                    float track = progress - i * .016f;
                    var p = AmusementParkView.CoasterTrack(track);
                    var forward = (AmusementParkView.CoasterTrack(track + .005f) - AmusementParkView.CoasterTrack(track - .005f)).normalized;
                    _trainCars[i].localPosition = p + Vector3.up * .19f;
                    _trainCars[i].localRotation = Quaternion.LookRotation(forward, Vector3.up)
                        * Quaternion.AngleAxis(Mathf.Sin(track * Mathf.PI * 2) * 14, Vector3.forward);
                }
                bool descending = _trainCars[0].forward.y < -.35f;
                if (descending != _descending) _diveChangedAt = Time.unscaledTime;
                _descending = descending;
                _dive = Mathf.MoveTowards(_dive, descending ? 1 : 0, dt * (descending ? 4f : 2f));
            }
            if (_ride == AmusementRide.Carousel)
            {
                for (int i = 0; i < _carouselSeats.Length; i++)
                {
                    if (_carouselSeats[i] == null || i % 5 == 0) continue;
                    var p = _carouselSeats[i].localPosition;
                    p.y = .21f * Mathf.Sin(progress * 14 * Mathf.PI + i * .79f);
                    _carouselSeats[i].localPosition = p;
                }
            }
            bool revealPlayer = ThirdPerson && !DateShotActive && (!_transition || Time.unscaledTime - _transitionStarted > .15f);
            if (_playerRider != null) _playerRider.gameObject.SetActive(revealPlayer);
            for (int i = 0; i < _riders.Count; i++)
            {
                var (figure, seat, height) = _riders[i];
                if (_carCount > 0 && Time.unscaledTime - _diveChangedAt >= (i * 37 % 11) * .03f)
                    _raisedHands[i] = Mathf.MoveTowards(_raisedHands[i], _descending ? 1 : 0, dt * 4);
                if (!figure.gameObject.activeSelf || figure == _dateCompanion) continue;
                figure.SetFurnitureSeatPose(height, 1f);
                if (_carCount > 0)
                    figure.PoseCoasterHands(seat.parent, seat.localPosition.x, Mathf.SmoothStep(0, 1, _raisedHands[i]));
                else if (_ride == AmusementRide.Carousel && seat.parent.Find("BrassPole") is Transform pole
                    && seat.parent.Find("SitPointRight") == null)
                    figure.GripRidePole(new Vector3(pole.position.x, seat.position.y + .86f, pole.position.z));
            }
        }

        private void ThirdPersonPose(float progress, out Vector3 at, out Quaternion rotation, out float fov)
        {
            Vector3 center, offset, focus;
            float roll = 0;
            if (_ride == AmusementRide.RollerCoaster && _carCount > 0)
            {
                var lead = _trainCars[0];
                center = (lead.position + _trainCars[_carCount - 1].position) * .5f;
                offset = -lead.forward * (11f + (_carCount - 2) * 2f + _dive * 2f) + Vector3.up * 5f + lead.right * 2f;
                focus = center + Vector3.up * 1.2f;
                roll = Mathf.Sin(progress * Mathf.PI * 2) * 3.5f;
                fov = 55 + 6 * _dive;
            }
            else if (_ride == AmusementRide.Carousel && _carousel != null)
            {
                center = _carousel.position;
                // The opening at the west of the carousel keeps the nearby coaster rail out of the default shot.
                float azimuth = _seat == 0 ? -28f : 28f;
                offset = _venue.rotation * Quaternion.Euler(0, azimuth, 0) * Vector3.forward * 17f
                    + Vector3.up * 4.45f;
                focus = center + Vector3.up * 2.1f;
                if (_playerRider != null)
                {
                    Vector3 player = _playerRider.transform.position;
                    Vector3 farthest = player;
                    foreach (var rider in _riders)
                        if ((rider.Seat.position - player).sqrMagnitude > (farthest - player).sqrMagnitude)
                            farthest = rider.Seat.position;
                    focus += Vector3.ProjectOnPlane((player + farthest) * .5f - center, Vector3.up) * .3f;
                }
                fov = 50;
            }
            else if (_wheelSeat != null)
            {
                var cabin = _wheelSeat.parent;
                center = cabin.position;
                var viewSide = Quaternion.AngleAxis(13f + 19f * Mathf.Sin(progress * Mathf.PI * 2), Vector3.up) * cabin.forward;
                var sight = Quaternion.LookRotation(-viewSide);
                var local = Quaternion.Inverse(sight);
                var group = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var rider in _riders) group.Encapsulate(local * (rider.Seat.position - center));
                const float halfHeight = .4142f;
                float distance = Mathf.Max(18f, (group.extents.y + 3) / (halfHeight * .84f),
                    (group.extents.x + 4) / (halfHeight * (16f / 9f) * .84f));
                distance -= Mathf.Min(0, group.min.z);
                var target = new Vector3(group.center.x, group.center.y, 0);
                offset = viewSide * distance + sight * target + Vector3.up * 3f;
                focus = center + sight * target + Vector3.up * .4f;
                fov = 45;
            }
            else
            {
                at = _camera.transform.position; rotation = _camera.transform.rotation; fov = FirstPersonFov; return;
            }
            offset = Quaternion.AngleAxis(_yaw, Vector3.up) * offset;
            var right = Vector3.Cross(Vector3.up, offset).normalized;
            at = center + Quaternion.AngleAxis(-_pitch, right) * offset;
            if (_carCount > 0)
            {
                Vector3 path = at - focus;
                float cap = path.magnitude;
                int hits = Physics.RaycastNonAlloc(focus, path.normalized, _cameraObstacles, cap, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                {
                    var hit = _cameraObstacles[i];
                    if (hit.collider.name == "CoasterSupport") cap = Mathf.Min(cap, Mathf.Max(5, hit.distance - .5f));
                }
                at = focus + path.normalized * cap;
            }
            rotation = Quaternion.LookRotation(focus - at) * Quaternion.AngleAxis(roll, Vector3.forward);
        }

        private void ApplyRidePose(Vector3 at, Quaternion rotation, float fov)
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .10f);
            if (!_cameraInitialized || _snap || DateShotActive)
            {
                _followPosition = at;
                _followVelocity = Vector3.zero;
                _followRotation = rotation;
                _cameraInitialized = true;
                _snap = false;
            }
            else
            {
                _followPosition = ThirdPerson ? Vector3.SmoothDamp(_followPosition, at, ref _followVelocity, .12f, Mathf.Infinity, dt) : at;
                _followRotation = ThirdPerson ? Quaternion.Slerp(_followRotation, rotation, 1 - Mathf.Exp(-dt / .10f)) : rotation;
            }
            if (_transition && !DateShotActive)
            {
                float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - _transitionStarted) / .45f);
                _camera.transform.SetPositionAndRotation(Vector3.Lerp(_transitionFrom, _followPosition, t),
                    Quaternion.Slerp(_rotationFrom, _followRotation, t));
                _camera.fieldOfView = Mathf.Lerp(_fovFrom, fov, t);
                _transition = t < 1;
            }
            else
            {
                _camera.transform.SetPositionAndRotation(_followPosition, _followRotation);
                _camera.fieldOfView = fov;
            }
        }

        private void ReleaseRiders()
        {
            if (_train != null) _train.gameObject.SetActive(false);
            foreach (var (figure, _, _) in _riders)
            {
                figure.gameObject.SetActive(false);
                Kill.It(figure.gameObject);
            }
            foreach (var spot in _temporarySeats) Kill.It(spot.gameObject);
            foreach (var seat in _carouselSeats)
                if (seat != null) seat.localPosition = new Vector3(seat.localPosition.x, 0, seat.localPosition.z);
            _riders.Clear();
            _passengers.Clear();
            _playerRider = null;
        }
    }
}
