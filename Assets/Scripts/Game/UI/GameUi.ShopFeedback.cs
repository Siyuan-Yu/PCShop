using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static bool IsOpeningMilestone(string id) =>
            id is "first_meal" or "rent" or "mall" or "place" or "shelf" or "stock" or "sale" or "hire";

        private RectTransform _salesSlip;
        private GameSession _receiptSession;
        private bool _receiptTravels;

        private void ShowSaleHighlight(GameSession.SaleHighlight sale)
        {
            string friend = string.IsNullOrEmpty(sale.FriendId) ? null : S.CityPerson(sale.FriendId)?.Name;
            string title = sale.FirstBranch ? "分店开张" : sale.FirstAway ? "离店后的第一单" : "朋友介绍的生意";
            string when = (sale.At / 1440 < S.Clock.Today.TotalDays ? "昨天 " : "") + Ui.Hm((int)(sale.At % 1440));
            string note = friend != null ? GameText.Format("{0}介绍的朋友买到了。", friend)
                : sale.FirstAway ? "你出门时，店员接下了这笔生意。" : "这家店有了第一笔销售收入。";
            ShowTradingSlip(title + "    /    " + when, sale.Item, "+" + sale.Paid,
                sale.Shop + "\n" + note, 5f, true, friend == null ? null : sale.FriendId);
        }

        private void ShowOpeningReceipt()
        {
            var entry = S.Ledger.Entries.FirstOrDefault(e => e.Amount.IsPositive &&
                (e.Category == ShopSimulation.SalesCategory || e.Category == "餐饮"));
            if (!entry.Amount.IsPositive) return;
            var message = S.NeighborhoodRetail && S.NeighborVisited
                ? (S.NeighborDueToday ? "他说一会儿带同学来，再备一件货吧。" : "客人约好明天再来，记得留一件货。")
                : "第一笔生意做成了。";
            ShowTradingSlip("开张了   /   第一张小票", entry.Memo, "+" + entry.Amount,
                message + (S.PaidQuestReward("sale") is { } paid ? "\n开业补助 " + paid + " 已另计" : ""), 6f);
        }

        // Non-interactive paper slip: keep the actor, the cash desk and the queue usable.
        private void ShowTradingSlip(string title, string item, string value, string foot, float hold,
            bool travels = false, string friendId = null)
        {
            if (_salesSlip != null) UnityEngine.Object.Destroy(_salesSlip.gameObject);
            _receiptSession = S;
            _receiptTravels = travels;
            var paper = Ui.Panel(_toastCanvas.transform, "ShopReceipt", LanePaper);
            var rect = _salesSlip = paper.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.45f, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(418, 184);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Ui.Panel(rect, "ReceiptHeading", LaneGreen).rectTransform.Anchor(0, 1, 1, 1, 0, -40, 0, 0);
            LaneText(rect, title, 18, LaneGold, 18, 0, 18, 40).fontStyle = FontStyle.Bold;
            var label = LaneText(rect, item ?? "店内收款", 19, Ui.TextColor, 18, 48, 172, 46);
            FitText(label, 14, 19);
            var amount = LaneText(rect, value, 30, Ui.Good, 215, 45, 18, 50, TextAnchor.MiddleRight);
            FitText(amount, 18, 30);
            amount.fontStyle = FontStyle.Bold;
            for (int i = 0; i < 26; i++)
                Ui.Panel(rect, "Perforation", Ui.Edge).rectTransform.Anchor(0, 1, 0, 1, 18 + 15*i, -102, -26 - 15*i, 100);
            var detail = LaneText(rect, foot, 17, Ui.Dim, friendId == null ? 18 : 87, 108, 12, 67);
            FitText(detail, 14, 17);
            if (friendId != null)
            {
                var portrait = Ui.Rect(rect, "Introducer").Anchor(0, 1, 0, 1, 18, -169, -74, 113);
                SocialFace(portrait, friendId);
                UiFx.PopIn(portrait, .8f, .32f, .24f);
            }
            float top = TradingSlipTop();
            UiFx.Run(rect, .34f, p =>
            {
                rect.anchoredPosition = new Vector2(0, -top + 52 * (1 - UiFx.OutBack(p)));
                group.alpha = Mathf.Clamp01(3 * p);
            });
            _slipSettledAt = _uiTime + .34f;
            UiFx.PopIn(amount.transform, .75f, .3f, .16f);
            // Lifetime also works with reduced motion.
            _slipUntil = _uiTime + hold;
        }

        private float TradingSlipTop() => _hungerBanner != null && _hungerBanner.gameObject.activeInHierarchy
            ? Mathf.Max(116, -_hungerBanner.rectTransform.anchoredPosition.y + 48) : 116;

        private float _slipUntil, _slipSettledAt;
        private void UpdateTradingSlip()
        {
            if (_salesSlip == null)
            {
                if (AnyModalOpen || MainMenuOpen || S.IsSleeping || S.IsGameOver || S.CityActivityExclusive
                    || S.Racing || S.PendingEvent != null || _ctrl.Placing) return;
                var sale = S.TakeSaleHighlight();
                if (sale != null && S.Clock.Now.TotalMinutes - sale.At < 1440) ShowSaleHighlight(sale);
                return;
            }
            if (_receiptSession == S && _uiTime < _slipUntil && (_receiptTravels || S.InPlayerShop) && !MainMenuOpen)
            {
                if (_uiTime >= _slipSettledAt) _salesSlip.anchoredPosition = Vector2.down * TradingSlipTop();
                _salesSlip.gameObject.SetActive(!AnyModalOpen);
                return;
            }
            var retiring = _salesSlip;
            _salesSlip = null;
            _receiptSession = null;
            var group = retiring.GetComponent<CanvasGroup>();
            UiFx.Run(retiring, .2f, p => group.alpha = 1-p,
                done: () => UnityEngine.Object.Destroy(retiring.gameObject));
        }

        private void PutPartsAway()
        {
            if (!S.InPlayerShop || S.CarriedPartCount == 0) return;
            int before = S.OnDisplayCount;
            int carried = S.CarriedPartCount;
            var line = S.Cargo.Lines().First();
            S.UnloadCargo();
            int moved = carried - S.CarriedPartCount;
            if (moved == 0) return;
            int now = S.OnDisplayCount;
            _ctrl.Interior?.PlayStockBox(line.Part.Id);
            ShowTradingSlip("货物签收   /   " + S.CurrentShop.Place.Name, "随身配件", moved + " 件入库",
                $"架上可售   {before}  →  {now} 件\n" + (now - before < moved
                    ? "剩余存入后仓，检查货架品类和容量。" : "已摆上对应货架，可以接客了。"), 3.5f);
            if (DockOpen) RebuildDock();
            UpdateQuestTracker();
        }

        private void OpenNeighborSupper()
        {
            if (!S.CanThankNeighbor) return;
            OpenWindow("旧塔街   /   第一顿回请", 684, 405, w =>
            {
                var card = Ui.Size(Ui.Panel(w.Content, "LoanedCooker", LaneGreen), -1, 155);
                FillItemPortrait(Ui.Rect(card.transform, "HotRice").Anchor(0, .5f, 0, .5f, 10, -60, -130, -60), "cooked:rice").Fill();
                LaneText(card.transform, "“锅不用还，明早还得开门呢。”", 23, LaneGold, 146, 22, 8, 44);
                LaneText(card.transform, "林姨站在门口往里瞧。第一笔店里的钱到账了，\n喊她进来，一起吃顿热乎的吧。", 18, LanePaper, 146, 68, 8, 68);
                Line(w.Content, "两份热饭   ·   饱腹 +65   ·   心情 +5   ·   营养 +2", 18, Ui.Good);
                Line(w.Content, "今天忙就改天请，约定会留在柜台。", 16, Ui.Dim);
                var row = Ui.Row(w.Content, 54, 10);
                Ui.Size(Ui.Button(row, "先忙店里", w.Close, 17), 165, 54);
                Ui.Size(Ui.Button(row, $"我请客   −¥{GameSession.SupperPrice}", () =>
                {
                    if (!S.TreatNeighbor()) return;
                    w.Close();
                    RebuildDock();
                    ShowTradingSlip("旧塔街   /   第一顿回请", "两份热饭", $"−¥{GameSession.SupperPrice}",
                        "“ 这顿我记下了。以后别饿着肚子开店。”\n林姨在你家门口放了 1 千克大米。", 5);
                }, 20, Ui.ButtonHot, S.Ledger.Balance.Yuan >= GameSession.SupperPrice), 0, 54, 1).name = "TreatNeighbor";
            }, scrollContent: false, fitContent: true);
        }

        private void BuildCounterStockTip()
        {
            if (S.RetailKind != "computer" || S.PlayerShop.Queue.Count > 0) return;
            if (S.CarriedPartCount > 0)
            {
                Ui.Size(Ui.Button(C, $"背包还有 {S.CarriedPartCount} 件配件   ·   入库陈列", PutPartsAway,
                    18, Ui.ButtonHot), -1, 44).name = "CounterUnload";
                return;
            }
            var lost = S.PlayerShop.TodayVisitDetails(true).LastOrDefault(v => v.Reason == LeaveReason.NoStock);
            if (lost.ProductName == null) return;
            var part = PartCatalog.All.FirstOrDefault(p => p.Name == lost.ProductName);
            if (part == null) return;
            bool missingShelf = S.PlayerShop.ShelfCapacityOf(PCShopSell.Core.Inventory.ShelfKinds.ForCategory(part.Category)) <= 0;
            var bar = Ui.Row(C, 46, 6);
            var note = Ui.Size(Ui.Label(bar, "客人想买  " + part.Name, 16, color: Ui.Warn), 0, 44, 1);
            FitText(note, 14, 16);
            Ui.Size(Ui.Button(bar, missingShelf ? "调整陈列" : "去补货", () =>
            {
                if (missingShelf) { SelectTab(ShopTab.Stock); return; }
                if (S.ShopSupplyMarketId(S.RetailKind) is not string id) return;
                var market = S.PurchaseDestination(S.City.GetPlace(id));
                _shopTabs[market.Id] = PartCatalog.CategoryName(part.Category);
                S.BeginCityTravel(market.Id);
            }, 16), 112, 40).name = "RespondToDemand";
        }

        private bool TryShowShopPriority(QuestDef q)
        {
            if (!S.StreetOpening || !S.InPlayerShop || S.IsRenovating ||
                S.CurrentShop != S.MainShop || q != null && q.Id is not ("sale" or "hire") || S.IsSpecialBusiness(S.CurrentShop))
                return false;
            var shop = S.PlayerShop;
            if (shop.Queue.Count > 0)
            {
                if (S.RetailKind != "computer" && !S.NeighborhoodRetail) return false;
                var first = shop.Queue[0];
                bool here = DockOpen && _tab == ShopTab.Counter;
                SetQuestCard(first.Neighborhood ? "旧塔街的客人" : "有人等你收款", first.ItemName,
                    "到柜台按 F 收款，也可以直接点结账。",
                    progress: "本单 " + first.Spend, actionLabel: here ? "结账" : "看看柜台",
                    action: () => { if (here) _ctrl.Checkout(first.Id); else { OpenDock(); SelectTab(ShopTab.Counter); } });
                return true;
            }
            if (q?.Id == "hire" && S.RecruitmentNeedsAttentionHere) return false;
            if (S.CarriedPartCount > 0 && S.RetailKind == "computer")
            {
                SetQuestCard("到店清点", "还有货在背包里", "随身商品不能直接卖。入库后会按货架品类摆放。",
                    progress: $"已陈列 {S.OnDisplayCount} 件   ·   随身 {S.CarriedPartCount} 件", actionLabel: "配件入库", action: PutPartsAway);
                return true;
            }
            if (!shop.InHours(S.Clock.Now))
            {
                if (S.Clock.MinuteOfDay >= shop.OpenMinute || shop.AllDay) return false;
                SetQuestCard("准备开张", Ui.Hm(shop.OpenMinute) + " 开门", "可以先理货，检查陈列和售价。",
                    actionLabel: "看看货架", action: () => { OpenDock(); SelectTab(ShopTab.Stock); });
                return true;
            }
            if (S.RetailKind == "computer" && S.OnDisplayCount == 0)
            {
                var spare = shop.Stock.Lines().FirstOrDefault(l => l.Count > 0);
                if (spare.Part != null)
                {
                    var indexes = S.ShelfIndexes();
                    var kind = PCShopSell.Core.Inventory.ShelfKinds.ForCategory(spare.Part.Category);
                    bool single = indexes.Count == 1 && S.ShelfKindAt(indexes[0])?.Id != kind.Id;
                    string category = PCShopSell.Core.Inventory.ShelfKinds.NameOf(kind.Id);
                    SetQuestCard("店里没货可卖了", "后仓还有 " + spare.Part.Name,
                        "把空货架改成「" + category + "」，就能重新陈列。",
                        actionLabel: single ? "改摆" + category : "换货架品类", action: () =>
                        {
                            if (single && S.OnDisplayCount == 0 && S.SetShelfKind(indexes[0], kind.Id))
                            {
                                if (DockOpen) RebuildDock();
                                UpdateQuestTracker();
                                return;
                            }
                            OpenDock();
                            SelectTab(ShopTab.Stock);
                        });
                }
                else
                {
                    var (label, action, _) = QuestAction(QuestTarget.Market);
                    SetQuestCard("今日经营", "货架空了", "再进一批货，或在员工页安排进货员。",
                        actionLabel: label, action: action);
                }
                return true;
            }
            if (S.NeighborhoodRetail && q?.Id == "sale")
            {
                SetQuestCard("第一位街坊", "等客人把货拿到柜台", S.NeighborServed ? "林姨把店址告诉了客人。留意柜台前的队伍。" : "先把商品陈列好，在店里等客人选货。",
                    progress: $"架上可售 {S.OnDisplayCount} 件", actionLabel: "打开柜台", action: () => { OpenDock(); SelectTab(ShopTab.Counter); });
                return true;
            }
            if (S.CanThankNeighbor && S.Player.Hunger < 45)
            {
                SetQuestCard("还记得借来的锅吗", "用第一笔进账回请林姨", "一起吃顿热饭，或继续看店。约定在柜台，随时能回来。",
                    actionLabel: "看看两人餐", action: OpenNeighborSupper);
                return true;
            }
            if (!S.NeighborVisited || !S.NeighborhoodRetail) return false;
            if (q == null)
            {
                SetQuestCard("街坊的约定", S.NeighborDueToday ? "今天有客人回访" : "给明天的客人留件货",
                    "可以让收银员接待，也可以自己来。", progress: $"架上可售 {S.OnDisplayCount} 件",
                    actionLabel: "看看柜台", action: () => { OpenDock(); SelectTab(ShopTab.Counter); });
                return true;
            }
            if (q.Id != "hire") return false;
            SetQuestCard("街坊的约定", S.NeighborDueToday ? (S.NeighborChoseBudget ? "还有一位同学要来" : "今天有客人回访") : "给明天的客人留件货",
                S.RecruitmentNoticePosted ? "可以自己看店，或调整陈列，准备下一单。" : "自己看店也行。忙不过来就贴张招聘告示。",
                progress: $"架上可售 {S.OnDisplayCount} 件", actionLabel: "安排人手", action: () => { OpenDock(); SelectTab(ShopTab.Staff); });
            return true;
        }
    }
}
