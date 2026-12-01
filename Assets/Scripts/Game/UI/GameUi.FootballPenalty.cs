using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _footballCourt;
        private Vector3 _footballMouse;

        private void AimFootballStep(int direction)
        {
            var shot = S.CurrentOnsite;
            if (shot?.IsFootballPenalty == true) S.AimFootballPenalty(shot.FootballAimX + direction * .30);
        }

        private void UpdateFootballAim(OnsitePlayState shot)
        {
            Vector3 mouse = Input.mousePosition;
            bool moved = mouse != _footballMouse;
            _footballMouse = mouse;
            if (!shot.FootballPreparing || shot.Phase == "charging" || S.ManualAttemptsLeft == 0) return;
            if (DirectionalInput.LeftPressed) AimFootballStep(-1);
            else if (DirectionalInput.RightPressed) AimFootballStep(1);
            else if (moved && _footballCourt != null
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(_footballCourt, mouse, null, out Vector2 point)
                && _footballCourt.rect.Contains(point))
                _ctrl.AimFootballPenalty(Rect.PointToNormalized(_footballCourt.rect, point));
        }

    }
}
