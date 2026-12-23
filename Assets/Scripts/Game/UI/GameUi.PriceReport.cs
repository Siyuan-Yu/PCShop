using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void CheckEconomicReport()
        {
            if (S.IsGameOver || S.IsWorking || S.Racing || S.CityActivityExclusive || AnyModalOpen || PopupOpen
                || S.OpeningAgencyGuidePending || OpeningMealRestricted || _ctrl.Placing || _ctrl.PetFocusActive
                || S.Trip != null || S.PendingEvent != null || S.Ledger.Balance.Cents < 0
                || S.CityIntent is { Cancelled: false } trip && trip.TargetPlaceId == GameSession.BankPlaceId)
                return;
            S.FilterPendingMarketPriceAlerts();
            if (S.MarketPriceAlerts.Count > 0) OpenMarketPriceAlert();
            else if (S.EconomicReportPending && S.EconomicReportAutomatic) OpenEconomicReport();
        }

        private void OpenMarketPriceSubscriptions()
        {
            OpenWindow("订阅物价信息", 1060, 540, w =>
            {
                string threshold = GameSession.MarketPriceAlertThreshold.ToString("P0");
                Line(w.Content, $"勾选品类后，单日涨跌超过 {threshold} 时弹出提醒。", 17, Ui.Dim);
                int partsEnd = PartCatalog.Categories.Length;
                int propertyStart = GameSession.PropertyPriceGroupStart;
                int modelStart = GameSession.PriceGroups.Length;
                var upper = Ui.Row(w.Content, 210, 10);
                var lower = Ui.Row(w.Content, 134, 10);
                BuildGroup(upper, "电脑配件", 210, 0, partsEnd);
                BuildGroup(upper, "商品与生活", 210, partsEnd, propertyStart);
                BuildGroup(lower, "房产与租金", 134, propertyStart, modelStart);
                BuildGroup(lower, "模型系列", 134, modelStart, GameSession.MarketPriceCategories.Count);
                if (!S.ModelPriceAlertsAvailable)
                    Line(w.Content, "模型系列的订阅将在模型店完成装修后生效。", 16, Ui.Dim);

                void BuildGroup(Transform parent, string title, float height, int start, int end)
                {
                    var group = ReportPanel(parent, "PriceSubscriptionGroup", height);
                    Line(group, title, 18, Ui.Accent);
                    for (int i = start; i < end; i += 2)
                    {
                        var row = Ui.Row(group, 34, 6);
                        for (int j = i; j < Math.Min(i + 2, end); j++)
                        {
                            var category = GameSession.MarketPriceCategories[j];
                            string name = j >= modelStart ? ModelProducts.SeriesName(category.Id) : category.Name;
                            bool selected = S.IsMarketPriceSubscribed(category.Id);
                            Ui.Size(Ui.Button(row, (selected ? "✓  " : "□  ") + name, () =>
                            {
                                S.SetMarketPriceSubscription(category.Id, !selected);
                                w.Rebuild();
                            }, 16, Ui.SelectedButton(selected)), 0, 34, 1).name = "MarketSubscribe_" + category.Id;
                        }
                        if (i + 1 == end) Ui.Size(Ui.Rect(row, "PriceSubscriptionSpacer"), 0, 34, 1);
                    }
                }
            }, scrollContent: false);
        }

        private void OpenMarketPriceAlert()
        {
            var moves = S.MarketPriceAlerts;
            var day = new GameDate(S.MarketPriceAlertDay);
            var news = IndustryCycles.CommodityEventOn(day.TotalDays, S.Market.CommoditySeed);
            bool showNews = news.IsVolatile(day.TotalDays) && moves.Any(move => move.CategoryId == news.Key);
            S.DismissMarketPriceAlert();
            OpenWindow("物价异动", 640, Mathf.Min(680, 228 + moves.Count * 34 + (showNews ? 52 : 0)), w =>
            {
                Line(w.Content, $"{day} · 较前一日", 18, Ui.Dim);
                if (showNews) Para(w.Content, $"{news.Name} · {news.Headline}。", 18, Ui.Accent);
                foreach (var move in moves)
                {
                    var row = Ui.Row(w.Content, 34, 10);
                    int seriesIndex = Array.IndexOf(ModelProducts.SeriesIds, move.CategoryId);
                    if (seriesIndex >= 0)
                        Ui.Size(Ui.Button(row, move.Name + "  ›", () =>
                        {
                            w.Close();
                            OpenMarketView(0, ModelPriceGroupStart + seriesIndex, day.TotalDays);
                        }, 16), 0, 34, 1);
                    else Ui.Size(Ui.Label(row, move.Name, 18), -1, -1, 1);
                    var label = Ui.Label(row, PriceMovement(move.Change * 100),
                        19, TextAnchor.MiddleRight, Ui.ChangeColor(move.Change));
                    label.fontStyle = FontStyle.Bold;
                    Ui.Size(label, 154, -1);
                }
                var actions = Ui.Row(w.Content, 42, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate("知道了"), w.Close, 17, Ui.ButtonSecondary), -1, 42, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("订阅物价信息"), () => { w.Close(); OpenMarketPriceSubscriptions(); }, 16), -1, 42, 1);
                Ui.Size(Ui.Button(actions, "查看物价", () => { w.Close(); OpenMarketPanel(); }, 17, Ui.ButtonHot), -1, 42, 1);
            });
        }

        private (int Start, int End, bool Ongoing) BuildEconomicPeriodNavigation(Window window, RectTransform nav, int period, Action<int> select)
        {
            int today = S.Clock.Today.TotalDays;
            int span = S.EconomicReportPeriodDays;
            int anchor = S.EconomicReportAnchorDay;
            int first = S.PriceDays.FirstOrDefault()?.Day ?? today;
            int earliest = (first - anchor) / span;
            int current = (today - anchor) / span;
            if (period < 0) period = current - 1;
            period = Math.Max(earliest, Math.Min(current, period));
            int start = anchor + period * span;
            int end = Math.Min(today, start + span - 1);
            bool ongoing = period == current;

            void ChangePeriod(int next)
            {
                select(next);
                window.Rebuild();
            }
            Ui.Size(Ui.Button(nav, GameText.Translate("上一期"), () => ChangePeriod(period - 1), 16, Ui.ButtonBg, period > earliest), 96).name = "EconomicPrevPeriod";
            bool includeYear = new GameDate(start).Year != new GameDate(end).Year;
            string DateText(int day)
            {
                var date = new GameDate(day);
                return includeYear ? GameText.Render(null, $"{date}") : GameText.Format("{0}月{1}日", date.Month, date.Day);
            }
            string range = DateText(start) + " — " + DateText(end) + (ongoing ? " · " + GameText.Translate("进行中") : "");
            Ui.Size(WeeklyText(nav, range, 17, align: TextAnchor.MiddleCenter), 0, 39, 1).name = "EconomicPeriodRange";
            Ui.Size(Ui.Button(nav, GameText.Translate("下一期"), () => ChangePeriod(period + 1), 16, Ui.ButtonBg, period < current), 96).name = "EconomicNextPeriod";
            return (start, end, ongoing);
        }

        private static string SignedReportCash(Money amount) => (amount.IsPositive ? "+" : "") + amount;

    }
}
