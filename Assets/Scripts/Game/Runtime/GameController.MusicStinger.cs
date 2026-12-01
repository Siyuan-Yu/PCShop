using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        internal enum MusicStinger { StockUp, StockDown, ShopOpen, Champion }

        private AudioSource _stinger;
        private MusicStinger _playingStinger;
        private readonly Dictionary<MusicStinger, float> _stingerCooldown = new();
        private float _stingerDuck = 1;
        private readonly HashSet<string> _heardShopOpenings = new();
        private float _nextShopOpeningCheck;

        private bool ScoreIsQuiet => _enteringWorld || Ui.SceneControlsMusic || Ui.AudioPreviewOpen
            || Session?.IsGameOver == true || MusicVolume <= 0;

        internal void PlayStinger(MusicStinger cue)
        {
            if (!Application.isPlaying || Application.isBatchMode || !_eventsOn || Ui == null || ScoreIsQuiet) return;
            float now = Time.unscaledTime;
            if (_stingerCooldown.TryGetValue(cue, out float next) && now < next) return;
            if (_stinger != null && _stinger.isPlaying && StingerPriority(cue) <= StingerPriority(_playingStinger)) return;
            var clip = Resources.Load<AudioClip>("ShopMusic/Stingers/Stinger_" + cue);
            if (clip == null) return;
            EnsureAudioListener();
            _stinger ??= NewMusicSource();
            _playingStinger = cue;
            _stingerCooldown[cue] = now + 20;
            _stinger.Stop();
            _stinger.loop = false;
            _stinger.clip = clip;
            _stinger.volume = MusicVolume;
            _stinger.Play();
        }

        private static int StingerPriority(MusicStinger cue) => cue switch
        {
            MusicStinger.Champion => 2,
            MusicStinger.ShopOpen => 1,
            _ => 0
        };

        private void UpdateStinger(bool quiet)
        {
            if (quiet && _stinger != null && _stinger.isPlaying) _stinger.Stop();
            bool playing = _stinger != null && _stinger.isPlaying;
            if (playing) _stinger.volume = MusicVolume;
            _stingerDuck = Mathf.MoveTowards(_stingerDuck, playing ? .35f : 1,
                .65f * Time.unscaledDeltaTime / (playing ? .3f : 1.2f));
        }

        private void DetectShopOpenings(bool restoring = false)
        {
            if (Session == null) return;
            if (restoring) _heardShopOpenings.Clear();
            else
            {
                if (Time.unscaledTime < _nextShopOpeningCheck || !WorldCuesAllowed || Ui.ResidenceSleepTransitionActive) return;
                _nextShopOpeningCheck = Time.unscaledTime + .5f;
            }
            bool opened = false;
            foreach (var shop in Session.MyShops)
            {
                string key = "audio:shop-open:" + shop.Place.Id + ":" + shop.Lease?.SignedDay;
                if (_heardShopOpenings.Contains(key)) continue;
                if (Session.Flags.Contains(key))
                {
                    _heardShopOpenings.Add(key);
                    continue;
                }
                if (!(shop.Sim.IsOpen || restoring && Session.Ledger.Entries.Any(entry =>
                    entry.ShopId == shop.Place.Id && entry.Amount.IsPositive && entry.Attribution.TransactionKind == "销售"))) continue;
                _heardShopOpenings.Add(key);
                Session.Flags.Add(key);
                opened |= !restoring;
            }
            if (opened) PlayStinger(MusicStinger.ShopOpen);
        }
    }
}
