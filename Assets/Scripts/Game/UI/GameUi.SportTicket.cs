using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static void SportBackdrop(Window w, Texture frame)
        {
            if (frame == null || w.Root.Find("VenueBackdrop") != null) return;
            var background = Ui.Rect(w.Root, "VenueBackdrop").Fill();
            background.SetAsFirstSibling();
            var image = background.gameObject.AddComponent<RawImage>();
            image.texture = frame;
            image.raycastTarget = false;
        }

        private static RenderTexture CopySportFrame(RenderTexture source)
        {
            if (source == null || !source.IsCreated()) return null;
            var copy = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, copy);
            return copy;
        }

        private void ShowSportReceipt(GameSession session, CityActivity activity, RenderTexture frame, string headline, string tally)
        {
            if (S != session || session.IsGameOver || !_openCityActivitySettlements.Add(activity.Id))
            {
                if (frame != null) RenderTexture.ReleaseTemporary(frame);
                return;
            }
            bool ring = GameSession.RideAt(activity) == AmusementRide.RingToss;
            var place = session.City.GetPlace(activity.VenueId);
            CloseActivityVenueMenu(activity);
            OpenWindow(ring ? "投圈结束" : "练习结算", 565, 435, w =>
            {
                SportBackdrop(w, frame);
                DockSportPanel(w, 565, ring ? 380 : 365);
                Line(w.Content, place.Name + " · " + session.CityActivityService(activity).Name, 19, Ui.Dim);
                if (ring && !string.IsNullOrWhiteSpace(activity.EventSettlementNote))
                    Para(w.Content, activity.EventSettlementNote.Trim(), 18, Ui.Good);
                else
                {
                    Line(w.Content, headline, 32);
                    if (!string.IsNullOrEmpty(tally)) Line(w.Content, tally, 20);
                }
                Line(w.Content, $"计入 {Math.Max(0, activity.ActualEnd - activity.ActualStart)} 游戏分钟", 19);
                Line(w.Content, "本次实付  " + PCShopSell.Core.Common.Money.FromCents(activity.EntryCostCents), 18, Ui.Dim);
                var buttons = Ui.Row(w.Content, 54, 8);
                Ui.Size(Ui.Button(buttons, GameText.Translate("结算详情"), () =>
                {
                    w.Close();
                    OpenCityActivitySettlement(activity.Id);
                }, 18), 140, 50);
                bool storyContinues = session.PendingCommunityActivityClue(activity.Id) >= 0;
                bool canSayGoodbye = !storyContinues && HasActivityFarewell(activity);
                if (canSayGoodbye)
                    Ui.FitButtonWidth(Ui.Button(buttons, GameText.Translate("和同行者道别"), () =>
                    {
                        w.Close();
                        OpenActivityFarewell(activity);
                    }, 18, Ui.ButtonHot), 50);
                Ui.Size(Ui.Button(buttons, GameText.Translate(storyContinues ? "询问线索" : "继续游戏"), () =>
                {
                    w.Close();
                    if (storyContinues) OpenActivityFarewell(activity);
                }, 20, canSayGoodbye ? Ui.ButtonBg : Ui.ButtonHot), 0, 50, 1);
            }, closable: false, scrollContent: false, onClosed: () =>
            {
                _openCityActivitySettlements.Remove(activity.Id);
                if (frame != null) RenderTexture.ReleaseTemporary(frame);
            });
        }

        private static void DockSportPanel(Window w, float width, float height, bool centered = false)
        {
            var panel = (RectTransform)w.Fitter.transform;
            panel.pivot = centered ? Vector2.one * .5f : new Vector2(1, .5f);
            panel.anchorMin = panel.anchorMax = panel.pivot;
            panel.sizeDelta = new Vector2(width, height);
            panel.anchoredPosition = centered ? Vector2.zero : new Vector2(-16, 0);
            w.Fitter.Fit();
        }

        private void OpenPracticeTicket(Place place, string activityId, bool ring = false)
        {
            var session = S;
            bool football = place.Id == CityLifeCatalog.PenaltyVenueId;
            int selected = 0;
            int ringChoice = 0;
            bool showPeople = !ring && place.Id == GameSession.VenueSponsorGuidePlaceId && S.VenueSponsorGuideStep == SponsorGuideStep.Talk;
            var sponsor = new VenueSponsorView();
            var frame = _ctrl.PhotographSportVenue(place, ring);
            OpenWindow(ring ? "投圈摊" : place.Name, 710, 680, w =>
            {
                SportBackdrop(w, frame);
                bool here = session.CurrentPlace == place;
                var booking = here ? session.PendingVenueActivity(place, activityId) : null;
                if (ring ? GameSession.RideAt(booking) != AmusementRide.RingToss : !GameSession.IsVenueSport(booking)) booking = null;
                bool special = !ring && (session.OnsiteActivityAt(place, activityId) ?? session.OnsiteActivityAt(place)) != null;
                bool wide = special || sponsor.Page != VenueSponsorPage.Services || showPeople;
                DockSportPanel(w, wide ? 1060 : 710, wide ? 660 : ring ? 370 : football ? 405 : 580, wide);
                if (!ring) BuildVenueSponsorHeader(w, place, sponsor);
                if (!ring && BuildVenueSponsorPage(w, place, sponsor, w.Content)) return;
                if (!ring && BuildOnsiteAppointment(w, place, activityId)) return;
                if (showPeople)
                {
                    BuildRosterFrame(w, place, 449, rosterWidth: 480);
                    Ui.Size(Ui.Button(w.Content, "返回练习场次", () => { showPeople = false; w.Rebuild(); }), -1, 48);
                    return;
                }
                if (_venueWalkInOrder?.Window == w)
                {
                    DockSportPanel(w, 850, 680);
                    BuildVenueWalkIn(w, w.Content);
                    return;
                }
                if (!ring && place.Id == GameSession.LifeFitnessPlace && booking == null)
                {
                    Line(w.Content, GameText.Translate("林荫里健身场"), 24);
                    if (here && session.LifeGymReady) BuildLifeGymTraining(w);
                    Ui.Size(Ui.Button(w.Content, "在场人物", () => { showPeople = true; w.Rebuild(); }, 17), -1, 42);
                    if (!here) Ui.Size(Ui.Button(w.Content, "前往健身场", () => { CloseAllWindows(); _ctrl.GoToPlace(place); }, 18), -1, 42);
                    return;
                }
                var all = ring ? new[] { CityLifeCatalog.Activity("garden_ringtoss") }
                    : booking != null ? new[] { session.CityActivityService(booking) } : CityLifeCatalog.SportPasses(place.Id);
                if (all.Length == 0) return;
                var tabs = Ui.Row(w.Content, 48, 8);
                Ui.Size(Ui.Label(tabs, ring ? "投圈摊" : booking != null || football ? all[0].Name : place.Business == "venue_golf" ? "发球席" : "自由投篮", 26), 0, 46, 1);
                if (!ring && booking == null && place.Id == CityLifeCatalog.FiveAsideVenueId)
                    Ui.Size(Ui.Button(tabs, "五人制足球", () => OpenFiveAsideRegistration(place), 19, Ui.ButtonHot, session.FootballUnlocked), 158, 44).name = "CommunityFiveAside";
                if (!ring)
                    Ui.Size(Ui.Button(tabs, "在场人物", () => { showPeople = true; w.Rebuild(); }, 17), 118, 44);
                var options = all;
                selected = Mathf.Clamp(selected, 0, options.Length - 1);
                var definition = options[selected];
                int choice = ring ? booking?.ServiceConfirmed == true ? booking.ServiceChoice : ringChoice : 0;
                bool duel = definition.Id == CityLifeCatalog.FootballPenaltyId;
                string unit = place.Business == "venue_golf" ? "杆" : "次";
                string verb = ring ? "投圈" : duel ? "比赛" : unit == "杆" ? "练习" : "投篮";
                if (ring)
                {
                    Line(w.Content, GameText.Format("选择每人圈数 · {0} 分钟", booking?.Duration ?? definition.Minutes), 21);
                    var passes = Ui.Row(w.Content, 47, 6);
                    for (int i = 0; i < definition.ServiceCount; i++)
                    {
                        int index = i;
                        string passLabel = GameText.Format("{0} 圈 · {1}", (i + 1) * GameSession.RingsPerTurn, session.VenuePlayerPrice(definition, i));
                        Ui.Size(Ui.Button(passes, passLabel, () => { ringChoice = index; w.Rebuild(); }, 17,
                            choice == i ? Ui.SelectionSurface : Ui.ButtonBg, booking?.ServiceConfirmed != true), 0, 44, 1);
                    }
                }
                else
                {
                    if (!duel) Line(w.Content, "选择练习场次", 21);
                    for (int i = 0; i < options.Length; i++)
                    {
                        int index = i;
                        var option = options[i];
                        int minutes = booking?.Duration ?? option.Minutes;
                        string duration = minutes % 60 == 0 ? minutes / 60 + " 小时" : minutes + " 分钟";
                        string fare = booking?.EntryPaid == true ? "已支付" : session.CityActivityEntryPrice(option, 0, booking).ToString();
                        var row = Ui.Button(w.Content, "", () => { selected = index; w.Rebuild(); }, 18,
                            i == selected ? Ui.SelectionSurface : Ui.FlatWell);
                        Ui.Size(row, -1, 56).name = "SportPass_" + option.Id;
                        var card = row.transform;
                        Ui.Label(card, duel ? $"{CityLifeCatalog.FootballDuelSeconds} 秒" : CityLifeCatalog.ManualPlayAttempts(minutes) + " " + unit, 22)
                            .rectTransform.Anchor(.035f, 0, .23f, 1);
                        Ui.Label(card, (duel ? "踢满计时 " : "用完计时 ") + duration, 17, color: Ui.Dim).rectTransform.Anchor(.25f, 0, .70f, 1);
                        Ui.Label(card, fare, 21, TextAnchor.MiddleRight).rectTransform.Anchor(.70f, 0, .97f, 1);
                    }
                }
                var party = ring ? session.GardenParty : Array.Empty<string>();
                bool walkIn = here && booking == null && definition.WalkInCapacity(choice) > 1;
                bool confirmed = booking?.ServiceConfirmed == true;
                var guests = booking?.Participants.Select(p => p.PersonId).ToArray() ?? party;
                var group = Ui.Row(w.Content, 46, 8);
                string people = guests.Length == 0 ? (duel ? "对手 · 球场陪练" : "我 · 单人")
                    : (duel ? "对手 · " : "我、") + string.Join("、", guests.Select(id => session.CityPerson(id)?.Name ?? id));
                Ui.Size(Ui.Label(group, people, 20), 0, 44, 1);
                void StartPlay()
                {
                    if (ring) { CloseAllWindows(); TryOpenAmusementRide(session.RunningCityActivity); }
                    else OpenOnsitePlay();
                }
                if (walkIn)
                    Ui.Size(Ui.Button(group, party.Length == 0 ? "邀请同行" : "同行与分账", () =>
                        SelectVenueWalkIn(w, definition, choice, StartPlay, lockedGuests: party.Length > 0 ? party : null), 17), 136, 42);
                string why = !here ? null : confirmed ? session.VenueAppointmentStartBlocker(booking) :
                    session.VenueServiceBlocker(definition.Id, choice, booking?.Id, walkInCompanions: walkIn ? party : null);
                Para(w.Content, why ?? (ring ? GameText.Translate("每人一手 3 圈，轮流投掷。")
                    : duel ? "提前结束按实踢时间结算，票费照付。" : "提前结束按已用次数计时，票费照付。"), 17, why == null ? Ui.Dim : Ui.Warn);
                var buttons = Ui.Row(w.Content, 52, 8);
                Ui.Size(Ui.Button(buttons, ring || !here ? "返回" : "返回街上", () =>
                { w.Close(); if (here && !ring) _ctrl.LeaveCurrentPlace(); }, 18), 138, 50);
                var cost = walkIn ? session.VenueServicePayment(definition, choice, party.Length + 1, false) : session.CityActivityEntryPrice(definition, choice, booking);
                string label = here ? (booking?.EntryPaid == true ? "已付款" : cost.ToString()) + "　开始" + verb : "前往" + place.Name;
                if (ring && here && booking?.EntryPaid != true && booking?.HostPays != true)
                    label = GameText.Format(booking?.PlayerTreat == true ? "请客合计 {0} · 开始投圈" : "{0}/人 · 开始投圈", cost);
                Ui.Size(Ui.Button(buttons, label, () =>
                {
                    if (!here) { CloseAllWindows(); _ctrl.GoToPlace(place); return; }
                    bool started = confirmed ? session.StartVenueAppointment(booking.Id) :
                        session.SelectVenueService(definition.Id, choice, booking?.Id, walkInCompanions: walkIn ? party : null);
                    if (started && session.RunningCityActivity?.VenueId == place.Id) StartPlay();
                    else w.RequestRebuild();
                }, 21, Ui.ButtonHot, why == null), 0, 50, 1);
            }, scrollContent: false, onClosed: () => { if (frame != null) RenderTexture.ReleaseTemporary(frame); });
        }
    }
}
