using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private FiveAsideMatch _footballMatch;
        private FiveAsidePitch _footballPitch;
        private GameSession _footballSession;
        private float _footballRemainder;
        private bool _footballNavigation, _footballAbandoned;
        private int _footballContact;
        private float _footballWhistleAt;
        internal bool FootballWasd { get; private set; }
        private static readonly (KeyCode key, FootballKick kick)[] FootballAttackKeys =
        {
            (KeyCode.D, FootballKick.Shot),
            (KeyCode.S, FootballKick.ShortPass),
            (KeyCode.W, FootballKick.ThroughBall),
            (KeyCode.A, FootballKick.LongPass)
        };
        private static readonly (KeyCode key, FootballKick kick)[] FootballWasdAttackKeys =
        {
            (KeyCode.L, FootballKick.Shot),
            (KeyCode.K, FootballKick.ShortPass),
            (KeyCode.I, FootballKick.ThroughBall),
            (KeyCode.J, FootballKick.LongPass)
        };

        internal void StartPreparedFiveAside(FootballPreparation setup, string[] lineup, FootballFormation formation, bool delegated)
        {
            if (_footballMatch != null || !Session.BeginPreparedFootball(setup, lineup, formation, delegated)) return;
            if (!delegated) { StartFootballMatch(); return; }
            _autosaveDue = true;
            if (Session.IsGameOver || Session.PendingEvent != null || Session.HospitalAdmissionPending) return;
            Ui.CloseAllWindows();
            if (Session.LastFootballClubReport is ClubMatchReport report) Ui.OpenFootballClubReport(report);
            else if (setup.League) Ui.ShowLeagueResult(Session.Season(LeagueSport.Football, Session.Clock.Today.Year));
            else Ui.ShowDelegatedFootballResult(Session.LastDelegatedFootballScore);
        }

        internal void StartFootballDuel()
        {
            if (_footballMatch != null || Cam == null || !Session.CanPlayFootballDuel) return;
            StartFootballMatch(Session.RunningCityActivity);
        }

        private void StartFootballMatch(CityActivity duel = null)
        {
            _footballSession = Session;
            var events = EventSystem.current;
            if (events != null)
            {
                _footballNavigation = events.sendNavigationEvents;
                events.SetSelectedGameObject(null);
                events.sendNavigationEvents = false;
            }
            try
            {
                Ui.CloseAllWindows();
                _footballMatch = new FiveAsideMatch(duel?.Duration ?? 0, Session.FiveAsideLineup, Session.FiveAsideFormation,
                    duel?.Participants?.Length > 0 ? duel.Participants[0].PersonId : null);
                _footballPitch = new FiveAsidePitch(transform, Cam, Session, _footballMatch.IsDuel);
                // 比赛独占相机和帧循环。沿用现有主光与环境补光，避免低画质关闭附加灯后球衣和球一起变黑。
                _lighting?.Apply(Session.Clock.MinuteOfDay, false, Session.CityIsRaining, absoluteMinute: Session.Clock.Now.TotalMinutes, onPitch: true);
                _footballRemainder = 0;
                _footballContact = 0;
                _footballWhistleAt = 0;
                _footballAbandoned = false;
                Ui.ShowFiveAsideHud(_footballMatch, _footballPitch);
                SoundFx.Play(Sfx.WhistleShort);
                _footballPitch.Draw(_footballMatch, 0);
                Ui.RefreshFiveAsideHud(_footballMatch, false, _footballPitch);
            }
            catch
            {
                if (duel == null) _footballSession.CancelFiveAsideSetup();
                ReleaseFiveAside();
                throw;
            }
        }

        private bool UpdateFiveAside(float dt)
        {
            var match = _footballMatch;
            if (match == null) return false;
            if (_footballSession != Session || match.IsDuel && !Session.CanPlayFootballDuel) { ReleaseFiveAside(); return false; }
            if (!Application.isFocused && !match.Paused)
            {
                match.Paused = true;
                match.CancelInput();
                _footballPitch.UpdateAimGuide(match);
            }
            else if (Input.GetKeyDown(KeyCode.Escape)) ToggleFiveAsidePause();
            if (!match.Paused && !match.Finished && !_footballAbandoned)
            {
                int playerGoals = match.Goals[0], rivalGoals = match.Goals[1];
                int restarts = match.RestartCount;
                if (Input.GetKeyDown(KeyCode.F2))
                {
                    FootballWasd = !FootballWasd;
                    match.CancelInput();
                }
                Vector2 move = FootballWasd ? DirectionalInput.Held : DirectionalInput.ArrowsHeld;
                if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Tab)) match.Switch();
                ReadFootballActions(match, move);
                bool sprint = Input.GetKey(KeyCode.E);
                bool support = Input.GetKey(FootballWasd ? KeyCode.K : KeyCode.S);
                _footballRemainder += Mathf.Min(dt,.12f);
                const float step = 1f/60;
                float motionDt = 0;
                while (_footballRemainder >= step)
                {
                    match.Tick(step,move,sprint,support);
                    _footballRemainder -= step;
                    motionDt += step;
                }
                if (motionDt > 0) _footballPitch.Draw(match,motionDt);
                bool scored = match.Goals[0] != playerGoals || match.Goals[1] != rivalGoals;
                if (scored) SoundFx.Play(match.Goals[0] > playerGoals ? Sfx.GoalCheer : Sfx.CrowdGroan);
                if (match.RestartCount != restarts) SoundFx.Play(Sfx.WhistleShort);
                if (match.Contacts != _footballContact)
                {
                    _footballContact = match.Contacts;
                    if (!scored) SoundFx.Play(Sfx.Kick);
                }
                if (match.Finished)
                {
                    if (scored) _footballWhistleAt = Time.unscaledTime + 1.8f;
                    else SoundFx.Play(Sfx.WhistleLong);
                }
            }
            if (_footballWhistleAt > 0 && Time.unscaledTime >= _footballWhistleAt)
            {
                _footballWhistleAt = 0;
                SoundFx.Play(Sfx.WhistleLong);
            }
            Ui.RefreshFiveAsideHud(match, _footballAbandoned, _footballPitch);
            return true;
        }

        private void ReadFootballActions(FiveAsideMatch match, Vector2 aim)
        {
            var keys = FootballWasd ? FootballWasdAttackKeys : FootballAttackKeys;
            var through = keys[2].key;
            match.UpdateKeeperRush(Input.GetKeyDown(through), Input.GetKey(through));
            foreach (var (key, kick) in keys)
                if (Input.GetKeyUp(key) && !Input.GetKeyDown(key)) match.ReleaseKick(kick, aim);

            if (match.CanKick)
            {
                foreach (var (key, kick) in keys)
                {
                    if (!Input.GetKeyDown(key)) continue;
                    match.StartKick(kick, aim);
                    if (Input.GetKeyUp(key)) match.ReleaseKick(kick, aim);
                }
            }
            else if (Input.GetKeyDown(keys[0].key)) match.Defend(false, aim);
            else if (Input.GetKeyDown(keys[3].key)) match.Defend(true, aim);
        }

        internal void ToggleFiveAsidePause()
        {
            if (_footballMatch == null || _footballMatch.Finished || _footballAbandoned) return;
            _footballMatch.Paused = !_footballMatch.Paused;
            _footballMatch.CancelInput();
            _footballPitch.UpdateAimGuide(_footballMatch);
            Ui.RefreshFiveAsideHud(_footballMatch, false, _footballPitch);
        }

        internal void AbandonFiveAside()
        {
            if (_footballMatch?.Paused != true || _footballMatch.Finished) return;
            _footballAbandoned = true;
            _footballMatch.CancelInput();
            _footballPitch.UpdateAimGuide(_footballMatch);
            Ui.RefreshFiveAsideHud(_footballMatch, true, _footballPitch);
        }

        internal void ReturnFromFiveAside()
        {
            if (_footballMatch == null || (!_footballMatch.Finished && !_footballAbandoned)) return;
            var session = _footballSession;
            if (_footballMatch.IsDuel)
            {
                var match = _footballMatch;
                var duel = session.RunningCityActivity;
                ReleaseFiveAside();
                if (session == Session && duel != null)
                {
                    Ui.SettleFootballDuel(duel, match);
                    _autosaveDue = true;
                }
                return;
            }
            int minutes = _footballMatch.CityMinutes;
            var season = session.PlayingSeason;
            ReleaseFiveAside(minutes, _footballMatch.Goals[0], _footballMatch.Goals[1], _footballAbandoned);
            _autosaveDue = true;
            if (Session == session && !session.IsGameOver && session.PendingEvent == null &&
                CityLifeCatalog.IsFiveAsideVenue(session.CurrentPlace?.Id))
            {
                if (session.LastFootballClubReport is ClubMatchReport report) Ui.OpenFootballClubReport(report);
                else if (season == null) Ui.OnEnteredPlace(session.CurrentPlace);
                else Ui.ShowLeagueResult(season);
            }
        }

        private void ReleaseFiveAside(int minutes = 0, int goals = 0, int conceded = 0, bool retired = true)
        {
            if (_footballSession == null) return;
            bool duel = _footballMatch?.IsDuel == true;
            var scorerGoals = _footballMatch?.ScorerGoals;
            _footballPitch?.Close();
            _footballPitch = null;
            if (Session == _footballSession)
                _lighting?.Apply(Session.Clock.MinuteOfDay, false, Session.CityIsRaining, absoluteMinute: Session.Clock.Now.TotalMinutes);
            _footballMatch = null;
            _footballContact = 0;
            Ui?.HideFiveAsideHud();
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = _footballNavigation;
            var session = _footballSession;
            _footballSession = null;
            if (!duel) session.EndFiveAside(minutes, goals, conceded, retired, scorerGoals);
        }
    }
}
