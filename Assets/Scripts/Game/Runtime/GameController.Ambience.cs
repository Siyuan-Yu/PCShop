using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private const float AmbienceGain = .35f, AmbienceHalfFade = .75f;
        private AudioSource _sceneAmbience, _rainAmbience;
        private string _ambienceBed, _targetAmbienceBed;
        private float _sceneAmbienceLevel, _rainLevel, _targetRainLevel, _nextAmbienceCheck;
        private bool _ambiencePaused;

        private void UpdateAmbience()
        {
            if (Application.isBatchMode || !_eventsOn || Ui == null) return;
            bool quiet = Session == null || Ui.MainMenuOpen || _enteringWorld || Ui.SceneControlsMusic || Ui.AudioPreviewOpen
                || Session.IsGameOver || SoundFx.Muted || SoundFx.Volume <= .001f;
            if (quiet)
            {
                if (!_ambiencePaused)
                {
                    _sceneAmbience?.Pause();
                    _rainAmbience?.Pause();
                    _ambiencePaused = true;
                }
                _nextAmbienceCheck = 0;
                return;
            }

            if (_ambiencePaused)
            {
                _sceneAmbience?.UnPause();
                _rainAmbience?.UnPause();
                _ambiencePaused = false;
            }

            if (Time.unscaledTime >= _nextAmbienceCheck)
            {
                _nextAmbienceCheck = Time.unscaledTime + .5f;
                bool shop = InInterior || VisitingShop;
                bool sheltered = shop || InRoom || InPachinkoRoom || (Session.CurrentPlace != null && World != null
                    && World.Places.TryGetValue(Session.CurrentPlace.Id, out var venue)
                    && venue.VenueInterior != null && venue.VenueInterior.activeInHierarchy);
                _targetAmbienceBed = shop ? "Shop" : sheltered ? null : OutdoorAmbience();
                _targetRainLevel = Session.CityIsRaining ? (sheltered ? .4f : 1f) : 0f;
            }

            float step = Time.unscaledDeltaTime / AmbienceHalfFade;
            if (_ambienceBed != _targetAmbienceBed)
            {
                _sceneAmbienceLevel = Mathf.MoveTowards(_sceneAmbienceLevel, 0, step);
                if (_sceneAmbienceLevel <= 0)
                {
                    _sceneAmbience?.Stop();
                    _ambienceBed = _targetAmbienceBed;
                    if (_ambienceBed != null)
                    {
                        _sceneAmbience ??= NewMusicSource();
                        StartAmbience(_sceneAmbience, _ambienceBed);
                    }
                }
            }
            else if (_ambienceBed != null)
                _sceneAmbienceLevel = Mathf.MoveTowards(_sceneAmbienceLevel, 1, step);

            if (_targetRainLevel > 0 && (_rainAmbience == null || !_rainAmbience.isPlaying))
            {
                _rainAmbience ??= NewMusicSource();
                StartAmbience(_rainAmbience, "Rain");
            }
            _rainLevel = Mathf.MoveTowards(_rainLevel, _targetRainLevel, step);

            float gain = SoundFx.Volume * AmbienceGain;
            if (_sceneAmbience != null) _sceneAmbience.volume = gain * _sceneAmbienceLevel;
            if (_rainAmbience != null)
            {
                _rainAmbience.volume = gain * _rainLevel;
                if (_rainLevel <= 0 && _rainAmbience.isPlaying) _rainAmbience.Stop();
            }
        }

        private string OutdoorAmbience()
        {
            if (Session.Clock.Now.Hour is >= 20 or < 5) return "Night";
            if (Session.FishingActive || Session.ParkRowingActive || NearAmbiencePlace(GameSession.FishingVenueId, 18))
                return "Lake";
            if (GameSession.IsParkWalkActivity(Session.RunningCityActivity) || NearAmbiencePlace(GameSession.CommunityParkId, 18))
                return "Park";
            return "Street";
        }

        private bool NearAmbiencePlace(string placeId, double metres)
        {
            if (!City.HasPlace(placeId)) return false;
            var place = City.GetPlace(placeId);
            if (Session.CurrentPlace == place) return true;
            if (Session.CurrentPlace != null) return false;
            var door = Session.DoorOf(place);
            var point = Session.PlayerPosition;
            double dx = door.X - point.X, dy = door.Y - point.Y;
            return dx * dx + dy * dy <= metres * metres;
        }

        private void StartAmbience(AudioSource source, string name)
        {
            var clip = Resources.Load<AudioClip>("Sfx/Ambience/Amb_" + name);
            if (clip == null) return;
            EnsureAudioListener();
            source.volume = 0;
            source.clip = clip;
            source.Play();
        }
    }
}
