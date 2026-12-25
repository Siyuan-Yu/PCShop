using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _leisureGameWindow;
        private int _managedPachinkoMachine;
        public bool LeisureGameInputActive => _leisureGameWindow != null && !_leisureGameWindow.Closed;

        internal string ActivityMusic
        {
            get
            {
                if (LeisureGameInputActive)
                    return S.LiveLeisure?.Game switch
                    {
                        LeisureGame.Pachinko or LeisureGame.Claw => "Arcade",
                        LeisureGame.Poker or LeisureGame.Billiards => "CardRoom",
                        _ => null
                    };
                if (AmusementInputActive) return "Fairground";
                if (FishingInputActive || (_parkRowingWindow is { Closed: false } && S.ParkRowingActive))
                    return "Lakeside";
                if (OnsiteInputActive && S.CurrentOnsite?.IsBasketball == true)
                    return "Court";
                return null;
            }
        }

        public string PachinkoCabinetHint(int machine) => GameText.Format("{0} 号机 · {1}", machine + 1, GameText.Translate(PachinkoBoard.Machines[machine].Name));

        public void OpenPachinkoMachine(int machine) => OpenPachinkoExchange(machine);

        private void OpenPachinkoExchange(int? machine = null)
        {
            var session = S;
            if (session.CurrentPlace?.Id != CityLifeCatalog.PachinkoVenue) return;
            var board = machine is int index ? PachinkoBoard.Machines[index] : null;
            string title = board == null ? GameText.Format("{0} · 换珠", LocalizedPlaceTitle(session.CurrentPlace.Id)) : PachinkoCabinetHint(machine.Value);
            bool selling = false;
            OpenWindow(title, 770, 490, w =>
            {
                var tradeBlocker = session.PachinkoTradeBlocker;
                if (board != null) Line(w.Content, GameText.Translate(board.Description), 17, Ui.Dim);
                var toolbar = Ui.Row(w.Content, 43, 8);
                Ui.Tab(toolbar, GameText.Translate("买入"), () => SelectMode(false), !selling, 110);
                Ui.Tab(toolbar, GameText.Translate("卖出"), () => SelectMode(true), selling, 110);
                var cash = Ui.Size(Ui.Label(toolbar, "", 17, TextAnchor.MiddleRight, Ui.Accent), 0, -1, 1);
                cash.Tip(() => GameText.UsesCompactAmount(session.Ledger.Balance) ? GameText.Amount(session.Ledger.Balance) : null);
                var sellAll = selling ? Ui.Size(Ui.Button(toolbar, GameText.Translate("全部卖出…"), null, 16, Ui.ButtonDanger), 132, 38) : null;
                var booking = board == null ? null : session.PendingVenueActivity(session.CurrentPlace);
                string playBlocker = board == null ? null
                    : booking != null && CityLifeCatalog.LeisureService(booking) != LeisureGame.Pachinko ? "请先完成当前的预约。"
                    : booking?.ServiceConfirmed == true ? session.VenueAppointmentStartBlocker(booking)
                    : session.VenueServiceBlocker(CityLifeCatalog.PachinkoService, 0, booking?.Id);
                Button play = null;

                var heading = Ui.Row(w.Content, 32, 8);
                Ui.Size(Ui.Label(heading, GameText.Translate("弹珠"), 16, color: Ui.Dim), 0, -1, 1);
                Ui.Size(Ui.Label(heading, GameText.Translate("持有"), 16, TextAnchor.MiddleCenter, Ui.Dim), 104);
                Ui.Size(Ui.Label(heading, GameText.Translate(selling ? "回收单价 / 回收比例" : "买入单价"), 16, TextAnchor.MiddleCenter, Ui.Dim), 190);
                Ui.Size(Ui.Label(heading, GameText.Translate("交易"), 16, TextAnchor.MiddleCenter, Ui.Dim), 136);
                var tiers = GameSession.PachinkoTiers;
                var rows = new (Text Count, Button Trade)[tiers.Length];
                for (int i = 0; i < tiers.Length; i++)
                {
                    int tier = i;
                    var kind = tiers[i];
                    var row = Ui.Row(w.Content, 45, 8);
                    string tint = ColorUtility.ToHtmlStringRGB(LeisurePlayStage.PachinkoBeadColor(i));
                    Ui.Size(Ui.Label(row, $"<color=#{tint}>●</color> {GameText.Translate(kind.Name)}", 19), 0, -1, 1);
                    var count = Ui.Size(Ui.Label(row, "", 18, TextAnchor.MiddleCenter), 104);
                    string price = selling ? GameText.Format("{0} / {1:P0}", Money.FromYuan(kind.Sell), (double)kind.Sell / kind.Buy)
                        : GameText.Amount(Money.FromYuan(kind.Buy));
                    Ui.Size(Ui.Label(row, price, 17, TextAnchor.MiddleCenter, Ui.Accent), 190);
                    var trade = Ui.Size(Ui.Button(row, GameText.Translate(selling ? "卖 1 珠" : "买 1 珠"), null, 17, Ui.ButtonHot), 136, 42);
                    var hold = trade.gameObject.AddComponent<HoldRepeat>();
                    hold.Owner = w;
                    hold.Key = $"Pachinko:{selling}:{tier}";
                    hold.Commit = _ =>
                    {
                        if (S != session || w.Closed) return;
                        if (selling) session.SellPachinkoBeads(tier);
                        else session.BuyPachinkoBead(tier);
                        RefreshTrade();
                    };
                    trade.onClick.AddListener(hold.ClickOnce);
                    rows[i] = (count, trade);
                }

                var actions = Ui.Row(w.Content, 47, 8);
                Ui.Size(Ui.Label(actions, GameText.Translate("点按交易 1 珠，长按连续交易"), 16, color: Ui.Dim), 0, -1, 1);
                if (machine is int selectedMachine) play = Ui.Size(Ui.Button(actions, GameText.Translate("开始游玩"), () =>
                {
                    if (S != session || !session.StartPachinkoMachine(selectedMachine)) return;
                    w.Close();
                    OpenLeisurePlay();
                }, 18, Ui.ButtonHot), 136, 44);
                if (sellAll != null) sellAll.onClick.AddListener(ConfirmSellAll);
                if (tradeBlocker != null) Para(w.Content, GameText.Dialogue(tradeBlocker), 16, Ui.Warn);
                if (playBlocker != null && playBlocker != tradeBlocker) Para(w.Content, GameText.Dialogue(playBlocker), 16, Ui.Warn);
                RefreshTrade();

                void SelectMode(bool sell)
                {
                    if (selling == sell) return;
                    HoldRepeat.CancelActiveHold();
                    selling = sell;
                    w.Rebuild();
                }

                void RefreshTrade()
                {
                    cash.text = GameText.Format("现金 {0}", GameText.CompactAmount(session.Ledger.Balance));
                    bool canTrade = session.PachinkoTradeBlocker == null;
                    for (int tier = 0; tier < rows.Length; tier++)
                    {
                        int count = session.PachinkoBeadCount(tier);
                        rows[tier].Count.text = GameText.Format("{0:N0} 珠", count);
                        rows[tier].Trade.interactable = canTrade && (selling ? count > 0
                            : session.PachinkoBeadSpace(tier) > 0 && session.Ledger.CanAfford(Money.FromYuan(tiers[tier].Buy)));
                    }
                    if (sellAll != null) sellAll.interactable = canTrade && session.HasPachinkoBeads;
                    if (play != null) play.interactable = playBlocker == null && session.HasPachinkoBeads;
                }

                void ConfirmSellAll()
                {
                    if (S != session || !selling || !session.HasPachinkoBeads || session.PachinkoTradeBlocker != null) return;
                    HoldRepeat.CancelActiveHold();
                    OpenWindow("全部卖出弹珠", 520, 232, confirm =>
                    {
                        int count = Enumerable.Range(0, tiers.Length).Sum(session.PachinkoBeadCount);
                        Para(confirm.Content, GameText.Format("卖出持有的全部 {0:N0} 珠，可收回 {1}。", count, session.PachinkoBeadValue), 18);
                        var buttons = Ui.Row(confirm.Content, 44, 8);
                        Ui.Size(Ui.Button(buttons, GameText.Translate("取消"), confirm.Close, 17, Ui.ButtonSecondary), 0, -1, 1);
                        Ui.Size(Ui.Button(buttons, GameText.Translate("确认全部卖出"), () =>
                        {
                            if (S == session && !w.Closed && session.SellPachinkoBeads(null)) RefreshTrade();
                            confirm.Close();
                        }, 17, Ui.ButtonDanger), 0, -1, 1);
                    }, fitContent: true);
                }
            }, fitContent: true);
        }

        private void MaybeResumeLeisure()
        {
            if (!LeisureGameInputActive && !AnyModalOpen && !OpeningMealRestricted && S.LiveLeisure != null)
                OpenLeisurePlay();
        }

        private bool TryOpenLeisureVenue(Place place, string activityId)
        {
            var kind = CityLifeCatalog.LeisureAt(place.Id);
            if (kind == LeisureGame.None) return false;
            bool here = S.CurrentPlace?.Id == place.Id;
            if (here && S.LiveLeisure != null) { OpenLeisurePlay(); return true; }
            if (here) S.PrepareVenueCompanions(place, activityId);
            if (here && kind == LeisureGame.Pachinko)
            {
                CloseAllWindows();
                return true;
            }

            bool community = S.HasVenueSponsorship(place);
            var sponsor = new VenueSponsorView();
            OpenWindow(LocalizedPlaceTitle(place.Id), 980, community ? 620 : kind == LeisureGame.Cinema ? 560 : 510, w =>
            {
                BuildVenueSponsorHeader(w, place, sponsor);
                if (BuildVenueSponsorPage(w, place, sponsor, w.Content)) return;
                float bodyHeight = _venueWalkInOrder?.Window == w ? 440 : kind == LeisureGame.Cinema ? 320 : 270;
                var goods = here ? BuildRosterFrame(w, place, bodyHeight) : w.Content;
                if (BuildVenueWalkIn(w, goods)) return;
                var booking = here ? S.PendingVenueActivity(place, activityId) : null;
                var services = booking != null ? new[] { S.CityActivityService(booking) }
                    : CityLifeCatalog.Activities.Where(a => !a.EventOnly && a.VenueId == place.Id).ToArray();
                var friend = booking?.Participants.FirstOrDefault();
                if (friend != null)
                    PersonSummary(goods, friend.PersonId, GameText.Translate(S.CityPerson(friend.PersonId)?.Name ?? "同行者"), GameText.Translate("今天与你相约"));
                else
                    Line(goods, CityPlaceHours(place), 19, Ui.Dim);

                foreach (var service in services.Where(s => s != null))
                {
                    if (kind == LeisureGame.Pachinko)
                    {
                        Para(goods, GameText.Translate("走到任意机台旁按 F 换珠或游玩。三台都支持各档弹珠。"), 18, Ui.Dim);
                        continue;
                    }
                    bool confirmed = booking?.ServiceConfirmed == true;
                    bool canInvite = here && booking == null && service.WalkInCapacity(0) > 1;
                    string blocker = !here ? "到场后开始" : confirmed
                        ? S.VenueAppointmentStartBlocker(booking) : S.VenueServiceBlocker(service.Id, 0, booking?.Id,
                            walkInCompanions: canInvite ? Array.Empty<string>() : null, checkPrice: !canInvite);
                    var cost = S.CityActivityEntryPrice(service, confirmed ? booking.ServiceChoice : 0, booking);
                    string price = kind switch
                    {
                        LeisureGame.Poker => GameText.Format("换筹码 {0}", Money.FromYuan(GameSession.PokerBuyInYuan)),
                        LeisureGame.Claw => GameText.Format("投币 {0}/次", Money.FromYuan(GameSession.ClawPriceYuan)),
                        _ => cost.IsPositive ? canInvite ? GameText.Format("{0}/人", cost) : GameText.Amount(cost) : GameText.Translate("免费")
                    };
                    string title = kind == LeisureGame.Cinema ? GameText.Translate(service.Choices[0])
                        : GameText.Render(service.Name, GameSession.VenueActivityNameCopy(service));
                    bool showBlocker = here && blocker != null;
                    string effects = VenuePlayerEffects(service.Service(confirmed ? booking.ServiceChoice : 0),
                        canInvite || booking?.Participants.Length > 0, compact: true);
                    var row = Ui.Row(goods, showBlocker ? 72 : 58, 9);
                    AddVenueServiceIcon(row, service, confirmed ? booking.ServiceChoice : 0, 48);
                    string label = $"<b>{title}</b>　<size=15>{ActivityDescriptionText(GameText.Format("{0} 分钟", service.Minutes))}"
                        + (effects.Length == 0 ? "" : "\n" + effects)
                        + (showBlocker ? "\n" + ActivityDescriptionText(LocalizedLeisureBlocker(blocker)) : "") + "</size>";
                    Ui.Size(Ui.Label(row, label, 21), 0, -1, 1);
                    Ui.Size(Ui.Label(row, price, 18, TextAnchor.MiddleRight, Ui.Accent), 141, 44);
                    string caption = kind == LeisureGame.Cinema ? canInvite ? "选择这场" : "购票入场" : service.Choices[0];
                    Ui.Size(Ui.Button(row, GameText.Translate(caption), () =>
                    {
                        if (canInvite)
                        {
                            SelectVenueWalkIn(w, service, 0, EnterPlay);
                            return;
                        }
                        bool started = confirmed ? S.StartVenueAppointment(booking.Id)
                            : S.SelectVenueService(service.Id, 0, booking?.Id);
                        if (started) EnterPlay();
                        else w.Rebuild();
                    }, 17, Ui.ButtonHot, blocker == null).Tip(LocalizedLeisureBlocker(blocker)), 160, 38).name = "Leisure_" + service.Id;

                    void EnterPlay()
                    {
                        if (S.LiveLeisure != null)
                        {
                            w.Close();
                            OpenLeisurePlay();
                            if (S.LiveLeisure?.Poker?.HandActive == true) SoundFx.Play(Sfx.CardDeal);
                        }
                        else w.Rebuild();
                    }
                }

                if (here)
                    Ui.Size(Ui.Button(goods, GameText.Translate("返回街上"), () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 17, Ui.ButtonDanger), -1, 39);
                else
                    Ui.Size(Ui.Button(w.Content, GameText.Format("前往{0}", LocalizedPlaceTitle(place.Id)), () =>
                    {
                        CloseAllWindows();
                        _ctrl.GoToPlace(place);
                    }, 18, Ui.ButtonHot, S.ClosedReason(place) == null).Tip(GameText.Dialogue(S.ClosedReason(place))), -1, 40);
            }, fitContent: !community);
            return true;
        }

        private void BuildPachinkoMachineSettings(Transform parent, Window window, VenueBusiness shop)
        {
            int machine = _managedPachinkoMachine;
            int draft = S.PachinkoPayoutForMachine(machine);
            var row = Ui.Row(parent, 37, 8);
            Ui.Size(Ui.Label(row, GameText.Translate("机台返奖"), 18, color: Ui.Accent), 82);
            Ui.Size(Ui.Choice(row, Enumerable.Range(1, 3).Select(number => GameText.Format("{0} 号机",number)), machine, i =>
            {
                _managedPachinkoMachine = i;
                window.Rebuild();
            }), 107, 33);
            var value = Ui.Size(Ui.Label(row, "", 17), 0, 33, 1);
            void Refresh() => value.text = GameText.Format("{0} 珠 / 次 · 预计返奖 {1:P0}",draft,S.PachinkoCustomerReturnRate(draft,shop.PriceCents));
            Refresh();
            var adjust = Ui.Row(parent, 38, 8);
            Ui.Size(Ui.Slider<Slider>(adjust, GameSession.PachinkoMinimumPayout, GameSession.PachinkoMaximumPayout, draft,
                amount => { draft = Mathf.RoundToInt(amount); Refresh(); }, wholeNumbers: true), 0, 29, 1);
            Ui.Size(Ui.Button(adjust, GameText.Translate("应用设置"), () =>
            {
                if (S.ConfigurePachinkoMachine(machine, draft)) window.Rebuild();
            }, 17, Ui.ButtonHot), 150, 35);
            Line(parent, GameText.Format("今日进账 {0} · 返奖 {1}",Money.FromCents(shop.RevenueCents),Money.FromCents(shop.PachinkoPaidCents)), 16, Ui.Dim);
        }

        private void OpenLeisurePlay()
        {
            if (LeisureGameInputActive || S.LiveLeisure == null) return;
            if (S.LiveLeisure.Game == LeisureGame.Cinema)
            {
                if (_dateWindow is { Closed: false }) return;
                var activity = S.RunningCityActivity;
                string genre = GameSession.VenueServiceName(S.CityActivityService(activity), 0);
                if (!TryActivityDate(activity, DateScene.Cinema, activity.VenueId + "/" + genre, () => S.FinishLeisure()))
                    S.FinishLeisure();
                return;
            }

            var state = S.LiveLeisure;
            var venue = S.CurrentPlace;
            bool exitAfterHand = false;
            bool exitAfterBeads = false;
            GiftClawCabinet cabinet = null;
            LeisurePlayStage closeup = null;
            bool pointerHeld = false;
            CloseAllWindows();
            _leisureGameWindow = OpenWindow(LocalizedPlaceTitle(venue.Id), 1920, 1080, w =>
            {
                var content = w.Content;
                bool native = state.Pachinko != null || state.Poker != null;
                bool clawPlay = state.Claw != null;
                Ui.Panel(content, "LeisureBackground", native || clawPlay ? Ui.PanelBg : Ui.ChromeWell).rectTransform.Fill();
                string title = state.Pachinko is PachinkoPlay machine ? PachinkoCabinetHint(machine.Machine) : GameText.Translate("德州扑克");
                void Leave()
                {
                    if (state.Poker?.HandActive == true) { exitAfterHand = true; return; }
                    if (state.Pachinko?.Balls.Count > 0) { exitAfterBeads = true; return; }
                    Finish();
                }
                Button exit;
                RectTransform stage, panel, controls;
            int minutes = S.RunningCityActivity.Duration;
            int finish = S.Clock.MinuteOfDay + minutes;
            string duration = GameText.Format("开玩后计 {0} 分钟", minutes);
            string endTime = (finish >= 1440 ? GameText.Translate("次日") : "") + Ui.Hm(finish % 1440);
                if (native)
                {
                    closeup?.Dispose();
                    closeup = new LeisurePlayStage(venue, state, S.EquippedOutfit);
                    var header = Ui.Panel(content, "VenueHeader", Ui.Chrome).rectTransform.Anchor(.005f,.94f,.995f,.994f);
                    Ui.Label(header, LocalizedPlaceTitle(venue.Id), 26, color: Ui.ChromeInk).rectTransform.Anchor(.012f,0,.48f,1);
                    string detail = state.Poker != null ? title + " · " + GameText.Format("{0} 人桌", state.Poker.Players.Length) : title;
                    Ui.Label(header, detail + "    /    " + duration + "   ·   " + endTime, 19, TextAnchor.MiddleRight, Ui.ChromeDim)
                    .rectTransform.Anchor(.41f,0,.989f,1);
                    var frame = Ui.FlatPanel(content, "LeisureStage", Ui.ChromeWell).rectTransform.Anchor(.005f,.009f,.70f,.934f);
                    stage = Ui.Rect(frame, "设备特写").Fill();
                    var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fit.aspectRatio = LeisurePlayStage.Aspect;
                    var image = stage.gameObject.AddComponent<RawImage>();
                    image.texture = closeup.Texture;
                    image.raycastTarget = false;
                    panel = Ui.Panel(content, "操作区", Ui.FlatWell).rectTransform.Anchor(.706f,.009f,.995f,.934f);
                    var band = Ui.Panel(panel, "标题", Ui.Chrome).rectTransform.Anchor(0,.94f,1,1);
                    var titleLabel = Ui.Label(band, title, 29, color: Ui.ChromeInk);
                    titleLabel.fontStyle = FontStyle.Bold;
                    titleLabel.rectTransform.Anchor(.03f,0,.72f,1);
                    if (state.Poker != null)
                        Ui.Label(band, GameText.Format("{0} 人桌", state.Poker.Players.Length), 20, TextAnchor.MiddleRight, Ui.ChromeDim).rectTransform.Anchor(.73f,0,.965f,1);
                    exit = Ui.Button(panel, GameText.Translate("结束游玩"), Leave, 21, Ui.ButtonBg);
                    exit.GetComponent<RectTransform>().Anchor(.025f,.015f,.975f,.074f);
                    controls = Ui.Rect(panel, "ControlStack").Anchor(.025f,.086f,.975f,.927f);
                }
                else
                {
                    var header = BuildLeisureHeader(w, LocalizedPlaceTitle(venue.Id), GameText.Translate("结束游玩"), Leave);
                exit = header.GetComponentInChildren<Button>();
                var clock = header.Find("VenueSign/VenueClock").GetComponent<Text>();
                clock.text = clock.text + "   →   " + endTime + "    " + duration;
                FitText(clock,14,18);
                stage = Ui.FlatPanel(content, "LeisureStage", clawPlay ? Ui.FlatBand : Ui.ChromeWell).rectTransform
                        .Anchor(.018f, .034f, clawPlay ? .717f : .742f, .902f);
                    panel = Ui.FlatPanel(content, "LeisureControls", Ui.FlatWell).rectTransform
                        .Anchor(clawPlay ? .728f : .753f, .034f, .982f, .902f);
                    controls = Ui.Rect(panel, "ControlStack").Anchor(.045f,.025f,.955f,.976f);
                }
                var exitText = exit.GetComponentInChildren<Text>();
                Ui.VList(controls, 10, 0);
                var layout = controls.GetComponent<VerticalLayoutGroup>();
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childForceExpandHeight = false;
                Func<bool, bool> readBilliardsCharge = null;
                ProcessControls();

                void Finish()
                {
                    if (!S.FinishLeisure()) return;
                    if (!w.Closed) w.Close();
                }

                Text Readout(string caption, int height = 41, Color? ink = null)
                {
                    var label = Ui.Label(controls, GameText.Translate(caption), 21, color: ink ?? Ui.TextColor);
                    return Ui.Size(label, -1, height);
                }

                Button Hold(string title)
                {
                    var button = Ui.Size(Ui.Button(controls, GameText.Translate(title), null, 22, Ui.ButtonHot), -1, 64);
                    button.gameObject.AddComponent<FishingHoldInput>().Held = value => pointerHeld = value;
                    return button;
                }

                void ProcessControls()
                {
                    Action draw = state.Game switch
                    {
                        LeisureGame.Pachinko => BuildPachinko(),
                        LeisureGame.Poker => BuildPokerTable(stage, controls, closeup),
                        LeisureGame.Claw => BuildClaw(),
                        _ => BuildBilliards()
                    };
                    w.RefreshContent = () =>
                    {
                        if (S.LiveLeisure != state) { w.Close(); return; }
                        bool focused = _windows.LastOrDefault() == w && Application.isFocused;
                        bool held = readBilliardsCharge?.Invoke(focused) ?? (pointerHeld || Input.GetKey(KeyCode.Space));
                        if (focused)
                        {
                            if (state.Pachinko != null)
                            {
                                if (Input.GetKeyDown(KeyCode.Escape)) exitAfterBeads = true;
                                S.AimPachinko(DirectionalInput.Horizontal * Math.Min(.06, Time.unscaledDeltaTime) * 1.6);
                            }
                            StepLeisureWithAudio(state, !exitAfterBeads && held);
                        }
                        if (exitAfterHand && state.Poker?.HandActive == false) { Finish(); return; }
                        if (exitAfterBeads && S.CanFinishLeisure) { Finish(); return; }
                        exit.interactable = !exitAfterBeads && (state.Poker?.HandActive == true || state.Pachinko != null || S.CanFinishLeisure);
                        exitText.text = GameText.Translate(exitAfterBeads ? "弹珠落定后离开"
                            : state.Poker?.HandActive == true ? exitAfterHand ? "本手结束后离桌" : "打完这手离桌" : "结束游玩");
                        draw();
                    };
                    draw();
                }

                Action BuildPachinko()
                {
                    var p = state.Pachinko;
                    foreach (var slot in p.Board.Slots)
                    {
                        var label = Ui.Label(stage, $"+{slot.Reward}", 22, TextAnchor.MiddleCenter, Ui.ChromeInk);
                        var at = closeup.Project(LeisurePlayStage.BoardPoint(p.Machine, slot.X, PachinkoBoard.SlotY + .024));
                        Around(label.rectTransform, at, .060f, .045f);
                        label.raycastTarget = false;
                    }
                    PlayBand(controls, "本次游玩");
                    var stats = Ui.Row(controls, 92);
                    Text fired = Metric(stats, "已发射"), returned = Metric(stats, "返珠");
                    PlayBand(controls, "选择弹珠");
                    var tierButtons = new Button[GameSession.PachinkoTiers.Length];
                    var tierLabels = new Text[GameSession.PachinkoTiers.Length];

                    for (int i = 0; i < tierLabels.Length; i++)
                    {
                        int tier = i;
                        string tint = ColorUtility.ToHtmlStringRGB(LeisurePlayStage.PachinkoBeadColor(i));
                        var tierName = $"<color=#{tint}>●</color>　{GameText.Translate(GameSession.PachinkoTiers[i].Name)}";
                        var button = Ui.Size(Ui.Button(controls, "", () => S.SelectPachinkoTier(tier), 24, Ui.ButtonBg), -1, 54);
                        tierButtons[i] = button;
                        var name = button.GetComponentInChildren<Text>();
                        name.text = tierName;
                        name.alignment = TextAnchor.MiddleLeft;
                        name.rectTransform.Anchor(.035f,0,.65f,1);
                        tierLabels[i] = Ui.Label(button.transform, "", 23, TextAnchor.MiddleRight, Ui.TextColor);
                        tierLabels[i].rectTransform.Anchor(.62f,0,.96f,1);
                    }
                    PlayBand(controls, "发射方向");
                    var aim = Ui.Row(controls, 59, 8);
                    Ui.Size(Ui.Button(aim, GameText.Translate("向左"), () => S.AimPachinko(-.11), 20, Ui.ButtonBg), 0, 58, 1);
                    Ui.Size(Ui.Button(aim, GameText.Translate("向右"), () => S.AimPachinko(.11), 20, Ui.ButtonBg), 0, 58, 1);
                    Readout("A / D 或 ← / → 转动发射口", 30, Ui.Dim).alignment = TextAnchor.MiddleCenter;
                    var status = Readout("", 34, Ui.Accent);
                    var spacer = Ui.Size(Ui.Rect(controls, "ActionSpace"), -1, 0);
                    spacer.GetComponent<LayoutElement>().flexibleHeight = 1;
                    int lastTier = -1;
                    var fire = Hold("按住发射");
                    Readout("空格 / 鼠标", 26, Ui.Dim).alignment = TextAnchor.MiddleCenter;
                    return () =>
                    {
                        closeup.Draw(p);
                        fired.text = p.Launched.ToString();
                        returned.text = p.Returned.ToString();
                        for (int i = 0; i < tierLabels.Length; i++)
                        {
                            if (lastTier != p.Tier) Ui.SetButtonFill(tierButtons[i], i == p.Tier ? Ui.SelectionSurface : Ui.ButtonBg);
                            tierLabels[i].text = GameText.Format("{0:N0} 珠", S.PachinkoBeadCount(i))
                                + (p.Tier == i ? "　✓" : "");
                        }
                        lastTier = p.Tier;
                        status.text = p.RewardFlash > 0 ? p.LastReward > 0 ? GameText.Format("入槽 · 返 {0} 珠", p.LastReward) : GameText.Translate("落空")
                            : !S.HasPachinkoBeads && p.Balls.Count == 0 ? GameText.Translate("弹珠已用完，可结束游玩后补珠。") : "";
                        fire.interactable = !exitAfterBeads && S.PachinkoBeadCount(p.Tier) > 0;
                    };
                }

                Action BuildBilliards()
                {
                    var pool = state.Billiards;
                    var board = MakeLeisureBoard(stage, 1.84f);
                    board.Billiards = pool;
                    var score = Readout("", 65);
                    var message = Readout("", 65, Ui.Accent);
                    var power = Readout("");
                    var powerBar = Ui.CapacityBar(controls, 0, Ui.ButtonHot, -1, 12);
                    Readout("移动鼠标瞄准，左键或空格蓄力", 50, Ui.Dim);
                    var spacer = Ui.Size(Ui.Rect(controls, "ActionSpace"), -1, 0);
                    spacer.GetComponent<LayoutElement>().flexibleHeight = 1;
                    var fire = Hold("按住蓄力，松手出杆");
                    bool tableHeld = false;
                    Vector3 previous = Input.mousePosition;
                    readBilliardsCharge = focused =>
                    {
                        if (!focused)
                        {
                            S.CancelBilliardsCharge();
                            tableHeld = pointerHeld = false;
                            return false;
                        }
                        var mouse = Input.mousePosition;
                        bool leftPressed = Input.GetMouseButtonDown(0);
                        bool leftHeld = Input.GetMouseButton(0);
                        // Freeze the cue direction from the press through the release frame.
                        if (!tableHeld && pool.CanShoot && (mouse != previous || leftPressed)
                            && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                            board.rectTransform, mouse, null, out var local))
                        {
                            var rect = board.rectTransform.rect;
                            if (rect.Contains(local))
                            {
                                var pos = Rect.PointToNormalized(rect, local);
                                var (x, y) = LeisureBoardGraphic.ToTable(pos);
                                S.AimBilliards(x, y);
                                tableHeld = leftPressed;
                            }
                        }
                        previous = mouse;
                        tableHeld &= leftHeld;
                        return tableHeld || pointerHeld && leftHeld || Input.GetKey(KeyCode.Space);
                    };
                    return () =>
                    {
                        board.SetVerticesDirty();
                        score.text = GameText.Format("你 {0} : {1} {2}\n先打进 3 球获胜", pool.PlayerScore, pool.OpponentScore, GameText.Translate(pool.OpponentName));
                        message.text = LocalizedPoolMessage(pool);
                        power.text = GameText.Format("力度 {0:P0}", pool.Power);
                        powerBar.rectTransform.Anchor(0, 0, (float)pool.Power, 1);
                        fire.interactable = pool.CanShoot;
                    };
                }

                Action BuildClaw()
                {
                    var claw = state.Claw;
                    closeup?.Dispose();
                    cabinet?.Dispose();
                    cabinet = new GiftClawCabinet();
                    var viewport = Ui.Rect(stage, "CabinetViewport").Fill(6);
                    var image = Ui.Rect(viewport, "CabinetImage").Fill().gameObject.AddComponent<RawImage>();
                    image.texture = cabinet.Texture;
                    image.raycastTarget = false;
                    var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fitter.aspectRatio = (float)cabinet.Texture.width / cabinet.Texture.height;

                    var statusCard = Ui.Size(Ui.FlatPanel(controls, "ClawStatus", Ui.FlatBand), -1, 90);
                    var message = Ui.Label(statusCard.transform, "", 20);
                    message.rectTransform.Anchor(0, 0, 1, 1, 12, 5, 12, 5);
                    var stats = Ui.Row(controls, 92, 8);
                    var tries = Metric(stats, "抓取次数");
                    var prizes = Metric(stats, "获得奖品");
                    var lateral = Ui.Row(controls, 54, 8);
                    int pointerDirection = 0, aimDirection = 0;
                    double holdDelay = 0;
                    var left = AimButton("← 左移", -1);
                    var right = AimButton("右移 →", 1);
                    var aimHint = Ui.Size(Ui.Label(controls, GameText.Translate("点按微调，长按连续移动\nA/D 或 ←/→"),
                        16, TextAnchor.MiddleCenter, Ui.Dim), -1, 50);
                    int previousPrizes = claw.PrizesWon, previousTries = claw.Attempts;
            int lastPressFrame = -1;
                    string insertCaption = GameText.Format("投币 · {0}", Money.FromYuan(GameSession.ClawPriceYuan));
                    var grab = Ui.Size(Ui.Button(controls, insertCaption, PressClaw, 21, Ui.ButtonHot), -1, 54);
                    var grabCaption = grab.GetComponentInChildren<Text>();
                    var actionHint = Ui.Size(Ui.Label(controls, "", 16, TextAnchor.MiddleCenter, Ui.Dim), -1, 34);
                    var freight = S.CourierQuote(toShop: false).fee;
                    Para(controls, GameText.Format("装不下会送到家，新叫车 {0}\n付不起运费则放弃这次的奖品", freight), 16, Ui.Dim);
                    BuildPartnerActivityChoices(w, S.RunningCityActivity, controls, GameText.Translate("继续游玩"));

                    return () =>
                    {
                        bool focused = OwnsClawInput();
                        if (focused && !claw.Animating)
                        {
                            if (!Input.GetMouseButton(0)) pointerDirection = 0;
                            int direction = pointerDirection != 0 ? pointerDirection : (int)DirectionalInput.Horizontal;
                            Aim(direction, Math.Min(Time.unscaledDeltaTime, .08));
                        }
                        else
                        {
                            pointerDirection = 0;
                            Aim(0, 0);
                        }
                        if (focused && Input.GetKeyDown(KeyCode.Space)) PressClaw();
                        cabinet.Render(claw);
                        string cue = S.ClawPartnerHint(claw);
                        bool showCue = cue != null && (claw.Attempts == 0 || claw.Sweeping);
                        message.text = showCue ? cue : LocalizedClawMessage(claw.Message);
                        aimHint.text = cue != null && !showCue ? cue.Split('\n').Last() + "\nA/D 或 ←/→"
                            : "点按微调，长按连续移动\nA/D 或 ←/→";
                        if (claw.PrizesWon != previousPrizes)
                {
                    previousPrizes = claw.PrizesWon;
                    UiFx.Pop(prizes.transform);
                    UiFx.Pop(message.transform);
                }
                if (claw.Attempts != previousTries)
                {
                    previousTries = claw.Attempts;
                    UiFx.Pop(tries.transform);
                }
                tries.text = claw.Attempts.ToString();
                        prizes.text = claw.PrizesWon.ToString();
                        left.interactable = right.interactable = !claw.Animating;
                        aimHint.color = claw.Animating ? Ui.DisabledInk : Ui.Dim;
                        grabCaption.text = claw.Sweeping ? GameText.Translate("现在落爪") : claw.Animating ? GameText.Translate("抓取中") : insertCaption;
                        bool canPay = S.Ledger.CanAfford(Money.FromYuan(GameSession.ClawPriceYuan));
                        grab.interactable = claw.Sweeping || !claw.Animating && claw.HasGifts && canPay;
                        actionHint.text = claw.Sweeping ? GameText.Translate("空格落爪") : claw.Animating ? ""
                            : GameText.Translate(!claw.HasGifts ? "奖品已抓完" : !canPay ? "现金不足" : "空格投币");
                        actionHint.color = !claw.Animating && !grab.interactable ? Ui.Warn : Ui.Dim;
                    };

                    bool OwnsClawInput() => !w.Closed && S.LiveLeisure == state &&
                        _windows.LastOrDefault() == w && Application.isFocused;

                    Button AimButton(string text, int direction)
                    {
                        var button = Ui.Size(Ui.Button(lateral, GameText.Translate(text), null, 19, Ui.ButtonBg), 0, 52, 1);
                        button.gameObject.AddComponent<FishingHoldInput>().Held = held =>
                        {
                            if (held && button.interactable && OwnsClawInput() && !claw.Animating)
                            {
                                pointerDirection = direction;
                                Aim(direction, 0);
                            }
                            else if (!held && pointerDirection == direction)
                            {
                                pointerDirection = 0;
                                if (DirectionalInput.Horizontal == 0) Aim(0, 0);
                            }
                        };
                        return button;
                    }

                    void Aim(int direction, double seconds)
                    {
                        if (direction != aimDirection)
                        {
                            aimDirection = direction;
                            holdDelay = .17;
                            if (direction != 0) MoveClaw(direction * .085);
                            return;
                        }
                        if (direction == 0) return;
                        double movementTime = Math.Max(0, seconds - holdDelay);
                        holdDelay = Math.Max(0, holdDelay - seconds);
                        if (movementTime > 0) MoveClaw(direction * movementTime * 1.12);
                    }

                    void MoveClaw(double delta)
                    {
                        double position = claw.X;
                        S.MoveClaw(delta);
                        if (claw.X != position) SoundFx.Play(Sfx.ClawMove);
                    }

                    void PressClaw()
                    {
                        if (!OwnsClawInput() || lastPressFrame == Time.frameCount) return;
                        lastPressFrame = Time.frameCount;
                        int phase = claw.Phase;
                        if (S.PressClawButton() && claw.Phase != phase)
                        {
                            pointerDirection = 0;
                            Aim(0, 0);
                            SoundFx.Play(Sfx.ClawGrab);
                        }
                    }
                }
            }, holds: false, closable: false, onClosed: () =>
            {
                if (state.Billiards != null && S?.LiveLeisure == state) S.CancelBilliardsCharge();
                closeup?.Dispose();
                cabinet?.Dispose();
                _leisureGameWindow = null;
            }, scrollContent: false, showTitleBar: false, fullScreen: true);
        }

        private static LeisureBoardGraphic MakeLeisureBoard(Transform parent, float aspect)
        {
            var rect = Ui.Rect(parent, "GameBoard").Fill();
            if (!rect.TryGetComponent<CanvasRenderer>(out _)) rect.gameObject.AddComponent<CanvasRenderer>();
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = aspect;
            var graphic = rect.gameObject.AddComponent<LeisureBoardGraphic>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static void Around(RectTransform rect, Vector2 center, float width, float height)
        {
            rect.Anchor(center.x-width/2, center.y-height/2, center.x+width/2, center.y+height/2);
        }

        private static Text PlayBand(Transform parent, string caption)
        {
            var bg = Ui.Size(Ui.Panel(parent, "分栏", Ui.FlatBand), -1, 39);
            var label = Ui.Label(bg.transform, GameText.Translate(caption), 23);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.Anchor(.023f,0,.98f,1);
            return label;
        }

        private static Text Metric(Transform parent, string caption)
        {
            var bg = Ui.Size(Ui.FlatPanel(parent, "统计", Ui.ButtonBg, Ui.FlatCardEdge), 0, 91, 1);
            Ui.Label(bg.transform, GameText.Translate(caption), 18, color: Ui.Dim).rectTransform.Anchor(.06f,.55f,.95f,1);
            var number = Ui.Label(bg.transform, "", 34);
            number.fontStyle = FontStyle.Bold;
            number.rectTransform.Anchor(.06f,.02f,.95f,.59f);
            return number;
        }

        private static readonly string[] CardRanks = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };
        private static readonly string[] CardSuits = { "♣", "♦", "♥", "♠" };

        private static readonly Regex PokerActionAmount = new(@"^(小盲|大盲|全下|加注到) ¥([0-9]+)$");
        private static readonly Regex PokerWinnings = new(@"^你赢得 ¥([0-9]+) 筹码。$");
        private static readonly Regex ClawPrize = new(@"^抓到了「(.+?)」，(.*)$");
        private static readonly Regex ClawDelivery = new(@"^(现金不足以支付|已付) (¥[0-9,.]+) 运费(，已放弃这次的奖品。|送到家。)$");
        private static readonly Regex PachinkoRecap = new(@"^发射 (\d+) 珠 · 返珠 (\d+)$");
        private static readonly Regex PokerRecap = new(@"^打完 (\d+) 手 · 带走筹码 ¥(\d+)$");
        private static readonly Regex ClawRecap = new(@"^抓取 (\d+) 次 · 获得 (\d+) 件$");
        private static readonly Regex PoolRecap = new(@"^你 (\d+) : (\d+) (.+)$");
        private static readonly Regex PokerBuyIn = new(@"^需要 (¥[0-9,.]+) 换筹码$");

        private static string LocalizedPokerAction(string action)
        {
            if (string.IsNullOrEmpty(action)) return action;
            var match = PokerActionAmount.Match(action);
            if (!match.Success || !long.TryParse(match.Groups[2].Value, out long amount)) return GameText.Translate(action);
            string template = match.Groups[1].Value switch
            {
                "小盲" => "小盲 {0}",
                "大盲" => "大盲 {0}",
                "全下" => "全下 {0}",
                _ => "加注到 {0}"
            };
            return GameText.Format(template, Money.FromYuan(amount));
        }

        private static string LocalizedPokerMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return message;
            var match = PokerWinnings.Match(message);
            if (match.Success && long.TryParse(match.Groups[1].Value, out long amount))
                return GameText.Format("你赢得 {0} 筹码。", Money.FromYuan(amount));
            const string win = "拿下这一手。";
            if (message.EndsWith(win, StringComparison.Ordinal))
            {
                string names = string.Join(GameText.Translate("、"), message[..^win.Length].Split('、').Select(GameText.Translate));
                return GameText.Format("{0}拿下这一手。", names);
            }
            int separator = message.IndexOf(" · ", StringComparison.Ordinal);
            if (separator > 0)
                return GameText.Translate(message[..separator]) + " · " + LocalizedPokerAction(message[(separator + 3)..]);
            return GameText.Dialogue(message);
        }

        private static string LocalizedPoolMessage(BilliardsPlay pool)
        {
            string message = pool.Message;
            string opponent = GameText.Translate(pool.OpponentName);
            const string scratch = "白球入袋，已重摆白球。";
            bool didScratch = message.StartsWith(scratch, StringComparison.Ordinal);
            if (didScratch) message = message[scratch.Length..];
            string caption = message == pool.OpponentName + "先打进三球。"
                ? GameText.Format("{0}先打进三球。", opponent)
                : message == "轮到" + pool.OpponentName + "。" ? GameText.Format("轮到{0}。", opponent) : GameText.Dialogue(message);
            return didScratch ? GameText.Format("白球入袋，已重摆白球。{0}", caption) : caption;
        }

        private static string LocalizedClawMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return message;
            var match = ClawPrize.Match(message);
            if (!match.Success) return GameText.Dialogue(message);
            string prize = GameText.Translate(match.Groups[1].Value);
            string outcome = match.Groups[2].Value;
            var delivery = ClawDelivery.Match(outcome);
            if (delivery.Success && TryLeisureMoney(delivery.Groups[2].Value, out var amount))
                return GameText.Format(delivery.Groups[1].Value == "已付"
                    ? "抓到了「{0}」，已付 {1} 运费送到家。"
                    : "抓到了「{0}」，现金不足以支付 {1} 运费，已放弃这次的奖品。", prize, amount);
            return GameText.Format("抓到了「{0}」，{1}", prize, GameText.Dialogue(outcome));
        }

        private static bool TryLeisureMoney(string value, out Money amount)
        {
            amount = Money.Zero;
            if (!decimal.TryParse(value.TrimStart('¥'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal yuan)
                || yuan < 0 || yuan > long.MaxValue / 100m) return false;
            amount = Money.FromCents((long)(yuan * 100));
            return true;
        }

        private static string LocalizedLeisureBlocker(string blocker)
        {
            if (string.IsNullOrEmpty(blocker)) return blocker;
            var match = PokerBuyIn.Match(blocker);
            return match.Success && TryLeisureMoney(match.Groups[1].Value, out Money amount)
                ? GameText.Format("需要 {0} 换筹码", amount) : GameText.Dialogue(blocker);
        }

        private static string LocalizedLeisureRecap(string note)
        {
            if (string.IsNullOrEmpty(note) || MenuLocalization.Current == GameLanguage.Chinese) return note;
            var match = PachinkoRecap.Match(note);
            if (match.Success) return GameText.Format("发射 {0} 珠 · 返珠 {1}", match.Groups[1].Value, match.Groups[2].Value);
            match = PokerRecap.Match(note);
            if (match.Success && long.TryParse(match.Groups[2].Value, out long chips) && chips <= long.MaxValue / 100)
                return GameText.Format("打完 {0} 手 · 带走筹码 {1}", match.Groups[1].Value, Money.FromYuan(chips));
            match = ClawRecap.Match(note);
            if (match.Success) return GameText.Format("抓取 {0} 次 · 获得 {1} 件", match.Groups[1].Value, match.Groups[2].Value);
            match = PoolRecap.Match(note);
            if (match.Success) return GameText.Format("你 {0} : {1} {2}", match.Groups[1].Value,
                match.Groups[2].Value, GameText.Translate(match.Groups[3].Value));
            const string screening = " · 已散场";
            return note.EndsWith(screening, StringComparison.Ordinal)
                ? GameText.Format("{0} · 已散场", GameText.Translate(note[..^screening.Length]))
                : GameText.Dialogue(note);
        }

        private void StepLeisureWithAudio(LeisurePlay state, bool held)
        {
            var pachinko = state.Pachinko;
            var claw = state.Claw;
            var poker = state.Poker;
            var pool = state.Billiards;
            int launched = pachinko?.Launched ?? 0, pegs = pachinko?.PegHits ?? 0, returned = pachinko?.Returned ?? 0;
            int prizes = claw?.PrizesWon ?? 0, street = poker?.Street ?? 0, pot = poker?.Pot ?? 0;
            int pocketed = pool?.Balls.Count(ball => ball.Pocketed) ?? 0;
            int contacts = pool?.AudibleContacts ?? 0;
            bool rolling = pool?.Rolling == true;
            S.StepLeisure(Time.unscaledDeltaTime, held);
            if (pachinko != null)
            {
                if (pachinko.Returned > returned) SoundFx.Play(Sfx.PachinkoWin);
                else if (pachinko.Launched > launched) SoundFx.Play(Sfx.PachinkoLaunch);
                else if (pachinko.PegHits > pegs) SoundFx.Play(Sfx.PachinkoPin);
            }
            if (claw?.PrizesWon > prizes) SoundFx.Play(Sfx.ClawWin);
            if (poker != null)
            {
                if (poker.Street > street && poker.HandActive) SoundFx.Play(Sfx.CardDeal);
                else if (poker.HandActive && poker.Pot > pot) SoundFx.Play(Sfx.ChipDrop);
            }
            if (pool != null)
            {
                if (pool.Balls.Count(ball => ball.Pocketed) > pocketed) SoundFx.Play(Sfx.BilliardPocket);
                else if ((!rolling && pool.Rolling) || pool.AudibleContacts > contacts) SoundFx.Play(Sfx.BilliardHit);
            }
        }

        private Action BuildPokerTable(Transform stage, Transform controls, LeisurePlayStage scene)
        {
            var state = S.LiveLeisure.Poker;
            var potBg = Ui.Panel(stage, "底池", Ui.Chrome).rectTransform;
            Around(potBg, scene.Project(new Vector3(0,1.09f,.35f)), .15f,.047f);
            var pot = Ui.Label(potBg, "", 20, TextAnchor.MiddleCenter, Ui.ChromeInk);
            pot.rectTransform.Fill();
            var community = scene.Project(new Vector3(0,1.09f,-.09f));
            var publicCards = new Text[5];
            for (int i = 0; i < publicCards.Length; i++)
                publicCards[i] = PokerCard(community + Vector2.right * ((i-2)*.033f), .028f, .050f);
            var seats = new Text[state.Players.Length];
            var pairs = new Text[seats.Length * 2];
            for (int i = 0; i < seats.Length; i++)
            {
                var seat = Ui.Panel(stage, "座位", i == 0 ? Ui.SelectionSurface : Ui.PanelBg).rectTransform;
                Around(seat, scene.SeatLabel(i), .146f, .053f);
                seats[i] = Ui.Label(seat, "", 18, TextAnchor.MiddleCenter, Ui.TextColor);
                seats[i].rectTransform.Fill();
                var hand = scene.Hand(i);
                float width = i == 0 ? .026f : .020f;
                float height = i == 0 ? .049f : .037f;
                pairs[i*2] = PokerCard(hand - Vector2.right * (width*.54f), width, height);
                pairs[i*2+1] = PokerCard(hand + Vector2.right * (width*.54f), width, height);
            }
            var street = PlayBand(controls, "");
            var turnBand = Ui.Size(Ui.Panel(controls, "行动状态", Ui.PendingSurface), -1, 57);
            var status = Ui.Label(turnBand.transform, "", 23, color: Ui.Accent);
            status.rectTransform.Anchor(.025f,0,.975f,1);
            PokerInfo("小盲 / 大盲").text = GameText.Format("{0} / {1}", Money.FromYuan(PokerPlay.SmallBlind), Money.FromYuan(PokerPlay.BigBlind));
            var stack = PokerInfo("你的筹码");
            var due = PokerInfo("待跟注");
            var spacer = Ui.Size(Ui.Rect(controls, "ActionSpace"), -1, 0);
            spacer.GetComponent<LayoutElement>().flexibleHeight = 1;
            var call = Ui.Size(Ui.Button(controls, "", () =>
            {
                int chips = state.ToCall;
                if (S.PokerMove(PokerAction.Call) && chips > 0) SoundFx.Play(Sfx.ChipDrop);
            }, 22, Ui.ButtonHot), -1, 57);
            var callLabel = call.GetComponentInChildren<Text>();
            var row = Ui.Row(controls, 48, 8);
            bool editingRaise = false;
            var raise = Ui.Size(Ui.Button(row, GameText.Translate("加注…"), () => editingRaise = true, 20, Ui.ButtonBg), 0, 46, 1);
            Ui.Size(Ui.Button(row, GameText.Translate("弃牌"), () => S.PokerMove(PokerAction.Fold), 20, Ui.ButtonBg), 0, 46, 1);
            var raisePanel = Ui.Rect(controls, "RaiseControls");
            Ui.Size(raisePanel, -1, 156);
            Ui.VList(raisePanel, 8, 0);
            var raiseLabel = Ui.Size(Ui.Label(raisePanel, "", 21, color: Ui.Accent), -1, 40);
            int amount = 0, lastMin = -1, lastMax = -1;
            var slider = Ui.Size(Ui.Slider(raisePanel, 20, 400, 40, value => amount = Mathf.RoundToInt(value)), -1, 36);
            slider.wholeNumbers = true;
            var raiseActions = Ui.Row(raisePanel, 47, 7);
            Ui.Size(Ui.Button(raiseActions, GameText.Translate("取消"), () => editingRaise = false, 17, Ui.ButtonSecondary), 0, 41, 1);
            Ui.Size(Ui.Button(raiseActions, GameText.Translate("确认加注"), () =>
            {
                if (S.PokerMove(PokerAction.Raise, amount))
                {
                    editingRaise = false;
                    SoundFx.Play(Sfx.ChipDrop);
                }
            }, 18, Ui.ButtonHot), 0, 41, 1);
            var next = Ui.Size(Ui.Button(controls, GameText.Translate("再打一手"), () =>
            {
                if (!state.CanPlayNextHand) return;
                S.PokerNextHand();
                if (state.HandActive) SoundFx.Play(Sfx.CardDeal);
            }, 21, Ui.ButtonHot), -1, 54);
            return () =>
            {
                bool turn = state.PlayerTurn;
                pot.text = GameText.Format("底池 {0}", Money.FromYuan(state.HandActive ? state.Pot : state.LastPot));
                for (int i = 0; i < publicCards.Length; i++) Display(publicCards[i], state.Community[i], false, placeholder: true);
                for (int i = 0; i < seats.Length; i++)
                {
                    var player = state.Players[i];
                    string dealer = i == state.Dealer ? " · " + GameText.Translate("庄位") : "";
                    string action = string.IsNullOrEmpty(player.Action) ? "" : $"\n<size=15>{LocalizedPokerAction(player.Action)}</size>";
                    seats[i].text = $"{GameText.Translate(player.Name)}{dealer}　{GameText.Amount(Money.FromYuan(player.Stack))}{action}";
                    seats[i].transform.parent.GetComponent<Image>().color = i == state.Turn ? Ui.SelectionSurface : Ui.PanelBg;
                    bool show = i == 0 || state.Showdown && !player.Folded;
                    bool hide = i != 0 && player.Folded;
                    Display(pairs[i * 2], hide ? -1 : player.First, !show);
                    Display(pairs[i * 2 + 1], hide ? -1 : player.Second, !show);
                }
                status.text = turn ? GameText.Translate("轮到你") : LocalizedPokerMessage(state.Message);
                street.text = GameText.Translate(!state.HandActive ? "本手结束"
                    : state.Street switch { 0 => "翻牌前", 1 => "翻牌圈", 2 => "转牌圈", _ => "河牌圈" });
                stack.text = GameText.Amount(Money.FromYuan(state.Players[0].Stack));
                due.text = GameText.Amount(Money.FromYuan(state.ToCall));
                due.transform.parent.gameObject.SetActive(turn);
                row.gameObject.SetActive(turn);
                call.gameObject.SetActive(turn && !editingRaise);
                callLabel.text = state.ToCall == 0 ? GameText.Translate("过牌") : GameText.Format("跟注 {0}", Money.FromYuan(state.ToCall));
                if (!state.CanRaise) editingRaise = false;
                raise.gameObject.SetActive(state.CanRaise && !editingRaise);
                raisePanel.gameObject.SetActive(state.CanRaise && editingRaise);
                if (state.CanRaise && editingRaise)
                {
                    int min = state.MinimumRaise, max = state.MaximumRaise;
                    if (lastMin != min || lastMax != max)
                    {
                        slider.minValue = min;
                        slider.maxValue = max;
                        amount = min;
                        slider.SetValueWithoutNotify(amount);
                        lastMin = min; lastMax = max;
                    }
                    slider.interactable = max > min;
                    raiseLabel.text = GameText.Format("加注到 {0}\n<size=17>本次再投入 {1}</size>", Money.FromYuan(amount),
                        Money.FromYuan(amount - state.Players[0].StreetBet));
                }
                else lastMin = -1;
                next.gameObject.SetActive(state.CanPlayNextHand);
            };

            Text PokerInfo(string caption)
            {
                var item = Ui.Size(Ui.FlatPanel(controls, "牌局数据", Ui.ButtonBg, Ui.FlatCardEdge), -1, 62);
                Ui.Label(item.transform, GameText.Translate(caption), 21).rectTransform.Anchor(.03f,0,.52f,1);
                var value = Ui.Label(item.transform, "", 23, TextAnchor.MiddleRight);
                value.rectTransform.Anchor(.52f,0,.97f,1);
                return value;
            }

            Text PokerCard(Vector2 center, float width, float height)
            {
                var card = Ui.FlatPanel(stage, "Card", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
                Around(card, center, width, height);
                var label = Ui.Label(card, "", 18, TextAnchor.MiddleCenter, Ui.TextColor);
                label.lineSpacing = .83f;
                label.rectTransform.Fill();
                return label;
            }

            void Display(Text label, int id, bool back, bool placeholder = false)
            {
                var face = label.transform.parent.GetComponent<Image>();
                face.gameObject.SetActive(id >= 0 || placeholder);
                face.color = id < 0 ? new Color(.82f,.83f,.67f,.16f) : back ? ArtDirection.Hex("776D80") : Ui.FlatWell;
                if (id < 0) { label.text = ""; return; }
                int suit = id / 13;
                label.color = back ? Ui.ChromeInk : suit is 1 or 2 ? Ui.Warn : Ui.TextColor;
                label.text = back ? "▧" : $"{CardRanks[id % 13]}\n{CardSuits[suit]}";
            }
        }
    }
}
