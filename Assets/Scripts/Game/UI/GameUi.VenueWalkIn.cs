using PCShopSell.Game.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class VenueWalkInOrder
        {
            public Window Window;
            public CityActivityDefinition Definition;
            public int Choice;
            public bool Honey, PlayerTreat;
            public bool LockedGuests;
            public Action OnStarted;
            public readonly List<string> Guests = new List<string>();
        }

        private VenueWalkInOrder _venueWalkInOrder;
        private Window _venueActivityCgWindow;
        private Window _cityVenueMenu;
        private Place _cityVenueMenuPlace;
        private string _deferredActivitySettlementId;

        private static bool HasVenueActivityCg(CityActivity activity) => GameSession.IsRestaurantMeal(activity)
            || GameSession.IsParkWalkActivity(activity);

        private bool TryOpenVenueActivityCg(CityActivity activity)
        {
            if (!HasVenueActivityCg(activity)) return false;
            bool dining = GameSession.IsRestaurantMeal(activity);
            var session = S;
            var place = session.CurrentPlace;
            var definition = session.CityActivityService(activity);
            if (_venueActivityCgWindow is { Closed: false } || place?.Id != activity.VenueId
                || definition == null || !session.CanFinishManualCityActivity(activity.Id)) return true;

            string serviceName = GameSession.VenueServiceName(definition, Math.Max(0, activity.ServiceChoice));
            bool withCompanions = activity.Participants.Length > 0;
            var topics = ActivityTopicIndices(activity, definition);
            bool hasConversation = topics.Length > 0;
            string[] companionNames = activity.Participants.Select(p => session.CityPerson(p.PersonId)?.Name ?? "同行者").ToArray();
            bool HasUnusedTopic() => topics.Any(topic => !activity.Choices.Contains(topic.ToString()));
            bool choosingTopic = HasUnusedTopic();
            string startText = dining ? "上菜中…" : "走上步道…";
            bool returningDate = dining && session.IsLinDinnerDate(activity)
                && session.LinDinnerDateMemoryDish(GameSession.LinDinnerDatePerson).HasValue;
            string activityText = returningDate ? "林远航：慢慢吃，等会儿一起走回去。"
                : dining ? (companionNames.Length == 1 ? $"和{companionNames[0]}一起用餐…" : withCompanions ? "和大家一起用餐…" : "用餐中…")
                : (withCompanions ? $"和{string.Join("、", companionNames)}沿步道散步…" : "沿步道散步…");
            float playback = 0f;
            bool dateSceneOffered = false;
            float duration = hasConversation ? 7f : 4.5f;
            float conversationStop = dining ? 1.4f : duration * .5f;
            _cityActivityHud?.gameObject.SetActive(false);
            _venueActivityCgWindow = OpenWindow(serviceName, 0, 0, w =>
            {
                var header = Ui.Panel(w.Content, "ActivityCgHeader", Ui.Chrome).rectTransform.Anchor(0, .92f, 1, 1);
                Ui.Label(header, place.Name, 20).rectTransform.Anchor(.03f, 0, .27f, 1);
                Ui.Label(header, serviceName, 28, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Anchor(.27f, 0, .73f, 1);
                Ui.Label(header, $"{(dining ? "用餐" : "散步")} · {activity.Duration} 分钟", 18, TextAnchor.MiddleRight)
                    .rectTransform.Anchor(.73f, 0, .97f, 1);

                var scene = Ui.Rect(w.Content, dining ? "RestaurantMealCg" : "ParkWalkCg").Anchor(.035f, .12f, .965f, .90f);
                RectTransform trail = null;
                Action<float> animateScene = dining ? BuildRestaurantMealCg(scene, activity.Participants.Select(p => p.PersonId).ToArray(),
                        RestaurantDishArt(definition, activity.ServiceChoice))
                    : BuildParkWalkCg(scene, activity, duration, session.CityIsRaining, session.Clock.Now.Hour is >= 18 or < 6, out trail);

                var footer = Ui.Panel(w.Content, "ActivityCgFooter", Ui.Chrome).rectTransform.Anchor(.035f, .026f, .965f, .105f);
                var status = Ui.Label(footer, startText, 19);
                status.rectTransform.Anchor(.026f, .54f, hasConversation ? .44f : .974f, .95f);
                var progress = ActivityProgress.Create(footer, dining ? ActivityProgressKind.Meal : ActivityProgressKind.Walk, dark: true);
                progress.rectTransform.Anchor(.026f, 0, .026f, 0, 0, 12, -ActivityProgress.Width, -12 - ActivityProgress.Height);
                progress.SetProgress(playback / duration);
                RectTransform actions = null;
                RectTransform stops = null;
                if (hasConversation)
                {
                    actions = Ui.Row(footer, -1, 8).Anchor(dining ? .44f : .77f, .15f, .98f, .85f);
                    actions.name = "ActivityCgConversation";
                    if (!dining)
                    {
                        stops = Ui.Rect(trail, "WalkStops").Fill();
                        status.rectTransform.anchorMax = new Vector2(.75f, .95f);
                    }
                    foreach (int choice in topics)
                    {
                        bool used = activity.Choices.Contains(choice.ToString());
                        bool bench = definition.Choices[choice] == "分享经历";
                        string caption = OutingStoryLabel(session, activity, definition, choice)
                        ?? (dining ? definition.Choices[choice] : bench ? "坐下听故事" : "去湖边聊聊");
                        Button button = null;
                        button = Ui.Button(stops ?? actions, caption, () =>
                        {
                            if (!choosingTopic || !SelectCityActivityOption(activity, definition, choice,
                                dining ? "回到餐桌" : "回到步道")) return;
                            button.interactable = false;
                            if (!dining) button.gameObject.SetActive(false);
                            choosingTopic = HasUnusedTopic();
                        }, dining ? 17 : 19, dining ? Ui.SelectedButton(used) : LaneGreen, !used);
                        if (dining) Ui.Size(button, 0, -1, 1);
                        else
                        {
                            PlaceWalkStop(button, bench);
                            button.gameObject.SetActive(!used);
                        }
                    }
                    Ui.Size(Ui.Button(actions, dining ? "继续吃饭" : "继续散步", () => choosingTopic = false, 17, Ui.ButtonHot), 0, -1, 1);
                }

                Action drawFrame = () =>
                {
                    if (actions != null) actions.gameObject.SetActive(choosingTopic && (!dining || playback >= .7f));
                    if (stops != null) stops.gameObject.SetActive(actions.gameObject.activeSelf);
                    animateScene(playback);
                    progress.SetProgress(playback / duration);
                    status.text = playback < .7f ? startText : !dining && choosingTopic && playback >= conversationStop
                        ? $"和{string.Join("、", companionNames)}在湖边歇一会儿…" : activityText;
                };
                drawFrame();

                w.RefreshContent = () =>
                {
                    if (S != session || session.RunningCityActivity?.Id != activity.Id || session.CurrentPlace != place)
                    {
                        w.Close();
                        return;
                    }
                    if (_windows.LastOrDefault() != w || !Application.isFocused) return;
                    playback += Mathf.Min(Time.unscaledDeltaTime, .1f);
                    if (choosingTopic) playback = Mathf.Min(playback, conversationStop);
                    drawFrame();
                    if (playback < duration) return;

                    if (!dateSceneOffered && dining && session.IsLinDinnerDate(activity)
                        && !session.LinDinnerDateMemoryDish(GameSession.LinDinnerDatePerson).HasValue)
                    {
                        dateSceneOffered = true;
                        OpenLinDinnerDate(activity.ServiceChoice, activity);
                        return;
                    }

                    if (!dateSceneOffered && !session.IsLinDinnerDate(activity))
                    {
                        dateSceneOffered = true;
                        string detail = dining ? RestaurantDishArt(definition, activity.ServiceChoice)
                            : activity.VenueId + "/" + (session.CityIsRaining ? "rain" : "dry") + "/" + (session.Clock.Now.Hour is >= 18 or < 6 ? "night" : "day");
                        if (TryActivityDate(activity, dining ? DateScene.Dinner : DateScene.Walk, detail)) return;
                    }
                    CompleteVenueActivityCg(w, activity);
                };
            }, closable: false, scrollContent: false, showTitleBar: false, fullScreen: true);
            return true;
        }

        private void CompleteVenueActivityCg(Window window, CityActivity activity)
        {
            FinishVenueActivity(window, activity, () => S.FinishManualCityActivity(activity.Id));
        }

        private void FinishVenueActivity(Window window, CityActivity activity, Func<bool> finish)
        {
            var session = S;
            if (!FinishActivityBeforeShowingSettlement(activity.Id, finish)) return;
            window.Close();
            if (S == session && !session.IsGameOver) PresentVenueActivitySettlement(activity.Id);
        }

        private bool FinishActivityBeforeShowingSettlement(string activityId, Func<bool> finish)
        {
            string previous = _deferredActivitySettlementId;
            _deferredActivitySettlementId = activityId;
            try { return finish(); }
            finally { _deferredActivitySettlementId = previous; }
        }

        internal void PresentVenueActivitySettlement(string activityId)
        {
            if (activityId == _deferredActivitySettlementId) return;
            var activity = S.CityActivities.FirstOrDefault(a => a.Id == activityId);
            if (string.IsNullOrEmpty(activity?.SettlementSummary)) return;
            if (_ctrl.Placing)
            {
                _placementAnnouncements.Enqueue(() => PresentVenueActivitySettlement(activityId));
                return;
            }
            CloseActivityVenueMenu(activity);
            OpenCityActivitySettlement(activityId);
        }

        private void CloseActivityVenueMenu(CityActivity activity)
        {
            if (_cityVenueMenu is not { Closed: false } menu || _cityVenueMenuPlace?.Id != activity.VenueId) return;
            _cityVenueMenu = null;
            _cityVenueMenuPlace = null;
            menu.Close();
        }

        private static string RestaurantDishArt(CityActivityDefinition definition, int choice)
        {
            if (definition.Id == "hotpot") return "prop_hotpot";
            if (definition.Id == "snack") return choice == 0 ? "prop_noodles" : "prop_tastingtofu";
            if (definition.Id is "dinner" or "dinner_tier2" or "dinner_tier3" or "dinner_tier4")
                return DinnerDishArt(choice);
            return "prop_stew";
        }

        private static string DinnerDishArt(int choice) => choice == 0 ? "prop_meal" : "prop_stew";

        private static RectTransform BuildActivityCgFrame(Transform parent, string name, Texture2D background)
        {
            var scene = Ui.Rect(parent, name).Fill();
            var fit = scene.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = background != null ? (float)background.width / background.height : 16f / 9;
            scene.gameObject.AddComponent<RectMask2D>();
            return scene;
        }

        private Action<float> BuildRestaurantMealCg(Transform parent, string[] guests, string dishArt, bool dateScene = false, bool sharedDish = false)
        {
            string guest = guests.Length == 1 ? guests[0] : null;
            var paintedGuest = DiningSceneFor(guest);
            var seated = paintedGuest == null ? SeatedGuestArt(guest) : null;
            bool tableView = paintedGuest == null && seated == null;
            var background = paintedGuest ?? Resources.Load<Texture2D>(tableView ? "EventCg/friend_meal_table" : "EventCg/friend_meal");
            var scene = BuildActivityCgFrame(parent, "DiningTable", background);
            if (background != null) EventCgImage(scene, "RestaurantInterior", background, true);

            RectTransform companionSeat = null;
            if (seated != null)
            {
                var bench = Ui.Rect(scene, "BehindTable").Anchor(.35f, .284f, .761f, .96f);
                bench.gameObject.AddComponent<RectMask2D>();
                companionSeat = Ui.Rect(bench, "DiningCompanion").Anchor(0f, -.15f, 1f, 1f);
                EventCgImage(companionSeat, guest, seated).rectTransform.pivot = new Vector2(.5f, 0f);
            }
            if (tableView)
            {
                // 只有通讯录头像时改用桌面特写，不把裁过肩膀的立绘放进座位。
                for (int i = 0; i < guests.Length; i++)
                    DiningGuestPortrait(scene, guests[i], i, guests.Length);
            }

            var tabletop = Ui.Rect(scene, "MealDishes").Fill();
            var dishes = tabletop.gameObject.AddComponent<CanvasGroup>();
            dishes.alpha = 0;
            dishes.blocksRaycasts = false;
            if (dateScene)
            {
                dishes.alpha = 1;
                Dish(dishArt, .17f, .03f, .45f, .25f);
                Dish("prop_tastingtofu", .77f, .074f, .93f, .22f);
                var bowl = Dish("prop_tastingrice", .60f, .14f, .76f, .28f);
                return BuildLinDinnerShots(scene, bowl);
            }
            RectTransform mainDish;
            if (tableView)
            {
                if (guests.Length > 0 || dishArt == "prop_hotpot")
                {
                    Dish("prop_tastingrice", .135f, .12f, .34f, .437f);
                    Dish("prop_tastingtofu", .64f, .087f, .843f, .365f);
                }
                mainDish = Dish(dishArt, .305f, .255f, .677f, .716f);
            }
            else if (paintedGuest != null)
            {
                // 让开茶杯、衣袖和筷筒。
                Dish("prop_tastingrice", .206f, .055f, .359f, .238f);
                Dish("prop_tastingtofu", .592f, .031f, .782f, .194f);
                mainDish = Dish(dishArt, .323f, .012f, .612f, .223f);
            }
            else
            {
                // 靠窗的一侧留给餐具，避开右边的菜单和茶碗。
                Dish("prop_tastingrice", .18f, .126f, .284f, .264f);
                Dish("prop_tastingtofu", .455f, .131f, .552f, .264f);
                mainDish = Dish(dishArt, .28f, .11f, .449f, .295f);
            }
            if (sharedDish)
            {
                dishes.alpha = 1;
                return t =>
                {
                    float reach = DateEase(t, 1.0f, 3.1f);
                    float lean = DateEase(t, .6f, 1.7f) * (1 - DateEase(t, 2.5f, 4f));
                    if (mainDish != null)
                    {
                        if (tableView) mainDish.Anchor(.392f - .09f * reach, .33f - .10f * reach, .725f - .06f * reach, .74f - .06f * reach);
                        else if (seated != null) mainDish.Anchor(.313f - .038f * reach, .16f - .05f * reach, .463f - .016f * reach, .316f - .022f * reach);
                        mainDish.localEulerAngles = Vector3.forward * Mathf.Lerp(9, -4, reach);
                    }
                    if (companionSeat != null) companionSeat.localEulerAngles = Vector3.forward * (3 * lean);
                    tabletop.localScale = Vector3.one * (1 + .026f * DateEase(t, 2.3f, 5.5f));
                };
            }
            return elapsed =>
            {
                float served = Mathf.SmoothStep(0, 1, elapsed / .7f);
                dishes.alpha = served;
                tabletop.anchoredPosition = new Vector2(0, 18f * (1 - served));
            };

            RectTransform Dish(string resource, float left, float bottom, float right, float top)
            {
                var texture = Resources.Load<Texture2D>("EventCg/" + resource);
                if (texture == null) return null;
                var holder = Ui.Rect(tabletop, resource).Anchor(left, bottom, right, top);
                DrawTableDish(holder, texture, "Dish");
                return holder;
            }
        }

        private static Action<float> BuildLinDinnerShots(RectTransform scene, RectTransform bowl)
        {
            var phoneArt = Resources.Load<Texture2D>("EventCg/prop_messagephone");
            RawImage phone = phoneArt == null ? null : EventCgImage(
                Ui.Rect(scene, "DinnerPhone").Anchor(.78f, .20f, .85f, .39f), "Phone", phoneArt);
            var closeUpArt = Resources.Load<Texture2D>("EventCg/Relationships/lin");
            RawImage closeUp = closeUpArt == null ? null : EventCgImage(scene, "SecondBowlCloseUp", closeUpArt, true);
            return elapsed =>
            {
                if (phone != null)
                {
                    float down = Ease(.30f, 1.4f);
                    var holder = (RectTransform)phone.transform.parent;
                    holder.Anchor(.78f + .02f * down, .20f - .10f * down, .85f + .02f * down, .39f - .10f * down);
                    phone.rectTransform.localEulerAngles = new Vector3(0, 0, -13f - 53f * down);
                    phone.rectTransform.localScale = new Vector3(1, Mathf.Max(.08f, Mathf.Abs(Mathf.Cos(Mathf.PI * down))) * (1f - .45f * down), 1);
                    phone.color = down < .5f ? Color.white : new Color(.20f, .18f, .16f);
                }
                if (bowl != null)
                {
                    float push = Ease(1.65f, 3.25f);
                    bowl.Anchor(.60f - .14f * push, .14f - .10f * push, .76f - .10f * push, .28f - .04f * push);
                }
                if (closeUp != null)
                {
                    closeUp.color = new Color(1, 1, 1, Ease(3.0f, 3.55f));
                    closeUp.rectTransform.localScale = Vector3.one * (1f + .045f * Ease(3.3f, 6f));
                }

                float Ease(float start, float end) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, elapsed));
            };
        }

        private static void PlaceWalkStop(Button button, bool bench)
        {
            button.name = bench ? "BenchStory" : "LakesideTalk";
            float x = bench ? .225f : .765f;
            float y = bench ? .57f : .665f;
            var label = button.GetComponentInChildren<Text>();
            label.fontStyle = FontStyle.Bold;
            ((RectTransform)button.transform).Anchor(x, y, x, y, -80, 0, -80, -46);
            var stem = Ui.Panel(button.transform, "Pointer", LanePaper);
            stem.raycastTarget = false;
            stem.rectTransform.Anchor(.5f, 0, .5f, 0, -1, -24, -1, 0);
            var point = Ui.Panel(button.transform, "Spot", LaneGold);
            point.raycastTarget = false;
            point.rectTransform.Anchor(.5f, 0, .5f, 0, -5, -30, -5, 20);
            point.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            UiFx.Loop(point, t => point.rectTransform.localScale = Vector3.one * (1 + .18f * Mathf.Sin(3 * t)));
        }

        private static Action<float> BuildParkWalkCg(Transform parent, CityActivity activity, float duration, bool raining, bool evening,
            out RectTransform trail)
        {
            var backdrop = Resources.Load<Texture2D>("EventCg/event_park_trail");
            var scene = BuildActivityCgFrame(parent, "ParkTrail", backdrop);
            var scenery = Ui.Rect(scene, "Scenery").Anchor(-.045f, -.045f, 1.045f, 1.045f);
            trail = scenery;
            var light = evening ? new Color(.68f, .72f, .82f) : raining ? new Color(.79f, .85f, .91f) : Color.white;
            if (backdrop != null) EventCgImage(scenery, "Trail", backdrop, true).color = light;
            if (backdrop != null && !raining)
            {
                // Small reflections stay on the water even while the camera pauses for a choice.
                for (int i = 0; i < 15; i++)
                {
                    float phase = i * 2.4f, x = .67f + .29f * (i * 7 % 15) / 15, y = .614f - .054f * (i * 5 % 13) / 13;
                    var glint = Ui.Panel(scenery, "SunOnWater", Color.clear);
                    glint.raycastTarget = false;
                    glint.rectTransform.Anchor(x, y, x, y, -9, -1, -9, -1);
                    UiFx.Loop(glint, t =>
                    {
                        float peak = Mathf.Max(0, Mathf.Sin(phase + t * 2.1f));
                        glint.color = new Color(1, .96f, .77f, peak * peak * (evening ? .35f : .65f));
                        glint.rectTransform.localScale = new Vector3(.4f + peak, 1, 1);
                    });
                }
            }

            float direction = activity.ServiceChoice == 1 ? -1 : 1;
            return elapsed =>
            {
                float pan = Mathf.SmoothStep(-.025f, .025f, elapsed / duration) * direction;
                scenery.anchoredPosition = Vector2.right * (scene.rect.width * pan);
            };
        }

        private void SelectVenueWalkIn(Window w, CityActivityDefinition definition, int choice, Action onStarted, bool honey = false,
            IReadOnlyList<string> lockedGuests = null)
        {
            var order = new VenueWalkInOrder
            {
                Window = w, Definition = definition, Choice = choice, Honey = honey, OnStarted = onStarted, LockedGuests = lockedGuests != null
            };
            if (lockedGuests != null) order.Guests.AddRange(lockedGuests);
            _venueWalkInOrder = order;
            w.OnClosed += () => { if (_venueWalkInOrder == order) _venueWalkInOrder = null; };
            w.RequestRebuild();
        }

        private bool ShowVenueOrderRosterPerson(Window w, CityPersonState person)
        {
            var order = _venueWalkInOrder;
            return order?.Window != w || person.Task == CityPersonTask.Working || CanJoinVenueOrder(order, person.PersonId);
        }

        private bool CanJoinVenueOrder(VenueWalkInOrder order, string personId) =>
            (!order.LockedGuests || order.Guests.Contains(personId)) && S.WalkInVenueCompanionBlocker(personId, order.Definition) == null;

        private bool BuildVenueWalkIn(Window w, Transform parent)
        {
            var order = _venueWalkInOrder;
            if (order?.Window != w) return false;

            var def = order.Definition;
            bool bar = S.CurrentPlace?.Business == "venue_bar";
            int limit = def.WalkInCapacity(order.Choice);
            int count = order.Guests.Count + 1;
            var unitPrice = S.VenuePlayerPrice(def, order.Choice);
            if (bar) Line(parent, "和谁一起喝", 19, Ui.Accent);
            var title = Ui.Row(parent, 38, 8);
            AddVenueServiceIcon(title, def, order.Choice, 38);
            Ui.Size(Ui.Label(title, GameSession.VenueServiceName(def, order.Choice), 23, color: Ui.Accent), 0, 38, 1);
            Ui.Size(Ui.Label(title, $"{count} / {limit} 人（含你）", 17, TextAnchor.MiddleRight, Ui.Accent), 134, 38);

            string priceUnit = def.Id == GameSession.ParkRowingActivityId ? "／条船" : def.FixedGroupPrice ? "／整场" : "／人";
            Line(parent, $"{def.Minutes} 分钟 · " + (unitPrice.IsPositive ? unitPrice + priceUnit : "免费"), 16, Ui.Dim);
            var people = order.LockedGuests ? order.Guests.ToArray() : S.PeopleInPlace(def.VenueId)
                .Where(p => CanJoinVenueOrder(order, p.PersonId))
                .Select(p => p.PersonId).Concat(order.Guests).Distinct().ToArray();
            if (people.Length == 0)
                Para(parent, "现在没有可以一起参加的人。", 16, Ui.Dim);
            else
            {
                const int columns = 2;
                var list = people.Length > columns * 4 && parent.GetComponentInParent<ScrollRect>() == null
                    ? Ui.Scroll(parent, 219) : parent;
                for (int i = 0; i < people.Length; i += columns)
                {
                    var row = Ui.Row(list, 52, 8);
                    foreach (string id in people.Skip(i).Take(columns))
                    {
                        bool selected = order.Guests.Contains(id);
                        string unavailable = S.WalkInVenueCompanionBlocker(id, def);
                        var cell = Ui.Size(Ui.Rect(row, "VenueGuest_" + id), 0, 52, 1);
                        Ui.VList(cell, 0, 0);
                        var guest = PersonSummary(cell, id, S.CityPerson(id)?.Name ?? id,
                            unavailable ?? (selected ? "已选为同行" : "在场"), 52);
                        bool full = count >= limit;
                        Ui.Size(Ui.Button(guest, order.LockedGuests ? "本次同行" : selected ? "✓ 已选" : full ? "已满" : "选为同行", () =>
                        {
                            if (!order.Guests.Remove(id) && order.Guests.Count + 1 < limit)
                                order.Guests.Add(id);
                            w.RequestRebuild();
                        }, 15, Ui.SelectedButton(selected), !order.LockedGuests && (selected || !full && unavailable == null)), 86, 36);
                    }
                    if (columns == 2 && i + 1 == people.Length)
                        Ui.Size(Ui.Rect(row, "EmptyColumn"), 0, 52, 1);
                }
            }

            var total = S.VenueServiceTotal(def, order.Choice, count);
            var due = S.VenueServicePayment(def, order.Choice, count, order.PlayerTreat);
            if (total.IsPositive)
            {
                var payment = Ui.Row(parent, 38, 6);
                if (count > 1)
                {
                    Ui.Size(Ui.Button(payment, "AA", () => { order.PlayerTreat = false; w.RequestRebuild(); },
                        16, Ui.SelectedButton(!order.PlayerTreat)), 82, 36);
                    Ui.Size(Ui.Button(payment, "我请客", () => { order.PlayerTreat = true; w.RequestRebuild(); },
                        16, Ui.SelectedButton(order.PlayerTreat)), 100, 36);
                }
                Ui.Size(Ui.Label(payment, $"合计 {total}　实付 {due}", 18, TextAnchor.MiddleRight, Ui.Accent), 0, 38, 1);
            }

            string reason = S.VenueServiceBlocker(def.Id, order.Choice, walkInCompanions: order.Guests, playerTreat: order.PlayerTreat);
            if (reason != null) Para(parent, reason, 15, Ui.Warn);
            var actions = Ui.Row(parent, 44, 8);
            Ui.Size(Ui.Button(actions, GameText.Translate("返回"), () => { _venueWalkInOrder = null; w.RequestRebuild(); }, 17, Ui.ButtonSecondary), 100, 42);
            string start = bar ? (count == 1 ? "自己喝" : "一起喝") : count == 1 ? "自己开始" : "一起开始";
            Ui.Size(Ui.Button(actions, start, () =>
            {
                if (_venueWalkInOrder != order) return;
                if (!S.SelectVenueService(def.Id, order.Choice, barHoneyAdded: order.Honey,
                    walkInCompanions: order.Guests, playerTreat: order.PlayerTreat))
                {
                    w.RequestRebuild();
                    return;
                }
                _venueWalkInOrder = null;
                order.OnStarted();
            }, 18, Ui.ButtonHot, reason == null), 0, 42, 1).name = "VenueWalkInStart";
            return true;
        }
    }
}
