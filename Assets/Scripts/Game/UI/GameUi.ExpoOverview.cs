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
        private string _expoPage = "overview";

        private void BuildQuarterlyExpo(Transform body, Window w, BrandRecord brand, BrandBusinessState state)
        {
            if (_expoPage != "overview")
            {
                if (_expoPage == "booking") { BuildQuarterlyExpoBooking(body, w, brand, state); return; }
                Ui.Size(Ui.Button(body, GameText.Translate("返回展会总览"), () => { _expoPage = "overview"; w.Rebuild(); }, 17, Ui.ButtonSecondary), -1, 36);
                if (_expoPage == "history")
                {
                    foreach (var past in state.Exhibits.Where(e => e.BrandId == brand.Id && (e.Finished || e.Missed)).OrderByDescending(e => e.Day))
                        BuildExpoResult(body, past);
                    return;
                }
            }
            var exhibit = state.Exhibits.Where(e => e.BrandId == brand.Id && !e.Finished && !e.Missed).OrderBy(e => e.Day).FirstOrDefault();
            if (exhibit != null && exhibit.Format != 2) { BuildLegacyExpoCard(body, w, exhibit); return; }
            int day = exhibit?.Day ?? S.NextBrandExpoDay;
            var heading = BrandCard(body, GameText.Translate("本季度展会 · 云帆会展中心"));
            Line(heading, GameText.Format("{0}—{1} · 每日09:00—17:00", LocalizedDate(new GameDate(day)), LocalizedDate(new GameDate(day + 3))), 18);
            Line(heading, exhibit == null ? GameText.Format("尚未报名 · 报名截止 {0}", LocalizedDate(new GameDate(day - 7)))
                : exhibit.Attending ? GameText.Format("现场进行中 · 第{0}天", Math.Clamp(S.Clock.Today.TotalDays - exhibit.Day + 1, 1, QuarterlyExpoRules.Days))
                : day > S.Clock.Today.TotalDays ? GameText.Format("已报名 · 距开幕{0}天", day - S.Clock.Today.TotalDays)
                : GameText.Translate("已报名 · 已到展期"), 18, Ui.Accent);
            int roundsPerDay = exhibit is { Attending: true, FlowVersion: 0 } ? 6 : QuarterlyExpoRules.RoundsPerDay;
            Para(heading, GameText.Format("展期 {0} 天 · 每天 {1} 个现场环节。门店照常营业，租金照常结算。",
                QuarterlyExpoRules.Days, roundsPerDay), 15, Ui.Dim);
            if (exhibit != null && !exhibit.Attending)
                Para(heading, GameText.Format("请于{0} 09:00—10:00亲自到云帆会展中心报到。已加入日程，前一天及出发前会提醒。",
                    LocalizedDate(new GameDate(exhibit.Day))), 18, Ui.Good);
            if (exhibit == null)
            {
                bool bookingOpen = S.Clock.Today.TotalDays <= day - 7;
                Ui.Size(Ui.Button(body, GameText.Translate("报名参展 · 选择摊位、展品与KOL"), () => { _expoPage = "booking"; w.Rebuild(); }, 18, Ui.ButtonBg, bookingOpen), -1, 44).name = "BrandExpoBooking";
                if (!bookingOpen) Para(body, GameText.Translate("本届报名已截止，可以到会展中心参观，下一季度再报名。"), 17);
                var latest = state.Exhibits.Where(e => e.BrandId == brand.Id).OrderByDescending(e => e.Day).FirstOrDefault();
                if (latest != null) BuildExpoResult(body, latest);
                ExpoTravelButton(body);
            }
            else if (_expoPage != "overview")
            {
                BuildExpoPreparationDetail(body, w, exhibit);
            }
            else
            {
                var e = exhibit;
                Line(body, GameText.Translate("参展筹备"), 21, Ui.Accent);
                var summary = Ui.Row(body, 62, 8);
                BrandMetric(summary, GameText.Translate("摊位"), GameText.Format("{0} · 已预订", GameText.Translate(GameSession.ExpoBoothName(e.Booth))));
                BrandMetric(summary, GameText.Translate("展品"), GameText.Format("{0} 种 · 每种 100 件", e.Products.Length));
                var details = Ui.Row(body, 34, 8);
                ExpoDetailButton(details, w, "查看报名与费用", "fees");
                ExpoDetailButton(details, w, "查看展品", "goods");
                var available = S.ExpoAvailableKols(e.BrandId, e.Day);
                var people = BrandCard(body, GameText.Format("站台 KOL · 已安排 {0} 人，至少需 {1} 人", e.KolIds.Length, GameSession.ExpoMinKols(e.Booth)));
                var row = Ui.Row(people, 64, 8);
                foreach (string person in e.KolIds.Take(3))
                {
                    var content = Ui.Row(row, 64, 5);
                    Ui.Size(content, -1, 64, 1);
                    KolAvatar(content, person, 48, 64);
                    var info = Ui.Rect(content, "ExpoPersonText"); Ui.Size(info, -1, 64, 1); Ui.VList(info, 3, 0);
                    Line(info, GameText.Translate(S.CityPerson(person).Name), 16, Ui.Accent);
                    Line(info, GameText.Translate(available.Contains(person) ? "合约有效" : "需替换"), 14, available.Contains(person) ? Ui.Good : Ui.Warn);
                }
                int endorserCount = S.ExpoEndorsers(e).Length;
                if (endorserCount > 0) Line(people, GameText.Translate("以上受邀代言人参加本届展会，不另加人。"), 16, Ui.Dim);
                ExpoDetailButton(people, w, "查看人员安排", "people");
                var poster = BrandCard(body, GameText.Translate("海报") + " · " + GameText.Translate(e.Booth == 0 ? "小型摊位无需海报" : e.DesignerId == null
                    ? "尚未委托" : e.PosterReadyAt <= S.Clock.Now.TotalMinutes ? "已完成" : "制作中"));
                if (e.DesignerId != null)
                {
                    var person = Ui.Row(poster, 64, 8); KolAvatar(person, e.DesignerId, 48, 64);
                    Line(person, GameText.Translate(S.CityPerson(e.DesignerId).Name) + " · " + (e.PosterReadyAt > S.Clock.Now.TotalMinutes
                        ? GameText.Format("还需 {0} 分钟", e.PosterReadyAt - S.Clock.Now.TotalMinutes) : GameText.Translate("制作完成")), 17);
                }
                else if (e.Booth > 0)
                {
                    Line(poster, GameText.Format("制作需 24 小时 · {0}", Money.FromYuan(GameSession.ExpoPosterFee(e.Booth))), 16, Ui.Dim);
                    ExpoDetailButton(poster, w, "选择制作人", "poster");
                }
                Line(body, ExpoBoothPaymentText(e) + " · " + GameText.Format("4 天站台费约 {0}", Money.FromYuan(e.KolDayQuotes.Sum() * 4)), 16, Ui.Dim);
                if (e.Attending)
                    Ui.Size(Ui.Button(body, GameText.Translate("继续展会现场"), () => { CloseAllWindows(); OpenQuarterlyExpo(e.Id); }, 18, Ui.ButtonBg), -1, 42);
                else
                {
                    string blocker = S.ExpoStartBlocker(e.Id, GameText.Render);
                    Line(body, GameText.Translate(e.Booth > 0 && e.DesignerId == null ? "下一步：选择制作人，委托海报。" : blocker ?? "准备齐全，可以报到参展。"), 17, blocker == null ? Ui.Good : Ui.Warn);
                    var actions = Ui.Row(body, 40, 8);
                    ExpoTravelButton(actions);
                    if (S.CurrentPlace?.Id == "life_expo" && S.CityExpoOpen(false))
                        Ui.Size(Ui.Button(actions, "进入展厅报到", () => { CloseAllWindows(); OpenQuarterlyExpo(e.Id); },
                            18, Ui.ButtonHot), -1, 40, 1).name = "ExpoStart_" + e.Id;
                }
            }
            if (state.Exhibits.Any(e => e.BrandId == brand.Id && (e.Finished || e.Missed)))
                ExpoDetailButton(body, w, "历届参展记录", "history");
        }

        private void ExpoDetailButton(Transform parent, Window w, string label, string page)
        {
            Ui.Size(Ui.Button(parent, GameText.Translate(label), () => { _expoPage = page; w.Rebuild(); }, 17), -1, 34, 1).name = "ExpoDetails_" + page;
        }

        private void ExpoTravelButton(Transform parent)
        {
            var place = S.City.GetPlace("life_expo");
            string why = S.DistrictAccessBlocker(place);
            Ui.Size(Ui.Button(parent, GameText.Translate("前往会展中心"), () => { CloseAllWindows(); S.BeginCityTravel(place.Id); }, 17, Ui.ButtonHot, why == null), -1, 40, 1);
        }

        private void BuildExpoResult(Transform body, BrandExhibit e)
        {
            var card = BrandCard(body, LocalizedDate(new GameDate(e.Day)) + " · " + GameText.Translate(e.Finished ? "已闭展" : "未完成参展"));
            Line(card, GameText.Format("现场营收 {0} · 售出 {1} 件 · 得分 {2}", Money.FromCents(e.RevenueCents), e.Products.Sum(p => p.Sold), e.Score), 18);
            Line(card, GameText.Translate(e.StockReturned ? "未售库存已退回原门店" : "未售库存尚未退回"), 16, Ui.Dim);
            foreach (string entry in e.Journal.TakeLast(3)) Para(card, LocalizedExpoJournalEntry(entry), 15, Ui.Dim);
            if (e.Format == 2) Ui.Size(Ui.Button(card, GameText.Translate("查看本届结算"), () => OpenExpoSettlement(e.Id), 17), -1, 36);
        }

        private void BuildExpoPreparationDetail(Transform body, Window w, BrandExhibit e)
        {
            if (_expoPage == "goods")
            {
                Line(body, GameText.Format("展品 · 来自 {0}", LocalizedPlaceTitle(e.ShopId)), 20, Ui.Accent);
                foreach (var product in e.Products)
                    Line(body, GameText.Format("{0} · 移交 {1} 件 · 已售 {2} 件", GameText.Translate(S.BrandProductName(product.ProductId)), product.Reserved, product.Sold), 18);
                Para(body, GameText.Translate("展品已由展务保管，闭展后剩余库存退回原门店。"), 16, Ui.Dim);
            }
            else if (_expoPage == "fees")
            {
                Line(body, GameText.Translate(GameSession.ExpoBoothName(e.Booth)) + " · " + ExpoBoothPaymentText(e), 20, Ui.Accent);
                Line(body, GameText.Format("海报 {0}", Money.FromYuan(GameSession.ExpoPosterFee(e.Booth))) + " · " + GameText.Translate(e.Booth == 0 ? "无需制作" : e.DesignerId == null ? "尚未支付" : "已支付"), 18);
                Line(body, GameText.Format("站台费每天 {0} · 4 天约 {1}", Money.FromYuan(e.KolDayQuotes.Sum()), Money.FromYuan(e.KolDayQuotes.Sum() * 4)), 18);
                Para(body, GameText.Format("参展期间按报价每日结算站台费。已支付 {0}。", Money.FromCents(e.ExpoWagesCents)), 17);
            }
            else if (_expoPage == "poster")
            {
                Line(body, GameText.Format("委托海报 · 24 小时 · {0}", Money.FromYuan(GameSession.ExpoPosterFee(e.Booth))), 20, Ui.Accent);
                foreach (string person in new[] { "life_designer", "resident_dengyue", "life_creator" })
                {
                    string id = person;
                    var row = Ui.Row(body, 90, 10); KolAvatar(row, id, 60, 80);
                    var info = Ui.Rect(row, "PosterPerson"); Ui.Size(info, -1, 90, 1); Ui.VList(info, 3, 0);
                    Line(info, GameText.Translate(S.CityPerson(id).Name), 19, Ui.Accent);
                    string why = S.ExpoPosterBlocker(e.Id, id);
                    if (why != null) Line(info, GameText.Translate(why), 15, Ui.Dim);
                    Ui.Size(Ui.Button(info, GameText.Translate("委托制作…"), () => ConfirmBusiness("委托海报",
                        GameText.Format("委托{0}制作，耗时 24 小时，费用 {1}。", GameText.Translate(S.CityPerson(id).Name), Money.FromYuan(GameSession.ExpoPosterFee(e.Booth))), () =>
                        { if (S.CommissionExpoPoster(e.Id, id)) _expoPage = "overview"; w.Rebuild(); }), 17, Ui.ButtonBg, why == null), -1, 34);
                }
            }
            else if (_expoPage == "people")
            {
                BuildExpoEndorsers(body, e, false);
                Line(body, GameText.Translate("站台 KOL · 4 天"), 20, Ui.Accent);
                var available = S.ExpoAvailableKols(e.BrandId, e.Day);
                for (int index = 0; index < e.KolIds.Length; index++)
                {
                    string person = e.KolIds[index];
                    var row = Ui.Row(body, 90, 10); KolAvatar(row, person, 60, 80);
                    var info = Ui.Rect(row, "ExpoKolDetails"); Ui.Size(info, -1, 90, 1); Ui.VList(info, 3, 0);
                    Line(info, GameText.Format("{0} · 日酬 {1}", GameText.Translate(S.CityPerson(person).Name), Money.FromYuan(e.KolDayQuotes[index])), 18, Ui.Accent);
                    Line(info, GameText.Translate(available.Contains(person) ? "合约覆盖展期" : "合约失效，请替换"), 16);
                    if (available.Contains(person) || e.Attending) continue;
                    foreach (string candidate in available.Except(e.KolIds))
                    {
                        string replacement = candidate;
                        var choice = Ui.Row(body, 65, 8); KolAvatar(choice, replacement, 45, 60);
                        Ui.Size(Ui.Button(choice, GameText.Format("替换为{0}", GameText.Translate(S.CityPerson(replacement).Name)), () =>
                        { S.ReplaceExpoKol(e.Id, person, replacement); w.Rebuild(); }, 17), -1, 36, 1);
                    }
                }
            }
        }

        private string ExpoBoothPaymentText(BrandExhibit exhibit)
        {
            var finance = S.GetExpoFinance(exhibit.Id);
            return finance != null && finance.BoothPaid.IsPositive
                ? GameText.Format("摊位已付 {0}", finance.BoothPaid)
                : GameText.Translate("摊位实付记录缺失");
        }

        private void BuildExpoEndorsers(Transform body, BrandExhibit exhibit, bool onsite)
        {
            var people = S.ExpoEndorsers(exhibit);
            if (people.Length == 0 || onsite && S.Clock.Today.TotalDays != exhibit.Day) return;
            var card = BrandCard(body, GameText.Translate("开幕日 · 品牌代言人"));
            foreach (string person in people)
            {
                var row = Ui.Row(card, 62, 8);
                bool focus = onsite && S.ExpoPersonArrived(person);
                KolAvatar(row, person, 44, 58, onsite && !focus, focus ? (Action)(() => _ctrl.FocusExpoPerson(person)) : null);
                var details = Ui.Rect(row, "ExpoEndorserDetails"); Ui.Size(details, -1, 62, 1); Ui.VList(details, 3, 0);
                Line(details, GameText.Translate(S.CityPerson(person).Name) + (exhibit.KolIds.Contains(person) ? " · " + GameText.Translate("兼任站台KOL") : ""), 17, Ui.Accent);
                Line(details, GameText.Translate(S.ExpoEndorserStatus(exhibit, person)), 15, focus ? Ui.Good : Ui.Dim);
            }
            Line(card, GameText.Translate(onsite ? "点击已到场的代言人头像可切换镜头。" : "本届站台费按报名报价每日结算。"), 15, Ui.Dim);
        }
    }
}
