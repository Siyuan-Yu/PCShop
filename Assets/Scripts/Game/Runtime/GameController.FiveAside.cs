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

        internal void StartFiveAside()
        {
            if (_footballMatch != null || !Session.BeginFiveAside()) return;
            _footballSession = Session;
            try
            {
                Ui.CloseAllWindows();
                _footballPitch = new FiveAsidePitch(transform, Cam);
                _footballMatch = new FiveAsideMatch();
                _footballRemainder = 0;
                _footballAbandoned = false;
                var events = EventSystem.current;
                if (events != null)
                {
                    _footballNavigation = events.sendNavigationEvents;
                    events.SetSelectedGameObject(null);
                    events.sendNavigationEvents = false;
                }
                Ui.ShowFiveAsideHud(_footballMatch);
                _footballPitch.Draw(_footballMatch, 0);
                Ui.RefreshFiveAsideHud(_footballMatch, false);
            }
            catch
            {
                ReleaseFiveAside();
                throw;
            }
        }

        private bool UpdateFiveAside(float dt)
        {
            var match = _footballMatch;
            if (match == null) return false;
            if (_footballSession != Session) { ReleaseFiveAside(); return false; }
            if (!Application.isFocused) { match.Paused = true; match.CancelShot(); }
            else if (Input.GetKeyDown(KeyCode.Escape)) ToggleFiveAsidePause();
            if (!match.Paused && !match.Finished && !_footballAbandoned)
            {
                Vector2 move = DirectionalInput.Held;
                if (Input.GetKeyDown(KeyCode.Tab)) match.Switch();
                if (Input.GetKeyDown(KeyCode.J)) match.Action(false,move);
                if (Input.GetKeyDown(KeyCode.K)) match.Action(true,move);
                if (Input.GetKeyDown(KeyCode.Space)) match.StartShot();
                if (Input.GetKeyUp(KeyCode.Space)) match.ReleaseShot(move);
                bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                _footballRemainder += Mathf.Min(dt,.12f);
                const float step = 1f/60;
                while (_footballRemainder >= step)
                {
                    match.Tick(step,move,sprint,Input.GetKey(KeyCode.Space));
                    _footballRemainder -= step;
                }
                _footballPitch.Draw(match,Mathf.Min(dt,.12f));
                if (match.Contacts != _footballContact) { _footballContact = match.Contacts; SoundFx.Play(Sfx.Kick); }
            }
            Ui.RefreshFiveAsideHud(match,_footballAbandoned);
            return true;
        }

        internal void ToggleFiveAsidePause()
        {
            if (_footballMatch == null || _footballMatch.Finished || _footballAbandoned) return;
            _footballMatch.Paused = !_footballMatch.Paused;
            _footballMatch.CancelShot();
            Ui.RefreshFiveAsideHud(_footballMatch,false);
        }

        internal void AbandonFiveAside()
        {
            if (_footballMatch?.Paused != true || _footballMatch.Finished) return;
            _footballAbandoned = true;
            Ui.RefreshFiveAsideHud(_footballMatch,true);
        }

        internal void ReturnFromFiveAside()
        {
            if (_footballMatch == null || (!_footballMatch.Finished && !_footballAbandoned)) return;
            var session = _footballSession;
            int minutes = _footballMatch.CityMinutes;
            ReleaseFiveAside(minutes);
            _autosaveDue = true;
            if (Session == session && !session.IsGameOver && session.PendingEvent == null &&
                session.CurrentPlace?.Id == GameSession.LifeFitnessPlace) Ui.OnEnteredPlace(session.CurrentPlace);
        }

        private void ReleaseFiveAside(int minutes = 0)
        {
            if (_footballSession == null) return;
            _footballPitch?.Close();
            _footballPitch = null;
            _footballMatch = null;
            _footballContact = 0;
            Ui?.HideFiveAsideHud();
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = _footballNavigation;
            var session = _footballSession;
            _footballSession = null;
            session.EndFiveAside(minutes);
        }
    }
}
