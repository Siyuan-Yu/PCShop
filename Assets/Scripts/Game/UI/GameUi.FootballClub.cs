using System;
using System.Linq;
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
        private void OpenFootballClubManagement() => ShowFootballClubManagement();

        private void ShowFootballClubManagement(int initialTab = 0, Action refreshParent = null)
        {
            if (S.MyFootballClub == null) { OpenFootballClubFounding(refreshParent); return; }
            int tab = initialTab, position = 2;
            string candidate = null;
            int destination = Math.Max(0, Array.IndexOf(S.FootballMerchandiseShops.ToArray(), S.CurrentShop));
            OpenWindow("俱乐部经营", 1220, 755, w =>
            {
                var club = S.MyFootballClub;
                var title = Ui.Row(w.Content, 65, 10);
                LeagueBadge(title, club.Crest, 56);
                Ui.Size(Ui.Label(title, club.Name, 26), 0, 56, 1);
                Ui.Size(Ui.Button(title, GameText.Translate("修改队名"), () => OpenFootballClubRename(() =>
                {
                    w.Rebuild();
                    refreshParent?.Invoke();
                }), 17), 118, 40);
                Ui.Size(Ui.Label(title, GameText.Format("球迷 {0} 人", club.Fans), 18, TextAnchor.MiddleRight, Ui.Accent), 175, 56);
                var tabs = Ui.Row(w.Content, 43, 7);
                string[] names = { "主场与赛程", "阵型与球员", "周边库存", "俱乐部账本" };
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    Ui.Size(Ui.Button(tabs, GameText.Translate(names[i]), () => { tab = index; candidate = null; w.Rebuild(); },
                        18, Ui.SelectedButton(tab == i)), 0, 40, 1);
                }
                switch (tab)
                {
                    case 1:
                        BuildFootballTactics(w.Content, club.Starters, club.Players, club.Formation, position, false, candidate,
                            formation => { S.SetFootballClubLineup(club.Starters, formation); w.Rebuild(); },
                            slot => { position = slot; candidate = null; w.Rebuild(); },
                            id => { candidate = id; w.Rebuild(); },
                            id =>
                            {
                                var lineup = club.Starters.ToArray();
                                GameSession.PlaceFootballStarter(lineup, position, id);
                                S.SetFootballClubLineup(lineup, club.Formation);
                                candidate = null;
                                w.Rebuild();
                            });
                        Ui.Size(Ui.Button(w.Content, GameText.Format("招募球员 · {0}/{1}", club.Players.Length, GameSession.FootballRosterLimit),
                            () => { candidate = null; w.Rebuild(); OpenFootballRecruitment(w); }, 18, Ui.ButtonHot), -1, 43);
                        break;
                    case 2:
                        BuildFootballMerchandise(w, ref destination, index => { destination = index; w.Rebuild(); });
                        break;
                    case 3:
                        BuildFootballClubLedger(w.Content, club);
                        break;
                    default:
                        BuildFootballHomeSchedule(w, club, () => { tab = 2; w.Rebuild(); });
                        break;
                }
            }, scrollContent: false);
        }

        private static InputField FootballNameInput(Transform content, string value, Action<string> changed = null)
        {
            var row = Ui.Row(content, 44, 9);
            Ui.Size(Ui.Label(row, GameText.Translate("队名"), 18), 82, 42);
            var input = Ui.Size(Ui.TextInput(row, value, GameText.Translate("输入队名"), null), 0, 42, 1);
            input.textComponent.supportRichText = false;
            var feedback = Ui.Size(Ui.Label(content, "", 16, TextAnchor.MiddleLeft), -1, 28);
            void Refresh(string draft)
            {
                string issue = string.IsNullOrWhiteSpace(draft) ? null : GameSession.FootballTeamNameBlocker(draft);
                feedback.text = GameText.Translate(issue ?? "队名限 1—8 个字");
                feedback.color = issue == null ? Ui.Dim : Ui.Warn;
                changed?.Invoke(draft);
            }
            input.onValueChanged.AddListener(Refresh);
            Refresh(input.text);
            return input;
        }

        private static void FocusFootballName(InputField input)
        {
            input.Select();
            input.ActivateInputField();
        }

        private static bool ConfirmFootballName(InputField input)
        {
            if (GameSession.FootballTeamNameBlocker(input.text) == null) return true;
            FocusFootballName(input);
            return false;
        }

        private void OpenFootballClubRename(Action renamed)
        {
            OpenWindow("修改队名", 620, 246, w =>
            {
                var input = FootballNameInput(w.Content, S.MyFootballClub.Name);
                var buttons = Ui.Row(w.Content, 44, 8);
                Ui.Size(Ui.Button(buttons, L("cancel"), w.Close, 17), 114, 42);
                Ui.Size(Ui.Button(buttons, GameText.Translate("保存队名"), () =>
                {
                    if (!ConfirmFootballName(input) || !S.RenameFootballClub(input.text)) return;
                    w.Close();
                    renamed();
                }, 18, Ui.ButtonHot), 0, 42, 1);
                FocusFootballName(input);
            }, scrollContent: false, fitContent: true);
        }

        private void OpenFootballClubFounding(Action refreshParent)
        {
            var venues = S.FootballVenues.Where(place => S.DistrictAccessBlocker(place) == null).ToArray();
            if (venues.Length == 0) { Toast(GameText.Translate(S.FootballAccessBlocker)); return; }
            var season = S.Season(LeagueSport.Football, S.Clock.Today.Year);
            int venue = Math.Max(0, Array.IndexOf(venues, S.CurrentPlace)), crest = season.Crest(0), kit = 0;
            string name = season.Joined ? season.Names[0] : "";
            OpenWindow("成立俱乐部", 810, 490, w =>
            {
                var nameInput = FootballNameInput(w.Content, name, value => name = value);
                var home = Ui.Row(w.Content, 43, 9);
                Ui.Size(Ui.Label(home, GameText.Translate("主场"), 18), 82, 40);
                Ui.Size(Ui.Choice(home, venues.Select(place => LocalizedPlaceTitle(place)), venue, index => { venue = index; w.Rebuild(); }), 0, 40, 1);
                Line(w.Content, GameText.Format("每场场租 {0} · 容纳 {1} 人",
                    GameText.Amount(Money.FromYuan(S.FootballVenueRent(venues[venue].Id))), S.FootballVenueCapacity(venues[venue].Id)), 17, Ui.Dim);
                Line(w.Content, GameText.Translate("选择队徽"), 19, Ui.Accent);
                var badges = Ui.Row(w.Content, 61, 7);
                foreach (int id in new[] { 0, 12, 13, 14, 15, 16, 17 })
                {
                    var btn = Ui.Size(Ui.Button(badges, "", () => { crest = id; w.Rebuild(); }, 17, Ui.SelectedButton(crest == id)), 0, 58, 1);
                    var icon = Ui.Rect(btn.transform, "队徽").Anchor(.5f, .5f, .5f, .5f, -24, -24, -24, -24).gameObject.AddComponent<UnityEngine.UI.Image>();
                    icon.sprite = LeagueCrests.Get(id);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                Line(w.Content, GameText.Translate("球衣配色"), 19, Ui.Accent);
                var kits = Ui.Row(w.Content, 44, 8);
                for (int i = 0; i < GameSession.FootballKitColors.Count; i++)
                {
                    int index = i;
                    var btn = Ui.Size(Ui.Button(kits, kit == i ? "✓" : "", () => { kit = index; w.Rebuild(); },
                        20, ArtDirection.Hex(GameSession.FootballKitColors[i])), 0, 41, 1);
                    btn.GetComponentInChildren<UnityEngine.UI.Text>().color = Color.white;
                }
                var buttons = Ui.Row(w.Content, 46, 8);
                Ui.Size(Ui.Button(buttons, L("cancel"), w.Close, 17), 114, 44);
                Ui.Size(Ui.Button(buttons, GameText.Translate("确认成立"), () =>
                {
                    if (!ConfirmFootballName(nameInput) || !S.FoundFootballClub(nameInput.text, venues[venue].Id, crest, kit)) return;
                    w.Close();
                    refreshParent?.Invoke();
                    ShowFootballClubManagement(1, refreshParent);
                }, 19, Ui.ButtonHot), 0, 44, 1);
            }, scrollContent: false, fitContent: true);
        }

        private void OpenFootballRecruitment(Window parent)
        {
            string selected = S.FootballFreeAgents.FirstOrDefault();
            bool signed = false;
            OpenWindow("招募球员", 940, 626, w =>
            {
                var agents = signed ? S.MyFootballClub.Players : S.FootballFreeAgents.ToArray();
                if (!agents.Contains(selected)) selected = agents.FirstOrDefault();
                Line(w.Content, GameText.Format("已签约 {0}/{1} · 每名球员出场补贴 {2}",
                    S.MyFootballClub.Players.Length, GameSession.FootballRosterLimit, GameText.Amount(Money.FromYuan(GameSession.FootballAppearanceYuan))), 18);
                var tabs = Ui.Row(w.Content, 39, 8);
                Ui.Size(Ui.Button(tabs, GameText.Translate("自由球员"), () => { signed = false; w.Rebuild(); },
                    17, Ui.SelectedButton(!signed)), 0, 37, 1);
                Ui.Size(Ui.Button(tabs, GameText.Translate("已签约"), () => { signed = true; w.Rebuild(); },
                    17, Ui.SelectedButton(signed)), 0, 37, 1);
                var columns = Ui.Row(w.Content, 420, 10);
                var listPanel = Ui.Size(Ui.FlatPanel(columns, "自由球员", Ui.FlatWell).rectTransform, 0, 420, 1);
                Ui.VList(listPanel, 5, 8);
                var list = agents.Length > 9 ? Ui.Scroll(listPanel, 395) : listPanel;
                foreach (var id in agents)
                {
                    var row = Ui.Row(list, 39, 6);
                    PortraitThumb(row, id, 35, null);
                    Ui.Size(Ui.Button(row, FootballPlayerLabel(id), () => { selected = id; w.Rebuild(); }, 17,
                        Ui.SelectedButton(id == selected)), 0, 37, 1);
                }
                if (selected == null)
                {
                    Line(list, GameText.Translate(signed ? "暂无签约球员" : "暂无可签约球员"), 17, Ui.Dim);
                    return;
                }
                var profile = Ui.Size(Ui.FlatPanel(columns, "球员能力", Ui.FlatWell).rectTransform, 0, 420, 1.1f);
                Ui.VList(profile, 8, 12);
                var label = Ui.Row(profile, 61, 10);
                PortraitThumb(label, selected, 54, null);
                Ui.Size(Ui.Label(label, FootballPlayerLabel(selected), 23), 0, 56, 1);
                var ability = FootballPlayerProfile.For(selected);
                FootballAbilityRadar.Add(profile, ability);
                Line(profile, GameText.Format("守门 {0}", ability.Keeping), 17);
                Ui.Size(Ui.Button(profile, GameText.Translate(signed ? "解除签约" : "签约入队"), () =>
                {
                    if (signed ? S.ReleaseFootballPlayer(selected) : S.SignFootballPlayer(selected)) { parent.Rebuild(); w.Rebuild(); }
                }, 18, signed ? Ui.ButtonBg : Ui.ButtonHot, signed || S.MyFootballClub.Players.Length < GameSession.FootballRosterLimit), -1, 43);
            }, scrollContent: false);
        }

        private void BuildFootballHomeSchedule(Window w, PlayerFootballClub club, Action showMerchandise)
        {
            var home = S.City.GetPlace(club.HomeVenue);
            var columns = Ui.Row(w.Content, 466, 12);
            var feature = LeagueColumn(columns, "主场", true, innerTab: true);
            Line(feature, LocalizedPlaceTitle(home), 24, Ui.Accent);
            Line(feature, GameText.Format("每场场租 {0} · 容纳 {1} 人",
                GameText.Amount(Money.FromYuan(S.FootballVenueRent(home.Id))), S.FootballVenueCapacity(home.Id)), 18);
            var booking = club.Booking;
            if (booking != null)
            {
                Line(feature, GameText.Format("{0} 主场迎战 {1}", ClubTime(booking.Starts),
                    GameText.Translate(FootballClubs.Find(booking.Rival)?.Name)), 20);
                var state = S.PrepareFootball(clubHome: true);
                if (state.DelegateBlocker != null) Line(feature, GameText.Translate(state.DelegateBlocker), 17, Ui.Dim);
                if (S.CurrentPlace != home)
                    Ui.Size(Ui.Button(feature, GameText.Translate("前往主场"), () =>
                    { if (S.BeginCityTravel(home.Id)) CloseAllWindows(); }, 17), -1, 43);
                Ui.Size(Ui.Button(feature, GameText.Translate("赛前阵容"),
                    () => OpenFootballPreparation(clubHome: true), 19, Ui.ButtonHot), -1, 44);
                Ui.Size(Ui.Button(feature, GameText.Translate("取消预约"), () =>
                { S.CancelFootballHomeMatch(); w.Rebuild(); }, 16), -1, 36);

                var stall = LeagueColumn(columns, "球场摊位备货", true, innerTab: true);
                for (int i = 0; i < FootballMerchandise.All.Count; i++)
                {
                    int product = i;
                    var good = FootballMerchandise.All[i];
                    int stock = S.FootballMerchandiseCount(good.Product.Id), reserved = booking.StallStock[i];
                    Line(stall, GameText.Format("{0} · 后仓 {1} 件 · 带 {2} 件", GameText.Translate(good.Product.Name), stock, reserved), 17);
                    var row = Ui.Row(stall, 35, 6);
                    foreach (int units in new[] { -5, -1, 1, 5 })
                        Ui.Size(Ui.Button(row, units > 0 ? "+" + units : units.ToString(), () =>
                        {
                            if (S.SetFootballStallStock(product, Math.Clamp(reserved + units, 0, stock))) w.Rebuild();
                        }, 16, Ui.ButtonBg, units < 0 ? reserved > 0 : reserved < stock), 0, 34, 1);
                }
                Ui.Size(Ui.Button(stall, GameText.Translate("制作周边"), showMerchandise), -1, 39);
            }
            else
            {
                Ui.Size(Ui.Button(feature, GameText.Translate("预约主场赛"), () => OpenFootballHomeBooking(w), 19, Ui.ButtonHot), -1, 45);
                var recent = LeagueColumn(columns, "最近主场赛", true, innerTab: true);
                foreach (var report in club.Reports.Where(report => !report.League).Reverse().Take(5))
                    Ui.Size(Ui.Button(recent, ClubResultTitle(report), () => OpenFootballClubReport(report, fromClub: true), 17), -1, 44);
                if (!club.Reports.Any(report => !report.League)) Line(recent, GameText.Translate("暂无主场赛记录"), 17, Ui.Dim);
            }
        }

        private void OpenFootballHomeBooking(Window parent)
        {
            int rival = Math.Max(1, FootballClubs.All.FirstOrDefault(club => club.HomeVenue == S.MyFootballClub.HomeVenue)?.Team ?? 1);
            int day = 0, hour = Math.Clamp((S.Clock.MinuteOfDay + 59) / 60, 7, 21);
            bool now = false;
            OpenWindow("预约主场赛", 800, 545, w =>
            {
                var home = S.City.GetPlace(S.MyFootballClub.HomeVenue);
                Line(w.Content, LocalizedPlaceTitle(home), 23, Ui.Accent);
                Ui.Size(Ui.Choice(w.Content, FootballClubs.All.Select(club => GameText.Translate(club.Name)), rival - 1,
                    i => { rival = i + 1; w.Rebuild(); }), -1, 42);
                Ui.Size(Ui.Choice(w.Content, Enumerable.Range(0, 8).Select(offset => S.Clock.Today.AddDays(offset).ToString()), day,
                    offset => { day = offset; now = false; w.Rebuild(); }), -1, 40);
                var times = Ui.Row(w.Content, 42, 8);
                Ui.Size(Ui.Choice(times, Enumerable.Range(7, 15).Select(h => h.ToString("00") + ":00"), hour - 7,
                    i => { hour = 7 + i; now = false; w.Rebuild(); }), 0, 40, 1);
                Ui.Size(Ui.Button(times, GameText.Translate("现在开赛"), () => { now = true; w.Rebuild(); },
                    16, Ui.SelectedButton(now), S.CurrentPlace == home), 150, 40);
                long starts = now ? S.Clock.Now.TotalMinutes : (S.Clock.Today.TotalDays + day) * 1440L + hour * 60;
                string why = S.FootballBookingBlocker(starts);
                Line(w.Content, ClubTime(starts), 19);
                if (why != null) Line(w.Content, GameText.Translate(why), 17, Ui.Warn);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("确认预约"), () =>
                {
                    if (S.BookFootballHomeMatch(rival, starts)) { w.Close(); parent.Rebuild(); }
                }, 19, Ui.ButtonHot, why == null), -1, 44);
            }, fitContent: true);
        }

        private void BuildFootballMerchandise(Window w, ref int destination, Action<int> choose)
        {
            var stores = S.FootballMerchandiseShops.ToArray();
            destination = Math.Clamp(destination, 0, Math.Max(0, stores.Length - 1));
            var shop = stores.Length == 0 ? null : stores[destination];
            if (shop != null)
                Ui.Size(Ui.Choice(w.Content, stores.Select(store => S.ShopTitle(store, GameText.Render)), destination, choose), -1, 44);
            else Line(w.Content, GameText.Translate("开设自营零售店后可调货到店"), 17, Ui.Dim);
            Line(w.Content, GameText.Translate("门店周边使用「足球周边」货架，顾客在收银台付款。"), 16, Ui.Dim);
            for (int i = 0; i < FootballMerchandise.All.Count; i++)
            {
                int index = i;
                var item = FootballMerchandise.All[i];
                string id = item.Product.Id;
                int stock = S.FootballMerchandiseCount(id);
                int price = S.MyFootballClub.StadiumPrices[i];
                int inStore = shop?.Sim.Stock.GoodsCount(id) ?? 0;
                int displayed = shop?.Sim.OnShelfGoods(id) ?? 0;
                var card = Ui.FlatPanel(w.Content, id, Ui.FlatWell).rectTransform;
                Ui.VList(card, 5, 8);
                var names = Ui.Row(card, 34, 8);
                ItemPortrait(names, id, 29);
                Ui.Size(Ui.Label(names, GameText.Translate(item.Product.Name), 20, color: Ui.Accent), 0, 32, 1);
                Ui.Size(Ui.Label(names, GameText.Format("后仓 {0} · 门店库存 {1} · 货架 {2}", stock, inStore, displayed),
                    17, TextAnchor.MiddleRight), 380, 32);
                var row = Ui.Row(card, 37, 6);
                foreach (int count in new[] { 1, 5, 20 })
                    Ui.Size(Ui.Button(row, GameText.Format("做 {0} · {1}", count, GameText.Amount(Money.FromCents(item.UnitCostCents * count))),
                        () => { if (S.ProduceFootballMerchandise(id, count)) w.Rebuild(); }, 16), 0, 36, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("送店 1 件"),
                    () => { if (S.TransferFootballMerchandise(shop.Place.Id, id, 1, true)) w.Rebuild(); },
                    16, Ui.ButtonBg, shop != null && stock > 0), 0, 36, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("送店 5 件"),
                    () => { if (S.TransferFootballMerchandise(shop.Place.Id, id, 5, true)) w.Rebuild(); },
                    16, Ui.ButtonBg, shop != null && stock >= 5), 0, 36, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("门店退回 1 件"),
                    () => { if (S.TransferFootballMerchandise(shop.Place.Id, id, 1, false)) w.Rebuild(); },
                    16, Ui.ButtonBg, inStore > 0), 0, 36, 1);
                var pricing = Ui.Row(card, 34, 6);
                var reference = (int)item.Product.Price.Yuan;
                Ui.Size(Ui.Label(pricing, GameText.Format("球场售价 {0}", GameText.Amount(Money.FromYuan(price))), 16), 0, 32, 1);
                foreach (int adjustment in new[] { -5, 5 })
                {
                    int next = Math.Clamp(price + adjustment, reference / 2, reference * 2);
                    Ui.Size(Ui.Button(pricing, adjustment > 0 ? "+¥5" : "−¥5",
                        () => { if (S.SetFootballStadiumPrice(index, next)) w.Rebuild(); }, 15, Ui.ButtonBg, next != price), 67, 32);
                }
            }
        }

        private void BuildFootballClubLedger(Transform parent, PlayerFootballClub club)
        {
            var columns = Ui.Row(parent, 478, 12);
            var cash = LeagueColumn(columns, "俱乐部账本", true, innerTab: true);
            var entries = S.FootballClubLedger().ToArray();
            var storeSales = entries.Where(entry => entry.ShopId != null && entry.Amount.IsPositive).ToArray();
            long store = storeSales.Sum(entry => entry.Amount.Cents);
            long storeCost = storeSales.Sum(entry => entry.Attribution.UnitCostCents * entry.Attribution.Quantity);
            long clubCash = entries.Where(entry => entry.ShopId == null).Sum(entry => entry.Amount.Cents);
            Line(cash, GameText.Format("俱乐部现金净额 {0}", ClubAmount(clubCash)), 20, clubCash >= 0 ? Ui.Good : Ui.Warn);
            Line(cash, GameText.Format("门店周边实收 {0} · 毛利 {1}", ClubAmount(store), ClubAmount(store - storeCost)), 17);
            var list = entries.Length > 9 ? Ui.Scroll(cash, 330) : cash;
            foreach (var row in entries.Reverse().Take(40))
            {
                var line = Ui.Row(list, 36, 6);
                string title = row.ShopId == null ? GameText.Translate(row.Category) : GameText.Format("门店周边 · {0}", LocalizedPlaceTitle(row.ShopId));
                var product = FootballMerchandise.Get(row.Attribution.ProductId);
                if (product != null)
                    title += " · " + GameText.Translate(product.Product.Name) + " ×" + row.Attribution.Quantity;
                Ui.Size(Ui.Label(line, row.Date.Month + "/" + row.Date.Day + "  " + title, 16), 0, 35, 1);
                Ui.Size(Ui.Label(line, ClubAmount(row.Amount.Cents), 16, TextAnchor.MiddleRight,
                    row.Amount.IsPositive ? Ui.Good : Ui.Warn), 104, 35);
            }
            var results = LeagueColumn(columns, "赛后账", true, innerTab: true);
            if (club.Reports.Length == 0) Line(results, GameText.Translate("暂无比赛记录"), 17, Ui.Dim);
            var history = club.Reports.Length > 8 ? Ui.Scroll(results, 387) : results;
            foreach (var report in club.Reports.Reverse())
                Ui.Size(Ui.Button(history, ClubResultTitle(report), () => OpenFootballClubReport(report, fromClub: true), 17), -1, 40);
        }

        internal void OpenFootballClubReport(ClubMatchReport report, bool fromClub = false)
        {
            OpenWindow("赛后账", 980, 670, w =>
            {
                Line(w.Content, ClubResultTitle(report), 25, Ui.Accent);
                Line(w.Content, GameText.Format("{0} · {1} · {2}", LocalizedPlaceTitle(report.Venue), ClubTime(report.Starts),
                    GameText.Translate(report.Delegated ? "委托比赛" : "亲自比赛")), 17, Ui.Dim);
                if (report.Retired) Line(w.Content, GameText.Translate("提前退赛"), 17, Ui.Warn);
                if (!report.League)
                {
                    Line(w.Content, GameText.Format("现场观众 {0} 人 · 新增球迷 {1} 人", report.Attendance, report.NewFans), 20);
                    foreach (var sale in report.Sales)
                        Line(w.Content, GameText.Format("{0} · 售出 {1}/{2} 件 · 余货 {3} 件 · 实收 {4}",
                            GameText.Translate(FootballMerchandise.Get(sale.ProductId)?.Product.Name), sale.Sold, sale.Allocated,
                            sale.Allocated - sale.Sold, ClubAmount(sale.RevenueCents)), 17);
                    Line(w.Content, GameText.Format("摊位营业额 {0} · 场租 {1} · 出场补贴 {2}",
                        ClubAmount(report.RevenueCents), ClubAmount(report.RentCents), ClubAmount(report.AppearanceCents)), 18);
                    Line(w.Content, GameText.Format("当场现金净额 {0}", ClubAmount(report.CashNetCents)), 18,
                        report.CashNetCents >= 0 ? Ui.Good : Ui.Warn);
                    Line(w.Content, GameText.Format("已售货成本 {0} · 本场经营结余 {1}",
                        ClubAmount(report.CostOfSalesCents), ClubAmount(report.ProfitCents)), 19, report.ProfitCents >= 0 ? Ui.Good : Ui.Warn);
                }
                else
                {
                    Line(w.Content, GameText.Format("第 {0} 年 · 第 {1} 轮 · 本轮 {2} 分 · 当时排名 {3}",
                        report.LeagueYear, report.Number, report.LeaguePoints, report.LeagueRank), 18, Ui.Dim);
                    Line(w.Content, GameText.Format("新增球迷 {0} 人", report.NewFans), 17);
                }
                Line(w.Content, GameText.Translate("首发") + " " + FootballFormations.Title(report.Formation) + "　"
                    + string.Join(" / ", report.Lineup.Select(FootballPlayerLabel)), 16, Ui.Dim);
                var actions = Ui.Row(w.Content, 42, 8);
                if (!fromClub) Ui.Size(Ui.Button(actions, GameText.Translate("俱乐部账本"), () =>
                { w.Close(); ShowFootballClubManagement(3); }, 18), 0, 41, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("确认"), w.Close, 18, Ui.ButtonHot), 0, 41, 1);
            }, fitContent: true);
        }

        private static string ClubResultTitle(ClubMatchReport report) => GameText.Format("{0}  ·  {1} : {2}",
            GameText.Translate(FootballClubs.Find(report.Rival)?.Name ?? "橙队"), report.Goals, report.Conceded);

        private static string ClubTime(long at) => new GameDate((int)(at / 1440)) + " " + $"{at / 60 % 24:00}:{at % 60:00}";
        private static string ClubAmount(long cents) => GameText.Amount(Money.FromCents(cents));
    }
}
