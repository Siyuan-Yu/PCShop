using System;
using System.Linq;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static string WeeklyStoreState(WeeklyStore store) => store.Period.Insufficient ? Wt("积累中")
            : store.Unhandled > 0 ? Wt("有 {0} 个问题", store.Unhandled)
            : Wt(store.Period.Issues.Length > 0 ? "已安排" : "正常");
        private static Color WeeklyStoreInk(WeeklyStore store) => store.Period.Insufficient ? Ui.Dim
            : store.Unhandled == 0 ? Ui.Good : store.Priority == 0 ? Ui.Warn : WeeklyAmber;

        private static void WeeklyChip(Transform parent, string text, Color ink, float width)
        {
            Color paper = ink == Ui.Warn ? WeeklyRedPaper : ink == WeeklyAmber ? WeeklyAmberPaper
                : ink == Ui.Good ? WeeklyGreenPaper : Ui.PanelBg2;
            var chip = Ui.Size(Ui.FlatPanel(parent, "State", paper), width, 26).rectTransform;
            var horizontal = chip.parent.GetComponent<HorizontalLayoutGroup>();
            if (horizontal != null) horizontal.childForceExpandHeight = false;
            WeeklyText(chip, text, 14, ink, 26, TextAnchor.MiddleCenter, true).rectTransform.Fill(2);
        }

        private void BuildWeeklyStores(Window w, WeeklyView view, WeeklyStore[] stores)
        {
            if (stores.Length == 0)
            {
                WeeklyText(w.Content, Wt("还没有自营门店。"), 19, Ui.Dim);
                return;
            }

            if (stores.Length == 1) { view.Filter = WeeklyShopFilter.All; view.Search = ""; }
            bool MatchFilter(WeeklyStore store) => view.Filter == WeeklyShopFilter.All
                || view.Filter == WeeklyShopFilter.Issues && store.Unhandled > 0
                || view.Filter == WeeklyShopFilter.Normal && store.Unhandled == 0 && !store.Period.Insufficient;
            bool MatchSearch(WeeklyStore store) => string.IsNullOrWhiteSpace(view.Search)
                || store.Name.IndexOf(view.Search.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;

            var selected = stores.FirstOrDefault(store => store.Id == view.ShopId && MatchFilter(store))
                ?? stores.FirstOrDefault(store => MatchFilter(store) && MatchSearch(store));
            view.ShopId = selected?.Id;
            var columns = WeeklyColumns(w.Content, view.Narrow, "WeeklyShopColumns");
            var left = WeeklyStack(columns, "WeeklyShopChooser", view.Narrow ? 1 : 0, 310);
            var sidebar = WeeklyPanel(left, "WeeklyShopSidebar");
            WeeklyHeading(sidebar, Wt("我的门店 · {0} 家", stores.Length));
            var search = Ui.Size(Ui.TextInput(sidebar, view.Search, Wt("搜索门店"), null), -1, 35);
            int problems = stores.Count(store => store.Unhandled > 0);
            int normal = stores.Count(store => store.Unhandled == 0 && !store.Period.Insufficient);
            var filters = Ui.Row(sidebar, 36, 3);
            search.gameObject.SetActive(stores.Length > 1);
            filters.gameObject.SetActive(stores.Length > 1);
            Filter(WeeklyShopFilter.All, Wt("全部 {0}", stores.Length));
            Filter(WeeklyShopFilter.Issues, Wt("问题 {0}", problems));
            Filter(WeeklyShopFilter.Normal, Wt("正常 {0}", normal));
            void Filter(WeeklyShopFilter filter, string title)
            {
                var button = WeeklyButton(filters, title, () =>
                {
                    view.Filter = filter;
                    view.Day = -1;
                    view.FocusedIssue = null;
                    w.Rebuild();
                }, paper: Ui.SelectedButton(view.Filter == filter));
                FitText(button.GetComponentInChildren<Text>(),13,15);
            }

            var listHost = Ui.Rect(sidebar, "WeeklyStoreList");
            Ui.VList(listHost, 4, 0);
            DrawShopList();
            search.onValueChanged.AddListener(query => { view.Search = query; DrawShopList(); });
            void DrawShopList()
            {
                Ui.Clear(listHost);
                var shown = stores.Where(store => MatchFilter(store) && MatchSearch(store)).ToArray();
                if (shown.Length == 0)
                {
                    WeeklyText(listHost, Wt("找不到符合条件的门店。"), 16, Ui.Dim, 35);
                    return;
                }
                Transform list = shown.Length > 8 ? Ui.Scroll(listHost, view.Narrow ? 210 : 400) : listHost;
                var groups = new[]
                {
                    (Wt("需要处理"), shown.Where(store => store.Unhandled > 0)),
                    (Wt("正常"), shown.Where(store => store.Unhandled == 0 && !store.Period.Insufficient)),
                    (Wt("积累中"), shown.Where(store => store.Period.Insufficient))
                };
                foreach (var (title, group) in groups)
                {
                    var entries = group.ToArray();
                    if (entries.Length == 0) continue;
                    WeeklyText(list, title, 15, Ui.Dim, 22, bold: true);
                    foreach (var store in entries)
                    {
                        var button = WeeklyButton(list, "", () =>
                        {
                            view.ShopId = store.Id;
                            view.Day = -1;
                            view.FocusedIssue = null;
                            w.Rebuild();
                        }, paper: Ui.SelectedButton(store.Id == view.ShopId));
                        var row = Ui.Row(button.transform, 36, 4);
                        row.Anchor(0, 0, 1, 1, 6, 0, 6, 0);
                        if (store.Shop != null && PCShopSell.Core.Home.RetailShopTypes.All.Contains(store.Shop.RetailKind))
                            ItemPortrait(row,OpeningKindPortrait(store.Shop.RetailKind),31);
                        Ui.Size(WeeklyText(row, store.Name, 16, height: 36), 0, 36, 1);
                        WeeklyChip(row, WeeklyStoreState(store), WeeklyStoreInk(store), 94);
                    }
                }
            }

            var right = WeeklyStack(columns, "WeeklyShopReportBody");
            if (selected == null)
            {
                WeeklyText(right, Wt("找不到符合条件的门店。"), 17, Ui.Dim, 35);
                return;
            }
            BuildWeeklyShopBody(right, w, view, selected);
        }

        private void BuildWeeklyShopBody(Transform parent, Window w, WeeklyView view, WeeklyStore store)
        {
            var period = store.Period;
            var firstIssue = period.Issues.FirstOrDefault(issue => store.Action(issue) == null);
            int full = period.Days.Sum(day => day.Activity?.noTable ?? 0);
            bool fullTables = !period.Insufficient && period.Days.Any(day => day.Status == WeeklyDayStatus.FullTables);
            string headline = period.Insufficient ? Wt("先看每天的收支") : fullTables
                ? Wt("满座流失 {0} 人，看看餐桌和出餐速度", full) : firstIssue != null ? WeeklyIssueTitle(firstIssue)
                : Wt(period.Issues.Length > 0 ? "本店事项已安排" : period.Days.Any(day => day.DisplayMisses > 0) ? "有顾客没在货架上找到商品" : period.Days.Any(day => day.Activity?.stockouts >= 3) ? "有顾客没买到合适的现货" : "本店经营正常");
            string caption = fullTables ? Wt("{0} · 客人进店时没有空桌", store.Name)
                : firstIssue == null ? store.Name : Wt("{0} · {1}", store.Name, WeeklyIssueEvidence(firstIssue));
            var riskDay = period.Days.Where(day => day.Activity?.stockouts >= 3).OrderByDescending(day => day.Activity.stockouts).FirstOrDefault();
            string aside = riskDay != null && !period.Insufficient && !fullTables
                ? Wt("{0}成交 {1} 单", Wt(Ui.WeekdayName(new Core.Time.GameDate(riskDay.Day).Weekday)), riskDay.Activity.sales) : null;
            Color ink = WeeklyStoreInk(store);
            WeeklyConclusion(parent, headline, caption, aside, ink, ink == Ui.Warn ? WeeklyRedPaper
                : ink == WeeklyAmber ? WeeklyAmberPaper : ink == Ui.Good ? WeeklyGreenPaper : WeeklyPaper);

            int selected = view.Day < period.Days[0].Day || view.Day > period.Days.Last().Day ? period.DefaultDay : view.Day;
            view.Day = selected;
            var columns = WeeklyColumns(parent, false, "WeeklyChartAndDetail");
            var chart = WeeklyStack(columns, "WeeklyShopChartColumn", 3);
            var detail = WeeklyStack(columns, "WeeklyShopDayColumn", 0, view.Narrow ? 237 : 255);
            BuildWeeklyDayChart(chart, w, view, period, selected);
            BuildWeeklyDayDetail(detail, period.Days.First(day => day.Day == selected));
            BuildWeeklyShopTasks(parent, w, view, store);
        }

        private static string WeeklyStatus(WeeklyDayStatus status) => Wt(status switch
        {
            WeeklyDayStatus.Missing => "暂无分项",
            WeeklyDayStatus.Closed => "未营业",
            WeeklyDayStatus.TightStock => "库存紧",
            WeeklyDayStatus.Expensive => "价格高",
            WeeklyDayStatus.Queue => "排队长",
            WeeklyDayStatus.Stockout => "缺货",
            WeeklyDayStatus.FullTables => "满座",
            _ => "正常"
        });
        private static Color WeeklyStatusInk(WeeklyDayStatus status) => status switch
        {
            WeeklyDayStatus.Stockout or WeeklyDayStatus.Expensive or WeeklyDayStatus.Queue or WeeklyDayStatus.FullTables => Ui.Warn,
            WeeklyDayStatus.TightStock => WeeklyAmber,
            WeeklyDayStatus.Normal => Ui.Good,
            _ => Ui.Dim
        };
        private static string WeeklyDayAnnotation(WeeklyReportDay day)
        {
            if (day.Status == WeeklyDayStatus.FullTables)
                return Wt("{0} 人没等到空桌", day.Activity.noTable);
            if (day.Status == WeeklyDayStatus.Stockout)
                return day.DisplayMisses > 0 ? Wt("未买到 {0} 人 · 陈列问题 {1} 人", day.Activity.stockouts, day.DisplayMisses)
                    : Wt("缺货 · {0} 人走了", day.Activity.stockouts);
            if (day.LimitedStock != null)
                return Wt("剩 {0} 件 {1}", day.LimitedStock.remaining, Wt(GameSessionProductName(day.LimitedStock.productId)));
            if (day.Received > 0) return Wt("到货 {0} 件", day.Received);
            return day.Status switch
            {
                WeeklyDayStatus.TightStock => Wt("次日缺货"),
                WeeklyDayStatus.Expensive => Wt("价格偏高：{0} 人因价格离开", day.Activity.expensive),
                WeeklyDayStatus.Queue => Wt("等太久了，{0} 人离开", day.Activity.impatient),
                _ => null
            };
        }

        private static void BuildWeeklyDayChart(Transform parent, Window w, WeeklyView view, WeeklyShopPeriod period, int selected)
        {
            var body = WeeklyPanel(parent, "WeeklySevenDayChart");
            var header = Ui.Row(body, 36, 4);
            int start = (selected - period.Days[0].Day) / 7 * 7;
            var shown = period.Days.Skip(start).Take(7).ToArray();
            Ui.Size(WeeklyText(header,Wt("每日收支 · {0} 天",shown.Length),20,bold:true),0,30,1);
            void Select(int day)
            {
                view.Day = day;
                w.Rebuild();
            }
            if (period.Days.Length > 7)
            {
                WeeklyButton(header, "‹", () => Select(period.Days[start - 7].Day), 36, enabled: start > 0).Tip(Wt("前 7 天"));
                WeeklyButton(header, "›", () => Select(period.Days[start + 7].Day), 36, enabled: start + 7 < period.Days.Length).Tip(Wt("后 7 天"));
            }

            var legend = Ui.Row(body, 24, 5);
            WeeklyText(legend, Wt("■ 营业收款"), 14, Ui.Good).rectTransform.GetComponent<LayoutElement>().preferredWidth = 105;
            WeeklyText(legend, Wt("■ 经营支出"), 14, Ui.Warn).rectTransform.GetComponent<LayoutElement>().preferredWidth = 105;
            Ui.Size(WeeklyText(legend, Wt("点柱子看当天"), 14, Ui.Dim, align: TextAnchor.MiddleRight), 0, 24, 1);
            long max = Math.Max(1, shown.Max(day => Math.Max(day.Sales.Cents, day.Expenses.Cents)));
            var plot = Ui.Row(body, 297, 3);
            foreach (var day in shown)
            {
                bool issue = day.Status is WeeklyDayStatus.Stockout or WeeklyDayStatus.Expensive or WeeklyDayStatus.Queue or WeeklyDayStatus.FullTables;
                Color paper = issue ? WeeklyRedPaper : day.Status == WeeklyDayStatus.TightStock ? WeeklyAmberPaper : Ui.FlatWell;
                var col = Ui.Size(Ui.FlatPanel(plot, "WeeklyReportDay_" + day.Day, paper, day.Day == selected ? Ui.Accent : Ui.FlatCardEdge),
                    0, 297, 1).rectTransform;
                var layout = Ui.VList(col, 4, 3);
                layout.padding = new RectOffset(3, 3, 5, 5);
                var click = col.gameObject.AddComponent<Button>();
                var image = col.GetComponent<Image>();
                image.raycastTarget = true;
                click.targetGraphic = image;
                click.onClick.AddListener(() => Select(day.Day));
                var annotation = WeeklyDayAnnotation(day);
                Color note = day.Status == WeeklyDayStatus.Stockout ? Ui.Warn
                    : day.Status == WeeklyDayStatus.TightStock ? WeeklyAmberPaper : Ui.FlatWell;
                var noteBox = Ui.Size(Ui.FlatPanel(col, "WeeklyDayAnnotation", annotation == null ? Color.clear : note,
                    annotation == null ? Color.clear : Ui.FlatCardEdge), -1, 44).rectTransform;
                if (annotation != null)
                {
                    WeeklyText(noteBox, annotation, 14, day.Status == WeeklyDayStatus.Stockout ? Color.white : Ui.TextColor,
                        44, TextAnchor.MiddleCenter, true).rectTransform.Fill(2);
                    click.Tip(annotation);
                }

                var bars = Ui.Size(Ui.Rect(col, "WeeklyDayBars"), 0, 163);
                Ui.FlatPanel(bars, "Baseline", Ui.FlatCardEdge).rectTransform.Anchor(.08f, 0, .92f, 0, 0, 0, 0, -1);
                Bar("Receipts", .15f, .47f, day.Sales.Cents, Ui.Good);
                Bar("Expenses", .53f, .85f, day.Expenses.Cents, Ui.Warn);
                void Bar(string name, float left, float right, long value, Color color)
                {
                    if (value > 0)
                        Ui.FlatPanel(bars, name, color).rectTransform.Anchor(left, 0, right, Mathf.Max(.024f, value / (float)max));
                }

                WeeklyText(col, WeeklyDate(day.Day), 14, Ui.Dim, 23, TextAnchor.MiddleCenter);
                WeeklyText(col, WeeklyMoney(day.Sales), 15, Ui.Good, 22, TextAnchor.MiddleCenter, true);
                WeeklyChip(col, WeeklyStatus(day.Status), WeeklyStatusInk(day.Status), 0);
            }
        }

        private static void BuildWeeklyDayDetail(Transform parent, WeeklyReportDay day)
        {
            var card = WeeklyPanel(parent, "WeeklySelectedDay");
            var heading = Ui.Row(card, 34);
            Ui.Size(WeeklyText(heading, WeeklyDate(day.Day), 19, bold: true), 0, 34, 1);
            WeeklyChip(heading, WeeklyStatus(day.Status), WeeklyStatusInk(day.Status), 82);
            var activity = day.Activity;
            if (activity == null)
            {
                WeeklyText(card, Wt("已记录的现金收支"), 16, Ui.Dim, 36);
                SummaryAmount(card, Wt("营业额"), day.Sales);
                SummaryAmount(card, Wt("经营支出"), Money.Zero - day.Expenses);
                return;
            }
            if (activity.visits > 0)
            {
                var metrics = Ui.Row(card, 56, 4);
                Metric(Wt("进店"), Wt("{0} 人", activity.visits));
                Metric(Wt("成交"), Wt("{0} 单", activity.sales));
                Metric(Wt("营业额"), WeeklyMoney(day.Sales));
                void Metric(string label, string value)
                {
                    var tile = Ui.Size(Ui.FlatPanel(metrics, "WeeklyDayMetric", Ui.PanelBg2), 0, 56, 1).rectTransform;
                    Ui.VList(tile, 0, 3);
                    WeeklyText(tile, label, 14, Ui.Dim, 20);
                    WeeklyText(tile, value, 16, height: 24, bold: true);
                }
            }
            else Detail(Wt("经营支出"), WeeklyMoney(day.Expenses));
            if (activity.reservations > 0) Detail(Wt("其中预订"), Wt("{0} 单", activity.reservations));
            int lost = day.Lost;
            Detail(Wt("流失"), Wt("{0} 人 · {1:P0}", lost, lost / (double)Math.Max(1, Math.Max(activity.visits, lost))), lost > 0 ? Ui.Warn : Ui.Good);
            if (lost > 0)
            {
                var track = Ui.Size(Ui.FlatPanel(card, "WeeklyLostRatio", Ui.PanelBg2), -1, 7).rectTransform;
                Ui.FlatPanel(track, "Lost", Ui.Warn).rectTransform.Anchor(0, 0, lost / (float)Math.Max(activity.visits, lost), 1);
            }
            Reason("未陈列或货架不合适", day.DisplayMisses);
            Reason("没有合适的现货", activity.stockouts - day.DisplayMisses);
            Reason("超出顾客预算", activity.expensive);
            Reason("满座", activity.noTable);
            Reason("排队太久", activity.impatient);
            Reason("门店关门", activity.closed);
            Reason("没带现金", activity.noCash);
            Reason("其他原因", activity.other);
            WeeklyText(card, Wt("当天发生的事"), 16, Ui.Accent, 25, bold: true);
            WeeklyText(card, WeeklyDayAnnotation(day) ?? Wt(day.Status == WeeklyDayStatus.Closed ? "当天未营业" : "未记录异常"), 16, Ui.TextColor, 36);
            WeeklyText(card, Wt("来源：门店日结、库存和收支记录"), 13, Ui.Dim, 28);

            void Reason(string label, int amount)
            {
                if (amount > 0) Detail(Wt(label), Wt("{0} 人", amount), Ui.Dim);
            }
            void Detail(string label, string value, Color? ink = null)
            {
                var row = Ui.Row(card, 22);
                Ui.Size(WeeklyText(row, label, 15, height: 22), 0, 22, 1);
                Ui.Size(WeeklyText(row, value, 15, ink, 22, TextAnchor.MiddleRight, true), 94);
            }
        }

        private void BuildWeeklyShopTasks(Transform parent, Window w, WeeklyView view, WeeklyStore store)
        {
            if (store.Period.Issues.Length == 0) return;
            var panel = WeeklyPanel(parent, "WeeklyShopActions", WeeklyAmberPaper, WeeklyAmber);
            var issues = store.Period.Issues.OrderBy(issue => store.Action(issue) != null).ThenBy(issue => WeeklyIssuePriority(issue.Kind)).Take(3).ToArray();
            WeeklyHeading(panel, WeeklyTaskTitle, Wt("已处理 {0} / {1}",
                store.Period.Issues.Count(issue => store.Action(issue) != null), store.Period.Issues.Length));
            if (view.FocusedIssue != null && !issues.Any(issue => SameWeeklyIssue(issue, view.FocusedIssue)))
            {
                var focused = store.Period.Issues.FirstOrDefault(issue => SameWeeklyIssue(issue, view.FocusedIssue));
                if (focused != null && issues.Length > 0) issues[issues.Length - 1] = focused;
            }

            foreach (var issue in issues)
            {
                var done = store.Action(issue);
                DrawWeeklyTask(panel, WeeklyIssueTitle(issue), done == null ? WeeklyIssueEvidence(issue) : WeeklyActionDescription(done),
                    done == null ? WeeklyIssueButton(issue.Kind) : Wt("修改"), done != null,
                    () => OpenWeeklyIssue(w, store, issue, done), focused: SameWeeklyIssue(issue, view.FocusedIssue));
            }
        }

        private static bool SameWeeklyIssue(WeeklyIssue first, WeeklyIssue second) =>
            first != null && second != null && first.Kind == second.Kind && first.ProductId == second.ProductId;

        private static string GameSessionProductName(string id) => Core.Session.GameSession.WeeklyProductName(id);
        private static string WeeklyIssueTitle(WeeklyIssue issue) => issue.Kind switch
        {
            WeeklyIssueKind.Procurement => Wt("售罄后仍有顾客想买"),
            WeeklyIssueKind.StockAlert => Wt("{0} 卖光没提醒", Wt(GameSessionProductName(issue.ProductId))),
            WeeklyIssueKind.Expensive => Wt("价格偏高：{0} 人因价格离开", issue.Count),
            WeeklyIssueKind.Queue => Wt("等太久了，{0} 人离开", issue.Count),
            _ => Wt("营业时间内关门，{0} 人未进", issue.Count)
        };
        private static string WeeklyIssueEvidence(WeeklyIssue issue) => issue.Kind switch
        {
            WeeklyIssueKind.Procurement => Wt("{0}只剩 {1} 件{2} · {3} 人没买到", WeeklyDate(issue.Date), issue.Remaining,
                Wt(GameSessionProductName(issue.ProductId)), issue.Count),
            WeeklyIssueKind.StockAlert => issue.Count > 0 ? Wt("{0}库存归零 · {1} 人没买到", WeeklyDate(issue.Date), issue.Count)
                : Wt("{0}库存归零，未设提醒线。", WeeklyDate(issue.Date)),
            WeeklyIssueKind.Expensive => Wt("因价格流失的顾客至少占流失人数的 25%。"),
            WeeklyIssueKind.Queue => Wt("忙时多安排一名员工，缩短等候时间。"),
            _ => Wt("营业时间内有 {0} 人遇到关门。", issue.Count)
        };
        private static string WeeklyIssueButton(WeeklyIssueKind kind) => Wt(kind switch
        {
            WeeklyIssueKind.Procurement => "调整进货",
            WeeklyIssueKind.StockAlert => "设置提醒",
            WeeklyIssueKind.Expensive => "去调价",
            WeeklyIssueKind.Queue => "安排人手",
            _ => "调整营业时间"
        });

        private static void DrawWeeklyTask(Transform parent, string title, string evidence, string button, bool done, Action open,
            Color? attention = null, bool focused = false)
        {
            Color color = done ? Ui.Good : attention ?? WeeklyAmber;
            var card = WeeklyPanel(parent, "WeeklyTask", done ? WeeklyGreenPaper : Ui.FlatWell, focused ? Ui.Accent : color);
            card.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(7, 7, 4, 4);
            var row = Ui.Row(card, 44, 6);
            var copy = WeeklyStack(row, "TaskCopy");
            copy.GetComponent<VerticalLayoutGroup>().spacing = 0;
            WeeklyText(copy, done ? Wt("✓ {0} · 已安排", title) : title, 16, color, 22, bold: true);
            WeeklyText(copy, evidence, 14, Ui.Dim, 22);
            WeeklyButton(row, button, open, 128, done ? WeeklyGreenPaper : Ui.ButtonHot);
        }
    }
}
