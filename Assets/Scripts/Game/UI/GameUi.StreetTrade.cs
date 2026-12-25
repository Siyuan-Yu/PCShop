using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void StreetStoreButton(Transform row, Place place, bool lot)
        {
            if (S.StreetShop == null || !S.IsPlaceOpen(place)) return;
            if (lot)
            {
                var lotToday = S.MarketBatch();
                if (!S.StallSells(place, PartCatalog.Get(lotToday.PartId))) return;
                Ui.Size(Ui.Button(row, lotToday.Sold ? "尾货已售" : lotToday.ReservedBy != null ? "熟人留货 · 九折" : "今日尾货 · 抽一盒",
                    () => OpenStreetTrade(), 16, Ui.ButtonHot, !lotToday.Sold), 176, 36).name = "MarketBoxes";
            }
            else if (S.StreetPitchOpen(place))
                Ui.Size(Ui.Button(row, "限量促销", () => OpenStreetDesk(S.StreetShop), 17, Ui.ButtonHot), 126, 36)
                    .name = "OpenStreetPitch";
        }

        private void OpenStreetTrade()
        {
            var shop = S.StreetShop;
            if (shop == null) return;
            OpenWindow("电子市场   /   拆箱看货", 826, 636, w =>
            {
                if (!S.CanTradeOnStreet(shop)) { Line(w.Content, "这家店已经暂停接单。", 18); return; }
                var shops = S.MyShops.Where(S.CanTradeOnStreet).ToArray();
                if (shops.Length > 1)
                {
                    var row = Ui.Row(w.Content, 40);
                    Ui.Size(Ui.Label(row, S.ShopTitle(shop), 18), 0, 38, 1);
                    Ui.Size(Ui.Button(row, "换一家店", () =>
                    {
                        shop = shops[(Array.IndexOf(shops, shop) + 1) % shops.Length];
                        w.Rebuild();
                    }, 16, Ui.ButtonSecondary), 132, 38);
                }
                BuildStreetLot(w, shop);
            }, fitContent: true);
        }

        private static void StreetBand(Transform parent, string title, string detail)
        {
            var band = Ui.Size(Ui.Panel(parent, "PriceBoard", LaneGreen), -1, 88);
            var heading = LaneText(band.transform, title, 24, LaneGold, 18, 7, 14, 36);
            heading.fontStyle = FontStyle.Bold;
            FitText(heading, 16, 24);
            FitText(LaneText(band.transform, detail, 17, Color.white, 18, 44, 14, 34), 14, 17);
        }

        private void PromotionCounter(OwnedShop shop)
        {
            var product = S.PromotionProducts(shop).FirstOrDefault();
            string lead = product == null ? "选款和补货" : MarketDirection(product) + "   ·   " +
                (shop.Sim.OnShelf(product) > 0 ? "选一款开卖" : "看看货源");
            var button = Ui.Size(Ui.Button(C, "", () => OpenStreetDesk(shop), 17, Ui.ButtonBg), -1, 43);
            button.name = "ShopStreetDesk";
            var text = button.GetComponentInChildren<Text>();
            FitText(text, 14, 17);
            void Show()
            {
                var p = S.PitchFor(shop);
                text.text = p != null && p.Day == S.Clock.Today.TotalDays
                    ? (p.Finished(S.Clock.Now.TotalMinutes) ? "促销小票" : "促销中") + $"   ·   到店 {p.Visitors}   成交 {p.Paid}   实收 {Money.FromCents(p.RevenueCents)}  ›"
                    : "限量促销   ·   " + lead + "  ›";
            }
            Show();
            _counterRefresh.Add(Show);
        }

        private StreetPitch _watchPromotion;
        private int _watchPromotionDay = -1;
        private void CheckPromotionReceipt()
        {
            if (!S.InPlayerShop || MainMenuOpen || AnyModalOpen || S.IsRenovating) return;
            var p = S.PitchFor(S.CurrentShop);
            if (p == null || p.Day != S.Clock.Today.TotalDays || p.AutoIssued || p.ExpiresAt <= 0) return;
            if (!p.Finished(S.Clock.Now.TotalMinutes))
            {
                _watchPromotion = p;
                _watchPromotionDay = p.Day;
            }
            else if (_watchPromotion == p && _watchPromotionDay == p.Day)
            {
                _watchPromotion = null;
                // 在店内用同一张小票显示结果，外出时仍能收到简报。
                var summary = S.StreetPromotionResult(S.CurrentShop, p);
                int duplicate = _toasts.FindIndex(item => item.illustration == null && item.message == summary);
                if (duplicate >= 0) { RemoveToastAt(duplicate); LayoutToastCards(); }
                ShowTradingSlip("限量促销   /   本轮结束", PartCatalog.Get(p.PartId).Name, Money.FromCents(p.RevenueCents).ToString(),
                    $"到店 {p.Visitors} 人   ·   成交 {p.Paid} 单   ·   估算毛利 {Money.FromCents(p.RevenueCents - p.CostCents)}\n" +
                    (p.Impatient > 0 ? $"有 {p.Impatient} 位等不及走了，下次可以少放几件。" :
                    p.CrossSales > 0 ? $"其中 {p.CrossSales} 单买了其他商品。" : "在柜台点「促销小票」看明细和补货价。"), 5);
            }
        }

        private string MarketDirection(PartDef part)
        {
            double move = S.StreetMove(part);
            string change = Math.Abs(move) < .05 ? "持平" : move.ToString("+0.0;-0.0") + "%";
            string label = $"{PartCatalog.CategoryName(part.Category)}近几日 {change}";
            return S.HeardPartPrice(part.Category) is string rumor ? label + " · " + rumor : label;
        }

        private void OpenStreetDesk(OwnedShop shop)
        {
            int selected = 0;
            OpenWindow("限量促销", 804, 680, w =>
            {
                if (!S.CanTradeOnStreet(shop)) { Line(w.Content, "这家店已暂停营业。", 18); return; }
                var root = w.Content;
                var pitch = S.PitchFor(shop);
                bool launched = S.PitchBlocker(shop) != null;
                var parts = S.PromotionProducts(shop).ToArray();
                var row = Ui.Row(root, 40);
                var shops = S.MyShops.Where(S.CanTradeOnStreet).ToArray();
                var title = Ui.Size(Ui.Label(row, S.ShopTitle(shop), 19), 0, 39, 1);
                FitText(title, 15, 19);
                if (shops.Length > 1)
                    Ui.Size(Ui.Button(row, "换店", () =>
                    {
                        shop = shops[(Array.IndexOf(shops, shop) + 1) % shops.Length];
                        selected = 0;
                        w.Rebuild();
                    }, 16), 88, 38);
                bool delegated = pitch?.Delegate == true;
                Ui.Size(Ui.Button(row, delegated ? "已委托店员  ›" : "店员代办  ›",
                    () => OpenPromotionStaff(shop, w), 16, delegated ? Ui.ButtonHot : Ui.ButtonSecondary), 154, 38).name = "PromoStaff";

                if (launched && pitch != null)
                {
                    ShowPromotionResults(root, pitch);
                    BuildSupply(w, shop, PartCatalog.Get(pitch.PartId));
                    return;
                }

                if (pitch?.Invited > 0)
                    Line(root, "上次" + (pitch.AutoIssued ? "店员" : "") + "促销   " + PartCatalog.Get(pitch.PartId).Name +
                        $"   ·   到店 {pitch.Visitors} 人   ·   成交 {pitch.Paid} 单   ·   实收 {Money.FromCents(pitch.RevenueCents)}", 16, Ui.Dim);
                if (parts.Length == 0)
                {
                    StreetBand(root, "先给配件留个位置", "在店里放好货架，选好要卖的配件品类。");
                    return;
                }
                selected = Math.Min(selected, parts.Length - 1);
                var part = parts[selected];
                int shelf = shop.Sim.OnShelf(part);
                var cost = S.StreetCost(shop, part);
                var product = Ui.Row(root, 68);
                ItemPortrait(product, part.Id, 64);
                var name = Ui.Size(Ui.Label(product, $"{part.Name}   ·   在架 {shelf} 件\n店价 {shop.Sim.PriceOf(part)}     {cost.Source} {Money.FromCents(cost.Cents)}", 18), 0, 66, 1);
                FitText(name, 14, 18);
                if (parts.Length > 1)
                    Ui.Size(Ui.Button(product, $"换款  {selected + 1}/{parts.Length}", () =>
                    {
                        selected = (selected + 1) % parts.Length;
                        w.Rebuild();
                    }, 16, Ui.ButtonSecondary), 135, 42).name = "PromoNextProduct";

                var rival = S.StreetHasRival(part) ? "附近店价 " : "街头参考 ";
                var light = S.PromotionQuote(shop, part, false);
                var rush = S.PromotionQuote(shop, part, true);
                string context = shelf == 0
                    ? (shop.Sim.Stock.CountAll(part) > 0 ? "后仓有货，腾出货架再开卖。" : "等货上架后再做活动。在途商品不占名额。")
                    : !shop.Sim.IsOpen ? "等店里开门、有人收款后再开卖。"
                    : rush.Count == 0 ? (S.Clock.MinuteOfDay >= 1435 || !shop.Sim.InHours(S.Clock.Now.AddMinutes(5))
                        ? "快打烊了，明天再来。" : "折后价还是偏高，先调低店价或换一款。")
                    : light.Count == rush.Count ? $"同样最多 {light.Count} 人 · 95 折售完多留 {Money.FromCents((light.Price - rush.Price) * light.Count)} 毛利"
                    : S.StreetMove(part) >= .5 ? "行情在涨，来询价的人会多些。多备货，或保住单件利润。"
                    : S.StreetMove(part) <= -.5 ? "行情在跌，询价的人少了。留意降价后的利润。"
                    : "折扣越大，来的人越多。只有活动顾客享受这次优惠。";
                StreetBand(root, MarketDirection(part) + "     ·     " + rival + S.StreetReference(part), context);
                if (shop.Sim.IsOpen && rush.Count > 0)
                {
                    var cards = Ui.Row(root, 163, 12);
                    Plan(false, light);
                    Plan(true, rush);
                    void Plan(bool fast, (long Price, int Count) plan)
                    {
                        long gross = (plan.Price - cost.Cents) * plan.Count;
                        var tile = Ui.Size(Ui.Panel(cards, fast ? "Rush" : "Steady", LanePaper), 0, 162, 1);
                        var t = tile.transform;
                        string offer = (fast ? "88 折" : "95 折") + "   ·   " + Money.FromCents(plan.Price) + " / 件";
                        LaneText(t, offer, 21, LaneGreen, 14, 5, 8, 35).fontStyle = FontStyle.Bold;
                        string margin = plan.Count > 0 ? $"最多 {plan.Count} 人   ·   售完估算毛利 {Money.FromCents(gross)}" : "这个价格暂时没人来";
                        FitText(LaneText(t, margin, 17, gross <= 0 ? Ui.Warn : Ui.TextColor, 14, 41, 12, 35), 14, 17);
                        string pace = plan.Count <= 1 ? (plan.Count == 0 ? "可以先调低店价" : "限 1 件") :
                            fast ? "每 6 分钟一位，留意排队" : "每 15 分钟一位，慢慢卖";
                        LaneText(t, pace, 16, Ui.Dim, 14, 72, 10, 30);
                        var go = Ui.Button(t, plan.Count == 0 ? "暂无顾客" : (fast ? "限量抢购" : "小幅让利") + $"   ·   {plan.Count} 件", () =>
                        {
                            if (!S.LaunchPromotion(shop, part, fast, plan.Price, plan.Count))
                            { Toast("库存或报价变了，请重新看看。"); w.Rebuild(); return; }
                            w.Close();
                            SoundFx.Play(Sfx.Purchase);
                            Toast($"{part.Name} 开卖了，活动顾客约 5 分钟后开始到店。");
                        }, 19, (fast == (rush.Count > light.Count)) ? Ui.ButtonHot : Ui.ButtonSecondary, plan.Count > 0);
                        go.name = fast ? "PromoteRush" : "PromoteLight";
                        ((RectTransform)go.transform).Anchor(0, 0, 1, 0, 10, 10, 10, -57);
                    }
                    Line(root, "每店每天一次，只给活动顾客打折。缺货会流失，同行的朋友可能买别的。", 16, Ui.Dim);
                }
                BuildSupply(w, shop, part);
            }, fitContent: true);
        }

        private void BuildSupply(Window w, OwnedShop shop, PartDef part)
        {
            int incoming = S.PromotionIncoming(shop, part);
            int have = shop.Sim.Stock.CountAll(part);
            int need = S.PromotionShortfall(shop, part);
            var place = S.ShopSupplyMarketId("computer") is string id ? S.PurchaseDestination(S.City.GetPlace(id)) : null;
            var market = place != null && S.StallSells(place, part) ? S.StallPrice(place, part).ToString() : "—";
            Line(w.Content, $"补货    ·    店内 {have} 件    在途及待采 {incoming} 件    |    档口 {market} / 件", 17);
            if (need == 0 && (place == null || S.CurrentPlace == place)) return;
            var actions = Ui.Row(w.Content, 47, 10);
            if (place != null && S.CurrentPlace != place)
                Ui.Size(Ui.Button(actions, S.IsWholesalerOpen ? "去电子市场" : S.Clock.Today.IsWeekend ? "周一开市" : "电子市场休息中", () =>
                {
                    w.Close();
                    _shopTabs[place.Id] = PartCatalog.CategoryName(part.Category);
                    S.BeginCityTravel(place.Id);
                }, 17, Ui.ButtonSecondary, S.IsWholesalerOpen), 0, 45, 1).name = "PromoMarket";
            if (need <= 0) return;
            if (!S.HasSmartphone)
            {
                Ui.Size(Ui.Label(actions, "买到智能手机后可直接网购", 16, TextAnchor.MiddleCenter, Ui.Dim), 0, 45, 1.25f);
                return;
            }
            if (!S.HasApp(PhoneApps.Shop))
            {
                Ui.Size(Ui.Button(actions, "免费安装「网购」", () =>
                {
                    if (S.InstallApp(PhoneApps.Shop)) w.Rebuild();
                }, 17, Ui.ButtonSecondary), 0, 45, 1.3f).name = "PromoInstall";
                return;
            }
            var quote = S.QuoteOnlinePartOrder(part, need, shop);
            string blocker = quote.Blocker ?? (S.ShopAvailableCash(shop) < quote.Total ? "经营资金不足" : null);
            string caption = blocker == null ? $"网购 {need} 件   ·   含运费 {quote.Total}" : "网购   ·   " + blocker;
            var order = Ui.Size(Ui.Button(actions, caption, () =>
            {
                if (!S.RestockPromotion(shop, part, need, quote.Total)) Toast("库存、资金或报价有变，请重新确认。");
                else SoundFx.Play(Sfx.Purchase);
                if (!w.Closed) w.RequestRebuild();
            }, 17, Ui.ButtonSecondary, blocker == null), 0, 45, 1.6f);
            order.name = "PromoOrder";
            FitText(order.GetComponentInChildren<Text>(), 14, 17);
            if (blocker == null) Line(w.Content, "网购补足 4 件，明早 10 点送到店里。", 15, Ui.Dim);
        }

        private void ShowPromotionResults(Transform root, StreetPitch p)
        {
            bool done = p.Finished(S.Clock.Now.TotalMinutes);
            var part = PartCatalog.Get(p.PartId);
            string title = done ? "本轮结束" : "促销进行中";
            StreetBand(root, (p.AutoIssued ? "店员代办   /   " : "") + title + "    ·    " + part.Name,
                $"活动价 {Money.FromCents(p.PriceCents)}   ·   限 {p.Invited} 件    |    已售 {p.Paid - p.CrossSales} 件" + (p.CrossSales > 0 ? $"，另带动 {p.CrossSales} 单" : ""));
            var metrics = Ui.Row(root, 89, 8);
            void Metric(string label, string value)
            {
                var card = Ui.Size(Ui.Panel(metrics, "Result", LanePaper), 0, 88, 1).transform;
                LaneText(card, label, 16, Ui.Dim, 12, 5, 8, 31);
                var t = LaneText(card, value, 24, LaneGreen, 12, 34, 10, 43);
                t.fontStyle = FontStyle.Bold;
                FitText(t, 14, 24);
            }
            Metric("实际到店", p.Visitors + " 人");
            Metric("成交", p.Paid + " 单");
            Metric("实收", Money.FromCents(p.RevenueCents).ToString());
            Metric("估算毛利", p.UnitCostCents > 0 ? Money.FromCents(p.RevenueCents - p.CostCents).ToString() : "—");
            var rule = Ui.Size(Ui.Panel(root, "Progress", Ui.Edge), -1, 7);
            var fill = Ui.Panel(rule.transform, "Sold", LaneGreen).rectTransform;
            UiFx.Run(fill, .32f, t => fill.Anchor(0, 0, t * (p.Paid - p.CrossSales) / Mathf.Max(1, p.Invited), 1, 0, 0, 0, 0));
            if (p.CrossSales > 0)
                Line(root, $"实收包含其他商品 {Money.FromCents(p.CrossRevenueCents)}。", 16, Ui.Good);
            if (p.Missed > 0)
                Line(root, $"没买 {p.Missed} 人    ·    缺货 {p.OutOfStock}    排队 {p.Impatient}    价格 {p.PriceLost}    其他 {p.Missed - p.OutOfStock - p.Impatient - p.PriceLost}", 17, Ui.Warn);
            Line(root, !done ? "关掉窗口继续营业，顾客需要到柜台结账。"
                : p.Impatient > 0 ? "有人等不及了。下次安排收银员，或少放几件。"
                : p.OutOfStock > 0 ? "活动顾客到店时已经卖完了。下次多备几件，或早点开卖。"
                : p.Sent < p.Invited ? "部分名额没用上。下次留足现货和营业时间。"
                : p.PriceLost > 0 ? "有客人觉得贵，看看进价还有没有下降空间。"
                : "本店明天能再做一次促销。", 17, Ui.Dim);
        }

        private void OpenPromotionStaff(OwnedShop shop, Window parent)
        {
            OpenWindow("店员代办", 644, 392, w =>
            {
                var auto = S.PitchFor(shop)?.Delegate == true;
                bool sell = S.ShopStaff(shop, EmployeeRole.Salesperson).Any();
                bool buy = S.ShopStaff(shop, EmployeeRole.Buyer).Any();
                StreetBand(w.Content, auto ? "日常经营已委托" : "上午留给你，午后店员接手", S.ShopTitle(shop) + "   ·   仅在员工上班时生效");
                Line(w.Content, (sell ? "销售员" : "销售员（空缺）") + "   午后挑一款有利润的现货打 95 折。企业报价提高 2%。", 17);
                Line(w.Content, (buy ? "进货员" : "进货员（空缺）") + "   按清单淘尾货。周五备货由员工页的库存线单独管理。", 17);
                Ui.Size(Ui.Button(w.Content, auto ? "收回委托" : sell || buy ? "交给店员" : "先招聘销售员或进货员", () =>
                {
                    S.DelegateStreetTrade(shop, !auto);
                    w.Close();
                    if (parent != null && !parent.Closed) parent.RequestRebuild();
                }, 18, Ui.ButtonHot, auto || buy || sell), -1, 46).name = "TogglePromotionStaff";
            }, fitContent: true);
        }

        private void BuildStreetLot(Window w, OwnedShop shop)
        {
            var b = S.MarketBatch();
            var part = PartCatalog.Get(b.PartId);
            var root = w.Content;
            string helper = b.FriendSamplePlusOne > 0 ? b.InspectionFriend : S.InspectionFriend;
            bool extra = !b.Sold && b.Sample >= 0 && b.FriendSamplePlusOne == 0 && !string.IsNullOrEmpty(helper);
            if (b.Sold)
                StreetBand(root, $"验收合格 {b.Good} 件  ·  共付 {b.Cost}",
                    $"明早 10 点送到{S.ShopTitle(shop)}。坏件已剔除，均摊每件 {Money.FromCents(b.CostCents / b.Good)}。");
            else StreetBand(root, $"{part.Name}    整箱 {b.Cost}",
                extra ? $"{S.CityPerson(helper)?.Name}跟档口打了招呼，可以再挑一盒免费试机。"
                    : b.FriendSamplePlusOne > 0 ? $"{S.CityPerson(helper)?.Name}帮你多验了一盒。四盒里最多有两件坏货。"
                    : "四盒里有 0 到 2 件坏货。任选一盒试机，再决定要不要整箱拿走。");
            if (!b.Sold)
            {
                var price = shop.Sim.PriceOf(part);
                var stock = shop.Sim.Stock.CountAll(part);
                FitText(Line(root, $"{MarketDirection(part)}   ·   店内 {stock} 件   ·   店价 {price}   ·   95 折卖 {price.Scale(.95)}", 17, Ui.Good), 14, 17);
            }
            var boxes = Ui.Row(root, 151, 12);
            for (int i=0; i<4; i++)
            {
                int index = i;
                bool open = b.Sold || i == b.Sample || i + 1 == b.FriendSamplePlusOne;
                var holder = Ui.Size(Ui.Rect(boxes, "LotBox"), 0, 150, 1);
                if (!open)
                {
                    var btn = Ui.Button(holder, b.Sample < 0 ? $"封箱  0{i+1}\n抽检" : extra ? $"封箱  0{i+1}\n朋友帮验" : $"封箱  0{i+1}", () =>
                    {
                        if (extra ? S.InspectWithFriend(index) : S.InspectBox(index)) w.Rebuild();
                    }, 19, extra ? Ui.ButtonHot : Ui.ButtonSecondary, b.Sample < 0 || extra);
                    ((RectTransform)btn.transform).Fill();
                    btn.name = "InspectLot" + i;
                }
                else
                {
                    var paper = Ui.Panel(holder, "Sample", LanePaper);
                    paper.rectTransform.Fill();
                    var art = FillItemPortrait(holder, b.PartId);
                    art.Anchor(0,0,1,1,12,47,12,9);
                    var stamp = Ui.Panel(holder, "Inspection", b.Working(i) ? LaneGreen : Ui.Warn);
                    stamp.rectTransform.Anchor(0,0,1,0,0,0,0,-38);
                    LaneText(stamp.transform, b.Working(i) ? "通电正常" : "坏件", 18, Color.white, 0,0,0,38,TextAnchor.MiddleCenter);
                    UiFx.PopIn(art, .65f, .24f, i*.035f);
                }
            }
            if (b.Sold)
            {
                Line(root, "到货后，在门店柜台点「限量促销」，就能看看打折后每件能赚多少。", 17, Ui.Dim);
                return;
            }
            var usual = S.StallPrice(S.CurrentPlace, part);
            int max = b.Sample >= 0 && !b.Working(b.Sample) ? 3 : 4;
            if (b.FriendSamplePlusOne > 0 && !b.Working(b.FriendSamplePlusOne - 1)) max--;
            string range = max == 2 ? $"合格品共 2 件 · 每件 {Money.FromCents(b.CostCents / 2)}"
                : $"拆箱后每件合格品约 {Money.FromCents(b.CostCents/max)} 至 {Money.FromCents(b.CostCents/2)}";
            Line(root, $"档口单买 {usual} / 件     ·     {range}", 17);
            var blocker = S.ClearanceBlocker(shop);
            Line(root, blocker ?? $"合格品明早送到{S.ShopTitle(shop)}，坏件不退钱。可用资金剩 {S.ShopAvailableCash(shop) - b.Cost}。", 17,
                blocker != null ? Ui.Dim : Ui.Accent);
            var actions = Ui.Row(root, 48, 10);
            Ui.Size(Ui.Button(actions, "先不拿", w.Close, 18, Ui.ButtonSecondary), 155, 48);
            Ui.Size(Ui.Button(actions, $"整箱拿下   {b.Cost}", () =>
            {
                if (S.BuyClearance(shop)) SoundFx.Play(Sfx.Purchase);
                w.Rebuild();
            }, 19, Ui.ButtonHot, blocker == null), 0, 48, 1).name = "BuyMarketLot";
        }

    }
}
