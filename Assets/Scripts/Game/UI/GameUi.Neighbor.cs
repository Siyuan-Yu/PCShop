using PCShopSell.Core.Home;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly Color LaneGreen = new Color32(36, 73, 62, 255);
        private static readonly Color LanePaper = new Color32(255, 248, 225, 255);
        private static readonly Color LaneGold = new Color32(255, 206, 125, 255);

        private static Text LaneText(Transform parent, string message, int size, Color ink, float left, float top,
            float right, float height, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = Ui.Label(parent, message, size, align, ink);
            label.color = ink;
            label.rectTransform.Anchor(0, 1, 1, 1, left, -top - height, right, top);
            return label;
        }

        // Only the first breakfast uses this compact view. Normal recipes stay in the full cooker.
        private void BuildStreetBreakfast(Window w)
        {
            _openingMealCooker = w;
            var pantry = S.Pantry;
            bool cooking = pantry.Cooking != null;
            bool eaten = S.OpeningMealEaten;
            var preview = Ui.Size(Ui.Panel(w.Content, "Breakfast", LaneGreen), -1, 158);
            var screen = BuildCookerDisplay(preview.transform);
            var title = cooking ? "米饭正在焖" : eaten ? "带上剩饭" : "早饭好了";
            LaneText(preview.transform, title, 25, LaneGold, 20, 20, 162, 43).fontStyle = FontStyle.Bold;
            var hint = cooking ? "吃过早饭，去街尾看看那间空铺。" :
                eaten ? "把剩饭装好，饿了能在路上吃。" : $"一共 {pantry.CookedBowls} 碗，吃一碗，剩下的带出门。";
            LaneText(preview.transform, hint, 18, LanePaper, 20, 65, 164, 67);
            var bar = Ui.Panel(preview.transform, "CookingProgress", LaneGold);
            bar.raycastTarget = false;

            string caption = cooking ? "等到饭熟" : eaten ? "打包剩饭" : "吃一碗，打包剩饭";
            var action = Ui.Size(Ui.Button(w.Content, caption, () =>
            {
                if (cooking)
                {
                    int left = (int)pantry.CookMinutesLeft(S.Clock.Now.TotalMinutes);
                    if (left > 0) S.AdvanceClock(left);
                    if (!w.Closed) w.RequestRebuild();
                    return;
                }
                if (pantry.CookedBowls == 0) return;
                if (!S.OpeningMealEaten && !S.EatBowlAtHome()) return;
                if (S.OpeningMealTutorialPending && !S.PackLunch(pantry.CookedBowls)) return;
                if (S.OpeningMealTutorialPending) { w.Rebuild(); return; }
                w.Close();
                RefreshOpeningTutorialHandoff();
            }, 20, Ui.ButtonHot), -1, 52);
            action.name = cooking ? "WaitForBreakfast" : "EatAndPack";
            if (!cooking)
            {
                screen.text = "保温";
                bar.rectTransform.Anchor(0, 0, 1, 0, 0, 1, 0, -6);
                UiFx.Pop(action.transform);
                return;
            }

            long shown = -1;
            w.RefreshContent = () =>
            {
                if (w.Closed) return;
                if (pantry.Cooking == null) { w.RequestRebuild(); return; }
                long left = pantry.CookMinutesLeft(S.Clock.Now.TotalMinutes);
                if (left == shown) return;
                shown = left;
                screen.text = $"还要 {left} 分钟";
                bar.rectTransform.Anchor(0, 0, Mathf.Clamp01(1f - left / (float)Pantry.CookMinutes), 0, 0, 1, 0, -6);
            };
            w.RefreshContent();
        }
    }
}
