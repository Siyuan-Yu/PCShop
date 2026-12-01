using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // Limited cel animation: every displayed image is a drawn pose, never a warped blend.
    public sealed class DateMotionImage : RawImage
    {
        // Hold the anticipation, show the short gesture, then retain its result.
        private static readonly float[] PoseStarts = { 0f, .36f, .50f, .64f, .78f, .92f, 1.06f, 1.24f };
        private int _chapter;
        private int _pose = -1;
        public bool AutoPlay;
        private float _clock;

        private void Update()
        {
            if (!AutoPlay || !Application.isFocused) return;
            _clock += Mathf.Min(Time.unscaledDeltaTime, .1f);
            Draw(_clock);
        }

        public bool Load(string person, int chapter, string variant = null)
        {
            string asset = person + (string.IsNullOrEmpty(variant) ? "" : "_" + variant);
            texture = Resources.Load<Texture2D>("EventCg/DateMotion/" + asset);
            if (texture == null) return false;
            _chapter = Mathf.Clamp(chapter, 0, 1);
            _clock = 0;
            _pose = -1;
            material = null;
            raycastTarget = false;
            Draw(0);
            return true;
        }

        public void Draw(float time)
        {
            int pose = 0;
            for (int i = 1; i < PoseStarts.Length && time >= PoseStarts[i]; i++) pose = i;
            if (_pose == pose) return;
            _pose = pose;
            int frame = _chapter * 8 + pose;
            uvRect = new Rect(frame % 4 * .25f, (3 - frame / 4) * .25f, .25f, .25f);
        }
    }
}
