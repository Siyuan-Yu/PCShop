using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // Let the edge of the close-up fall into the colours of the character's own painted scene.
    public sealed class DatePortraitImage : RawImage
    {
        private RenderTexture _ground;

        public void LightBackground(RawImage background, Texture painting)
        {
            if (painting == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _ground = RenderTexture.GetTemporary(12, 8, 0, RenderTextureFormat.ARGB32);
            _ground.filterMode = FilterMode.Bilinear;
            _ground.wrapMode = TextureWrapMode.Clamp;
            var previous = RenderTexture.active;
            try { Graphics.Blit(painting, _ground); }
            finally { RenderTexture.active = previous; }
            background.texture = _ground;
        }

        protected override void OnDestroy()
        {
            if (_ground != null) RenderTexture.ReleaseTemporary(_ground);
            base.OnDestroy();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            for (int i = 0; i <= 10; i++)
            {
                float x = i * .1f;
                var ink = color;
                ink.a *= Mathf.SmoothStep(0, 1, Mathf.Min(x, 1 - x) / .22f);
                float px = Mathf.Lerp(rect.xMin, rect.xMax, x);
                mesh.AddVert(new Vector3(px, rect.yMin), ink, new Vector2(x, 0));
                mesh.AddVert(new Vector3(px, rect.yMax), ink, new Vector2(x, 1));
                if (i == 0) continue;
                int v = i * 2;
                mesh.AddTriangle(v - 2, v - 1, v);
                mesh.AddTriangle(v, v - 1, v + 1);
            }
        }
    }
}
