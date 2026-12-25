using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _assetPage;
        private string _assetStreet, _assetKind, _assetStoreId, _assetPropertyId;
        private AgencyStreetMap.ViewState _assetMapView = new AgencyStreetMap.ViewState();
        private string _assetMapDistrict;
        private GameSession _assetSession;
        private bool _assetFocusProperty;
        private readonly HashSet<string> _assetCollapsedStreets = new HashSet<string>();
        private readonly HashSet<string> _assetCollapsedKinds = new HashSet<string>();

        private void OpenAssetWorkspace(int page = 0, string storeId = null, string propertyId = null)
        {
            EnsureAssetSession();
            if (storeId != null)
            {
                OpenAssetFinance(storeId);
                return;
            }
            _assetPage = page;
            if (propertyId != null) { _assetPropertyId = propertyId; _assetFocusProperty = true; }
            OpenMyPanel(MyPage.Assets);
        }

        private void EnsureAssetSession()
        {
            if (_assetSession != S)
            {
                _assetSession = S; _assetStreet = _assetKind = _assetStoreId = _assetPropertyId = null;
                _assetMapView = new AgencyStreetMap.ViewState();
                _assetMapDistrict = null;
                _assetCollapsedStreets.Clear(); _assetCollapsedKinds.Clear();
                _assetPropertyListTab = 0;
            }
        }

        private void BuildMyAssets(Window w)
        {
            EnsureAssetSession();
            var tabs = Ui.Row(w.Content, 42, 8);
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                Ui.Tab(tabs, GameText.Translate(new[]{"商铺","住宅","车产"}[i]), () => { _assetPage = choice; w.Rebuild(); },
                    _assetPage == i, 205).name = "AssetPage_" + i;
            }
            if (_assetPage < 2) BuildAssetProperties(w, _assetPage == 1);
            else BuildAssetVehicles(w);
        }

        private void OpenAssetFinance(string storeId = null)
        {
            EnsureAssetSession();
            _assetStoreId = storeId;
            var report = S.AssetStoreReports().FirstOrDefault(r => r.Id == storeId);
            _assetStreet = report?.StreetId;
            _assetKind = report?.Kind;
            OpenWindow("商铺经营收支", 1210, 770, BuildAssetStores, scrollContent: false);
        }

        private void BuildAssetStores(Window w)
        {
            w.TitleText.text = GameText.Translate("商铺经营收支");
            S.VisitQuestTarget(QuestTarget.Finance);
            var reports = S.AssetStoreReports();
            if (_assetStoreId != null && !reports.Any(r => r.Id == _assetStoreId)) _assetStoreId = null;
            if (!reports.Any(r => r.StreetId == _assetStreet)) _assetStreet = null;
            if (!reports.Any(r => r.Kind == _assetKind && (_assetStreet == null || r.StreetId == _assetStreet))) _assetKind = null;
            var visible = reports.Where(r => (_assetStreet == null || r.StreetId == _assetStreet) && (_assetKind == null || r.Kind == _assetKind)).ToArray();
            var scope = _assetStoreId == null ? visible : reports.Where(r => r.Id == _assetStoreId).ToArray();
            var layout = Ui.Rect(w.Content, "AssetStoreLayout"); Ui.Size(layout, -1, 682);
            var side = Ui.Rect(layout, "StreetTree"); side.Anchor(0, 0, 0, 1, 0, 0, -228, 0); Ui.VList(side, 3, 0);
            var tree = Ui.Scroll(side, 668);
            void Choice(string title, string street, string kind, string id, int indent, bool active, Action toggle = null, bool expanded = true)
            {
                Transform parent = tree;
                if (toggle != null)
                {
                    var row = Ui.Row(tree, 36, 3);
                    if (indent > 0) Ui.Size(Ui.Rect(row,"TreeIndent"),indent*9,32);
                    var arrow = Ui.Size(Ui.Button(row,expanded?"▾":"▸",toggle,16,Ui.PanelBg2),26,33);
                    arrow.name="AssetFold_"+(street??"all")+"_"+(kind??"street");
                    arrow.Tip(GameText.Translate(expanded ? "收起这一组" : "展开这一组"));
                    parent = row;
                }
                var button = Ui.Size(Ui.Button(parent, (toggle == null ? new string(' ', indent) : "") + title, () =>
                    { _assetStreet = street; _assetKind = kind; _assetStoreId = id; w.Rebuild(); }, 16, Ui.SelectedButton(active)), -1, id == null ? 35 : 43);
                if(toggle!=null)Ui.Size(button,-1,-1,1);
                var text = button.GetComponentInChildren<Text>();
                text.alignment = TextAnchor.MiddleLeft;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 15;
                text.resizeTextMaxSize = 17;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.rectTransform.Anchor(0, 0, 1, 1, 14, 6, 14, 6);
                button.Tip(title);
                button.name = "AssetFilter_" + (id ?? kind ?? street ?? "all");
            }
            Choice(GameText.Format("{0} · {1}家", GameText.Translate("全部门店"), reports.Length), null, null, null, 0, _assetStreet == null && _assetStoreId == null);
            foreach (var street in reports.GroupBy(r => r.StreetId))
            {
                bool streetExpanded=!_assetCollapsedStreets.Contains(street.Key);
                Choice(GameText.Translate(S.City.StreetName(street.Key)), street.Key, null, null, 0, _assetStreet == street.Key && _assetKind == null && _assetStoreId == null,
                    ()=>{if(!_assetCollapsedStreets.Add(street.Key))_assetCollapsedStreets.Remove(street.Key);w.Rebuild();},streetExpanded);
                if(!streetExpanded)continue;
                foreach (var kind in street.GroupBy(r => r.Kind))
                {
                    string kindKey=street.Key+"\u001f"+kind.Key;
                    bool kindExpanded=!_assetCollapsedKinds.Contains(kindKey);
                    Choice(GameText.Format("{0} · {1}家", GameText.Translate(kind.Key), kind.Count()), street.Key, kind.Key, null, 1, _assetStreet == street.Key && _assetKind == kind.Key && _assetStoreId == null,
                        ()=>{if(!_assetCollapsedKinds.Add(kindKey))_assetCollapsedKinds.Remove(kindKey);w.Rebuild();},kindExpanded);
                    if(!kindExpanded)continue;
                    foreach (var report in kind) Choice(AssetReportName(report), street.Key, kind.Key, report.Id, 2, _assetStoreId == report.Id);
                }
            }
            var main = Ui.Rect(layout, "StoreReport"); main.Anchor(0, 0, 1, 1, 244, 0, 0, 0); Ui.VList(main, 6, 0);
            var head = Ui.Row(main, 32);
            string title = _assetStoreId != null ? AssetReportName(scope.FirstOrDefault())
                : GameText.Format("{0} · {1}家", GameText.Translate(_assetKind ?? (_assetStreet == null ? "全部门店" : S.City.StreetName(_assetStreet))), scope.Length);
            Ui.Size(Ui.Label(head, title ?? GameText.Translate("门店收支"), 21, TextAnchor.MiddleLeft, Ui.Accent), -1, 32, 1);
            var from = new GameDate(Math.Max(0, S.Clock.Today.TotalDays - 6));
            Ui.Size(Ui.Label(head, GameText.Format("近7天 · {0}—{1}", AssetReportDate(from), AssetReportDate(S.Clock.Today)), 15, TextAnchor.MiddleRight, Ui.Dim), 220);
            if (reports.Length == 0) { Line(main, GameText.Translate("还没有门店 · 去片区中介租一间"), 19); return; }
            var income = MergeAssetSources(scope, true); var expense = MergeAssetSources(scope, false);
            long totalIn = scope.Sum(r => r.IncomeCents), totalOut = scope.Sum(r => r.ExpenseCents);
            var cards = Ui.Row(main, 160, 8);
            BuildAssetMoneyCard(cards, "收入", totalIn, Ui.Good, income);
            BuildAssetMoneyCard(cards, "支出", totalOut, Ui.Warn, expense);
            var net = Ui.FlatPanel(cards, "AssetNet", Ui.InfoSurface).rectTransform;
            Ui.Size(net, 0, 160, 1);
            Ui.VList(net, 2, 10);
            var netHeader = Ui.Row(net, 44, 10);
            Ui.Size(Ui.Artwork(netHeader, UiIcon.Ledger), 44, 44);
            Ui.Size(Ui.Label(netHeader, GameText.Translate("收支差额"), 19, TextAnchor.MiddleLeft, Ui.Dim), 0, -1, 1).fontStyle = FontStyle.Bold;
            var netAmount = Ui.Size(Ui.Label(net, (totalIn >= totalOut ? "+" : "−") + Money.FromCents(Math.Abs(totalIn - totalOut)),
                36, TextAnchor.MiddleLeft, Ui.Accent), -1, 40);
            netAmount.fontStyle = FontStyle.Bold;
            netAmount.resizeTextForBestFit = true;
            netAmount.resizeTextMinSize = 22;
            netAmount.resizeTextMaxSize = 36;
            net.Tip(GameText.Translate("收入 − 支出，按实际收付统计。含进货付款，所以差额不等于利润。"));
            var legend = Ui.Row(main, 22); Ui.Size(Ui.Label(legend, GameText.Translate("每日收支"), 17), -1, 22, 1);
            Ui.Size(Ui.Label(legend, GameText.Translate("● 收入"), 15, TextAnchor.MiddleRight, Ui.Good), 80); Ui.Size(Ui.Label(legend, GameText.Translate("● 支出  ·  元"), 15, TextAnchor.MiddleRight, Ui.Warn), 135);
            int dayCount = S.Clock.Today.TotalDays - from.TotalDays + 1;
            long[] ins = Enumerable.Range(0, dayCount).Select(i => scope.Sum(r => r.IncomeDays[i])).ToArray();
            long[] outs = Enumerable.Range(0, dayCount).Select(i => scope.Sum(r => r.ExpenseDays[i])).ToArray();
            BuildAssetTrend(main, ins, outs, from.TotalDays, 155);
            Ui.Size(Ui.Button(main, GameText.Translate("收支明细"), () => OpenAssetSources(scope, from, S.Clock.Today), 15), -1, 31);
            var labels = Ui.Row(main, 25);
            Ui.Size(Ui.Label(labels, GameText.Translate("门店"), 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 25, 1);
            foreach (string text in new[] { "收入", "支出", "差额", "7天走势" }) Ui.Size(Ui.Label(labels, GameText.Translate(text), 15, TextAnchor.MiddleRight, Ui.Dim), text == "7天走势" ? 100 : 127);
            var rows = Ui.Scroll(main, 144);
            foreach (var report in visible)
            {
                var row = Ui.Row(rows, 59, 4);
                var select = Ui.Size(Ui.Button(row, AssetReportName(report) + "\n<size=15>" + string.Join(" · ", report.State.Split(new[] { " · " }, StringSplitOptions.None).Select(GameText.Translate)) + "</size>", () =>
                    { _assetStoreId = report.Id; _assetStreet = report.StreetId; _assetKind = report.Kind; w.Rebuild(); }, 17,
                    Ui.SelectedButton(_assetStoreId == report.Id)), -1, 57, 1);
                select.name = "AssetStore_" + report.Id;
                foreach (var pair in new[] { (report.IncomeCents, Ui.Good), (report.ExpenseCents, Ui.Warn), (report.IncomeCents-report.ExpenseCents, Ui.Accent) })
                    Ui.Size(Ui.Label(row, Money.FromCents(pair.Item1).ToString(), 17, TextAnchor.MiddleRight, pair.Item2), 127, 55);
                BuildAssetTrend(row, report.IncomeDays, report.ExpenseDays, report.FirstDay, 34, true);
            }
            var foot = Ui.Row(main, 32);
            Ui.Size(Ui.Label(foot, "ⓘ", 16, TextAnchor.MiddleLeft, Ui.Dim), -1, 32, 1).Tip(GameText.Translate("含进货付款；收支差额不等于利润。托管营业额包含门店周转金账户。"));
            if (_assetStoreId != null && scope[0].Managed)
                Ui.Size(Ui.Button(foot, GameText.Translate("管理门店"), () => OpenBusinessSection(3, _assetStoreId), 16), 116, 32);
        }

        private string AssetReportName(AssetStoreReport report)
        {
            if (report == null) return null;
            var owned = S.MyShops.FirstOrDefault(shop => shop.Place.Id == report.Id);
            if (owned != null) return S.ShopTitle(owned, GameText.Render);
            if (!report.Managed) return GameText.Translate(report.Name);
            return string.Join(" · ", report.Name.Split(new[] { " · " }, 2, StringSplitOptions.None).Select(GameText.Translate));
        }

        internal static string AssetReportDate(GameDate date) => GameText.Format("{0}/{1}", date.Month, date.Day);

        private static Dictionary<string, long> MergeAssetSources(IEnumerable<AssetStoreReport> reports, bool income)
        {
            return reports.SelectMany(r => income ? r.IncomeSources : r.ExpenseSources).GroupBy(p => p.Key)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
        }

        private void BuildAssetMoneyCard(Transform parent, string title, long cents, Color color, Dictionary<string, long> sources)
        {
            var surface = color == Ui.Good ? Ui.PendingSurface : Color.Lerp(Ui.FlatWell, Ui.ButtonDanger, .13f);
            var card = Ui.FlatPanel(parent, "Asset" + title, surface).rectTransform;
            Ui.Size(card, 0, 160, 1);
            Ui.VList(card, 2, 8);
            var label = Ui.Size(Ui.Label(card, GameText.Translate(title), 19, TextAnchor.MiddleLeft, Ui.Dim), -1, 22);
            label.fontStyle = FontStyle.Bold;
            var headline = Ui.Row(card, 44, 8);
            Ui.Size(Ui.Artwork(headline, UiIcon.Cash), 44, 44);
            var amount = Ui.Size(Ui.Label(headline, Money.FromCents(cents).ToString(), 36, TextAnchor.MiddleLeft, color), 0, -1, 1);
            amount.fontStyle = FontStyle.Bold;
            amount.resizeTextForBestFit = true;
            amount.resizeTextMinSize = 22;
            amount.resizeTextMaxSize = 36;
            var sorted = sources.OrderByDescending(p => p.Value).ToArray();
            for (int i = 0; i < Math.Min(3, sorted.Length); i++) Ui.Size(Ui.Label(card,GameText.Translate(sorted[i].Key) + "  " + Money.FromCents(sorted[i].Value),14),-1,17);
            if (sorted.Length > 3) Ui.Size(Ui.Label(card,GameText.Format("其余 {0}项  {1}", sorted.Length - 3, Money.FromCents(sorted.Skip(3).Sum(p => p.Value))),14,TextAnchor.MiddleLeft,Ui.Dim),-1,17);

        }

        private void OpenAssetSources(AssetStoreReport[] scope, GameDate from, GameDate to)
        {
            OpenWindow("门店收支来源", 1040, 750, w =>
            {
                w.TitleText.text = GameText.Translate("门店收支来源");
                string title = scope.Length == 1 ? AssetReportName(scope[0]) : GameText.Format("所选{0}家门店", scope.Length);
                Line(w.Content, title + " · " + AssetReportDate(from) + "—" + AssetReportDate(to), 20, Ui.Accent);
                if (scope.Any(report => report.IncompleteHistory))
                    Line(w.Content, GameText.Translate("部分托管结算记录缺失，金额仅合计留存的记录。"), 16, Ui.Warn);
                var incoming = MergeAssetSources(scope,true);
                var outgoing = MergeAssetSources(scope,false);
                long received = incoming.Values.Sum(), paid = outgoing.Values.Sum();
                var totals = Ui.Row(w.Content,77,9);
                Reading(totals,UiIcon.Cash,"收入",Money.FromCents(received).ToString(),Ui.Good);
                Reading(totals,UiIcon.Procurement,"支出",Money.FromCents(paid).ToString(),Ui.Warn);
                Reading(totals,UiIcon.Ledger,"收支差额",Money.FromCents(received-paid).ToString(),received>=paid?Ui.Good:Ui.Warn);
                bool setup(string type) => type is "家具" or "中介费";
                foreach (bool income in new[] { true, false })
                {
                    var sources = income ? incoming : outgoing;
                    var total = income ? received : paid;
                    Line(w.Content, GameText.Translate(income ? "收入来源" : "支出去向"), 21, income ? Ui.Good : Ui.Accent);
                    bool heading = false;
                    foreach (var pair in sources.OrderBy(p => !income && setup(p.Key)).ThenByDescending(p => p.Value))
                    {
                        if (!income && !heading && setup(pair.Key))
                        {
                            heading = true;
                            var investment = Money.FromCents(sources.Where(p => setup(p.Key)).Sum(p => p.Value));
                            Line(w.Content, $"置办与中介费  {investment}  ·  已计入现金收支", 18, Ui.Accent);
                        }
                        double fraction = total > 0 ? pair.Value/(double)total : 0;
                        string share = fraction>0 && fraction < .001 ? "<0.1%" : fraction.ToString("P1");
                        ReadBar(w.Content,pair.Key,share+"     "+Money.FromCents(pair.Value),fraction,income?Ui.Good:Ui.Warn,205,276);
                    }
                    if (sources.Count == 0) Line(w.Content, GameText.Translate("本期暂无记录"), 17, Ui.Dim);
                }
                Line(w.Content, GameText.Translate("借款、押金、购房与内部划转不计入门店经营收支。"), 16, Ui.Dim);
                Ui.Size(WithArt(Ui.Button(w.Content, GameText.Translate("全部现金流水"), OpenLedger, 17),UiIcon.Ledger), -1, 40);
            },fitContent:true);
        }

        private static void BuildAssetTrend(Transform parent, long[] income, long[] expense, int firstDay, float height, bool compact = false)
        {
            var rect = Ui.Rect(parent, compact ? "AssetSparkline" : "AssetIncomeExpenseTrend"); Ui.Size(rect, compact ? 100 : -1, height);
            var trend = rect.gameObject.AddComponent<AssetTrendGraphic>(); trend.Initialize(income, expense, firstDay, compact);
        }
    }
}
