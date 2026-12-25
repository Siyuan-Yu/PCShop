using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private GameSession _calendarSession;
        private int _calendarDay;

        private sealed class CalendarItem
        {
            public ScheduleEntry Entry;
            public string Label, ContractId, HistoryBrandId, CompanyTicker;
            public bool Completed;
            public SportSeason Season;
            public LeagueRound Round;
        }

        private void BuildMonthCalendar(Window w)
        {
            int today = S.Clock.Today.TotalDays;
            int first = _calendarDay - _calendarDay % GameDate.DaysPerMonth;
            var monthStart = new GameDate(first);
            var days = CalendarMonthItems(first).ToLookup(i => (int)(i.Entry.Minute / GameTimestamp.MinutesPerDay));
            var navigation = Ui.Row(w.Content, 46, 8);
            Ui.Size(Ui.Label(navigation, GameText.Format("<b>{0}</b>  <size=16>第{1}年</size>", CalendarMonth(monthStart.Month), monthStart.Year), 28), 0, -1, 1)
                .name = "CalendarMonthTitle";
            void Select(int day)
            {
                _calendarDay = day;
                w.ResetScrollOnRebuild = true;
                w.Rebuild();
            }
            Ui.Size(Ui.Button(navigation, "‹", () => Select(first - GameDate.DaysPerMonth), 24, Ui.ButtonBg, first > 0), 40, 38)
                .Tip(GameText.Translate("上个月")).name = "CalendarPreviousMonth";
            Ui.Size(Ui.Button(navigation, GameText.Translate("今天"), () => Select(today), 17), 76, 38).name = "CalendarToday";
            Ui.Size(Ui.Button(navigation, "›", () => Select(first + GameDate.DaysPerMonth), 24), 40, 38)
                .Tip(GameText.Translate("下个月")).name = "CalendarNextMonth";

            const int gap = 4, cellHeight = 62, weekdayHeight = 26;
            int offset = (int)monthStart.Weekday;
            int rows = (offset + GameDate.DaysPerMonth + GameDate.DaysPerWeek - 1) / GameDate.DaysPerWeek;
            int bandsHeight = days.SelectMany(group => group).Count(i => i.Round != null && i.Entry.Minute / 1440 == i.Round.StartDay) * 22;
            var month = Ui.Size(Ui.Rect(w.Content, "CalendarMonthGrid"), -1, weekdayHeight + bandsHeight + rows * (cellHeight + gap));
            Ui.VList(month, gap, 0);
            var weekdays = Ui.Row(month, weekdayHeight, gap);
            foreach (GameWeekday weekday in Enum.GetValues(typeof(GameWeekday)))
                Ui.Size(Ui.Label(weekdays, CalendarWeekday(weekday, true), 18, TextAnchor.MiddleCenter, Ui.Dim), 0, weekdayHeight, 1);
            for (int rowIndex = 0; rowIndex < rows; rowIndex++)
            {
                int monday = first + rowIndex * 7 - offset;
                var league = days[monday].FirstOrDefault(item => item.Season != null);
                if (league != null)
                {
                    var strip = Ui.Size(Ui.Panel(month, "CompetitionWeek", league.Completed ? Ui.FlatWell : Ui.SelectedButton(true)), -1, 18);
                    strip.raycastTarget = false;
                    Ui.Label(strip.transform, GameText.Translate(league.Label) + "　" + GameText.Translate(WeekLabel(league.Round)), 15, TextAnchor.MiddleCenter, Ui.TextColor).rectTransform.Fill();
                }
                var row = Ui.Row(month, cellHeight, gap);
                for (int column = 0; column < GameDate.DaysPerWeek; column++)
                {
                    int number = rowIndex * GameDate.DaysPerWeek + column - offset;
                    if (number < 0 || number >= GameDate.DaysPerMonth)
                    { Ui.Size(Ui.Rect(row, "CalendarEmptyDay"), 0, cellHeight, 1); continue; }
                    int day = first + number;
                    BuildCalendarDateCell(row, new GameDate(day), day == today, days[day].Where(i => i.Season == null).ToArray(), cellHeight, () => Select(day));
                }
            }

            var selected = days[_calendarDay].ToArray();
            var agenda = Ui.FlatPanel(w.Content, "CalendarDayDetails", Ui.FlatWell).rectTransform;
            Ui.VList(agenda, 5, 10);
            var heading = Ui.Row(agenda, 34);
            Ui.Trim(heading, "AgendaDateRule", Ui.FlatCardEdge, 0);
            Ui.Size(Ui.Label(heading, "<b>" + DateLabel(_calendarDay) + "</b>", 20), 0, -1, 1).name = "CalendarSelectedDate";
            if (selected.Length == 0)
                Line(agenda, GameText.Translate("当天暂无安排"), 17, Ui.Dim);
            else
            {
                Ui.Size(Ui.Label(heading, GameText.Format("{0} 项安排", selected.Length), 16, TextAnchor.MiddleRight, Ui.Dim), 110);
                var list = Ui.Scroll(agenda, 590 - bandsHeight - rows * cellHeight);
                list.parent.parent.GetComponent<Image>().color = Color.clear;
                foreach (var item in selected) BuildCalendarDayItem(list, item, w);
            }
            if (_calendarDay == today) BuildScheduledEventFollowUps(w);
            w.LiveConversation = true;
            w.LiveKey = () => S.Clock.Now.TotalMinutes.ToString();
            w.LiveStamp = w.LiveKey();
        }

        private void BuildCalendarDateCell(Transform row, GameDate date, bool today, CalendarItem[] items, int height, Action select)
        {
            bool selected = date.TotalDays == _calendarDay;
            var fill = selected ? Ui.SelectedButton(true) : Ui.FlatBand;
            var button = Ui.Size(Ui.Button(row, "", select, 20, fill), 0, height, 1);
            button.name = "CalendarDay_" + date.TotalDays;
            if (!selected) Ui.FlatBorder(button.image, Ui.FlatCardEdge);
            button.gameObject.AddComponent<RectMask2D>();
            var caption = button.GetComponentInChildren<Text>();
            caption.text = today ? GameText.Format("{0}  今", date.Day) : date.Day.ToString();
            caption.alignment = TextAnchor.MiddleLeft;
            caption.color = today || selected ? Ui.Accent : Ui.TextColor;
            caption.rectTransform.Anchor(0, 1, 1, 1, 8, -31, 8, 4);
            if (items.Length == 0) return;

            var item = items.FirstOrDefault(i => !i.Completed) ?? items[0];
            Color color = CalendarItemColor(item);
            var chip = Ui.Panel(button.transform, "CalendarEvent", Color.Lerp(fill, color, .17f));
            chip.raycastTarget = false;
            chip.rectTransform.Anchor(0, 0, 1, 0, 5, 5, 5, -27);
            string title = GameText.Translate(item.Label);
            var label = Ui.Label(chip.transform, title, 15, TextAnchor.MiddleLeft, color);
            Ui.Artwork(chip.transform,CalendarArtwork(item))?.rectTransform.Anchor(0,.5f,0,.5f,4,-10,-24,-10);
            label.rectTransform.Anchor(0,0,1,1,29,0,3,0);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 15;
            if (items.Length > 1)
                Ui.Label(button.transform, "+" + (items.Length - 1), 14, TextAnchor.MiddleRight, Ui.Dim)
                    .rectTransform.Anchor(0, 1, 1, 1, 8, -31, 8, 4);
            button.Tip(DateLabel(date.TotalDays) + "\n" + string.Join("\n", items.Select(i =>
                CalendarTimeText(i.Entry) + " " + GameText.Render(i.Entry.Text, i.Entry.TextTemplate))));
        }

        private static UiIcon CalendarArtwork(CalendarItem item)
        {
            if (item.Season != null) return item.Season.Sport == LeagueSport.Football ? UiIcon.Football : UiIcon.Racing;
            if (!string.IsNullOrEmpty(item.CompanyTicker)) return UiIcon.Stocks;
            return item.Entry.Kind switch
            {
                "city_activity" or "appointment" or GameSession.BarStockInviteKind => UiIcon.Relations,
                "brand_expo" or "venue_sponsor" => UiIcon.Brand,
                "football_club_match" => UiIcon.Football,
                "race_invite" or "race_registration" => UiIcon.Racing,
                "collector_trial" => UiIcon.Car,
                "repair" or "repairing" => UiIcon.Repair,
                "work" => UiIcon.Employees,
                "wallet_return" or "npc_repayment" => UiIcon.Cash,
                "parcel" => UiIcon.Parcel, "loan" => UiIcon.Loans,
                "friend_shelf" => UiIcon.Shelves, "vacancy" => UiIcon.Agency,
                "friend_quote" => UiIcon.Pricing, "friend_delivery" => UiIcon.Truck,
                "friend_lot" => UiIcon.Wholesale, "cook" => UiIcon.Cooker,
                "kol_live" => UiIcon.Live, "expo_order" => UiIcon.Orders,
                _ => UiIcon.Calendar
            };
        }

        private static string CalendarEntryLabel(ScheduleEntry e)
        {
            switch (e.Kind)
            {
                case "brand_expo": return "品牌展会";
                case "venue_sponsor": return "场所赞助活动";
                case "city_activity": case "appointment": return "朋友邀约";
                case "work": return "打工班次";
                case "wallet_return": return "归还钱包";
                case GameSession.BarStockInviteKind: return "酒吧邀约";
                case "repair": case "repairing": return "上门维修";
                case "parcel": return "快递到货";
                case "loan": return "贷款到期";
                case "npc_repayment": return "借款回收";
                case "friend_shelf": return "熟客想看货";
                case "vacancy": return "铺面交房日";
                case "friend_quote": return "回复报价";
                case "friend_delivery": return "订单交付";
                case "friend_lot": return "档口留货";
                case "race_invite": return "赛车邀约";
                case "race_registration": return "赛车比赛";
                case "collector_trial": return "收藏车试驾";
                case "cook": return "饭菜做好";
                case "kol_live": return "品牌直播";
                case "expo_order": return "采购单截止";
                default: return "我的安排";
            }
        }

        private static Color CalendarItemColor(CalendarItem item) => item.Completed ? Ui.Dim
            : item.Entry.Kind == "brand_expo" || item.Entry.Kind == "expo_order" ? Ui.Accent
            : item.Entry.Kind == "kol_live" ? Ui.InfoInk : item.Entry.Kind == "loan" ? Ui.FlatDown : Ui.Good;

        private static string CalendarTimeText(ScheduleEntry entry) => !entry.HasTime ? GameText.Translate("全天")
            : entry.TimeTemplate == null ? entry.TimeText : GameText.Render(entry.TimeText, entry.TimeTemplate);

        private List<CalendarItem> CalendarMonthItems(int first, bool includeActiveOvernight = false)
        {
            long start = first * 1440L, until = (first + 30L) * 1440;
            var activities = S.CityActivities.Where(a => a.ScheduledStart >= start && a.ScheduledStart < until).ToDictionary(a => a.Id);
            var items = S.Schedule().Where(e => e.Minute >= start && e.Minute < until
                || includeActiveOvernight && e.Kind == GameSession.BarStockInviteKind && e.Minute < start)
                .Select(e => new CalendarItem
                {
                    Entry = e,
                    Completed = e.VenueSponsorId != null && S.VenueSponsorships.Any(a => a.Id == e.VenueSponsorId && a.Completed),
                    Label = e.ActivityId != null && activities.TryGetValue(e.ActivityId, out var activity)
                        ? S.CityActivityService(activity)?.Name ?? CalendarEntryLabel(e) : CalendarEntryLabel(e)
                }).ToList();
            items.AddRange(S.MissedBarStockInvites(first, first + GameDate.DaysPerMonth)
                .Select(entry => new CalendarItem { Entry = entry, Label = CalendarEntryLabel(entry), Completed = true }));
            if (S.MyFootballClub?.Booking is ClubHomeMatch match && match.Starts >= start && match.Starts < until)
                items.Add(new CalendarItem
                {
                    Label = "主场友谊赛",
                    Completed = S.Clock.Now.TotalMinutes > match.Starts + 60,
                    Entry = new ScheduleEntry
                    {
                        Kind = "football_club_match", Minute = match.Starts,
                        TimeText = GameSession.ClockText((int)(match.Starts % 1440)), DestinationId = match.Venue,
                        Text = GameText.Format("{0} 对 {1} · {2}", S.MyFootballClub.Name,
                            GameText.Translate(FootballClubs.Find(match.Rival)?.Name), LocalizedPlaceTitle(match.Venue))
                    }
                });
            var month = new GameDate(first);
            foreach (var company in S.GovernanceCompanies.Where(g => S.CompanyCanMeet(g) && S.CompanyRoleOf(g) != CompanyRole.None
                && S.ShareholderRatio(g, GameSession.PlayerShareholderId) >= GameSession.CompanyMeetingThreshold))
            {
                var day = S.CompanyAnnualMeetingDate(company, month.Year);
                bool closed = company.LastMeetingYear >= month.Year;
                foreach (int lead in new[] { 15, 3, 0 })
                {
                    var date = day.AddDays(-lead);
                    if (date.TotalDays < first || date.TotalDays >= first + GameDate.DaysPerMonth) continue;
                    string label = GameText.Translate(lead == 0 ? "年度大会" : "年度大会提醒");
                    items.Add(new CalendarItem
                    {
                        Entry = new ScheduleEntry { Minute = date.TotalDays * 1440L + (lead == 0 ? 540 : 0), Kind = "company_meeting",
                            HasTime = lead == 0, TimeText = "09:00",
                            Text = GameText.Format("{0} · {1} · {2} 09:00", LocalizedGovernanceName(company.Ticker), label, day) },
                        Label = label, Completed = closed || lead > 0 && date < S.Clock.Today, CompanyTicker = company.Ticker
                    });
                }
            }
            foreach (var activity in activities.Values.Where(a => !a.Active))
            {
                string label = S.CityActivityService(activity)?.Name ?? "活动";
                var entry = new ScheduleEntry { Minute = activity.ScheduledStart, TimeText = GameSession.ClockText((int)(activity.ScheduledStart % 1440)),
                    ActivityId = activity.Id, Kind = "city_activity", Text = label + " · "
                        + (S.City.HasPlace(activity.VenueId) ? S.City.GetPlace(activity.VenueId).Name : "场所失效")
                        + " · " + GameSession.CityPhaseText(activity.State) };
                items.Add(new CalendarItem { Entry = entry, Label = label, Completed = true });
            }
            var brandState = S.BrandBusiness;
            foreach (var e in brandState.Exhibits.Where(e => e.Format == 2))
            for (int offset = 0; offset < 4; offset++)
            {
                int day = e.Day + offset;
                if (day < first || day >= first + 30 || items.Any(i => i.Entry.ExpoId == e.Id && i.Entry.Minute / 1440 == day)) continue;
                bool done = e.Finished || e.Missed || day < S.Clock.Today.TotalDays;
                var entry = new ScheduleEntry { Minute = day * 1440L + 540, ExpoId = e.Id, Kind = "brand_expo", TimeText = "09:00—17:00",
                    Text = (brandState.Brands.FirstOrDefault(b => b.Id == e.BrandId)?.Name ?? "品牌") + " · 云帆会展中心 · 第" + (offset + 1) + "/4天"
                        + (e.Missed ? " · 未完成" : e.Finished ? " · 已闭展" : "") };
                items.Add(new CalendarItem { Entry = entry, Label = "展会 · " + (offset + 1) + "/4天", Completed = done });
            }
            foreach (var order in brandState.Orders.Where(o => o.Due >= first && o.Due < first + 30))
                items.Add(new CalendarItem { Entry = new ScheduleEntry { Minute = order.Due * 1440L, HasTime = false, Kind = "expo_order",
                    ExpoId = order.Source == "expo" && order.Id.EndsWith(":lead", StringComparison.Ordinal) ? order.Id.Substring(0, order.Id.Length - 5) : null,
                    Text = S.BrandProductName(order.ProductId) + " ×" + order.Count + " · " + (order.Done ? "已交付" : order.Failed ? "已逾期" : "交货截止日") },
                    Label = "订单交付", Completed = order.Done || order.Failed });
            var streaming = S.KolStreaming;
            foreach (var session in streaming.Sessions.Where(s => s.BrandId != null && s.StartedAt < until && s.EndsAt > start && s.LiveMinutes > 0))
                AddCalendarBroadcast(items, first, session.StartedAt, session.EndsAt, session.PersonId, session.BrandId,
                    brandState.Brands.FirstOrDefault(b => b.Id == session.BrandId)?.Name ?? "品牌",
                    session.ContractId, session.Settled ? "已结束" : "直播中", session.Settled);
            foreach (var contract in streaming.Contracts.Where(c => !c.Ended && c.Enabled && c.BrandId != null))
            {
                long cursor = Math.Max(start - 1440, S.Clock.Today.TotalDays * 1440L - 1440);
                for (int count = 0; count < 31; count++)
                {
                    long at = S.KolNextSpecialStart(contract, cursor);
                    if (at < 0 || at >= until) break;
                    int day = (int)(at / 1440);
                    bool expo = brandState.Exhibits.Any(e => !e.Missed && !e.Finished && day >= e.Day && day < e.Day + 4 && e.KolIds.Contains(contract.PersonId));
                    bool recorded = streaming.Sessions.Any(s => s.ContractId == contract.Id && s.ScheduledDay == day);
                    long end = at + (contract.EndMinute - contract.StartMinute + 1440) % 1440;
                    if (!expo && !recorded && end > S.Clock.Now.TotalMinutes)
                        AddCalendarBroadcast(items, first, at, end, contract.PersonId, contract.BrandId,
                            brandState.Brands.FirstOrDefault(b => b.Id == contract.BrandId)?.Name ?? "品牌", contract.Id, "计划直播", false);
                    cursor = at + 1;
                }
            }
            foreach (LeagueSport sport in Enum.GetValues(typeof(LeagueSport)))
            {
                if (sport == LeagueSport.Football && !S.FootballUnlocked) continue;
                var season = S.Season(sport, new GameDate(first).Year);
                foreach (var round in season.Rounds.Where(r => r.StartDay >= first && r.EndDay < first + 30 && S.City.HasPlace(r.Venue)))
                for (int day = round.StartDay; day <= round.EndDay; day++)
                {
                    var entry = new ScheduleEntry { Minute = day * 1440L, Kind = "league", HasTime = false, DestinationId = round.Venue,
                        Text = season.Preview(round) + " · " + S.City.GetPlace(round.Venue).Name + " · " + S.LeagueHours(round)
                            + (round.Complete ? " · " + season.Result(round) : "") };
                    items.Add(new CalendarItem { Entry = entry, Season = season, Round = round, Completed = round.Complete,
                        Label = (season.Football ? "足球联赛" : "赛车锦标赛") + (round.Complete ? " ✓" : "") });
                }
            }
            return items.OrderBy(i => i.Entry.Minute).ThenBy(i => i.Entry.Kind).ToList();
        }

        private void AddCalendarBroadcast(List<CalendarItem> items, int first, long start, long end, string person, string brand, string brandName, string contract, string status, bool completed)
        {
            long at = Math.Max(start, first * 1440L), until = Math.Min(end, (first + 30L) * 1440);
            while (at < until)
            {
                long partEnd = Math.Min(until, (at / 1440 + 1) * 1440);
                string time = KolTime((int)(at % 1440)) + "—" + (partEnd % 1440 == 0 ? "24:00" : KolTime((int)(partEnd % 1440)));
                items.Add(new CalendarItem { ContractId = completed ? null : contract, HistoryBrandId = completed ? brand : null,
                    Completed = completed, Label = "品牌直播", Entry = new ScheduleEntry { Minute = at, Kind = "kol_live", TimeText = time,
                        Text = S.CityPerson(person).Name + " · " + brandName
                            + " · " + status + (at > start ? "（跨日继续）" : "") } });
                at = partEnd;
            }
        }

        private void BuildCalendarDayItem(Transform list, CalendarItem item, Window w)
        {
            var e = item.Entry;
            var card = BrandCard(list, "");
            if (FriendScheduleRow(card, e)) return;
            var summary = Ui.Row(card, -1, 10);
            var layout = summary.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childForceExpandHeight = false;
            Ui.Size(Ui.Artwork(summary,CalendarArtwork(item)),28,28);
            Ui.Size(Ui.Label(summary, e.Kind == "wallet_return" ? GameText.Translate("待办") : CalendarTimeText(e),
                16, TextAnchor.UpperLeft, CalendarItemColor(item)), e.TimeTemplate != null ? 170 : 116, e.TimeTemplate != null ? 42 : 23);
            Ui.Size(Para(summary, GameText.Render(e.Text, e.TextTemplate), 17, item.Completed ? Ui.Dim : Ui.TextColor), 0, -1, 1);
            RectTransform actions = null;
            RectTransform Actions() => actions ??= Ui.Row(card, 40, 8);
            void ActionButton(string title, Action click, Color? color = null) =>
                Ui.Size(Ui.Button(Actions(), GameText.Translate(title), click, 16, color), 160, 36);
            if (item.Season != null) ActionButton("赛历与积分", () => OpenLeague(item.Season.Sport, item.Season.Year));
            if (e.Kind == "football_club_match") ActionButton("查看主场安排", OpenFootballClubManagement);
            if (item.CompanyTicker != null) ActionButton("查看公司大会", () => OpenCompanyGovernance(item.CompanyTicker, page: 2));
            if (e.ActivityId != null)
            {
                string id = e.ActivityId;
                ActionButton("查看活动详情", () => OpenCityActivityDetail(id));
                if (!item.Completed) ScheduleActivityGoButton(Actions(), id);
            }
            if (e.VenueSponsorId != null && S.VenueSponsorships.FirstOrDefault(a => a.Id == e.VenueSponsorId) is VenueSponsorship sponsor)
            {
                ActionButton(sponsor.Completed ? "查看活动结算" : "查看活动详情", () => OpenVenueSponsorReport(sponsor.Id));
                if (!sponsor.Completed && S.City.HasPlace(sponsor.VenueId))
                    ActionButton(VenueSponsorGoLabel(sponsor), () => GoToVenueSponsor(sponsor), Ui.ButtonHot);
            }
            if (e.ExpoId != null)
            {
                string id = e.ExpoId;
                var expo = S.BrandBusiness.Exhibits.FirstOrDefault(x => x.Id == id);
                bool closed = expo?.Finished == true || expo?.Missed == true;
                if (e.Kind == "expo_order") ActionButton("查看本届采购订单", () => OpenExpoOrders(id));
                else if (closed) ActionButton("查看本届结算", () => OpenExpoSettlement(id));
                else ActionButton("查看参展安排", () => OpenBookedExpo(id));
                if (!item.Completed) ExpoTravelButton(Actions());
            }
            if (item.ContractId != null && S.KolAmbassadorAccessBlocker == null)
                ActionButton("查看代言与直播安排", () =>
                { _selectedKolContract = item.ContractId; _brandTab = BrandKolTab; _kolPage = "我的代言人"; OpenBrandBusiness(); });
            if (item.HistoryBrandId != null && S.KolAmbassadorAccessBlocker == null)
                ActionButton("查看品牌专场记录", () =>
                { _brandId = item.HistoryBrandId; _brandTab = BrandKolTab; _kolPage = "专场记录"; OpenBrandBusiness(); });
            if (e.Kind == "parcel" || e.Kind == "cook" || e.Kind == "repair" || e.Kind == "repairing")
                ActionButton("前往住处", () => { CloseAllWindows(); _ctrl.GoToPlace(S.Home); }, Ui.ButtonHot);
            if (e.Kind == "work" && S.WorkPlace != null)
                ActionButton("前往打工地点", () => { CloseAllWindows(); _ctrl.GoToPlace(S.WorkPlace); }, Ui.ButtonHot);
            if (e.Kind == "loan") ActionButton("查看贷款", () => OpenLoansApp(showRecords: true));
            if (e.Kind == "wallet_return" && S.WalletReturnStation is Place station)
            {
                bool atStation = S.CurrentPlace == station;
                ActionButton(atStation ? "查看站内交接" : "前往地铁站", OpenWalletReturnDestination,
                    atStation ? Ui.ButtonBg : Ui.ButtonHot);
            }
            else if (e.Kind == GameSession.BarStockInviteKind && !item.Completed && S.City.HasPlace(e.DestinationId))
            {
                var bar = S.City.GetPlace(e.DestinationId);
                ActionButton(S.CurrentPlace == bar ? BarInviteActionLabel : "前往酒吧", () => OpenBarStockInviteDestination(bar), Ui.ButtonHot);
            }
            else if (e.Kind == "vacancy" && S.City.HasPlace(e.DestinationId) && S.AgencyFor(S.City.GetPlace(e.DestinationId)) is { } agency)
            {
                var step = QuestPlaceAction("去看铺面", agency);
                ActionButton(step.label, () =>
                {
                    _agencySelectedId = e.DestinationId;
                    _agencyResidential = _agencyMyProperties = _agencyPurchaseSelected = false;
                    CloseAllWindows();
                    step.action();
                }, Ui.ButtonHot);
            }
            else if (e.Kind is "friend_quote" or "friend_delivery" or "friend_lot" or "friend_shelf" && S.City.HasPlace(e.DestinationId))
            {
                var place = S.City.GetPlace(e.DestinationId);
                bool stock = e.Kind == "friend_lot";
                bool here = S.CurrentPlace == place;
                ActionButton(stock ? here ? "拆箱验货" : "前往市场" : here ? e.Kind == "friend_shelf" ? "查看库存" : "打开订单" : "前往门店", () =>
                {
                    if (stock && e.Minute / 1440 > S.Clock.Today.TotalDays) { Toast("还没到留货当天。"); return; }
                    if (stock && here && !S.IsPlaceOpen(place)) { Toast("档口还没开门。"); return; }
                    CloseAllWindows();
                    if (!here) _ctrl.GoToPlace(place);
                    else if (stock) OpenStreetTrade();
                    else { OpenDock(); SelectTab(e.Kind == "friend_shelf" ? ShopTab.Stock : ShopTab.Orders); }
                }, Ui.ButtonHot);
            }
            else if (!item.Completed && e.DestinationId != null && S.City.HasPlace(e.DestinationId))
                ActionButton("前往赛场", () =>
                {
                    if ((e.Kind == "race_invite" || e.Kind == "race_registration") && e.Minute / 1440 > S.Clock.Today.TotalDays)
                    {
                        Toast("比赛还早，等到比赛当天再出发。");
                        return;
                    }
                    var place = S.City.GetPlace(e.DestinationId);
                    CloseAllWindows();
                    _ctrl.GoToPlace(place);
                }, Ui.ButtonHot);
            if (e.Kind == "repair")
            {
                var visit = S.HomeVisits.FirstOrDefault(v => v.StartMinute == e.Minute && !v.Working);
                if (visit != null) ActionButton("取消预约…", () => ConfirmCancelRepair(w, visit), Ui.ButtonSecondary);
            }
        }

        private string BarInviteActionLabel => _ctrl.BarPlayerSeated ? "查看在场的人" : "去吧台坐下";

        private void OpenBarStockInviteDestination(Place bar)
        {
            if (S.CurrentPlace != bar)
            {
                CloseAllWindows();
                _ctrl.GoToPlace(bar);
                return;
            }
            if (!S.BarInviteInProgress)
            {
                Toast(GameText.Format("约定日 {0}，到吧台坐下和邻座认识一下。", GameText.Render(null, S.BarStockInviteHoursCopy)));
                return;
            }
            CloseAllWindows();
            RequireBarSeat();
        }
    }
}
