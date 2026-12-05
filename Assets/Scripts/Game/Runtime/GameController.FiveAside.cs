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
        private static readonly (KeyCode key, FootballKick kick)[] FootballAttackKeys =
        {
            (KeyCode.D, FootballKick.Shot),
            (KeyCode.S, FootballKick.ShortPass),
            (KeyCode.W, FootballKick.ThroughBall),
            (KeyCode.A, FootballKick.LongPass)
        };

        internal void StartFiveAside(bool league = false)
        {
            if (_footballMatch != null || !(league ? Session.BeginLeagueFootball() : Session.BeginFiveAside())) return;
            StartFootballMatch();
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
                _footballMatch = new FiveAsideMatch(duel?.Duration ?? 0);
                _footballPitch = new FiveAsidePitch(transform, Cam, Session.PlayingSeason?.Squad, Session.PlayingRound?.Rival ?? 0,
                    duel == null ? null : Session);
                _footballRemainder = 0;
                _footballContact = 0;
                _footballWhistleAt = 0;
                _footballAbandoned = false;
                Ui.ShowFiveAsideHud(_footballMatch);
                SoundFx.Play(Sfx.WhistleShort);
                _footballPitch.Draw(_footballMatch, 0);
                Ui.RefreshFiveAsideHud(_footballMatch, false, _footballPitch.BallWorld);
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
            if (!Application.isFocused) { match.Paused = true; match.CancelKick(); }
            else if (Input.GetKeyDown(KeyCode.Escape)) ToggleFiveAsidePause();
            if (!match.Paused && !match.Finished && !_footballAbandoned)
            {
                int playerGoals = match.Goals[0], rivalGoals = match.Goals[1];
                Vector2 move = DirectionalInput.ArrowsHeld;
                if (Input.GetKeyDown(KeyCode.Tab)) match.Switch();
                ReadFootballActions(match, move);
                bool sprint = Input.GetKey(KeyCode.E);
                bool support = Input.GetKey(KeyCode.S);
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
            Ui.RefreshFiveAsideHud(match, _footballAbandoned, _footballPitch.BallWorld);
            return true;
        }

        private static void ReadFootballActions(FiveAsideMatch match, Vector2 aim)
        {
            foreach (var (key, kick) in FootballAttackKeys)
                if (Input.GetKeyUp(key)) match.ReleaseKick(kick, aim);

            if (match.Attacking)
            {
                foreach (var (key, kick) in FootballAttackKeys)
                    if (Input.GetKeyDown(key)) match.StartKick(kick, aim);
            }
            else if (Input.GetKeyDown(KeyCode.D)) match.Defend(false, aim);
            else if (Input.GetKeyDown(KeyCode.A)) match.Defend(true, aim);
        }

        internal void ToggleFiveAsidePause()
        {
            if (_footballMatch == null || _footballMatch.Finished || _footballAbandoned) return;
            _footballMatch.Paused = !_footballMatch.Paused;
            _footballMatch.CancelKick();
            Ui.RefreshFiveAsideHud(_footballMatch, false, _footballPitch.BallWorld);
        }

        internal void AbandonFiveAside()
        {
            if (_footballMatch?.Paused != true || _footballMatch.Finished) return;
            _footballAbandoned = true;
            Ui.RefreshFiveAsideHud(_footballMatch, true, _footballPitch.BallWorld);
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
                session.CurrentPlace?.Id == CityLifeCatalog.FiveAsideVenueId)
            {
                if (season == null) Ui.OnEnteredPlace(session.CurrentPlace);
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
