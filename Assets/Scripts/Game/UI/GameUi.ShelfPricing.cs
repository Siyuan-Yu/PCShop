using System;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static string PurchaseEstimateText(double chance)
        {
            if (chance >= 1) return "100%";
            if (chance > .99) return "99%+";
            if (chance > 0 && chance < .01) return GameText.Translate("不足1%");
            return chance.ToString("0%", MenuLocalization.FormatCulture(MenuLocalization.Current));
        }

        private RectTransform ShelfSaleTag(Window w, Transform parent, string key, long price, (long min, long max) range,
            Func<long, double> intentAtPrice, Action<long> setPrice, PCShopSell.Core.Shop.ShopSimulation pricingShop=null, string confirmLabel=null, string retailItem=null)
        {
            var shop=pricingShop??S.PlayerShop;
            Button tryBudget = null;
            Text budgetStatus = null;
            long budgetYuan = 0, budgetCents = 0;
            if (retailItem != null)
            {
                if (S.FriendBudgetFor(S.CurrentShop, retailItem) is PCShopSell.Core.Common.Money budget)
                {
                    budgetCents = budget.Cents;
                    budgetYuan = budgetCents / 100;
                    var head = Ui.Row(parent, 48, 8);
                    budgetStatus = Ui.Size(Ui.Label(head, "", 18, TextAnchor.MiddleLeft, Ui.Accent), 0, 46, 1);
                    FitText(budgetStatus,14,18);
                    if (budgetYuan >= range.min && budgetYuan <= range.max && budgetYuan < price)
                    {
                        tryBudget = Ui.Size(Ui.Button(head, GameText.Format("试填 ¥{0}", budgetYuan), null, 17, Ui.ButtonSecondary), 148, 42);
                        tryBudget.name = "TryFriendBudget_" + key;
                    }
                    Para(parent, budgetYuan < range.min ? "最低售价也超出预算，不必为这一单调价。"
                        : S.ActionableFriend(S.CurrentShop)?.Returning == true ? "确定后，本店所有顾客按新价购买。"
                        : "顾客还会比价。确定后，本店所有顾客按新价购买。", 16, Ui.Dim);
                }
                else Para(parent, "调整时预览购买意愿，确定后保存本店售价。", 17);
            }
            var tag = Ui.FlatPanel(parent, "PriceTag_" + key, Ui.FlatWell, Ui.FlatWellEdge);
            var valueLabel = Ui.Label(tag.transform, "¥" + price, 18, TextAnchor.MiddleCenter, Ui.Accent);
            valueLabel.fontStyle = FontStyle.Bold;
            valueLabel.name = "SalePrice_" + key;
            valueLabel.rectTransform.Anchor(.18f, .43f, .61f, .98f);
            long draft = price;
            double MirrorBonus()=>key.StartsWith("goods_")?shop.GoodsMirrorBonus(key.Substring(6))*100:0;
            double RestaurantBonus()=>key.StartsWith("goods_")?shop.RestaurantDrinkPurchaseIntentBonus(key.Substring(6))*100:0;
            Text demand = null;
            Button confirm = null;
            var controls = new System.Collections.Generic.List<(Button button, HoldRepeat hold, int direction)>();
            long Clamp(long value) => Math.Max(range.min, Math.Min(range.max, value));
            void Preview(long value)
            {
                valueLabel.text = "¥" + value;
                if (budgetStatus != null)
                {
                    long gap = value * 100 - budgetCents;
                    budgetStatus.text = GameText.Format("预算 {0}", PCShopSell.Core.Common.Money.FromCents(budgetCents))
                        + (gap > 0 ? GameText.Format("  ·  超出 {0}", PCShopSell.Core.Common.Money.FromCents(gap)) : GameText.Translate("  ·  预算内"));
                    budgetStatus.color = gap > 0 ? Ui.Warn : Ui.Good;
                }
                if (demand != null)
                {
                    string estimate = PurchaseEstimateText(intentAtPrice(value));
                    double bonus=shop.SalesPurchaseIntentBonus*100;
                    double mirror=MirrorBonus();
                    double restaurant=RestaurantBonus();
                    demand.text=restaurant>0?GameText.Format("购买意愿 {0} · 餐馆+{1:0}", estimate, restaurant)
                        :mirror>0
                        ?GameText.Format("购买意愿 {0} · {1}+{2:0.#}", estimate, GameText.Translate(bonus>0?"加成":"镜子"), bonus+mirror)
                        :bonus>0?GameText.Format("购买意愿 {0} · 销售+{1:0.#}", estimate, bonus):GameText.Format("购买意愿约 {0}", estimate);
                }
                if (confirm != null) confirm.interactable = value != price;
            }
            void RefreshLimits()
            {
                foreach (var control in controls)
                {
                    long room = control.direction > 0 ? range.max - draft : draft - range.min;
                    control.hold.Max = (int)Math.Min(int.MaxValue, room);
                    control.button.interactable = room > 0;
                }
            }
            void PriceButton(string label, int direction, float x0, float x1)
            {
                var button = Ui.Button(tag.transform, label, null, 18, Ui.ButtonBg);
                button.name = "Price" + (direction > 0 ? "Plus_" : "Minus_") + key;
                ((RectTransform)button.transform).Anchor(x0, .43f, x1, .98f);
                var hold = button.gameObject.AddComponent<HoldRepeat>();
                hold.Owner=w;hold.Key=button.name;
                hold.Label = n => { Preview(Clamp(draft + direction * n)); return label; };
                hold.Commit = n => { draft = Clamp(draft + direction * n); Preview(draft); RefreshLimits(); };
                controls.Add((button, hold, direction));
                button.onClick.AddListener(hold.ClickOnce);
                button.Tip(GameText.Translate("点一下调整1元；长按连续调价，购买意愿实时预览。点确定后生效。"));
            }
            if (tryBudget != null) tryBudget.onClick.AddListener(() =>
            {
                draft = Clamp(budgetYuan);
                Preview(draft);
                RefreshLimits();
                UiFx.Pop(valueLabel.transform, .05f, .18f);
            });
            PriceButton("−", -1, .01f, .17f);
            PriceButton("+", 1, .62f, .78f);
            confirm = Ui.Button(tag.transform, confirmLabel ?? GameText.Translate("确定"), () => { setPrice(draft); w.RequestRebuild(); }, 13, Ui.ButtonHot, false);
            confirm.name = "ConfirmPrice_" + key;
            confirm.Tip(GameText.Translate("确认这个商品的当前售价。"));
            ((RectTransform)confirm.transform).Anchor(.8f, .43f, .99f, .98f);
            demand = Ui.Label(tag.transform, "", 13, TextAnchor.MiddleCenter, Ui.Dim);
            demand.name = "PurchaseIntent_" + key;
            tag.Tip(()=>GameText.Translate("购买意愿计入当前有效加成，手办和服装还会考虑顾客预算。")+"\n"+
                GameText.Format("在岗销售员：+{0:0.#}%。", shop.SalesPurchaseIntentBonus*100)+
                (shop.FurniturePurchaseIntentBonus > 0 ? "\n" + GameText.Format("家具加成 +{0:0.#}%", shop.FurniturePurchaseIntentBonus * 100) : "")+
                (MirrorBonus()>0?"\n"+GameText.Translate("全身镜：服装购买意愿 +5%，多面不叠加。"):"")+
                (RestaurantBonus()>0?"\n"+GameText.Dialogue("餐馆：饮料购买意愿 +20%，上限 100%。\n堂食顾客结账时有机会加购一份已陈列饮料，按当前售价成交。"):""));
            demand.rectTransform.Anchor(.02f, .02f, .98f, .4f);
            Preview(draft); RefreshLimits();
            return tag.rectTransform;
        }
    }
}
