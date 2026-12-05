using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    internal sealed class MapFogAnimator : IDisposable
    {
        internal const int Layer = 30;
        internal const int LayerMask = 1 << Layer;
        private static readonly int Cloud = Shader.PropertyToID("_Cloud");
        private static readonly int Weather = Shader.PropertyToID("_Weather");
        private static readonly int Hole = Shader.PropertyToID("_Hole");
        private static readonly int Core = Shader.PropertyToID("_Core");
        private static readonly int Drift = Shader.PropertyToID("_Drift");
        private readonly GameObject _root;
        private readonly Material _material;
        private readonly Mesh _quad;
        private readonly Action _invalidate;
        private readonly List<MapFogCluster> _clusters = new();
        private readonly MaterialPropertyBlock _paint = new();
        private float _nextFrame, _revealAge;
        private int _revealTier;

        internal MapFogAnimator(Transform world, Camera camera, IReadOnlyList<Bounds?> districts,
            int unlocked, int revealTier, Vector3 player, Action invalidate)
        {
            _invalidate = invalidate;
            _revealTier = revealTier;
            _material = Resources.Load<Material>("MapFog/MapFog");
            if (_material == null || !_material.shader.isSupported) return;
            var clouds = new[] { Resources.Load<Texture2D>("MapFog/cloud_soft_01"),
                Resources.Load<Texture2D>("MapFog/cloud_soft_02"), Resources.Load<Texture2D>("MapFog/cloud_soft_03") };
            if (clouds[0] == null || unlocked >= 3 && revealTier < 0) return;
            _root = new GameObject("MapFog") { layer = Layer };
            _root.transform.SetParent(world, true);
            _root.SetActive(false);
            _quad = new Mesh { name = "Map cloud sheet" };
            _quad.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f),
                new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            _quad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _quad.RecalculateBounds();
            var random = new System.Random(7201);
            for (int tier = 1; tier <= 3; tier++)
            {
                if ((tier <= unlocked && tier != revealTier) || districts[tier] is not Bounds bounds) continue;
                float height = bounds.max.y + 20f;
                var at = bounds.center;
                var forward = camera.transform.forward;
                at += forward * ((height - bounds.center.y * .5f) / forward.y);
                at.y = height;
                var holeCenter = player + forward * ((height - player.y) / forward.y);
                bool hole = tier > unlocked && player.x >= bounds.min.x && player.x <= bounds.max.x
                    && player.z >= bounds.min.z && player.z <= bounds.max.z;
                var group = new GameObject("MapFogCluster_" + tier) { layer = Layer };
                group.transform.SetParent(_root.transform, true);
                var field = new MapFogCluster(tier, group, at,
                    hole ? new Vector4(holeCenter.x, holeCenter.z, 1, 0) : Vector4.zero);
                _clusters.Add(field);
                float spanX = bounds.size.x;
                float spanZ = bounds.size.z;
                Add(field, clouds[tier - 1], at, new Vector2(spanX + 156, spanZ + 156), 0, true);
                // The soft fill hides streets continuously. These smaller, irregular clouds give
                // its bank a silhouette without requiring a renderer for every block of the district.
                for (int i = 0; i < 11; i++)
                {
                    float angle = i * Mathf.PI * 2 / 11;
                    float rim = i % 3 == 0 ? .48f : .40f;
                    var edge = new Vector3(Mathf.Sin(angle) * spanX * rim, 1 + i * .03f, Mathf.Cos(angle) * spanZ * rim);
                    edge.x += Range(-19, 19);
                    edge.z += Range(-19, 19);
                    float size = Range(85, 140);
                    Add(field, clouds[i % 3], at + edge, new Vector2(size, size * Range(.76f, 1.2f)), angle, false);
                }
            }
            Paint(0);

            float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

            void Add(MapFogCluster cluster, Texture2D texture, Vector3 at, Vector2 size, float angle, bool fill)
            {
                var plane = new GameObject(fill ? "Cloud bank" : "Cloud edge", typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layer };
                plane.transform.SetParent(cluster.Root.transform, true);
                plane.transform.position = at;
                plane.transform.localScale = new Vector3(size.x, 1, size.y);
                plane.GetComponent<MeshFilter>().sharedMesh = _quad;
                var renderer = plane.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                cluster.Clouds.Add(new CloudSheet(renderer, texture ?? clouds[0], at,
                    new Vector3(Mathf.Cos(angle + .9f), 0, Mathf.Sin(angle + .9f)), Range(4, 8),
                    Range(.4f, 1.2f), Range(6, 10), Range(0, 6.28f), fill,
                    new Vector2(Mathf.Clamp01((size.x - 156) / size.x), Mathf.Clamp01((size.y - 156) / size.y))));
            }
        }

        internal void SetVisible(bool value)
        {
            if (_root != null) _root.SetActive(value);
        }

        internal void Tick()
        {
            if (_clusters.Count == 0 || !Application.isPlaying || Application.isBatchMode || Time.unscaledTime < _nextFrame) return;
            _nextFrame = Time.unscaledTime + (_revealTier >= 0 ? .042f : .14f);
            Paint(Time.unscaledTime);
            _invalidate();
        }

        internal void Dissolve(int tier, float age)
        {
            _revealAge = age;
            if (age >= 3.2f)
            {
                for (int i = _clusters.Count - 1; i >= 0; i--)
                {
                    if (_clusters[i].Tier != tier) continue;
                    _clusters[i].Root.SetActive(false);
                    Kill.It(_clusters[i].Root);
                    _clusters.RemoveAt(i);
                }
                _revealTier = -1;
            }
            Paint(Time.unscaledTime);
            _invalidate();
        }

        private void Paint(float time)
        {
            foreach (var field in _clusters)
            foreach (var sheet in field.Clouds)
            {
                float fade = 0;
                var travel = sheet.Direction * (sheet.Radius * Mathf.Sin(time * sheet.Speed / sheet.Radius + sheet.Phase));
                if (sheet.Fill) travel *= .15f;
                if (_revealTier == field.Tier)
                {
                    float delay = sheet.Fill ? 0 : Mathf.Repeat(sheet.Phase, .6f);
                    fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.30f + delay, 2.2f + delay * .5f, _revealAge));
                    var away = sheet.Origin - field.Center;
                    away.y = 0;
                    travel += away.normalized * Mathf.Lerp(18, 30, sheet.Phase / 6.28f) * fade;
                }
                sheet.Renderer.transform.position = sheet.Origin + travel;
                float breath = 1 + .06f * Mathf.Sin(time * 6.283185f / sheet.Period + sheet.Phase);
                _paint.SetTexture(Cloud, sheet.Texture);
                _paint.SetVector(Weather, new Vector4((sheet.Fill ? .92f : .56f) * (1 - fade) * breath, sheet.Fill ? 1 : 0, 0, 0));
                _paint.SetVector(Hole, field.Hole);
                _paint.SetVector(Core, sheet.Core);
                _paint.SetVector(Drift, new Vector4(.018f * Mathf.Sin(time * .27f + sheet.Phase),
                    .018f * Mathf.Cos(time * .22f + sheet.Phase), 0, 0));
                sheet.Renderer.SetPropertyBlock(_paint);
            }
        }

        public void Dispose()
        {
            SetVisible(false);
            if (_root != null) Kill.It(_root);
            if (_quad != null) Kill.It(_quad);
            _clusters.Clear();
        }

        private sealed class MapFogCluster
        {
            internal readonly List<CloudSheet> Clouds = new(12);
            internal readonly int Tier;
            internal readonly GameObject Root;
            internal readonly Vector3 Center;
            internal readonly Vector4 Hole;
            internal MapFogCluster(int tier, GameObject root, Vector3 center, Vector4 hole)
            { Tier = tier; Root = root; Center = center; Hole = hole; }
        }

        private sealed class CloudSheet
        {
            internal readonly MeshRenderer Renderer;
            internal readonly Texture2D Texture;
            internal readonly Vector3 Origin, Direction;
            internal readonly float Radius, Speed, Period, Phase;
            internal readonly bool Fill;
            internal readonly Vector2 Core;
            internal CloudSheet(MeshRenderer renderer, Texture2D texture, Vector3 origin, Vector3 direction,
                float radius, float speed, float period, float phase, bool fill, Vector2 core)
            {
                Renderer = renderer; Texture = texture; Origin = origin; Direction = direction;
                Radius = radius; Speed = speed; Period = period; Phase = phase; Fill = fill; Core = core;
            }
        }
    }
}
