using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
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
            string note = friend != null ? ReferralReceiptText(sale.FriendId, sale.Item, sale.Paid, sale.RepairVisit)
                : sale.FirstAway ? "你出门时，店员接下了这笔生意。" : "这家店有了第一笔销售收入。";
            ShowTradingSlip(title + "    /    " + when, sale.Item, "+" + sale.Paid,
                sale.Shop + "\n" + note, 5f, true, friend == null || sale.RepairVisit ? null : sale.FriendId);
        }

        private string ReferralReceiptText(string id, string item, PCShopSell.Core.Common.Money amount, bool repair = false)
        {
            string name = S.CityPerson(id)?.Name ?? "街坊";
            string record = GameText.Format("{0}介绍 · {1}  实收 {2}", name, item, amount);
            if (repair) record = GameText.Format("旧物摊主升级电脑 · {0}  实收 {1}", item, amount);
            RecordNotice(record,record,false);
            if (repair) return GameText.Translate("旧物摊主：“风扇安静了，这回给老电脑升个级。”");
            return S.IncomingInvitations == InvitationMode.DoNotDisturb
                ? GameText.Format("{0}介绍的客人",name) : GameText.Format("{0}：“朋友买到了，谢谢啦！”",name);
        }

        private void ShowOpeningReceipt()
        {
            var entry = S.Ledger.Entries.FirstOrDefault(e => e.Amount.IsPositive &&
                (e.Category == ShopSimulation.SalesCategory || e.Category == "餐饮"));
            if (!entry.Amount.IsPositive) return;
            var message = S.NeighborhoodRetail && S.NeighborVisited
                ? (S.NeighborDueToday ? "他说一会儿带同学来，再备一件货吧。" : "客人约好明天再来，记得留一件货。")
                : "第一笔生意做成了。";
            string introducer = S.OpeningSaleFriend;
            if (introducer != null) message = ReferralReceiptText(introducer, entry.Memo, entry.Amount);
            ShowTradingSlip("开张了   /   第一张小票", entry.Memo, "+" + entry.Amount,
                message + (S.PaidQuestReward("sale") is { } paid ? "\n开业补助 " + paid + " 已另计" : ""), 6f, friendId: introducer);
        }

        // Non-interactive paper slip: keep the actor, the cash desk and the queue usable.
        private void ShowTradingSlip(string title, string item, string value, string foot, float hold,
            bool travels = false, string friendId = null)
        {
            if (_salesSlip != null) { _salesSlip.gameObject.SetActive(false); UnityEngine.Object.Destroy(_salesSlip.gameObject); }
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
            if (!CanAnimateUi)
            {
                retiring.gameObject.SetActive(false);
                Kill.It(retiring.gameObject);
                return;
            }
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
            ShowTradingSlip("货物签收   /   " + S.ShopTitle(S.CurrentShop, GameText.Render), "随身配件", moved + " 件入库",
                $"架上可售   {before}  →  {now} 件\n" + (now - before < moved
                    ? "剩余存入后仓，检查货架品类和容量。" : S.IsRenovating ? $"货已上架，装修歇业，明天 {Ui.Hm(S.PlayerShop.OpenMinute)} 开门。"
                    : S.PlayerShop.InHours(S.Clock.Now) ? "已摆上对应货架，可以接客了。" : "已摆上对应货架，开门后可售。"), 3.5f);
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
            var need = CurrentStockNeed(S.CurrentShop);
            if (need.part == null) return;
            var bar = Ui.Row(C, 46, 6);
            var note = Ui.Size(Ui.Label(bar, $"{need.part.Name} · {need.misses} 人想买 · {need.reason}", 16, color: need.action == null ? Ui.Dim : Ui.Warn), 0, 44, 1);
            FitText(note, 14, 16);
            if (need.action != null)
                Ui.Size(Ui.Button(bar, need.action, () => RespondToShortage(need.part), 16), 112, 40).name = "RespondToDemand";
        }

        private (string reason, string action) StockResponse(OwnedShop shop, PartDef part)
        {
            if (shop.Sim.OnShelf(part) > 0) return ("已上架", null);
            bool hasShelf = shop.Sim.ShelfCapacityOf(ShelfKinds.ForCategory(part.Category)) > 0;
            if (shop.Sim.Stock.CountAll(part) > 0)
            {
                if (hasShelf) return ("有货，检查架位", "看库存");
                return EmptyShelf(shop) >= 0 ? ("后仓有货", "上架陈列") : ("需腾出货架", "看库存");
            }
            var coverage = S.ProcurementCoverageFor(shop.Place.Id, PurchaseGoodsKind.Part, part.Id);
            if (coverage.InTransit > 0 || coverage.Claimed > 0) return ("正在补货", null);
            var plan = S.ProcurementPolicyFor(shop.Place.Id, PurchaseGoodsKind.Part, part.Id);
            if (plan.Primary == ProcurementMethod.Employee && !string.IsNullOrEmpty(plan.EmployeeId)
                && S.FindEmployee(plan.EmployeeId) is { } worker && worker.Shop == shop && worker.Role == EmployeeRole.Buyer
                && worker.Person.PurchasePlan?.Daily == true && (coverage.Uncovered > 0 ||
                    worker.Person.PurchasePlan.Items?.Any(i => i.Kind == PurchaseGoodsKind.Part && i.PartId == part.Id) == true))
                return ($"{worker.Person.Name}已安排采购", null);
            if (hasShelf && !S.IsWholesalerOpen)
                return (S.Clock.Today.IsWeekend ? "周一开市" : "档口已休息", "看进价");
            return hasShelf ? ("已售罄", "去补货") : ("暂无货架", "看进价");
        }

        // Never suggest replacing a stocked shelf to satisfy a single missed sale.
        private static int EmptyShelf(OwnedShop shop)
        {
            for (int i = 0; i < shop.Layout.Count; i++)
                if (FurnitureCatalog.Get(shop.Layout[i].Id)?.Fixture == FixtureKind.Shelf
                    && string.IsNullOrEmpty(shop.Layout[i].Item)) return i;
            return -1;
        }

        private (PartDef part, int misses, string reason, string action) CurrentStockNeed(OwnedShop shop, bool inStockOnly = false)
        {
            if (shop.RetailKind != "computer" || shop.Sim.TodayLost == 0) return default;
            (PartDef part, int misses, string reason, string action) covered = default;
            var lost = shop.Sim.TodayVisitDetails(true)
                .Where(v => v.Reason == LeaveReason.NoStock && v.ProductName != null)
                .GroupBy(v => v.ProductName).OrderByDescending(g => g.Count()).ThenBy(g => g.Min(v => v.ArrivalMinute));
            foreach (var group in lost)
            {
                var part = PartCatalog.All.FirstOrDefault(p => p.Name == group.Key);
                if (part == null || (inStockOnly || group.Count() < 2) && shop.Sim.Stock.CountAll(part) == 0) continue;
                var response = StockResponse(shop, part);
                if (response.action != null) return (part, group.Count(), response.reason, response.action);
                if (covered.part == null && response.reason != "已上架") covered = (part, group.Count(), response.reason, null);
            }
            return covered;
        }

        private void RespondToShortage(PartDef part)
        {
            var response = StockResponse(S.CurrentShop, part);
            if (response.action == null) { RebuildDock(); return; }
            if (response.action == "看进价") { OpenPartQuotes(part.Category); return; }
            if (response.action is "上架陈列" or "看库存")
            {
                OpenDock();
                SelectTab(ShopTab.Stock);
                int slot = EmptyShelf(S.CurrentShop);
                if (slot >= 0 && response.action == "上架陈列") OpenShelfKindChooser(slot);
                return;
            }
            if (S.ShopSupplyMarketId(S.RetailKind) is not string id) return;
            var market = S.PurchaseDestination(S.City.GetPlace(id));
            _shopTabs[market.Id] = PartCatalog.CategoryName(part.Category);
            S.BeginCityTravel(market.Id);
        }

        private bool TryShowTodayLoss()
        {
            if (!S.InPlayerShop || S.IsRenovating || S.PlayerShop.Queue.Count > 0 || S.PlayerShop.TodayLost < 2) return false;
            var need = CurrentStockNeed(S.CurrentShop);
            if (need.misses < 2 || need.action == null || need.action == "看进价") return false;
            SetQuestCard("今日流失", need.part.Name, $"{need.misses} 人没买到 · {need.reason}",
                actionLabel: need.action, action: () =>
                {
                    S.SetShopSuggestionAside();
                    RespondToShortage(need.part);
                });
            _dismissBreak = S.SetShopSuggestionAside;
            _breakDetails = () => OpenShopVisitDetails(S.CurrentShop, true);
            return true;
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
                    here ? "按 F 或点柜台收款" : "点开柜台查看排队订单",
                    progress: $"{shop.Queue.Count} 人排队", actionLabel: here ? "结账" : "看看柜台",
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
                    if (!S.IsWholesalerOpen)
                    {
                        SetQuestCard("今日经营", "货架空了", S.Clock.Today.IsWeekend ? "电子市场周一开市，先看看其他货源。" : "电子市场已休息。",
                            actionLabel: "查看采购", action: OpenCityProcurement);
                        return true;
                    }
                    SetQuestCard("今日经营", "货架空了", "再进一批货，或在员工页安排进货员。",
                        actionLabel: label, action: action);
                }
                return true;
            }
            if (q?.Id == "sale" && S.RetailKind == "computer" && shop.TodayLost >= 2 &&
                !S.Flags.Contains("opening:tried-demand") && S.ShelfIndexes() is { Count: 1 } slots &&
                CurrentStockNeed(S.CurrentShop, inStockOnly: true) is var need &&
                need.misses >= 2 && need.part != null && shop.Stock.CountAll(need.part) > 0)
            {
                var kind = ShelfKinds.ForCategory(need.part.Category);
                if (S.ShelfKindAt(slots[0])?.Id != kind.Id)
                {
                    string category = ShelfKinds.NameOf(kind.Id);
                    SetQuestCard("今日流失", $"{need.misses} 人找过 {need.part.Name}",
                        "后仓有货。换个品类试试？原来的货会留在后仓。",
                        actionLabel: "改摆" + category, action: () =>
                        {
                            if (shop.Queue.Count == 0 && shop.Stock.CountAll(need.part) > 0 && S.SetShelfKind(slots[0], kind.Id))
                            {
                                S.Flags.Add("opening:tried-demand");
                                if (DockOpen) RebuildDock();
                                UpdateQuestTracker();
                            }
                        });
                    return true;
                }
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
