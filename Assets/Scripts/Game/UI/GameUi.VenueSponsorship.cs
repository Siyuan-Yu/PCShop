using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum VenueSponsorPage { Services, Activities, Sponsor, Report }

        private sealed class VenueSponsorView
        {
            public VenueSponsorPage Page;
            public bool CheckedRegistration;
            public Button Events, Sponsor;
            public string ShopId, ProductKey, ReportId;
            public int Fee, Quantity = 1;
            public long PriceCents;
            public VenueSponsorPlan Plan;
            public int ServiceChoice;
            public Action RaceActivityEntry;
        }

        private void BuildVenueSponsorHeader(Window w, Place place, VenueSponsorView view, RectTransform leisureHeader = null)
        {
            if (S.CurrentPlace != place || !S.HasVenueSponsorship(place)) return;
            if (!view.CheckedRegistration)
            {
                view.CheckedRegistration = true;
                if (view.Page == VenueSponsorPage.Services && RegisteredEvent(place) is { } reserved)
                {
                    view.Page = VenueSponsorPage.Report;
                    view.ReportId = reserved.Id;
                }
            }
            void Go(VenueSponsorPage page)
            {
                view.Page = page;
                w.ResetScrollOnRebuild = true;
                w.Rebuild();
                if (page == VenueSponsorPage.Activities) S.ViewVenueSponsorGuideActivities(place);
                else if (page == VenueSponsorPage.Sponsor) S.FinishVenueSponsorGuide(place);
            }

            if (leisureHeader != null)
            {
                view.Events = Ui.Button(leisureHeader, GameText.Translate("近期活动"), () => Go(VenueSponsorPage.Activities), 20);
                view.Sponsor = Ui.Button(leisureHeader, "✦  " + GameText.Translate("赞助活动"), () => Go(VenueSponsorPage.Sponsor), 20, Ui.ButtonHot);
                ((RectTransform)view.Events.transform).Anchor(.62f, .15f, .715f, .85f);
                ((RectTransform)view.Sponsor.transform).Anchor(.725f, .15f, .84f, .85f);
                var title = leisureHeader.GetComponentsInChildren<Text>().FirstOrDefault(t => t.text == place.Name);
                if (title != null) title.rectTransform.Anchor(.17f, 0, .60f, 1);
            }
            else if (view.Events == null && w.TitleText != null)
            {
                var header = w.TitleText.rectTransform.parent;
                view.Events = Ui.Button(header, GameText.Translate("近期活动"), () => Go(VenueSponsorPage.Activities), 18);
                view.Sponsor = Ui.Button(header, "✦  " + GameText.Translate("赞助活动"), () => Go(VenueSponsorPage.Sponsor), 18, Ui.ButtonHot);
                ((RectTransform)view.Events.transform).Anchor(1, 0, 1, 1, -447, 8, 282, 8);
                ((RectTransform)view.Sponsor.transform).Anchor(1, 0, 1, 1, -272, 8, 104, 8);
                w.TitleText.rectTransform.offsetMax = new Vector2(-563, w.TitleText.rectTransform.offsetMax.y);
                if (w.TimeStatusText != null) w.TimeStatusText.rectTransform.Anchor(1, 0, 1, 1, -557, 0, 457, 0);
            }
            if (view.Sponsor == null) return;
            if (place.Id == GameSession.VenueSponsorGuidePlaceId)
            {
                _venueSponsorGuideWindow = w;
                _venueSponsorGuideView = view;
            }
            view.Events.name = "VenueRecentActivities";
            view.Sponsor.name = "VenueSponsorActivity";
            Ui.SetButtonFill(view.Events, Ui.SelectedButton(view.Page is VenueSponsorPage.Activities or VenueSponsorPage.Report));
            Ui.SetButtonFill(view.Sponsor, view.Page == VenueSponsorPage.Report ? Ui.ButtonSecondary : Ui.ButtonHot);
            var sponsorInk = view.Sponsor.GetComponentInChildren<Text>();
            if (sponsorInk != null) sponsorInk.fontStyle = FontStyle.Bold;
        }

        private bool BuildVenueSponsorPage(Window w, Place place, VenueSponsorView view, Transform parent)
        {
            if (view.Page == VenueSponsorPage.Services || S.CurrentPlace != place || !S.HasVenueSponsorship(place)) return false;
            switch (view.Page)
            {
                case VenueSponsorPage.Activities:
                    BuildVenueRecentActivities(w, place, view, parent);
                    break;
                case VenueSponsorPage.Report:
                    var report = S.VenueSponsorships.FirstOrDefault(a => a.Id == view.ReportId);
                    if (report != null)
                    {
                        BuildVenueCommunityDetails(parent, report, view);
                        BuildVenueCommunityActions(parent, w, place, view, report);
                    }
                    break;
                default:
                    if (BuildVenueSponsorForm(w, place, view, parent, ReturnToServices)) return true;
                    break;
            }
            AddVenueMenuBack(Ui.Row(parent, 38), ReturnToServices, 38);
            return true;

            void ReturnToServices()
            {
                view.Page = VenueSponsorPage.Services;
                w.ResetScrollOnRebuild = true;
                w.Rebuild();
            }
        }

        private static void AddVenueMenuBack(Transform row, Action back, int height) =>
            Ui.Size(Ui.Button(row, "返回场所菜单", back, 17, Ui.ButtonSecondary), 180, height);

        private void BuildVenueRecentActivities(Window w, Place place, VenueSponsorView view, Transform parent)
        {
            long since = S.Clock.Now.TotalMinutes - 30 * 1440;
            string description = VenueCommunityDescription(place);
            var sponsors = S.VenueSponsorships.Where(a => a.VenueId == place.Id && a.Starts >= since)
                .Select(a => (a.Title, a.Starts, Duration: a.Ends - a.Starts,
                    Status: a.PlayerRegistered && !a.Running && !a.Completed ? "已报名" : a.Status,
                    a.Completed, Description: description,
                    Cost: a.Completed ? null : VenueCommunityParticipationCost(place, a),
                    Open: (Action)(() =>
                {
                    if (a.Completed)
                    {
                        OpenVenueSponsorReport(a.Id);
                        return;
                    }
                    view.Page = VenueSponsorPage.Report;
                    view.ReportId = a.Id;
                    w.Rebuild();
                })));
            var events = S.CityActivities.Where(a => a.VenueId == place.Id && a.ScheduledStart >= since
                    && S.CityActivityService(a)?.EventOnly == true)
                .Select(a =>
                {
                    var service = S.CityActivityService(a);
                    return (Title: service.Name, Starts: a.ScheduledStart, Duration: (long)a.Duration,
                        Status: GameSession.CityPhaseText(a.State), Completed: !a.Active,
                        Description: service.StartText, Cost: (string)null, Open: (Action)null);
                });
            var all = sponsors.Concat(events).OrderBy(a => a.Completed)
                .ThenBy(a => a.Completed ? -a.Starts : a.Starts).ToArray();
            var upcoming = S.ActiveVenueCommunity(place) == null ? view.Plan ??= S.PlanVenueSponsorship(place, true) : null;
            bool offer = upcoming is { Starts: >= 0 };
            var list = parent;
            if (parent.GetComponentInParent<ScrollRect>() == null && parent is RectTransform content)
            {
                float listHeight = Mathf.Max(400, content.rect.height - 80);
                if ((all.Length + (offer ? 1 : 0)) * 132 > listHeight)
                    list = Ui.Scroll(parent, listHeight);
            }
            if (offer)
            {
                string blocker = S.VenueSponsorContact(place) == null ? "现在没有工作人员可以报名。" : null;
                AddCard(upcoming.Title, upcoming.Starts, upcoming.Duration, "开放报名", description,
                    VenueCommunityParticipationCost(place), false, () =>
                    ConfirmVenueCommunityRegistration(place, upcoming.Title, upcoming.Starts, null, () =>
                    {
                        view.ReportId = S.ActiveVenueCommunity(place)?.Id;
                        view.Page = VenueSponsorPage.Report;
                        w.Rebuild();
                    }), "报名参加", blocker);
            }
            foreach (var activity in all)
                AddCard(activity.Title, activity.Starts, activity.Duration, activity.Status, activity.Description,
                    activity.Cost, activity.Completed, activity.Open, activity.Completed ? "查看结算" : "查看详情");
            if (all.Length == 0 && !offer) Line(parent, "近期暂无公开活动。", 18, Ui.Dim);

            void AddCard(string title, long start, long duration, string status, string detail, string cost,
                bool completed, Action open, string action = "查看详情", string blocker = null)
            {
                var card = Ui.FlatPanel(list, "VenueActivityCard", Ui.FlatBand, Ui.FlatCardEdge).rectTransform;
                Ui.VList(card, 4, 12);
                var heading = Ui.Row(card, 32, 8);
                var icon = Ui.Artwork(heading, UiIcon.Calendar);
                if (icon != null) Ui.Size(icon, 28, 28);
                var name = Ui.Size(Ui.Label(heading, title, 22), 0, 32, 1);
                name.fontStyle = FontStyle.Bold;
                Ui.Size(Ui.Label(heading, status, 17, TextAnchor.MiddleRight,
                    completed ? Ui.Dim : status == "开放报名" ? Ui.Accent : Ui.Good), 110, 32);
                if (!string.IsNullOrWhiteSpace(detail)) Para(card, detail, 18);

                var footer = Ui.Row(card, 42, 12);
                string schedule = CityTime(start) + (duration > 0 ? $" · {duration} 分钟" : "");
                string info = string.IsNullOrEmpty(cost) ? schedule : schedule + "\n" + cost;
                Ui.Size(Ui.Label(footer, info, 16, TextAnchor.MiddleLeft, Ui.Dim), 0, 42, 1);
                if (open != null)
                {
                    var button = Ui.Size(Ui.Button(footer, action, open, 17,
                        status == "开放报名" ? Ui.ButtonHot : Ui.ButtonBg, blocker == null), 116, 40);
                    if (blocker != null) button.Tip(blocker);
                }
            }
        }

        private void ConfirmVenueCommunityRegistration(Place venue, string title, long starts,
            VenueSponsorship activity, Action registered)
        {
            Money fee = S.VenueCommunityRegistrationFee(venue, activity is { FeeCents: > 0 });
            if (!fee.IsPositive)
            {
                Register(null);
                return;
            }
            OpenWindow("确认报名", 540, 310, w =>
            {
                Line(w.Content, title, 21, Ui.Accent);
                Line(w.Content, CityTime(starts), 17);
                Para(w.Content, $"报名预付 {fee}，参加时抵扣项目费用。活动取消或结束后，未使用的金额自动退回。", 17);
                var row = Ui.Row(w.Content, 44, 8);
                Ui.Size(Ui.Button(row, GameText.Translate("返回"), w.Close, 17), 96, 42);
                string blocker = S.Ledger.CanAfford(fee) ? null : "可用现金不足";
                Ui.Size(Ui.Button(row, "支付 " + fee + " 并报名", () => Register(w), 18,
                    Ui.ButtonHot, blocker == null).Tip(blocker), 0, 42, 1);
            }, scrollContent: false);

            void Register(Window confirmation)
            {
                var reason = S.RegisterVenueCommunity(venue);
                if (reason != null) { Toast(reason); return; }
                confirmation?.Close();
                registered();
            }
        }

        private string VenueCommunityParticipationCost(Place venue, VenueSponsorship activity = null)
        {
            bool sponsored = activity is { FeeCents: > 0 };
            switch (S.VenueCommunityType(venue))
            {
                case VenueCommunityKind.Fitness:
                case VenueCommunityKind.FiveAside: return "免费参加";
                case VenueCommunityKind.Racing: return "报名 ¥0 · 观赛和参赛费用见赛场接待";
                case VenueCommunityKind.Market:
                    return sponsored ? "报名 ¥0 · 赞助含一次基础淘货" : "报名 ¥0 · 淘货和购物费用到场另计";
            }
            if (sponsored) return "报名 ¥0 · 活动项目费用由赞助承担";
            var prices = S.VenueCommunityServices(venue)
                .Select(service => S.VenueServicePayment(service.Definition, service.Choice, 1, false).Cents).ToArray();
            if (prices.Length == 0) return "报名 ¥0 · 到场确认项目费用";
            long minimum = prices.Min(), maximum = prices.Max();
            if (maximum == 0) return "免费参加";
            string range = minimum == maximum ? Money.FromCents(minimum).ToString()
                : $"{Money.FromCents(minimum)}–{Money.FromCents(maximum)}";
            if (activity is { RegistrationCreditCents: > 0 })
                return $"已预付 {Money.FromCents(activity.RegistrationCreditCents)} · 到场抵扣 · 项目单人价 {range}";
            if (activity?.PlayerRegistered == true)
                return "到场按项目收费 · 单人价 " + range;
            return minimum > 0 ? $"报名预付 {Money.FromCents(minimum)} · 到场抵扣 · 项目单人价 {range}"
                : "免费报名 · 项目单人价 " + range;
        }

        private string VenueCommunityDescription(Place venue) => S.VenueCommunityType(venue) switch
        {
            VenueCommunityKind.Restaurant => "到店选一份试菜套餐，和到场的街坊同桌吃饭、聊天。",
            VenueCommunityKind.Fishing => "租竿、选钓位，现场垂钓。",
            VenueCommunityKind.Billiards => "和到场街坊搭伴打台球，现场参加短局。",
            VenueCommunityKind.Cinema => "选场次、取票后观影。",
            VenueCommunityKind.Football => "到球场和街坊踢一场一对一。",
            VenueCommunityKind.Golf => "到练习位实际挥杆，记录击球和落点表现。",
            VenueCommunityKind.Fitness => "完成 3 轮训练，每轮选快走、器械或拉伸。",
            VenueCommunityKind.Market => "按本场主题逛旧物档口，挑选实物并鉴别。",
            VenueCommunityKind.Racing => RaceTracks.Get(venue.Id)?.Tier >= 2
                ? "到赛场接待处选观赛或参赛，按当天赛程参加。"
                : "到赛场加入车友练习，完成实际驾驶和计时。",
            VenueCommunityKind.FiveAside => GameText.Translate("到桥东运动场踢一场五人制足球。"),
            VenueCommunityKind.Karaoke => "和街坊进包间点歌，参加现场合唱。",
            VenueCommunityKind.Bar => "到场选一杯饮品，和街坊同桌试饮聊天。",
            _ => ""
        };

        private bool BuildVenueSponsorForm(Window w, Place venue, VenueSponsorView view, Transform parent, Action back)
        {
            var active = S.ActiveVenueCommunity(venue);
            if (active != null && (active.FeeCents > 0 || active.Running))
            {
                BuildVenueCommunityDetails(parent, active, view);
                BuildVenueCommunityActions(parent, w, venue, view, active);
                return false;
            }
            int familiarity = S.VenueSponsorDistrictFamiliarity(venue);
            int required = S.VenueSponsorFamiliarityRequired(venue);
            string district = GameText.Translate(GameSession.DistrictName(S.DistrictTierOf(venue)));
            string progress = GameText.Format("{0}片区工作人员熟悉度合计 {1} / {2}", district, familiarity, required);
            if (S.VenueSponsorBlocker(venue) is string blocker)
            {
                Line(parent, GameText.Translate("赞助条件"), 24, Ui.Accent);
                Para(parent, progress, 18, familiarity >= required ? Ui.Good : Ui.Warn);
                if (S.VenueSponsorContact(venue) is CityPersonState contact)
                {
                    var row = Ui.Row(parent, 76, 12);
                    var portrait = Ui.Size(Ui.Rect(row, "VenueSponsorContact"), 58, 70);
                    FitPortrait(portrait, contact.PersonId).raycastTarget = false;
                    string contactName = GameText.Translate(S.CityPerson(contact.PersonId)?.Name ?? contact.PersonId);
                    Ui.Size(ProductText(row, GameText.Format("{0} · 当班工作人员", contactName), 18), 0, 70, 1);
                    Ui.Size(Ui.Button(row, GameText.Translate("交谈"), () => OpenPersonDialogue(contact.PersonId, onClosed: w.RequestRebuild), 17), 96, 40);
                }
                Para(parent, GameText.Translate(blocker), 18, Ui.Dim);
                return false;
            }
            Para(parent, progress, 17, Ui.Good);
            var plan = view.Plan ??= S.PlanVenueSponsorship(venue, true);
            if (plan is not { Starts: >= 0 })
            {
                Para(parent, "近期找不到足够街坊有空的时段。", 18, Ui.Dim);
                return false;
            }
            var options = plan.SponsorshipOptions();
            if (options.Length == 0)
            {
                Para(parent, "这场可邀街坊不足 3 人，暂时无法赞助。", 18, Ui.Dim);
                return false;
            }
            var selectedOption = options.FirstOrDefault(option => option.Fee == view.Fee);
            if (selectedOption.Guests == 0) selectedOption = options[0];
            view.Fee = selectedOption.Fee;

            Line(parent, plan.Title + " · 赞助方案", 24, Ui.Accent);
            Line(parent, $"{CityTime(plan.Starts)} · 赞助用于{plan.Funding} · {plan.Exposure}", 17, Ui.Dim);
            var shops = S.MyShops.ToArray();
            int index = Math.Max(0, Array.FindIndex(shops, shop => shop.Place.Id == view.ShopId));
            var shop = shops[index];
            view.ShopId = shop.Place.Id;
            var storeRow = Ui.Row(parent, 40, 10);
            var storeLabel = Ui.Label(storeRow, "参与门店", 18);
            Ui.Size(storeLabel, Mathf.Ceil(storeLabel.preferredWidth) + 4, 40);
            if (shops.Length == 1) Ui.Size(Ui.Label(storeRow, S.ShopTitle(shop), 18), 0, 40, 1);
            else Ui.Size(Ui.Choice(storeRow, shops.Select(S.ShopTitle), index, next =>
            {
                view.ShopId = shops[next].Place.Id;
                view.ProductKey = null;
                w.RequestRebuild();
            }, fitWidth: true), height: 40);

            var columns = Ui.Row(parent, -1, 12);
            var sponsor = VenueSponsorColumn(columns);
            var sale = VenueSponsorColumn(columns);
            Text purchaseIntent = null;
            VenueSponsorProduct product = null;
            void Refresh()
            {
                if (purchaseIntent != null)
                {
                    double rate = S.VenueSponsorPurchaseIntent(shop, product, Money.FromCents(view.PriceCents));
                    purchaseIntent.text = $"预计购买意愿 {rate:P0} · 约售 {Math.Min(view.Quantity, (int)Math.Round(selectedOption.Guests * rate))} 件";
                }
            }
            Line(sponsor, "赞助规模", 18, Ui.Accent);
            var optionRow = Ui.Row(sponsor, 110, 8);
            foreach (var option in options)
            {
                bool selected = view.Fee == option.Fee;
                string label = $"<b>{Money.FromYuan(option.Fee)}</b>\n预计 {option.Guests} 人"
                    + $"\n<size=15>知名度 +{GameSession.VenueSponsorAwareness(option.Guests):0.0}"
                    + $"\n口碑 +{GameSession.VenueSponsorReputation(option.Guests):0.0}</size>";
                Ui.Size(Ui.Button(optionRow, label, () =>
                {
                    if (view.Fee == option.Fee) return;
                    view.Fee = option.Fee;
                    w.Rebuild();
                }, 18, Ui.SelectedButton(selected)), 0, 110, 1);
            }
            Line(sponsor, "知名度和口碑按实到人数计入本店柜台", 16, Ui.Dim);

            var products = S.VenueSponsorProducts(shop).ToArray();
            int chosen = Array.FindIndex(products, item => item.Key == view.ProductKey);
            product = chosen >= 0 ? products[chosen] : null;
            Line(sale, "活动特卖", 18, Ui.Accent);
            if (products.Length == 0) Line(sale, "这家店暂无可参加特卖的现货。", 16, Ui.Dim);
            else Ui.Size(Ui.Choice(Ui.Row(sale, 36), new[] { "不参加特卖" }.Concat(products.Select(item => item.Name)), chosen + 1, next =>
            {
                var selection = next == 0 ? null : products[next - 1];
                view.ProductKey = selection?.Key;
                view.Quantity = Math.Min(10, selection?.Count ?? 1);
                view.PriceCents = selection == null ? 0 : Math.Clamp(selection.Price.Scale(.8).Cents, 1, selection.Price.Cents - 1);
                w.RequestRebuild();
            }, fitWidth: true), height: 36);
            if (product != null)
            {
                view.Quantity = Math.Clamp(view.Quantity, 1, product.Count);
                view.PriceCents = Math.Clamp(view.PriceCents, 1, product.Price.Cents - 1);
                var pair = Ui.Row(sale, 65, 10);
                var quantity = VenueSponsorColumn(pair, padded: false);
                var price = VenueSponsorColumn(pair, padded: false);
                VenueSponsorshipSlider(quantity, "数量", 1, product.Count, view.Quantity,
                    value => $"{value} 件", value => { view.Quantity = (int)value; Refresh(); });
                VenueSponsorshipSlider(price, "活动价", 1, product.Price.Cents - 1, view.PriceCents,
                    value => Money.FromCents(value).ToString(), value => { view.PriceCents = value; Refresh(); });
                purchaseIntent = Line(sale, "", 17, Ui.Good);
                Line(sale, $"店内售价 {product.Price} · 最多 {product.Count} 件 · 未售退回原店", 15, Ui.Dim);
            }
            Refresh();
            var cost = Money.FromYuan(selectedOption.Fee);
            bool canPay = S.Ledger.CanAfford(cost);
            if (!canPay) Line(parent, $"可用现金 {S.Ledger.Balance} · 还差 {cost - S.Ledger.Balance}", 17, Ui.Warn);
            var actions = Ui.Row(parent, 44, 8);
            AddVenueMenuBack(actions, back, 44);
            Ui.FitButtonWidth(Ui.Button(actions, "确认赞助 · " + cost, () =>
            {
                var failure = S.BookVenueSponsorship(venue, view.ShopId, selectedOption.Fee, product?.Key, view.Quantity, Money.FromCents(view.PriceCents));
                if (failure != null) { Toast(failure); view.Plan = null; }
                w.Rebuild();
            }, 19, Ui.ButtonHot, canPay), 44);
            return true;
        }

        private static RectTransform VenueSponsorColumn(Transform parent, bool padded = true)
        {
            var column = padded ? Ui.FlatPanel(parent, "VenueSponsorSection", Ui.FlatWell).rectTransform : Ui.Rect(parent, "VenueSponsorFields");
            Ui.VList(column, 4, padded ? 9 : 0);
            Ui.Size(column, 0, -1, 1);
            return column;
        }

        private static void VenueSponsorshipSlider(Transform parent, string caption, long minimum, long maximum, long selected,
            Func<long, string> format, Action<long> onChange)
        {
            var row = Ui.Row(parent, 26, 4);
            Ui.Size(Ui.Label(row, caption, 16), 0, 26, 1);
            var readout = Ui.Size(Ui.Label(row, format(selected), 16, TextAnchor.MiddleRight, Ui.Accent), 86, 26);
            var control = Ui.Size(Ui.Rect(parent, caption), -1, 24);
            var slider = control.gameObject.AddComponent<Slider>();
            Ui.FlatPanel(control, "Track", Ui.Edge).rectTransform.Anchor(0, .35f, 1, .65f, 8, 0, 8, 0);
            var fillArea = Ui.Rect(control, "FillArea").Anchor(0, .35f, 1, .65f, 8, 0, 8, 0);
            var fill = Ui.FlatPanel(fillArea, "Fill", Ui.Good);
            fill.rectTransform.Fill();
            var track = Ui.Rect(control, "HandleArea").Anchor(0, 0, 1, 1, 9, 0, 9, 0);
            var handle = Ui.FlatPanel(track, "Handle", Ui.ButtonHot);
            handle.rectTransform.Anchor(0, .08f, 0, .92f);
            handle.rectTransform.sizeDelta = new Vector2(18, 0);
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = 0;
            slider.maxValue = Mathf.Min(10000, maximum - minimum);
            slider.wholeNumbers = true;
            slider.interactable = minimum != maximum;
            float steps = slider.maxValue;
            slider.SetValueWithoutNotify(steps > 0 ? (float)((selected - minimum) * (double)steps / (maximum - minimum)) : 0);
            slider.onValueChanged.AddListener(value =>
            {
                long amount = steps > 0 ? minimum + (long)Math.Round((maximum - minimum) * value / (double)steps) : minimum;
                readout.text = format(amount);
                onChange(amount);
            });
        }

        private void BuildVenueCommunityDetails(Transform parent, VenueSponsorship activity, VenueSponsorView view = null)
        {
            Line(parent, activity.Title + " · " + activity.Status, 24, Ui.Accent);
            var fee = Money.FromCents(activity.FeeCents);
            var sponsor = fee.IsPositive ? $" · {activity.ShopName}赞助 {Ui.Emphasize((-fee).ToString(), Ui.Warn)}" : "";
            var player = activity.PlayerJoined ? " · 你已参加" : activity.PlayerRegistered ? " · 已报名" : "";
            var venueName = S.City.HasPlace(activity.VenueId) ? S.City.GetPlace(activity.VenueId).Name : activity.VenueId;
            Line(parent, $"{CityTime(activity.Starts)} · {venueName}{sponsor}{player}", 17, Ui.Dim);
            if (S.City.HasPlace(activity.VenueId))
            {
                var venue = S.City.GetPlace(activity.VenueId);
                string description = VenueCommunityDescription(venue);
                if (!string.IsNullOrEmpty(description)) Para(parent, description, 18);
                Line(parent, VenueCommunityParticipationCost(venue, activity), 17, Ui.Dim);
            }
            var guests = activity.Arrived;
            string attendance = $"到场街坊 {guests.Length} 人";
            if (view != null && activity.Running && activity.PlayerRegistered && S.CurrentPlace?.Id == activity.VenueId
                && S.VenueCommunityType(S.CurrentPlace) is VenueCommunityKind.Restaurant or VenueCommunityKind.Bar)
            {
                var services = S.VenueCommunityServices(S.CurrentPlace);
                if (services.Length > 0)
                {
                    var service = services[Math.Clamp(view.ServiceChoice, 0, services.Length - 1)];
                    guests = S.VenueCompanionIds(activity, service.Definition.Minutes);
                    attendance += guests.Length == 0 ? " · 暂时没有同桌" : $" · 和你同桌的有 {guests.Length} 人";
                }
            }
            Line(parent, activity.Running ? attendance
                : activity.FeeCents > 0 ? "场所按时组织 · 可自选是否到场" : "场所负责组织 · 已记入日程", 18, Ui.Good);
            if (guests.Length > 0)
            {
                string NameOf(string id) => S.CityPerson(id)?.Name
                    ?? S.Employees.FirstOrDefault(row => row.Person.PersonId == id)?.Person.Name
                    ?? Rosters.Get(id)?.Name ?? Residents.Get(id)?.Person?.Name ?? "街坊";
                if (guests.Length <= 5 && activity.Running && activity.PlayerRegistered)
                {
                    var seats = Ui.Row(parent, 78, 10);
                    foreach (var id in guests)
                    {
                        var seat = Ui.Size(Ui.Rect(seats, "EventGuest"), 0, 78, 1);
                        var portrait = Ui.Rect(seat, "Face").Anchor(.5f, 0, .5f, 1, -26, 25, -26, 1);
                        FitPortrait(portrait, id).raycastTarget = false;
                        Ui.Label(seat, NameOf(id), 16, TextAnchor.MiddleCenter).rectTransform.Anchor(0, 0, 1, 0, 0, 0, 0, -24);
                    }
                }
                else Para(parent, string.Join("、", guests.Select(NameOf)), 16, Ui.Dim);
            }
            if (!string.IsNullOrWhiteSpace(activity.PlayerResult))
                Para(parent, "我的现场记录 · " + activity.PlayerResult, 17, Ui.Accent);
            if (activity.VenueId == GameSession.OldMarketVenueId)
                Line(parent, "本场主题 · " + OldMarketHuntCatalog.Stalls[GameSession.VenueMarketTheme(activity.Starts)], 17, Ui.Accent);
            if (activity.Product is GameSession.EventStock product)
                Line(parent, $"{product.Name} · 备货 {product.Count} 件 · {Money.FromCents(activity.SaleCents)}", 17);
        }

        private void BuildVenueCommunityActions(Transform parent, Window w, Place venue, VenueSponsorView view, VenueSponsorship activity)
        {
            if (activity.Completed) return;
            if (!activity.Running)
            {
                if (!activity.PlayerRegistered)
                    Ui.Size(Ui.Button(parent, "报名参加", () =>
                        ConfirmVenueCommunityRegistration(venue, activity.Title, activity.Starts, activity, w.Rebuild),
                        18, Ui.ButtonHot), -1, 39);
                return;
            }
            var blocker = S.VenueCommunityPlayBlocker(activity);
            switch (S.VenueCommunityType(venue))
            {
                case VenueCommunityKind.FiveAside:
                    var footballBlocker = S.FiveAsideBlocker(activity);
                    Ui.Size(Ui.Button(parent, GameText.Translate("上场比赛"),
                        () => OpenFootballPreparation(community: activity), 18, Ui.ButtonHot,
                        footballBlocker == null).Tip(GameText.Translate(footballBlocker)), -1, 39);
                    break;
                case VenueCommunityKind.Fitness:
                    Line(parent, $"训练进度 {activity.FitnessRounds} / 3", 17, Ui.Accent);
                    if (activity.FitnessRounds >= 3) return;
                    var modes = Ui.Row(parent, 38, 8);
                    string[] names = { "快走", "器械", "拉伸" };
                    for (int i = 0; i < names.Length; i++)
                    {
                        int mode = i;
                        Ui.Size(Ui.Button(modes, names[i] + " · 10 分钟", () =>
                        {
                            if (S.DoVenueFitnessRound(activity, mode)) w.Rebuild();
                        }, 17, Ui.ButtonHot, blocker == null).Tip(blocker), 0, 38, 1);
                    }
                    break;
                case VenueCommunityKind.Racing:
                    var track = RaceTracks.Get(venue.Id);
                    bool formal = track?.Tier >= 2 && S.CurrentRaceMeeting != RaceMeeting.None;
                    Ui.Size(Ui.Button(parent, formal ? "前往赛场接待 · 观赛或参赛" : "加入车友练习", () =>
                    {
                        if (!S.AttendVenueCommunityRace(activity)) return;
                        view.Page = VenueSponsorPage.Services;
                        view.RaceActivityEntry?.Invoke();
                        w.Rebuild();
                    }, 17, Ui.ButtonHot, blocker == null && view.RaceActivityEntry != null).Tip(blocker), -1, 38);
                    break;
                default:
                    var services = S.VenueCommunityServices(venue);
                    if (services.Length == 0) return;
                    int index = Math.Clamp(view.ServiceChoice, 0, services.Length - 1);
                    var service = services[index];
                    var row = Ui.Row(parent, 41, 8);
                    if (services.Length > 1)
                        Ui.Size(Ui.Choice(row, services.Select(s => s.Name), index, selected =>
                        {
                            view.ServiceChoice = selected;
                            w.RequestRebuild();
                        }, fitWidth: true), height: 37);
                    else Ui.Size(Ui.Label(row, service.Name, 17), 0, 37, 1);
                    var price = S.VenueCommunityServiceDue(activity, service);
                    string label = price.IsPositive ? $"参加 · 支付 {price}" : "和街坊一起参加";
                    if (activity.RegistrationCreditCents > 0)
                        label = price.IsPositive ? $"参加 · 补 {price}" : "参加 · 预付款抵扣";
                    Ui.Size(Ui.Button(row, label, () =>
                    {
                        if (S.BeginVenueCommunityService(activity, service)) OpenVenueCommunityPlay(w, venue);
                    }, 17, Ui.ButtonHot, blocker == null).Tip(blocker), 244, 39);
                    break;
            }
        }

        private void OpenVenueCommunityPlay(Window parent, Place venue)
        {
            parent.Close();
            if (S.FishingActive) OpenFishing();
            else if (S.CurrentOnsite != null) OpenOnsitePlay();
            else if (S.LiveLeisure != null) OpenLeisurePlay();
            else if (GameSession.IsKaraokeActivity(S.RunningCityActivity)) OpenKaraokeRoom();
            else if (venue.Id == GameSession.OldMarketVenueId)
            {
                if (S.MarketHuntRemaining > 0) OpenMarketHunt();
                else OpenOldMarket(venue, null, showReception: true);
            }
            else if (GameSession.IsBarWalkIn(S.RunningCityActivity)) OpenBarRoom(venue);
            else if (GameSession.IsBarVisit(S.RunningCityActivity)) OpenBarCounter(venue);
            else if (S.RunningCityActivity is CityActivity activity) TryOpenVenueActivityCg(activity);
        }

        private void CheckVenueSponsorSettlement()
        {
            if (AnyModalOpen || S.IsGameOver || S.IsWorking || S.IsTimeAdvancing || S.Racing || ExpoHudOpen
                || S.CityActivityExclusive || S.FishingActive || OnsiteInputActive || KaraokeInputActive
                || _ctrl.Placing || _ctrl.PetFocusActive || S.PendingEvent != null) return;
            while (S.PendingVenueSponsorSettlement() is VenueSponsorship settlement)
            {
                if (!settlement.PlayerJoined || S.VenueCommunitySettledServices(settlement).Length == 0)
                {
                    OpenVenueSponsorReport(settlement.Id);
                    return;
                }
                // The player already has a receipt for the experience. The business report is in the calendar.
                settlement.SettlementNoticePending = false;
            }
        }

        private VenueSponsorship RegisteredEvent(Place place) =>
            S.VenueSponsorships.FirstOrDefault(a => a.VenueId == place.Id && a.PlayerRegistered && a.Running && !a.Completed && !a.PlayerJoined);

        private string VenueSponsorGoLabel(VenueSponsorship activity) =>
            S.CurrentPlace?.Id != activity.VenueId ? "前往赴约"
                : activity.PlayerRegistered && activity.Running && !activity.PlayerJoined ? "参加活动" : "打开场所菜单";

        private void GoToVenueSponsor(VenueSponsorship activity)
        {
            if (activity.Completed || !S.City.HasPlace(activity.VenueId)) return;
            if (_ctrl.Placing) { Toast("请先结束摆放家具。"); return; }
            var venue = S.City.GetPlace(activity.VenueId);
            CloseAllWindows();
            if (S.CurrentPlace == venue) OnEnteredPlace(venue);
            else _ctrl.GoToPlace(venue);
        }

        private void OpenVenueSponsorReport(string id)
        {
            var activity = S.VenueSponsorships.FirstOrDefault(a => a.Id == id);
            if (activity == null) return;
            if (activity.Completed)
            {
                OpenCompletedVenueActivity(activity);
                return;
            }
            OpenWindow(activity.Title, 760, 550, w =>
            {
                BuildVenueCommunityDetails(w.Content, activity);
                var actions = Ui.Row(w.Content, 42, 8);
                Ui.FitButtonWidth(Ui.Button(actions, GameText.Translate("返回"), w.Close, 18, Ui.ButtonSecondary), 42);
                if (S.City.HasPlace(activity.VenueId))
                    Ui.FitButtonWidth(Ui.Button(actions, VenueSponsorGoLabel(activity), () => GoToVenueSponsor(activity),
                        18, Ui.ButtonHot), 42);
            }, fitContent: true);
        }
    }
}
