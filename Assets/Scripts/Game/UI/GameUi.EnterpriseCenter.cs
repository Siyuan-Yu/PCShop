using System;
using System.Collections.Generic;
using System.Linq;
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
        private sealed class EnterpriseRegistrationDraft
        {
            internal string Name = "", Position = "quality";
            internal readonly HashSet<string> Shops = new();
        }

        private GameSession _enterpriseSession;
        private Window _enterpriseWindow;
        private bool _enterpriseListing;
        private string _enterpriseKind, _enterpriseCompany;

        private void CompanyCenterLink(Transform parent, bool primary = false, CompanyRecord listingFor = null)
        {
            var center = S.EnterpriseCenter;
            if (center == null) return;
            CompanyButton(parent, listingFor == null ? "查看登记资格" : "查看上市资格", () =>
                OpenEnterpriseServiceCenter(center, listingFor != null, listingFor?.BrandId), primary: primary);
        }

        private string SuggestedEnterpriseIndustry() =>
            GameSession.BrandKinds.FirstOrDefault(kind => S.CompanyRegistrationBlocker(kind, requireVisit: false) == null)
            ?? GameSession.BrandKinds.Where(kind => S.Company("brand:" + kind) == null)
                .OrderByDescending(kind => S.BrandRegistrationProgress(kind).Shops).FirstOrDefault()
            ?? GameSession.BrandKinds[0];

        private void OpenEnterpriseServiceCenter(Place center, bool? listingRequest = null, string companyId = null)
        {
            if (_enterpriseSession != S)
            {
                _enterpriseSession = S;
                _enterpriseListing = false;
                _enterpriseKind = null;
                _enterpriseCompany = null;
            }
            if (listingRequest.HasValue) _enterpriseListing = listingRequest.Value;
            if (companyId != null) _enterpriseCompany = companyId;
            if (_enterpriseKind == null || listingRequest == false && S.Company("brand:" + _enterpriseKind) != null)
                _enterpriseKind = SuggestedEnterpriseIndustry();

            bool atCounter = S.AtEnterpriseCenter;
            if (_enterpriseWindow is { Closed: false }) _enterpriseWindow.Close();
            var drafts = GameSession.BrandKinds.ToDictionary(industry => industry, _ => new EnterpriseRegistrationDraft());
            void BuildDesk(Window window)
            {
                var tabs = Ui.Row(window.Content, 42, 8);
                Ui.Tab(tabs, GameText.Translate("公司登记"), () => ChangeDesk(false), !_enterpriseListing, 156).name = "EnterpriseRegistrationTab";
                Ui.Tab(tabs, GameText.Translate("上市受理"), () => ChangeDesk(true), _enterpriseListing, 156).name = "EnterpriseListingTab";

                var desk = Ui.Size(Ui.Rect(window.Content, "EnterpriseDesk"));
                desk.GetComponent<LayoutElement>().flexibleHeight = 1;
                Ui.VList(desk, 10, 0);
                var footer = Ui.Row(window.Content, 48, 10);
                Ui.Size(Ui.Button(footer, GameText.Translate(atCounter ? "离开" : "返回"), () =>
                {
                    if (!atCounter) { window.Close(); return; }
                    if (S.CurrentPlace != center || S.IsWorking) return;
                    CloseModalWindows();
                    _ctrl.LeaveCurrentPlace();
                }, 17, Ui.ButtonSecondary), 116, 44).name = "LeavePlace";
                var status = AgencyFitText(Ui.Size(Ui.Label(footer, "", 16), 0, 48, 1), 14);

                if (!_enterpriseListing)
                {
                    var industries = Ui.Row(desk, 42, 8);
                    Ui.Size(Ui.Label(industries, GameText.Translate("可登记行业"), 17, TextAnchor.MiddleCenter, Ui.Dim), 116, 42);
                    foreach (string option in GameSession.BrandKinds)
                        Ui.Tab(industries, GameText.Translate(GameSession.CompanyIndustryName(option)), () =>
                        {
                            if (_enterpriseKind == option) return;
                            _enterpriseKind = option;
                            window.ResetScrollOnRebuild = true;
                            window.Rebuild();
                        }, option == _enterpriseKind, 136).name = "EnterpriseIndustry_" + option;
                    BuildEnterpriseRegistration(desk, footer, status, window, center, atCounter, _enterpriseKind, drafts[_enterpriseKind]);
                    return;
                }

                var companies = S.Companies.ToArray();
                if (companies.Length == 0)
                {
                    var notice = EnterprisePanel(desk, "上市受理");
                    Line(notice, GameText.Translate("请先办理公司登记。"), 18);
                    EnterpriseAction(footer, "公司登记", () => ChangeDesk(false));
                    return;
                }

                var company = companies.FirstOrDefault(candidate => candidate.BrandId == _enterpriseCompany)
                    ?? companies.FirstOrDefault(candidate => candidate.ListedDay < 0) ?? companies[0];
                _enterpriseCompany = company.BrandId;
                var companyRow = Ui.Row(desk, 42, 10);
                Ui.Size(Ui.Label(companyRow, GameText.Translate("公司"), 17), 95, 42);
                if (companies.Length > 1)
                    Ui.Size(Ui.Choice(companyRow, companies.Select(candidate => S.CompanyName(candidate) + " · " +
                        GameText.Translate(GameSession.CompanyIndustryName(S.CompanyBusinessKind(candidate)))), Array.IndexOf(companies, company), index =>
                    {
                        _enterpriseCompany = companies[index].BrandId;
                        window.Rebuild();
                    }), 0, 40, 1);
                else
                    Ui.Size(Ui.Label(companyRow, S.CompanyName(company), 22), 0, 42, 1).supportRichText = false;
                BuildListingDesk(desk, footer, status, window, center, atCounter, company);

                void ChangeDesk(bool showListing)
                {
                    if (_enterpriseListing == showListing) return;
                    _enterpriseListing = showListing;
                    window.ResetScrollOnRebuild = true;
                    window.Rebuild();
                }
            }
            _enterpriseWindow = atCounter
                ? OpenPlaceWindow(center, (window, _) => BuildDesk(window), 1120, 850, leaveOnClose: false)
                : OpenWindow(LocalizedPlaceTitle(center), 1120, 850, BuildDesk, scrollContent: false);
        }

        private void BuildEnterpriseRegistration(Transform desk, Transform footer, Text status, Window window, Place center,
            bool atCounter, string kind, EnterpriseRegistrationDraft draft)
        {
            var existing = S.Company("brand:" + kind);
            if (existing != null)
            {
                var receipt = EnterprisePanel(desk, "公司登记");
                Line(receipt, S.CompanyName(existing), 24).supportRichText = false;
                EnterpriseFact(receipt, "登记状态", GameText.Translate("已登记"), Ui.Good);
                EnterpriseFact(receipt, "旗下门店", GameText.Format("{0} 家", S.CompanyShops(existing).Count()));
                Ui.Size(Ui.Button(footer, GameText.Translate("查看品牌"), () =>
                {
                    _expandedBrands.Add(existing.BrandId);
                    OpenBrandOverview();
                }, 17, Ui.ButtonSecondary), 136, 44);
                EnterpriseAction(footer, "查看公司", () => OpenCompanyGovernance(S.CompanyTicker(existing)));
                return;
            }

            var columns = atCounter ? EnterpriseColumns(desk) : null;
            var form = atCounter ? EnterprisePanel(columns, "公司资料", 1.65f) : null;
            var checks = EnterprisePanel(atCounter ? columns : desk, "登记资格", atCounter ? 1 : -1);
            var progress = S.BrandRegistrationProgress(kind);
            EnterpriseRequirement(checks, "同业门店", progress.Shops, GameSession.BrandRequiredShops);
            EnterpriseRequirement(checks, "旧塔门店", progress.OldTower, GameSession.BrandRequiredOldTowerShops);
            EnterpriseRequirement(checks, "桥东门店", progress.Eastbridge, GameSession.BrandRequiredEastbridgeShops);
            EnterpriseRequirement(checks, "旧塔连续领先", progress.LeadingDays, GameSession.BrandRequiredLeadingDays, days: true);
            EnterpriseRequirement(checks, "桥东持续经营", progress.EastbridgeDays, GameSession.BrandRequiredEastbridgeDays, days: true);
            EnterpriseFact(checks, "旧塔近30日营收", GameText.Amount(Money.FromCents(S.BrandSuburbRevenue(kind))));
            EnterpriseFact(checks, "同行领先基准", GameText.Amount(Money.FromCents(S.BrandRivalMonthlySales(kind, S.Clock.Today.TotalDays))));
            string eligibilityBlocker = S.CompanyRegistrationBlocker(kind, requireVisit: atCounter);
            if (!atCounter)
            {
                BuildEnterpriseTravelAction(footer, status, window, center, eligibilityBlocker);
                return;
            }

            var names = Ui.Row(form, 44, 10);
            AgencyFitText(Ui.Size(Ui.Label(names, GameText.Translate("公司与品牌名称"), 17), 148, 44), 14);
            var input = Ui.Size(Ui.TextInput(names, draft.Name, GameText.Translate("公司名称（2–16 字）"), null), 0, 42, 1);
            input.name = "EnterpriseCompanyName";
            input.textComponent.supportRichText = false;
            var positions = Ui.Row(form, 42, 10);
            AgencyFitText(Ui.Size(Ui.Label(positions, GameText.Translate("经营定位"), 17), 148, 42), 14);
            foreach (string option in new[] { "quality", "value" })
                Ui.Tab(positions, GameText.Translate(option == "quality" ? "品质定位" : "实惠定位"), () =>
                {
                    draft.Position = option;
                    window.Rebuild();
                }, option == draft.Position, 132);

            var eligible = S.MyShops.Where(shop => shop.RetailKind == kind && S.CompanyOfShop(shop) == null).ToArray();
            var eligibleIds = eligible.Select(shop => shop.Place.Id).ToArray();
            draft.Shops.IntersectWith(eligibleIds);
            var heading = Ui.Row(form, 38, 8);
            Ui.Size(Ui.Label(heading, GameText.Translate("划入公司的自营门店"), 18), 0, 38, 1).fontStyle = FontStyle.Bold;
            Ui.Size(Ui.Label(heading, GameText.Format("已选 {0}/{1} 家", draft.Shops.Count, eligible.Length),
                16, TextAnchor.MiddleRight, Ui.Dim), 160, 38);
            if (eligible.Length > 1)
            {
                bool allSelected = draft.Shops.Count == eligible.Length;
                Ui.Size(Ui.Button(heading, GameText.Translate(allSelected ? "取消全选" : "全选"), () =>
                {
                    if (allSelected) draft.Shops.Clear();
                    else draft.Shops.UnionWith(eligibleIds);
                    window.Rebuild();
                }, 16), 126, 37);
            }

            var list = eligible.Length > 16 ? PhoneFlexibleScroll(form, "EnterpriseShopChoices") : form;
            for (int i = 0; i < eligible.Length; i += 2)
            {
                var row = Ui.Row(list, 43, 8);
                foreach (var shop in eligible.Skip(i).Take(2))
                {
                    string id = shop.Place.Id;
                    bool selected = draft.Shops.Contains(id);
                    string title = S.ShopTitle(shop, GameText.Render);
                    var choice = Ui.Size(Ui.Button(row, (selected ? "✓  " : "＋  ") + title, () =>
                    {
                        if (!draft.Shops.Add(id)) draft.Shops.Remove(id);
                        window.Rebuild();
                    }, 16, Ui.SelectedButton(selected)), 0, 40, 1).Tip(title);
                    var caption = choice.GetComponentInChildren<Text>();
                    caption.supportRichText = false;
                    caption.alignment = TextAnchor.MiddleLeft;
                    AgencyFitText(caption, 13);
                }
                if (i + 1 == eligible.Length) Ui.Size(Ui.Rect(row, "EmptyShopCell"), 0, 40, 1);
            }
            if (eligible.Length == 0) Line(form, GameText.Translate("暂无同业自营门店"), 16, Ui.Dim);

            var submit = EnterpriseAction(footer, "确认登记", () =>
            {
                if (S.RegisterCompany(kind, input.text, draft.Position, draft.Shops)) window.Rebuild();
            });
            input.onValueChanged.AddListener(Refresh);
            Refresh(input.text);

            void Refresh(string value)
            {
                draft.Name = value;
                string nameBlocker = GameSession.CompanyRegistrationNameBlocker(value);
                string blocker = eligibilityBlocker ?? (draft.Shops.Count == 0 ? "至少选择一家自营门店" : nameBlocker);
                submit.interactable = blocker == null;
                EnterpriseStatus(status, blocker, "已符合登记资格");
            }
        }

        private void BuildListingDesk(Transform desk, Transform footer, Text status, Window window, Place center, bool atCounter,
            CompanyRecord company)
        {
            if (company.ListedDay >= 0)
            {
                var receipt = EnterprisePanel(desk, "上市受理");
                EnterpriseFact(receipt, "挂牌状态", GameText.Translate("已挂牌"), Ui.Good);
                EnterpriseFact(receipt, "发行价", GameText.Amount(Money.FromCents(company.ListingPriceCents)));
                EnterpriseFact(receipt, "总股本", GameText.Format("{0:N0} 股", S.CompanyShareCapital(company)));
                EnterpriseAction(footer, "前往股市", () => OpenCityInvestments(S.CompanyTicker(company)));
                return;
            }

            var columns = EnterpriseColumns(desk);
            var checks = EnterprisePanel(columns, "上市资格", 1);
            EnterpriseRequirement(checks, "实际营业门店", S.CompanyOperatingShopCount(company), 1);
            bool hasMonth = S.CompanyHasCompleteOperatingMonth(company);
            EnterpriseFact(checks, "完整经营月", GameText.Translate(hasMonth ? "已达成" : "未达成"), hasMonth ? Ui.Good : Ui.Dim);
            var (income, cost) = S.CompanyLastMonth(company);
            EnterpriseFact(checks, "上个完整月净额", GameText.Amount(income - cost), income > cost ? Ui.Good : Ui.Warn);
            var cash = Money.FromCents(company.ReserveCents);
            var required = S.CompanyCashRequirement(company);
            EnterpriseFact(checks, "公司周转金", GameText.Amount(cash), cash >= required ? Ui.Good : Ui.Warn);
            EnterpriseFact(checks, "未来七天需预留", GameText.Amount(required));
            var offer = EnterprisePanel(columns, "发行方案", 1);
            var price = S.CompanyListingPrice(company);
            BuildEnterpriseOffer(offer, price);
            long subscriptions = S.CompanyIpoSubscriptionCapacity(price);
            if (subscriptions < GameSession.CompanyPublicShares)
                EnterpriseFact(offer, "机构可认购", GameText.Format("{0:N0} 股", subscriptions), Ui.Warn);
            string blocker = S.CompanyListingBlocker(company, requireVisit: atCounter);
            if (!atCounter)
            {
                BuildEnterpriseTravelAction(footer, status, window, center, blocker);
                return;
            }
            EnterpriseStatus(status, blocker, "已满足上市资格");
            EnterpriseAction(footer, "核对发行方案", () => ConfirmEnterpriseListing(window, company), blocker == null);
        }

        private void BuildEnterpriseTravelAction(Transform footer, Text status, Window window, Place center, string eligibilityBlocker)
        {
            string travelBlocker = S.CityDestinationTravelBlocker(center, out int minutes, out _);
            bool opensOnArrival = travelBlocker == null && S.EnterpriseCounterOpenAt(S.Clock.Now.TotalMinutes + minutes);
            string blocker = eligibilityBlocker ?? travelBlocker;
            EnterpriseStatus(status, blocker, opensOnArrival ? "条件已满足，可前往柜台办理" : "预计到达时未营业，可在门口等开门");
            if (blocker == null && !opensOnArrival) status.color = Ui.Warn;
            EnterpriseAction(footer, "前往企业服务中心", () =>
            {
                if (S.CityDestinationTravelBlocker(center, out _, out _) != null || !S.BeginCityTravel(center.Id, enter: true))
                {
                    window.Rebuild();
                    return;
                }
                if (S.AtEnterpriseCenter) return;
                if (S.CityIntent?.TargetPlaceId == center.Id) CloseAllWindows();
                else window.Rebuild();
            }, blocker == null);
        }

        private static void BuildEnterpriseOffer(Transform parent, Money price)
        {
            EnterpriseFact(parent, "公司预计到账", GameText.Amount(price * GameSession.CompanyPublicShares), Ui.Accent);
            EnterpriseFact(parent, "发行价", GameText.Format("每股 {0}", price));
            EnterpriseFact(parent, "新发股数", GameText.Format("{0:N0} 股", GameSession.CompanyPublicShares));
            EnterpriseFact(parent, "挂牌总股本", GameText.Format("{0:N0} 股", GameSession.CompanyTotalShares));
            Line(parent, GameText.Translate("挂牌后 · 创始人 80% · 机构认购 20%"), 17, Ui.Dim);
        }

        private void ConfirmEnterpriseListing(Window parent, CompanyRecord company)
        {
            OpenWindow("确认发行并挂牌", 680, 410, window =>
            {
                Line(window.Content, S.CompanyName(company), 24).supportRichText = false;
                BuildEnterpriseOffer(window.Content, S.CompanyListingPrice(company));
                string blocker = S.CompanyListingBlocker(company);
                if (blocker != null) Line(window.Content, GameText.Translate(blocker), 16, Ui.Warn);
                var footer = Ui.Row(window.Content, 48, 10);
                Ui.Size(Ui.Button(footer, L("cancel"), window.Close, 17, Ui.ButtonSecondary), 116, 44);
                Ui.Size(Ui.Label(footer, "", 16), 0, 46, 1);
                EnterpriseAction(footer, "确认发行并挂牌", () =>
                {
                    if (!S.ListCompany(company.BrandId))
                    {
                        window.Rebuild();
                        parent.Rebuild();
                        return;
                    }
                    window.Close();
                    parent.Rebuild();
                }, blocker == null);
            }, scrollContent: false, fitContent: true);
        }

        private static RectTransform EnterpriseColumns(Transform parent)
        {
            var row = Ui.Row(parent, -1, 12);
            row.GetComponent<LayoutElement>().flexibleHeight = 1;
            return row;
        }

        private static RectTransform EnterprisePanel(Transform parent, string title, float flex = -1)
        {
            var panel = Ui.FlatPanel(parent, title, Ui.FlatWell).rectTransform;
            Ui.VList(panel, 6, 12);
            if (flex >= 0) Ui.Size(panel, 0, -1, flex);
            SectionBand(panel, GameText.Translate(title));
            return panel;
        }

        private static void EnterpriseFact(Transform parent, string label, string value, Color? color = null)
        {
            var row = Ui.Row(parent, 34, 8);
            var caption = Ui.Size(Ui.Label(row, GameText.Translate(label), 17), 0, 34, 1.2f);
            var figure = Ui.Size(Ui.Label(row, value, 18, TextAnchor.MiddleRight, color), 0, 34, 1);
            AgencyFitText(caption, 14);
            AgencyFitText(figure, 14);
            figure.fontStyle = FontStyle.Bold;
        }

        private static void EnterpriseRequirement(Transform parent, string label, int current, int required, bool days = false) =>
            EnterpriseFact(parent, label, GameText.Format(days ? "{0}/{1} 天" : "{0}/{1} 家", current, required),
                current >= required ? Ui.Good : Ui.Dim);

        private static void EnterpriseStatus(Text text, string blocker, string ready)
        {
            text.text = GameText.Translate(blocker ?? ready);
            text.color = blocker == null ? Ui.Good : Ui.Warn;
        }

        private static Button EnterpriseAction(Transform footer, string label, Action click, bool enabled = true) =>
            Ui.Size(Ui.Button(footer, GameText.Translate(label), click, 18, Ui.ButtonHot, enabled), 238, 44);
    }
}
