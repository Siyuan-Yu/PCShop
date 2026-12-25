using System;
using PCShopSell.Game.Runtime;
using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _letterFace, _letterItem;
        private string _letterPerson, _letterProduct;
        private GameSession.FriendLead _displayedLead, _dismissedLead;

        private string ShelfCount(GameSession.FriendLead lead) => S.LeadSupplyHint(lead)
            ?? (lead.OnShelf > 0 ? $"在架 {lead.OnShelf} 件" : lead.Pending ? "补货在途" : "架上缺货");

        private static string LeadGap(GameSession.FriendLead lead) => lead.OverBudget
            ? $"超出 {lead.Price - lead.Budget}" : lead.Returning ? "预算内" : "预算内·会比价";

        private static string LeadPriceLine(GameSession.FriendLead lead) =>
            $"预算 <b>{lead.Budget}</b>   售价 <b>{lead.Price}</b>";

        // 货已在路上，先让老板决定价格，避免到货时来客立即离店。
        private static bool LeadNeedsStock(GameSession.FriendLead lead) =>
            lead.OnShelf == 0 && !(lead.Pending && lead.OverBudget);

        private bool LeadMarketOpen(GameSession.FriendLead lead) => lead.Product.Part != null
            && S.IsWholesalerOpen && (new PCShopSell.Core.Time.GameDate((int)(lead.Earliest / 1440)).IsWeekend
                || S.LeadBuyer(lead) == null);

        private string LeadAction(GameSession.FriendLead lead)
        {
            if (!LeadNeedsStock(lead)) return lead.OverBudget ? "调整售价" : "查看定价";
            if (lead.Product.Part is { } part)
            {
                if (S.Cargo.Count(part) > 0) return "配件入库";
                if (lead.Store.Sim.Stock.Count(part) > 0) return "查看货架";
                if (lead.Pending) return "查看定价";
                if (LeadMarketOpen(lead)) return "去进货";
            }
            if (S.LeadBuyer(lead) != null) return "采购安排";
            return "查看库存";
        }

        private static bool SameVisit(GameSession.FriendLead a, GameSession.FriendLead b) =>
            a != null && b != null && a.Person == b.Person && a.Store == b.Store && a.Earliest == b.Earliest
            && a.Product.Id == b.Product.Id;

        // The same two illustration slots are reused when the tracker changes or the HUD is rebuilt.
        private void LetterArt(string person = null, string product = null)
        {
            if (_letterFace == null && person == null && _letterItem == null && product == null) return;
            if (_letterFace == null && person != null)
            {
                _letterPerson = null;
                _letterFace = Ui.Rect(_questPanel.transform, "FriendFace").Anchor(0,1,0,1,14,-66,-70,10);
            }
            if (_letterItem == null && product != null)
            {
                _letterProduct = null;
                _letterItem = Ui.Rect(_questPanel.transform, "FriendItem").Anchor(0,1,0,1,18,-128,-66,80);
            }
            if (_letterFace != null)
            {
                if (person != null && _letterPerson != person)
                {
                    Ui.Clear(_letterFace);
                    SocialFace(_letterFace, person);
                    _letterPerson = person;
                }
                _letterFace.gameObject.SetActive(person != null);
            }
            if (_letterItem != null)
            {
                if (product != null && _letterProduct != product)
                {
                    Ui.Clear(_letterItem);
                    FillItemPortrait(_letterItem,product).Fill();
                    _letterProduct = product;
                }
                _letterItem.gameObject.SetActive(product != null);
            }
            float left = person != null ? 82 : 16;
            _questHeading.rectTransform.offsetMin = new Vector2(left, -37);
            _questTitle.rectTransform.offsetMin = new Vector2(left, -70);
            _questText.rectTransform.offsetMin = new Vector2(product == null ? 16 : 82, 58);
        }

        private bool ShowLeadCard(GameSession.FriendLead lead)
        {
            if (lead == null || SameVisit(_dismissedLead, lead)) return false;
            bool here = S.InPlayerShop && S.CurrentShop == lead.Store;
            if (here && lead.Store.Sim.Queue.Count > 0 && S.ShopLeaveStatus().WillClose) return false;
            if (!here && S.InPlayerShop && S.ShopLeaveStatus().WillClose) return false;
            string source = lead.Returning ? "的朋友再来" : "介绍的客人";
            string gap = $"<color=#{ColorUtility.ToHtmlStringRGB(lead.OverBudget ? Ui.Warn : Ui.Good)}>{LeadGap(lead)}</color>";
            SetQuestCard((lead.RepairVisit ? "旧物摊主来升级电脑" : lead.Name + source) + " · " + lead.When, lead.Product.Name, LeadPriceLine(lead)
                + $"\n{ShelfCount(lead)}   {gap}", actionLabel: here ? LeadAction(lead) : "前往门店",
                action: () => HandleFriendLead(lead), travelDestination: here ? null : lead.Store.Place, friend: lead.Person, product: lead.Product.Id);
            _displayedLead = lead;
            _breakDetails = OpenSchedulePanel;
            _dismissBreak = () => _dismissedLead = lead;
            _questDetails.GetComponentInChildren<Text>().text = GameText.Translate("日程");
            return true;
        }

        private void HandleFriendLead(GameSession.FriendLead requested)
        {
            var lead = S.ActionableFriend(requested.Store, requested.Person);
            if (!SameVisit(lead, requested)) { Toast("到店情况已更新。"); _upcomingScheduleDirty = true; return; }
            CloseAllWindows();
            if (S.CurrentPlace != lead.Store.Place) { _ctrl.GoToPlace(lead.Store.Place); return; }
            if (!S.InPlayerShop || S.CurrentShop != lead.Store) return;
            OpenDock();
            if (LeadNeedsStock(lead) && !lead.Pending)
            {
                if (lead.Product.Part is { } needed)
                {
                    if (S.Cargo.Count(needed) > 0) { PutPartsAway(); return; }
                    if (lead.Store.Sim.Stock.Count(needed) > 0) { SelectTab(ShopTab.Stock); return; }
                    if (LeadMarketOpen(lead) && S.ShopSupplyMarketId("computer") is string market)
                    { _ctrl.GoToPlace(S.PurchaseDestination(S.City.GetPlace(market))); return; }
                }
                if (S.LeadBuyer(lead) is string buyer) { OpenEmployeePurchase(buyer); return; }
                SelectTab(ShopTab.Stock);
                return;
            }

            var sim = lead.Store.Sim;
            string id = lead.Product.Id;
            var part = lead.Product.Part;
            OpenWindow("定价 · " + lead.Product.Name, 560, 356, w =>
            {
                var current = S.ActionableFriend(lead.Store, lead.Person);
                if (!SameVisit(current, lead) || S.CurrentShop != lead.Store || !S.InPlayerShop)
                { Para(w.Content, "到店情况已更新。", 18); return; }
                var row = Ui.Row(w.Content, 54, 10);
                ItemPortrait(row, id, 52);
                Ui.Size(Ui.Label(row, lead.Name + "介绍  ·  " + ShelfCount(current), 18), 0, 52, 1);
                var limits = part == null ? sim.GoodsPriceRange(id) : sim.PartPriceRange(part);
                Ui.Size(ShelfSaleTag(w, w.Content, part == null ? "goods_" + id : id, current.Price.Yuan, limits,
                    price => part == null ? sim.GoodsPurchaseEstimateAtPrice(id,price) : sim.PartPurchaseIntentAtPrice(part,price),
                    price =>
                    {
                        if (S.InPlayerShop && S.CurrentShop == lead.Store && SameVisit(S.ActionableFriend(lead.Store, lead.Person),lead))
                        {
                            if (part == null) S.ConfirmGoodsSalePrice(id, price);
                            else S.ConfirmPartSalePrice(part, price);
                        }
                        w.Close();
                        RebuildDock();
                        _upcomingScheduleDirty = true;
                        UpdateQuestTracker();
                    }, sim, retailItem: id), -1, 96);
            }, fitContent: true);
        }

        private bool FriendScheduleRow(Transform parent, ScheduleEntry entry)
        {
            if (entry.Kind != "friend_shelf" || entry.ReferringFriendId == null) return false;
            var lead = S.UpcomingFriend(entry.DestinationId, entry.ReferringFriendId);
            if (lead == null) return false;
            bool here = S.InPlayerShop && S.CurrentShop == lead.Store;
            var row = Ui.Row(parent, 58, 10);
            SocialFace(Ui.Size(Ui.Rect(row, "Introducer"), 52, 52), lead.Person);
            var copy = Ui.Size(Ui.Label(row, $"<b>{lead.Name}</b>  ·  {lead.When}\n{S.ShopTitle(lead.Store)}", 17),0,58,1);
            FitText(copy,14,17);
            Ui.Size(Ui.Button(row, here ? LeadAction(lead) : "前往门店", () => HandleFriendLead(lead), 17, Ui.ButtonHot),118,42);
            LeadProductRow(parent, lead);
            return true;
        }

        private void LeadProductRow(Transform parent, GameSession.FriendLead lead)
        {
            var row = Ui.Row(parent, 60, 10);
            ItemPortrait(row, lead.Product.Id, 48);
            var text = Ui.Size(Ui.Label(row, $"<b>{lead.Product.Name}</b>  ·  {ShelfCount(lead)}\n{LeadPriceLine(lead)}",17), 0,60,1);
            FitText(text,14,17);
            var gap = Ui.Size(Ui.Label(row, LeadGap(lead),16,TextAnchor.MiddleRight,lead.OverBudget ? Ui.Warn : Ui.Good),126,54);
            FitText(gap,13,16);
        }

        private void CounterLead(Transform parent, OwnedShop store)
        {
            var lead = S.ActionableFriend(store);
            if (lead == null) return;
            var row = Ui.Row(parent, 58, 7);
            ItemPortrait(row, lead.Product.Id, 42);
            var text = Ui.Size(Ui.Label(row, "", 16), 0,58,1);
            FitText(text,13,16);
            var action = Ui.Size(Ui.Button(row, "", () => HandleFriendLead(lead),16,Ui.ButtonSecondary),96,42);
            var caption = action.GetComponentInChildren<Text>();
            long minute = -1;
            void Refresh()
            {
                bool show = !SameVisit(_displayedLead, lead) || !_questPanel.gameObject.activeInHierarchy;
                if (row.gameObject.activeSelf != show) row.gameObject.SetActive(show);
                if (!show || minute == S.Clock.Now.TotalMinutes) return;
                minute = S.Clock.Now.TotalMinutes;
                var current = S.ActionableFriend(store);
                if (current == null) { row.gameObject.SetActive(false); return; }
                lead = current;
                caption.text = GameText.Translate(LeadAction(lead));
                text.text = $"{lead.Name} · {lead.Product.Name}\n{ShelfCount(lead)}  {LeadGap(lead)}";
                text.color = lead.Ready ? Ui.Good : Ui.Warn;
            }
            Refresh();
            _counterRefresh.Add(Refresh);
        }
    }
}
