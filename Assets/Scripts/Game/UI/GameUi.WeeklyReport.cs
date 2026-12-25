using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum WeeklyTab { Overview, Stores, Cash, Prices }
        private enum WeeklyShopFilter { All, Issues, Normal }

        private sealed class WeeklyView
        {
            public WeeklyTab Tab;
            public WeeklyShopFilter Filter;
            public string ShopId, Search = "";
            public int Period = -1, Day = -1, First = -1;
            public bool Narrow, StoresExpanded, TasksExpanded, CashReviewed;
            public WeeklyIssue FocusedIssue;
            public readonly ReportPriceViewState Prices = new ReportPriceViewState();

            public void SelectShop(string id, WeeklyShopFilter filter = WeeklyShopFilter.All, WeeklyIssue focus = null)
            {
                Tab = WeeklyTab.Stores;
                Filter = filter;
                ShopId = id;
                Search = "";
                Day = -1;
                FocusedIssue = focus;
            }
        }

        private sealed class WeeklyStore
        {
            public OwnedShop Shop;
            public CityFinanceSummary Finance;
            public WeeklyShopPeriod Period;
            public string Id => Shop.Place.Id;
            public string Name;
            public int Unhandled => Period.Issues.Count(issue => Action(issue) == null);
            public int Priority => Period.Issues.Where(issue => Action(issue) == null)
                .Select(issue => WeeklyIssuePriority(issue.Kind)).DefaultIfEmpty(int.MaxValue).Min();
            public WeeklyShopAction Action(WeeklyIssue issue) =>
                issue.Kind == WeeklyIssueKind.Procurement && !(Shop.Sim.WeeklySetting(issue.ProductId)?.fridayTarget > 0)
                    ? null : Shop.Sim.WeeklyAction(Period.Days[0].Day, (int)issue.Kind, issue.ProductId);
        }

        private static int WeeklyIssuePriority(WeeklyIssueKind kind) => kind switch
        {
            WeeklyIssueKind.Procurement or WeeklyIssueKind.StockAlert => 0,
            WeeklyIssueKind.Expensive or WeeklyIssueKind.Queue => 1,
            _ => 2
        };

        private static readonly Color WeeklyAmber = new Color32(151, 96, 31, 255);
        private static readonly Color WeeklyAmberPaper = new Color32(252, 237, 218, 255);
        private static readonly Color WeeklyGreenPaper = new Color32(232, 239, 226, 255);
        private static readonly Color WeeklyBlue = new Color32(83, 107, 128, 255);
        private static readonly Color WeeklyBluePaper = new Color32(231, 237, 240, 255);
        private static readonly Color WeeklyPaper = new Color32(245, 239, 229, 255);
        private static readonly Color WeeklyRedPaper = new Color32(245, 226, 220, 255);

        private static string Wt(string source) => GameText.Translate(source);
        private static string Wt(string source, params object[] args) => GameText.Format(source, args);
        private static string WeeklyMoney(Money value) => GameText.CompactAmount(value);
        private static string WeeklyDelta(Money value) => (value.IsPositive ? "+" : "") + WeeklyMoney(value);
        private static Color WeeklySign(Money value) => value.IsNegative ? Ui.Warn : value.IsPositive ? Ui.Good : Ui.Dim;
        private static string WeeklyDate(int day)
        {
            var date = new GameDate(day);
            return Wt("{0}/{1} {2}", date.Month, date.Day, Wt(Ui.WeekdayName(date.Weekday)));
        }
        private string WeeklyTaskTitle => S.ReportCadence == EconomicReportCadence.Weekly ? Wt("下周要做") : Wt("下期要做");
        private string WeeklyCashReviewFlag(int first) => "weekly-report:cash-reviewed:" + S.EconomicReportPeriodDays + ":" + first;
        private string WeeklyChangeTitle => S.ReportCadence == EconomicReportCadence.Weekly ? Wt("本周现金变化") : Wt("本期现金变化");

        private void OpenEconomicReport() => OpenWeeklyReport(null);

        private static float WeeklyCanvasScale() => Mathf.Max(.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
        private static float WeeklyPixelWidth() =>
            Mathf.Clamp(Screen.width * (1360f / 1920), Mathf.Min(1180 * WeeklyCanvasScale(), 1180), 1480);

        private static Vector2 WeeklyWindowSize()
        {
            float scale = WeeklyCanvasScale();
            float logicalHeight = Mathf.Clamp(Screen.height * (840f / 1080) / scale, 720, 840);
            return new Vector2(Mathf.Max(1180, WeeklyPixelWidth() / scale), logicalHeight);
        }

        private static float WeeklyWindowScale() => WeeklyPixelWidth() / (WeeklyWindowSize().x * WeeklyCanvasScale());
        // Report layout uses scaled canvas units. A 1366 × 768 display still fits both panes.
        private static bool WeeklyNarrow() => WeeklyWindowSize().x < 1280;

        private void OpenWeeklyReport(string shopId)
        {
            S.DismissEconomicReport();
            var view = new WeeklyView { Tab = shopId == null ? WeeklyTab.Overview : WeeklyTab.Stores, ShopId = shopId };
            var size = WeeklyWindowSize();
            view.Narrow = WeeklyNarrow();
            Window window = OpenWindow("经营周报", size.x, size.y, w =>
            {
                var toolbar = Ui.Row(w.Content, 39, 12);
                var tabs = Ui.Size(Ui.Row(toolbar, 39, 6), 0, 39, 1);
                var navigation = Ui.Size(Ui.Row(toolbar, 39), 485, 39);
                var (first, last, _) = BuildEconomicPeriodNavigation(w, navigation, view.Period, next => view.Period = next);
                if (view.First != first)
                {
                    view.First = first;
                    view.Day = -1;
                    view.FocusedIssue = null;
                    view.CashReviewed = S.Flags.Contains(WeeklyCashReviewFlag(first));
                    view.StoresExpanded = view.TasksExpanded = false;
                }

                Tab("总览", WeeklyTab.Overview);
                Tab("门店", WeeklyTab.Stores);
                Tab(view.Narrow ? "收支" : "收支明细", WeeklyTab.Cash);
                Tab(view.Narrow ? "物价" : "物价变化", WeeklyTab.Prices);
                void Tab(string label, WeeklyTab tab)
                {
                    var item = Ui.Tab(tabs, Wt(label), () =>
                    {
                        view.Tab = tab;
                        view.FocusedIssue = null;
                        w.Rebuild();
                        WeeklyScrollTo(w, false);
                    }, view.Tab == tab);
                    item.name = "WeeklyReportTab_" + tab;
                    if (!view.Narrow)
                        WithArt(item, tab switch { WeeklyTab.Overview => UiIcon.Report, WeeklyTab.Stores => UiIcon.Shop,
                            WeeklyTab.Cash => UiIcon.Ledger, _ => UiIcon.Pricing },26);
                }

                if (view.Tab == WeeklyTab.Prices)
                {
                    BuildPriceDashboard(w.Content, first, last, view.Prices, w.Rebuild, false);
                    return;
                }

                var stores = WeeklyStores(first, last);
                if (view.Tab == WeeklyTab.Stores)
                {
                    BuildWeeklyStores(w, view, stores);
                    return;
                }

                var cash = FinanceReport.WeeklyCash(S.Ledger, new GameDate(first), new GameDate(last), S.PriceDays.FirstOrDefault()?.Day ?? first);
                if (view.Tab == WeeklyTab.Overview) BuildWeeklyOverview(w, view, stores, cash);
                else
                {
                    if (cash.CashDays < 10)
                    {
                        view.CashReviewed = true;
                        S.Flags.Add(WeeklyCashReviewFlag(first));
                    }
                    BuildWeeklyCashDetails(w, view, stores, cash);
                }
            });
            if (window.Closed || window.DefaultTitleSource != "经营周报") return;

            var frame = (RectTransform)window.Content.parent.parent;
            ((RectTransform)frame.parent).anchoredPosition = Vector2.zero;
            frame.Anchor(0, 0, 1, 1, 0, 45, 0, 56);
            var footer = Ui.Row(frame.parent, 34);
            footer.Anchor(0, 0, 1, 0, 16, 8, 16, -42);
            var cadenceLabel = Ui.Label(footer, Wt("自动弹出"), 15, color: Ui.Dim);
            Ui.Size(cadenceLabel, cadenceLabel.preferredWidth + 8);
            var options = new (string text, EconomicReportCadence? cadence)[]
            {
                ("每周", EconomicReportCadence.Weekly), ("每两周", EconomicReportCadence.Biweekly),
                ("每月", EconomicReportCadence.Monthly), ("关闭", null)
            };
            var cadence = S.EconomicReportAutomatic ? S.ReportCadence : (EconomicReportCadence?)null;
            Ui.Size(Ui.Choice(footer, options.Select(option => Wt(option.text)), Array.FindIndex(options, option => option.cadence == cadence),
                index =>
                {
                    var chosen = options[index].cadence;
                    if (chosen.HasValue && S.ReportCadence != chosen.Value)
                    {
                        view.Period = -1;
                        view.First = -1;
                    }
                    S.SetEconomicReportCadence(chosen);
                    window.Rebuild();
                }, opensUp: true), 155, 34);
            window.Fitter.Responsive(WeeklyWindowSize, WeeklyWindowScale, _ =>
            {
                bool narrow = WeeklyNarrow();
                if (view.Narrow == narrow) return;
                view.Narrow = narrow;
                window.Rebuild();
            });
        }

        private WeeklyStore[] WeeklyStores(int first, int last)
        {
            var from = new GameDate(first);
            var to = new GameDate(last);
            int priorFirst = Math.Max(0, first - S.EconomicReportPeriodDays);
            var operatingEntries = S.Ledger.Entries.Where(entry => entry.Date.TotalDays >= priorFirst && entry.Date <= to
                && entry.BusinessKind == LedgerBusinessKind.Operating).ToArray();
            return S.MyShops.Select(shop =>
            {
                var finance = new Dictionary<int, (Money sales, Money expenses)>();
                foreach (var entry in operatingEntries)
                {
                    int day = entry.Date.TotalDays;
                    if (!FinanceReport.MatchesShopScope(entry, shop.Place.Id, shop.SalesAccountId)) continue;
                    finance.TryGetValue(day, out var dayCash);
                    if (entry.Amount.IsNegative) dayCash.expenses -= entry.Amount;
                    else if (FinanceReport.IsShopSale(entry, shop.Place.Id, shop.SalesAccountId)) dayCash.sales += entry.Amount;
                    finance[day] = dayCash;
                }
                int Alert(string id) => shop.Sim.WeeklyAction(first, (int)WeeklyIssueKind.StockAlert, id) != null
                    ? 0 : shop.Sim.WeeklySetting(id)?.alert ?? 0;
                return new WeeklyStore
                {
                    Shop = shop, Name = S.ShopTitle(shop, GameText.Render),
                    Finance = FinanceReport.CitySummary(S.Ledger, from, to, shop.Place.Id, shop.SalesAccountId, playerCashOnly: true),
                    Period = WeeklyShopReport.Aggregate(shop.Sim.WeeklyDays, first, last, priorFirst, finance, Alert)
                };
            }).OrderBy(shop => shop.Priority).ThenByDescending(shop => shop.Period.Sales.Cents)
                .ThenBy(shop => shop.Name, StringComparer.CurrentCulture).ToArray();
        }

        private static Transform WeeklyColumns(Transform parent, bool narrow, string name)
        {
            if (narrow)
            {
                var stack = Ui.Rect(parent, name);
                Ui.VList(stack, 10, 0);
                return stack;
            }
            var row = Ui.Row(parent, -1, 12);
            row.name = name;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            return row;
        }

        private static RectTransform WeeklyStack(Transform parent, string name, float flex = 1, float width = 0)
        {
            var rect = Ui.Size(Ui.Rect(parent, name), width, -1, flex);
            Ui.VList(rect, 10, 0);
            return rect;
        }

        private static RectTransform WeeklyPanel(Transform parent, string name, Color? paper = null, Color? border = null)
        {
            var rect = Ui.FlatPanel(parent, name, paper ?? WeeklyPaper, border ?? Ui.FlatCardEdge).rectTransform;
            Ui.VList(rect, 5, 10);
            return rect;
        }

        private static Text WeeklyText(Transform parent, string text, int size, Color? color = null, int height = 25,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Ui.Size(Ui.Label(parent, text, size, align, color), 0, height);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = Mathf.Max(12, size - 4);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private static Button WeeklyButton(Transform parent, string text, Action onClick, float width = 0, Color? paper = null, bool enabled = true) =>
            Ui.Size(Ui.Button(parent, text, onClick, 15, paper ?? Ui.ButtonBg, enabled), width, 36, width == 0 ? 1 : 0);

        private static void WeeklyHeading(Transform parent, string title, string aside = null, Color? color = null)
        {
            var row = Ui.Row(parent, 31);
            Ui.Size(WeeklyText(row, title, 20, bold: true), 0, 31, 1);
            if (!string.IsNullOrEmpty(aside)) Ui.Size(WeeklyText(row, aside, 17, color, align: TextAnchor.MiddleRight, bold: true), 180);
        }

        private static void WeeklyConclusion(Transform parent, string headline, string caption, string aside, Color ink, Color paper)
        {
            var card = WeeklyPanel(parent, "WeeklyConclusion", paper, ink);
            var layout = card.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 2;
            layout.padding = new RectOffset(12, 12, 7, 7);
            var row = Ui.Row(card, 32, 10);
            Ui.Size(WeeklyText(row, headline, 24, ink, 34, bold: true), 0, 34, 3);
            if (!string.IsNullOrEmpty(aside))
                Ui.Size(WeeklyText(row, aside, 17, ink, 34, TextAnchor.MiddleRight, true), 0, 34, 1);
            if (!string.IsNullOrEmpty(caption)) WeeklyText(card, caption, 16, Ui.Dim, 22);
        }

        private static void WeeklyScrollTo(Window w, bool bottom)
        {
            Canvas.ForceUpdateCanvases();
            var scroll = w.Content.parent.parent.GetComponent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = bottom ? 0 : 1;
        }

        private static void EnterWeeklyStore(Window w, WeeklyView view, string shopId,
            WeeklyShopFilter filter = WeeklyShopFilter.All, WeeklyIssue focus = null)
        {
            view.SelectShop(shopId, filter, focus);
            w.Rebuild();
            WeeklyScrollTo(w, focus != null);
        }
    }
}
