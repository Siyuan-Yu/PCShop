using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // A single illustrated puppet. Parent joints keep the grip and elbow connected throughout the gesture.
    public sealed class SingerDateRig : MonoBehaviour
    {
        private RectTransform _viewport, _canvas, _person, _head, _shoulder, _elbow;
        private RawImage _leftEye, _rightEye;
        private float _clock;
        private int _chapter;
        public bool AutoPlay;

        public static SingerDateRig Create(RectTransform parent, int chapter = 0)
        {
            var parts = Resources.Load<Texture2D>("EventCg/DateRig/life_singer_parts");
            var room = Resources.Load<Texture2D>("EventCg/DateRig/life_singer_room");
            if (parts == null || room == null) return null;
            var viewport = Ui.Rect(parent, "SingerJointAnimation").Fill();
            var fitting = viewport.gameObject.AddComponent<AspectRatioFitter>();
            fitting.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitting.aspectRatio = 16f / 9;
            viewport.gameObject.AddComponent<RectMask2D>();
            var rig = viewport.gameObject.AddComponent<SingerDateRig>();
            rig._chapter = Mathf.Clamp(chapter, 0, 1);
            rig._viewport = viewport;
            rig._canvas = Joint(viewport, "DesignCanvas", Vector2.zero);
            rig._canvas.sizeDelta = new Vector2(1280, 720);
            var background = Picture(rig._canvas, "LockedRoom", room, new Rect(0, 0, 1, 1), new Vector2(1280, 720), new Vector2(.5f, .5f));
            background.anchoredPosition = Vector2.zero;
            rig._person = Joint(rig._canvas, "BodyAndBreathing", new Vector2(-640, 360));

            rig._shoulder = Joint(rig._person, "RightShoulder", new Vector2(522, -460));
            var sleeve = Piece(rig._shoulder, "UpperSleeve", parts, 3, new Vector2(230, 70), .65f);
            sleeve.anchoredPosition = Vector2.zero;
            rig._elbow = Joint(rig._shoulder, "RightElbow", new Vector2(0, -242));

            rig._head = Joint(rig._person, "Neck", new Vector2(689, -425));
            Piece(rig._head, "UnchangingHead", parts, 1, new Vector2(278, 372), 1f);
            rig._leftEye = Eye(rig._head, parts, new Rect(172, 207, 94, 48));
            rig._rightEye = Eye(rig._head, parts, new Rect(280, 188, 89, 48));
            var torso = Piece(rig._person, "BlouseAndScore", parts, 0, Vector2.zero, 1f);
            torso.anchoredPosition = new Vector2(430, -300);
            // Forearm is rendered last; the hand and microphone are one immutable drawing.
            rig._elbow.SetAsLastSibling();
            // Use a front layer for the elbow group while preserving its actual shoulder parent.
            rig._shoulder.SetAsLastSibling();
            Piece(rig._elbow, "ForearmGripMicrophone", parts, 4, new Vector2(118, 452), .65f);
            rig.Draw(0);
            return rig;
        }

        private static RectTransform Joint(RectTransform parent, string name, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = position;
            return rect;
        }

        private static RectTransform Picture(RectTransform parent, string name, Texture texture, Rect uv, Vector2 size, Vector2 pivot)
        {
            var rect = Joint(parent, name, Vector2.zero);
            rect.pivot = pivot;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.uvRect = uv;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Piece(RectTransform parent, string name, Texture atlas, int cell, Vector2 pivot, float scale)
        {
            return Picture(parent, name, atlas, new Rect(cell % 3 / 3f, 1 - (cell / 3 + 1) / 2f, 1f / 3, .5f),
                Vector2.one * (512 * scale), new Vector2(pivot.x / 512, 1 - pivot.y / 512));
        }

        private static RawImage Eye(RectTransform head, Texture atlas, Rect source)
        {
            var rect = Joint(head, "BlinkPatch", new Vector2(source.center.x - 278, 372 - source.center.y));
            rect.sizeDelta = source.size;
            var image = rect.gameObject.AddComponent<SingerEyePatch>();
            image.texture = atlas;
            image.uvRect = new Rect((1024 + source.x) / 1536, 1 - source.yMax / 1024, source.width / 1536, source.height / 1024);
            image.raycastTarget = false;
            return image;
        }

        private void Update()
        {
            if (!AutoPlay || !Application.isFocused) return;
            _clock += Mathf.Min(Time.unscaledDeltaTime, .1f);
            Draw(_clock);
        }

        private static float Ease(float time, float start, float end)
        {
            float u = Mathf.Clamp01((time - start) / (end - start));
            return u * u * u * (u * (u * 6 - 15) + 10);
        }

        public void Draw(float time)
        {
            if (_canvas == null) return;
            _canvas.localScale = Vector3.one * (_viewport.rect.width / 1280f);
            float offer = Ease(time, 2.1f, 4.7f);
            float settle = Mathf.Exp(-Mathf.Max(0, time - 4.7f) * 3) * Mathf.Sin(Mathf.Max(0, time - 4.7f) * 5) * .3f;
            float breath = Mathf.Sin(time * 1.35f);
            _person.anchoredPosition = new Vector2(-640, 360 + breath * .75f);
            _shoulder.localRotation = Quaternion.Euler(0, 0, -4 - offer * (_chapter == 0 ? 20 : 6));
            _elbow.localRotation = Quaternion.Euler(0, 0, 4 + offer * (_chapter == 0 ? 6 : -49) + settle);
            float nod = Ease(time, 1.1f, 2.3f) - Ease(time, 4.8f, 6.5f);
            _head.localRotation = Quaternion.Euler(0, 0, -.9f * nod + breath * .09f);
            // Local eyelid patches replace only the eyes; face/hair never switch to a different drawing.
            float blink = IdleBlink(time);
            var eyeColor = new Color(1, 1, 1, Mathf.Clamp01(blink));
            _leftEye.color = _rightEye.color = eyeColor;
        }

        // Repeat only the idle blink schedule; never restart the arm gesture or head movement.
        internal static float IdleBlink(float time)
        {
            float cycle = Mathf.Repeat(Mathf.Max(0, time), 12f);
            return Mathf.Clamp01(Blink(cycle, 1.36f) + Blink(cycle, 6.12f) + Blink(cycle, 10.34f));
        }

        private static float Blink(float time, float start)
            => Ease(time, start, start + .06f) * (1 - Ease(time, start + .12f, start + .22f));
    }

    // Soft skin-colored margins conceal the original open eyes without changing the rest of the face.
    public sealed class SingerEyePatch : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            const int segments = 32;
            void Vertex(Vector2 p, float alpha)
            {
                var tint = color; tint.a *= alpha;
                mesh.AddVert(new Vector3(rect.xMin + p.x * rect.width, rect.yMin + p.y * rect.height), tint,
                    new Vector2(uvRect.x + p.x * uvRect.width, uvRect.y + p.y * uvRect.height));
            }
            Vertex(new Vector2(.5f, .5f), 1);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * 2 * Mathf.PI / segments, r = ring == 0 ? .40f : .5f;
                    Vertex(new Vector2(.5f + Mathf.Cos(angle) * r, .5f + Mathf.Sin(angle) * r), ring == 0 ? 1 : 0);
                }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                mesh.AddTriangle(0, 1 + i, 1 + next);
                mesh.AddTriangle(1 + i, 1 + segments + i, 1 + segments + next);
                mesh.AddTriangle(1 + i, 1 + segments + next, 1 + next);
            }
        }
    }
}
