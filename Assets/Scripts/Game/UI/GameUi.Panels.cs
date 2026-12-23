using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Market;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        /// <summary>进入地点后打开对应面板。离开面板 = 回到街上。</summary>
        public void OnEnteredPlace(Place p, string activityId = null)
        {
            if (ShowActivityArrivalNotice(p, activityId)) return;
            if (S.TryBeginQuickOuting(activityId)) { OpenCityVenue(p, activityId); return; }
            if (p.Model == "office_tower") { Toast("走到大厅左侧前台按 F，可办理公司业务。"); return; }
            if (TryOpenCookTasting(p, activityId)) return;
            if (S.IsWorking) { UpdateWorkScreen(); return; }
            if (S.AutomaticMealAt(p, activityId)) return;
            if (TryOpenSignHelp(p, activityId)) return;
            if(p.Kind==PlaceKind.Garage){OpenMotorGarage();return;}
            if(RaceTracks.Get(p.Id)!=null){OpenRaceReception(p);return;}
            if(p.Kind==PlaceKind.Dealer||p.Id=="motor_scooter_mod"){OpenPlaceWindow(p,BuildMotorDealer,1160,900);return;}
            if (p.Id == GameSession.ListedComputerPlaceId)
            {
                OpenPlaceWindow(p, BuildListedComputerStore, 1050, 825);
                return;
            }
            if(S.VentureAt(p.Id)?.Kind=="cars"){OpenPlaceWindow(p,BuildUsedMotorShop,1160,900);return;}
            if(p.Id=="life_expo"){OpenExpoReception();return;}
            if (p.Id == GameSession.EnterpriseCenterId) { OpenEnterpriseServiceCenter(p); return; }
            if (p.Business == GameSession.BankBusiness)
            {
                OpenBank(p, S.Ledger.Balance.Cents < 0 ? BankPage.Borrow : S.AppLoans.Any(loan => !loan.Repaid) ? BankPage.Loans : BankPage.Transfers);
                return;
            }
            if (p.Business == GameSession.HospitalBusiness)
            {
                if (S.RaceAidAt(p) != null) return;
                OpenPlaceWindow(p, BuildHospital, 640, 450);
                return;
            }
            if(p.Id==GameSession.CommunityMcnId){OpenCommunityMcn();return;}
            if (p.Id == CityLifeCatalog.PachinkoVenue || p.Business == "venue_bar") { OpenCityVenue(p, activityId); return; }
            if(S.IsOwnedVenue(p)){OpenVenueManagement(p);return;}
            if (UsesCityVenuePanel(p)) { OpenCityVenue(p, activityId); return; }
            if (p.Id == GameSession.LifeServicePlace)
            {
                OpenPlaceWindow(p, BuildLifeServiceStation, 880, 650);
                return;
            }
            if (IsCarryStore(p))
            {
                if (p.Business == GameSession.MallBusiness) OpenMall(p);
                else OpenPlaceWindow(p, BuildCarryStore, StoreWindowWidth, 960);
                return;
            }
            if(!S.IsMyShop(p)&&(p.Id=="shop02"||p.Id=="clothing_boutique")){OpenCityClothingShop(p);return;}
            switch (p.Kind)
            {
                case PlaceKind.Shop when S.IsMyShop(p):
                    if (S.RecruitmentNeedsAttentionHere)
                    {
                        OpenDock(ShopTab.Staff);
                        break;
                    }
                    OpenDock();
                    var guide = S.CurrentQuest();
                    if (guide?.GuideDestination == p)
                    {
                        if (guide.Target == QuestTarget.Renovate) SelectTab(ShopTab.Renovate);
                        else if (guide.Target == QuestTarget.Stock) SelectTab(ShopTab.Stock);
                        else if (guide.Target == QuestTarget.Counter) SelectTab(ShopTab.Counter);
                    }
                    break;
                case PlaceKind.Agency:
                    _agencyViewState = new AgencyStreetMap.ViewState();
                    OpenPlaceWindow(p, BuildAgency, 1630, AgencyWindowHeight);
                    break;
                case PlaceKind.Home when _ctrl.SleepTripArrived:
                    Toast("已到住处，正在走向床边。");
                    break;
                case PlaceKind.Home when p != S.Home:
                    Toast(S.CanSleepAt(p) ? "已到住处。按 B 查看本住宅后仓，走近床按 F 休息。" : "走近在家的住户按 F 交谈，走回门口按 F 告辞。");
                    break;
                case PlaceKind.Home:
                    Toast(GameText.Translate("回到出租屋了。走近床、衣柜、电饭锅、纸箱或门，头顶出现提示时按 F；看房间信息点左上角“我的”。"));
                    break;
                case PlaceKind.Shop when p.Business == GameSession.FastFoodBusiness && !S.IsVacant(p) && S.VentureAt(p.Id) == null && !S.IsPlayerPropertyOccupied(p.Id):
                    OpenPlaceWindow(p, BuildFastFood, StoreWindowWidth, 900);
                    break;
                case PlaceKind.Shop when p.Business == GameSession.MallBusiness:
                    OpenMall(p);
                    break;
                case PlaceKind.Shop when p.Business == Gifts.TobaccoBusiness:
                    OpenPlaceWindow(p, BuildTobacco, StoreWindowWidth, 900);
                    break;
                case PlaceKind.Shop when p.Business == GameSession.PhoneBusiness:
                    OpenPlaceWindow(p, BuildCarryStore, StoreWindowWidth, 900);
                    break;
                case PlaceKind.Shop when p.Business == GameSession.FarmBusiness:
                    OpenPlaceWindow(p, BuildRetailWholesale, StoreWindowWidth, 960);
                    break;
                case PlaceKind.Wholesaler:
                    OpenPlaceWindow(p, BuildStall, StoreWindowWidth, 940);
                    break;
                case PlaceKind.Dealer:
                    OpenPlaceWindow(p, BuildDealer, 1180, 760);
                    break;
                case PlaceKind.Station:
                    OpenPlaceWindow(p, BuildStation, 920, 790, holds: S.WalletReturnStation != p);
                    break;
                default:
                    if(S.HasRetailWholesale(p))OpenPlaceWindow(p,BuildRetailWholesale,StoreWindowWidth,940);
                    else OpenPlaceWindow(p, BuildNeighbour);
                    break;
            }
        }

        private void BuildHospital(Window w, Place hospital)
        {
            bool hasFlu = S.FluIllUntil > S.Clock.Now.TotalMinutes;
            bool canPay = S.Ledger.CanAfford(GameSession.OutpatientFee);
            Line(w.Content, GameText.Translate("门诊"), 22, Ui.Accent);
            Line(w.Content, GameText.Translate("健康") + " " + GameText.Format("{0:0.#} / {1:0.#}", S.Player.Health, S.Player.MaxHealth)
                + (hasFlu ? " · " + GameText.Translate("流感中") : ""), 18);
            Para(w.Content, GameText.Format("看诊耗时 {0} 分钟，可恢复最多 {1} 点健康并处理流感。",GameSession.OutpatientMinutes,GameSession.OutpatientHealthRecovery), 18);
            if (S.Player.DietHealthLoss > 0)
                Para(w.Content, GameText.Translate("饮食造成的健康上限损失需要住院恢复。"), 16, Ui.Warn);
            if (S.Player.Health >= S.Player.MaxHealth && !hasFlu)
                Para(w.Content, GameText.Translate("健康已满，仍可付费看诊。"), 16, Ui.Dim);
            Ui.Size(Ui.Button(w.Content, GameText.Format("支付 {0} 看诊",GameSession.OutpatientFee), () =>
            {
                if (S.ReceiveOutpatientCare()) CloseWindowSilently(w);
            }, 18, Ui.ButtonHot, canPay), -1, 46);
            if (!canPay)
                Para(w.Content, GameText.Format("现金不足，还差 {0}。",GameSession.OutpatientFee-S.Ledger.Balance), 17, Ui.Warn);
        }

        private bool UsesCityVenuePanel(Place place) => place.Business?.StartsWith("venue_") == true
            || S.CityActivities.Any(activity => activity.Active && activity.VenueId == place.Id
                && (S.IsCityActivityVenue(place) || GameSession.IsOutdoorMarketVisit(activity)
                    && (activity.State == CityActivityPhase.Running || S.PendingVenueActivity(place, activity.Id) != null)));

        public void OpenResidence(Place residence)
        {
            int residentCount = S.CityPeople.Count(person => person.HomePlaceId == residence.Id);
            float rosterHeight = Mathf.Clamp(residentCount * 66 + 8, 140, 410);
            float bodyHeight = Mathf.Max(220, rosterHeight + 42);
            OpenWindow(GameText.Format("住宅 · {0}",GameText.Translate(residence.Name)), 800, bodyHeight + 100, window =>
            {
                var row = Ui.Row(window.Content, bodyHeight, 14);
                var roster = Ui.Rect(row, "Residents");
                Ui.Size(roster, 250, -1);
                Ui.VList(roster, 8, 0);
                Line(roster, GameText.Translate("住户"), 20, Ui.Accent);
                var portraits = Ui.Scroll(roster, rosterHeight);
                var residents = S.CityPeople.Where(person => person.HomePlaceId == residence.Id).ToArray();
                var present = S.ResidentsAtHome(residence).Select(person => person.PersonId).ToHashSet();
                if (residents.Length == 0)
                    Para(portraits, GameText.Translate("暂无登记住户。"), 17, Ui.Dim);
                foreach (var resident in residents)
                {
                    string id = resident.PersonId;
                    bool atHome = present.Contains(id);
                    bool canTalk = atHome && S.CanTalkAtHomeDoor(residence, id);
                    var person = S.CityPerson(id);
                    if (person == null) continue;
                    var entry = Ui.Row(portraits, 58, 8);
                    var layout = entry.GetComponent<HorizontalLayoutGroup>();
                    layout.childForceExpandHeight = false;
                    layout.childAlignment = TextAnchor.MiddleLeft;
                    PortraitThumb(entry, id, 46, () => OpenResidentPortrait(residence, id, window), dimmed: !atHome);
                    var description = Ui.Rect(entry, "ResidentDetails");
                    Ui.Size(description, -1, -1, 1);
                    Ui.VList(description, 2, 0);
                    Line(description, GameText.Translate(person.Name)+" · "+GameText.Translate(atHome ? "在家" : "不在家"), 16, atHome ? Ui.Good : Ui.Dim);
                    Line(description, GameText.Format("{0} · 好感 {1}",GameText.Translate(canTalk ? "门口交谈" : "查看资料"), S.Relation(id)), 15, Ui.Dim);
                }

                var details = Ui.Rect(row, "Visit");
                Ui.Size(details, -1, -1, 1);
                Ui.VList(details, 10, 0);
                Line(details, GameText.Translate(residence.Name), 22, Ui.Accent);
                Para(details, GameText.Translate("点击在家住户的头像，可以在门口交谈。"), 16, Ui.Dim);
                string blocker = S.ClosedReason(residence);
                Para(details, GameText.Format("与至少一位住户的好感达到 {0}，且这位住户在家时，可以进屋拜访。",GameSession.HomeVisitMinRelation), 18);
                if (blocker != null) Para(details, GameText.Translate(blocker), 17, Ui.Warn);
                Ui.Size(Ui.Button(details, GameText.Translate("进屋拜访"), () =>
                {
                    if (S.NearbyPlace != residence || !S.EnterNearby())
                    {
                        window.Rebuild();
                        return;
                    }
                    window.Close();
                    OnEnteredPlace(residence);
                }, 18, Ui.ButtonHot, blocker == null), -1, 46).name = "ResidenceEnter";
            }, scrollContent: false);
        }

        private void OpenResidentPortrait(Place residence, string id, Window residenceWindow)
        {
            var session = S;
            if (OpeningMealRestricted || !session.TryStartHomeDoorConversation(residence, id))
            {
                OpenCityPersonProfile(id);
                return;
            }

            void EndConversation() => session.EndHomeDoorConversation(residence, id);
            residenceWindow.OnClosed += EndConversation;
            OpenPersonDialogue(id, parent: residenceWindow, onClosed: () =>
            {
                residenceWindow.OnClosed -= EndConversation;
                EndConversation();
            });
        }

        private void BuildListedOutletCompany(Window window, Place place)
        {
            string id = S.ListedOutletTicker(place);
            if (id == null) return;
            var header = Ui.Row(window.Content, 44, 12);
            Ui.Size(Ui.Label(header, GameText.Format("经营公司 {0}", S.ListedOutletBusinessName(place, GameText.Render)), 17), 0, 42, 1);
            if (S.ListedOutletStatus(id, GameText.Render) is string status)
                Ui.Size(Ui.Label(header, status, 16, color: Ui.Dim), 0, 42, 1);
            if (!S.StockPendingListing(id))
                Ui.Size(Ui.Button(header, GameText.Translate("查看公司证券"), () =>
                {
                    if (S.AppBlocker(PhoneApps.Securities) is string blocker) { Toast(blocker); return; }
                    window.Close();
                    OpenCityInvestments(id, companyProfile: true);
                }, 16), 154, 38);
        }

        private PartCategory _listedComputerCategory = PartCategory.Cpu;

        private void BuildListedComputerStore(Window window, Place place)
        {
            ShowAvailableCash(window);
            BuildListedOutletCompany(window, place);
            var categories = S.ListedComputerProducts.Select(part => part.Category).Distinct().ToArray();
            if (!categories.Contains(_listedComputerCategory)) _listedComputerCategory = categories[0];
            var tabs = Ui.Row(window.Content, 40, 4);
            StreetStoreButton(tabs, place, false);
            foreach (var category in categories)
            {
                var tab = Ui.Button(tabs, GameText.Translate(PartCatalog.CategoryName(category)),
                    () => { _listedComputerCategory = category; window.Rebuild(); },
                    15, Ui.SelectedButton(category == _listedComputerCategory));
                Ui.Size(tab, 0, 38, 1);
            }
            foreach (var part in S.ListedComputerProducts.Where(part => part.Category == _listedComputerCategory))
            {
                var row = Ui.Row(window.Content, 46, 8);
                int stock = S.ListedComputerStock(part);
                Ui.Size(Ui.Label(row, GameText.Translate(part.Name), 18), 0, 44, 1);
                Ui.Size(Ui.Label(row, GameText.Format("现货 {0} 件", stock), 16, color: stock > 0 ? Ui.Dim : Ui.Warn), 104, 44);
                Ui.Size(Ui.Button(row, GameText.Format("购买 · {0}", S.ListedComputerPrice(part)), () =>
                {
                    if (!S.BuyListedComputerPart(part)) return;
                    window.Rebuild();
                }, 16, Ui.ButtonHot, stock > 0), 180, 40);
            }
        }

        private Window OpenPlaceWindow(Place p, System.Action<Window, Place> build, float w = 640, float h = 520, bool holds = true, bool leaveOnClose = true, VenueSponsorView sponsor = null, string title = null)
        {
            bool isRaceTrack = RaceTracks.Get(p.Id) != null;
            bool fixedLayout = p.Kind == PlaceKind.Agency || p.Kind == PlaceKind.Garage || isRaceTrack || p.Id == GameSession.EnterpriseCenterId;
            bool closesAtDoor = leaveOnClose && p.Business == GameSession.PhoneBusiness;
            string PlaceCaption() => title == null ? LocalizedPlaceTitle(p.Id) : GameText.Translate(title);
            return OpenWindow(PlaceCaption(), w, h, win =>
            {
                if (S.CurrentPlace != p)
                {
                    win.Close();
                    return;
                }
                if (sponsor != null)
                {
                    BuildVenueSponsorHeader(win, p, sponsor);
                    if (BuildVenueSponsorPage(win, p, sponsor, win.Content)) return;
                }
                int contentBefore = win.Content.childCount;
                if (S.CompetitionOwnerAt(p) is string competitionOwner)
                    Ui.Size(Ui.Button(win.Content, S.IsMet(competitionOwner)
                        ? "和" + S.CityPerson(competitionOwner)?.Name + "聊聊" : "找老板聊聊",
                        () => OpenPersonDialogue(competitionOwner, p, win), 17), -1, 38);
                if (p.Id != "life_expo"&&p.Id!=GameSession.EnterpriseCenterId&&p.Kind!=PlaceKind.Garage&&p.Business!=GameSession.BankBusiness
                    && S.OnsiteActivityAt(p) == null)
                    BuildPlayerWorkEntry(win.Content, p, win);
                if (p.Id == GameSession.LifeFairPlace && (S.Flags.Contains("life:fair-invited") || S.LifeStall is { Done: false }))
                    Ui.Size(Ui.Button(win.Content, GameText.Translate("周末禾田集市"), OpenLifeFairStall, 17), -1, 38);
                if (S.HasRetailWholesale(p) && build!=BuildRetailWholesale && p.Business == Gifts.TobaccoBusiness) Ui.Size(Ui.Button(win.Content, GameText.Translate("批发进货（可供自己店铺销售）"), () => OpenRetailWholesale(p), 18, Ui.ButtonHot), -1, 40);
                RectTransform frame = null;
                if (!fixedLayout && S.VentureAt(p.Id) == null && !S.IsPlayerPropertyOccupied(p.Id))
                {
                    float bodyHeight = h - 170 - (win.Content.childCount - contentBefore) * 52;
                    bool scrollGoods = p.Kind == PlaceKind.Dealer || p.Kind == PlaceKind.Station || p.Id == "motor_scooter_mod";
                    frame = BuildRosterFrame(win, p, bodyHeight, scrollGoods, w >= StoreWindowWidth ? StoreRosterWidth : 210);
                }
                if (frame != null)
                {
                    RectTransform original = win.Content;
                    win.Content = frame;
                    // 构建中途出错也必须还原 Content，否则下次重建会把整页再嵌进上一次的残页里（越点越套娃）。
                    try { build(win, p); }
                    finally { win.Content = original; }
                }
                else build(win, p);
                win.TitleText.text = PlaceCaption();
                if (leaveOnClose)
                {
                    var panel=win.Root.Find("Panel");
                    if(panel.Find("LeavePlaceFooter")==null)
                    {
                        bool agency = p.Kind == PlaceKind.Agency;
                        var footer = Ui.Rect(panel, "LeavePlaceFooter").Anchor(0, 0, 1, 0, agency ? 14 : 16,
                            agency ? 12 : 10, agency ? 14 : 16, agency ? -58 : -50);
                        var leave = Ui.Button(footer, GameText.Format("离开{0}", LocalizedPlaceTitle(p.Id)), () =>
                        {
                            if (S.CurrentPlace != p || S.IsWorking) return;
                            if (closesAtDoor) win.Close();
                            else
                            {
                                CloseModalWindows();
                                _ctrl.LeaveCurrentPlace();
                            }
                        }, agency ? 21 : 17, agency ? Ui.ButtonSecondary : Ui.ButtonDanger);
                        if (agency) Ui.ButtonArtwork(leave, UiIcon.Door, size: 30, centered: true);
                        leave.GetComponent<RectTransform>().Fill().name = "LeavePlace";
                    }
                    var contentFrame = fixedLayout ? win.Content : (RectTransform)win.Content.parent.parent;
                    contentFrame.offsetMin = new Vector2(0, p.Kind == PlaceKind.Agency ? 70 : 58);
                }
            }, holds, true, onClosed: closesAtDoor ? () =>
            {
                if (S.CurrentPlace == p && !S.IsWorking) S.Leave();
            } : null, scrollContent: !fixedLayout);
        }

        private static Text Line(Transform parent, string text, int size = 19, Color? color = null)
        {
            if (Ui.IsEmptyStateText(parent, text, size, color)) return Ui.EmptyState(parent, text, size);
            Text t = Ui.Label(parent, text, size, TextAnchor.MiddleLeft, color);
            Ui.Size(t, -1, size + 12);
            if (size >= 20 || (size >= 16 && color == Ui.Warn)) t.fontStyle = FontStyle.Bold;
            return t;
        }

        /// <summary>多行说明：高度跟着换行撑开。</summary>
        private static Text Para(Transform parent, string text, int size = 16, Color? color = null) =>
            Ui.Label(parent, text, size, TextAnchor.UpperLeft, color);

        // ---------- 档口 ----------

        private void BuildStall(Window w, Place p)
        {
            BuildCarryStore(w,p);
        }

        // ---------- 车行 ----------

        private void BuildDealer(Window w, Place p)
        {
            BuildMotorDealer(w,p);
        }

        // ---------- 地铁 ----------

        private Window _metroTransition;

        private void BuildStation(Window w, Place p)
        {
            if (S.WalletReturnStation == p)
            {
                if (w.Holds)
                {
                    S.Time.Release();
                    w.Holds = false;
                }
                BuildWalletHandoff(w);
            }
            else w.RefreshContent = () =>
            {
                if (S.WalletReturnStation == p) w.RequestRebuild();
            };
            SectionBand(w.Content, GameSession.FirstChapterTrial ? "旧塔地铁" : "城市地铁 · 全站互通");
            Line(w.Content,$"票价 {GameSession.MetroFare}，约 {GameSession.MetroMinutes} 分钟。运营 6:00–23:00。",18,Ui.Dim);
            foreach(var destination in S.City.OfKind(PlaceKind.Station).Where(x=>x!=p))
            {
                var target=destination;
                string locked=S.DistrictAccessBlocker(target);
                if (GameSession.FirstChapterTrial && locked != null) continue;
                var button = Ui.Size(Ui.Button(w.Content,$"<b>{S.PlaceAddressCode(target)}</b> · {target.Name}" + (locked == null ? "" : " · 未开放"),
                    () => RideMetro(w, target),19,Ui.ButtonBg,locked==null),-1,64).Tip(locked??"乘地铁前往此站");
                var icon = DestinationIcon(button.transform, target);
                if (icon != null) Ui.UseCaptionIcon(button, icon);
                var label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.Anchor(0, 0, 1, 1, icon == null ? 14 : 64, 6, 14, 6);
            }
        }

        private void RideMetro(Window station, Place destination)
        {
            if (_metroTransition?.Closed == false) return;
            if (S.MetroTravelBlocker(destination.Id) is string blocker) { Toast(blocker); return; }
            if (CanAnimateUi) _ctrl.StartCoroutine(PlayMetroTransition(station, destination));
            else if (S.TakeMetro(destination.Id))
            {
                CloseWindowSilently(station);
                if (!S.IsGameOver && S.CurrentPlace == destination) OnEnteredPlace(destination);
            }
        }

        private IEnumerator PlayMetroTransition(Window station, Place destination)
        {
            var session = S;
            var transition = OpenWindow("地铁转场", 0, 0, _ => { }, closable: false, scrollContent: false,
                allowDuringOpeningMeal: true, showTitleBar: false, fullScreen: true, animateOpen: false);
            _metroTransition = transition;
            bool Active() => !transition.Closed && S == session;
            try
            {
                var screen = transition.Root;
                screen.SetParent(_tipCanvas.transform, false);
                screen.Fill();
                screen.GetComponent<Image>().color = Color.Lerp(Ui.ChromeWell, Color.black, .6f);
                var opacity = screen.gameObject.AddComponent<CanvasGroup>();
                var close = new UiReveal();
                close.Add(screen, 0, .18f, value => opacity.alpha = value);
                yield return close.Play();
                if (!Active() || station.Closed) yield break;

                var card = CreateTimeAdvanceCard(screen, ActivityProgressKind.Metro, out var title, out var progress);
                SetTimeAdvanceLayout(card, title, progress, true);
                title.text = "地铁行驶中";
                var journey = new UiReveal();
                journey.Add(progress.transform, 0, 1.25f, progress.SetProgress);
                yield return journey.Play();
                if (!Active() || station.Closed) yield break;

                if (session.TakeMetro(destination.Id))
                {
                    CloseWindowSilently(station);
                    if (session.CurrentPlace == destination && !session.IsGameOver) _ctrl.SnapCamera();
                }
                // Let the destination and player be rendered under the fully opaque curtain first.
                yield return null;
                if (!Active() || session.IsTimeAdvancing) yield break;

                var open = new UiReveal();
                open.Add(screen, 0, .28f, value => opacity.alpha = 1f - value);
                yield return open.Play();
            }
            finally
            {
                transition.Close();
                if (_metroTransition == transition) _metroTransition = null;
            }
            if (S == session && !session.IsGameOver && session.CurrentPlace == destination) OnEnteredPlace(destination);
        }

        private void OpenWalletReturnDestination()
        {
            var station = S.WalletReturnStation;
            if (station == null) return;
            CloseAllWindows();
            if (S.CurrentPlace == station) OnEnteredPlace(station);
            else if (!ResumeQuestTravel(station.Id)) S.BeginCityTravel(station.Id);
        }

        private void BuildWalletHandoff(Window w)
        {
            var banner = Ui.Size(Ui.FlatPanel(w.Content, "WalletReturnBanner", Ui.SelectionSurface, Ui.SelectionEdge), -1, 38);
            banner.raycastTarget = false;
            var title = Ui.Label(banner.transform, GameText.Translate("归还钱包"), 19);
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.Anchor(0, 0, 0, 1, 12, 0, -110, 0);
            var status = Ui.Label(banner.transform, "", 16);
            status.name = "WalletWaitStatus";
            status.rectTransform.Anchor(0, 0, 1, 1, 120, 0, 12, 0);
            var actions = Ui.Row(w.Content, 38, 6);
            string owner = S.WalletReturnOwnerName;
            var resume = Ui.Size(Ui.Button(w.Content, "继续等候", () => S.Time.SetPaused(false), 16, Ui.ButtonHot), -1, 38);
            resume.name = "WalletResumeWait";
            Button toOwner = null;
            if (owner != null)
            {
                toOwner = Ui.Size(Ui.Button(actions, "还给" + owner, () => Complete(true), 16, Ui.ButtonHot), -1, 38, 1);
                toOwner.name = "WalletReturnOwner";
            }
            var toDesk = Ui.Size(Ui.Button(actions, GameText.Translate("交给服务台"), () => Complete(false), 16, Ui.ButtonBg), -1, 38, 1);
            toDesk.name = "WalletReturnDesk";
            w.RefreshContent = Refresh;
            Refresh();

            void Refresh()
            {
                if (S.CurrentPlace != S.WalletReturnStation)
                {
                    w.RequestRebuild();
                    return;
                }
                int left = S.WalletWaitLeft;
                bool ownerHere = S.WalletOwnerAtStation;
                bool ready = left == 0;
                bool canReturnToOwner = ready && ownerHere && toOwner != null;
                status.text = left > 0 ? $"在站内等候 · 还需 {left} 分钟"
                    : owner == null ? "站务员可以登记失物。"
                    : ownerHere ? owner + "已到站，可以当面归还。" : "失主还没到站，可以继续等或交给服务台。";
                resume.gameObject.SetActive(S.Time.IsUserPaused && (left > 0 || owner != null && !ownerHere));
                Ui.SetButtonFill(resume, ready ? Ui.ButtonBg : Ui.ButtonHot);
                toDesk.interactable = ready;
                Ui.SetButtonFill(toDesk, ready && !canReturnToOwner ? Ui.ButtonHot : Ui.ButtonBg);
                if (toOwner != null) toOwner.interactable = canReturnToOwner;
            }

            void Complete(bool giveToOwner)
            {
                if (!S.HandOverWallet(giveToOwner)) return;
                if (!w.Holds)
                {
                    S.Time.Hold();
                    w.Holds = true;
                }
                w.Rebuild();
            }
        }

        /// <summary>关窗口但不触发"离开地点"。</summary>
        private void CloseWindowSilently(Window w)
        {
            w.OnClosed = null;
            CloseWindow(w);
        }

        internal void OpenShopfront(Place place, string reason)
        {
            OpenWindow(LocalizedPlaceTitle(place), 620, 330, w =>
            {
                Para(w.Content, reason, 18);
                if (S.IsMyShop(place)) return;
                Line(w.Content, $"{GameSession.SizeName(place.Size)} · {PCShopSell.Core.Shop.RealEstate.SizeArea(place.Size)}", 17, Ui.Dim);
                if (S.AtPlayerWorkOffer(place) || S.WorkPlace == place) BuildPlayerWorkEntry(w.Content, place, w);
                if (S.IsPendingShop(place) || PreferredAgency(place) is not Place agency) return;
                Ui.Size(Ui.Button(w.Content, "前往房产中介", () =>
                {
                    w.Close();
                    _ctrl.GoToPlace(agency);
                }, 17, Ui.ButtonHot), -1, 52);
            }, scrollContent: false, fitContent: true);
        }

        private void BuildNeighbour(Window w, Place p)
        {
            if (p.Id == S.ParkPlaceId)
            {
                Line(w.Content, "电脑乐园", 22, Ui.Accent);
                Para(w.Content, S.Clock.Today.TotalDays < S.ParkReadyDay ? $"公共区域正在改造，还有 {S.ParkReadyDay - S.Clock.Today.TotalDays} 天开放铺位。" : "园区已开放。选择铺位招商，调整不同业态之间的位置，在资产页查看门店收支。", 18);
                Ui.Size(Ui.Button(w.Content, "查看园区布局", () => OpenBusinessSection(6), 18, Ui.ButtonHot), -1, 42);
                return;
            }
            var venture = S.VentureAt(p.Id);
            if (venture != null || S.IsPlayerPropertyOccupied(p.Id))
            {
                Line(w.Content, LocalizedPlaceTitle(p), 22, Ui.Accent);
                Para(w.Content, venture != null ? "这是你委托店长经营的门店。日常收支留在门店周转金中，可从「我的资产 → 商铺」查看。" :
                    "已购 · " + OwnedPropertyStatus(p) + "。可从「我的资产 → 商铺」管理出租。", 18);
                Ui.Size(Ui.Button(w.Content, "管理这处资产", () => { if (venture != null) OpenBusinessSection(3, p.Id); else OpenCityProperty(p); }, 18, Ui.ButtonHot), -1, 42);
                return;
            }
            if (S.IsVacant(p))
            {
                Line(w.Content, $"卷帘门拉着，门上贴着“{GameSession.VacantTitle}”。", 19);
                Line(w.Content, $"规格：{GameSession.SizeName(p.Size)}（{PCShopSell.Core.Shop.RealEstate.SizeArea(p.Size)}），离地铁站约 {S.StationDistance(p):0} 米。", 18, Ui.Dim);
                Line(w.Content, "联系人：安居房产·旧塔店。想租就去中介那里签约。", 18, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, "去房产中介", () =>
                {
                    w.Close();
                    _ctrl.GoToPlace(PreferredAgency(p));
                }, 19, Ui.ButtonHot), -1, 46);
                return;
            }
            Line(w.Content, $"邻居的店：{p.Business}");
            string size = p.Size == PCShopSell.Core.Shop.ShopSize.Large ? "大（216㎡）" : p.Size == PCShopSell.Core.Shop.ShopSize.Medium ? "中（108㎡）" : "小（48㎡）";
            Line(w.Content, "规格：" + size, 18, Ui.Dim);
            if (p.Business == "电脑") Line(w.Content, "同行。老板瞥了你一眼，没说话。", 18, Ui.Dim);
            else Line(w.Content, "生意不错。以后也许能在这里认识些人。", 18, Ui.Dim);
        }

        // ---------- 行情 ----------

        private void BuildHardwareMarketNews(Window w)
        {
            Line(w.Content, "电脑配件行情", 18, Ui.Accent);
            string Factor(MacroFactor factor) => $"{HardwareMarket.FactorName(factor)} {S.Market.FactorValue(factor):+0.00;-0.00;0.00}";
            Line(w.Content, $"{Factor(MacroFactor.Crypto)} · {Factor(MacroFactor.AiDemand)}", 16, Ui.Dim);
            var header = Ui.Row(w.Content, 28);
            Ui.Size(Ui.Label(header, GameText.Translate("配件"), 16, color: Ui.Dim), -1, 28, 1);
            foreach (string label in new[] { "较常态报价", "库存" }) EconomicStoreCell(header, label, Ui.Dim);
            foreach (PartCategory category in PartCatalog.Categories)
            {
                var row = Ui.Row(w.Content, 30);
                Ui.Size(Ui.Label(row, PartCatalog.CategoryName(category), 17), -1, 30, 1);
                double change = (S.Market.Index(category) - 1) * 100;
                var parts = PartCatalog.All.Where(part => part.Category == category).ToArray();
                EconomicStoreCell(row, PriceMovement(change), PriceMovementColor(change));
                EconomicStoreCell(row, parts.Sum(part => S.PlayerShop.Stock.CountAll(part)).ToString(), Ui.TextColor);
            }
            if (S.Player.Intelligence >= 30)
                Line(w.Content, "币圈主要影响显卡，AI 需求影响内存与显卡，新品上市压低旧 CPU 和主板。", 15, Ui.Dim);
            Line(w.Content, "硬件新闻", 18, Ui.Accent);
            foreach (NewsItem news in S.Market.News.Reverse().Take(20))
                Line(w.Content, $"<color=#655E52>{news.Date}</color>  {news.Headline}", 17);
            if (S.Market.News.Count == 0) Line(w.Content, "暂无硬件新闻。", 16, Ui.Dim);
            BuildTipsSection(w);
        }

        // ---------- 菜单 ----------

        public void OpenSystemPanel()
        {
            OpenWindow(L("game_menu"), 620, 740, w =>
            {
                MenuTitle(w, "game_menu");
                var layout = w.Content.GetComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(17, 17, 17, 17);
                layout.spacing = 10;
                Entry("resume", w.Close, UiIcon.Play, Ui.ButtonHot);
                Entry(S.CanSave ? "save" : "cannot_save", OpenSaveMenu, UiIcon.Save, enabled: S.CanSave);
                Entry("load", () => OpenLoadMenu(), UiIcon.Folder, enabled: SaveStore.Exists);
                Entry("settings", OpenSettingsMenu, UiIcon.Settings);
                if (CanShowWorkshopMenu)
                    Entry("workshop", OpenWorkshopManager, UiIcon.Workbench);
                Entry("help", OpenHelpMenu, UiIcon.Help);
                Entry("about", OpenAboutMenu, UiIcon.About);
                Entry("return_title", () => ShowMainMenu(true), UiIcon.Door);
                Entry("quit", OpenQuitMenu, UiIcon.Power, Ui.ButtonDanger);

                void Entry(string key, System.Action select, UiIcon icon, Color? fill = null, bool enabled = true)
                {
                    var control = Ui.Size(Ui.Button(w.Content, L(key), select, 25, fill, enabled), -1, 65);
                    Ui.ButtonArtwork(control, icon, size: 44);
                }
            }, systemWindow: true, fitContent: true);
        }

        private int _ledgerPeriod, _ledgerFilter, _ledgerPage;
        private int _ledgerDay;

        private void OpenLedger()
        {
            _ledgerDay = S.Clock.Today.TotalDays;
            _ledgerPage = 0;
            OpenWorkspace("ledger", "ledger", "现金流水", 1040, 880, w =>
            {
                int today = S.Clock.Today.TotalDays;
                int span = _ledgerPeriod == 0 ? 1 : _ledgerPeriod == 1 ? 7 : 30;
                int start = _ledgerDay / span * span;
                int end = System.Math.Min(today, start + span - 1);
                var from = new PCShopSell.Core.Time.GameDate(start);
                var to = new PCShopSell.Core.Time.GameDate(end);
                var periods = Ui.Row(w.Content, 40);
                string[] names = { "按天", "按周", "按月" };
                for (int i = 0; i < names.Length; i++)
                {
                    int period = i;
                    Ui.Tab(periods, GameText.Translate(names[i]), () => { _ledgerPeriod = period; _ledgerPage = 0; w.Rebuild(); }, i == _ledgerPeriod);
                }
                var dates = Ui.Row(w.Content, 42);
                Ui.Size(Ui.Button(dates, GameText.Translate(_ledgerPeriod == 0 ? "上一天" : _ledgerPeriod == 1 ? "上一周" : "上一月"), () =>
                { _ledgerDay = System.Math.Max(0, start - span); _ledgerPage = 0; w.Rebuild(); }, 17, Ui.ButtonBg, start > 0), 136);
                Ui.Size(Ui.Label(dates, span == 1 ? LocalizedDate(from) : LocalizedDate(from) + " — " + LocalizedDate(to), 18, TextAnchor.MiddleCenter), -1, -1, 1);
                Ui.Size(Ui.Button(dates, GameText.Translate(_ledgerPeriod == 0 ? "下一天" : _ledgerPeriod == 1 ? "下一周" : "下一月"), () =>
                { _ledgerDay = start + span; _ledgerPage = 0; w.Rebuild(); }, 17, Ui.ButtonBg, start + span <= today), 136);
                Ui.Size(Ui.Button(dates, GameText.Translate("回到当前"), () => { _ledgerDay = today; _ledgerPage = 0; w.Rebuild(); }, 17), 146);

                var entries = S.Ledger.Entries.Where(e => e.IsPlayerCash && e.Amount != Money.Zero
                    && e.Date >= from && e.Date <= to).ToList();
                var dailyIncome = new long[end - start + 1];
                var dailyExpense = new long[dailyIncome.Length];
                foreach (var entry in entries)
                {
                    int day = entry.Date.TotalDays - start;
                    if (entry.Amount.IsPositive) dailyIncome[day] += entry.Amount.Cents;
                    else dailyExpense[day] -= entry.Amount.Cents;
                }
                Money income = Money.FromCents(dailyIncome.Sum());
                Money expense = Money.FromCents(dailyExpense.Sum());
                var totals = Ui.Row(w.Content, 68, 8);
                foreach (var (name, amount, tint) in new[]
                {
                    ("现金流入", income, Ui.Good), ("现金流出", expense, Ui.Warn),
                    ("钱包净变动", income - expense, Ui.Accent), ("当前现金", S.Ledger.Balance, Ui.TextColor)
                })
                {
                    var metric = Ui.Size(Ui.FlatPanel(totals, "LedgerTotal", Ui.FlatWell), 0, 68, 1);
                    var padding = Ui.VList(metric.rectTransform, 0, 8);
                    padding.padding = new RectOffset(14, 14, 8, 8);
                    Ui.Size(Ui.Label(metric.transform, GameText.Translate(name), 17, color: Ui.Dim), -1, 21);
                    var value = Ui.Size(Ui.Label(metric.transform, GameText.CompactAmount(amount), 25, color: tint), -1, 31)
                        .FullAmountTip(amount);
                    value.fontStyle = FontStyle.Bold;
                    value.resizeTextForBestFit = true;
                    value.resizeTextMinSize = 20;
                    value.resizeTextMaxSize = 25;
                    value.verticalOverflow = VerticalWrapMode.Truncate;
                }
                var legend = Ui.Row(w.Content, 34);
                Ui.Size(Ui.Label(legend, GameText.Translate("钱包流水 · 含内部调拨"), 20), 0, -1, 1).fontStyle = FontStyle.Bold;
                Ui.Size(Ui.Label(legend, "● " + GameText.Translate("流入"), 15, TextAnchor.MiddleRight, Ui.Good), 116);
                Ui.Size(Ui.Label(legend, "● " + GameText.Translate("流出") + "  ·  ¥", 15, TextAnchor.MiddleRight, AssetTrendGraphic.ExpenseColor), 144);
                var chart = Ui.Size(Ui.Rect(w.Content, "LedgerCashTrend"), -1, 180);
                chart.gameObject.AddComponent<AssetTrendGraphic>().Initialize(dailyIncome, dailyExpense, start, compact: false, groupedBars: true);

                var filters = Ui.Row(w.Content, 36);
                string[] filterNames = { "全部明细", "只看流入", "只看流出" };
                for (int i = 0; i < filterNames.Length; i++)
                {
                    int filter = i;
                    Ui.Tab(filters, GameText.Translate(filterNames[i]), () => { _ledgerFilter = filter; _ledgerPage = 0; w.Rebuild(); }, i == _ledgerFilter, 240);
                }
                var filtered = entries.Where(e => _ledgerFilter == 0 || (_ledgerFilter == 1 ? e.Amount.IsPositive : e.Amount.IsNegative)).Reverse().ToList();
                const int pageSize = 40;
                int pages = System.Math.Max(1, (filtered.Count + pageSize - 1) / pageSize);
                _ledgerPage = System.Math.Min(_ledgerPage, pages - 1);
                var nav = Ui.Row(w.Content, 34);
                Ui.Size(Ui.Button(nav, GameText.Translate("上一页"), () => { _ledgerPage--; w.Rebuild(); }, 16, Ui.ButtonBg, _ledgerPage > 0), 130);
                Ui.Size(Ui.Label(nav, GameText.Format("共 {0} 笔 · 第 {1}/{2} 页",filtered.Count,_ledgerPage + 1,pages), 16, TextAnchor.MiddleCenter), -1, -1, 1);
                Ui.Size(Ui.Button(nav, GameText.Translate("下一页"), () => { _ledgerPage++; w.Rebuild(); }, 16, Ui.ButtonBg, _ledgerPage + 1 < pages), 130);
                RectTransform list = PhoneFlexibleScroll(w.Content, "LedgerEntries");
                var content = w.Content;
                w.Content = list;
                try { BuildEventChangeRefunds(w); }
                finally { w.Content = content; }
                if (filtered.Count == 0) Line(list, GameText.Translate("这段时间没有符合条件的收支记录。"), 18, Ui.Dim);
                foreach (var e in filtered.Skip(_ledgerPage * pageSize).Take(pageSize))
                {
                    string sign = e.Amount.IsPositive ? "+" : "";
                    var entry = Ui.FlatPanel(list, "LedgerEntry", Ui.FlatWell).rectTransform;
                    Ui.VList(entry, 4, 8);
                    var header = Ui.Row(entry, 30);
                    Ui.Size(Ui.Label(header, LocalizedDate(e.Date) + "  " + GameText.Translate(e.Category), 18), 0, 30, 1);
                    Ui.Size(Ui.Label(header, sign + GameText.CompactAmount(e.Amount), 20, TextAnchor.MiddleRight,
                        e.Amount.IsNegative ? Ui.Warn : Ui.Good), 120).FullAmountTip(e.Amount);
                    var details = Ui.Row(entry, -1, 8);
                    var memo = Ui.Label(details, GameText.Dialogue(e.Memo) ?? string.Empty, 17, TextAnchor.UpperLeft, Ui.Dim);
                    Ui.Size(memo, 0, -1, 1);
                    Ui.Size(Ui.Label(details, GameText.Format("该笔后现金 {0}", GameText.CompactAmount(e.BalanceAfter)),
                        17, TextAnchor.UpperRight, Ui.Dim), 200).FullAmountTip(e.BalanceAfter);
                }
            }, scrollContent: false);
        }

        public void ShowGameOver()
        {
            OpenWindow("游戏结束", 600, 340, w =>
            {
                Line(w.Content, S.GameOverReason, 21);
                Line(w.Content, $"坚持到了 {S.Clock.Today}。", 18, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, "重新开始", () => _ctrl.NewGame(), 20, Ui.ButtonHot), -1, 50);
                Ui.Size(Ui.Button(w.Content, L("load"), () => OpenLoadMenu(false), 20, Ui.ButtonSecondary, SaveStore.Exists), -1, 50);
            }, true, false);
        }

        public void ShowStartChoice() => ShowMainMenu();
    }
}
