using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Canvas _timeAdvanceCanvas;
        private RectTransform _timeAdvanceCard;
        private Text _timeAdvanceText;
        private ActivityProgress _sleepProgress;
        private Image _timeAdvanceShield;

        internal void ShowHospitalAdmission(string reason)
        {
            var session = S;
            OpenWindow("你病倒了", 0, 0, w =>
            {
                w.Root.GetComponent<Image>().color = Color.black;
                var card = Ui.FlatPanel(w.Content, "HospitalAdmission", Ui.FlatWindow).rectTransform;
                card.Anchor(.19f, .26f, .81f, .74f);
                Ui.VList(card, 12, 22);
                Line(card, GameText.Translate("你病倒了"), 29);
                Para(card, reason, 20);
                Ui.Size(Ui.Rect(card, "Space"), -1, 0).GetComponent<LayoutElement>().flexibleHeight = 1;
                Ui.Size(Ui.Button(card, GameText.Translate("接受住院治疗"), () =>
                {
                    if (S == session && session.ConfirmHospitalAdmission()) w.Close();
                }, 20, Ui.ButtonHot), -1, 48).name = "ConfirmHospitalAdmission";
            }, closable: false, scrollContent: false, systemWindow: true, showTitleBar: false,
                fullScreen: true, animateOpen: false);
        }

        internal void ShowTimeAdvance()
        {
            HoldRepeat.CancelActiveHold();
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            if (_timeAdvanceCanvas == null)
            {
                _timeAdvanceCanvas = Ui.CreateCanvas("UI_TimeAdvance", 1000);
                _timeAdvanceShield = Ui.Panel(_timeAdvanceCanvas.transform, "InputShield", Color.black);
                _timeAdvanceShield.rectTransform.Fill();
                _timeAdvanceShield.raycastTarget = true;
                _timeAdvanceCard = CreateTimeAdvanceCard(_timeAdvanceShield.transform, ActivityProgressKind.Sleep, out _timeAdvanceText, out _sleepProgress);
            }
            _timeAdvanceCanvas.gameObject.SetActive(true);
            bool hospital = S.TimeAdvanceLabel == GameSession.HospitalTreatmentLabel;
            bool fatigue = S.TimeAdvanceLabel == GameSession.FatigueRecoveryLabel;
            _timeAdvanceShield.color = new Color(0, 0, 0, hospital || fatigue ? 1 : .6f);
            SetTimeAdvanceLayout(_timeAdvanceCard, _timeAdvanceText, _sleepProgress,
                hospital || fatigue || S.TimeAdvanceLabel == "正在休息");
            _timeAdvanceText.text = GameText.Translate(S.TimeAdvanceLabel);
            RefreshTimeAdvance();
        }

        private static RectTransform CreateTimeAdvanceCard(Transform parent, ActivityProgressKind kind, out Text title, out ActivityProgress progress)
        {
            var card = Ui.Panel(parent, "Progress", Ui.PanelBg2).rectTransform;
            title = Ui.Label(card, "", 24, TextAnchor.MiddleCenter);
            progress = ActivityProgress.Create(card, kind);
            const float halfBar = ActivityProgress.Width / 2;
            progress.rectTransform.Anchor(.5f, 0, .5f, 0, -halfBar, 14, -halfBar, -14 - ActivityProgress.Height);
            return card;
        }

        private static void SetTimeAdvanceLayout(RectTransform card, Text title, ActivityProgress bar, bool showBar)
        {
            float halfWidth = showBar ? ActivityProgress.Width / 2 + 32 : 240;
            card.Anchor(.5f, .5f, .5f, .5f, -halfWidth, -48, -halfWidth, -48);
            bar.gameObject.SetActive(showBar);
            if (showBar) title.rectTransform.Anchor(0, 0, 1, 0, 12, 54, 12, -82);
            else title.rectTransform.Fill(12);
        }

        internal void HideTimeAdvance()
        {
            if (_timeAdvanceCanvas != null) _timeAdvanceCanvas.gameObject.SetActive(false);
        }

        internal void RefreshTimeAdvance()
        {
            if (!S.IsTimeAdvancing) { HideTimeAdvance(); return; }
            if (_timeAdvanceText == null) return;
            if (S.TimeAdvanceError != null)
            {
                SetTimeAdvanceLayout(_timeAdvanceCard, _timeAdvanceText, _sleepProgress, false);
                _timeAdvanceText.text = S.TimeAdvanceError;
                return;
            }
            if (_sleepProgress.gameObject.activeSelf)
                _sleepProgress.SetProgress((float)S.TimeAdvanceProgress);
        }

        private Image _sleepBanner;
        private Text _sleepText;
        private Image _hungerBanner;
        private Text _hungerText;
        private const int HungerWarningThreshold = 25;
        private const int HungerCriticalThreshold = 10;

        /// <summary>深夜提醒：屏幕正中间一条闪烁的横幅，不挡鼠标、不暂停时间。</summary>
        private void BuildSleepBanner(Transform root)
        {
            _sleepBanner = Ui.Panel(root, "SleepBanner", Ui.WarningSurface);
            _sleepBanner.rectTransform.Anchor(0.5f, 0.5f, 0.5f, 0.5f, -380, 70, -380, -170);
            _sleepBanner.raycastTarget = false;
            _sleepText = Ui.Label(_sleepBanner.transform, "", 30, TextAnchor.MiddleCenter, Ui.Warn);
            _sleepText.rectTransform.Fill(8);
            _sleepText.raycastTarget = false;
            _sleepBanner.gameObject.SetActive(false);
        }

        private void UpdateSleepBanner()
        {
            if (_sleepBanner == null) return;
            bool show = S.EnergyExhausted && S.EnergyAwakeMinutesLeft<=60 && !S.IsGameOver && !_ctrl.Placing;
            _sleepBanner.gameObject.SetActive(show);
            if (!show) return;
            int left = S.EnergyAwakeMinutesLeft;
            string where = S.CanSleepAt(S.CurrentPlace) ? "走到床边按 F 睡觉" : "从底栏快捷前往住宅休息";
            _sleepText.text = $"<b>精力耗尽，请安排休息</b>\n<size=22>剩余清醒时间 {left / 60} 小时 {left % 60} 分钟 · {where}</size>";
        }

        private void BuildHungerBanner(Transform root)
        {
            _hungerBanner = Ui.Panel(root, "HungerBanner", Ui.PendingSurface);
            _hungerBanner.rectTransform.Anchor(.5f, 1, .5f, 1, -246, -213, -246, 139);
            _hungerBanner.raycastTarget = false;
            _hungerText = Ui.Label(_hungerBanner.transform, "", 25, TextAnchor.MiddleCenter);
            _hungerText.rectTransform.Fill(7);
            _hungerBanner.gameObject.SetActive(false);
        }

        private void UpdateHungerBanner(double hunger)
        {
            bool show = !OpeningMealPreludePending && hunger <= HungerWarningThreshold && !S.IsGameOver && !AnyModalOpen && !_ctrl.Placing;
            _hungerBanner.gameObject.SetActive(show);
            if (!show) return;

            bool critical = hunger <= HungerCriticalThreshold;
            _hungerBanner.color = critical ? Ui.WarningSurface : Ui.PendingSurface;
            string title = hunger <= 0 ? "饱腹耗尽 · 正在损失健康"
                : critical ? "严重饥饿 · 请立即进食" : "饱腹偏低 · 请尽快进食";
            string advice = S.CurrentPlace == S.Home ? "吃背包里的食物，或用家里的电饭锅做饭" : "吃背包里的食物，或到快餐店买外带";
            _hungerText.color = critical ? Ui.Warn : Ui.Accent;
            _hungerText.text = $"<b>{title}</b>\n<size=18>{advice}</size>";
        }
    }
}
