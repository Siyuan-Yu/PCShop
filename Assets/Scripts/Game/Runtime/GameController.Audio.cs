using PCShopSell.Core.Finance;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private int _lastSoundClockDay, _lastSoundClockMinute;
        private bool _readingSession;

        internal bool AudioSuspended => _enteringWorld || _readingSession || !_bootstrapped;
        private bool WorldCuesAllowed => !AudioSuspended && Ui != null && !Ui.MainMenuOpen
            && Session != null && !Session.IsTimeAdvancing && !Session.IsGameOver;

        private void AttachSessionAudio(GameSession session)
        {
            _lastSoundClockDay = session.Clock.Today.TotalDays;
            _lastSoundClockMinute = session.Clock.MinuteOfDay;
            session.AudioCue += OnSessionAudio;
            session.Ledger.EntryAdded += OnLedgerAudio;
        }

        private void DetachSessionAudio(GameSession session)
        {
            session.AudioCue -= OnSessionAudio;
            session.Ledger.EntryAdded -= OnLedgerAudio;
        }

        private void OnSessionAudio(SessionAudioCue cue)
        {
            if (!WorldCuesAllowed) return;
            if (cue is SessionAudioCue.StockRally or SessionAudioCue.StockDrop)
            {
                PlayStinger(cue == SessionAudioCue.StockRally ? MusicStinger.StockUp : MusicStinger.StockDown);
                return;
            }
            SoundFx.Play(cue switch
            {
                SessionAudioCue.DaySettle => Sfx.DaySettle,
                SessionAudioCue.CashRegister => Sfx.CashRegister,
                SessionAudioCue.OrderPlaced => Sfx.OrderPlaced,
                SessionAudioCue.OrderDone => Sfx.OrderDone,
                SessionAudioCue.OrderExpired => Sfx.OrderExpired,
                SessionAudioCue.Hire => Sfx.Hire,
                SessionAudioCue.Doorbell => Sfx.Doorbell,
                SessionAudioCue.ParcelDrop => Sfx.ParcelDrop,
                _ => Sfx.Heart
            });
        }

        private void OnLedgerAudio(LedgerEntry entry)
        {
            if (!WorldCuesAllowed) return;
            Sfx? cue = entry.Category switch
            {
                "股票分红" or "物业租金" or "借款已收回" or "住宅转租收入" when entry.Amount.IsPositive => Sfx.MoneyIn,
                "房租" or "住宅租金" or "商铺租金" or "偿还贷款" or "罚款" when entry.Amount.IsNegative => Sfx.MoneyOut,
                "工资" when entry.Amount.IsNegative => Sfx.Payday,
                "打工" when entry.Amount.IsPositive => Sfx.Payday,
                "证券投资" or "证券赎回" or "指数投资" or "指数赎回" or "冻结做空保证金" or "释放做空保证金" => Sfx.StockTrade,
                "贷款到账" when entry.Amount.IsPositive => Sfx.LoanApproved,
                "刮刮乐中奖" when entry.Amount.IsPositive => Sfx.ScratchWin,
                _ => null
            };
            if (cue.HasValue) SoundFx.Play(cue.Value);
        }

        private void UpdateClockAudio()
        {
            if (Session == null) return;
            int day = Session.Clock.Today.TotalDays, minute = Session.Clock.MinuteOfDay;
            if (WorldCuesAllowed && !Ui.ResidenceSleepTransitionActive &&
                _lastSoundClockDay == day && _lastSoundClockMinute < 1200 && minute >= 1200
                && minute - _lastSoundClockMinute <= 10)
                SoundFx.Play(Sfx.NightFall);
            _lastSoundClockDay = day;
            _lastSoundClockMinute = minute;
        }

        private void OnNewDayAudio()
        {
            if (WorldCuesAllowed && !Ui.ResidenceSleepTransitionActive && !Session.IsSleeping)
                SoundFx.Play(Sfx.NewDay);
        }

        private void ShowEnteredPlace(Place place, string activityId = null)
        {
            SoundFx.BeginButtonAudio();
            try
            {
                if (WorldCuesAllowed)
                    SoundFx.Play(InRoom || InPachinkoRoom || place.Kind == PlaceKind.Home ? Sfx.DoorOpen : Sfx.Arrival);
                Ui.OnEnteredPlace(place, activityId);
            }
            finally { SoundFx.EndButtonAudio(null); }
        }
    }
}
