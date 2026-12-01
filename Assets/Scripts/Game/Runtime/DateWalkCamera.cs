using System;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PCShopSell.Game.Runtime
{
    // The establishing shot walks the same bank or trail used by the venue model.
    internal sealed class DateWalkCamera : IDisposable
    {
        private readonly Transform _venue;
        private readonly ParkPondWalk _bank;
        private readonly bool _alongBank;
        private readonly float _depth;
        private readonly GameObject _companion;
        private readonly FigureMotion _pose;
        private readonly Camera _camera;
        private float _lastTime;
        internal readonly RenderTexture Texture;

        public DateWalkCamera(PlaceVisual place, Camera world, GameSession session, string personId)
        {
            _venue = place.Root.transform;
            _depth = (float)place.Place.Depth;
            _alongBank = ParkPondWalk.Applies(place.Place);
            if (_alongBank) _bank = new ParkPondWalk(place.Place.Width, place.Place.Depth);
            _companion = Prims.FigureForPerson(_venue, session.CityPerson(personId).Name, CrowdView.PersonClothing(personId),
                ArtDirection.Cream, 1, personId);
            CityNpcClothing.Apply(_companion, session, personId);
            _pose = _companion.GetComponent<FigureMotion>();
            Texture = new RenderTexture(1280, 720, 24) { name = "ParkDate" };
            _camera = new GameObject("ParkDateCamera").AddComponent<Camera>();
            _camera.CopyFrom(world);
            _camera.enabled = false;
            _camera.orthographic = false;
            _camera.fieldOfView = 43;
            _camera.nearClipPlane = .12f;
            _camera.aspect = 16f / 9f;
            _camera.cullingMask &= ~(1 << ShopBeacon.StreetPropertyEffectLayer);
            _camera.targetTexture = Texture;
            _camera.GetUniversalAdditionalCameraData().renderPostProcessing = world.GetUniversalAdditionalCameraData().renderPostProcessing;
        }

        private Vector3 OnPath(float meters)
        {
            if (!_alongBank) return new Vector3(.1f, .18f, _depth * .4f + meters);
            float angle = -1.03f + meters / (float)_bank.RadiusX;
            var point = _bank.Edge(angle, _bank.WidthAt(angle) * .50f);
            return new Vector3((float)point.X, ParkPondWalk.Top, (float)point.Y);
        }

        public void Render(float t, bool heldHands)
        {
            float travel = 1.9f * Mathf.SmoothStep(0, 1, t / 1.7f);
            Vector3 feet = OnPath(travel);
            Vector3 forward = (OnPath(travel + .1f) - feet).normalized;
            Vector3 eye = OnPath(-3.7f + .7f * Mathf.Clamp01(t / 2.75f)) + Vector3.up * 1.57f;
            float together = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.0f, 4.9f, t));
            eye = Vector3.Lerp(eye, feet - forward * 1.22f + Vector3.up * 1.55f, together);
            Vector3 back = eye - feet;
            back.y = 0;
            _companion.transform.localPosition = feet;
            _companion.transform.localRotation = Quaternion.Slerp(Quaternion.LookRotation(forward), Quaternion.LookRotation(back),
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.30f, 2.52f, t)));
            _pose.Advance(Mathf.Clamp(t - _lastTime, .001f, .1f));
            _lastTime = t;
            float reach = heldHands ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.2f, 5.6f, t)) : 0;
            var palm = feet - forward * .48f + Vector3.up * 1.04f + Vector3.Cross(forward, Vector3.up) * .17f;
            _pose.SetReachPose(_venue.TransformPoint(palm), reach, 0, true);
            Vector3 position = _venue.TransformPoint(eye);
            Vector3 aim = _venue.TransformPoint(feet + Vector3.up * Mathf.Lerp(1.15f, 1.45f - .25f * reach, together) + Vector3.Cross(forward, Vector3.up) * Mathf.Lerp(.32f, .07f, together));
            _camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position, Vector3.up));
            _camera.Render();
        }

        public void Dispose()
        {
            _companion.SetActive(false);
            Kill.It(_companion);
            _camera.targetTexture = null;
            Kill.It(_camera.gameObject);
            Texture.Release();
            Kill.It(Texture);
        }
    }
}
