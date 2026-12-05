using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private const string MusicVolumeKey = "pcss_music_volume";
        private static float? _musicVolume;
        internal static float MusicVolume
        {
            get => _musicVolume ??= Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey,
                SoundFx.Muted || SoundFx.Volume <= .001f ? 0f : .52f));
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume.Value);
            }
        }

        private AudioSource _music, _outgoingMusic;
        private string _musicTrack;
        private float _musicFade, _nextScoreCheck, _musicPresence;

        private AudioSource NewMusicSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = true;
            source.volume = 0;
            return source;
        }

        private void UpdateMusic()
        {
            if (Application.isBatchMode || !_eventsOn || Ui == null) return;
            bool quiet = ScoreIsQuiet;
            UpdateStinger(quiet);
            if (quiet)
            {
                // A new game starts with its cinematic, so neither previous track should crossfade back in.
                if (Ui.NewGameIntroActive && _musicTrack != null)
                {
                    _music?.Stop();
                    _outgoingMusic?.Stop();
                    _musicTrack = null;
                }
                if (_music != null) _music.mute = true;
                if (_outgoingMusic != null) _outgoingMusic.mute = true;
                _musicPresence = 0;
                _nextScoreCheck = 0;
                return;
            }

            if (Time.unscaledTime >= _nextScoreCheck)
            {
                _nextScoreCheck = Time.unscaledTime + .5f;
                string track;
                if (Ui.MainMenuOpen || Session == null) track = "Opening";
                else if (Session.Racing) track = "Circuit";
                else if (Session.FiveAsideInProgress || _footballMatch?.IsDuel == true) track = "Court";
                else if (Ui.ActivityMusic is string activityMusic) track = activityMusic;
                else if (Session.BrandExpoExclusive) track = "Expo";
                else if (Session.Clock.Now.Hour is >= 20 or < 7) track = "Evening";
                else track = Session.MyShopCount > 1 ? "Expansion" : "Business";
                if (track != _musicTrack) ChangeMusic(track);
            }
            if (_music == null) return;
            _musicFade = Mathf.MoveTowards(_musicFade, 1, Time.unscaledDeltaTime / 1.3f);
            _musicPresence = Mathf.MoveTowards(_musicPresence, 1, Time.unscaledDeltaTime);
            float gain = MusicVolume * _musicPresence * _stingerDuck;
            _music.mute = false;
            _music.volume = gain * _musicFade;
            if (_outgoingMusic != null && _outgoingMusic.isPlaying)
            {
                _outgoingMusic.mute = false;
                _outgoingMusic.volume = gain * (1 - _musicFade);
                if (_musicFade >= 1) _outgoingMusic.Stop();
            }
        }

        private void ChangeMusic(string track)
        {
            var clip = Resources.Load<AudioClip>("ShopMusic/" + track);
            if (clip == null) return;
            if (_music == null) EnsureAudioListener();
            var next = _outgoingMusic != null ? _outgoingMusic : NewMusicSource();
            next.Stop();
            next.clip = clip;
            next.volume = 0;
            // These two arrangements share bar lengths and harmony.
            if ((_musicTrack == "Business" && track == "Expansion") || (_musicTrack == "Expansion" && track == "Business"))
                next.timeSamples = _music.timeSamples % clip.samples;
            next.Play();
            _outgoingMusic = _music;
            _music = next;
            _musicTrack = track;
            _musicFade = 0;
        }

        private void EnsureAudioListener()
        {
            if (FindObjectOfType<AudioListener>() == null)
                (Camera.main != null ? Camera.main.gameObject : gameObject).AddComponent<AudioListener>();
        }
    }
}
