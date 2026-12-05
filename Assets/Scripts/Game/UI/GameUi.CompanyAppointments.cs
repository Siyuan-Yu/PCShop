using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenCompanyStoreAppointments(Window owner, CompanyGovernance g, CompanyRecord company)
        {
            OpenWindow("门店店长", 775, 580, w =>
            {
                foreach (var shop in S.CompanyShops(company))
                {
                    var card = CompanyCard(w.Content, S.ShopTitle(shop, GameText.Render));
                    var person = S.FindEmployee(S.CompanyStoreManager(shop))?.Person;
                    Line(card, person?.Name ?? GameText.Translate("店长空缺"), 18, Ui.Dim);
                    CompanyButton(card, "任命店长", () =>
                    {
                        w.Close();
                        OpenCompanyAppointment(owner, g, company, false, store: shop);
                    }, S.CompanyOperationBlocker(g), true);
                }
            }, fitContent: true);
        }

        private void OpenCompanyAppointment(Window owner, CompanyGovernance g, CompanyRecord company, bool general,
            CompanyDepartment department = CompanyDepartment.Operations, OwnedShop store = null)
        {
            string title = general ? "任命总经理" : store != null ? "任命店长" : "任命负责人";
            string selected = null;
            string old = general ? g.ManagerId : store == null
                ? S.CompanyDepartmentLeader(company, department) : S.CompanyStoreManager(store);
            var staff = S.CompanyRoster(company).ToArray();
            var candidates = (general ? new[] { GameSession.PlayerShareholderId, g.ManagerId } : Array.Empty<string>())
                .Concat(general && company == null ? S.CompanyInvestors.Where(i => i.Id.StartsWith("capital_", StringComparison.Ordinal))
                    .Select(i => i.Id) : Array.Empty<string>())
                .Concat(staff.Select(row => row.Person.Id)).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray();

            string Name(string id) => string.IsNullOrEmpty(id) ? GameText.Translate("空缺")
                : S.FindEmployee(id)?.Person.Name ?? LocalizedShareholder(id);
            Money Wage(string id) => S.FindEmployee(id)?.Person.DailyWage ?? Money.Zero;
            string Blocker(string id)
            {
                if (id == old && !general) return "已在该岗位";
                if (!general) return S.CompanyAppointmentBlocker(company, id, department, store);
                return S.CompanyManagerAppointmentBlocker(g, id);
            }
            OpenWindow(title, 1040, 760, w =>
            {
                if (candidates.Length == 0)
                {
                    Line(w.Content, GameText.Translate("公司名册中暂无候选人"), 19, Ui.Dim);
                    return;
                }
                Line(w.Content, general ? LocalizedGovernanceName(g.Ticker) :
                    store != null ? S.ShopTitle(store, GameText.Render) : GameText.Translate(GameSession.CompanyDepartmentName(department)), 23, Ui.Accent);
                if (general && !string.IsNullOrEmpty(g.ManagerId) && g.ManagerReviewDay >= 0
                    && g.ManagerReviewDay - S.Clock.Today.TotalDays <= 15)
                    CompanyButton(w.Content, "续任一年", () =>
                    {
                        if (!S.RenewCompanyManager(g)) return;
                        w.Close();
                        owner.Rebuild();
                    }, S.CompanyOperationBlocker(g));
                var list = PhoneFlexibleScroll(w.Content, "AppointmentCandidates");
                for (int first = 0; first < candidates.Length; first += 3)
                {
                    var group = Ui.Row(list, 129, 7);
                    foreach (string id in candidates.Skip(first).Take(3))
                    {
                        var card = CompanyCard(group, null, 1);
                        var row = Ui.Row(card, 49, 7);
                        var staffRow = staff.FirstOrDefault(e => e.Person.Id == id);
                        string why = Blocker(id);
                        Action choose = () => { selected = id; w.Rebuild(); };
                        PortraitThumb(row, staffRow != null ? S.PersonIdOf(staffRow.Person) : S.ShareholderPortrait(id), 44, why == null ? choose : null);
                        Ui.Size(Ui.Button(row, Name(id), choose, 17, Ui.SelectedButton(selected == id), why == null).Tip(GameText.Translate(why)), 0, 43, 1);
                        var stats = S.CompanyManagerStats(g, id);
                        Line(card, GameText.Format("见识 {0} · 魅力 {1} · 动手 {2} · 体能 {3}",
                            stats.Intelligence, stats.Charm, stats.Skill, stats.Stamina), 13, Ui.Dim);
                        var specialty = S.CompanyManagerSpecialtyOf(g, id);
                        Line(card, GameText.Format("{0} · {1} · 日薪 {2}", GameText.Translate(GameSession.CompanySpecialtyName(specialty)),
                            GameText.Translate(S.CompanyManagerMatchesBudget(g, specialty) ? "匹配预算" : "预算侧重不同"), Wage(id)), 14,
                            S.CompanyManagerMatchesBudget(g, specialty) ? Ui.Good : Ui.Dim);
                    }
                    for (int j = candidates.Length - first; j is > 0 and < 3; j++)
                        Ui.Size(Ui.Rect(group, "AppointmentCandidateSpace"), 0, 129, 1);
                }
                if (selected != null)
                {
                    var row = S.FindEmployee(selected);
                    var detail = GameText.Format("{0} → {1}\n该岗位日薪 {2} → {3}",
                        Name(old), Name(selected), Wage(old), Wage(selected));
                    if (row?.Shop != null)
                        detail += "\n" + GameText.Format("{0}将空出{1}岗位，需要安排替班。", S.ShopTitle(row.Shop, GameText.Render),
                            GameText.Translate(GameSession.RoleName(row.Role)));
                    else if (S.CompanyPostOf(selected) is CompanyPost post)
                        detail += "\n" + GameText.Format("将空出{0}岗位。", GameText.Translate(DepartmentPosition(post)));
                    Line(w.Content, detail, 16, row?.Shop == null ? Ui.TextColor : Ui.Warn);
                    CompanyButton(w.Content, "确认任命", () =>
                    {
                        bool success = general ? S.AppointCompanyManager(g.Ticker, selected)
                            : S.AppointCompanyPost(company, selected, department, store);
                        if (!success) return;
                        w.Close();
                        owner.Rebuild();
                    }, Blocker(selected), primary: true);
                }
            }, scrollContent: false);
        }
    }
}
