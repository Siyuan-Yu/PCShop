using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _expoBookingStep;
        private string _expoDesigner;

        private void BuildQuarterlyExpoBooking(Transform body, Window window, BrandRecord brand, BrandBusinessState state)
        {
            if (_expoDraftBrand != brand.Id)
            {
                _expoDraftBrand = brand.Id;
                _expoBooth = _expoBookingStep = 0;
                _expoProducts.Clear();
                _expoKols.Clear();
                _expoDraftShop = _expoDesigner = null;
            }

            int day = S.NextBrandExpoDay;
            var shops = S.MyShops.Where(shop => shop.RetailKind == brand.Kind && brand.ShopIds.Contains(shop.Place.Id))
                .OrderByDescending(shop => S.BrandProducts(shop.Place.Id).Count(p => S.BrandProductCount(shop.Place.Id, p) >= 100)).ToArray();
            var shop = shops.FirstOrDefault(item => item.Place.Id == _expoDraftShop) ?? shops.FirstOrDefault();
            _expoDraftShop = shop?.Place.Id;
            var goods = S.BrandProducts(_expoDraftShop).Distinct().OrderByDescending(id => S.BrandProductCount(_expoDraftShop, id) >= 100).ToArray();
            var kols = S.ExpoAvailableKols(brand.Id, day).Where(id => !state.Exhibits.Any(e =>
                e.Day == day && !e.Finished && !e.Missed && e.BrandId != brand.Id && e.KolIds.Contains(id))).ToArray();
            _expoKols.RemoveWhere(id => !kols.Contains(id));
            _expoProducts.RemoveWhere(id => !goods.Contains(id) || S.BrandProductCount(_expoDraftShop, id) < 100);

            int minimum = GameSession.ExpoMinProducts(_expoBooth), maximum = GameSession.ExpoMaxProducts(_expoBooth);
            int requiredKols = GameSession.ExpoMinKols(_expoBooth);
            bool stockReady = _expoProducts.Count >= minimum && _expoProducts.Count <= maximum;
            bool talentReady = _expoKols.Count >= requiredKols;
            bool posterReady = S.ExpoDraftPosterBlocker(_expoBooth, _expoDesigner) == null;
            string blocker = S.ExpoBookingBlocker(brand.Id, _expoDraftShop, _expoBooth, _expoProducts.ToArray(), _expoKols.ToArray(), GameText.Render)
                ?? S.ExpoDraftPosterBlocker(_expoBooth, _expoDesigner);
            var fee = Money.FromYuan(GameSession.ExpoBoothFee(_expoBooth));
            var poster = Money.FromYuan(GameSession.ExpoPosterFee(_expoBooth));
            var wages = Money.FromYuan(_expoKols.Sum(S.ExpoKolDayQuote) * QuarterlyExpoRules.Days);
            const int reserve = QuarterlyExpoRules.ReservePerProduct;
            var revenue = Money.FromCents(_expoProducts.Sum(id => S.ExpoRetailQuote(id).Cents * reserve * 90 / 100));
            var stockCost = Money.FromCents(_expoProducts.Sum(id => S.ExpoEstimatedUnitCost(_expoDraftShop, id).Cents * reserve));
            var fullSaleNet = revenue - stockCost - fee - poster - wages;

            var headline = Ui.Row(body, 33);
            Ui.Size(Ui.Label(headline, $"云帆会展中心 · {new GameDate(day)}—{new GameDate(day + 3)} · 09:00—17:00", 17), 0, 33, 1);
            Ui.Size(Ui.Label(headline, $"报名截止 {new GameDate(day - 7)}", 16, TextAnchor.MiddleRight,
                S.Clock.Today.TotalDays > day - 7 ? Ui.Warn : Ui.Dim), 208, 33);
            var steps = Ui.Row(body, 40, 6);
            var names = new[] { "展位档位", "展品", "代言人", "海报", "确认" };
            bool[] complete = { _expoBookingStep > 0, stockReady, talentReady, posterReady, false };
            for (int i = 0; i < names.Length; i++)
            {
                int step = i;
                string mark = complete[i] ? $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Good)}>✓</color> " : "";
                Ui.Size(Ui.Tab(steps, mark + names[i], () => OpenStep(step), _expoBookingStep == i), 0, 40, 1).name = "ExpoBookingStep_" + i;
            }

            const int height = 468;
            var content = Ui.Row(body, height, 10);
            var detail = ReportPanel(content, "ExpoBookingStepContent", height, 2.3f);
            var budget = ReportPanel(content, "ExpoBookingBudget", height);
            switch (_expoBookingStep)
            {
                case 0:
                    ReportText(detail, "选择展位档位", 23);
                    for (int i = 0; i < 3; i++)
                    {
                        int size = i;
                        string caption = $"{GameSession.ExpoBoothName(size)} · {Money.FromYuan(GameSession.ExpoBoothFee(size))}"
                            + $"\n<size=16>展品 {GameSession.ExpoMinProducts(size)}–{GameSession.ExpoMaxProducts(size)} 种 · 至少 {GameSession.ExpoMinKols(size)} 位代言人"
                            + (size == 0 ? " · 无需海报" : $" · 海报 {Money.FromYuan(GameSession.ExpoPosterFee(size))}") + "</size>";
                        Ui.Size(Ui.Button(detail, caption, () =>
                        {
                            _expoBooth = size;
                            while (_expoProducts.Count > GameSession.ExpoMaxProducts(size))
                                _expoProducts.Remove(goods.Last(id => _expoProducts.Contains(id)));
                            window.Rebuild();
                        }, 19, Ui.SelectedButton(_expoBooth == size)), -1, 86);
                    }
                    break;
                case 1: BuildExpoStockStep(detail, window, shops, goods, maximum); break;
                case 2: BuildExpoKolStep(detail, window, kols); break;
                case 3: BuildExpoPosterStep(detail, window); break;
                case 4:
                    ReportText(detail, brand.Name + " · " + GameSession.ExpoBoothName(_expoBooth), 23);
                    Para(detail, $"供货门店 · {(_expoDraftShop != null ? S.ShopTitle(shop) : "尚未选择")}", 17);
                    Para(detail, "展品 · " + string.Join("、", goods.Where(_expoProducts.Contains).Select(S.BrandProductName)), 17);
                    Para(detail, "站台代言人 · " + string.Join("、", kols.Where(_expoKols.Contains).Select(id => S.CityPerson(id)?.Name ?? id)), 17);
                    if (_expoBooth > 0) Para(detail, "海报制作 · " + (S.CityPerson(_expoDesigner)?.Name ?? "尚未委托"), 17);
                    Para(detail, $"报名时支付 {fee + poster}，站台费按天结算。", 17);
                    var publicity = QuarterlyExpoRules.PublicityReward(_expoBooth, ExpoRating.Phenomenon);
                    Para(detail, $"现象级回报 · 玩家名望 +{publicity.Fame} · 来源门店知名度 +{publicity.ShopAwareness}", 17, Ui.Good);
                    Para(detail, $"首日 {new GameDate(day)} 09:00—10:00 到接待区报到。报名后每款移交 100 件，闭展时退回未售库存。", 17, Ui.Dim);
                    if (blocker != null) Para(detail, blocker, 16, Ui.Warn);
                    break;
            }
            ReportText(budget, "预算与要求", 21);
            Budget("展位费", fee);
            Budget("海报费", poster);
            Budget("四天站台费", wages);
            Budget("合计", fee + poster + wages);
            if (_expoProducts.Count > 0)
            {
                Budget("全售预计营收", revenue);
                var net = Ui.Row(budget, 31);
                Ui.Size(Ui.Label(net, "全售预计净收益", 17), 0, 31, 1);
                ReportCell(net, fullSaleNet.ToString(), 120, Ui.ChangeColor(fullSaleNet.Cents));
                ReportText(budget, "含进货成本，采购订单另计", 15, Ui.Dim, 22);
            }
            ReportText(budget, $"展品 {_expoProducts.Count} / {minimum}–{maximum} 种", 17, stockReady ? Ui.Good : Ui.Warn);
            ReportText(budget, $"代言人 {_expoKols.Count} / 至少 {requiredKols} 位", 17, talentReady ? Ui.Good : Ui.Warn);
            ReportText(budget, $"展品每款需 {reserve} 件现货", 16, stockReady ? Ui.Good : Ui.Warn);
            if (_expoBooth > 0) ReportText(budget, posterReady ? "海报制作已安排" : "海报待选择制作人", 16, posterReady ? Ui.Good : Ui.Warn);
            var footer = Ui.Row(body, 42, 8);
            Ui.Size(Ui.Button(footer, "返回展会", () => { _expoPage = "overview"; window.Rebuild(); }, 16), 120, 40);
            Ui.Size(Ui.Rect(footer, "ExpoBookingSpacer"), 0, 40, 1);
            if (_expoBookingStep > 0) Ui.Size(Ui.Button(footer, "上一步", () => OpenStep(_expoBookingStep - 1), 17), 105, 40);
            if (_expoBookingStep < 4)
                Ui.Size(Ui.Button(footer, "下一步", () => OpenStep(_expoBookingStep + 1), 17, Ui.ButtonHot), 130, 40);
            else
                Ui.Size(Ui.Button(footer, "确认预订展位", () =>
                {
                    if (!S.BookQuarterlyExpoWithPoster(brand.Id, _expoDraftShop, _expoBooth, goods.Where(_expoProducts.Contains).ToArray(),
                            kols.Where(_expoKols.Contains).ToArray(), _expoDesigner)) { window.Rebuild(); return; }
                    _expoPage = "overview";
                    _expoBookingStep = 0;
                    _expoDraftBrand = null;
                    window.Rebuild();
                    OpenExpoBookingReceipt(brand.Id, day);
                }, 17, Ui.ButtonHot, blocker == null), 154, 40).name = "ExpoBookBooth";

            void OpenStep(int step) { _expoBookingStep = step; window.Rebuild(); }
            void Budget(string label, Money amount)
            {
                var row = Ui.Row(budget, 31);
                Ui.Size(Ui.Label(row, label, 17), 0, 31, 1);
                ReportCell(row, amount.ToString(), 120);
            }
        }

        private void BuildExpoStockStep(Transform parent, Window window, OwnedShop[] shops, string[] goods, int maximum)
        {
            ReportText(parent, "展品与供货门店", 22);
            if (shops.Length == 0) { Para(parent, "这个品牌还没有可供货的门店。", 17, Ui.Warn); return; }
            int choice = Math.Max(0, Array.FindIndex(shops, shop => shop.Place.Id == _expoDraftShop));
            Ui.Size(Ui.Choice(parent, shops.Select(shop => S.ShopTitle(shop)), choice, selected =>
            {
                _expoDraftShop = shops[selected].Place.Id;
                _expoProducts.Clear();
                window.RequestRebuild();
            }), -1, 37).name = "ExpoStockSource";
            ReportText(parent, "每款移交 100 件 · 未售库存闭展退回", 16, Ui.Dim);
            if (goods.Length == 0) { Para(parent, "这家店暂无展品可选。", 17, Ui.Dim); return; }
            Transform list = goods.Length > 14 ? Ui.Scroll(parent, 327) : parent;
            for (int i = 0; i < goods.Length; i += 2)
            {
                var row = Ui.Row(list, 43, 6);
                foreach (string id in goods.Skip(i).Take(2))
                {
                    int count = S.BrandProductCount(_expoDraftShop, id);
                    bool picked = _expoProducts.Contains(id);
                    string caption = (picked ? "✓ " : "") + S.BrandProductName(id) + $"\n<size=15>现货 {count} · {S.ExpoRetailQuote(id)}</size>";
                    Ui.Size(Ui.Button(row, caption, () => { if (!_expoProducts.Remove(id)) _expoProducts.Add(id); window.Rebuild(); },
                        17, Ui.SelectedButton(picked), picked || count >= 100 && _expoProducts.Count < maximum), 0, 43, 1);
                }
                if (i + 1 == goods.Length) Ui.Size(Ui.Rect(row, "ExpoStockEmptySlot"), 0, 43, 1);
            }
        }

        private void BuildExpoKolStep(Transform parent, Window window, string[] kols)
        {
            ReportText(parent, "站台代言人", 22);
            ReportText(parent, "可邀请合约覆盖全部四天的本品牌代言人。", 16, Ui.Dim, 30);
            if (kols.Length == 0) { Para(parent, "目前没有可参展的代言人。", 17, Ui.Warn); return; }
            Transform list = kols.Length > 10 ? Ui.Scroll(parent, 376) : parent;
            for (int i = 0; i < kols.Length; i += 2)
            {
                var row = Ui.Row(list, 65, 8);
                foreach (var id in kols.Skip(i).Take(2))
                {
                    bool selected = _expoKols.Contains(id);
                    var card = Ui.Size(Ui.Button(row, "", () => { if (!_expoKols.Remove(id)) _expoKols.Add(id); window.Rebuild(); },
                        17, Ui.SelectedButton(selected)), 0, 65, 1);
                    var cardBody = Ui.Row(card.transform, 61, 6).Anchor(0, 0, 1, 1, 7, 1, 7, 1);
                    Ui.Size(PersonSummary(cardBody, id, (selected ? "✓ " : "") + (S.CityPerson(id)?.Name ?? id),
                        $"每天 {Money.FromYuan(S.ExpoKolDayQuote(id))}", 58), 0, 58, 1);
                }
                if (i + 1 == kols.Length) Ui.Size(Ui.Rect(row, "ExpoKolEmptySlot"), 0, 65, 1);
            }
        }

        private void BuildExpoPosterStep(Transform parent, Window window)
        {
            ReportText(parent, "展位海报", 22);
            if (_expoBooth == 0) { Para(parent, "小型摊位无需制作海报。", 18); return; }
            Para(parent, $"制作费 {Money.FromYuan(GameSession.ExpoPosterFee(_expoBooth))}，确认报名后委托，耗时 24 小时。", 17, Ui.Dim);
            var designers = new[] { "life_designer", "resident_dengyue", "life_creator" };
            foreach (string person in designers)
            {
                var definition = S.CityPerson(person);
                if (definition == null) continue;
                bool known = S.IsMet(person);
                Ui.Size(Ui.Button(parent, definition.Name + (known ? "" : " · 尚未认识"),
                    () => { _expoDesigner = person; window.Rebuild(); }, 18,
                    Ui.SelectedButton(_expoDesigner == person), known), -1, 46);
            }
        }
    }
}
