using System;
using System.Collections;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 播放短音效。优先读取 Resources/Sfx/&lt;枚举名&gt; 的音频文件（由 tools/audio/render_sfx.py 生成），
    /// 找不到时，最早的 23 个音效退回到程序合成版本。
    /// 枚举与每个音效的音量、冷却在 SoundFx.Catalog.g.cs（自动生成）。
    /// 音量与静音存在 PlayerPrefs，菜单里可调。批处理（自动测试）下不出声。
    /// </summary>
    public static partial class SoundFx
    {
        private const string MuteKey = "pcss_sfx_mute";
        private const string VolumeKey = "pcss_sfx_volume";
        private const int Rate = 44100;

        private static AudioSource _source;
        private static readonly AudioClip[] Clips = new AudioClip[Enum.GetValues(typeof(Sfx)).Length];
        private static readonly float[] NextPlayTime = new float[Clips.Length];
        private static int _suppression, _buttonDepth;
        private static Sfx? _buttonCue;

        internal static IDisposable Suppress()
        {
            _suppression++;
            return new AudioSuppression();
        }

        private sealed class AudioSuppression : IDisposable
        {
            public void Dispose() => _suppression--;
        }

        internal static void BeginButtonAudio()
        {
            if (_buttonDepth++ == 0) _buttonCue = null;
        }

        internal static void EndButtonAudio(Sfx? fallback)
        {
            if (--_buttonDepth != 0) return;
            var cue = _buttonCue ?? fallback;
            _buttonCue = null;
            if (cue.HasValue) Play(cue.Value);
        }

        private static int ButtonPriority(Sfx cue) => cue switch
        {
            Sfx.WindowClose => 1,
            Sfx.WindowOpen => 2,
            Sfx.Confirm or Sfx.Cancel or Sfx.TabSwitch => 3,
            Sfx.PopupAlert or Sfx.Notification => 4,
            _ => 5
        };

#if UNITY_EDITOR
        internal static void PlayPreview(AudioSource source, Sfx cue)
        {
            var clip = Clips[(int)cue] ??= Load(cue);
            if (clip != null) source.PlayOneShot(clip, Tuning(cue).gain);
        }
#endif

        /// <summary>在加载遮罩下逐帧准备音效，不播放声音，不修改音量、静音或冷却状态。</summary>
        public static IEnumerator Prewarm()
        {
            for (int i = 0; i < Clips.Length; i++)
            {
                if (Clips[i] != null) continue;
                Clips[i] = Load((Sfx)i);
                yield return null;
            }
        }

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
                if (value && _source != null) _source.Stop();
            }
        }

        /// <summary>0 ~ 1，默认 0.6。</summary>
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.6f));
            set
            {
                float volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, volume);
                if (_source != null) _source.volume = volume;
            }
        }

        public static void Play(Sfx sfx)
        {
            if (!Application.isPlaying || Application.isBatchMode || _suppression > 0) return;
            if (_buttonDepth > 0)
            {
                if (!_buttonCue.HasValue || ButtonPriority(sfx) >= ButtonPriority(_buttonCue.Value))
                    _buttonCue = sfx;
                return;
            }
            int index = (int)sfx;
            float now = Time.unscaledTime;
            if (now < NextPlayTime[index] || Muted || Volume <= 0.001f) return;
            var (gain, cooldown) = Tuning(sfx);
            NextPlayTime[index] = now + cooldown;

            if (_source == null)
            {
                var go = new GameObject("SoundFx");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
                _source.volume = Volume;
            }
            AudioClip clip = Clips[index];
            if (clip == null)
                using (PCShopSell.Core.Common.RuntimePerformanceProbe.Measure("Audio.BuildClip."+sfx))
                    clip = Clips[index] = Load(sfx);
            if (clip != null) _source.PlayOneShot(clip, gain);
        }

        /// <summary>读音频文件；没有文件时，原有的 23 个音效退回程序合成，新增的返回 null（不出声）。</summary>
        private static AudioClip Load(Sfx sfx)
        {
            var clip = Resources.Load<AudioClip>("Sfx/" + sfx);
            if (clip != null) return clip;
            return sfx <= Sfx.TyreScrub ? Make(sfx) : null;
        }

        private static AudioClip Make(Sfx sfx)
        {
            switch (sfx)
            {
                case Sfx.PartLatch:
                    return Build("part-latch", .14f, t => .52f * Tone(510, t, 110)
                        + .8f * Chime(1240, t, .033f, 86) + .29f * Bite(t, .025f, .025f));
                case Sfx.BoxOpen:
                    return Build("box-open", .52f, t => .42f * Bite(t, 0, .26f)
                        + .52f * Bite(t, .14f, .24f) + .48f * Chime(155, t, .36f, 38));
                case Sfx.StockThud:
                    return Build("stock-thud", .22f, t => .84f * Tone(114, t, 29) + .37f * Bite(t, 0, .09f));
                case Sfx.FloatSplash:
                    return Build("float-splash", .34f, t => .7f * Bite(t, 0, .13f)
                        + .48f * Chime(530, t, .05f, 35) + .32f * Chime(780, t, .14f, 42));
                case Sfx.FishBite:
                    return Build("fish-bite", .25f, t => .62f * Tone(760, t, 34) + .74f * Chime(965, t, .09f, 38));
                case Sfx.Reel:
                    return Build("reel", .27f, t => .62f * Tone(930, t % .046f, 94) * Mathf.Exp(-6 * t));
                case Sfx.Paddle:
                    return Build("paddle", .49f, t => .64f * Tone(158, t, 24)
                        + .7f * Bite(t, .025f, .32f) + .29f * Bite(t, .31f, .14f));
                case Sfx.TyreScrub:
                    return Build("tyre-scrub",.26f,t=>Mathf.Sin(Mathf.PI*t/.26f) *
                        (.34f*Mathf.Sin(2*Mathf.PI*(690*t+210*t*t))+.18f*Noise(t,3800)));
                case Sfx.Kick:
                    return Build("football-kick", .23f, t => .85f * Tone(88, t, 24)
                        + .44f * Bite(t, 0, .065f) + .28f * Tone(207, t, 46));
                case Sfx.Click:
                    return Build("click", 0.045f, t => 0.35f * Tone(1040, t, 70) + 0.65f * Tone(560, t, 85));
                case Sfx.Coin:
                    return Build("coin", 0.25f, t => 0.75f * Tone(1319, t, 23) + Chime(1760, t, 0.065f, 22));
                case Sfx.Bell:
                    return Build("bell", 0.50f, t => 0.75f * Chime(880, t, 0, 10) + 0.55f * Chime(659, t, 0.11f, 12));
                case Sfx.Error:
                    return Build("error", 0.17f, t => 0.6f * Tone(311, t, 22) + 0.6f * Chime(220, t, 0.055f, 26));
                case Sfx.Purchase:
                    return Build("purchase", 0.24f, t => 0.75f * Chime(523, t, 0, 22) + 0.75f * Chime(698, t, 0.068f, 19));
                case Sfx.Arrival:
                    return Build("arrival", 0.28f, t => 0.65f * Chime(784, t, 0, 17) + 0.55f * Chime(659, t, 0.085f, 16));
                case Sfx.Notification:
                    return Build("notification", 0.19f, t => 0.7f * Chime(880, t, 0, 20) + 0.6f * Chime(1047, t, 0.065f, 22));
                case Sfx.PhoneRing:
                    return Build("phone-ring", .72f, t => .58f * Chime(740, t, 0, 11)
                        + .48f * Chime(988, t, .115f, 12) + .48f * Chime(740, t, .34f, 14)
                        + .40f * Chime(988, t, .455f, 15));
                case Sfx.ShopGuestLeaves:
                    return Build("shop-door-out", 0.33f, t => 0.62f * Chime(587, t, 0, 15)
                        + 0.30f * Chime(440, t, 0.09f, 17) + 0.52f * Chime(110, t, 0.12f, 35));
                case Sfx.Cooking:
                    return Build("pan-sizzle", 0.85f, t =>
                    {
                        float sizzle = Noise(t, Rate) * (0.34f + 0.14f * Mathf.Sin(t * 38f)) + 0.10f * Noise(t, 8300);
                        float envelope = Mathf.Min(1f, t * 16f) * Mathf.Clamp01((.85f - t) * 5f);
                        return sizzle * envelope + 0.28f * Chime(1020, t, .14f, 47) + 0.20f * Chime(760, t, .58f, 42);
                    });
                case Sfx.Dining:
                    return Build("dining", 0.65f, t => 0.40f * Chime(1680, t, 0, 54) + 0.25f * Chime(2180, t, 0.09f, 58)
                        + 0.35f * Bite(t, .19f, .14f) + 0.29f * Bite(t, .39f, .15f));
                case Sfx.CatMeow:
                    return Build("cat-meow", .78f, t =>
                    {
                        const float length = .78f;
                        float u = t / length;
                        // 连续滑音与谐波形成短促的“喵呜”，首尾包络避免爆音。
                        float phase = 2 * Mathf.PI * (420 * t + 180 * length / Mathf.PI * (1 - Mathf.Cos(Mathf.PI * u)) - 60 * t * t / length);
                        float vowel = Mathf.Sin(phase) * .52f + Mathf.Sin(phase * 2) * (.36f - .16f * u)
                            + Mathf.Sin(phase * 3) * .16f + Mathf.Sin(phase * 5) * .06f;
                        return Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * u)), .8f) * vowel;
                    });
                case Sfx.DogBark:
                    return Build("dog-bark", .52f, t => Bark(t, 0) + .72f * Bark(t, .27f));
                default:
                    return Build("success", 0.39f, t => 0.7f * Chime(523, t, 0, 15) + 0.7f * Chime(659, t, 0.065f, 15)
                        + 0.7f * Chime(784, t, 0.13f, 15) + 0.65f * Chime(1047, t, 0.196f, 13));
            }
        }

        private static float Bark(float t, float start)
        {
            float elapsed = t - start;
            if (elapsed < 0 || elapsed >= .22f) return 0;
            float phase = 2 * Mathf.PI * (190 * elapsed - 160 * elapsed * elapsed);
            float voice = Mathf.Sin(phase) * .38f + Mathf.Sin(phase * 2) * .22f
                + Mathf.Sin(phase * 3) * .18f + Noise(t, 3800) * .25f;
            return Mathf.Min(1, elapsed * 100) * Mathf.Exp(-elapsed * 13) * voice;
        }

        private static float Bite(float t, float start, float length)
        {
            float elapsed = t - start;
            if (elapsed < 0 || elapsed >= length) return 0;
            return Mathf.Sin(Mathf.PI * elapsed / length) * (0.58f * Noise(t, 4500) + 0.42f * Noise(t, 1800));
        }

        private static float Noise(float t, int samplesPerSecond)
        {
            uint bits = (uint)(t * samplesPerSecond);
            bits = unchecked((bits ^ (bits >> 16)) * 0x7FEB352DU);
            bits = unchecked((bits ^ (bits >> 15)) * 0x846CA68BU);
            return ((bits ^ (bits >> 16)) & 0xFFFFU) / 32767.5f - 1f;
        }

        private static float Chime(float freq, float t, float start, float decay)
        {
            float elapsed = t - start;
            return elapsed < 0 ? 0 : Tone(freq, elapsed, decay) + 0.20f * Tone(2 * freq, elapsed, decay * 1.5f);
        }

        /// <summary>带指数衰减的正弦。</summary>
        private static float Tone(float freq, float t, float decay) => Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-decay * t);

        private static AudioClip Build(string name, float seconds, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fadeIn = Mathf.Min(1f, i / 80f);                    // 开头淡入，避免爆音
                float fadeOut = Mathf.Min(1f, (n - i) / 300f);            // 结尾淡出
                data[i] = Mathf.Clamp(wave(t) * 0.5f * fadeIn * fadeOut, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
