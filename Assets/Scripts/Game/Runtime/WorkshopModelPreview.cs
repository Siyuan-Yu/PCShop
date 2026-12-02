using System;
using System.IO;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed class WorkshopModelPreview : IDisposable
    {
        private const int Layer = 30;
        private readonly GameObject _root, _model;
        private readonly Camera _camera;
        private readonly Bounds _bounds;
        internal RenderTexture Image { get; }

        internal WorkshopModelPreview(string path)
        {
            var parts = WorkshopMesh.Load(path);
            _model = WorkshopLibrary.CreateModel(parts, Path.GetFileNameWithoutExtension(path));
            WorkshopMesh.Release(parts, keepTextures: true);
            _model.layer = Layer;
            _root = new GameObject("工坊模型预览");
            _root.transform.position = new Vector3(4200, 80, 4200);
            _model.transform.SetParent(_root.transform, false);
            _bounds = _model.GetComponent<MeshFilter>().sharedMesh.bounds;

            var cameraObject = new GameObject("工坊预览相机");
            cameraObject.transform.SetParent(_root.transform, false);
            _camera = cameraObject.AddComponent<Camera>();
            Image = new RenderTexture(720, 420, 16) { name = "工坊模型预览", antiAliasing = 2 };
            _camera.enabled = false;
            _camera.cullingMask = 1 << Layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = ArtDirection.Hex("E7E1D1");
            _camera.orthographic = true;
            _camera.aspect = 720f / 420f;
            _camera.orthographicSize = Mathf.Max(.07f, _bounds.extents.magnitude * .94f);
            _camera.nearClipPlane = .01f;
            _camera.farClipPlane = 100;
            _camera.targetTexture = Image;
            var lightObject = new GameObject("工坊预览灯");
            lightObject.transform.SetParent(_root.transform, false);
            lightObject.transform.localPosition = _bounds.center + new Vector3(2, 4, 4) * Mathf.Max(.4f, _bounds.extents.magnitude);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.cullingMask = 1 << Layer;
            light.range = 30;
            light.intensity = 4;
        }

        internal void Draw(float angle)
        {
            Vector3 center = _root.transform.TransformPoint(_bounds.center);
            _camera.transform.position = center + Quaternion.Euler(0, angle, 0) * new Vector3(1, .68f, 1.9f)
                * Mathf.Max(.2f, _bounds.extents.magnitude * 1.85f);
            _camera.transform.LookAt(center);
            _camera.Render();
        }

        public void Dispose()
        {
            _camera.targetTexture = null;
            Image.Release();
            Kill.It(Image);
            WorkshopLibrary.ReleaseModel(_model);
            Kill.It(_root);
        }
    }
}
