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
        private const int AgencyWindowHeight = 1048;
        // 标题栏、页签、中介资料和底部离开按钮共占 272 个布局单位。
        private const int AgencyPropertyBodyHeight = AgencyWindowHeight - 272;
        private const int AgencySectionSpacing = 9;
        private string _agencySelectedId;
        private GameSession _agencySelectionSession;
        private bool _agencyResidential;
        private string _agencyMapDistrictId;
        private string _agencyQuotePlaceId;
        private bool _agencyPurchaseSelected;
        private AgencyStreetMap.ViewState _agencyViewState = new AgencyStreetMap.ViewState();
        private static readonly Color AgencyInk = Ui.TextColor;
        private static readonly Color AgencyMuted = Ui.Dim;
        private static readonly Color AgencyFuture = Ui.Accent;
        private static string AgencyDiscountPercent(int rapport) => $"{RealEstate.AgentDiscount(rapport) * 100:0.#}%";
        private static string NewShopHours => $"{Ui.Hm(ShopSimulation.DefaultOpenMinute)}–{Ui.Hm(ShopSimulation.DefaultCloseMinute)}";

        // Selection is local UI state. Looking at a property never moves the player or signs a lease.
        private void BuildAgency(Window w, Place agency)
        {
            if(_agencyMapDistrictId!=agency.Id){_agencyMapDistrictId=agency.Id;_agencyViewState=new AgencyStreetMap.ViewState();_agencyMyProperties=false;}
            w.Root.GetComponent<Image>().color = new Color(.10f, .09f, .08f, .65f);
            var shell = w.Content.GetComponent<VerticalLayoutGroup>();
            shell.padding = new RectOffset(14, 14, 8, 0);
            shell.spacing = AgencySectionSpacing;
            var titleBar = w.TitleText.rectTransform.parent;
            if (titleBar.Find("AgencyTitleIcon") == null && Ui.Artwork(titleBar, UiIcon.Agency) is Image icon)
            {
                icon.name = "AgencyTitleIcon";
                AgencyAt(icon.rectTransform, 14, 7, 40, 40);
            }
            var title = w.TitleText.rectTransform;
            title.offsetMin = new Vector2(68, title.offsetMin.y);
            ((RectTransform)w.CloseButton.transform).Anchor(1, 0, 1, 1, -100, 8, 16, 8);
            w.TimeStatusText.rectTransform.Anchor(1, 0, 1, 1, -246, 0, 124, 0);
            AgencyFitText(w.TimeStatusText, 13);
            ShowAvailableCash(w, "现金", capsule: true);
            int page = _agencyMyProperties ? 2 : _agencyResidential ? 1 : 0;
            var tabs = Ui.Segmented(w.Content, new[] { "商铺", "住宅", "我的房产" }.Select(GameText.Translate).ToArray(),
                page, index =>
                {
                    if (index == page) return;
                    _agencyMyProperties = index == 2;
                    if (_agencyMyProperties) _agencyMyResidences = _agencyResidential;
                    else _agencyResidential = index == 1;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                    var selected = w.Content.GetComponentsInChildren<Button>().FirstOrDefault(b =>
                        b.name == (index == 0 ? "AgencyCommercialTab" : index == 1 ? "AgencyResidentialTab" : "AgencyOwnedTab"));
                    if (selected != null) UiFx.Pop(selected.transform);
                }, new[] { UiIcon.Shop, UiIcon.Home, UiIcon.Backpack }, 48);
            tabs[0].name = "AgencyCommercialTab";
            tabs[1].name = "AgencyResidentialTab";
            tabs[2].name = "AgencyOwnedTab";
            BuildAgencyHeader(w, agency);
            if (_agencyMyProperties)
            {
                BuildAgencyOwnedProperties(w, agency);
                return;
            }
            if (_agencyResidential)
            {
                BuildResidentialAgency(w, agency);
                return;
            }
            var units = AgencyStreetMap.DistrictPlaces(S,agency);
            if (_agencySelectionSession != S)
            {
                _agencySelectionSession = S;
                _agencySelectedId = _agencyQuotePlaceId = null;
            }
            if (S.PendingLease is { } pending && !S.HasShop && units.Any(p => p.Id == pending.PlaceId))
                _agencySelectedId = pending.PlaceId;
            if (!units.Any(p => p.Id == _agencySelectedId))
                _agencySelectedId = S.Listings.Where(l => S.AgencyServes(agency, S.ListingPlace(l)))
                    .OrderBy(l => S.LookingForFirstShop && l.PlaceId==S.City.PlayerShop().Id ? 0 : 1)
                    .ThenBy(l => S.LeaseBlocker(l) == null ? 0 : 1)
                    .ThenBy(l => l.OpenDay).ThenBy(l => l.Rent.Cents).FirstOrDefault()?.PlaceId
                    ?? agency.Id;

            var (map, detailScroll) = AgencyPropertyColumns(w.Content, "AgencyMap", "AgencyDetail");
            void RefreshProperty()
            {
                var detail = ClearAgencyPropertyDetail(detailScroll);
                Place selected = units.FirstOrDefault(p => p.Id == _agencySelectedId);
                if (selected != null) BuildAgencyDetail(detail, selected, w);
            }
            BuildAgencyMap(map, units, w, agency, RefreshProperty);
            RefreshProperty();
        }

        private void BuildAgencyHeader(Window w, Place agency)
        {
            var header = Ui.Size(Ui.FlatPanel(w.Content, "AgencyInformation", Ui.FlatBand), -1, 72).rectTransform;
            var agent = S.AgencyAgent(agency);
            if (agent != null)
            {
                var portrait = Ui.FlatPanel(header, "AgentPortrait", Ui.ButtonBg).rectTransform;
                Ui.Round(portrait.GetComponent<Image>());
                AgencyAt(portrait, 12, 8, 56, 56);
                var image = FitPortrait(portrait, agent.Id);
                var talk = image.gameObject.AddComponent<Button>();
                talk.targetGraphic = image;
                talk.Tip(GameText.Format(CanTalkToScenePerson(agent.Id) ? "和{0}交谈" : "查看{0}的资料",GameText.Translate(agent.Name)));
                talk.onClick.AddListener(() => OpenPersonDialogue(agent.Id, agency, onClosed: w.RequestRebuild));
            }
            int rapport = S.AgencyRapport(agency);
            var name = Ui.Row(header, 29, 10);
            AgencyAt(name, agent == null ? 16 : 84, 7, 470, 29);
            var agentName = Ui.Label(name, agent == null ? GameText.Translate("按标准中介费办理") : GameText.Translate(agent.Name), 24);
            agentName.fontStyle = FontStyle.Bold;
            Ui.Size(agentName, Mathf.Min(agentName.preferredWidth + 5, 300), 29);
            if (agent != null) Ui.Label(name, GameText.Translate("片区负责人"), 16, color: Ui.Dim);
            var chips = Ui.Row(header, 25, 8);
            AgencyAt(chips, agent == null ? 16 : 84, 40, 470, 25);
            AgencyChip(chips, GameText.Format("熟悉度 {0}", rapport), Ui.ButtonBg, Ui.Dim);
            AgencyChip(chips, GameText.Format("中介费减免 {0}", AgencyDiscountPercent(rapport)), Ui.ButtonBg, Ui.Dim);

            var district = S.City.AgencyDistrictFor(agency.StreetId);
            string coverage = district == null ? GameText.Translate(S.City.StreetName(agency.StreetId))
                : string.Join(GameText.Translate("、"), district.streets.Select(street => GameText.Translate(S.City.StreetName(street))));
            AgencyAt(Ui.Artwork(header, UiIcon.Station).rectTransform, 560, 14, 42, 42);
            AgencyMapText(header, $"<b>{GameText.Format("本片区房源 · {0}", GameText.Translate(S.City.AgencyCoverageName(agency)))}</b>",
                20, 615, 8, 400, 32, AgencyInk);
            var streets = GameText.Format("负责街道：{0}", coverage);
            AgencyMapText(header, streets, 16, 615, 39, 400, 27, Ui.Dim);
            header.Tip(streets);
            var localListings = S.Listings.Where(l => S.City.HasPlace(l.PlaceId) && S.AgencyServes(agency, S.ListingPlace(l))).ToArray();
            var homes = _agencyResidential || _agencyMyProperties && _agencyMyResidences
                ? S.ResidentialPlaces.Where(p => S.AgencyServes(agency, p)).ToArray() : null;
            string available = homes == null ? GameText.Format("可租 {0} 间", localListings.Count(l => !S.IsAdvance(l)))
                : GameText.Format("可租 {0} 套", homes.Count(p => !OwnsPropertyAt(p) && !LeasesPropertyAt(p) && S.ResidentialTenants(p.Id).Length == 0));
            string upcoming = homes == null ? GameText.Format("之后可租 {0} 间", localListings.Count(S.IsAdvance))
                : GameText.Format("带住户 {0} 套", homes.Count(p => S.ResidentialTenants(p.Id).Length > 0));
            AgencyMapText(header, $"<b>{available}</b>", 20, 1415, 8, 165, 30, Ui.Good, TextAnchor.MiddleRight);
            AgencyMapText(header, upcoming, 16, 1415, 39, 165, 26, Ui.Dim, TextAnchor.MiddleRight);

            if (_agencyMyProperties || _agencyResidential || S.DistrictAccessBlocker(agency) != null) return;
            var services = Ui.Row(header, 34, 4);
            AgencyAt(services, 1019, 19, 390, 34);
            if (agency.Id == GameSession.PachinkoTransferAgencyId && S.PachinkoTransferUnlocked)
            {
                var place = S.City.GetPlace(CityLifeCatalog.PachinkoVenue);
                if (!S.IsOwnedVenue(place))
                    Ui.Size(Ui.Button(services, GameText.Format("购买{0}",LocalizedPlaceTitle(place.Id)), () => OpenPachinkoTransfer(w), 15), 126)
                        .name = "AgencyBuyPachinko";
            }
            if (!BusinessUnlocked) return;
            void OpenSection(int section)
            {
                var business = OpenBusinessSection(section);
                business.OnClosed += w.RequestRebuild;
            }
            bool CanOpen(VentureDef kind) => localListings.Any(l => S.VentureBlocker(l.PlaceId, kind.Id, partner: S.VenturePartner(kind.Id)) == null);
            int openableKind = CanOpen(Ventures.All[_ventureKind]) ? _ventureKind : System.Array.FindIndex(Ventures.All, CanOpen);
            if (openableKind >= 0)
            {
                Ui.Size(Ui.Button(services, GameText.Translate("委托店长开店"), () => { _ventureKind = openableKind; OpenSection(3); }, 15), 132)
                    .name = "AgencyOpenVenture";
            }
            bool canUsePark = S.HasPark ? S.AgencyServes(agency, S.City.GetPlace(S.ParkPlaceId))
                : localListings.Any(l => S.ParkPurchaseBlocker(l) == null);
            if (canUsePark)
                Ui.Size(Ui.Button(services, GameText.Translate(S.HasPark ? "园区管理" : "园区筹建"), () => OpenSection(6), 15), 124)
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

        private static (RectTransform map, ScrollRect detail) AgencyPropertyColumns(Transform parent, string mapName, string detailName)
        {
            var body = Ui.Row(parent, AgencyPropertyBodyHeight, 12);
            var layout = body.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            var map = Ui.FlatPanel(body, mapName, Ui.FlatBand).rectTransform;
            Ui.Size(map, 1120, AgencyPropertyBodyHeight);
            map.GetComponent<LayoutElement>().minWidth = 1120;
            var frame = Ui.Size(Ui.Rect(body, detailName), 0, AgencyPropertyBodyHeight, 1);
            var detail = Ui.Scroll(frame);
            var scroll = detail.parent.parent.GetComponent<ScrollRect>();
            ((RectTransform)scroll.transform).Fill();
            // Restore the full panel width. Its scrollbar sits in the thin gap beside the column.
            scroll.viewport.offsetMax = Vector2.zero;
            var scrollBar = (RectTransform)scroll.verticalScrollbar.transform;
            scrollBar.Anchor(1, 0, 1, 1, 3, 4, -9, 4);
            var content = detail.GetComponent<VerticalLayoutGroup>();
            content.spacing = 10;
            content.padding = new RectOffset(0, 0, 0, 0);
            return (map, scroll);
        }

        private static RectTransform ClearAgencyPropertyDetail(ScrollRect scroll)
        {
            scroll.StopMovement();
            var detail = scroll.content;
            Ui.Clear(detail);
            detail.anchoredPosition = Vector2.zero;
            return detail;
        }

        private static void AgencyPropertyHeading(Transform parent, string title, string status, Color stateColor)
        {
            var body = Ui.Size(Ui.Rect(parent, "AgencyPropertyIdentity"), -1, 58);
            Ui.VList(body, 0, 0);
            var heading = Ui.Size(Ui.Label(body, title, 28), -1, 33);
            heading.fontStyle = FontStyle.Bold;
            AgencyFitText(heading, 17);
            var state = Ui.Row(body, 24);
            AgencyChip(state, GameText.Dialogue(status), stateColor, Color.white, 315);
        }

        private static Text AgencyChip(Transform parent, string text, Color fill, Color ink, float maxWidth = 240)
        {
            var chip = Ui.Panel(parent, "AgencyStateChip", fill);
            chip.raycastTarget = false;
            Ui.Round(chip);
            var label = Ui.Label(chip.transform, text, 15, TextAnchor.MiddleCenter, ink);
            label.fontStyle = FontStyle.Bold;
            Ui.Size(chip, Mathf.Clamp(label.preferredWidth + 16, 35, maxWidth), 24);
            label.rectTransform.Fill(3);
            AgencyFitText(label, 12);
            return label;
        }

        private static Text AgencyFitText(Text label, int minimum)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minimum;
            label.resizeTextMaxSize = label.fontSize;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private static RectTransform AgencyPropertyCard(Transform parent, string name)
        {
            var card = Ui.FlatPanel(parent, name, Ui.ButtonBg).rectTransform;
            Ui.VList(card, 6, 15);
            return card;
        }

        private static RectTransform AgencyPropertySummary(Transform parent, RoomSpec room)
        {
            var row = Ui.Row(parent, 84, 18);
            BuildAgencyFloorPlan(row, room);
            var info = Ui.Size(Ui.Rect(row, "AgencyPropertyFacts"), 0, 84, 1);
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

            var modes = Ui.Segmented(card, new[] { GameText.Translate("办理租赁"), GameText.Translate("全款购买") },
                _agencyPurchaseSelected ? 1 : 0, index =>
                {
                    if (_agencyPurchaseSelected == (index == 1)) return;
                    _agencyPurchaseSelected = index == 1;
                    rebuild();
                    var selected = card.GetComponentsInChildren<Button>().FirstOrDefault(b =>
                        b.name == (_agencyPurchaseSelected ? "AgencyPurchaseMode" : "AgencyRentMode"));
                    if (selected != null) UiFx.Pop(selected.transform);
                });
            modes[0].name = "AgencyRentMode";
            modes[1].name = "AgencyPurchaseMode";
            return _agencyPurchaseSelected;
        }

        private void AgencyPaymentSummary(Transform card, Money cost, string actionLabel, System.Action action,
            string name = null, string blocker = null)
        {
            Ui.Size(Ui.Panel(card, "AgencyPaymentDivider", Ui.Edge), -1, 1);
            var total = Ui.Row(card, 40);
            var totalCaption = Ui.Label(total, GameText.Translate(cost.IsNegative ? "本次净收" : "本次实付"), 23, color: Ui.Accent);
            totalCaption.fontStyle = FontStyle.Bold;
            Ui.Size(AgencyFitText(totalCaption, 16), 0, 40, 1);
            var totalAmount = Ui.Label(total, GameText.Amount(cost.Abs()), 34, TextAnchor.MiddleRight, Ui.Accent);
            totalAmount.fontStyle = FontStyle.Bold;
            Ui.Size(AgencyFitText(totalAmount, 20), 225, 40);
            Money cash = S.Ledger.Balance;
            Money remaining = cash - cost;
            bool cashShort = cost.IsPositive && cash < cost;
            var cashTint = cashShort ? Ui.Warn : Ui.Good;
            var cashCard = Ui.Size(Ui.FlatPanel(card, "AgencyCashComparison", cashShort ? Ui.WarningSurface : Ui.SuccessSurface, cashTint), -1, 88);
            Ui.FlatBorder(cashCard, cashTint, 1.5f);
            var cashIcon = Ui.Artwork(cashCard.transform, UiIcon.Cash);
            AgencyAt(cashIcon.rectTransform, 11, 9, 34, 31);
            CashText("你的现金", cash, 54, 6, AgencyInk, 24);
            var track = Ui.Panel(cashCard.transform, "AgencyCashTrack", new Color(cashTint.r, cashTint.g, cashTint.b, .22f));
            track.rectTransform.Anchor(0, 1, 1, 1, 13, -54, 13, 42);
            Ui.Round(track);
            var fill = Ui.Panel(track.transform, "AgencyCashFill", cashTint);
            float progress = cost.IsPositive ? Mathf.Clamp01((float)((double)cash.Cents / cost.Cents)) : 1;
            fill.rectTransform.Anchor(0, 0, progress, 1);
            Ui.Round(fill);
            CashText(cashShort ? "现金还差" : "办理后余额", cashShort ? remaining.Abs() : remaining, 13, 57, cashTint, 24);

            void CashText(string caption, Money value, int left, int top, Color ink, int size)
            {
                var text = Ui.Label(cashCard.transform, GameText.Translate(caption), 18, color: left == 54 ? Ui.Dim : ink);
                if (left != 54) text.fontStyle = FontStyle.Bold;
                AgencyFitText(text, 14).rectTransform.Anchor(0, 1, .54f, 1, left, -top - 28, 0, top);
                var amountText = Ui.Label(cashCard.transform, GameText.Amount(value), size, TextAnchor.MiddleRight, ink);
                amountText.fontStyle = FontStyle.Bold;
                AgencyFitText(amountText, 15).rectTransform.Anchor(.49f, 1, 1, 1, 0, -top - 30, 13, top);
            }

            bool moneyBlocker = blocker == "钱不够" || blocker?.StartsWith("现金不足", System.StringComparison.Ordinal) == true
                || blocker?.StartsWith("现金还差", System.StringComparison.Ordinal) == true;
            if (blocker != null && !moneyBlocker)
                Para(card, GameText.Translate(blocker), 16, Ui.Warn);
            var button = Ui.Size(Ui.Button(card, GameText.Translate(cashShort ? "现金不足，暂时不能办理" : actionLabel),
                action, 21, Ui.ButtonHot, blocker == null && !cashShort), -1, 50);
            if (button.interactable) Ui.UseCaptionInk(button, Ui.ChromeInk);
            AgencyFitText(button.GetComponentInChildren<Text>(), 15);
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

        private string AgencyPropertyTitle(Place p) => S.IsMyShop(p) ? LocalizedPlaceTitle(p.Id)
            : AgencyListing(p) != null ? LocalizedUnitName(p) : GameText.Translate(p.Name);

        private string AgencyPropertyBadge(Place p, ShopListing listing) => OwnsPropertyAt(p) ? "已购"
            : LeasesPropertyAt(p) || S.IsPendingShop(p) ? "已租"
            : listing == null ? AgencyStatus(p, listing)
            : S.IsAdvance(listing) ? "之后可租" : "正在出租";

        private static string AgencyShopSize(Place p) =>
            p.Size == ShopSize.Large ? "大型店铺" : p.Size == ShopSize.Medium ? "中型店铺" : "小型店铺";

        private static void AgencyFact(Transform parent, UiIcon icon, string text, float width)
        {
            var fact = Ui.Size(Ui.Rect(parent, "AgencyPropertyFact"), width, 32, width == 0 ? 1 : 0);
            AgencyAt(Ui.Artwork(fact, icon).rectTransform, 0, 2, 31, 28);
            AgencyFitText(Ui.Label(fact, text, 19), 13).rectTransform.Anchor(0, 0, 1, 1, 35, 0, 4, 0);
        }

        private void BuildAgencyDetail(RectTransform parent, Place p, Window w)
        {
            ShopListing l = AgencyListing(p);
            var overview = AgencyPropertyCard(parent, "AgencyPropertyOverview");
            AgencyPropertyHeading(overview, AgencyPropertyTitle(p), AgencyPropertyBadge(p, l),
                AgencyPropertyMapColor(p) ?? Ui.ButtonSecondary);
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
            Line(facts, GameText.Translate(AgencyShopSize(p)), 27, Ui.Accent).name = "AgencyShopSize";
            if (!dedicatedVenue)
            {
                var features = Ui.Row(facts, 33, 5);
                AgencyFact(features, UiIcon.Shelves, GameText.Format("{0} 个货架", GameSession.ShelfLimit(p.Size)), 0);
                AgencyFact(features, UiIcon.Employees, GameText.Format("{0} 名员工", GameSession.StaffLimit(p.Size)), 0);
            }
            else
                Para(facts, GameText.Format("专用场地 · {0}",GameText.Translate(S.VenueBusinessName(p))), 16, Ui.Dim);
            var pocket = Ui.Size(Ui.FlatPanel(overview, "AgencyFootfallBand", Ui.FlatBand), -1, 48);
            var overviewActions = Ui.Row(pocket.transform, 38, 7).Anchor(0, 0, 1, 1, 8, 4, 5, 4);
            Ui.Size(Ui.Artwork(overviewActions, UiIcon.Walk), 31, 33);
            var entrants = S.ExpectedDailyShopEntrants(p, CompetitionPreviewKind(p));
            string traffic = GameText.Format("预计每日入店 <b><color=#386047>{0:N0}</color></b> 人", entrants)
                .Replace("<b><color", "<size=24><b><color").Replace("</color></b>", "</color></b></size>");
            var dailyEntrants = Ui.Size(Ui.Label(overviewActions, traffic, 17), 0, 38, 1);
            dailyEntrants.name = "AgencyDailyEntrants";
            AgencyFitText(dailyEntrants, 13);
            var overviewAction = Ui.Size(Ui.Button(overviewActions, GameText.Translate(dedicatedVenue ? "场地详情" : "商圈详情与试算"), () =>
            {
                if (dedicatedVenue)
                    OpenWindow(GameText.Format("场地详情 · {0}",GameText.Translate(p.Name)), 660, 470, details =>
                    {
                        BuildAgencyShopNotes(details.Content, p);
                        Para(details.Content, GameText.Format("只能延续原有服务。接手后需自己值守或另行招聘。每日维护 ¥{0}，租金及工资另计。",S.VenueMaintenanceYuan(p)), 17);
                    });
                else OpenShopCompetition(p, w);
            }, 17), 152, 37);
            Ui.UseCaptionWeight(overviewAction, FontStyle.Bold);
            AgencyFitText(overviewAction.GetComponentInChildren<Text>(), 13);
            BuildCommercialSettlement(AgencyPropertyCard(parent, "AgencySettlement"), p, w);
        }

        private static void AgencySettlementHeading(Transform parent, string title)
        {
            var heading = Ui.Row(parent, 32, 8);
            Ui.Size(Ui.Artwork(heading, UiIcon.Ledger), 35, 32);
            Ui.Size(Line(heading, GameText.Translate(title), 22), 0, 32, 1);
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
            AgencySettlementHeading(settlement, purchase != null || l != null ? "办理结算" : "房源管理");
            if (AgencyPurchaseMode(settlement, p, () =>
            {
                Ui.Clear(settlement);
                BuildCommercialSettlement(settlement, p, w);
            }, hasRental, purchase != null))
            {
                if (purchase.HasTenant)
                    Para(settlement, GameText.Translate("购买的是产权，原商户继续经营。"), 16, Ui.Dim);
                AgencyFeeLine(settlement, "全款售价", GameText.Amount(purchase.Price), statement: true);
                AgencyFeeLine(settlement, "交易费", GameText.Amount(purchase.Fee), statement: true);
                if (purchase.DepositCredit.IsPositive) AgencyFeeLine(settlement, "抵扣押金", "− " + GameText.Amount(purchase.DepositCredit), statement: true);
                if (purchase.PrepaidCredit.IsPositive) AgencyFeeLine(settlement, "抵扣本周未使用租金", "− " + GameText.Amount(purchase.PrepaidCredit), statement: true);
                AgencyPaymentSummary(settlement, purchase.TotalDue, own != null ? "全款买下铺面" : "确认全款购买",
                    () => CityPropertyConfirm(p.Id, false, w), "AgencyReviewPurchase", S.CityPropertyPurchaseBlocker(p.Id, false));
                return;
            }
            if (l != null)
            {
                bool newShop = S.HasShop;
                bool advance = S.IsAdvance(l);
                AgencyQuote(settlement, l, newShop, statement: true);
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
                if (S.CanReleaseFirstLease(p.Id))
                    Ui.Size(Ui.Button(settlement, "解除预租，另选铺面", () =>
                    {
                        var contract = S.PendingLease;
                        OpenWindow("解除预租   /   " + UnitName(p), 620, 330, dialog =>
                        {
                            Line(dialog.Content, S.ShopHandoverText(contract.StartDay), 20, Ui.Accent);
                            Para(dialog.Content, "解除后可以立即改签其他铺面，原合同停止计租。", 18);
                            Para(dialog.Content, $"已付租金、押金 {contract.Deposit} 和中介费都不退。另签需要重新付款。", 18, Ui.Warn);
                            var row = Ui.Row(dialog.Content, 54, 10);
                            Ui.Size(Ui.Button(row, "继续等交房", dialog.Close, 17), 0, 52, 1);
                            Ui.Size(Ui.Button(row, "确认解除，不退款", () =>
                            {
                                if (S.PendingLease != contract || !S.ReleaseFirstLease(p.Id)) return;
                                dialog.Close();
                                _agencySelectedId = null;
                                w.Rebuild();
                            }, 17, Ui.ButtonDanger), 0, 52, 1).name = "ConfirmLeaseRelease";
                        });
                    }, 17), -1, 44).name = "ReleaseFirstLease";
            }
            else
                Para(settlement, GameText.Translate(S.VentureAt(p.Id) != null ? "这间铺面已纳入你的资产。" : "这间铺面目前没有租购报价。"), 17, Ui.Dim);
        }

        private void BuildAgencyShopNotes(Transform parent, Place place)
        {
            BuildAgencyShopFacts(parent, place);
            HelpLink(parent, "租赁与客流说明", AgencyShopHelp(place));
        }

        private void BuildAgencyShopFacts(Transform parent, Place place)
        {
            var flow = S.FootfallOf(place);
            string station = double.IsPositiveInfinity(flow.StationMeters) ? "无可达地铁站" : $"距最近地铁 {flow.StationMeters:0} 米";
            string housing = double.IsPositiveInfinity(flow.HousingMeters) ? "附近无可达住宅" : $"距最近住宅 {flow.HousingMeters:0} 米";
            Para(parent, station + " · " + housing, 16, Ui.Dim);
            var listing = AgencyListing(place);
            if (listing != null)
                Line(parent, $"挂牌还剩 {listing.CloseDay - S.Clock.Today.TotalDays + 1} 天", 16, Ui.Dim);
        }

        private string AgencyShopHelp(Place place)
        {
            var agent = S.AgencyAgent(S.AgencyFor(place));
            string discount = agent == null ? ""
                : GameText.Format("与{0}的熟悉度每增加 1 点，中介费折扣 +{1:0.#}%，最高 {2:0.#}%。",
                    GameText.Translate(agent.Name), RealEstate.AgentDiscountPerRapport * 100, RealEstate.MaxAgentDiscount * 100) + "\n";
            return $"按所选店型及 {NewShopHours} 正常营业估算客流。实际客流受知名度、品牌口碑、街道人流、周末、同类竞争及开门和值守时长影响。餐馆另受座位周转影响。\n"
                + "新租报价随地段、面积和周行情变化。签约付首周租金、1 周押金及半周中介费。后续每周日扣租。\n"
                + discount
                + "租金按签约价。提前签约的铺面到交房日开放。退租前清空库存，主动退租不退押金。";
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
            string rent = alreadySigned ? "等待期间照常计租" : "现在起租，交房前不能另签";
            var detail = Ui.Label(warning.transform, $"{Ui.Emphasize(rent, Ui.Warn)}。交房后可进店。", 17,
                TextAnchor.MiddleLeft, Ui.TextColor);
            detail.rectTransform.Anchor(0, 0, 1, 0, 49, 7, 12, -33);
        }

        private void AgencyQuote(Transform parent, ShopListing l, bool newShop, bool statement = false)
        {
            var place = S.ListingPlace(l);
            var agency = S.AgencyFor(place);
            int rapport = S.AgencyRapport(agency);
            string feeLabel = S.AgencyAgent(agency) == null ? "中介费" : GameText.Format("中介费（熟悉度 {0} · 减免 {1}）",rapport,AgencyDiscountPercent(rapport));
            string Amount(Money amount) => statement ? GameText.Amount(amount) : amount.ToString();
            AgencyFeeLine(parent, "首周租金", Amount(l.Rent), statement);
            AgencyFeeLine(parent, "押金（主动退租不退）", Amount(RealEstate.Deposit(l.Rent)), statement);
            AgencyFeeLine(parent, feeLabel, Amount(S.AgentFeeFor(l.Rent, place)), statement);
            if (S.HasShop && !newShop && !S.IsAdvance(l))
            {
                AgencyFeeLine(parent, "搬家费", Amount(RealEstate.MoveFee), statement);
                AgencyFeeLine(parent, "退回旧铺押金", "− " + Amount(S.Lease.Deposit), statement);
            }
        }

        private static void AgencyFeeLine(Transform parent, string label, string value, bool statement = false)
        {
            var row = Ui.Row(parent, 26);
            var caption = Ui.Label(row, GameText.Translate(label), statement ? 18 : Ui.CompactButtonTextSize, TextAnchor.MiddleLeft, Ui.Dim);
            if (statement)
            {
                Ui.Size(AgencyFitText(caption, 13), Mathf.Min(274, caption.preferredWidth + 3), 26);
                var leader = Ui.Size(Ui.Rect(row, "AgencyFeeLeader"), 0, 24, 1);
                leader.gameObject.AddComponent<RectMask2D>();
                var dots = Ui.Label(leader, "·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·  ·", 15, color: Ui.Edge);
                dots.horizontalOverflow = HorizontalWrapMode.Overflow;
                dots.rectTransform.Fill();
            }
            else Ui.Size(caption, -1, 26, 1);
            var amount = Ui.Size(Ui.Label(row, value, Ui.BodyTextSize, TextAnchor.MiddleRight), 130, 26);
            if (statement)
            {
                amount.fontStyle = FontStyle.Bold;
                AgencyFitText(amount, 14);
            }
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
                + (dedicatedVenue || S.HasShop && !newShop
                    ? $"{RetailShopTypes.Name(previewKind)} · 预计每日入店约 {S.ExpectedDailyShopEntrants(p, previewKind):N0} 人"
                    : "签约后自选店型，客流随经营品类变化");
            if (!advance) details += "\n签约后交付";
            string terms = $"首周已付，满七天起<b>逢周日扣租 {listing.Rent}</b>。主动退租，<b><color=#{ColorUtility.ToHtmlStringRGB(Ui.Warn)}>{RealEstate.Deposit(listing.Rent)} 押金不退</color></b>。";
            if (advance)
                terms = $"等待期计租，满七天起逢周日扣租 {listing.Rent}。<b><color=#{ColorUtility.ToHtmlStringRGB(Ui.Warn)}>交房前解约，已付 {quotedCost} 全部不退。</color></b>";
            if (newShop && S.HasShop && !advance)
            {
                var spare = S.ExpansionSpare(listing);
                string balance = spare.IsNegative ? $"还差 {spare.Abs()}" : $"余 {spare}";
                terms += $"\n<b><color=#{ColorUtility.ToHtmlStringRGB(spare.IsNegative ? Ui.Warn : Ui.Good)}>七天周转{balance}</color></b>（含续租和备用金） · 装修备货另算";
            }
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
                    if (S.PendingLease != null) Toast("预租期间照常计租。");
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
            if (placeId == null || _ctrl.Placing || AnyModalOpen || PopupOpen || S.IsGameOver) return;
            var place = S.City.GetPlace(placeId);
            bool firstShop = !S.OpeningGuidesFinished && !S.QuestCompleted("sale")
                && (S.ShopAt(place) == S.MainShop || S.MyShopCount == 0);
            var options = RetailShopTypes.All.Concat(S.Workshop.AvailableShops)
                .Where(id => S.RetailTypeBlocker(id) == null)
                .Select(id =>
                {
                    var custom = S.Workshop.Shop(id);
                    string kind = custom?.baseKind ?? id;
                    return (Id: id, Kind: kind, Name: custom?.name ?? GameText.Translate(RetailShopTypes.Name(kind)),
                        Portrait: OpeningKindPortrait(kind), Custom: custom,
                        Traits: custom == null ? GameText.Translate(OpeningKindTraits(kind)) : "",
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
            string suggested = S.StreetOpening && firstShop ? "computer" : RetailShopTypes.Default;
            string selected = options.FirstOrDefault(option => option.Id == suggested).Id ?? options[0].Id;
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
                var balanceLine = Line(w.Content, "", 17);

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
                    bool hasTraits = !string.IsNullOrEmpty(option.Traits);
                    var caption = button.GetComponentInChildren<Text>();
                    if (hasTraits) caption.rectTransform.Anchor(0, 0, 1, 0, 6, 33, 6, -57);
                    else caption.rectTransform.Anchor(0, 0, 1, .36f, 6, 5, 6);
                    FitText(caption, 14, 18);
                    var portrait = Ui.Rect(button.transform, "OpeningKindPortrait");
                    portrait.anchorMin = portrait.anchorMax = new Vector2(.5f, 1);
                    portrait.sizeDelta = Vector2.one * (hasTraits ? 42 : 55);
                    portrait.anchoredPosition = new Vector2(0, hasTraits ? -26 : -34);
                    FillItemPortrait(portrait, option.Portrait).Fill();
                    if (hasTraits)
                    {
                        var traits = Ui.Label(button.transform, option.Traits, 15, TextAnchor.MiddleCenter, Ui.Dim);
                        traits.name = "OpeningKindTraits";
                        traits.rectTransform.Anchor(0, 0, 1, 0, 6, 8, 6, -33);
                        FitText(traits, 14, 15);
                    }
                    if (firstShop && option.Id == (S.StreetOpening ? suggested : "clothing"))
                    {
                        var recommendation = AgencyChip(button.transform, GameText.Translate("推荐"), Ui.PendingSurface, Ui.Accent, 80);
                        var chip = (RectTransform)recommendation.rectTransform.parent;
                        chip.name = "OpeningKindRecommendation";
                        float chipWidth = LayoutUtility.GetPreferredWidth(chip);
                        chip.Anchor(1, 1, 1, 1, -8 - chipWidth, -30, 8, 6);
                    }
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
                Money setup = Money.FromCents(option.Fixtures.Sum(id => FurnitureCatalog.Get(id).Price.Cents));
                balanceLine.text = $"现有 {S.Ledger.Balance}   ·   基础设施约 {setup}   ·   余 {S.Ledger.Balance - setup}（未计运费）";
                balanceLine.color = setup > S.Ledger.Balance ? Ui.Warn : Ui.Good;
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

        private static string OpeningKindTraits(string kind) => kind switch
        {
            "clothing" => "上手简单 · 利润较低",
            "restaurant" => "经营复杂 · 利润高",
            "computer" => "成本高 · 利润高",
            RetailShopTypes.Default => "资金周转慢 · 利润高",
            "secondhand" => "收购与定价 · 博弈空间大",
            "models" => "行情波动大",
            _ => ""
        };

    }
}
