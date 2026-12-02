using System;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenMarketPanel() => OpenMarketView(0);

        private void OpenMarketView(int tab, int modelPriceGroup = -1, int? alertDay = null)
        {
            S.ReadNews();
            var prices = new ReportPriceViewState
            {
                Filter = modelPriceGroup >= ModelPriceGroupStart ? ModelPriceFilter : 0,
                Selected = modelPriceGroup,
                AlertDay = alertDay
            };
            SwitchTab(tab);

            void SwitchTab(int next)
            {
                tab = next;
                OpenWorkspace("market", "market:" + tab, "物价", 1260, 850, Build, isTab: true, scrollContent: false);
            }

            void Build(Window w)
            {
                var tabs = Ui.Row(w.Content, 38, 6);
                string[] names = { "价格走势", "行业动态", "竞争事件", "模型目录" };
                for (int i = 0; i < names.Length; i++)
                {
                    int target = i;
                    Ui.Tab(tabs, GameText.Translate(names[i]), () => SwitchTab(target), tab == i, 220).name = "MarketTab_" + i;
                }
                Ui.Size(Ui.Rect(tabs, "MarketTabSpacer"), 0, 38, 1);
                Ui.Size(Ui.Button(tabs, GameText.Translate("订阅物价信息"), OpenMarketPriceSubscriptions, 16), 166, 34).name = "MarketOpenPriceSubscriptions";
                Ui.Size(Ui.Button(tabs, GameText.Translate("经济简报"), OpenEconomicReport, 16), 152, 34).name = "MarketOpenEconomicReport";
                if (tab == 0)
                {
                    BuildPriceDashboard(w.Content, Math.Max(0, S.Clock.Today.TotalDays - 7),
                        S.Clock.Today.TotalDays, prices, w.Rebuild, true);
                    return;
                }
                if (tab == 3)
                {
                    BuildModelCatalog(w);
                    return;
                }
                var content = w.Content;
                w.Content = PhoneFlexibleScroll(content, "MarketTabContent");
                try
                {
                    switch (tab)
                    {
                        case 1: BuildIndustryNews(w); break;
                        case 2: BuildCompetitionMarket(w); break;
                    }
                }
                finally { w.Content = content; }
            }
        }

        private void OpenCalendar(int? day = null)
        {
            bool monthView = S.HasCalendar;
            bool alreadyOpen = _navigation.TryGetValue("calendar", out var state) && state.Window != null && !state.Window.Closed;
            if (monthView && (day.HasValue || !alreadyOpen || _calendarSession != S))
            {
                _calendarSession = S;
                _calendarDay = day ?? S.Clock.Today.TotalDays;
                if (alreadyOpen) state.Window.ResetScrollOnRebuild = true;
            }
            if (monthView) OpenPhoneAppWorkspace("calendar", "calendar", "日程", BuildMonthCalendar);
            else OpenWorkspace("calendar", "calendar", "日程", 820, 660, BuildPersonalSchedule);
        }

        private Window _peopleReturnPhone;

        private void OpenPeopleWorkspace(string tab, Action<Window> build, Window phone = null)
        {
            if (!_navigation.TryGetValue("people", out var state) || state.Window == null || state.Window.Closed || phone != null)
                _peopleReturnPhone = phone;

            void Build(Window w)
            {
                w.TitleText.text = GameText.Translate("人物");
                BuildPeopleNavigation(w, tab);
                build(w);
            }
            OpenPhoneAppWorkspace("people", tab, "人物", Build, isTab: true, scrollContent: false);
        }

        private void BuildPeopleNavigation(Window w, string selected)
        {
            var header = Ui.Row(w.Content, 38, 12);
            var tabs = Ui.Size(Ui.Row(header, 38, 6), 0, 38, 1);
            void Tab(string id, string title, Action open)
            { Ui.Tab(tabs, GameText.Translate(title), open, selected == id, 182).name = "PeopleTab_" + id; }
            Tab("contacts", "通讯录", OpenContactsPanel);
            Tab("relations", "关系图", OpenRelationsPanel);
            if (_peopleReturnPhone != null && !_peopleReturnPhone.Closed)
                Ui.FitButtonWidth(Ui.Button(header, GameText.Translate("‹ 返回手机"), w.Close, 16, Ui.ButtonSecondary), 38).name = "PeopleReturnPhone";
        }
    }
}
