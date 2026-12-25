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
        private string CityActivityMenuOrTravelBlocker(string id)
        {
            if (S.CityActivityExclusive && S.RunningCityActivity?.Id != id) return "正在参加活动，请先结束当前活动";
            var activity = S.CityActivities.FirstOrDefault(a => a.Id == id && a.Active);
            if (activity != null && S.CurrentPlace?.Id == activity.VenueId && !S.IsWorking && !S.IsGameOver)
                return null; // Browsing the current venue is not leaving or starting another activity.
            // Keep early departures clickable so the player can see when to leave.
            return S.CityActivityTravelBlocker(id, checkDepartureTime: false);
        }

        private CityActivity _waitingForQuickOuting;

        private void CheckQuickOutingArrival()
        {
            var outing = _waitingForQuickOuting;
            if (outing == null) return;
            // Only resume a trip accepted in this session, while the player stays there.
            if (!outing.Active || !S.CityActivities.Contains(outing) || S.CurrentPlace?.Id != outing.VenueId
                || S.Trip != null || S.CityIntent != null || S.IsWorking || S.IsGameOver || S.IsSleeping
                || S.CityActivityExclusive || outing.ServiceConfirmed || S.Clock.Now.TotalMinutes > outing.ScheduledStart)
            {
                _waitingForQuickOuting = null;
                return;
            }
            if (!outing.RendezvousReady || AnyModalOpen || S.PendingEvent != null || S.IsTimeAdvancing
                || S.Racing || _ctrl.Placing || MainMenuOpen) return;
            _waitingForQuickOuting = null;
            if (S.TryBeginQuickOuting(outing.Id)) OpenCityVenue(S.CurrentPlace, outing.Id);
        }

        private bool ShowActivityArrivalNotice(Place place, string id)
        {
            if (id == null) return false;
            var activity = S.CityActivities.FirstOrDefault(a => a.Id == id);
            if (activity == null || !activity.Active || activity.VenueId != place.Id)
            {
                Toast(GameText.Translate("日程已经结束。"));
                return true;
            }
            if (activity.State == CityActivityPhase.Running || GameSession.IsRaceAidActivity(activity)) return false;
            long opensAt = activity.ScheduledStart - GameSession.CityArrivalWindowMinutes;
            if (S.Clock.Now.TotalMinutes >= opensAt) return false;
            if (GameSession.IsQuickOuting(activity))
            {
                _waitingForQuickOuting = activity;
                Toast(GameText.Format("你先到了{0}，最早 {1} 可以入场。同行者到齐就自动开始。", LocalizedPlaceTitle(place.Id), BarClock(opensAt)));
                return true;
            }
            Toast(GameText.Format("已到{0}。{1} 起可从日程打开预约。", LocalizedPlaceTitle(place.Id), CityTime(opensAt)));
            return true;
        }

        private void GoToScheduledCityActivity(string id)
        {
            var activity = S.CityActivities.FirstOrDefault(a => a.Id == id && a.Active);
            if (activity == null) { Toast(GameText.Translate("日程已经结束。")); return; }
            if (_ctrl.Placing) { Toast(GameText.Translate("请先结束摆放家具。")); return; }
            string why = CityActivityMenuOrTravelBlocker(id);
            if (why != null) { Toast(GameText.Dialogue(why)); return; }
            bool here = S.CurrentPlace?.Id == activity.VenueId;
            if (!here && S.CityActivityEarlyDepartureHint(activity) is string early)
            {
                Popup(GameText.Translate("赴约提醒"), GameText.Dialogue(early));
                return;
            }
            CloseAllWindows();
            if (here) OpenCityVenue(S.City.GetPlace(activity.VenueId), id);
            else S.GoToCityActivity(id);
        }
        private string _openedCookTasting;
        private GameSession _cookTastingSession;
        private Window _cookTastingWindow;

        private void CheckCookTasting()
        {
            if (!ReferenceEquals(_cookTastingSession, S))
            {
                _cookTastingSession = S;
                _openedCookTasting = null;
            }
            var activity = S.RunningCityActivity;
            if (MainMenuOpen || AnyModalOpen || PopupOpen || _ctrl.Placing || S.IsGameOver
                || !GameSession.IsCookTasting(activity) || activity.Id == _openedCookTasting
                || S.CurrentPlace?.Id != activity.VenueId) return;
            OpenCookTasting(activity.Id);
        }

        private bool TryOpenCookTasting(Place place, string activityId)
        {
            if (place == null || S.CurrentPlace != place || S.IsWorking || S.IsGameOver) return false;
            var activity = S.RunningCityActivity;
            if (!GameSession.IsCookTasting(activity) || activity.VenueId != place.Id)
                activity = S.PendingVenueActivity(place, activityId);
            if (!GameSession.IsCookTasting(activity)) return false;
            if (activity.State != CityActivityPhase.Running) S.PrepareVenueCompanions(place, activity.Id);
            OpenCookTasting(activity.Id);
            return true;
        }

        private void OpenCookTasting(string id)
        {
            if (_cookTastingWindow is { Closed: false }) return;
            _cookTastingWindow = OpenWindow(GameText.Translate("罗师傅的新菜试吃"), 900, 590, w =>
            {
                var activity = S.CityActivities.FirstOrDefault(a => a.Id == id && a.Active);
                if (!GameSession.IsCookTasting(activity) || S.CurrentPlace?.Id != activity.VenueId)
                {
                    Para(w.Content, GameText.Translate("这次试吃已经结束。"), 19);
                    return;
                }

                if (activity.State != CityActivityPhase.Running)
                {
                    w.DialogIllustration = BuildEventCg(w.Content, new EventCgFrame("friend_meal", personId: "res_cook", seated: true), 300);
                    Para(w.Content, GameText.Translate("罗师傅给你留了座。「今天试三道菜，我一道一道上。你尝完告诉我实话。」"), 20);
                    string blocker = S.VenueAppointmentStartBlocker(activity);
                    Line(w.Content, blocker == null ? GameText.Format("罗师傅招待 · 约 {0} 分钟", activity.Duration)
                        : GameText.Dialogue(blocker), 17, blocker == null ? Ui.Dim : Ui.Warn);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("入座试吃"), () =>
                    {
                        if (S.StartVenueAppointment(id)) w.Rebuild();
                    }, 20, Ui.ButtonHot, blocker == null), -1, 46);
                    return;
                }

                _cookTastingSession = S;
                _openedCookTasting = id;
                int dishIndex = GameSession.CookTastingDishIndex(activity);
                var dish = GameSession.CookTastingDishes[dishIndex];
                int review = GameSession.CookTastingReviewIndex(activity, dishIndex);
                bool tasted = GameSession.HasTastedCooksDish(activity, dishIndex);
                string dishName = GameText.Translate(dish.Name);
                Line(w.Content, GameText.Format("第 {0} / {1} 道 · {2}", dishIndex + 1, GameSession.CookTastingDishes.Count, dishName), 22, Ui.Accent);
                w.DialogIllustration = BuildEventCg(w.Content, new EventCgFrame("friend_meal", dish.Art, "res_cook", seated: true), 300, featureDish: true);

                if (!tasted)
                {
                    Para(w.Content, GameText.Dialogue(dish.Served), 20);
                    Ui.Size(Ui.Button(w.Content, GameText.Format("试吃{0}", dishName), () =>
                    {
                        if (S.TasteCooksDish(id, dishIndex)) w.Rebuild();
                    }, 20, Ui.ButtonHot), -1, 46).name = "CookTastingTaste";
                }
                else if (review < 0)
                {
                    Para(w.Content, GameText.Dialogue(dish.Tasted), 20);
                    if (!string.IsNullOrEmpty(activity.CookTastingEffects))
                        Line(w.Content, ShowCookTastingEffects(activity.CookTastingEffects), 17, Ui.Accent);
                    for (int i = 0; i < dish.Opinions.Length; i++)
                    {
                        int choice = i;
                        Ui.Size(Ui.Button(w.Content, GameText.Translate(dish.Opinions[i]), () =>
                        {
                            if (S.ReviewCooksDish(id, dishIndex, choice) != null) w.Rebuild();
                        }, 19), -1, 42).name = $"CookTastingReview_{dishIndex}_{choice}";
                    }
                }
                else
                {
                    Para(w.Content, GameText.Dialogue(dish.Replies[review]), 20);
                    if (dishIndex + 1 < GameSession.CookTastingDishes.Count)
                        Ui.Size(Ui.Button(w.Content, GameText.Translate("上下一道菜"), () =>
                        {
                            if (S.ServeNextCooksDish(id, dishIndex)) w.Rebuild();
                        }, 20, Ui.ButtonHot), -1, 46).name = "ServeNextCookTastingDish";
                    else
                        Ui.Size(Ui.Button(w.Content, GameText.Translate("结束试吃并结算"), () =>
                        {
                            FinishVenueActivity(w, activity, () => S.FinishManualCityActivity(id));
                        }, 20, Ui.ButtonHot, S.CanFinishManualCityActivity(id)), -1, 46).name = "FinishCookTasting";
                }

                Ui.Size(Ui.Button(w.Content, GameText.Translate("提前离开"), () => ConfirmEndCityActivity(activity, false), 17, Ui.ButtonDanger), -1, 38);
            }, fitContent: true);
        }

        private static string ActivityDescriptionText(string text) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Dim)}>{text}</color>";

        private static string ShowCookTastingEffects(string effects)
        {
            if (MenuLocalization.Current == GameLanguage.Chinese) return effects;
            return string.Join(" · ", effects.Split(new[] { " · " }, StringSplitOptions.None).Select(effect =>
            {
                int separator = effect.IndexOf(' ');
                return separator < 0 ? GameText.Translate(effect) : GameText.Translate(effect.Substring(0, separator)) + effect.Substring(separator);
            }));
        }

        private static string CookTastingSettlementText(CityActivity activity)
        {
            return string.Join("\n", GameSession.CookTastingDishes.Select((dish, index) =>
            {
                if (!GameSession.HasTastedCooksDish(activity, index)) return null;
                int review = GameSession.CookTastingReviewIndex(activity, index);
                string tasted = GameText.Format("试吃了{0}。", GameText.Translate(dish.Name));
                return review < 0 ? tasted : tasted + " " + GameText.Format("你的评价是「{0}」。", GameText.Translate(dish.Opinions[review]));
            }).Where(text => text != null));
        }

        private static string VenuePlayerEffects(CityVenueService service, bool includeRelation = true, bool compact = false)
        {
            static string Format(params (string Label, double Value)[] changes) => string.Join(" · ", changes
                .Where(change => change.Value != 0)
                .Select(change => Ui.Emphasize($"{GameText.Translate(change.Label)} {change.Value:+0.#;-0.#}", Ui.ChangeColor(change.Value))));

            double energy = service.Energy < 0 ? service.Energy * PlayerStats.EnergyConsumptionMultiplier : service.Energy;
            string during = Format(("饱腹", service.Hunger), ("精力", energy), ("心情", service.Mood), ("营养", service.Nutrition));
            string after = Format(("健康", service.Health), ("魅力", service.Charm), ("见识", service.Intelligence));
            string relation = includeRelation && service.Relation > 0
                ? Ui.Emphasize(GameText.Format("同行好感最多 +{0}", GameSession.CityActivityRelationLimit(service)), Ui.Good)
                : "";
            return string.Join(compact ? " · " : "\n", new[]
            {
                during, after.Length == 0 ? "" : ActivityDescriptionText(GameText.Format("完成后 {0}", after)), relation
            }.Where(line => line.Length != 0));
        }

        private static void BuildVenueEffectPreview(Transform parent, CityVenueService service, bool includeRelation)
        {
            if (!string.IsNullOrEmpty(service.Description)) Para(parent, GameText.Dialogue(service.Description), 16, Ui.Dim);
            string effects = VenuePlayerEffects(service, includeRelation, compact: true);
            if (effects.Length != 0) Para(parent, effects, 16, Ui.Dim);
        }

        private void BuildPartnerActivityChoices(Window w, CityActivity activity, Transform parent = null,
            string returnLabel = "继续活动")
        {
            parent ??= w.Content;
            BuildRelationshipOutingButton(parent, activity, w.RequestRebuild, returnLabel);
            string line = S.PartnerActivityLine(activity);
            if (line == null) return;
            if (!S.PersonalMoment(activity).Illustrated) Para(parent, GameText.Dialogue(line), 17, Ui.Accent);
            if (!S.CanTalkToActivityPartner(activity)) return;
            var row = Ui.Row(parent, 40, 6);
            void Interact(bool holdHands)
            {
                string partner = S.ActivityPartnerId(activity);
                string reply = S.InteractWithActivityPartner(activity.Id, holdHands);
                var person = S.CityPerson(partner);
                if (reply == null || person == null) return;
                OpenDialogue(partner, person.Name, S.CityPersonRole(partner), "", null, onClosed: w.RequestRebuild,
                    start: ctx =>
                    {
                        ctx.ShowRelationshipReaction = true;
                        ctx.AlternateRelationshipReaction = holdHands;
                        ctx.Finish(reply, "继续约会");
                    });
            }
            Ui.Size(Ui.Button(row, GameText.Translate(S.HasActivityPartnerInteraction(activity, true) ? "牵过手了" : "牵手"),
                () => Interact(true), 16, Ui.ButtonSecondary, !S.HasActivityPartnerInteraction(activity, true)), -1, 40, 1);
            Ui.Size(Ui.Button(row, GameText.Translate(S.HasActivityPartnerInteraction(activity, false) ? "聊过心事了" : "聊聊心事"),
                () => Interact(false), 16, Ui.ButtonSecondary, !S.HasActivityPartnerInteraction(activity, false)), -1, 40, 1);
        }

        private void BuildCityVenue(Window w, Place place) => BuildCityVenue(w, place, null);

        // Cell order matches the atlas, from the top-left across each row.
        private enum VenueActivityIcon
        {
            Microphone, Basketball, Football, Golf,
            Rowboat, Fishing, Billiards, Cinema,
            FerrisWheel, RollerCoaster, Carousel, RingToss,
            Poker, Claw, Pachinko, Ticket
        }

        private static Texture2D _venueActivityAtlas;

        private RectTransform AddVenueServiceIcon(Transform parent, CityActivityDefinition definition, int? choice,
            float size = 56)
        {
            var slot = Ui.Size(Ui.Rect(parent, "VenueServiceIcon"), size, size);
            // Rows may stretch the slot vertically. Keep the illustration itself square.
            var square = Ui.Rect(slot, "VenueServiceArtwork");
            square.anchorMin = square.anchorMax = new Vector2(.5f, .5f);
            square.sizeDelta = new Vector2(size, size);
            string business = S.City.HasPlace(definition?.VenueId) ? S.City.GetPlace(definition.VenueId).Business : null;
            string id = definition?.LogicalId ?? definition?.Id;

            if (business == "venue_restaurant" && choice is int mealChoice)
            {
                var dish = Resources.Load<Texture2D>("EventCg/" + RestaurantDishArt(definition, mealChoice));
                if (dish != null)
                {
                    string sideArt = definition.Id.EndsWith("_premium1", StringComparison.Ordinal) ? "prop_tastingsoup"
                        : definition.Id.EndsWith("_premium2", StringComparison.Ordinal) ? "prop_tastingtofu" : null;
                    var side = sideArt == null ? null : Resources.Load<Texture2D>("EventCg/" + sideArt);
                    if (side == null) EventCgImage(square, "Dish", dish);
                    else
                    {
                        EventCgImage(Ui.Rect(square, "MainCourse").Anchor(0, .17f, .83f, 1), "Dish", dish);
                        EventCgImage(Ui.Rect(square, "SideCourse").Anchor(.53f, .06f, 1, .53f), "Dish", side);
                    }
                    return slot;
                }
            }
            if (business == "venue_bar")
            {
                var drink = choice is int drinkChoice ? definition.Service(drinkChoice).BarDrink : BarDrinkStyle.None;
                if (drink == BarDrinkStyle.None) FillItemPortrait(square, "soda").Fill();
                else
                {
                    var cup = Ui.Rect(square, "Drink").Fill(2).gameObject.AddComponent<VenueDrinkGraphic>();
                    cup.Drink = drink;
                    cup.raycastTarget = false;
                }
                return slot;
            }
            if (id is "old_market" or "oldmarket_visit" || definition?.VenueId == GameSession.OldMarketVenueId)
            {
                FillItemPortrait(square, "oldmarket:radio").Fill();
                return slot;
            }
            var sharedIcon = business == "venue_restaurant" ? UiIcon.Hunger
                : GameSession.IsParkWalk(definition) || id is "hike" or "park_walk" ? UiIcon.Walk
                : definition == null || id?.StartsWith("race_", StringComparison.Ordinal) == true ? UiIcon.Racing
                : id == "market" ? UiIcon.Wholesale
                : definition.VenueId == "life_expo" ? UiIcon.Display : UiIcon.None;
            if (sharedIcon != UiIcon.None)
            {
                Ui.Artwork(square, sharedIcon)?.rectTransform.Fill(2);
                return slot;
            }

            var icon = VenueIconFor(definition, id, business);
            _venueActivityAtlas ??= Resources.Load<Texture2D>("UiArt/VenueActivities");
            if (_venueActivityAtlas != null)
            {
                const int columns = 4;
                const float cell = 1f / columns;
                int index = (int)icon;
                var image = EventCgImage(square, icon.ToString(), _venueActivityAtlas);
                image.uvRect = new Rect(index % columns * cell, 1 - (index / columns + 1) * cell, cell, cell);
            }
            else Ui.Artwork(square, UiIcon.Leisure)?.rectTransform.Fill(2);
            return slot;
        }

        private static VenueActivityIcon VenueIconFor(CityActivityDefinition definition, string id, string business)
        {
            switch (GameSession.RideFor(definition.Id))
            {
                case AmusementRide.FerrisWheel: return VenueActivityIcon.FerrisWheel;
                case AmusementRide.RollerCoaster: return VenueActivityIcon.RollerCoaster;
                case AmusementRide.Carousel: return VenueActivityIcon.Carousel;
                case AmusementRide.RingToss: return VenueActivityIcon.RingToss;
            }
            switch (CityLifeCatalog.LeisureAt(definition.VenueId))
            {
                case LeisureGame.Billiards: return VenueActivityIcon.Billiards;
                case LeisureGame.Cinema: return VenueActivityIcon.Cinema;
                case LeisureGame.Poker: return VenueActivityIcon.Poker;
                case LeisureGame.Claw: return VenueActivityIcon.Claw;
                case LeisureGame.Pachinko: return VenueActivityIcon.Pachinko;
            }
            if (id == "football" || definition.Id == CityLifeCatalog.FootballPenaltyId) return VenueActivityIcon.Football;
            if (id == GameSession.ParkRowingActivityId) return VenueActivityIcon.Rowboat;
            if (definition.VenueId == GameSession.FishingVenueId) return VenueActivityIcon.Fishing;
            if (id == "golf" || business == "venue_golf") return VenueActivityIcon.Golf;
            return business == "venue_ktv" ? VenueActivityIcon.Microphone : VenueActivityIcon.Ticket;
        }

        private void AddVenueButtonIcon(Button button, CityActivityDefinition definition, int? choice, float size)
        {
            const float left = 8;
            AddVenueServiceIcon(button.transform, definition, choice, size)
                .Anchor(0, .5f, 0, .5f, left, -size / 2, -left - size, -size / 2);
            var caption = button.GetComponentInChildren<Text>();
            caption.rectTransform.Anchor(0, 0, 1, 1, left + size + 6, 3, 8, 3);
        }

        private void BuildVenuePasses(Window w, Transform parent, CityActivityDefinition[] definitions,
            CityActivity booking, bool here, string action, string buttonPrefix, Action openPlay)
        {
            if (BuildVenueWalkIn(w, parent)) return;
            foreach (var definition in definitions)
            {
                int minutes = booking?.Duration ?? definition.Minutes;
                bool football = definition.Id == CityLifeCatalog.FootballPenaltyId;
                bool confirmed = booking?.ServiceConfirmed == true;
                bool canInvite = here && booking == null && definition.WalkInCapacity(0) > 1;
                int choice = confirmed ? booking.ServiceChoice : 0;
                var price = S.CityActivityEntryPrice(definition, choice, booking);
                string duration = minutes % 60 == 0 ? GameText.Format("{0} 小时", minutes / 60) : GameText.Format("{0} 分钟", minutes);
                string blocker = !here ? "到场后可开始" : confirmed ? S.VenueAppointmentStartBlocker(booking)
                    : S.VenueServiceBlocker(definition.Id, 0, booking?.Id,
                        walkInCompanions: canInvite ? Array.Empty<string>() : null, checkPrice: !canInvite);
                string fare = booking?.HostPays == true ? GameText.Translate("邀请人请客")
                    : booking?.EntryPaid == true ? GameText.Translate("费用已支付")
                    : price.IsPositive ? (canInvite ? GameText.Format("{0}／人", price) : price.ToString()) : GameText.Translate("免费");
                bool needsPayment = booking == null || (price.IsPositive && !booking.EntryPaid);
                var row = Ui.Row(parent, 72, 10);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                AddVenueServiceIcon(row, definition, choice, 48);
                string effects = VenuePlayerEffects(definition.Service(choice), canInvite || booking?.Participants.Length > 0, compact: true);
                string ticket = football ? GameText.Translate("一对一足球")
                    : GameText.Format("抛竿 {0} 次", CityLifeCatalog.ManualPlayAttempts(minutes));
                var info = Ui.Label(row, $"<b>{ticket}</b>  "
                    + $"<size=15>{ActivityDescriptionText(GameText.Format(football ? "踢满计时 {0}" : "全部用完结算 {0}", duration))}"
                    + (effects.Length == 0 ? "" : "\n" + effects)
                    + (blocker == null ? "" : "\n" + ActivityDescriptionText(GameText.Translate(blocker))) + "</size>", 20);
                Ui.Size(info, 0, -1, 1);
                Ui.Size(Ui.Label(row, fare, 17, TextAnchor.MiddleRight, Ui.Accent), 112);
                string buttonText = football
                    ? GameText.Translate(booking == null ? "购票并开球" : needsPayment ? "付款并开球" : "开球")
                    : canInvite ? GameText.Translate("选择这档")
                    : GameText.Format(booking == null ? "购买并开始{0}" : needsPayment ? "付款并开始{0}" : "开始{0}", GameText.Translate(action));
                var button = Ui.Button(row, buttonText, () =>
                {
                    if (canInvite)
                    {
                        SelectVenueWalkIn(w, definition, 0, openPlay);
                        return;
                    }
                    bool started = confirmed ? S.StartVenueAppointment(booking.Id) : S.SelectVenueService(definition.Id, 0, booking?.Id);
                    if (started && S.RunningCityActivity?.VenueId == definition.VenueId) openPlay();
                    else w.Rebuild();
                }, 16, Ui.ButtonBg, blocker == null).Tip(GameText.Translate(blocker));
                Ui.Size(button, 156, 36).name = buttonPrefix + definition.Id;
            }
        }

        private void OpenSportVenue(Place place, string activityId)
        {
            if (S.CurrentPlace == place) S.PrepareVenueCompanions(place, activityId);
            OpenPracticeTicket(place, activityId);

        }

        private void BuildCityVenue(Window w, Place place, string activityId)
        {
            if (place.Id == "life_expo") { BuildExpoReception(w); return; }
            bool here = S.CurrentPlace == place;
            if (here && place.Kind == PlaceKind.Shop) ShowAvailableCash(w);
            bool park = place.Id == "life_hike" || place.Id == GameSession.CommunityParkId;
            bool amusement = place.Id is CityLifeCatalog.CommunityFerrisVenue or CityLifeCatalog.GardenAmusementVenue;
            var gardenParty = place.Id == CityLifeCatalog.GardenAmusementVenue ? S.GardenParty : Array.Empty<string>();
            var pending = S.PendingVenueActivity(place, activityId);
            var running = S.RunningCityActivity;
            w.LiveConversation = here;
            w.LiveKey = () => string.Join("|", S.PeopleInPlace(place.Id).Select(p => p.PersonId + ":" + p.Task))
                + "|" + S.NpcVenueStaffingBlocker(place)
                + "|" + S.OnsiteActivityAt(place, activityId)?.Id + "|" + S.OnsiteActivityAt(place)?.Id
                + "|" + S.Ledger.Balance.Cents + "|" + S.RunningCityActivity?.Id
                + "|" + S.PendingVenueActivity(place, activityId)?.Id + "|" + S.PendingVenueActivity(place, activityId)?.ServiceConfirmed + "|" + S.PendingVenueActivity(place, activityId)?.RendezvousReady
                + "|" + string.Join("|", S.CityActivities.Where(a => a.Active && a.VenueId == place.Id).SelectMany(a => a.Participants).Select(p => p.PersonId + ":" + p.Phase));
            w.LiveStamp = w.LiveKey();
            if (BuildOnsiteAppointment(w, place, activityId))
            {
                if (running?.VenueId != place.Id)
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("返回街上"), () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 18, Ui.ButtonDanger), -1, 42);
                return;
            }
            string heading = amusement ? "售票接待处" : place.Id == GameSession.CommunityParkId ? "湖边步道与码头" : park ? "公园步道" : S.IsOwnedVenue(place) ? "老板自用 · 免费，不计营业收入" : "现场消费";
            string hours = S.NpcVenueStaffingBlocker(place) == null ? CityPlaceHours(place) : GameText.Translate("暂停营业");
            Line(w.Content, string.Join(" · ", GameText.Translate(heading), GameText.Translate(S.City.StreetName(place.StreetId)), hours), 19, Ui.Accent);
            if (!here)
            {
                Para(w.Content, GameText.Translate(amusement ? "到售票处选项目，每个项目单独购票。"
                    : place.Id == GameSession.CommunityParkId ? "到场后可沿湖散步，也可在码头租船。"
                    : park ? "到公园后可以选择散步路线。" : "到场后可与店内人员交流，并选择菜单或服务。邀约请在和对方聊天时约定。"), 17, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, GameText.Format("前往{0}", LocalizedPlaceTitle(place.Id)),
                    () => { CloseAllWindows(); _ctrl.GoToPlace(place); }, 19, Ui.ButtonHot), -1, 44);
            }
            if(here && IsCarryStore(place))
                Ui.Size(Ui.Button(w.Content,GameText.Translate("购买带走的商品"),()=>{CloseStoreWindows();OpenPlaceWindow(place,BuildCarryStore,StoreWindowWidth,960,holds:true,leaveOnClose:false);},17),-1,40);
            if (place.Id == "life_expo") Para(w.Content, GameText.Dialogue(S.CityExpoCalendar), 17, Ui.Dim);
            if (pending?.ServiceConfirmed == true && running?.VenueId != place.Id && S.CityActivityService(pending) is CityActivityDefinition reserved)
            {
                BuildConfirmedVenueAppointment(w, pending, reserved, here);
                if (here) Ui.Size(Ui.Button(w.Content, GameText.Translate("返回街上"), () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 18, Ui.ButtonDanger), -1, 42);
                return;
            }
            if (running?.VenueId == place.Id)
            {
                var activeService = S.CityActivityService(running);
                Line(w.Content, GameText.Format("正在体验：{0}", GameText.Translate(GameSession.VenueServiceName(activeService,
                    Math.Max(0, running.ServiceChoice)))), 19, Ui.Good);
                BuildPartnerActivityChoices(w, running);
                if (place.Business == "venue_ktv")
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("打开包间 · 接唱或听歌"), OpenKaraokeRoom, 18, Ui.ButtonHot), -1, 42);
                string details = activeService?.EventOnly == true ? "查看活动详情" : S.ActivityPartnerId(running) == null ? "查看本次消费" : "查看约会详情";
                Ui.Size(Ui.Button(w.Content, GameText.Translate(details),
                    () => OpenCityActivityDetail(running.Id), 18), -1, 42);
                if (activeService?.EventOnly == true) return;
            }
            else if (pending != null)
            {
                if (pending.Participants.Length > 0)
                {
                    Line(w.Content, GameText.Translate("今天与你相约的人"), 19, Ui.Accent);
                    foreach (var person in pending.Participants)
                        Para(w.Content, GameText.Translate(S.CityPerson(person.PersonId)?.Name ?? "朋友") + " · " + CityParticipantText(person.Phase), 17);
                }
                bool walk = GameSession.IsParkWalk(S.CityActivityService(pending));
                string ready = walk ? "选择散步路线后开始。" : pending.Participants.Length == 0 ? "选好项目后开始本次消费。"
                    : pending.DefinitionId == "ktv" ? "选「一起合唱」，和搭档轮流接唱。"
                    : "同行者已到场，选好项目就能开始。";
                Para(w.Content, GameText.Translate(pending.Participants.Length > 0 && !pending.RendezvousReady
                    ? "请在约定时间前后1小时内到场集合。" : ready), 17, Ui.Good);
            }
            if (BuildVenueWalkIn(w, w.Content)) return;
            if (gardenParty.Length > 0)
                Line(w.Content, GameText.Format("本次同行 · {0}", string.Join(GameText.Translate("、"),
                    gardenParty.Select(id => GameText.Translate(S.CityPerson(id)?.Name ?? id)))), 17, Ui.Good);
            Line(w.Content, GameText.Translate(amusement ? "游玩项目" : park ? "散步路线与活动"
                : place.Business == "venue_restaurant" ? "菜单" : "服务价目表"), 20, Ui.Accent);
            var list = amusement ? w.Content : GoodsList(w.Content, 300);
            var bookedService = S.CityActivityService(pending);
            var services = bookedService != null && (bookedService.EventOnly || bookedService.Id is "dinner" or "hotpot") ? new[] { bookedService }
                : CityLifeCatalog.Activities.Where(def => !def.EventOnly && def.VenueId == place.Id
                    && place.Business is not ("venue_court" or "venue_golf"));
            foreach (var definition in services.Select(def => def.AtVenue(place.Id)))
            {
                for (int option = 0; option < definition.ServiceCount; option++)
                    BuildServiceRow(definition, option);
            }

            void BuildServiceRow(CityActivityDefinition def, int choice)
            {
                var service = def.Service(choice);
                var row = Ui.Row(list, amusement || service.Description == null ? 90 : 114, 10);
                AddVenueServiceIcon(row, def, choice);
                string introduction = GameText.Format(amusement ? "{0} 分钟 · 1–4 人" : "{0} 分钟", def.Minutes)
                    + (string.IsNullOrEmpty(service.Description) ? "" : "\n" + ActivityDescriptionText(GameText.Dialogue(service.Description)));
                bool together = pending != null && pending.Participants.Length > 0 && bookedService?.Id == def.Id;
                bool preferred = together && choice == 0;
                string effects = together ? "" : VenuePlayerEffects(service);
                string description = introduction + (effects.Length == 0 ? "" : "\n" + effects);
                Ui.Size(ProductText(row, "<b>" + GameText.Translate(GameSession.VenueServiceName(def, choice))
                    + "</b>\n<size=15>" + description + "</size>", 18), -1, -1, 1);
                bool walk = GameSession.IsParkWalk(def);
                var entryPrice = S.CityActivityEntryPrice(def, choice, pending);
                string priceText = walk ? GameText.Translate("免费")
                    : pending?.HostPays == true ? GameText.Dialogue("邀请人请客\n免费") : S.IsOwnedVenue(place) ? GameText.Dialogue("老板自用\n免费")
                    : def.FixedGroupPrice ? GameText.Format("整场 {0}\n你付 {1}", S.VenuePlayerPrice(def, choice), entryPrice)
                    : GameText.Format(pending?.PlayerTreat == true ? "{0}\n请客合计" : "{0}/人", entryPrice);
                Ui.Size(Ui.Label(row, priceText, 18, TextAnchor.MiddleLeft, Ui.Accent), 130);
                bool canInvite = here && pending == null && def.WalkInCapacity(choice) > 1;
                var onsite = pending == null && (canInvite || place.Business == "venue_restaurant") ? gardenParty : null;
                string why = here ? S.VenueServiceBlocker(def.Id, choice, pending?.Id,
                    walkInCompanions: onsite, checkPrice: !canInvite) : "到场后选择";
                var action = Ui.Rect(row, "ServiceAction"); Ui.VList(action, 4, 0); Ui.Size(action, 182);
                string actionText = amusement ? def.Choices[choice] : walk ? "选这条路线" : def.Id == GameSession.ParkRowingActivityId ? "租船上湖"
                    : place.Business == "venue_restaurant" ? "点这份餐" : "选择这项服务";
                if (together && def.Id == "ktv")
                    actionText = (choice == 0 ? "一起合唱" : choice == 1 ? "独唱练习" : "订包间") + " · " +
                        (entryPrice.IsPositive ? entryPrice.ToString() : "免费");
                else if (preferred && actionText == "选择这项服务") actionText = "一起开始";
                Ui.Size(Ui.Button(action, GameText.Translate(actionText), () =>
                {
                    if (def.Id == "garden_ringtoss")
                    {
                        OpenPracticeTicket(place, pending?.Id, ring: true);
                        return;
                    }
                    if (canInvite)
                    {
                        SelectVenueWalkIn(w, def, choice, OpenVenueActivity, lockedGuests: gardenParty.Length > 0 ? gardenParty : null);
                        return;
                    }
                    if (!S.SelectVenueService(def.Id, choice, pending?.Id, walkInCompanions: onsite)) { w.Rebuild(); return; }
                    OpenVenueActivity();
                }, 17, preferred && why == null ? Ui.ButtonHot : Ui.ButtonBg, why == null), -1, 42);
                if (why != null) Para(action, GameText.Dialogue(why), 13, Ui.Dim);

                void OpenVenueActivity()
                {
                    CloseAllWindows();
                    if (S.ParkRowingActive) OpenParkRowing();
                    else if (place.Business == "venue_ktv") OpenKaraokeRoom();
                    else if (amusement) TryOpenAmusementRide(S.RunningCityActivity);
                    else TryOpenVenueActivityCg(S.RunningCityActivity);
                }
            }
            if (here && place.Id == "life_expo" && S.CityExpoOpen(true))
                Ui.Size(Ui.Button(w.Content, GameText.Translate("原创模型现货展位"), OpenCityModelExpo, 18), -1, 42);
            if (here) Ui.Size(Ui.Button(w.Content, GameText.Translate("返回街上"), () =>
            {
                if (S.RunningCityActivity?.VenueId == place.Id)
                {
                    OpenCityActivityDetail(S.RunningCityActivity.Id);
                    return;
                }
                w.Close(); _ctrl.LeaveCurrentPlace();
            }, 18, Ui.ButtonDanger), -1, 42);
        }
        private void BuildConfirmedVenueAppointment(Window w, CityActivity booking, CityActivityDefinition definition, bool here,
            Transform parent = null)
        {
            var card = BrandCard(parent ?? w.Content, null);
            var heading = Ui.Row(card, 39, 8);
            AddVenueServiceIcon(heading, definition, booking.ServiceChoice, 38);
            Ui.Size(Ui.Label(heading, GameText.Translate(definition.Name), 20, color: Ui.Accent), 0, 39, 1);
            Line(card, GameText.Format("{0} · {1} 分钟", CityTime(booking.ScheduledStart), booking.Duration), 16, Ui.Dim);
            BuildVenueEffectPreview(card, definition.Service(booking.ServiceChoice), booking.Participants.Length > 0);
            foreach (var person in booking.Participants)
                Line(card, GameText.Translate(S.CityPerson(person.PersonId)?.Name ?? "同行者") + " · " + CityParticipantText(person.Phase), 17);
            var price = S.CityActivityEntryPrice(definition, booking.ServiceChoice, booking);
            string payment = price.IsPositive && !booking.HostPays && !booking.EntryPaid ? GameText.Format("开始时支付 {0}", price)
                : GameText.Translate(booking.HostPays ? "邀请人请客 · 免费" : booking.EntryPaid ? "费用已支付" : "免费参加");
            Line(card, payment, 18, Ui.Accent);
            if (!here) return;

            string why = S.VenueAppointmentStartBlocker(booking);
            if (why != null) Ui.Notice(card, GameText.Dialogue(why));
            string start = price.IsPositive && !booking.EntryPaid ? GameText.Format("支付 {0} 并开始", price)
                : GameText.Translate(booking.HostPays || !booking.EntryPaid ? "开始活动 · 免费" : "开始活动");
            Ui.Size(Ui.Button(card, start, () =>
            {
                if (!S.StartVenueAppointment(booking.Id)) { w.Rebuild(); return; }
                if (GameSession.IsOutdoorMarketVisit(booking)) { OpenOutdoorMarketVisit(booking); return; }
                CloseAllWindows();
                if (GameSession.IsKaraokeActivity(booking)) OpenKaraokeRoom();
                else if (GameSession.IsManualPlayActivity(booking)) OpenCityActivityDetail(booking.Id);
                else S.Time.SetPaused(false);
            }, 20, Ui.ButtonHot, why == null), -1, 48).name = "StartVenueAppointment";
        }

        private bool BuildOnsiteAppointment(Window w, Place place, string activityId = null)
        {
            var activity = S.OnsiteActivityAt(place, activityId);
            if (activity == null) return false;
            var definition = S.CityActivityService(activity);
            var card = BrandCard(w.Content, null);
            var heading = Ui.Row(card, 39, 8);
            AddVenueServiceIcon(heading, definition, activity.ServiceConfirmed ? activity.ServiceChoice : null, 38);
            Ui.Size(Ui.Label(heading, GameText.Translate(definition.Name), 20, color: Ui.Accent), 0, 39, 1);
            int onsite = GameSession.OnsiteNumber(activity.DefinitionId);
            bool tasting = onsite == 53;
            bool drinkTasting = GameSession.IsDrinkTasting(activity);
            foreach (var person in activity.Participants)
            {
                string name = GameText.Translate(S.CityPerson(person.PersonId)?.Name ?? "同行者");
                if (onsite == 56) PersonSummary(card, person.PersonId, name, CityParticipantText(person.Phase), 52);
                else Line(card, name + " · " + CityParticipantText(person.Phase), 17);
            }
            if (activity.State == CityActivityPhase.Running)
            {
                Ui.Size(Ui.Button(card, GameText.Translate(drinkTasting ? "继续品尝" : tasting ? "继续试饮" : "继续现场活动"),
                    OpenOnsitePlay, 20, Ui.ButtonHot), -1, 48);
                Ui.Size(Ui.Button(card, GameText.Translate("查看活动详情"), () => OpenCityActivityDetail(activity.Id), 17), -1, 40);
                return true;
            }

            BuildVenueEffectPreview(card, definition.Service(activity.ServiceChoice), activity.Participants.Length > 0);
            if (onsite == 56)
            {
                Line(card, GameText.Format("{0} · 五回合", CityTime(activity.ScheduledStart)), 17, Ui.Dim);
                if (!S.OnsiteCompanionsPresent(activity))
                {
                    Ui.Notice(card, GameText.Translate("等张绍文到场后再开始。"));
                    Ui.Size(Ui.Button(card, GameText.Translate("回到球场等候"), w.Close, 18), -1, 42);
                    return true;
                }

                Para(card, GameText.Translate("张绍文：咱们打五个回合。场地费是各付各的，还是你请？"), 17);
                var payment = Ui.Row(card, 48, 8);
                void Payment(string label, bool treat)
                {
                    var cost = S.CityActivityEntryPrice(definition, 0, activity, treat);
                    string blocker = S.OnsiteStartBlocker(activity, treat);
                    var button = Ui.Size(Ui.Button(payment, GameText.Format("{0} · {1}", GameText.Translate(label), cost), () =>
                    {
                        if (S.StartOnsiteActivity(activity.Id, treat)) OpenOnsitePlay();
                        else w.Rebuild();
                    }, 18, Ui.ButtonBg, blocker == null), -1, 48, 1);
                    if (blocker != null) button.Tip(GameText.Dialogue(blocker));
                }
                Payment("各付各的", false);
                Payment("这场我请", true);
                string whyNot = S.OnsiteStartBlocker(activity, false);
                if (whyNot != null) Ui.Notice(card, GameText.Dialogue(whyNot));
                Ui.Size(Ui.Button(card, GameText.Translate("改天再约"), () =>
                {
                    S.CancelCityActivity(activity.Id, early: true);
                    w.Rebuild();
                }, 16, Ui.ButtonSecondary), -1, 36);
                return true;
            }

            var cost = S.CityActivityEntryPrice(definition, 0, activity);
            string fee = cost.IsPositive && !activity.HostPays ? GameText.Format("应付 {0}", cost)
                : GameText.Translate(activity.HostPays ? "邀请人请客 · 免费" : "免费");
            Line(card, GameText.Format("{0} · {1} 分钟 · {2}", CityTime(activity.ScheduledStart), activity.Duration, fee), 17, Ui.Dim);
            if (tasting) Para(card, GameText.Translate("去吧台选一杯新饮品，等曾玉调好后亲自试饮。"), 17, Ui.Dim);
            if (drinkTasting) Para(card, GameText.Translate("按喜欢的顺序品尝三杯，完成后统一结算时间。"), 17, Ui.Dim);
            string why = S.OnsiteStartBlocker(activity);
            if (why != null) Ui.Notice(card, GameText.Dialogue(why));
            string start = drinkTasting ? "开始品尝" : tasting ? "开始试饮"
                : GameSession.IsOnsiteBasketball(activity) ? "开始打球" : "开始现场活动";
            Ui.Size(Ui.Button(card, GameText.Translate(start), () =>
            {
                if (S.StartOnsiteActivity(activity.Id)) OpenOnsitePlay();
                else w.Rebuild();
            }, 20, Ui.ButtonHot, why == null), -1, 48);
            return true;
        }
    }
}
