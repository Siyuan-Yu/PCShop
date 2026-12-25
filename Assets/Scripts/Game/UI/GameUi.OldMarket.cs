using System.Linq;
using UnityEngine;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _oldMarketWindow;

        private void OpenOldMarket(Place place, string activityId, bool showReception = false)
        {
            if (S.CurrentPlace == place)
            {
                S.PrepareVenueCompanions(place, activityId);
                var booking = S.PendingVenueActivity(place, activityId);
                if (GameSession.IsOldMarketVisit(booking))
                {
                    if (booking.ServiceConfirmed)
                    {
                        if (S.VenueAppointmentStartBlocker(booking) == null) S.StartVenueAppointment(booking.Id);
                    }
                    else if (booking.RendezvousReady && S.VenueServiceBlocker(booking.DefinitionId, 0, booking.Id) == null)
                        S.SelectVenueService(booking.DefinitionId, 0, booking.Id);
                    booking = S.PendingVenueActivity(place, activityId);
                }
                if (!showReception && !GameSession.IsOldMarketVisit(booking)
                    && (S.PendingMarketFind != null || S.MarketHuntRemaining > 0 && booking == null))
                {
                    if (_oldMarketWindow != null && !_oldMarketWindow.Closed) _oldMarketWindow.Close();
                    OpenMarketHunt();
                    return;
                }
            }

            bool showPrices = false;
            int tier = S.MarketHuntTier;
            int attempts = OldMarketHuntCatalog.PassSizes[0];
            var sponsor = new VenueSponsorView();
            var bench = new WalkPlayGraphic.BenchState();
            var running = S.RunningCityActivity;
            bool atBench = S.CurrentPlace == place && GameSession.IsOldMarketVisit(running) &&
                (S.StallItem(running).Play != GameSession.ParkPlay.None || S.RepairPartner(running) != null ||
                 S.MarketStoryCompanion(running) != null);
            void Build(Window w)
            {
                BuildVenueSponsorHeader(w, place, sponsor);
                if (S.CurrentPlace == place) ShowAvailableCash(w);
                if (!BuildVenueSponsorPage(w, place, sponsor, w.Content))
                    BuildOldMarket(w, place, activityId, tier, attempts,
                        index => { tier = index; w.Rebuild(); }, count => { attempts = count; w.Rebuild(); },
                        showPrices, TogglePrices, bench);
                void TogglePrices()
                {
                    showPrices = !showPrices;
                    w.Rebuild();
                    var scroll = w.Content.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()
                        .FirstOrDefault(x => x.name == "PlaceGoodsScroll");
                    if (scroll == null) return;
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = showPrices ? 0 : 1;
                }
            }
            if (_oldMarketWindow == null || _oldMarketWindow.Closed)
            {
                _oldMarketWindow = OpenWindow(LocalizedPlaceTitle(place.Id), atBench ? 1336 : 1000, atBench ? 856 : 620, Build, fitContent: !S.HasVenueSponsorship(place));
                return;
            }
            _windows.Remove(_oldMarketWindow);
            _windows.Add(_oldMarketWindow);
            _oldMarketWindow.Root.SetAsLastSibling();
            _oldMarketWindow.Builder = Build;
            _oldMarketWindow.Rebuild();
        }

        private void BuildMarketRepair(Window w, Transform parent, CityActivity a, string id, WalkPlayGraphic.BenchState bench, float deskHeight)
        {
            var item = S.StallItem(a);
            bool restoring = item.Play != GameSession.ParkPlay.None;
            WalkPlayGraphic play = null;
            MarketVentGraphic fan = null;
            var pad = Ui.Size(Ui.Rect(parent, "StallWorkbench"), -1, deskHeight);
            var art = Ui.Rect(pad, "WoodWorktop").Fill().gameObject.AddComponent<UnityEngine.UI.RawImage>();
            art.texture = Resources.Load<Texture2D>("EventCg/market_worktop");
            art.raycastTarget = false;
            var surface = Ui.Rect(pad, "WorkbenchSurface").Anchor(0, 0, 1, .765f);
            if (restoring)
            {
                play = Ui.Rect(surface, "StallItem").Fill().gameObject.AddComponent<WalkPlayGraphic>();
                play.Begin(item, 0, id, a.StallPlay != GameSession.ParkPlay.None ? 1 : 0, () => S.FinishStallItem(a, id, item));
                play.SetWorkbench(bench, a.Id);
            }
            else
            {
                MarketArtLayer.Create(surface, "market_materials", layer =>
                    layer.Place(new Rect(19, 512, 797, 359), Vector2.zero, 554, 268));
                fan = Ui.Rect(surface, "BrushFans").Fill().gameObject.AddComponent<MarketVentGraphic>();
                fan.Brush = vent => S.BrushVent(a, vent);
                fan.Clean = a.CleanedVents;
                fan.Pattern = S.PastRepairs(id) % 4;
                fan.Turning = fan.Pattern % 2 == 1;
                fan.Mirror = id is "res_coder" or "life_ming" or "life_maker" || fan.Pattern >= 2;
            }

            var bubble = Ui.FlatPanel(pad, "PartnerLine", Ui.FlatWindow).rectTransform.Anchor(.56f, .792f, .984f, .974f);
            float half = Mathf.Min(35, deskHeight * .074f);
            var face = PortraitThumb(bubble, id, 2 * half, null);
            ((RectTransform)face.transform.parent).Anchor(0, .5f, 0, .5f, 12, -half, -12 - 2 * half, -half);
            var name = Ui.Label(bubble, S.CityPerson(id).Name, 19, color: Ui.Accent);
            name.fontStyle = FontStyle.Bold;
            name.rectTransform.Anchor(0, .56f, 1, .97f, 96, 0, 10, 0);
            var reply = Ui.Label(bubble, "", 19);
            reply.rectTransform.Anchor(0, .05f, 1, .6f, 96, 0, 10, 0);
            FitText(reply, 16, 19);
            var hint = Ui.Size(Ui.Label(parent, "", 17, TextAnchor.MiddleCenter, Ui.Dim), -1, 30);
            var buy = Ui.Size(Ui.Button(parent, "", () => {}, 16, Ui.ButtonHot), -1, 39);
            buy.name = "BuyBenchPart";
            buy.gameObject.SetActive(false);
            int last = -1;
            void Refresh()
            {
                if (_windows.LastOrDefault() == w && !w.RebuildPending && S.RunningCityActivity == a)
                {
                    float dt = Mathf.Min(.05f,Time.unscaledDeltaTime);
                    if (restoring) play.Tick(DirectionalInput.Held,dt);
                    else fan.Tick(DirectionalInput.Held,dt);
                }
                if (restoring)
                {
                    name.text = S.CityPerson(id).Name + "   " + play.ProgressLabel;
                    if (!play.Done)
                    {
                        reply.text = play.Feedback;
                        hint.text = play.Controls;
                        return;
                    }
                }
                int value = restoring ? GameSession.AllVents : fan.Clean;
                if (last == value) return;
                last = value;
                bool done = last == GameSession.AllVents;
                var visit = done ? S.UpcomingFriend(person:id) : null;
                bool lead = visit != null && visit.SourceActivityId == a.Id;
                reply.text = done ? (lead ? $"摊主想换{visit.Product.Name}，明天去店里看。"
                    : "这下能听清摊主那台小收音机了！") : last == 0
                    ? (fan.Turning ? "我慢慢转，你顺着叶片把灰刷掉。" : fan.Mirror ? "你刷一边，另一边我跟着你来。" : "我扶着扇叶，你来刷。两边都要刷啊。")
                    : fan.Mirror ? "这边交给我。转一圈，把边上的灰带掉！" : "快好了，还有几块灰。";
                hint.text = done ? (lead ? $"预算 {visit.Budget}   ·   店价 {visit.Price}" : "两只风扇都转起来了")
                    : (fan.Turning ? "跟着扇叶刷" : "拖动刷灰") + "  ·  WASD 或方向键";
                if (restoring)
                {
                    reply.text = item.Story;
                    hint.text = lead ? $"摊主明天来买{visit.Product.Name}   ·   预算 {visit.Budget}" : "收拾好了，接着逛吧。";
                }
                if (done && lead && visit.OverBudget) hint.color = Ui.Warn;
                if (!done) return;
                var offer = S.BenchOffer(a);
                if (offer.Part == null) return;
                hint.gameObject.SetActive(false);
                if (lead) reply.text = (restoring ? item.Story : "两只风扇都转起来了！") + $"\n摊主明天来，预算 {visit.Budget}。";
                buy.gameObject.SetActive(true);
                buy.GetComponentInChildren<UnityEngine.UI.Text>().text =
                    $"{offer.Part.Name}   ·   店价 {offer.Price}      " + (offer.Blocker ?? "买 1 件带回店") + $"   ·   {offer.Cost}";
                buy.interactable = offer.Blocker == null;
                buy.onClick.AddListener(() =>
                {
                    if (!S.BuyBenchPart(a, offer.Part.Id, offer.Cost)) return;
                    buy.interactable = false;
                    buy.GetComponentInChildren<UnityEngine.UI.Text>().text = "已放进背包";
                });
            }
            Refresh();
            w.RefreshContent += Refresh;
        }

        private void BuildOldMarket(Window w, Place place, string activityId, int tier, int attempts,
            System.Action<int> selectTier, System.Action<int> selectAttempts, bool showPrices, System.Action togglePrices, WalkPlayGraphic.BenchState bench)
        {
            if (S.CurrentPlace != place)
            {
                Line(w.Content, CityPlaceHours(place), 17, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("前往青湾旧物市场"), () => { CloseAllWindows(); _ctrl.GoToPlace(place); },
                    19, Ui.ButtonHot), -1, 46);
                return;
            }

            var booking = S.PendingVenueActivity(place, activityId);
            var outing = S.RunningCityActivity;
            bool marketVisit = GameSession.IsOldMarketVisit(outing);
            var definition = marketVisit ? S.CityActivityService(outing) : null;
            var topics = marketVisit ? ActivityTopicIndices(outing, definition) : System.Array.Empty<int>();
            bool showReserved = booking?.ServiceConfirmed == true && !GameSession.IsCommunityMarketOuting(booking);
            int marketHeight = S.CanTalkToActivityPartner(outing) ? 460
                : S.PersonalMoment(outing).PersonId != null || S.RelationshipStoryOutingDialogue(outing, outing?.Participants.FirstOrDefault()?.PersonId) != null
                    ? 410 : topics.Length > 0 ? 370 : 310;
            var partner = marketVisit ? S.RepairPartner(outing) : null;
            var item = S.StallItem(outing);
            bool restoring = item.Play != GameSession.ParkPlay.None;
            if (restoring) partner = outing.Participants[0].PersonId;
            var goods = BuildRosterFrame(w, place, partner != null ? 738 : showReserved ? 470 : marketHeight, scrollGoods: marketVisit);
            if (partner == null) Line(goods, CityPlaceHours(place), 17, Ui.Dim);
            if (marketVisit)
            {
                int beforeChoices = goods.childCount;
                BuildPartnerActivityChoices(w, outing, goods, "继续逛市场");
                // Keep the free activity and the paid search toggle in view even on story dates.
                float deskHeight = Mathf.Max(396, 535 - 44 * (goods.childCount - beforeChoices));
                var row = Ui.Row(goods, 40, 8);
                string status = GameSession.IsCommunityMarketOuting(outing)
                    ? GameSession.CommunityMarketGiftDelivered(outing) ? "周维成已收下旧物，结束闲逛后会告诉你线索。"
                        : "和周维成一起淘一件旧物，淘到后可以直接送给他。"
                    : S.MarketStoryCompanion(outing) is string id
                        ? S.CityPerson(id).Name + " · " + S.ChapterRoute(id).Answer
                        : restoring ? "旧货摊   ·   " + item.Title + "（免费）" : partner != null ? "旧电脑摊   ·   一起清灰（免费）" : "正在和同行者逛旧物市场。";
                Ui.Size(Ui.Label(row, GameText.Dialogue(status), 17, color: Ui.Accent), 0, 40, 1);
                if (S.CanFinishManualCityActivity(outing.Id))
                    Ui.Size(Ui.Button(row, GameText.Translate(S.MarketStoryCompanion(outing) is string who && outing.MarketStorySpeaker != who ? "下次再找" : "结束闲逛"), () =>
                    {
                        if (S.FinishManualCityActivity(outing.Id)) w.Close();
                    }, 16), 110, 37);
                else
                    Ui.Size(Ui.Button(row, GameText.Translate("提前离开"), () => ConfirmEndCityActivity(outing, false), 16, Ui.ButtonDanger), 110, 37);
                if (partner != null) BuildMarketRepair(w, goods, outing, partner, bench, deskHeight);
                if (topics.Length > 0)
                {
                    var conversations = Ui.Row(goods, 42, 8);
                    foreach (int topic in topics)
                        Ui.Size(Ui.Button(conversations, GameText.Dialogue(definition.Choices[topic] == "听旧设备故事"
                            && S.MarketStoryCompanion(outing) is string companion
                            ? FriendChapter.MarketFriendTopic(companion).Label : definition.Choices[topic]), () =>
                        {
                            if (SelectCityActivityOption(outing, definition, topic, "继续逛市场")) w.RequestRebuild();
                        }, 16, Ui.ButtonBg, !outing.Choices.Contains(topic.ToString())), 0, 40, 1);
                }
            }
            else if (GameSession.IsCommunityMarketOuting(booking))
                Para(goods, GameText.Dialogue(S.VenueAppointmentStartBlocker(booking) ?? "等待周维成到场。"), 17, Ui.Dim);
            else if (showReserved && S.CityActivityService(booking) is CityActivityDefinition reserved)
                BuildConfirmedVenueAppointment(w, booking, reserved, here: true, parent: goods);
            else if (booking?.DefinitionId == "oldmarket_visit")
            {
                string why = S.VenueServiceBlocker(booking.DefinitionId, 0, booking.Id);
                Ui.Size(Ui.Button(goods, GameText.Dialogue(why ?? "与同行者会合"), () =>
                {
                    if (!S.SelectVenueService(booking.DefinitionId, 0, booking.Id)) { w.Rebuild(); return; }
                    w.Close();
                    OpenOldMarket(place, booking.Id);
                }, 18, Ui.ButtonBg, why == null).Tip(GameText.Dialogue(why)), -1, 40);
            }
            // Wait for the booked group before buying searches for the outing.
            if (!marketVisit && GameSession.IsOldMarketVisit(booking)) return;

            bool hasFind = S.PendingMarketFind != null;
            bool optionalHunt = marketVisit && !GameSession.IsCommunityMarketOuting(outing)
                && !hasFind && S.MarketHuntRemaining == 0;
            if (optionalHunt)
                Ui.Size(Ui.Button(goods, showPrices ? "收起淘货价格  ▴" : "另外淘件旧物  ·  查看价格  ▾",
                    togglePrices, 16, Ui.ButtonSecondary), -1, 38);
            if (hasFind || S.MarketHuntRemaining > 0)
            {
                string caption = hasFind ? GameText.Translate("领取上次淘到的旧物")
                    : GameText.Format("继续淘旧物 · 剩 {0} 次", S.MarketHuntRemaining);
                var button = Ui.Size(Ui.Button(goods, caption, () => { w.Close(); OpenMarketHunt(); }, 19, Ui.ButtonHot), -1, 45);
                ItemButtonPortrait(button, "oldmarket:radio", 36);
            }
            else if (!optionalHunt || showPrices)
            {
                var tiers = Ui.Row(goods, 49, 7);
                for (int i = 0; i < OldMarketHuntCatalog.Tiers.Length; i++)
                {
                    int index = i;
                    Ui.Size(Ui.Button(tiers, GameText.Format("{0} · {1}／次", GameText.Translate(OldMarketHuntCatalog.Tiers[i]), Money.FromYuan(OldMarketHuntCatalog.Prices[i])),
                        () => selectTier(index), 18, Ui.SelectedButton(tier == i)), 0, 44, 1);
                }
                var sizes = Ui.Row(goods, 45, 7);
                foreach (int count in OldMarketHuntCatalog.PassSizes)
                {
                    int minutes = count * OldMarketHuntCatalog.MinutesPerSearch;
                    string length = minutes < 60 ? GameText.Format("{0} 分钟", minutes) : GameText.Format("{0} 小时", minutes / 60);
                    Ui.Size(Ui.Button(sizes, GameText.Format("{0} 次 · {1}", count, length), () => selectAttempts(count),
                        17, Ui.SelectedButton(count == attempts)), 0, 40, 1);
                }
                string blocker = S.MarketHuntPassBlocker(tier, attempts);
                if (blocker != null) Para(goods, GameText.Dialogue(blocker), 17, Ui.Warn);
                Money price = Money.FromYuan(OldMarketHuntCatalog.Prices[tier] * attempts);
                var button = Ui.Size(Ui.Button(goods, GameText.Format("支付 {0} · 开始淘货", price), () =>
                {
                    if (!S.BuyMarketHuntPass(tier, attempts)) { w.Rebuild(); return; }
                    w.Close();
                    OpenMarketHunt();
                }, 20, Ui.ButtonHot, blocker == null), -1, 48);
                button.name = "BuyMarketHuntPass";
                ItemButtonPortrait(button, "oldmarket:radio", 36);
            }

            bool hasService = S.OldMarketProgress.Pending != null || S.EventIdleItems.Length > 0
                || OldMarketCatalog.Gifts.Any(item => S.Backpack.GiftCount(item.Id) > 0);
            if (!hasService && marketVisit) return;
            var footer = Ui.Row(goods, 40, 8);
            if (hasService)
                Ui.Size(Ui.Button(footer, GameText.Translate("旧物修理与回收"), OpenOldMarketServices, 17), 0, 37, 1).name = "OldMarketServices";
            if (outing?.VenueId == place.Id && !marketVisit)
                Ui.Size(Ui.Button(footer, GameText.Translate("同行活动"), () => { w.Close(); OpenCityActivityDetail(outing.Id); }, 17), 0, 37, 1);
            else if (outing?.VenueId != place.Id)
                Ui.Size(Ui.Button(footer, GameText.Translate("返回街上"), () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 17, Ui.ButtonDanger), 0, 37, 1);
        }

        private void OpenOldMarketServices()
        {
            OpenWindow(GameText.Translate("旧物修理与回收"), 740, 620, w =>
            {
                ShowAvailableCash(w);
                var progress = S.OldMarketProgress;
                bool busy = progress.Pending != null;
                bool manualVisit = S.ManualActivityClockPaused && S.RunningCityActivity?.VenueId == GameSession.OldMarketVenueId;
                if (manualVisit)
                {
                    w.LiveConversation = true;
                    w.LiveKey = () => S.OldMarketProgress.Pending ?? "";
                    w.LiveStamp = w.LiveKey();
                }
                if (busy)
                {
                    string name = OldMarketCatalog.Get(progress.GoodsId)?.Name ?? "旧物";
                    Line(w.Content, GameText.Translate(name) + " · " + GameText.Translate(progress.Pending == "inspect" ? "查看中" : "修理中"), 18, Ui.Accent);
                    if (!manualVisit)
                        Ui.Size(Ui.Button(w.Content, GameText.Format("等待完成 · 还需 {0} 分钟", progress.Remaining), () =>
                        {
                            CloseWindowSilently(w);
                            if (_oldMarketWindow != null && !_oldMarketWindow.Closed) CloseWindowSilently(_oldMarketWindow);
                            S.Time.SetPaused(false);
                        }, 18, Ui.ButtonHot), -1, 43);
                }
                if (S.EventIdleItems.Length > 0)
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("回收随身闲置"), OpenEventIdleSale, 17), -1, 40);
                foreach (var item in OldMarketCatalog.Gifts.Where(g => S.Backpack.GiftCount(g.Id) > 0))
                {
                    string key = item.Id;
                    var goods = OldMarketCatalog.All.First(g => g.Id == key || OldMarketCatalog.ItemId(g) == key);
                    ItemLabel(w.Content, key, GameText.Translate(item.Name) + " ×" + S.Backpack.GiftCount(key), 20, color: Ui.Accent);
                    var actions = Ui.Row(w.Content, 44, 8);
                    if (goods.Faulty && key == OldMarketCatalog.ItemId(goods))
                        Ui.Size(Ui.Button(actions, GameText.Format("请师傅修好 · {0} · 15 分钟", Money.FromYuan(goods.RepairFee)), () =>
                        {
                            if (!S.AskOldMarketRepair(goods.Id)) return;
                            if (manualVisit) w.RequestRebuild();
                            else
                            {
                                CloseWindowSilently(w);
                                if (_oldMarketWindow != null && !_oldMarketWindow.Closed) CloseWindowSilently(_oldMarketWindow);
                                S.Time.SetPaused(false);
                            }
                        }, 17, Ui.ButtonHot, !busy), -1, 44, 1).name = "OldMarketRepair_" + goods.Id;
                    Ui.Size(Ui.Button(actions, GameText.Format("卖掉 · {0}", S.OldMarketBuybackPrice(key)),
                        () => { S.SellOldMarketGoods(key); w.Rebuild(); }, 18, Ui.ButtonBg, !busy), -1, 44, 1);
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("返回柜台"), w.Close, 17, Ui.ButtonSecondary), -1, 40);
            }, fitContent: true);
        }
    }
}
