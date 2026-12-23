using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const int UpcomingScheduleLimit = 7;
        private const float UpcomingScheduleWidth = 330f;
        private static readonly Vector2 RightHudRestPosition = new Vector2(-16, -86);
        private RectTransform _upcomingScheduleHud;
        private readonly Button[] _upcomingScheduleRows = new Button[UpcomingScheduleLimit];
        private readonly Text[] _upcomingScheduleTimes = new Text[UpcomingScheduleLimit], _upcomingScheduleTitles = new Text[UpcomingScheduleLimit];
        private CalendarItem[] _upcomingScheduleItems = Array.Empty<CalendarItem>();
        private GameSession _upcomingScheduleSession;
        private long _upcomingScheduleMinute = -1;
        private float _upcomingScheduleRefreshAt;
        private bool _upcomingScheduleDirty = true;

        private void BuildUpcomingScheduleHud(Transform parent)
        {
            _upcomingScheduleHud = Ui.Panel(parent, "UpcomingScheduleHud", Ui.PanelBg).rectTransform;
            _upcomingScheduleHud.anchorMin = _upcomingScheduleHud.anchorMax = new Vector2(1, 1);
            _upcomingScheduleHud.pivot = new Vector2(1, 1);
            _upcomingScheduleHud.anchoredPosition = RightHudRestPosition;
            _upcomingScheduleHud.sizeDelta = new Vector2(UpcomingScheduleWidth, 47 + 43 * UpcomingScheduleLimit);
            var title = Ui.Label(_upcomingScheduleHud, GameText.Translate("接下来的安排"), 18);
            _hudPanelCaptions.Add(title, "接下来的安排");
            title.rectTransform.Anchor(0, 1, .7f, 1, 14, -38, 0, 8);
            var range = Ui.Label(_upcomingScheduleHud, GameText.Translate("未来7天"), 13, TextAnchor.MiddleRight, Ui.Dim);
            _hudPanelCaptions.Add(range, "未来7天");
            range.rectTransform.Anchor(.7f, 1, 1, 1, 0, -38, 14, 8);
            var divider = Ui.Panel(_upcomingScheduleHud, "UpcomingDivider", Ui.Edge);
            divider.raycastTarget = false;
            divider.rectTransform.Anchor(0, 1, 1, 1, 12, -41, 12, 40);
            for (int index = 0; index < UpcomingScheduleLimit; index++)
            {
                int slot = index;
                var button = Ui.Button(_upcomingScheduleHud, "", () => OpenUpcomingScheduleDetail(slot), 16, Color.clear);
                button.name = "UpcomingScheduleRow_" + index;
                var rect = (RectTransform)button.transform;
                rect.Anchor(0, 1, 1, 1, 12, -84 - index * 43, 12, 42 + index * 43);
                button.GetComponent<Image>().sprite = null;
                foreach (var effect in button.GetComponents<Shadow>()) effect.enabled = false;
                var time = Ui.Label(rect, "", 14, TextAnchor.MiddleLeft, Ui.Dim);
                time.rectTransform.Anchor(0, 0, .41f, 1, 2, 0, 4, 0);
                time.verticalOverflow = VerticalWrapMode.Truncate;
                var name = Ui.Label(rect, "", 16);
                name.rectTransform.Anchor(.41f, 0, .96f, 1, 0, 0, 3, 0);
                name.verticalOverflow = VerticalWrapMode.Truncate;
                FitText(name, 13, 16);
                var arrow = Ui.Label(rect, "›", 20, TextAnchor.MiddleRight, Ui.Dim);
                arrow.rectTransform.Anchor(.96f, 0, 1, 1);
                _upcomingScheduleRows[index] = button;
                _upcomingScheduleTimes[index] = time;
                _upcomingScheduleTitles[index] = name;
            }
            _upcomingScheduleHud.gameObject.SetActive(false);
        }

        private void PositionRightHudCards()
        {
            var position = RightHudRestPosition + Vector2.down * HudFunctionOffset;
            var dock = EditingResidence ? _homePlacementPanel : _ctrl.PlacingShop ? _placePanel
                : DockOpen ? _dock : HomeDockOpen ? _homeDock : null;
            if (dock != null)
            {
                position = new Vector2(dock.offsetMin.x - 10, dock.offsetMax.y);
            }
            else if (_shopDockToggle.gameObject.activeSelf || _homeDockToggle.gameObject.activeSelf)
            {
                position.y = -120 - HudFunctionOffset;
            }

            if (_loanReminderHud.gameObject.activeSelf)
            {
                if (_loanReminderHud.anchoredPosition != position)
                    _loanReminderHud.anchoredPosition = position;
                position.y -= _loanReminderHud.rect.height + 8;
            }
            if (_upcomingScheduleHud.anchoredPosition != position)
                _upcomingScheduleHud.anchoredPosition = position;
        }

        private void UpdateUpcomingScheduleHud()
        {
            if (_upcomingScheduleHud == null || S == null) return;
            if (MainMenuOpen || S.IsGameOver || ExpoHudOpen || AnyModalOpen)
            { _upcomingScheduleHud.gameObject.SetActive(false); return; }
            if (_upcomingScheduleSession != S)
            { _upcomingScheduleSession = S; _upcomingScheduleDirty = true; _upcomingScheduleRefreshAt = 0; }
            if (!_upcomingScheduleDirty && _upcomingScheduleMinute / 1440 == S.Clock.Today.TotalDays
                && Time.unscaledTime < _upcomingScheduleRefreshAt
                && !(_upcomingScheduleMinute != S.Clock.Now.TotalMinutes && _upcomingScheduleItems.Any(i => i.Entry.ReferringFriendId != null)))
            { _upcomingScheduleHud.gameObject.SetActive(_upcomingScheduleItems.Length > 0); return; }
            _upcomingScheduleRefreshAt = Time.unscaledTime + 1;
            long now = S.Clock.Now.TotalMinutes;
            if (!_upcomingScheduleDirty && _upcomingScheduleMinute == now)
            { _upcomingScheduleHud.gameObject.SetActive(_upcomingScheduleItems.Length > 0); return; }
            _upcomingScheduleDirty = false; _upcomingScheduleMinute = now;
            int first = S.Clock.Today.TotalDays / 30 * 30;
            long limit = now + 7 * 1440L;
            var items = CalendarMonthItems(first, includeActiveOvernight: true);
            if (limit / 1440 >= first + 30) items.AddRange(CalendarMonthItems(first + 30));
            // One four-day exhibition is one activity in this compact list, not four repeated rows.
            var unique = items.Where(i => !i.Completed && (i.Season == null || i.Season.Joined && i.Entry.Minute / 1440 == Math.Max(now / 1440, i.Round.StartDay))).GroupBy(i => i.Entry.Kind == "brand_expo" ? "expo:" + i.Entry.ExpoId
                : i.Entry.Kind + ":" + i.Entry.Minute + ":" + i.Entry.ActivityId + ":" + i.ContractId + ":" + i.Entry.Text)
                .Select(group => group.OrderBy(i => i.Entry.Minute).First());
            _upcomingScheduleItems = unique.Where(i => UpcomingScheduleEligible(i, now, limit))
                .OrderBy(i => UpcomingScheduleSortAt(i, now)).ThenBy(i => i.Entry.Kind).Take(UpcomingScheduleLimit).ToArray();
            _upcomingScheduleHud.gameObject.SetActive(_upcomingScheduleItems.Length > 0);
            _upcomingScheduleHud.sizeDelta = new Vector2(UpcomingScheduleWidth, 47 + 43 * _upcomingScheduleItems.Length);
            for (int index = 0; index < UpcomingScheduleLimit; index++)
            {
                bool active = index < _upcomingScheduleItems.Length;
                _upcomingScheduleRows[index].gameObject.SetActive(active);
                if (!active) continue;
                var item = _upcomingScheduleItems[index];
                bool soon = item.Entry.HasTime && item.Entry.Minute <= now + 60;
                // A visit with no fixed time needs only a day label. Give its status the spare width.
                float split = item.Entry.ReferringFriendId != null && !item.Entry.HasTime ? .28f : .41f;
                _upcomingScheduleTimes[index].rectTransform.anchorMax = new Vector2(split, 1);
                _upcomingScheduleTitles[index].rectTransform.anchorMin = new Vector2(split, 0);
                _upcomingScheduleTimes[index].font = _upcomingScheduleTitles[index].font = Ui.Font;
                _upcomingScheduleTimes[index].text = UpcomingScheduleTime(item.Entry, now);
                _upcomingScheduleTimes[index].color = soon ? Ui.Accent : Ui.Dim;
                _upcomingScheduleTitles[index].text = GameText.Dialogue(UpcomingScheduleTitle(item));
                _upcomingScheduleTitles[index].color = soon ? Ui.Accent : Ui.TextColor;
            }
        }

        private static long UpcomingScheduleSortAt(CalendarItem item, long now) => !item.Entry.HasTime && item.Entry.Minute / 1440 == now / 1440 ? now : item.Entry.Minute;

        private bool UpcomingScheduleEligible(CalendarItem item, long now, long limit)
        {
            var e = item.Entry;
            if (UpcomingScheduleSortAt(item, now) > limit) return false;
            if (e.VenueSponsorId != null)
                return S.VenueSponsorships.Any(a => a.Id == e.VenueSponsorId && !a.Completed && a.Ends > now);
            if (e.ActivityId != null && S.CityActivities.FirstOrDefault(a => a.Id == e.ActivityId)?.State == CityActivityPhase.Running) return false;
            if (e.Kind == "brand_expo")
            {
                var expo = S.BrandBusiness.Exhibits.FirstOrDefault(x => x.Id == e.ExpoId);
                return expo != null && !expo.Attending && now <= expo.Day * 1440L + 600 && e.Minute <= limit;
            }
            if (e.Kind == GameSession.BarStockInviteKind) return true;
            if (!e.HasTime) return e.Minute / 1440 >= now / 1440;
            return e.Minute >= now || (e.ActivityId != null || e.Kind == "football_club_match") && e.Minute >= now - 60;
        }

        private string UpcomingScheduleTitle(CalendarItem item)
        {
            var e = item.Entry;
            if (e.ReferringFriendId != null && S.UpcomingFriend(e.DestinationId,e.ReferringFriendId) is { } lead)
                return lead.Name + "介绍 · " + (lead.OnShelf == 0 ? ShelfCount(lead) : lead.OverBudget ? "超预算" : "已备好");
            if (e.Kind == "brand_expo") return "展会报到";
            if (e.Kind == "repair") return "师傅上门";
            if (e.VenueSponsorId != null)
                return S.VenueSponsorships.FirstOrDefault(a => a.Id == e.VenueSponsorId)?.Title ?? item.Label;
            if (e.ActivityId != null)
            {
                var activity = S.CityActivities.FirstOrDefault(a => a.Id == e.ActivityId);
                return (activity == null ? null : S.CityActivityService(activity)?.Name) ?? "朋友活动";
            }
            return item.Label;
        }

        private static string UpcomingScheduleTime(ScheduleEntry e, long now)
        {
            if (e.Kind == GameSession.BarStockInviteKind && e.Minute <= now) return GameText.Translate("已到时间");
            var date = new GameDate((int)(e.Minute / 1440));
            long days = date.TotalDays - now / 1440;
            string day = days == 0 ? GameText.Translate("今天") : days == 1 ? GameText.Translate("明天")
                : GameText.Format("{0}月{1}日", date.Month, date.Day);
            if (!e.HasTime) return e.Kind is "race_registration" or "race_invite" ? day + " " + GameText.Translate("全天") : day;
            if (days == 0 && e.Minute < now) return GameText.Translate("已到时间");
            if (days == 0 && e.Minute % 1440 >= 1080) day = GameText.Translate("今晚");
            return day + " " + GameSession.ClockText((int)(e.Minute % 1440));
        }

        private void OpenUpcomingScheduleDetail(int slot)
        {
            if (slot < 0 || slot >= _upcomingScheduleItems.Length) return;
            var item = _upcomingScheduleItems[slot];
            OpenWindow(UpcomingScheduleTitle(item), 620, 610, w =>
            {
                var date = new GameDate((int)(item.Entry.Minute / 1440));
                Line(w.Content, GameText.Format("第{0}年{1}月{2}日", date.Year, date.Month, date.Day), 20, Ui.Accent);
                BuildCalendarDayItem(w.Content, item, w);
                var actions = Ui.Row(w.Content, 42, 10);
                Ui.Size(Ui.Button(actions, GameText.Translate("返回"), w.Close, 18, Ui.ButtonSecondary), -1, 42, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("查看当天日程"), () =>
                {
                    w.Close();
                    OpenCalendar((int)(item.Entry.Minute / GameTimestamp.MinutesPerDay));
                }, 18), -1, 42, 1);
            }, fitContent: true);
        }
    }
}
