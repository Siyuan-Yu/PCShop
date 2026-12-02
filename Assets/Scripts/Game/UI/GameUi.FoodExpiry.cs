using System;
using PCShopSell.Core.Home;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed class FoodExpiryBadge : MonoBehaviour
    {
        public Func<long> Now;
        public int? ExpireDay;
        public Text Label;
        private long _lastMinute = long.MinValue;
        private void Update() => Refresh();
        public static string Countdown(int? day, long now)
        {
            if (!day.HasValue) return GameText.Translate("无期限");
            long left = Math.Max(0, FoodBatch.ExpiryMinute(day.Value) - now);
            if (left == 0) return MenuLocalization.Current == GameLanguage.Chinese ? "已到期" : GameText.Translate("食物已到期");
            if (left >= 1440) return GameText.Format("剩{0}天", (left + 1439) / 1440);
            if (left >= 60) return GameText.Format("剩{0}小时", (left + 59) / 60);
            return GameText.Format("剩{0}分", left);
        }
        public void Refresh()
        {
            if (Now == null || Label == null) return;
            long now = Now(); if (_lastMinute == now) return; _lastMinute = now;
            Label.text = Countdown(ExpireDay, now);
            long left = ExpireDay.HasValue ? FoodBatch.ExpiryMinute(ExpireDay.Value) - now : long.MaxValue;
            Label.color = left <= 360 ? Ui.Warn : left <= 1440 ? Ui.Accent : Ui.Good;
        }
    }

    public sealed partial class GameUi
    {
        private void AddFoodExpiry(Button cell, string key, int? day)
        {
            if (!day.HasValue) return;
            var panel = Ui.Panel(cell.transform, "ExpiryBadge_" + key, Color.clear);
            panel.rectTransform.Anchor(.03f, .02f, .97f, .20f);
            var label = Ui.Label(panel.transform, "", 13, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.Fill();
            var badge = panel.gameObject.AddComponent<FoodExpiryBadge>();
            badge.Now = () => S.Clock.Now.TotalMinutes; badge.ExpireDay = day; badge.Label = label; badge.Refresh();
            panel.rectTransform.Tip(GameText.Format("第{0}天结束时到期。同种食物优先使用最早到期的批次。", day.Value + 1));
        }
    }
}
