using System;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [Serializable]
    public sealed class PartnerDateRigEye
    {
        public float x, y, width, height;
        public Rect Bounds => new(x, y, width, height);
    }

    [Serializable]
    public sealed class PartnerDateRigProfile
    {
        public Vector2 headPivot, bodyNeck, bodyShoulder, upperPivot, upperEnd, forearmPivot, secondForearmPivot;
        public PartnerDateRigEye leftEye, rightEye;
        public float headScale = .8f, armScale = .65f;
        public Vector2 shoulderAngles = new(-4, -18), elbowAngles = new(4, 10);
        public Vector2 secondShoulderAngles = new(-5, -13), secondElbowAngles = new(3, 12);
        public float gestureStart = 2.1f, gestureEnd = 4.7f, headTilt = -.9f;
        public float framingScale = 1.28f;
        public bool neckBehindCollar;
    }

    public sealed class PartnerDateRig : MonoBehaviour
    {
        private RectTransform _viewport, _canvas, _person, _head, _shoulder, _elbow;
        private RawImage _leftEye, _rightEye;
        private PartnerDateRigProfile _profile;
        private int _chapter;
        private Material _cutout;
        private float _clock;
        public bool AutoPlay;

        public static PartnerDateRig Create(RectTransform parent, string person, int chapter, string variant = null)
        {
            string stem = person + (string.IsNullOrEmpty(variant) ? "" : "_" + variant);
            var sheet = Resources.Load<Texture2D>("EventCg/DateRig/" + stem + "_puppet");
            var data = Resources.Load<TextAsset>("EventCg/DateRig/" + person + "_rig");
            if (sheet == null || data == null) return null;
            var profile = JsonUtility.FromJson<PartnerDateRigProfile>(data.text);
            if (profile == null) return null;
            var view = Ui.Rect(parent, "PersonalJointAnimation").Fill();
            var fit = view.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9;
            view.gameObject.AddComponent<RectMask2D>();
            var rig = view.gameObject.AddComponent<PartnerDateRig>();
            rig._profile = profile; rig._chapter = Mathf.Clamp(chapter, 0, 1); rig._viewport = view;
            var shader = Resources.Load<Shader>("Shaders/DateRigCutout");
            if (shader != null) rig._cutout = new Material(shader);
            rig._canvas = Joint(view, "DesignCanvas", Vector2.zero);
            rig._canvas.sizeDelta = new Vector2(1280, 720);
            var background = Image(rig._canvas, "ScenePlate", sheet,
                new Rect(.5f, .109375f, .25f, .28125f), new Vector2(1280, 720), new Vector2(.5f, .5f));
            rig._person = Joint(rig._canvas, "Breathing", new Vector2(-640, 360));
            Vector2 bodyOrigin = new(689 - profile.bodyNeck.x, -400 + profile.bodyNeck.y);
            rig._shoulder = Joint(rig._person, "Shoulder", bodyOrigin + Flip(profile.bodyShoulder));
            rig.Piece(rig._shoulder, sheet, 3, profile.upperPivot, profile.armScale);
            rig._elbow = Joint(rig._shoulder, "Elbow", Flip(profile.upperEnd - profile.upperPivot) * profile.armScale);
            rig._head = Joint(rig._person, "Neck", new Vector2(689, -400));
            rig.Piece(rig._head, sheet, 1, profile.headPivot, profile.headScale);
            rig._leftEye = rig.Eye(sheet, profile.leftEye);
            rig._rightEye = rig.Eye(sheet, profile.rightEye);
            var torso = rig.Piece(rig._person, sheet, 0, Vector2.zero, 1);
            torso.anchoredPosition = bodyOrigin;
            if (!profile.neckBehindCollar) torso.SetAsFirstSibling();
            rig._shoulder.SetAsLastSibling();
            Vector2 forearmPivot = rig._chapter == 1 && profile.secondForearmPivot != Vector2.zero ? profile.secondForearmPivot : profile.forearmPivot;
            rig.Piece(rig._elbow, sheet, 4 + rig._chapter, forearmPivot, profile.armScale);
            rig.Draw(0);
            return rig;
        }

        private static Vector2 Flip(Vector2 p) => new(p.x, -p.y);
        private static RectTransform Joint(RectTransform parent, string name, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = Vector2.zero; rect.anchoredPosition = position;
            return rect;
        }

        private static RectTransform Image(RectTransform parent, string name, Texture sheet, Rect uv, Vector2 size, Vector2 pivot)
        {
            var rect = Joint(parent, name, Vector2.zero);
            rect.sizeDelta = size; rect.pivot = pivot;
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = sheet; image.uvRect = uv; image.raycastTarget = false;
            return rect;
        }

        private RectTransform Piece(RectTransform parent, Texture sheet, int cell, Vector2 pivot, float scale)
        {
            var rect = Image(parent, "Piece" + cell, sheet,
                new Rect(cell % 4 * .25f, (1 - cell / 4) * .5f, .25f, .5f),
                Vector2.one * (512 * scale), new Vector2(pivot.x / 512, 1 - pivot.y / 512));
            if (_cutout != null) rect.GetComponent<RawImage>().material = _cutout;
            return rect;
        }

        private RawImage Eye(Texture sheet, PartnerDateRigEye settings)
        {
            Rect source = settings?.Bounds ?? new Rect(0, 0, 0, 0);
            var rect = Joint(_head, "Eyelid", Flip(source.center - _profile.headPivot) * _profile.headScale);
            rect.sizeDelta = source.size * _profile.headScale;
            var image = rect.gameObject.AddComponent<SingerEyePatch>();
            image.texture = sheet;
            image.uvRect = new Rect(.5f + source.x / 2048, 1 - source.yMax / 1024, source.width / 2048, source.height / 1024);
            image.raycastTarget = false;
            return image;
        }

        private static float Ease(float time, float start, float end)
        {
            float u = Mathf.Clamp01((time - start) / Mathf.Max(.01f, end - start));
            return u * u * u * (u * (u * 6 - 15) + 10);
        }

        public void Draw(float time)
        {
            _canvas.localScale = Vector3.one * (_viewport.rect.width / 1280);
            float gesture = Ease(time, _profile.gestureStart, _profile.gestureEnd);
            float after = Mathf.Max(0, time - _profile.gestureEnd);
            float settle = Mathf.Exp(-after * 3) * Mathf.Sin(after * 5) * .2f;
            var shoulder = _chapter == 0 ? _profile.shoulderAngles : _profile.secondShoulderAngles;
            var elbow = _chapter == 0 ? _profile.elbowAngles : _profile.secondElbowAngles;
            _shoulder.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(shoulder.x, shoulder.y, gesture));
            _elbow.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(elbow.x, elbow.y, gesture) + settle);
            float breath = Mathf.Sin(time * 1.35f);
            // Fixed conversational close-up: keep the face in place, with elbow overlaps below the frame.
            float framing = Mathf.Max(1, _profile.framingScale);
            _person.localScale = Vector3.one * framing;
            _person.anchoredPosition = new Vector2(-640 - 689 * (framing - 1), 360 + 260 * (framing - 1) + breath * .75f);
            float nod = Ease(time, 1.1f, 2.3f) - Ease(time, 4.8f, 6.5f);
            _head.localRotation = Quaternion.Euler(0, 0, _profile.headTilt * nod + breath * .09f);
            float blink = SingerDateRig.IdleBlink(time);
            _leftEye.color = _rightEye.color = new Color(1, 1, 1, blink);
        }

        private void Update()
        {
            if (!AutoPlay || !Application.isFocused) return;
            _clock += Mathf.Min(Time.unscaledDeltaTime, .1f);
            Draw(_clock);
        }

        private void OnDestroy() { if (_cutout != null) DestroyImmediate(_cutout); }
    }
}
