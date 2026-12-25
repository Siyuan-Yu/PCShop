using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _signHelpWindow;

        private static EventCgFrame SignHelpScene() =>
            Resources.Load<Texture2D>("EventCg/event_sign_help") != null
                ? new EventCgFrame("event_sign_help")
                : new EventCgFrame("event_shop_phone", personId: Npcs.Jie);

        private void OpenSignHelp(CityActivity activity)
        {
            if (_signHelpWindow is { Closed: false }) return;
            bool running = activity.State == CityActivityPhase.Running;
            string blocker = running ? null : S.SignHelpStartBlocker();
            var window = OpenWindow(S.CityActivityService(activity).Name, 980, 740, w =>
            {
                if (!activity.Active || S.CurrentPlace?.Id != activity.VenueId)
                {
                    w.Close();
                    return;
                }

                bool aligning = activity.State == CityActivityPhase.Running && activity.SignHelpRemovedFasteners == 3 && !activity.SignHelpSecured;
                BuildEventCg(w.Content, SignHelpScene(), aligning ? 378 : 465);
                if (activity.State == CityActivityPhase.Running)
                {
                    w.RefreshContent = () =>
                    {
                        if (!activity.Active || S.CurrentPlace?.Id != activity.VenueId) w.Close();
                    };
                    BuildSignHelpWork(w, activity);
                    return;
                }

                Line(w.Content, LocalizedPlaceTitle(activity.VenueId) + " · " + CityTime(activity.ScheduledStart), 18, Ui.Dim);
                Para(w.Content, GameText.Format("和唐俊杰一起拆下旧招牌，再把新招牌装好。预计耗时 {0} 分钟。", activity.Duration), 18);
                string why = S.SignHelpStartBlocker();
                if (why != null) Ui.Notice(w.Content, GameText.Translate(why));
                Ui.Size(Ui.Button(w.Content, GameText.Translate("开始帮忙"), () =>
                {
                    if (!S.StartSignHelp()) { w.Rebuild(); return; }
                    CloseAllWindows();
                    OpenSignHelp(activity);
                }, 20, Ui.ButtonHot, why == null), -1, 48).name = "StartSignHelp";
            }, holds: !running && blocker == null, onClosed: () => _signHelpWindow = null, scrollContent: false);
            _signHelpWindow = window;

            if (!running && blocker != null)
            {
                window.LiveConversation = true;
                window.LiveKey = () => S.SignHelpStartBlocker();
                window.LiveStamp = window.LiveKey();
            }
        }

        private void BuildSignHelpWork(Window w, CityActivity activity)
        {
            if (activity.SignHelpSecured)
            {
                Line(w.Content, GameText.Translate("检查新招牌"), 24, Ui.Accent);
                Para(w.Content, GameText.Translate("两侧都已固定。轻推招牌，确认它没有松动。"), 18);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("检查并完成"),
                    () => FinishVenueActivity(w, activity, () => S.FinishSignHelp(activity.Id)),
                    20, Ui.ButtonHot), -1, 46).name = "FinishSignHelp";
                return;
            }
            if (activity.SignHelpRemovedFasteners == 3)
            {
                BuildSignHelpAlignment(w, activity);
                return;
            }

            Line(w.Content, GameText.Translate("拆下旧招牌"), 24, Ui.Accent);
            Para(w.Content, GameText.Translate("唐俊杰托住旧招牌，你来卸下两侧的螺丝。"), 18);
            var row = Ui.Row(w.Content, 46, 10);
            foreach (bool left in new[] { true, false })
            {
                bool removed = (activity.SignHelpRemovedFasteners & (left ? 1 : 2)) != 0;
                string caption = left ? (removed ? "左侧螺丝已卸下" : "卸下左侧螺丝")
                    : (removed ? "右侧螺丝已卸下" : "卸下右侧螺丝");
                Ui.Size(Ui.Button(row, GameText.Translate(caption), () =>
                {
                    if (S.RemoveSignHelpFastener(activity.Id, left)) w.Rebuild();
                }, 19, Ui.ButtonSecondary, !removed), -1, 46, 1).name = left ? "RemoveLeftFastener" : "RemoveRightFastener";
            }
        }

        private void BuildSignHelpAlignment(Window w, CityActivity activity)
        {
            Line(w.Content, GameText.Translate("装上新招牌"), 24, Ui.Accent);
            Para(w.Content, GameText.Translate("调整两侧高度，把招牌对齐后固定。"), 18);
            var row = Ui.Row(w.Content, 120, 10);
            Button RaiseButton(bool left) => Ui.Size(Ui.Button(row,
                GameText.Translate(left ? "抬高左侧" : "抬高右侧"), () =>
                {
                    if (S.AdjustSignHelpTilt(activity.Id, left)) w.RefreshContent?.Invoke();
                }, 18, Ui.ButtonSecondary), 220, 46);

            var raiseLeft = RaiseButton(true);
            raiseLeft.name = "RaiseSignLeft";
            var preview = Ui.Size(Ui.Rect(row, "SignAlignment"), -1, 120, 1);
            Ui.Panel(preview, "LevelReference", Ui.Dim).rectTransform.Anchor(.5f, .59f, .5f, .59f, -177, -1, -177, -1);
            var paint = new Color32(255, 229, 174, 255);
            var board = Ui.FlatPanel(preview, "SignBoard", Ui.Chrome, paint).rectTransform;
            board.anchorMin = board.anchorMax = new Vector2(.5f, .59f);
            board.sizeDelta = new Vector2(285, 48);
            var sign = Ui.Label(board, "新 桥 数 码", 24, TextAnchor.MiddleCenter, paint);
            sign.fontStyle = FontStyle.Bold;
            sign.rectTransform.Fill();
            foreach (float x in new[] { .05f, .95f })
                Ui.Panel(board, "Bolt", paint).rectTransform.Anchor(x, .5f, x, .5f, -4, -4, -4, -4);
            var level = Ui.Label(preview, "", 17, TextAnchor.MiddleCenter, Ui.Dim);
            level.rectTransform.Anchor(0, 0, 1, .20f, 0, 0, 0, 0);
            var raiseRight = RaiseButton(false);
            raiseRight.name = "RaiseSignRight";

            var secure = Ui.Size(Ui.Button(w.Content, GameText.Translate("固定新招牌"), () =>
            {
                if (S.SecureSignHelp(activity.Id)) w.Rebuild();
            }, 20, Ui.ButtonHot), -1, 46);
            secure.name = "SecureSignHelp";
            var checkPresence = w.RefreshContent;
            w.RefreshContent = () =>
            {
                checkPresence?.Invoke();
                if (w.Closed) return;
                int tilt = activity.SignHelpTilt;
                board.localRotation = Quaternion.Euler(0, 0, tilt * 3f);
                sign.color = tilt == 0 ? new Color32(163, 227, 152, 255) : paint;
                level.text = GameText.Translate(tilt > 0 ? "左侧偏低" : tilt < 0 ? "右侧偏低" : "已对齐");
                raiseLeft.interactable = tilt > -3;
                raiseRight.interactable = tilt < 3;
                secure.interactable = tilt == 0;
            };
            w.RefreshContent();
        }
    }
}
