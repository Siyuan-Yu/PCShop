using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private string _agencySelectedId;
        private bool _agencyResidential;
        private string _agencyMapDistrictId;
        private string _agencyQuotePlaceId;
        private bool _agencyPurchaseSelected;
        private AgencyStreetMap.ViewState _agencyViewState = new AgencyStreetMap.ViewState();
        private static readonly Color AgencyPaper = Ui.PanelBg2;
        private static readonly Color AgencyInk = Ui.TextColor;
        private static readonly Color AgencyMuted = Ui.Dim;
        private static readonly Color AgencyFuture = Ui.Accent;
        private static string AgencyDiscountPercent(int rapport) => $"{RealEstate.AgentDiscount(rapport) * 100:0.#}%";
        private static string NewShopHours => $"{Ui.Hm(ShopSimulation.DefaultOpenMinute)}–{Ui.Hm(ShopSimulation.DefaultCloseMinute)}";

        // Selection is local UI state. Looking at a property never moves the player or signs a lease.
        private void BuildAgency(Window w, Place agency)
        {
            if(_agencyMapDistrictId!=agency.Id){_agencyMapDistrictId=agency.Id;_agencyViewState=new AgencyStreetMap.ViewState();_agencyMyProperties=false;}
            var versions = Ui.Row(w.Content, 42, 8);
            Ui.Size(Ui.Button(versions,GameText.Translate("商铺"),()=>{_agencyMyProperties=false;_agencyResidential=false;w.Rebuild();},21,Ui.SelectedButton(!_agencyMyProperties&&!_agencyResidential)),-1,42,1).name="AgencyCommercialTab";
            Ui.Size(Ui.Button(versions,GameText.Translate("住宅"),()=>{_agencyMyProperties=false;_agencyResidential=true;w.Rebuild();},21,Ui.SelectedButton(!_agencyMyProperties&&_agencyResidential)),-1,42,1).name="AgencyResidentialTab";
            Ui.Size(Ui.Button(versions,GameText.Translate("我的房产"),()=>{_agencyMyProperties=true;_agencyMyResidences=_agencyResidential;w.Rebuild();},21,
                Ui.SelectedButton(_agencyMyProperties)),-1,42,1).name="AgencyOwnedTab";
            System.Action refreshProperty = null;
            BuildAgencyHeader(w, agency, () => refreshProperty?.Invoke());
            if (_agencyMyProperties)
            {
                BuildAgencyOwnedProperties(w, agency);
                return;
            }
            if (_agencyResidential)
            {
                refreshProperty = BuildResidentialAgency(w, agency);
                return;
            }
            var units = AgencyStreetMap.DistrictPlaces(S,agency);
            if (!units.Any(p => p.Id == _agencySelectedId))
                _agencySelectedId = S.Listings.Where(l => S.AgencyServes(agency, S.ListingPlace(l)))
                    .OrderBy(l => S.LookingForFirstShop && l.PlaceId==S.City.PlayerShop().Id ? 0 : 1)
                    .ThenBy(l => S.LeaseBlocker(l) == null ? 0 : 1)
                    .ThenBy(l => l.OpenDay).ThenBy(l => l.Rent.Cents).FirstOrDefault()?.PlaceId
                    ?? agency.Id;

            var (map, detail) = AgencyPropertyColumns(w.Content, "AgencyMap", "AgencyDetail");
            void RefreshProperty()
            {
                Ui.Clear(detail);
                Place selected = units.FirstOrDefault(p => p.Id == _agencySelectedId);
                if (selected != null) BuildAgencyDetail(detail, selected, System.Array.IndexOf(units, selected) + 1, w);
            }
            BuildAgencyMap(map, units, w, agency, RefreshProperty);
            RefreshProperty();
            refreshProperty = RefreshProperty;
        }

        private void BuildAgencyHeader(Window w, Place agency, System.Action refreshProperty)
        {
            var header = Ui.Row(w.Content, 62, 12);
            var agent = S.AgencyAgent(agency);
            Button talk = null;
            if (agent != null)
            {
                var portrait = Ui.Rect(header, "AgentPortrait");
                Ui.Size(portrait, 40, 54);
                var image = FitPortrait(portrait, agent.Id);
                talk = image.gameObject.AddComponent<Button>();
                talk.targetGraphic = image;
                talk.Tip(GameText.Format(CanTalkToScenePerson(agent.Id) ? "和{0}交谈" : "查看{0}的资料",GameText.Translate(agent.Name)));
            }
            var district=S.City.AgencyDistrictFor(agency.StreetId);
            string coverage = district == null ? GameText.Translate(S.City.StreetName(agency.StreetId))
                : string.Join(GameText.Translate("、"), district.streets.Select(street => GameText.Translate(S.City.StreetName(street))));
            var summary = Ui.Size(Ui.Label(header, "", 20), -1, 62, 1);
            RefreshSummary();
            if (talk != null)
                talk.onClick.AddListener(() => OpenPersonDialogue(agent.Id, agency, onClosed: () =>
                {
                    if (w.Closed || summary == null) return;
                    RefreshSummary();
                    refreshProperty();
                }));

            void RefreshSummary()
            {
                int rapport = S.AgencyRapport(agency);
                string detail = _agencyResidential ? GameText.Format("当前住处：{0}",LocalizedPlaceTitle(S.Home.Id))
                    : agent == null ? GameText.Translate("按标准中介费办理")
                    : GameText.Format("熟悉度 {0} · 中介费减免 {1}",rapport,AgencyDiscountPercent(rapport));
                string coverageLine = agent == null ? GameText.Format("负责：{0}",coverage)
                    : GameText.Format("负责人 {0} · 负责：{1}",GameText.Translate(agent.Name),coverage);
                summary.text = GameText.Format("<b>{0} · 本片区房源</b>　现金 {1}\n<size=16>{2}\n<color=#655E52>{3}</color></size>",
                    GameText.Translate(S.City.AgencyCoverageName(agency)), S.Ledger.Balance, coverageLine, detail);
            }

            if (_agencyMyProperties || _agencyResidential || S.DistrictAccessBlocker(agency) != null) return;
            if (agency.Id == GameSession.PachinkoTransferAgencyId && S.PachinkoTransferUnlocked)
            {
                var place = S.City.GetPlace(CityLifeCatalog.PachinkoVenue);
                if (!S.IsOwnedVenue(place))
                    Ui.Size(Ui.Button(header, GameText.Format("购买{0}",LocalizedPlaceTitle(place.Id)), () => OpenPachinkoTransfer(w), 17, Ui.ButtonHot), 150)
                        .name = "AgencyBuyPachinko";
            }
            if (!BusinessUnlocked) return;
            void OpenSection(int section)
            {
                var business = OpenBusinessSection(section);
                business.OnClosed += w.RequestRebuild;
            }
            var localListings = S.Listings.Where(l => S.City.HasPlace(l.PlaceId) && S.AgencyServes(agency, S.ListingPlace(l))).ToArray();
            bool CanOpen(VentureDef kind) => localListings.Any(l => S.VentureBlocker(l.PlaceId, kind.Id) == null);
            int openableKind = CanOpen(Ventures.All[_ventureKind]) ? _ventureKind : System.Array.FindIndex(Ventures.All, CanOpen);
            if (openableKind >= 0)
            {
                Ui.Size(Ui.Button(header, GameText.Translate("委托店长开店"), () => { _ventureKind = openableKind; OpenSection(3); }, 16), 155)
                    .name = "AgencyOpenVenture";
            }
            bool canUsePark = S.HasPark ? S.AgencyServes(agency, S.City.GetPlace(S.ParkPlaceId))
                : localListings.Any(l => S.ParkPurchaseBlocker(l) == null);
            if (canUsePark)
                Ui.Size(Ui.Button(header, GameText.Translate(S.HasPark ? "园区管理" : "园区筹建"), () => OpenSection(6), 16), 135)
                    .name = "AgencyOpenPark";
        }

        private void OpenPachinkoTransfer(Window agencyWindow)
        {
            var place = S.City.GetPlace(CityLifeCatalog.PachinkoVenue);
            bool alreadyOwnsProperty = S.PropertyAt(place.Id) != null;
            string blocker = S.PachinkoPurchaseBlocker;
            OpenWindow("购买" + place.Name, 580, 300, w =>
            {
                Para(w.Content, $"{place.Name} · {S.City.StreetName(place.StreetId)}", 20);
                Para(w.Content, "随店交付三台机台。接手后可在店内设置机台返奖和营业时间。", 17);
                if (blocker != null) Para(w.Content, blocker, 17, Ui.Accent);
                var row = Ui.Row(w.Content, 44, 8);
                Ui.Size(Ui.Button(row, GameText.Translate("返回"), w.Close, 17), -1, 44, 1);
                string action = alreadyOwnsProperty ? "确认自营" : $"确认购买 · {GameSession.PachinkoTransferPrice}";
                Ui.Size(Ui.Button(row, action, () =>
                {
                    if (!S.PurchasePachinko()) return;
                    w.Close();
                    agencyWindow.Rebuild();
                }, 17, Ui.ButtonHot, blocker == null), -1, 44, 2);
            }, fitContent: true);
        }

        private static (RectTransform map, RectTransform detail) AgencyPropertyColumns(Transform parent, string mapName, string detailName)
        {
            var body = Ui.Row(parent, 740, 14);
            body.GetComponent<LayoutElement>().preferredHeight = -1;
            var layout = body.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            var map = Ui.Panel(body, mapName, Ui.PanelBg2).rectTransform;
            Ui.Size(map, 1120, 740);
            map.GetComponent<LayoutElement>().minWidth = 1120;
            var detailPanel = Ui.Panel(body, detailName, Ui.PanelBg2).rectTransform;
            Ui.Size(detailPanel, -1, -1, 1).GetComponent<LayoutElement>().minHeight = 740;
            Ui.VList(detailPanel, 8, 10);
            return (map, detailPanel);
        }

        private static void AgencyPropertyHeading(Transform parent, string title, string status)
        {
            var heading = Ui.Size(Ui.Label(parent, $"<b>{title}</b>", 23), -1, 32);
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 17;
            heading.resizeTextMaxSize = 23;
            Ui.Size(Ui.Label(parent, GameText.Dialogue(status), 17, color: Ui.Accent), -1, 22);
        }

        private static RectTransform AgencyPropertyCard(Transform parent, string name)
        {
            var card = Ui.FlatPanel(parent, name, Ui.PanelBg).rectTransform;
            Ui.VList(card, 6, 12);
            return card;
        }

        private static RectTransform AgencyPropertySummary(Transform parent, RoomSpec room)
        {
            var row = Ui.Row(parent, 110, 12);
            BuildAgencyFloorPlan(row, room);
            var info = Ui.Size(Ui.Rect(row, "AgencyPropertyFacts"), 0, 110, 1);
            Ui.VList(info, 3, 0).childAlignment = TextAnchor.MiddleLeft;
            return info;
        }

        private bool AgencyPurchaseMode(Transform card, Place place, System.Action rebuild, bool hasRental, bool hasPurchase)
        {
            if (_agencyQuotePlaceId != place.Id)
            {
                _agencyQuotePlaceId = place.Id;
                _agencyPurchaseSelected = !hasRental;
            }
            if (!hasRental || !hasPurchase) return hasPurchase;

            var modes = Ui.Row(card, 40, 6);
            Ui.Size(Ui.Button(modes, GameText.Translate("办理租赁"), () => { _agencyPurchaseSelected = false; rebuild(); },
                17, Ui.SelectedButton(!(_agencyPurchaseSelected))), 0, 40, 1).name = "AgencyRentMode";
            Ui.Size(Ui.Button(modes, GameText.Translate("全款购买"), () => { _agencyPurchaseSelected = true; rebuild(); },
                17, Ui.SelectedButton(_agencyPurchaseSelected)), 0, 40, 1).name = "AgencyPurchaseMode";
            return _agencyPurchaseSelected;
        }

        private void AgencyPaymentSummary(Transform card, Money cost, string actionLabel, System.Action action,
            string name = null, string blocker = null)
        {
            Ui.Size(Ui.Panel(card, "AgencyPaymentDivider", Ui.Edge), -1, 1);
            var total = Ui.Row(card, 34);
            Ui.Size(Ui.Label(total, $"<b>{GameText.Translate(cost.IsNegative ? "本次净收" : "本次实付")}</b>", 22, color: Ui.Accent), 0, 34, 1);
            Ui.Size(Ui.Label(total, $"<b>{cost.Abs()}</b>", 24, TextAnchor.MiddleRight, Ui.Accent), 210, 34);
            Money remaining = S.Ledger.Balance - cost;
            bool cashShort = cost.IsPositive && remaining.IsNegative;
            Line(card, cashShort ? GameText.Format("现金还差 {0}", remaining.Abs()) : GameText.Format("办理后余额 {0}", remaining),
                17, remaining.IsNegative ? Ui.Warn : Ui.Good);
            if (blocker != null && (!cashShort || !blocker.StartsWith("现金", System.StringComparison.Ordinal)))
                Para(card, GameText.Translate(blocker), 16, Ui.Warn);
            var button = Ui.Size(Ui.Button(card, GameText.Translate(actionLabel), action, 18, Ui.ButtonHot, blocker == null), -1, 46);
            if (name != null) button.name = name;
        }

        private ShopListing AgencyListing(Place p) => S.Listings.FirstOrDefault(l => l.PlaceId == p.Id);

        private string AgencyStatus(Place p, ShopListing listing)
        {
            if (p.Kind == PlaceKind.Agency) return p == S.CurrentPlace ? "房产中介 · 你在这里" : "房产中介";
            if (OwnsPropertyAt(p)) return GameText.Format("已购 · {0}",GameText.Translate(OwnedPropertyStatus(p)));
            if (S.IsPendingShop(p)) return GameText.Format("已租 · {0}",GameText.Translate(S.ShopHandoverText(S.PendingLease.StartDay)));
            if (LeasesPropertyAt(p)) return "已租 · 经营";
            if (!GameSession.IsCommercialPremises(p)) return "不开放租购";
            if (listing == null) return "未挂牌出租 · 暂不可租";
            return S.IsAdvance(listing) ? S.ShopHandoverText(listing.OpenDay) : "正在出租";
        }

        private Color? AgencyPropertyMapColor(Place p)
        {
            if (OwnsPropertyAt(p)) return PropertyOwnedColor;
            if (LeasesPropertyAt(p)) return PropertyRentedColor;
            var listing = AgencyListing(p);
            if (listing == null || S.IsMyShop(p) || S.IsPendingShop(p) || S.VentureAt(p.Id) != null) return null;
            return S.IsAdvance(listing) ? AgencyStreetMap.RentalUpcoming : AgencyStreetMap.RentalAvailable;
        }

        private void BuildAgencyDetail(RectTransform parent, Place p, int number, Window w)
        {
            ShopListing l = AgencyListing(p);
            bool mine = S.IsMyShop(p);
            var overview = AgencyPropertyCard(parent, "AgencyPropertyOverview");
            AgencyPropertyHeading(overview, $"{number:00}　{(mine ? LocalizedPlaceTitle(p.Id) : l != null ? LocalizedUnitName(p) : GameText.Translate(p.Name))}", AgencyStatus(p, l));
            if (p.Kind == PlaceKind.Agency)
            {
                Para(overview, GameText.Translate("中介办事处不开放租购。"), 18, Ui.Dim);
                return;
            }
            string blocked = GameSession.CommercialPremisesBlocker(p);
            if (blocked != null && !OwnsPropertyAt(p) && !LeasesPropertyAt(p))
            {
                Para(overview, blocked + "。", 18, Ui.Dim);
                return;
            }
            bool dedicatedVenue = S.IsDedicatedVenue(p);
            var facts = AgencyPropertySummary(overview, RoomSpec.ForShop(p.Size));
            string sizeLabel = p.Size == ShopSize.Large ? "大型店铺" : p.Size == ShopSize.Medium ? "中型店铺" : "小型店铺";
            Line(facts, GameText.Translate(sizeLabel), 27, Ui.Accent).name = "AgencyShopSize";
            Line(facts, GameText.Format("面积 {0}",GameText.Translate(RealEstate.SizeArea(p.Size))), 17, Ui.Dim);
            if (!dedicatedVenue)
                Para(facts, GameText.Format("{0} 个货架 · {1} 名员工",GameSession.ShelfLimit(p.Size),GameSession.StaffLimit(p.Size)), 16, Ui.Dim);
            else
                Para(facts, GameText.Format("专用场地 · {0}",GameText.Translate(S.VenueBusinessName(p))), 16, Ui.Dim);
            var overviewActions = Ui.Row(overview, 38, 8);
            var entrants = S.ExpectedDailyShopEntrants(p, CompetitionPreviewKind(p));
            var dailyEntrants = Ui.Size(Ui.Label(overviewActions, GameText.Format("预计每日入店 <b><color=#386047>{0:N0}</color></b> 人",entrants), 17), 0, 38, 1);
            dailyEntrants.name = "AgencyDailyEntrants";
            Ui.Size(Ui.Button(overviewActions, GameText.Translate(dedicatedVenue ? "场地详情 ›" : "商圈详情与试算 ›"), () =>
            {
                if (dedicatedVenue)
                    OpenWindow(GameText.Format("场地详情 · {0}",GameText.Translate(p.Name)), 660, 470, details =>
                    {
                        BuildAgencyShopNotes(details.Content, p);
                        Para(details.Content, GameText.Format("只能延续原有服务。接手后需自己值守或另行招聘。每日维护 ¥{0}，租金及工资另计。",S.VenueMaintenanceYuan(p)), 17);
                    });
                else OpenShopCompetition(p, agencyDetails: true);
            }, 15), 226, 38);
            BuildCommercialSettlement(AgencyPropertyCard(parent, "AgencySettlement"), p, w);
        }

        private void BuildCommercialSettlement(Transform settlement, Place p, Window w)
        {
            if (S.PropertyAt(p.Id) is OwnedProperty property)
            {
                BuildCommercialPropertyActions(settlement, p, property, w);
                return;
            }
            ShopListing l = AgencyListing(p);
            var own = S.ShopAt(p);
            bool pending = S.IsPendingShop(p);
            var purchase = S.PreviewCityPropertyPurchase(p.Id, false);
            bool managesLease = own != null && !own.OwnsProperty;
            bool hasRental = l != null || managesLease || pending;
            Line(settlement, GameText.Translate(purchase != null ? (hasRental ? "办理结算" : "全款购买结算") :
                l != null ? "租赁结算" : "房源管理"), 21);
            if (AgencyPurchaseMode(settlement, p, () =>
            {
                Ui.Clear(settlement);
                BuildCommercialSettlement(settlement, p, w);
            }, hasRental, purchase != null))
            {
                if (purchase.HasTenant)
                    Para(settlement, GameText.Translate("购买的是产权，原商户继续经营。"), 16, Ui.Dim);
                AgencyFeeLine(settlement, "全款售价", purchase.Price.ToString());
                AgencyFeeLine(settlement, "交易费", purchase.Fee.ToString());
                if (purchase.DepositCredit.IsPositive) AgencyFeeLine(settlement, "抵扣押金", "− " + purchase.DepositCredit);
                if (purchase.PrepaidCredit.IsPositive) AgencyFeeLine(settlement, "抵扣本周未使用租金", "− " + purchase.PrepaidCredit);
                AgencyPaymentSummary(settlement, purchase.TotalDue, own != null ? "全款买下铺面" : "确认全款购买",
                    () => CityPropertyConfirm(p.Id, false, w), "AgencyReviewPurchase", S.CityPropertyPurchaseBlocker(p.Id, false));
                return;
            }
            if (l != null)
            {
                bool newShop = S.HasShop;
                bool advance = S.IsAdvance(l);
                AgencyQuote(settlement, l, newShop);
                if (advance) AgencyEntryWarning(settlement, l.OpenDay);
                AgencyPaymentSummary(settlement, S.LeaseCost(l, newShop), advance ? "确认提前租赁" : "确认租赁",
                    () => ConfirmAgencyLease(w, p.Id, newShop), "AgencyReviewLease", S.LeaseBlocker(l, newShop));
                return;
            }

            if (own != null)
            {
                if (managesLease)
                {
                    AgencyFeeLine(settlement, "签约周租", S.RentOf(own).ToString());
                    AgencyFeeLine(settlement, "已交押金（主动退租不退）", own.Lease.Deposit.ToString());
                }
                string why = S.CloseShopBlocker(own);
                if (why != null) Para(settlement, GameText.Format("办理前需处理：{0}",GameText.Translate(why)), 16, Ui.Warn);
                Ui.Size(Ui.Button(settlement, GameText.Translate(own.OwnsProperty ? "结束自营" : "退租店铺"),
                    () => ConfirmCloseShop(own), 18, Ui.ButtonDanger), -1, 44).name = "AgencyCloseShop_" + p.Id;
            }
            else if (pending)
            {
                AgencyFeeLine(settlement, "签约周租", S.PendingLease.Rent.ToString());
                AgencyFeeLine(settlement, "已交押金", S.PendingLease.Deposit.ToString());
                AgencyEntryWarning(settlement, S.PendingLease.StartDay, alreadySigned: true);
            }
            else
                Para(settlement, GameText.Translate(S.VentureAt(p.Id) != null ? "这间铺面已纳入你的资产。" : "这间铺面目前没有租购报价。"), 17, Ui.Dim);
        }

        private void BuildAgencyShopNotes(Transform parent, Place place)
        {
            var flow = S.FootfallOf(place);
            string station = double.IsPositiveInfinity(flow.StationMeters) ? "无可达地铁站" : $"距最近地铁 {flow.StationMeters:0} 米";
            string housing = double.IsPositiveInfinity(flow.HousingMeters) ? "附近无可达住宅" : $"距最近住宅 {flow.HousingMeters:0} 米";
            Line(parent, station + " · " + housing, 16, Ui.Dim);
            var listing = AgencyListing(place);
            if (listing != null)
                Line(parent, $"挂牌还剩 {listing.CloseDay - S.Clock.Today.TotalDays + 1} 天", 16, Ui.Dim);
            var agent = S.AgencyAgent(S.AgencyFor(place));
            string discount = agent == null ? ""
                : $"与{agent.Name}的熟悉度每增加 1 点，中介费减免 {RealEstate.AgentDiscountPerRapport * 100:0.#} 个百分点，最多减免 {RealEstate.MaxAgentDiscount * 100:0.#}%。\n";
            HelpLink(parent, "租赁与客流说明",
                $"按所选店型及 {NewShopHours} 正常营业估算客流。实际客流受知名度、品牌口碑、街道人流、周末、同类竞争及开门和值守时长影响。餐馆另受座位周转影响。\n"
                + "新租报价随地段、面积和周行情变化。签约付首周租金、1 周押金及半周中介费。后续每周日扣租。\n"
                + discount
                + "租金按签约价。提前签约的铺面到交房日开放。退租前清空库存，主动退租不退押金。");
        }

        private void AgencyEntryWarning(Transform parent, int openDay, bool alreadySigned = false)
        {
            var warning = Ui.FlatPanel(parent, "AgencyEntryWarning", Ui.WarningSurface, Ui.Warn);
            Ui.Size(warning, -1, 74);
            warning.raycastTarget = false;
            var stripe = Ui.Panel(warning.transform, "WarningStripe", Ui.Warn);
            stripe.rectTransform.Anchor(0, 0, 0, 1, 3, 7, -7, 7);
            stripe.raycastTarget = false;
            var icon = Ui.Panel(warning.transform, "WarningIcon", Ui.Warn);
            icon.sprite = CircleSprite();
            icon.type = Image.Type.Simple;
            icon.rectTransform.Anchor(0, 1, 0, 1, 15, -37, -41, 11);
            icon.raycastTarget = false;
            var mark = Ui.Label(icon.transform, "!", 19, TextAnchor.MiddleCenter, Color.white);
            mark.fontStyle = FontStyle.Bold;
            mark.rectTransform.Fill();
            var heading = Ui.Label(warning.transform, S.ShopHandoverText(openDay), 24, TextAnchor.MiddleLeft, Ui.Warn);
            heading.name = "AgencyEntryCountdown";
            heading.fontStyle = FontStyle.Bold;
            heading.rectTransform.Anchor(0, 1, 1, 1, 49, -39, 12, 8);
            string rent = alreadySigned ? "等待期间照常计租" : "现在签约即开始计租";
            var detail = Ui.Label(warning.transform, $"{Ui.Emphasize(rent, Ui.Warn)}，交房后才能进店。", 17,
                TextAnchor.MiddleLeft, Ui.TextColor);
            detail.rectTransform.Anchor(0, 0, 1, 0, 49, 7, 12, -33);
        }

        private void AgencyQuote(Transform parent, ShopListing l, bool newShop)
        {
            var place = S.ListingPlace(l);
            var agency = S.AgencyFor(place);
            int rapport = S.AgencyRapport(agency);
            string feeLabel = S.AgencyAgent(agency) == null ? "中介费" : GameText.Format("中介费（熟悉度 {0} · 减免 {1}）",rapport,AgencyDiscountPercent(rapport));
            AgencyFeeLine(parent, "首周租金", l.Rent.ToString());
            AgencyFeeLine(parent, "押金（主动退租不退）", RealEstate.Deposit(l.Rent).ToString());
            AgencyFeeLine(parent, feeLabel, S.AgentFeeFor(l.Rent, place).ToString());
            if (S.HasShop && !newShop && !S.IsAdvance(l))
            {
                AgencyFeeLine(parent, "搬家费", RealEstate.MoveFee.ToString());
                AgencyFeeLine(parent, "退回旧铺押金", "− " + S.Lease.Deposit);
            }
        }

        private static void AgencyFeeLine(Transform parent, string label, string value)
        {
            var row = Ui.Row(parent, 26);
            Ui.Size(Ui.Label(row, GameText.Translate(label), Ui.CompactButtonTextSize, TextAnchor.MiddleLeft, Ui.Dim), -1, 26, 1);
            Ui.Size(Ui.Label(row, value, Ui.BodyTextSize, TextAnchor.MiddleRight), 130, 26);
        }

        private static string AgencySettlement(Money cost) => cost.IsNegative ? $"本次净退回　{cost.Abs()}" : $"本次实付　{cost}";

        private void ConfirmAgencyLease(Window parent, string placeId, bool newShop)
        {
            ShopListing listing = S.Listings.FirstOrDefault(l => l.PlaceId == placeId);
            if (listing == null || S.LeaseBlocker(listing, newShop) != null) { parent.Rebuild(); return; }
            Place p = S.ListingPlace(listing);
            Money quotedCost = S.LeaseCost(listing, newShop);
            bool advance = S.IsAdvance(listing);
            bool dedicatedVenue = S.IsDedicatedVenue(p);
            string previewKind = CompetitionPreviewKind(p);
            string details = $"{GameSession.SizeName(p.Size)} · {RealEstate.SizeArea(p.Size)}\n"
                + $"{RetailShopTypes.Name(previewKind)} · 预计每日入店约 {S.ExpectedDailyShopEntrants(p, previewKind):N0} 人";
            if (!advance) details += "\n签约后交付";
            string terms = $"首周租金签约时支付，之后<b>周日扣租 {listing.Rent}</b>。主动退租，<b><color=#{ColorUtility.ToHtmlStringRGB(Ui.Warn)}>{RealEstate.Deposit(listing.Rent)} 押金不退</color></b>。";
            if (dedicatedVenue)
                terms += $"\n专用场地「{S.VenueBusinessName(p)}」须保留原用途与设施，另行安排值守，原教练不自动受雇。"
                    + $"\n维护费 ¥{S.VenueMaintenanceYuan(p)}/天，工资按排班另计。老板自用免费且无营业收入。"
                    + "\n接手后在场馆管理设置价格、营业时间并开启接客。";
            bool signed = false;
            OpenPropertyContract(advance ? "商铺提前租赁合同" : "商铺租赁合同", UnitName(p), details,
                quotedCost, fees => AgencyQuote(fees, listing, newShop), terms, false, () =>
                {
                    ShopListing live = S.Listings.FirstOrDefault(l => l.PlaceId == placeId);
                    if (!S.InAgency || live == null || S.LeaseBlocker(live, newShop) != null || S.LeaseCost(live, newShop) != quotedCost)
                    {
                        Toast("房源或费用有变化，请重新核对。");
                        return false;
                    }
                    signed = S.SignLeaseThenChooseKind(placeId, newShop);
                    if (!signed) return false;
                    if (S.PendingLease != null) Toast($"已提前签约，{S.ShopHandoverText(S.PendingLease.StartDay)}，期间房租照常计算。");
                    else if (dedicatedVenue) Toast("接手完成，请到场馆设置营业与值守。");
                    else if (newShop) Toast("签约完成，可以自行到新店装修了。");
                    return true;
                }, () =>
                {
                    if (signed && S.PendingShopKindPlaceId != null) parent.Close();
                    else parent.Rebuild();
                }, "AgencyConfirmLease", height: (dedicatedVenue ? 710 : 610) + (advance ? 74 : 0),
                warning: advance ? content => AgencyEntryWarning(content, listing.OpenDay) : null);
        }

        private static string LocalizedUnitName(Place p) => p.Business == RealEstate.VacantBusiness ? GameText.Translate(p.Name)
            : GameText.Format("{0}原址", GameText.Translate(p.Name));

        private static string UnitName(Place p) => p.Business == RealEstate.VacantBusiness ? p.Name : p.Name + "原址";

        private void RefreshOpeningKindChoice()
        {
            string placeId = S.PendingShopKindPlaceId;
            if (placeId == null || AnyModalOpen || PopupOpen || S.IsGameOver) return;
            var place = S.City.GetPlace(placeId);
            var options = RetailShopTypes.All.Concat(S.Workshop.AvailableShops)
                .Where(id => S.RetailTypeBlocker(id) == null)
                .Select(id =>
                {
                    var custom = S.Workshop.Shop(id);
                    string kind = custom?.baseKind ?? id;
                    return (Id: id, Kind: kind, Name: custom?.name ?? GameText.Translate(RetailShopTypes.Name(kind)),
                        Portrait: OpeningKindPortrait(kind), Custom: custom,
                        Description: string.IsNullOrWhiteSpace(custom?.description)
                            ? GameText.Translate(OpeningKindSummary(kind)) : custom.description,
                        Fixtures: GameSession.OpeningFurniture(kind));
                })
                .Where(option => !string.IsNullOrWhiteSpace(option.Name) && !string.IsNullOrWhiteSpace(option.Description)
                    && option.Fixtures.Length > 0)
                .ToArray();
            if (options.Length == 0) return;

            const int pageSize = 12;
            const int cellWidth = 220;
            const int cellHeight = 104;
            const int rowGap = 8;
            const int tabsHeight = 40;
            const int footerHeight = 112;
            var pages = options.Length <= pageSize
                ? new[] { (Title: "", Options: options) }
                : options.GroupBy(option => option.Custom == null)
                    .SelectMany(category =>
                    {
                        var entries = category.ToArray();
                        int count = (entries.Length + pageSize - 1) / pageSize;
                        string title = GameText.Translate(category.Key ? "零售" : "工坊店型");
                        return Enumerable.Range(0, count)
                            .Select(page => (Title: count == 1 ? title : $"{title} {page + 1}",
                                Options: entries.Skip(page * pageSize).Take(pageSize).ToArray()));
                    }).ToArray();
            int Columns(int count) => count <= 6 ? 3 : 4;
            int maxColumns = pages.Max(page => Columns(page.Options.Length));
            int maxRows = pages.Max(page => (page.Options.Length + Columns(page.Options.Length) - 1) / Columns(page.Options.Length));
            int pageIndex = 0;
            string selected = options.FirstOrDefault(option => option.Id == RetailShopTypes.Default).Id ?? options[0].Id;
            int width = maxColumns == 3 ? 720 : maxColumns * cellWidth + (maxColumns - 1) * rowGap + 34;
            // OpenWindow 的标题栏和上下内边距，再加两行说明文字。
            const int headerAndPadding = 56 + 2 * 12 + (21 + 12) + (17 + 12);
            int height = headerAndPadding + maxRows * cellHeight + footerHeight
                + (maxRows + 2) * rowGap + (pages.Length > 1 ? tabsHeight + rowGap : 0);

            OpenWindow("准备开什么店？", width, height, w =>
            {
                w.TitleText.text = GameText.Translate("准备开什么店？");
                string street = GameText.Translate(S.City.StreetName(place.StreetId));
                Line(w.Content, GameText.Format("{0} · 已签约", street), 21, Ui.Accent);
                Line(w.Content, GameText.Translate("确认店型后即可准备开业。租金已经支付。"), 17);

                if (pages.Length > 1)
                {
                    var tabs = Ui.Row(w.Content, tabsHeight, rowGap);
                    void ChoosePage(int index)
                    {
                        if (index < 0 || index >= pages.Length || pageIndex == index) return;
                        pageIndex = index;
                        selected = pages[index].Options[0].Id;
                        w.Rebuild();
                    }
                    bool overflow = pages.Length > 5;
                    int first = overflow ? pageIndex / 4 * 4 : 0;
                    int stop = overflow ? Mathf.Min(pages.Length, first + 4) : pages.Length;
                    if (overflow)
                        Ui.Size(Ui.Button(tabs, "‹", () => ChoosePage(first - 1), 18, interactable: first > 0), 32, 34);
                    for (int i = first; i < stop; i++)
                    {
                        int next = i;
                        Ui.Tab(tabs, pages[i].Title, () => ChoosePage(next), i == pageIndex);
                    }
                    if (overflow)
                        Ui.Size(Ui.Button(tabs, "›", () => ChoosePage(stop), 18, interactable: stop < pages.Length), 32, 34);
                }

                var shown = pages[pageIndex].Options;
                var cards = new (Button Button, RectTransform Portrait)[shown.Length];
                System.Action<int> selectCard = null;
                int columns = Columns(shown.Length);
                RectTransform row = null;
                for (int i = 0; i < maxRows * columns; i++)
                {
                    if (i % columns == 0)
                    {
                        row = Ui.Row(w.Content, cellHeight, rowGap);
                        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                    }
                    if (i >= shown.Length)
                    {
                        Ui.Size(Ui.Rect(row, "OpeningKindGridSpace"), cellWidth, cellHeight);
                        continue;
                    }
                    int index = i;
                    var option = shown[i];
                    var button = Ui.Size(Ui.Button(row, option.Name, () =>
                    {
                        if (option.Id == selected) return;
                        selected = option.Id;
                        selectCard(index);
                    }, 18), cellWidth, cellHeight);
                    Ui.DisableButtonScaleFeedback(button);
                    button.name = "OpeningKind_" + option.Id;
                    var caption = button.GetComponentInChildren<Text>();
                    caption.rectTransform.Anchor(0, 0, 1, .36f, 6, 5, 6);
                    FitText(caption, 14, 18);
                    var portrait = Ui.Rect(button.transform, "OpeningKindPortrait");
                    portrait.anchorMin = portrait.anchorMax = new Vector2(.5f, 1);
                    portrait.sizeDelta = new Vector2(55, 55);
                    portrait.anchoredPosition = new Vector2(0, -34);
                    FillItemPortrait(portrait, option.Portrait).Fill();
                    cards[index] = (button, portrait);
                }

                var footer = Ui.Size(Ui.Rect(w.Content, "OpeningKindDetails"), height: footerHeight);
                const int sideInset = 8;
                const int confirmWidth = 190;
                var divider = Ui.Panel(footer, "OpeningKindDivider", Ui.FlatWellEdge);
                divider.rectTransform.Anchor(0, 1, 1, 1, sideInset, -1, sideInset);
                divider.raycastTarget = false;
                var badge = Ui.Rect(footer, "OpeningKindDetailPortrait")
                    .Anchor(0, .5f, 0, .5f, sideInset, -21, -50, -21);
                var name = Ui.Label(footer, "", 16);
                name.rectTransform.Anchor(0, 0, 0, 1, 58, 0, -144, 0);
                FitText(name, 14, 16);
                var summary = Ui.Rect(footer, "OpeningKindSummary")
                    .Anchor(0, 0, 1, 1, 160, 1, sideInset + confirmWidth + 16, 7);
                Ui.VList(summary, 0, 0);
                var traffic = DetailText(summary, 22, 17, Ui.Good);
                traffic.fontStyle = FontStyle.Bold;
                var hours = DetailText(summary, 20, 14, Ui.TextColor);
                var checklist = DetailText(summary, 32, 14, Ui.TextColor);
                var description = DetailText(summary, 30, 14, Ui.Dim);
                var confirm = Ui.Button(footer, "", () =>
                {
                    if (!S.ConfirmOpeningKind(placeId, selected)) return;
                    w.Close();
                    RebuildDock();
                    RefreshOpeningTutorialHandoff();
                }, 17, Ui.ButtonHot);
                ((RectTransform)confirm.transform).Anchor(1, .5f, 1, .5f,
                    -sideInset - confirmWidth, -23, sideInset, -23);
                confirm.name = "ConfirmOpeningKind";
                var confirmationText = confirm.GetComponentInChildren<Text>();
                FitText(confirmationText, 14, 17);

                selectCard = index => RefreshSelection(index);
                RefreshSelection(System.Array.FindIndex(shown, option => option.Id == selected), animate: false);

                void RefreshSelection(int index, bool animate = true)
                {
                    var option = shown[index];
                    for (int i = 0; i < cards.Length; i++)
                        Ui.SetButtonFill(cards[i].Button, Ui.SelectedButton(i == index));
                    if (animate) UiFx.Pop(cards[index].Portrait, .12f);
                    Ui.Clear(badge);
                    FillItemPortrait(badge, option.Portrait).Fill();
                    name.text = option.Name;
                    traffic.text = GameText.Format("预计每日入店约 {0:N0} 人",
                        S.ExpectedDailyShopEntrants(place, option.Kind, asNewShop: true));
                    hours.text = GameText.Format("营业时间 {0}", NewShopHours);
                    string fixtures = string.Join(GameText.Translate("、"),
                        option.Fixtures.Select(id => GameText.Translate(FurnitureCatalog.Get(id).Name)));
                    checklist.text = GameText.Format("家具城开店清单：{0}", fixtures);
                    description.text = option.Description;
                    confirmationText.text = GameText.Format("确认开一家{0}", option.Name);
                    confirm.interactable = S.RetailTypeBlocker(option.Id) == null;
                }
            }, closable: false, scrollContent: false);
        }

        private static void FitText(Text label, int min, int max)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = min;
            label.resizeTextMaxSize = max;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static Text DetailText(Transform parent, int height, int size, Color color)
        {
            var text = Ui.Size(Ui.Label(parent, "", size, color: color), -1, height);
            FitText(text, 13, size);
            text.Tip(() => text.text);
            return text;
        }

        private static string OpeningKindPortrait(string kind) => kind switch
        {
            "computer" => "computer",
            "models" => "model:rainbot:courier",
            "clothing" => "jacket",
            "secondhand" => "oldmarket:watch",
            "restaurant" => "kitchen:meal",
            _ => "pet:mid:bowl"
        };

        private static string OpeningKindSummary(string kind) => kind switch
        {
            "models" => "批发现货模型，限定款到漫展采购。",
            "clothing" => "从服装批发店进货，按品类陈列。",
            "secondhand" => "收购旧物，鉴定后定价上架。",
            "restaurant" => "备料做菜，安排上菜和桌边收款。",
            RetailShopTypes.Default => "从暖爪进货，宠物屋可接代养。",
            _ => RetailShopTypes.Description(kind)
        };

    }
}
