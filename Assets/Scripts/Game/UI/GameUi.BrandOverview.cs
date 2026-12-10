using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private readonly HashSet<string> _expandedBrands = new HashSet<string>();
        private RectTransform BrandCard(Transform parent, string title)
        {
            var card = Ui.Panel(parent, "BrandCard", Ui.PanelBg2).rectTransform;
            Ui.VList(card, 5, 10);
            if (!string.IsNullOrEmpty(title)) Line(card, title, 20, Ui.Accent);
            return card;
        }

        private void BuildBrandOverview(Transform body, Window w, BrandBusinessState state)
        {
            if (state.Brands.Length == 0)
            {
                var entry = Ui.FlatPanel(body, "BrandRegistrationEntry", Ui.FlatWell).rectTransform;
                Ui.VList(entry, 8, 12);
                Line(entry, GameText.Translate("请到青湾企业服务中心登记公司。"), 18);
                var actions = Ui.Row(entry, 42, 8);
                Ui.Size(Ui.Rect(actions, "Spacer"), 0, 42, 1);
                var link = Ui.Size(Ui.Rect(actions, "CompanyRegistrationLink"), 242, 42);
                Ui.VList(link, 0, 0);
                CompanyCenterLink(link, primary: true);
                return;
            }
            SectionBand(body, GameText.Format("所有品牌 · 共{0}个", state.Brands.Length));
            var remaining = GameSession.BrandKinds.Where(kind => !state.Brands.Any(b => b.Kind == kind)).ToArray();
            if (remaining.Length > 0) CompanyCenterLink(body, primary: true);
            Line(body, GameText.Render(null, $"统计区间：{new GameDate(S.BrandStatsFirstDay)}—{S.Clock.Today}（含今天）"), 15, Ui.Dim);
            long now = S.Clock.Now.TotalMinutes;
            var activeEndorsers = S.KolStreaming.Contracts.Where(c => !c.Ended && c.SignedAt <= now && now < c.EndAt)
                .ToLookup(c => c.BrandId);
            foreach (var brand in state.Brands)
            {
                var b = brand;
                var shops = S.MyShops.Where(s => b.ShopIds.Contains(s.Place.Id) && s.RetailKind == b.Kind).ToArray();
                var endorsers = activeEndorsers[b.Id].ToArray();
                var card = BrandCard(body, "");
                BuildBrandOverviewHeading(card, w, b, endorsers.Length);
                var metrics = Ui.Row(card, 56, 8);
                BrandMetric(metrics, "旗下门店", GameText.Format("{0}家", shops.Length));
                BrandMetric(metrics, "近7天营收", S.BrandWeeklyRevenue(b.Id).ToString());
                BrandMetric(metrics, "近7天支出", S.BrandWeeklyExpenses(b.Id).ToString());
                BrandMetric(metrics, "口碑", b.Reputation.ToString());
                BrandMetric(metrics, "知名度", b.Influence.ToString());
                Line(card, GameText.Format("近7天实际到店 {0}人次", S.BrandActualVisits(b.Id)), 16, Ui.Dim);
                bool kolAvailable = S.KolAmbassadorAccessBlocker == null;
                if (kolAvailable) BuildBrandOverviewEndorsers(card, b.Id, endorsers);
                var actions = Ui.Row(card, 36, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate(_expandedBrands.Contains(b.Id) ? "收起旗下门店" : "展开旗下门店"), () =>
                {
                    if (!_expandedBrands.Remove(b.Id)) _expandedBrands.Add(b.Id);
                    w.Rebuild();
                }, 17), -1, 36, 1).name = "BrandExpand_" + b.Id;
                if (kolAvailable)
                    Ui.Size(Ui.Button(actions, GameText.Translate("查看品牌代言人"), () =>
                    {
                        _brandId = b.Id;
                        _brandTab = BrandKolTab;
                        _kolPage = "我的代言人";
                        _selectedKolContract = endorsers.FirstOrDefault()?.Id;
                        w.Rebuild();
                    }, 17), -1, 36, 1);
                if (S.DistrictAccessTier >= 3)
                    Ui.Size(Ui.Button(actions, GameText.Translate("机构资源合作"),
                        () => OpenBrandResources(b.Id, w), 17), 166, 36);
                Ui.Size(Ui.Button(actions, GameText.Translate("修改品牌名…"), () => OpenBrandRename(b, w), 17), 182, 36).name = "BrandRename_" + b.Id;
                if (!_expandedBrands.Contains(b.Id)) continue;
                var tableHeader = Ui.Row(card, 28, 6);
                Ui.Size(Ui.Label(tableHeader, "门店 / 状态", 16, color: Ui.Accent), -1, 28, 2);
                Ui.Size(Ui.Label(tableHeader, GameText.Translate("近7天营收"), 16, color: Ui.Accent), -1, 28, 1);
                Ui.Size(Ui.Label(tableHeader, GameText.Translate("近7天支出"), 16, color: Ui.Accent), -1, 28, 1);
                Ui.Size(Ui.Label(tableHeader, GameText.Translate("口碑"), 16, color: Ui.Accent), 80, 28);
                foreach (var shop in shops)
                {
                    var finance = S.GetCityFinance(new GameDate(S.BrandStatsFirstDay), S.Clock.Today, shop.Place.Id);
                    var row = Ui.Row(card, 44, 6);
                    var name = Ui.Rect(row, "BrandShopName"); Ui.Size(name, -1, 44, 2); Ui.VList(name, 2, 0);
                    Ui.Size(Ui.Label(name, S.ShopTitle(shop), 16), -1, 22);
                    Ui.Size(Ui.Label(name, shop.Sim.NotFitted ? "待装修" : shop.Sim.IsOpenAt(S.Clock.Now) ? "营业中" : "已打烊", 14, color: Ui.Dim), -1, 18);
                    Ui.Size(Ui.Label(row, finance.Sales.ToString(), 16), -1, 44, 1);
                    Ui.Size(Ui.Label(row, finance.OperatingOut.ToString(), 16), -1, 44, 1);
                    Ui.Size(Ui.Label(row, shop.Sim.Reputation.ToString("0.#"), 16), 80, 44);
                }
                Line(card, "品牌公共支出 " + S.BrandWeeklyExpenses(b.Id, true) + "，已计入品牌支出。", 15, Ui.Dim);
                Ui.Size(Ui.Button(card, "调整门店归属", () => OpenBrandShopMembership(b.Id), 16), -1, 32);
            }
        }

        private void OpenBrandResources(string brandId, Window overview)
        {
            OpenWindow("机构资源合作", 690, 340, w =>
            {
                var offers = new[]
                {
                    (Institution: "media", Mode: "talent", Name: "媒体宣传"),
                    (Institution: "exhibition", Mode: "sponsor", Name: "展会赞助"),
                    (Institution: "channel", Mode: "channel", Name: "独家渠道")
                };
                int today = S.Clock.Today.TotalDays;
                var resources = S.BrandBusiness.Resources;
                foreach (var offer in offers)
                {
                    string title = GameText.Translate(offer.Name);
                    var active = resources.FirstOrDefault(resource => resource.Institution == offer.Institution
                        && resource.End > today && (resource.BrandId == brandId || offer.Mode == "channel"));
                    var row = Ui.Row(w.Content, 52, 8);
                    Ui.Size(Ui.Label(row, title, 19), 0, 52, 1);
                    if (active != null)
                    {
                        Ui.Size(Ui.Label(row, GameText.Format("合约剩余 {0} 天", active.End - today), 17,
                            color: active.BrandId == brandId ? Ui.Good : Ui.Dim), 210, 52);
                        continue;
                    }
                    var fee = GameSession.BrandResourceFee(offer.Mode);
                    Ui.Size(Ui.Button(row, GameText.Format("签约 · {0}", fee), () =>
                        ConfirmBusiness(title, GameText.Format("支付 {0}，签署 90 天合作。", fee), () =>
                        {
                            if (!S.SignBrandResource(brandId, offer.Institution, offer.Mode)) return;
                            w.Rebuild();
                            overview.Rebuild();
                        }), 17, Ui.ButtonBg), 210, 40);
                }
            }, scrollContent: false);
        }

        private void BuildBrandOverviewHeading(Transform card, Window w, BrandRecord brand, int endorsers)
        {
            var row = Ui.Row(card, 40, 8);
            string title = brand.Name + " · " + GameText.Translate(RetailShopTypes.Name(brand.Kind))
                + " · " + GameText.Translate(brand.Position == "value" ? "实惠定位" : "品质定位");
            Ui.Size(Ui.Label(row, title, 20, color: Ui.Accent), 0, 40, 1);
            if (S.KolAmbassadorAccessBlocker != null) return;
            Ui.Size(Ui.Label(row, GameText.Format("{0} · 代言名额 {1}/{2}", GameText.Translate(S.BrandLevelName(brand.Id)), endorsers, S.BrandKolCapacity(brand.Id)),
                15, color: Ui.Dim), 194, 40);
            if (brand.Level >= 2) return;
            string blocker = S.KolUpgradeBlocker(brand.Id, GameText.Render);
            if (blocker != null)
                Ui.Size(Ui.Label(row, blocker, 14, TextAnchor.MiddleRight, Ui.Dim), 165, 40);
            var upgrade = Ui.Button(row, GameText.Translate(brand.Level == 0 ? "升级中级 · ¥20,000" : "升级高级 · ¥100,000"), () =>
                ConfirmBusiness(GameText.Translate("升级品牌"), GameText.Translate(brand.Level == 0 ? "支付¥20,000，代言名额由3人增至7人。" : "支付¥100,000，代言名额由7人增至12人。"),
                    () => { S.UpgradeKolBrand(brand.Id); w.Rebuild(); }), 16, Ui.ButtonBg, blocker == null);
            Ui.Size(upgrade, 190, 34).name = "KolBrandUpgrade_" + brand.Id;
        }

        private void BuildBrandOverviewEndorsers(Transform card, string brandId, KolLiveContract[] endorsers)
        {
            if (endorsers.Length == 0)
            {
                Line(card, GameText.Translate("当前暂无代言人"), 16, Ui.Dim);
                return;
            }

            Line(card, $"当前代言人 · {endorsers.Length}人　｜　近7天品牌直播贡献", 17, Ui.Accent);
            long from = S.BrandStatsFirstDay * 1440L;
            long now = S.Clock.Now.TotalMinutes;
            var recent = S.KolBrandHistory(brandId).Where(s => s.EndsAt >= from && s.EndsAt <= now).ToLookup(s => s.PersonId);
            for (int i = 0; i < endorsers.Length; i += 2)
            {
                var row = Ui.Row(card, 72, 8);
                foreach (var endorser in endorsers.Skip(i).Take(2))
                {
                    var profile = Ui.Panel(row, "BrandEndorser_" + endorser.PersonId, Ui.PanelBg).rectTransform;
                    Ui.Size(profile, 0, 72, 1);
                    var details = Ui.Row(profile, 58, 8).Fill(6);
                    KolAvatar(details, endorser.PersonId, 45, 58);
                    var info = Ui.Rect(details, "BrandEndorserInfo");
                    Ui.Size(info, 0, 58, 1);
                    Ui.VList(info, 0, 0);
                    var shows = recent[endorser.PersonId];
                    int awareness = shows.Sum(s => s.InfluenceAfter - s.InfluenceBefore);
                    int reputation = shows.Sum(s => s.ReputationAfter - s.ReputationBefore);
                    Line(info, $"{S.CityPerson(endorser.PersonId).Name} · 完成 {shows.Count()} 场", 17);
                    Line(info, shows.Any() ? $"知名度 {awareness:+0;-0;0}　·　口碑 {reputation:+0;-0;0}" : "近7天暂无品牌直播结算", 15,
                        awareness != 0 || reputation != 0 ? Ui.Good : Ui.Dim);
                }
                if (i + 1 == endorsers.Length) Ui.Size(Ui.Rect(row, "EmptyEndorserCell"), 0, 72, 1);
            }
        }

        private Text BrandMetric(Transform row, string label, string value)
        {
            var cell = Ui.Rect(row, "BrandMetric"); Ui.Size(cell, -1, 56, 1); Ui.VList(cell, 3, 0);
            Ui.Size(Ui.Label(cell, GameText.Translate(label), 15, color: Ui.Dim), -1, 22);
            return Ui.Size(Ui.Label(cell, value, 20, color: Ui.Accent), -1, 28);
        }

        private void OpenBrandRename(BrandRecord brand, Window overview)
        {
            OpenWindow("修改品牌名 · " + brand.Name, 620, 345, w =>
            {
                Para(w.Content, "每次确认改名，当前口碑和知名度各减半，结果向下取整。", 17);
                var metrics = Ui.Row(w.Content, 56, 8);
                BrandMetric(metrics, "改名后口碑", $"{brand.Reputation} → {brand.Reputation / 2}");
                BrandMetric(metrics, "改名后知名度", $"{brand.Influence} → {brand.Influence / 2}");
                var input = Ui.TextInput(w.Content, brand.Name, "输入新品牌名（2—16字）", null);
                Ui.Size(input, -1, 40);
                var actions = Ui.Row(w.Content, 40, 8);
                Ui.Size(Ui.Button(actions, "取消", w.Close, 17, Ui.ButtonSecondary), -1, 40, 1);
                Ui.Size(Ui.Button(actions, "确认改名", () =>
                {
                    if (!S.RenameBrand(brand.Id, input.text)) return;
                    w.Close();
                    overview.Rebuild();
                }, 17, Ui.ButtonHot), -1, 40, 1);
            });
        }

        private void OpenBrandShopMembership(string brandId)
        {
            OpenWindow("调整品牌门店归属", 760, 650, w =>
            {
                var brand = S.BrandBusiness.Brands.First(b => b.Id == brandId);
                Para(w.Content, "同品类自营门店共享品牌知名度和口碑。纳入品牌后，门店会计入品牌统计。至少保留一家门店。", 17);
                var list = Ui.Scroll(w.Content, 450);
                foreach (var shop in S.MyShops.Where(s => s.RetailKind == brand.Kind))
                {
                    string id = shop.Place.Id;
                    BrandButton(list, (brand.ShopIds.Contains(id) ? "已纳入 · 移出 " : "未纳入 · 加入 ") + S.ShopTitle(shop),
                        () => S.ToggleBrandShop(brandId, id), w);
                }
                Ui.Size(Ui.Button(w.Content, "返回品牌总览", () => { w.Close(); RebuildWindows(); }, 17), -1, 38);
            });
        }
    }
}
