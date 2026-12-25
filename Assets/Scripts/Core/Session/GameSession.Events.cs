using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Home;
using PCShopSell.Core.World;
using PCShopSell.Core.Shop;

namespace PCShopSell.Core.Session
{
    public enum EventCgProp
    {
        None, Passed, Notice, Fine, Boxes, Camera, Sale, Wallet, Banknotes, Calendar, Takeout, Envelope, Meal, Stew,
        Battery, SponsorSticker, RaceSuit, RaceHelmet, StrayCat, StrayDog, Thermometer, EmergencyLamp, Candle, BurntCarton, LeakBucket, MessagePhone,
        TastingRice, TastingTofu, TastingSoup
    }

    public enum EventCgLighting { Normal, Blackout, Emergency, Candle, Evening, Rain }

    public enum InvitationMode { Standard, More, DoNotDisturb }

    [Serializable]
    public sealed class WalletReturnRecord
    {
        public string StationId, OwnerId;
        public long At;
        public WalletReturnRecord Copy() => (WalletReturnRecord)MemberwiseClone();
    }

    public sealed class EventCgFrame
    {
        public readonly string Background, PersonId, Caption;
        public readonly FormattableString CaptionTemplate;
        public readonly EventCgProp Prop;
        public readonly bool Seated;
        public readonly EventCgLighting Lighting;

        public EventCgFrame(string background, EventCgProp prop = EventCgProp.None, string personId = null,
            string caption = null, bool seated = false, EventCgLighting lighting = EventCgLighting.Normal,
            FormattableString captionTemplate = null)
        {
            Background = background;
            Prop = prop;
            PersonId = personId;
            Caption = caption;
            CaptionTemplate = captionTemplate;
            Seated = seated;
            Lighting = lighting;
        }
    }

    internal sealed class EventCgResult
    {
        public readonly string Body;
        public readonly EventCgFrame Frame;
        public readonly FormattableString BodyTemplate;

        public EventCgResult(string body, EventCgFrame frame, FormattableString bodyTemplate = null)
        {
            Body = body;
            Frame = frame;
            BodyTemplate = bodyTemplate;
        }
    }

    public sealed class EventChoice
    {
        public string Text;
        public FormattableString TextTemplate;
        public FormattableString OutcomePreview;
        public (string Key, string Label)? Selection;
        public (string Payment, long Start, int Minutes, Money Price, bool AskHost, string Note)? Appointment;
        public (PartDef Part, OwnedShop Destination, int MaxQuantity)? OnlinePurchase;
        public (string PersonId, Func<GameSession, string> Line)? Conversation;

        /// <summary>这个选项现在能不能选（比如钱够不够）。为 null 表示总能选。</summary>
        public Func<GameSession, bool> Enabled;

        /// <summary>灰掉时显示的原因。</summary>
        public string DisabledReason;
        public FormattableString DisabledReasonTemplate;

        /// <summary>查看详情无需结算事件。</summary>
        public string Details;
        public FormattableString DetailsTemplate;

        /// <summary>执行选择，返回结果文字。</summary>
        public Func<GameSession, string> Apply;
        internal Func<GameSession, EventCgResult> ApplyCg;
        internal bool SuppressCashSummary;
    }

    public sealed class EventDef
    {
        public string Id;
        /// <summary>分组，目前只有 npc（围绕固定人物）用到。</summary>
        public string Group;
        public string Title;
        public string Body;
        public FormattableString TitleTemplate, BodyTemplate;
        public string SelectionPrompt;
        public EventCgFrame Cg;
        internal OwnedShop IllustrationShop;
        public int MinDay;
        /// <summary>最晚触发的游戏天数；-1 = 没有上限。</summary>
        public int MaxDay = -1;
        /// <summary>每次轮到它时先掷一次，掷中才有资格被抽（0–1，默认 1）。</summary>
        public double TriggerChance = 1;
        public int CooldownDays = 10;
        public int Weight = 10;
        public Func<GameSession, bool> When;
        public List<EventChoice> Choices = new List<EventChoice>();
    }

    public sealed partial class GameSession
    {
        /// <summary>每天的抽取时刻：11:00、15:00、20:00。每个时刻各掷一次，没有未处理的事件才会抽。</summary>
        public static readonly int[] EventMinutes = { 11 * 60, 15 * 60, 20 * 60 };
        /// <summary>常规阶段每次抽取随机事件的基础概率。</summary>
        public const double EventSlotChance = 0.42;
        /// <summary>每天最多 EventDayCap 个，任意连续 7 天最多 EventWeekCap 个；前 EventEarlyDays 天逐步提高抽取概率。
        /// 只统计随机抽出来的事件，约会、剧情等不算。</summary>
        public const int EventDayCap = 3, EventWeekCap = 10, EventEarlyDays = 14;
        public const double EventEarlyFactor = 0.5;
        private const double EventSecondWeekChance = 0.22;
        private readonly List<int> _randomEventDays = new List<int>();
        private readonly Dictionary<string, int> _eventLastDay = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _eventCount = new Dictionary<string, int>();

        /// <summary>随机事件开关。游戏运行时打开，单元测试默认关闭，保证老测试的数值不受影响。</summary>
        public bool EventsEnabled { get; set; }
        public InvitationMode IncomingInvitations { get; private set; }
        public void SetInvitationMode(InvitationMode mode)
        {
            if (Enum.IsDefined(typeof(InvitationMode), mode)) IncomingInvitations = mode;
        }

        /// <summary>等玩家做选择的事件。有它时不能存档。</summary>
        public EventDef PendingEvent { get; private set; }

        public event Action<EventDef> EventRaised;

        public int EventCountOf(string id) => _eventCount.TryGetValue(id, out int n) ? n : 0;

        private int _deferredRandomEventDay;

        private bool TryRollDeferredDailyEvent()
        {
            if (_deferredRandomEventDay == 0 || CityIntent != null) return false;
            int day = _deferredRandomEventDay;
            _deferredRandomEventDay = 0;
            if (day != Clock.Today.TotalDays) return false;
            RollDailyEvent(Clock.Today);
            return PendingEvent != null;
        }

        private void RollDailyEvent(GameDate today, bool activityWasInProgress = false)
        {
            if (!EventsEnabled || IsGameOver || PendingEvent != null || _sleeping || !HasShop) return;
            if (today.TotalDays < 2) return;
            int day = today.TotalDays;
            _randomEventDays.RemoveAll(d => day - d >= 7);
            if (_randomEventDays.Count(d => d == day) >= EventDayCap) return;
            if (_randomEventDays.Count >= EventWeekCap) return;
            if (activityWasInProgress || CityActivityExclusive || IsWorking || InLayoutHistoryPlace || Trip != null || CityIntent != null)
            {
                _deferredRandomEventDay = day;
                return;
            }
            _deferredRandomEventDay = 0;
            double chance = day < GameDate.DaysPerWeek ? EventSlotChance * EventEarlyFactor
                : day < EventEarlyDays ? EventSecondWeekChance : EventSlotChance;
            bool more = IncomingInvitations == InvitationMode.More;
            if (!Random.Chance(more ? chance * 2 : chance)) return;
            // The extra share of rolls can only deliver invitations. Ordinary events keep their original odds.
            bool invitationOnly = more && Random.Chance(.5);

            var eligible = new List<EventDef>();
            int district = CurrentEventDistrict();
            bool raceEventsAvailable = RacingAccessBlocker == null;
            bool racingIntroComplete = raceEventsAvailable && RacingIntroduction == RacingIntroStep.Complete;
            foreach (EventDef def in EventCatalog.All)
            {
                if (def.Id is "rival" or "shop_price_war_leaflet") continue;
                if (today.TotalDays < def.MinDay) continue;
                if (def.Group == "race" && (!raceEventsAvailable || !racingIntroComplete && def.Id != "race_spectator")) continue;
                if (EventCatalog.IsIncomingInvitation(def) && !HasIncomingInvitationContact(def.Id)) continue;
                if (def.MaxDay >= 0 && today.TotalDays > def.MaxDay) continue;
                if (_eventLastDay.TryGetValue(def.Id, out int last) && today.TotalDays - last < def.CooldownDays) continue;
                if (def.When != null && !def.When(this)) continue;
                if (!DailyEventFitsLocation(def, district)) continue;
                if (def.TriggerChance < 1 && !Random.Chance(def.TriggerChance)) continue;
                eligible.Add(def);
            }
            if (eligible.Count == 0) return;

            int total = eligible.Sum(e => e.Weight);
            int roll = Random.Next(0, total);
            foreach (EventDef def in eligible)
            {
                roll -= def.Weight;
                if (roll >= 0) continue;
                bool invitation = EventCatalog.IsIncomingInvitation(def);
                if (invitationOnly && !invitation) return;
                if (invitation && IncomingInvitations == InvitationMode.DoNotDisturb) return;
                if (Raise(def, today, district) && !invitationOnly) _randomEventDays.Add(day);
                return;
            }
        }

        private bool HasIncomingInvitationContact(string eventId)
        {
            var onsite = OnsiteInvitations.FirstOrDefault(invitation => invitation.EventId == eventId);
            if (onsite.Number != 0) return IsMet(onsite.PersonId);
            int outdoor = Array.IndexOf(OutdoorIds, eventId);
            if (outdoor >= 0) return IsMet(OutdoorPeople[outdoor]);
            int social = SocialBatchNumber(eventId);
            if (social is >= 43 and <= 50) return IsMet(SocialBatchPeople[social - 41]);

            return eventId switch
            {
                "race_prize_dinner" or "race_track_visit_rain" => true,
                "race_rematch" => _lastEventRaceOpponents.Any(IsMet),
                "life_old_friend_text" => LifeOldFriend() != null,
                _ => IsMet(eventId switch
                {
                    "friend_meal" or "classmate_help" => ClassmateId,
                    "shop_neighbor_help" => Npcs.Jie,
                    "life_street_music" => "life_singer",
                    "life_book_swap" => "life_librarian",
                    "race_xinglan_invite" => Xinglan,
                    "race_zhixia_club" or "race_spectator" or "race_charity" or "race_night_ride" => Zhixia,
                    "race_ruoning_rare" => Ruoning,
                    "race_ming_lunch" => Ming,
                    "race_rider_bet" => Rider,
                    "act_fishing_shaoan" => "resident_shaoan",
                    "act_fishing_qiaosong" => "resident_qiaosong",
                    "act_oldmarket_guwen" => "resident_guwen",
                    "act_oldmarket_leiming" => "resident_leiming",
                    "act_expo_curator" => ExhibitionHost(73),
                    "act_expo_hanzheng" => ExhibitionHost(74),
                    "act_comic_creator" => ExhibitionHost(75),
                    "act_comic_ningxi" => "resident_ningxi",
                    "act_comic_shenxiao" => ExhibitionHost(77),
                    _ => null
                })
            };
        }

        /// <summary>直接触发某个事件（测试和脚本用）。</summary>
        public void RaiseEvent(string id)
        {
            EventDef def = EventCatalog.All.FirstOrDefault(e => e.Id == id);
            if (def == null) return;
            Raise(def, Clock.Today);
        }

        private bool Raise(EventDef def, GameDate today, int? district = null)
        {
            if (CityActivityExclusive) return false;
            def = def.Id switch
            {
                "inspection" => BindInspection(def),
                "regulars" => BindReferral(def),
                "blackout" => BindBlackout(district),
                "thief" => BindStockDiscrepancy(def),
                "students" => BindStudentOrder(def),
                "rival" => BindPriceWar(def, district),
                "wallet" => BindWallet(def),
                "friend_meal" => BindClassmateDinner(def, false, district),
                "lend" => BindRelativeLoan(def),
                "classmate_help" => BindClassmateDinner(def, true, district),
                "review" => BindRetailStory(def),
                "flyer" => BindFlyers(def),
                "cold" => BindCold(def, district),
                "intro_zhang" => BindShopIntroduction(def, Npcs.Zhang),
                "intro_landlady" => BindShopIntroduction(def, Npcs.Landlady),
                "intro_lin" => BindShopIntroduction(def, Npcs.Lin, district),
                "zhang_visit" => BindZhangVisit(def, district),
                "zhang_family" => BindIndustryReferral(def, Npcs.Zhang),
                "landlady_help" => BindIndustryReferral(def, Npcs.Landlady),
                "landlady_rent" => BindRentNegotiation(def, RentNegotiationShop(), true, district),
                "zhou_deal" => BindZhouClearance(def),
                "jie_loan" => BindJieLoan(def),
                "jie_trade" => BindJieTrade(def),
                "lin_visit" => BindLinVisit(def, district),
                "lin_loan" => BindLinLoan(def),
                "race_xinglan_invite" => BindEventRace(def, "racer_0", district),
                "race_zhixia_club" => BindClubGathering(def, district),
                "race_jingxing_tuning" => BindEventTuning(def),
                "race_ruoning_rare" => BindCollectorDrive(def),
                "race_ming_lunch" => BindEventRace(def, "life_ming", district),
                "race_rider_bet" or "race_battery_old" or "race_rematch" or "race_sponsor_sticker"
                    or "race_crash_help" or "race_spectator" or "race_charity" or "race_maker_gear"
                    or "race_night_ride" or "race_helmet_deal" => BindRacingBatchEvent(def, district),
                "race_prize_dinner" or "race_track_visit_rain" or "race_ning_study" or "act_dinner_cook"
                    or "act_dinner_chef" or "act_dinner_linhe" or "act_dinner_farm" or "act_ktv_singer"
                    or "act_ktv_fuzhi" or "act_ktv_luoya" => BindSocialBatchEvent(def),
                "act_fishing_shaoan" => BindFishingInvitation(def, 59),
                "act_fishing_qiaosong" => BindFishingInvitation(def, 60),
                "act_fishing_grandpa" => BindOutdoorBatchEvent(def, 61),
                "act_hike_luqiao" => BindOutdoorBatchEvent(def, 62),
                "act_hike_gardener" => BindOutdoorBatchEvent(def, 63),
                "act_hike_shiyang" => BindOutdoorBatchEvent(def, 64),
                "act_snack_moxin" => BindOutdoorBatchEvent(def, 65),
                "act_snack_maoning" => BindOutdoorBatchEvent(def, 66, district),
                "act_snack_rider" => BindOutdoorBatchEvent(def, 67),
                "act_market_zhou" => BindOutdoorBatchEvent(def, 68),
                "act_market_li" => BindOutdoorBatchEvent(def, 69),
                "act_market_wang" => BindOutdoorBatchEvent(def, 70),
                "act_expo_curator" => BindExhibitionEvent(def, 73),
                "act_oldmarket_guwen" => BindOldMarketEvent(def, 71),
                "act_oldmarket_leiming" => BindOldMarketEvent(def, 72),
                "act_expo_hanzheng" => BindExhibitionEvent(def, 74),
                "act_comic_creator" => BindExhibitionEvent(def, 75),
                "act_comic_shenxiao" => BindExhibitionEvent(def, 77),
                "shop_regular_review" => BindCustomerReview(def),
                "shop_wrong_change" => BindWrongChange(def, requireCurrentShop: district.HasValue),
                "shop_bulk_order" => BindCommunityBulkOrder(def),
                "shop_lost_delivery" => BindShopBatch(def, 81),
                "shop_price_war_leaflet" => BindShopBatch(def, 82, district),
                "shop_supplier_gift" => BindShopBatch(def, 84),
                "shop_neighbor_help" => BindShopBatch(def, 85),
                "shop_complaint_online" => BindShopBatch(def, 86),
                "shop_student_discount" => BindShopBatch(def, 87),
                "shop_window_dressing" => BindShopBatch(def, 88),
                "shop_inventory_audit" => BindShopBatch(def, 89),
                "shop_summer_heat" => BindShopBatch(def, 90),
                "shop_old_customer_return" => BindFinanceBatch(def, 91),
                "shop_flash_sale" => BindFinanceBatch(def, 92),
                "shop_delivery_boy" => BindFinanceBatch(def, 93),
                "shop_inspection_followup" => BindFinanceBatch(def, 94),
                "shop_hot_item_rumor" => BindFinanceBatch(def, 95),
                "shop_loyalty_card" => BindFinanceBatch(def, 96),
                "money_found_coupon" => BindFinanceBatch(def, 97),
                "money_tax_refund" => BindFinanceBatch(def, 98),
                "money_phone_scam" => BindFinanceBatch(def, 99, district),
                "money_bank_manager" => BindFinanceBatch(def, 100),
                "money_utility_refund" => BindMoneyBatch(def, 101),
                "money_win_lottery" => BindMoneyBatch(def, 103),
                "money_overpaid_rent" => BindMoneyBatch(def, 105),
                "money_insurance_agent" => BindMoneyBatch(def, 106),
                "money_invest_tip" => BindMoneyBatch(def, 107),
                "money_second_hand" => BindMoneyBatch(def, 109),
                "money_charity_box" => BindLifeBatch(def, 111),
                "life_flu_season" => BindLifeBatch(def, 112),
                "life_neighbor_noise" => BindLifeBatch(def, 113),
                "life_pet_adopt" => BindLifeBatch(def, 114),
                "life_street_music" => BindLifeBatch(def, 115),
                "life_old_friend_text" => BindLifeBatch(def, 116, district),
                "life_gym_trial" => BindLifeBatch(def, 117),
                "life_book_swap" => BindLifeBatch(def, 118),
                "life_night_class" => BindLifeBatch(def, 119),
                "life_street_fair" => BindLifeBatch(def, 120),
                "life_blood_donation" => BindNeighborhood(def, 121),
                "act_bar_bartender"=>BindOnsiteEvent(def,51),
                "act_bar_taoran"=>BindOnsiteEvent(def,52),
                "act_bar_zengyu"=>BindOnsiteEvent(def,53),
                "act_golf_golfer"=>BindOnsiteEvent(def,57),
                "act_golf_enterprise"=>BindOnsiteEvent(def,58),
                "act_comic_ningxi"=>BindOnsiteEvent(def,76),
                "life_lost_child" => BindNeighborhood(def, 122, district),
                "life_roof_leak" => BindNeighborhood(def, 123),
                "life_festival_lantern" => BindNeighborhood(def, 124),
                _ => def,
            };
            if (def == null) return false;
            if (def.Id == ShopCatEventId)
            {
                if (!SpawnShopCatVisit()) return false;
                _eventLastDay[def.Id] = today.TotalDays;
                _eventCount[def.Id] = EventCountOf(def.Id) + 1;
                return true;
            }
            def.Cg = ShopIllustration(def.IllustrationShop, def.Cg ?? VisitEventIllustration(def.Id));
            PendingEvent = def;
            _eventLastDay[def.Id] = today.TotalDays;
            _eventCount[def.Id] = EventCountOf(def.Id) + 1;
            EventRaised?.Invoke(def);
            return PendingEvent != null;
        }

        private const string LeisureInvitationId = "established-shop-leisure-invitation";
        private long _lastLeisureInvitationCheck = -1;

        private bool TryOfferLeisureInvitation()
        {
            long hour = Clock.Now.TotalMinutes / 60;
            if (IncomingInvitations == InvitationMode.DoNotDisturb || !EventsEnabled || FirstChapterTrial || CityIntent != null
                || EventRaised == null || EventCountOf(LeisureInvitationId) > 0
                || _lastLeisureInvitationCheck == hour || Ledger.Balance < Money.FromYuan(50000)
                || !HasShop || !QuestCompleted("sale")) return false;
            _lastLeisureInvitationCheck = hour;
            int district = CurrentEventDistrict();
            var invitation = _cityPeople.Values.Where(person => IsMet(person.PersonId) && Relation(person.PersonId) >= 30)
                .OrderByDescending(person => Relation(person.PersonId))
                .Select(person => CityPerson(person.PersonId)).Where(person => person != null)
                .Select(person => BuildLeisureInvitation(person, district)).FirstOrDefault(offer => offer != null);
            if (invitation == null) return false;
            Raise(invitation, Clock.Today);
            return true;
        }

        private EventDef BuildLeisureInvitation(CityPersonDefinition friend, int? district = null)
        {
            bool VenueAvailable(CityActivityDefinition option) => City.HasPlace(option?.VenueId)
                && (district.HasValue ? LocalEventPlace(option.VenueId, district.Value) : DistrictAccessBlocker(City.GetPlace(option.VenueId)) == null);
            var activity = CityLifeCatalog.Activity(friend.Interest);
            if (!VenueAvailable(activity) || activity.Id.StartsWith("expo_", StringComparison.Ordinal))
                activity = CityLifeCatalog.Activity("dinner");
            if (!VenueAvailable(activity)) return null;
            long start = SuggestCityActivityStart(activity.Id, friend.Id);
            var people = new[] { friend.Id };
            if (CityActivityBlocker(activity.Id, people, start) != null) return null;
            var time = new GameTimestamp(start);
            string venue = City.GetPlace(activity.VenueId).Name;
            string background = activity.VenueId switch
            {
                "life_restaurant" => time.Hour is >= 18 or < 6 ? "event_restaurant_evening" : "friend_meal",
                "life_ktv" => "event_karaoke",
                "life_bar" => "event_lighthouse_bar",
                "life_golf" => "event_golf_range",
                FishingVenueId => "event_fishing_pond",
                "life_hike" or "life_park" => "event_park_trail",
                "stall_cpu" when activity.Id == "old_market" => "event_oldmarket",
                "stall_cpu" => "event_electronics_market",
                OldMarketVenueId => "event_oldmarket",
                "life_expo" => "event_model_expo",
                _ => "event_phone_message"
            };
            return new EventDef
            {
                Id = LeisureInvitationId,
                Title = friend.Name + "约你出去走走",
                TitleTemplate = $"{friend.Name}约你出去走走",
                Cg = new EventCgFrame(background, personId: friend.Id),
                Body = $"「最近店里忙得过来了吗？有空一起去{venue}吧。」\n{activity.Name} · {time}",
                BodyTemplate = $"「最近店里忙得过来了吗？有空一起去{venue}吧。」\n{activity.Name} · {time}",
                Choices =
                {
                    new EventChoice
                    {
                        Text = "答应，加入日程",
                        Apply = session =>
                        {
                            var appointment = session.ScheduleCityActivity(activity.Id, people, start, sourceId: LeisureInvitationId);
                            if (appointment == null) return "这个时段约不上了，可以在人物对话里另约时间。";
                            appointment.HostId = friend.Id;
                            return PresentText(session.NoticeRenderer, (FormattableString)$"已约好 {time} 在{venue}见面，出发前可在日程查看。");
                        }
                    },
                    new EventChoice { Text = "改天再约", Apply = _ => null }
                }
            };
        }

        private const int EmergencyLightPrice = 150, PowerCutMinutes = 120;

        private static EventChoice Choose(string text, Func<GameSession, string> apply,
            Func<GameSession, bool> enabled = null, string reason = null) =>
            new EventChoice { Text = text, Apply = apply, Enabled = enabled, DisabledReason = reason };

        private static EventChoice ChooseConversation(string text, string personId, Func<GameSession, string> line,
            Func<GameSession, string> apply) => new EventChoice { Text = text, Conversation = (personId, line), Apply = apply };

        private static EventChoice ViewEventDetails(string text, string details) =>
            new EventChoice { Text = text, Details = details };

        public event Action<string, string, EventCgFrame> EventCgPopup;
        public event Action<string, EventCgFrame> EventCgNotice;

        private void ShowEventCg(string title, EventCgResult result, OwnedShop shop = null)
        {
            if (string.IsNullOrEmpty(result?.Body)) return;
            string body = PresentText(NoticeRenderer, result.Body, result.BodyTemplate);
            if (result.Frame != null && EventCgPopup != null) EventCgPopup(title, body, ShopIllustration(shop, result.Frame));
            else Show(title, body);
        }

        private static EventCgResult VisualResult(string body, string background, EventCgProp prop = EventCgProp.None,
            string personId = null, string caption = null) => new EventCgResult(body, new EventCgFrame(background, prop, personId, caption));

        private static EventCgResult FormattedVisualResult(FormattableString body, string background, EventCgProp prop,
            string caption = null) => new EventCgResult(body.ToString(), new EventCgFrame(background, prop, caption: caption), body);

        private static EventCgResult FormattedVisualResult(FormattableString body, FormattableString caption,
            string background, EventCgProp prop = EventCgProp.None, string personId = null) =>
            new EventCgResult(body.ToString(), new EventCgFrame(background, prop, personId,
                caption.ToString(), captionTemplate: caption), body);

        private void SayEventCg(string body, EventCgFrame frame, OwnedShop shop = null)
        {
            if (EventCgNotice == null) Say(body);
            else EventCgNotice(body, ShopIllustration(shop, frame));
        }

        private static EventChoice ChooseCg(string text, Func<GameSession, EventCgResult> apply,
            Func<GameSession, bool> enabled = null, string reason = null)
        {
            var choice = Choose(text, s => apply(s)?.Body, enabled, reason);
            choice.ApplyCg = apply;
            return choice;
        }

        private static EventChoice ChooseFormattedCg(FormattableString text, Func<GameSession, EventCgResult> apply,
            Func<GameSession, bool> enabled = null, string reason = null)
        {
            var choice = ChooseCg(text.ToString(), apply, enabled, reason);
            choice.TextTemplate = text;
            return choice;
        }

        private static EventChoice ChooseFormatted(FormattableString text, Func<GameSession, string> apply,
            Func<GameSession, bool> enabled = null, string reason = null)
        {
            var choice = Choose(text.ToString(), apply, enabled, reason);
            choice.TextTemplate = text;
            return choice;
        }

        private static EventDef IllustratedEvent(EventDef template, string body, EventCgFrame frame, params EventChoice[] choices)
        {
            var scene = EventScene(template, body, choices);
            scene.Cg = frame;
            return scene;
        }

        private static EventCgFrame VisitEventIllustration(string id) => id switch
        {
            "review" => new EventCgFrame("event_online_review"),
            "flyer" => new EventCgFrame("event_flyer"),
            "cold" => new EventCgFrame("event_under_weather"),
            "intro_zhang" or "zhang_visit" => new EventCgFrame("regulars", personId: Npcs.Zhang),
            "intro_landlady" => new EventCgFrame("regulars", personId: Npcs.Landlady),
            "intro_lin" => new EventCgFrame("regulars", personId: Npcs.Lin),
            "zhang_family" => new EventCgFrame("regulars", EventCgProp.Boxes, Npcs.Zhang),
            "landlady_rent" => new EventCgFrame("regulars", EventCgProp.Calendar, Npcs.Landlady),
            "landlady_help" => new EventCgFrame("regulars", EventCgProp.Boxes, Npcs.Landlady),
            "zhou_deal" => new EventCgFrame("students", personId: Npcs.Zhou),
            "jie_loan" => new EventCgFrame("lend", personId: Npcs.Jie),
            "jie_trade" => new EventCgFrame("students", personId: Npcs.Jie),
            "lin_visit" or "lin_loan" => new EventCgFrame("lend", personId: Npcs.Lin),
            "lin-loan-overdue" => new EventCgFrame("lend", EventCgProp.Calendar, Npcs.Lin),
            "race_xinglan_invite" => new EventCgFrame("event_race_track", personId: Xinglan),
            "race_zhixia_club" => new EventCgFrame("lend", personId: Zhixia),
            "race_jingxing_tuning" => new EventCgFrame("event_race_service", personId: Jingxing),
            "race_ruoning_rare" => new EventCgFrame("event_race_collector", personId: Ruoning),
            "race_ming_lunch" => new EventCgFrame("event_race_track", personId: Ming),
            "ming-race-meal" => new EventCgFrame("lend", personId: Ming),
            "race_rider_bet" => new EventCgFrame("event_race_track", personId: Rider),
            "race_battery_old" => new EventCgFrame("event_race_service", EventCgProp.Battery),
            "race_sponsor_sticker" => new EventCgFrame("event_race_service", EventCgProp.SponsorSticker, "keeper_phone"),
            "race_spectator" or "race_charity" => new EventCgFrame("event_race_track", personId: Zhixia),
            "race_maker_gear" => new EventCgFrame("event_race_service", EventCgProp.RaceSuit, "life_maker"),
            "race_night_ride" => new EventCgFrame("event_race_night", personId: Zhixia),
            "race_helmet_deal" => new EventCgFrame("event_race_service", EventCgProp.RaceHelmet),
            "race_track_visit_rain" => new EventCgFrame("event_race_wet"),
            "race_ning_study" => new EventCgFrame("event_race_track", personId: "life_ning"),
            "act_dinner_cook" => new EventCgFrame("friend_meal", personId: "res_cook", seated: true),
            "act_dinner_chef" => new EventCgFrame("friend_meal", EventCgProp.Stew, "life_chef", seated: true),
            "act_dinner_linhe" => new EventCgFrame("event_restaurant_evening", EventCgProp.Meal, "resident_linhe", seated: true),
            "act_dinner_farm" => new EventCgFrame("event_home_dinner", personId: "keeper_farm"),
            "act_ktv_singer" => new EventCgFrame("event_karaoke", personId: "life_singer"),
            "act_ktv_fuzhi" => new EventCgFrame("event_karaoke", personId: "resident_fuzhi"),
            "act_ktv_luoya" => new EventCgFrame("event_karaoke", personId: "resident_luoya"),
            "act_bar_bartender" => new EventCgFrame("event_lighthouse_bar", personId: "life_bartender"),
            "act_bar_taoran" => new EventCgFrame("event_lighthouse_bar", personId: "resident_taoran"),
            "act_bar_zengyu" => new EventCgFrame("event_lighthouse_bar", personId: "resident_zengyu"),
            "act_golf_golfer" => new EventCgFrame("event_golf_range", personId: "life_golfer"),
            "act_golf_enterprise" => new EventCgFrame("event_golf_range", personId: "life_enterprise"),
            "act_fishing_shaoan" => new EventCgFrame("event_fishing_pond", personId: "resident_shaoan"),
            "act_fishing_qiaosong" => new EventCgFrame("event_fishing_pond", personId: "resident_qiaosong"),
            "act_fishing_grandpa" => new EventCgFrame("event_fishing_pond", personId: "res_grandpa"),
            "act_hike_luqiao" => new EventCgFrame("event_park_trail", personId: "resident_luqiao"),
            "act_hike_gardener" => new EventCgFrame("event_park_trail", personId: "life_gardener"),
            "act_hike_shiyang" => new EventCgFrame("event_park_trail", personId: "resident_shiyang"),
            "act_snack_moxin" => new EventCgFrame("event_restaurant_dawn", EventCgProp.Stew, "resident_moxin", seated: true),
            "act_snack_maoning" => new EventCgFrame("event_restaurant_evening", EventCgProp.Takeout, "resident_maoning", seated: true),
            "act_snack_rider" => new EventCgFrame("event_restaurant_evening", EventCgProp.Stew, Rider, seated: true),
            "act_market_zhou" => new EventCgFrame("event_electronics_market", personId: Npcs.Zhou),
            "act_market_li" => new EventCgFrame("event_electronics_market", personId: "li"),
            "act_market_wang" => new EventCgFrame("event_electronics_market", personId: "wang"),
            "act_oldmarket_guwen" => new EventCgFrame("event_oldmarket", personId: "resident_guwen"),
            "act_oldmarket_leiming" => new EventCgFrame("event_oldmarket", personId: "resident_leiming"),
            "act_expo_curator" => new EventCgFrame("event_electronics_expo", personId: "life_curator"),
            "act_expo_hanzheng" => new EventCgFrame("event_electronics_expo", personId: "resident_hanzheng"),
            "act_comic_creator" => new EventCgFrame("event_model_expo", personId: "life_creator"),
            "act_comic_ningxi" => new EventCgFrame("event_model_expo", EventCgProp.Camera, "resident_ningxi"),
            "act_comic_shenxiao" => new EventCgFrame("event_model_expo", personId: "story_shenxiao"),
            "shop_bulk_order" or "shop_student_discount" => new EventCgFrame("students", EventCgProp.Boxes),
            "shop_lost_delivery" => new EventCgFrame("regulars_visit", EventCgProp.Boxes),
            "shop_supplier_gift" => new EventCgFrame("event_electronics_market", EventCgProp.Boxes, Npcs.Zhou),
            "shop_neighbor_help" => new EventCgFrame("event_shop_phone", personId: Npcs.Jie),
            "shop_window_dressing" => new EventCgFrame("regulars", EventCgProp.Boxes),
            "shop_inventory_audit" => new EventCgFrame("thief", EventCgProp.Notice),
            "shop_summer_heat" => new EventCgFrame("regulars", EventCgProp.Thermometer),
            "shop_flash_sale" or "money_found_coupon" => new EventCgFrame("event_phone_message", EventCgProp.Sale),
            "shop_delivery_boy" => new EventCgFrame("regulars_visit", personId: Rider),
            "shop_inspection_followup" => new EventCgFrame("inspection", EventCgProp.Calendar),
            "shop_hot_item_rumor" => new EventCgFrame("event_phone_message"),
            "shop_loyalty_card" or "money_tax_refund" or "money_utility_refund" or "money_overpaid_rent" or "money_insurance_agent"
                => new EventCgFrame("event_paperwork"),
            "money_phone_scam" => new EventCgFrame("event_online_review"),
            "money_bank_manager" => new EventCgFrame("event_bank_counter"),
            "money_win_lottery" => new EventCgFrame("event_scratch_lottery"),
            "money_invest_tip" => new EventCgFrame("lend"),
            "money_second_hand" => new EventCgFrame("event_oldmarket"),
            "money_charity_box" => new EventCgFrame("event_community_library"),
            "life_flu_season" => new EventCgFrame("event_under_weather"),
            "life_pet_adopt" => new EventCgFrame("event_community_door", EventCgProp.StrayDog),
            "life_street_music" => new EventCgFrame("event_street_music", personId: "life_singer"),
            "life_gym_trial" => new EventCgFrame("event_outdoor_gym"),
            "life_book_swap" => new EventCgFrame("event_community_library", personId: "life_librarian"),
            "life_night_class" => new EventCgFrame("event_night_school", personId: "life_teacher"),
            "life_street_fair" or "life_lost_child" => new EventCgFrame("event_community_fair"),
            "life_blood_donation" => new EventCgFrame("event_blood_van"),
            "life_roof_leak" => new EventCgFrame("event_shop_leak"),
            "life_festival_lantern" => new EventCgFrame("event_lantern_festival"),
            "rider-bet-meal" => new EventCgFrame("friend_meal", EventCgProp.Meal, Rider, seated: true),
            _ => null
        };

        private static EventDef ShopEventScene(EventDef template, OwnedShop shop, string body, params EventChoice[] choices)
        {
            var scene = EventScene(template, body, choices);
            scene.IllustrationShop = shop;
            return scene;
        }

        private static EventDef FormattedShopEventScene(EventDef template, OwnedShop shop, FormattableString body,
            params EventChoice[] choices)
        {
            var scene = ShopEventScene(template, shop, body.ToString(), choices);
            scene.BodyTemplate = body;
            return scene;
        }

        private static EventDef ShopIllustratedEvent(EventDef template, OwnedShop shop, string body, EventCgFrame frame, params EventChoice[] choices)
        {
            var scene = ShopEventScene(template, shop, body, choices);
            scene.Cg = frame;
            return scene;
        }

        private EventCgFrame ShopIllustration(OwnedShop shop, EventCgFrame frame)
        {
            if (shop == null || frame == null) return frame;
            string title = ShopTitle(shop);
            bool combineCaption = frame.Caption != null && frame.Caption != title;
            string caption = combineCaption ? title + " · " + frame.Caption : title;
            object detail = (object)frame.CaptionTemplate ?? frame.Caption;
            FormattableString captionTemplate = combineCaption ? (FormattableString)$"{title} · {detail}" : null;
            var (prop, light) = frame.Background switch
            {
                "blackout" => (frame.Prop, EventCgLighting.Blackout),
                "blackout_light" => (EventCgProp.EmergencyLamp, EventCgLighting.Emergency),
                "blackout_candle" => (EventCgProp.Candle, EventCgLighting.Candle),
                "blackout_fire" => (EventCgProp.BurntCarton, EventCgLighting.Blackout),
                "blackout_wait" => (frame.Prop, EventCgLighting.Evening),
                "event_shop_leak" => (EventCgProp.LeakBucket, EventCgLighting.Rain),
                "event_online_review" or "event_phone_message" when frame.Prop == EventCgProp.None => (EventCgProp.MessagePhone, frame.Lighting),
                _ => (frame.Prop, frame.Lighting)
            };
            string background = shop.RetailKind switch
            {
                "computer" => frame.Background,
                PetShopCatalog.ShopKind => "event_shop_pet",
                "clothing" => "event_shop_clothing",
                "models" => "event_shop_models",
                "secondhand" => "event_shop_secondhand",
                "restaurant" => "event_shop_restaurant",
                _ => "event_paperwork"
            };
            // Computer-shop outage and leak already have dedicated painted states.
            if (background == frame.Background) (prop, light) = (frame.Prop, frame.Lighting);
            return new EventCgFrame(background, prop, frame.PersonId, caption, frame.Seated, light, captionTemplate);
        }

        private static EventDef EventScene(EventDef template, string body, params EventChoice[] choices) =>
            new EventDef { Id = template.Id, Title = template.Title, Group = template.Group,
                Body = body, Choices = choices.ToList() };

        private static EventChoice WithAppointmentCaption(EventChoice choice, object label, long start, string unavailable)
        {
            choice.TextTemplate = start >= 0 ? (FormattableString)$"{label} · {new GameTimestamp(start)}"
                : (FormattableString)$"{label} · {unavailable}";
            return choice;
        }

        internal OwnedShop InspectionShop() => CurrentShop?.Rented == true ? CurrentShop : MyShops.FirstOrDefault();

        private bool HasPurchaseReceipt(OwnedShop shop) => Flags.Contains("inspection:receipts:" + shop.Place.Id)
            || Ledger.Entries.Any(entry => entry.ShopId == shop.Place.Id && entry.Attribution?.TransactionKind == "采购");

        private EventDef BindInspection(EventDef template)
        {
            var shop = InspectionShop();
            if (shop?.Rented != true) return null;
            bool equipment = IsSpecialBusiness(shop) ? SpecialFitGap(shop) == null : !shop.Sim.NotFitted;
            bool receipts = shop.Sim.Stock.IsEmpty || HasPurchaseReceipt(shop);
            FormattableString checks = $"开业设施：{(equipment ? "齐全" : "未齐")} · 进货记录：{(receipts ? "可核验" : "待补")}";
            if (equipment && receipts)
            {
                FormattableString approved = $"{ShopTitle(shop)}\n{checks}。本次检查通过。";
                var pass = ShopIllustratedEvent(template, shop, approved.ToString(),
                    new EventCgFrame("inspection", EventCgProp.Passed, caption: ShopTitle(shop)),
                    ChooseCg("确认检查结果", s => { shop.Sim.AdjustShopReputation(1); return VisualResult("检查通过，门店口碑 +1。", "inspection", EventCgProp.Passed, caption: "口碑 +1"); }));
                pass.BodyTemplate = approved;
                return pass;
            }

            const int charmThreshold = EventScript.CharmThreshold;
            double Chance(GameSession s) => EventScript.ProgressiveChance(.35, (s.EffectiveCharm, charmThreshold, .01));
            var remediation = Money.FromYuan(300);
            FormattableString ScheduleInspection(GameSession session, int days)
            {
                int due = session.Clock.Today.TotalDays + days;
                session._inspectionFollowups[shop.Place.Id] = due;
                return $"请在 {new GameDate(due)} 前备齐开业设施和采购记录，届时复查。";
            }
            FormattableString body = $"{ShopTitle(shop)}\n{checks}。你可以付费整改，或争取 7 天整改宽限。";
            string charmHint = EventScript.AttributeHint(("魅力", EffectiveCharm));
            var inspection = ShopIllustratedEvent(template, shop, body.ToString(),
                new EventCgFrame("inspection", EventCgProp.Notice, caption: ShopTitle(shop)),
                ChooseCg("现场整改 · ¥300", s =>
                {
                    s.Ledger.ForceDebit(s.Clock.Today, "整改", remediation, ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id));
                    s.Flags.Add("inspection:receipts:" + shop.Place.Id);
                    if (!equipment) return FormattedVisualResult($"消防和单据现场处理完毕。开业设施仍需补齐。{ScheduleInspection(s, 3)}",
                        "inspection", EventCgProp.Notice, caption: "已付 ¥300 · 3 天后复查");
                    shop.Sim.AdjustShopReputation(1);
                    return VisualResult("已补办并通过检查，门店口碑 +1。", "inspection", EventCgProp.Passed, caption: "已付 ¥300 · 口碑 +1");
                }, s => s.Ledger.CanAfford(remediation), "现金不足"),
                ChooseCg("争取 7 天宽限 · " + charmHint, s =>
                {
                    if (s.Random.Chance(Chance(s))) return FormattedVisualResult(ScheduleInspection(s, 7),
                        "inspection", EventCgProp.Calendar, caption: "争取到 7 天宽限");
                    s.Ledger.ForceDebit(s.Clock.Today, "罚款", Money.FromYuan(500), ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id));
                    shop.Sim.AdjustShopReputation(-2);
                    return VisualResult("未争取到宽限，罚款 ¥500，门店口碑 −2。", "inspection", EventCgProp.Fine, caption: "罚款 ¥500 · 口碑 −2");
                }));
            inspection.BodyTemplate = body;
            inspection.Choices[1].TextTemplate = $"争取 7 天宽限 · 魅力判定（{EffectiveCharm:0.#}）";
            return inspection;
        }

        private readonly Dictionary<string, int> _inspectionFollowups = new Dictionary<string, int>();

        private EventDef BindStockDiscrepancy(EventDef template)
        {
            var shop = DiscrepancyShop();
            if (shop == null) return null;
            var products = EventShelfProducts(shop).ToArray();
            if (products.Length == 0) return null;
            var product = products[Random.Next(0, products.Length)];
            string kind = shop.RetailKind;
            int missing = Random.Next(1, Math.Min(3, product.Count) + 1);
            bool countingError = Random.Chance(.3);
            EventCgResult Investigate(GameSession session, bool camera, bool report)
            {
                if (session.ShopAt(shop.Place.Id) != shop || shop.RetailKind != kind)
                    return VisualResult("门店状态已变化，本次未扣货。", "thief");
                FormattableString result = null;
                const string noStock = "该商品已不在库存，本次无需再扣。";
                EventCgProp prop;
                if (report && countingError)
                {
                    result = $"{ShopTitle(shop)} · {product.Name} ×{missing} 是盘点差错，实际库存完整。";
                    prop = EventCgProp.Passed;
                }
                else if (report && session.Random.Chance(camera ? .8 : .35))
                {
                    result = $"{ShopTitle(shop)} · 找回了{product.Name} ×{missing}，库存已核对。";
                    prop = camera ? EventCgProp.Camera : EventCgProp.Boxes;
                }
                else
                {
                    int available = product.Part is PartDef part ? shop.Sim.Stock.Count(part) : shop.Sim.Stock.GoodsCount(product.Id);
                    int loss = Math.Min(available, missing);
                    bool deducted = loss > 0 && RemoveEventProduct(shop, product, loss);
                    if (deducted) result = $"{ShopTitle(shop)} · {product.Name} ×{loss} 已登记损耗。";
                    prop = deducted ? EventCgProp.Fine : EventCgProp.None;
                }
                if (camera) session.EventRest(15);
                return result == null ? VisualResult(noStock, "thief", prop, caption: product.Name)
                    : FormattedVisualResult(result, "thief", prop, caption: product.Name);
            }
            FormattableString body = $"{ShopTitle(shop)}盘点发现{product.Name}少了 {missing} 件。可能是记错，也可能真的丢了。";
            FormattableString caption = $"{product.Name} · 少 {missing} 件";
            var scene = ShopIllustratedEvent(template, shop, body.ToString(),
                new EventCgFrame("thief", caption: caption.ToString(), captionTemplate: caption),
                ChooseCg("复盘并核查", s => Investigate(s, false, true)),
                ChooseCg("查看监控，找到线索就报警 · 15 分钟", s => Investigate(s, true, true),
                    _ => shop.Upgrades.Contains(ShopUpgrades.Cctv), "需要安装监控"),
                ChooseCg("直接登记损耗", s => Investigate(s, false, false)));
            scene.BodyTemplate = body;
            return scene;
        }

        [Serializable]
        public sealed class EventStock
        {
            public string Id;
            public int Count, ExpiryDay;
            public bool Chilled;
            public PartDef Part => PartCatalog.Exists(Id) ? PartCatalog.Get(Id) : null;
            public string Name => Part?.Name ?? Gifts.Get(Id)?.Name ?? Id;
            public EventStock Copy() => (EventStock)MemberwiseClone();
        }

        private IEnumerable<EventStock> EventShelfProducts(OwnedShop shop)
        {
            if (shop.RetailKind == "computer")
                foreach (var line in PartCatalog.Categories.SelectMany(category => shop.Sim.ShelfFillOf(category).Parts))
                    yield return new EventStock { Id = line.Part.Id, Count = line.Count, ExpiryDay = -1 };
            foreach (var line in shop.Sim.GoodsOnShelves().Where(item => RetailShopTypes.Sells(shop.RetailKind, item.Key)))
                yield return new EventStock { Id = line.Key, Count = line.Value,
                    ExpiryDay = shop.Sim.Stock.GoodsExpiry(line.Key), Chilled = shop.Sim.Stock.GoodsChilled(line.Key) };
        }

        private static bool RemoveEventProduct(OwnedShop shop, EventStock product, int count) => product.Part is PartDef part
            ? shop.Sim.Stock.TryRemove(part, count) : shop.Sim.Stock.TryRemoveGoods(product.Id, count);

        private static void RestoreEventProduct(OwnedShop shop, EventStock product, int count)
        {
            if (product.Part is PartDef part) shop.Sim.Stock.ForceAdd(part, count);
            else shop.Sim.Stock.ForceAddGoods(product.Id, count, product.ExpiryDay, product.Chilled);
        }

        private static Money EventPrice(OwnedShop shop, EventStock product) => product.Part is PartDef part
            ? shop.Sim.PriceOf(part) : shop.Sim.GoodsPriceOf(product.Id);

        private IEnumerable<OwnedShop> EventRetailShops() => MyShops.Where(shop => IsCompetingRetailShop(shop))
            .OrderBy(shop => shop == CurrentShop ? 0 : 1).ThenBy(shop => shop.Place.Id, StringComparer.Ordinal);

        internal OwnedShop DiscrepancyShop() => EventRetailShops().FirstOrDefault(shop => EventShelfProducts(shop).Any());
        internal OwnedShop ReferralShop() => EventRetailShops().FirstOrDefault(shop =>
            shop.Sim.Reputation >= 3 && !_eventReferrals.Any(visit => visit.ShopId == shop.Place.Id) && EventShelfProducts(shop).Any());

        [Serializable]
        public sealed class EventReferral
        {
            public string ShopId, RetailKind;
            public EventStock Product;
            public string FriendId, FanGroup, SourceActivityId;
            public bool FriendReturn, RepairVisit;
            public int Remaining, Reserved;
            public long BudgetCents, Earliest, Expires;
            public EventReferral Copy()
            {
                var copy = (EventReferral)MemberwiseClone();
                copy.Product = Product.Copy();
                return copy;
            }
        }

        private readonly List<EventReferral> _eventReferrals = new List<EventReferral>();

        [Serializable]
        public sealed class FlyerCampaign
        {
            public string ShopId, RetailKind;
            public int StartDay, Remaining;
            public long NextVisit;
            public bool HasPromoter;
            public FlyerCampaign Copy() => (FlyerCampaign)MemberwiseClone();
        }

        private const int FlyerCampaignDays = 2;
        private readonly List<FlyerCampaign> _flyerCampaigns = new List<FlyerCampaign>();

        public IEnumerable<Place> FlyerPromoterShops()
        {
            if (IsGameOver) yield break;
            var now = Clock.Now;
            foreach (var campaign in _flyerCampaigns)
            {
                // The promoter can start on the booking day. Referred customers start the next day.
                if (!campaign.HasPromoter || now.Date.TotalDays < campaign.StartDay - 1
                    || now.Date.TotalDays >= campaign.StartDay + FlyerCampaignDays) continue;
                var shop = ShopAt(campaign.ShopId);
                if (shop != null && shop.RetailKind == campaign.RetailKind && shop.Sim.InHours(now))
                    yield return shop.Place;
            }
        }

        internal OwnedShop FlyerShop() => MyShops.Where(shop => RetailShopTypes.All.Contains(shop.RetailKind)
                && !IsDedicatedVenue(shop.Place) && !_flyerCampaigns.Any(campaign => campaign.ShopId == shop.Place.Id))
            .OrderBy(shop => shop.Place == (CurrentPlace ?? NearbyPlace) ? 0 : 1).FirstOrDefault();

        private EventDef BindFlyers(EventDef template)
        {
            var shop = FlyerShop();
            if (shop == null) return null;
            var fee = Money.FromYuan(200);
            string kind = shop.RetailKind;
            return FormattedShopEventScene(template, shop, $"有人愿意在{ShopTitle(shop)}门口发传单。今天起按营业时段派发，明天起两天内预计有 2–4 位顾客来店。",
                ChooseFormatted($"发传单 · {fee}", s =>
                {
                    if (s.ShopAt(shop.Place.Id) != shop || shop.RetailKind != kind
                        || !s.Ledger.TryDebit(s.Clock.Today, "推广", fee, "发传单 · " + ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id)))
                        return "推广未安排。";
                    s._flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = kind,
                        StartDay = s.Clock.Today.TotalDays + 1, Remaining = s.Random.Next(2, 5), HasPromoter = true });
                    return PresentText(s.NoticeRenderer, (FormattableString)$"已安排人员在{ShopTitle(shop)}门口发传单，顾客明天起陆续到店。");
                }, s => s.Ledger.CanAfford(fee), "现金不足"),
                Choose("不用", _ => ""));
        }

        internal bool CanOfferColdEvent => NearbyHospital() != null && (Player.Energy < 45 || Player.SleepDebt > 2 || Player.Health < 85);

        private EventDef BindCold(EventDef template, int? district)
        {
            var hospital = district.HasValue
                ? NearestLocalEventDestination(district.Value, place => place.Business == HospitalBusiness) : NearbyHospital();
            var medicine = Money.FromYuan(20);
            var choices = new List<EventChoice>();
            if (hospital != null)
            {
                FormattableString visit = $"前往{hospital.Name} · 到院看诊付 {OutpatientFee}";
                var choice = Choose(visit.ToString(), s =>
                {
                    s.BeginOutpatientVisit(hospital);
                    return null;
                });
                choice.TextTemplate = visit;
                choices.Add(choice);
            }
            FormattableString purchase = $"买感冒药 · {medicine}";
            var medication = Choose(purchase.ToString(), s =>
            {
                if (!s.Ledger.TryDebit(s.Clock.Today, "医疗", medicine, "感冒药")) return "现金不足。";
                s.Player.Health -= IllnessMedicineHealthLoss;
                s.Player.Energy -= 5;
                s._fluIllUntil = Math.Min(s._fluIllUntil, s.Clock.Now.TotalMinutes + 1440);
                return "吃药后症状缓和，身体仍然虚弱。健康 −5，精力 −5。";
            }, s => s.Ledger.CanAfford(medicine), "现金不足");
            medication.TextTemplate = purchase;
            choices.Add(medication);
            choices.Add(Choose("继续手上的事", s =>
            {
                s.Player.Health = Math.Max(0, s.Player.Health - 10);
                s.Player.Energy -= 10;
                if (s.Player.Health < HospitalHealthThreshold)
                {
                    s._pendingHospital = true;
                    s.ProcessPending();
                    return null;
                }
                return "你继续忙，头还是昏沉。健康 −10，精力 −10。";
            }));
            return EventScene(template, "你觉得头沉、嗓子疼。到医院后可付费看诊，也可以先吃药缓解症状。", choices.ToArray());
        }

        internal bool CanOfferShopIntroduction(string personId) =>
            ShopAt(CurrentPlace) != null && CitySamePlace(personId) && !Flags.Contains("event:intro:" + personId)
            && (personId == Npcs.Landlady ? LandladyShop()?.Place == CurrentPlace : personId == Npcs.Lin || !IsMet(personId));

        private string LearnEventHome(string personId)
        {
            var person = CityPersonState(personId);
            if (person == null || !City.HasPlace(person.HomePlaceId)) return "";
            person.KnownTopics = (person.KnownTopics ?? Array.Empty<string>()).Append("life").Distinct().ToArray();
            RememberSocial(personId, "对方告诉了你住址：" + person.Address);
            return person.Address;
        }

        private EventDef BindShopIntroduction(EventDef template, string personId, int? district = null)
        {
            var shop = ShopAt(CurrentPlace) ?? InspectionShop();
            if (shop == null) return null;
            void Mark() => Flags.Add("event:intro:" + personId);
            if (personId == Npcs.Zhang)
            {
                return FormattedShopEventScene(template, shop, $"张绍文走进{ShopTitle(shop)}，问你开店这几天还顺利吗？",
                    ChooseConversation("坐下聊聊 · 15 分钟", personId,
                        _ => "刚开店的时候，有人肯坐下说说话就挺难得的。你忙你的，我不着急。对了，留个电话吧，哪天有空也来我家坐坐。", s =>
                    {
                        Mark();
                        s.Meet(personId, 22);
                        s.EventRest(15);
                        string address = s.LearnEventHome(personId);
                        if (address.Length == 0) return "你和张绍文互留了联系方式。";
                        s.Flags.Add("home-invitation:" + personId);
                        return PresentText(s.NoticeRenderer, (FormattableString)$"张绍文和你互留了号码，说有空可以去他家坐坐。住址已存到人物资料：{address}。");
                    }),
                    ChooseConversation("聊聊店里的生意", personId,
                        _ => "我路过几次，都看见你在忙。刚开始客人不多也正常。熟客多来几趟，慢慢就知道哪儿找你了。",
                        s => { Mark(); s.Meet(personId, 16); return "你们互留了号码。"; }),
                    ChooseConversation("先打个照面", personId, _ => "你好，我是张绍文。你先忙，改天我再过来坐坐。",
                        s => { Mark(); s.AddRelation(personId, Math.Max(0, 8 - s.Relation(personId))); return null; }));
            }
            if (personId == Npcs.Lin)
            {
                string Reconnect(GameSession s)
                {
                    Mark();
                    s.Meet(personId, 20);
                    string address = s.LearnEventHome(personId);
                    return address.Length == 0 ? "你存下了林远航的号码。"
                        : PresentText(s.NoticeRenderer, (FormattableString)$"你存下了林远航的号码。他说自己住在{address}，住址已记到人物资料。");
                }
                var choices = new List<EventChoice>();
                if (EventActivityIsLocal("dinner", district))
                    choices.Add(Choose("约顿饭", s => Reconnect(s) + "\n" + s.ScheduleLegacyCityMeeting(personId, "dinner", "legacy-lin-reunion:" + s.Clock.Today.TotalDays)));
                choices.Add(ChooseConversation("在店里聊会儿", personId,
                        _ => "小时候放学，你老趴在零件铺玻璃上看。我隔天还看见你的鼻印。现在倒好，我能推门进来。哎，你别光站着，老板也得坐啊。",
                        Reconnect));
                return FormattedShopEventScene(template, shop, $"发小林远航听说{ShopTitle(shop)}开张了，特意过来看看。", choices.ToArray());
            }

            shop = LandladyShop();
            if (shop == null) return null;
            string[] SupplySources(GameSession s) => s.EmployeePurchaseCatalog().Where(o => shop.RetailKind == "computer"
                ? o.Kind == PurchaseGoodsKind.Part : o.Kind == PurchaseGoodsKind.Gift && RetailShopTypes.Sells(shop.RetailKind, o.Id))
                .Select(o => o.Source.Name).Distinct().Take(2).ToArray();
            return FormattedShopEventScene(template, shop, $"李秀兰推开{ShopTitle(shop)}的门，伸手试了试门轴。「这门还响呢。刚接手吧，有什么没弄懂的，当面问。」",
                ChooseConversation("问下次交租日", personId, s => PresentText(s.NoticeRenderer, (FormattableString)$"下次是{new GameDate(NextShopRentDay(shop))}，这间铺子的周租是{s.RentOf(shop)}。写下来啊。到时候你忙你的，我照日子来。"), s =>
                {
                    Mark();
                    s.Meet(personId, 22);
                    return "已存下李秀兰的号码。";
                }),
                ChooseConversation("问问附近去哪儿进货", personId, s => SupplySources(s) is { Length: > 0 } sources
                    ? PresentText(s.NoticeRenderer, "你可以先去" + string.Join("、", sources) + "转一圈。问清楚起订量再下单，铺子刚开，先少拿两样。看客人真买什么，再回来补。",
                        $"你可以先去{sources}转一圈。问清楚起订量再下单，铺子刚开，先少拿两样。看客人真买什么，再回来补。")
                    : "附近有些店也做批发。你告诉我想进什么货，回头我帮你留意一下。", s =>
                {
                    Mark();
                    s.Meet(personId, 16);
                    return "已存下李秀兰的号码。";
                }),
                ChooseConversation("今天忙，改天再聊", personId, _ => "行，你忙。铺子上有什么弄不明白的，回头上楼问我。",
                    _ => { Mark(); return null; }));
        }

        private int NextShopRentDay(OwnedShop shop)
        {
            int today = Clock.Today.TotalDays, signed = shop.Lease.SignedDay;
            return signed + (Math.Max(0, today - signed) / GameDate.DaysPerWeek + 1) * GameDate.DaysPerWeek;
        }

        private EventDef BindZhangVisit(EventDef template, int? district)
        {
            var shop = ShopAt(CurrentPlace) ?? InspectionShop();
            if (shop == null) return null;
            var choices = new List<EventChoice>
            {
                ChooseConversation("就在店里坐会儿 · 15 分钟", Npcs.Zhang,
                    _ => "我想在你这儿坐会儿。今天讲了四遍同一道题，最后一排还问我第几页。好了，不讲那题了，你今天卖出什么了？", s =>
                {
                    s.EventRest(15);
                    s.AddRelation(Npcs.Zhang, 2);
                    return "交情 +2。";
                })
            };
            if (EventActivityIsLocal("dinner", district))
                choices.Add(Choose("约到家常馆吃饭", s => s.ScheduleLegacyCityMeeting(Npcs.Zhang, "dinner", "legacy-zhang-chat:" + s.Clock.Today.TotalDays)));
            if (EventActivityIsLocal("market", district))
                choices.Add(Choose("约去市场逛逛", s => s.ScheduleLegacyCityMeeting(Npcs.Zhang, "market", "legacy-zhang-market:" + s.Clock.Today.TotalDays)));
            choices.Add(ChooseConversation("今天忙，改天再聊", Npcs.Zhang, _ => "行，那我先回去了。下回路过再进来。", _ => null));
            return FormattedShopEventScene(template, shop, $"张绍文从{ShopTitle(shop)}门口探了下头，手里还夹着一摞作业。「打烊了没？借我坐十几分钟。」", choices.ToArray());
        }

        private static string RentEventKey(OwnedShop shop) => $"event:rent:{shop.Place.Id}:{shop.Lease.SignedDay}";

        private IEnumerable<OwnedShop> LandladyShops() => MyShops.Where(shop => shop.Lease != null && !shop.OwnsProperty
                && DistrictTierOf(shop.Place) == 0 && shop.Lease.Rent.IsPositive)
            .OrderBy(shop => shop.Place == CurrentPlace ? 0 : 1);

        private OwnedShop LandladyShop() => LandladyShops().FirstOrDefault();

        internal OwnedShop RentNegotiationShop() => LandladyShops().FirstOrDefault(shop => !Flags.Contains(RentEventKey(shop))
            && !_cityActivities.Any(a => a.Active && a.SourceId?.StartsWith($"legacy-rent-talk:{shop.Place.Id}:{shop.Lease.SignedDay}:", StringComparison.Ordinal) == true));

        private EventDef BindRentNegotiation(EventDef template, OwnedShop shop, bool canSchedule, int? district = null)
        {
            if (shop?.Lease == null) return null;
            var lease = shop.Lease;
            Money before = RentOf(shop);
            Money proposed = before.Scale(1.1);
            double Chance(GameSession s) => EventScript.ProgressiveChance(.30,
                (s.EffectiveCharm, EventScript.CharmThreshold, .01),
                (s.Relation(Npcs.Landlady), EventScript.RelationThreshold, .004));
            string Resolve(GameSession s, bool negotiate)
            {
                if (s.ShopAt(shop.Place.Id) != shop || shop.Lease != lease || shop.OwnsProperty || !s.Flags.Add(RentEventKey(shop)))
                    return "这份租约已经处理或变更。";
                if (negotiate && s.Random.Chance(Chance(s)))
                {
                    s.AddRelation(Npcs.Landlady, 2);
                    return "李秀兰同意维持原周租。交情 +2。";
                }
                lease.Rent = lease.Rent.Scale(1.1);
                s.AddRelation(Npcs.Landlady, negotiate ? -3 : 1);
                return PresentText(s.NoticeRenderer, (FormattableString)$"{ShopTitle(shop)}从{new GameDate(s.NextShopRentDay(shop))}起按新周租 {s.RentOf(shop)}缴费。");
            }
            var choices = new List<EventChoice>();
            if (canSchedule && EventActivityIsLocal("dinner", district))
                choices.Add(Choose("约饭，当面再谈", s => s.ScheduleLegacyCityMeeting(Npcs.Landlady, "dinner",
                    $"legacy-rent-talk:{shop.Place.Id}:{lease.SignedDay}:{s.Clock.Today.TotalDays}")));
            choices.Add(ChooseFormatted($"协商租金 · 判定因素（魅力 {EffectiveCharm:0.#}、与房东的交情 {Relation(Npcs.Landlady):0.#}）",
                s => Resolve(s, true)));
            choices.Add(Choose("接受新周租", s => Resolve(s, false)));
            FormattableString body = $"李秀兰想调整{ShopTitle(shop)}的租金。\n现周租 {before}，拟调整为 {proposed}，从{new GameDate(NextShopRentDay(shop))}起缴。";
            var rent = canSchedule
                ? ShopEventScene(template, shop, body.ToString(), choices.ToArray())
                : IllustratedEvent(template, body.ToString(), new EventCgFrame(Clock.Now.Hour >= 18 ? "event_restaurant_evening" : "friend_meal",
                    EventCgProp.Calendar, Npcs.Landlady, ShopTitle(shop), seated: true), choices.ToArray());
            rent.BodyTemplate = body;
            return rent;
        }

        private void CheckRentDinner()
        {
            if (PendingEvent != null || _sleeping || IsWorking || CityActivityExclusive || IsGameOver) return;
            var dinner = _cityActivities.FirstOrDefault(a => a.State == CityActivityPhase.Completed &&
                a.SourceId?.StartsWith("legacy-rent-talk:", StringComparison.Ordinal) == true
                && !Flags.Contains("rent-dinner:" + a.Id));
            if (dinner == null) return;
            Flags.Add("rent-dinner:" + dinner.Id);
            var key = dinner.SourceId.Split(':');
            if (key.Length != 4 || !int.TryParse(key[2], out int signedDay)) return;
            var shop = ShopAt(key[1]);
            if (shop?.Lease == null || shop.Lease.SignedDay != signedDay || shop.OwnsProperty || Flags.Contains(RentEventKey(shop))) return;
            var followup = BindRentNegotiation(new EventDef { Id = "rent-dinner-result", Title = "饭后谈周租" }, shop, false);
            Raise(followup, Clock.Today);
        }

        private EventDef BindReferral(EventDef template)
        {
            var shop = ReferralShop();
            if (shop == null) return null;
            var product = EventShelfProducts(shop).OrderByDescending(item => item.Count).First();
            int visitors = Random.Next(2, 4);
            Money budget = EventPrice(shop, product).Scale(Random.Range(.95, 1.20));
            EventCgResult Visit(GameSession session, bool reserve)
            {
                int reserved = reserve && RemoveEventProduct(shop, product, visitors) ? visitors : 0;
                if (reserve && reserved == 0)
                    return VisualResult("这款货已经不足，请等熟客下次介绍。", "regulars", EventCgProp.Notice, Npcs.Zhang);
                session._eventReferrals.Add(new EventReferral { ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                    Product = product, Remaining = visitors, Reserved = reserved, BudgetCents = budget.Cents,
                    Earliest = Clock.Now.TotalMinutes + 45, Expires = Clock.Now.TotalMinutes + 2 * 1440 });
                if (reserved > 0)
                    return FormattedVisualResult($"张绍文会带 {visitors} 人在未来两天营业时到{ShopTitle(shop)}。已从可售库存留出{product.Name} ×{reserved}。",
                        $"已留货 · {product.Name} ×{reserved}", "regulars", EventCgProp.Boxes, Npcs.Zhang);
                return FormattedVisualResult($"张绍文会带 {visitors} 人在未来两天营业时到{ShopTitle(shop)}。他们会按现货和价格挑选。",
                    $"预计到访 · {visitors} 人", "regulars", EventCgProp.Calendar, Npcs.Zhang);
            }
            bool familiar = Relation(Npcs.Zhang) >= 35;
            FormattableString intro = familiar
                ? (FormattableString)$"张绍文想带 {visitors} 位朋友到{ShopTitle(shop)}看看。他们想看{product.Name}，每人预算约 {budget}。"
                : $"张绍文想带 {visitors} 位朋友到{ShopTitle(shop)}看看。你可以先留出一款货让他们看。";
            var scene = ShopIllustratedEvent(template, shop, intro.ToString(),
                new EventCgFrame("regulars", personId: Npcs.Zhang, caption: ShopTitle(shop)),
                ChooseFormattedCg($"留货 · {product.Name} ×{visitors}", s => Visit(s, true),
                    _ => product.Count >= visitors && product.ExpiryDay < 0, "陈列数量不足或该商品需要保鲜"),
                ChooseCg("欢迎来看看", s => Visit(s, false)),
                ChooseCg("这两天不方便", _ => VisualResult("张绍文说下次再带朋友来。", "regulars", personId: Npcs.Zhang, caption: "本次未安排到访")));
            scene.BodyTemplate = intro;
            return scene;
        }

        private void ShowReferralVisit(OwnedShop shop, ShopCustomer customer)
        {
            if (!customer.StoryReferral || CurrentPlace != shop.Place) return;
            bool zhangPresent = CitySamePlace(Npcs.Zhang);
            string personId = zhangPresent ? Npcs.Zhang : customer.PersonId;
            string background = zhangPresent || string.IsNullOrEmpty(customer.PersonId) ? "regulars_visit" : "regulars";
            SayEventCg($"{ShopTitle(shop)} · 熟客介绍的客人已进店。", new EventCgFrame(background, personId: personId), shop);
        }

        private void ShowReferralOutcome(OwnedShop shop, ShopCustomer customer, bool paid)
        {
            if (!string.IsNullOrEmpty(customer.ReferredBy)) { FinishFriendVisit(shop, customer, paid); return; }
            if (!customer.StoryReferral) return;
            string name = new EventStock { Id = customer.ReferralProductId }.Name;
            string outcome = paid ? $"熟客介绍成交 · {name} ×1 · 实收 {customer.Spend}"
                : customer.ReferralStockReturned ? $"客人未成交 · {name} ×1 已退回库存" : $"客人未成交 · {name}";
            var prop = paid ? EventCgProp.Banknotes : customer.ReferralStockReturned ? EventCgProp.Boxes : EventCgProp.None;
            string personId = CurrentPlace == shop.Place && CityCustomerIsInside(customer, shop.Place.Id) ? customer.PersonId : null;
            SayEventCg($"{ShopTitle(shop)} · {outcome}", new EventCgFrame("regulars", prop, personId), shop);
        }

        private const int StudentOrderQuantity = 5;

        private sealed class StudentOrderLine
        {
            public string Group, Name;
            public EventStock Stock;
            public UsedItem Used;
            public int Recipe = -1;
            public int Count;
            public Money Price, Cost;
            public (string Group, int UsedId) Key => (Group, Used?.Id ?? 0);
        }

        private IEnumerable<StudentOrderLine> StudentOrderStock(OwnedShop shop)
        {
            if (IsSpecialBusiness(shop))
            {
                if (!SpecialOpen(shop, Clock.Now)) yield break;
                var state = SpecialBusiness(shop.Place.Id);
                if (shop.RetailKind == "secondhand")
                {
                    var listed = shop.Sim.ShelfFillOf(ShelfKinds.Get("secondhand")).Resale.Select(offer => offer.Id).ToHashSet();
                    foreach (var item in state.Used.Where(item => item.Product != ArtifactProduct && listed.Contains(item.Id)))
                        yield return new StudentOrderLine { Group = "used", Name = "二手旧物组合", Used = item,
                            Count = 1, Price = Money.FromYuan(item.Price), Cost = Money.FromYuan(item.Cost) };
                    yield break;
                }

                int ricePortions = (int)Math.Floor((KitchenRice(shop) + 1e-9) / .25);
                for (int recipe = 0; recipe < RecipeNames.Length; recipe++)
                {
                    if ((state.RecipeMask & (1 << recipe)) == 0) continue;
                    string ingredient = RecipeIngredients[recipe];
                    int portions = Math.Min(ricePortions, KitchenIngredientCount(shop, ingredient));
                    if (portions < 1) continue;
                    yield return new StudentOrderLine { Group = "recipe:" + recipe, Name = RecipeNames[recipe], Recipe = recipe,
                        Count = portions, Price = Money.FromYuan((long)Math.Round(RecipePrices[recipe] * state.MenuMarkup)),
                        Cost = Gifts.Get("produce:" + ingredient).WholesalePrice + Gifts.Get("produce:rice").WholesalePrice.Scale(.5) };
                }
                yield break;
            }

            if (!shop.Sim.IsOpen || (shop.Place.Business ?? "").StartsWith("venue_", StringComparison.Ordinal)) yield break;
            foreach (var stock in EventShelfProducts(shop).GroupBy(stock => stock.Id)
                .Select(group => group.OrderByDescending(stock => stock.Count).First()))
                yield return new StudentOrderLine { Group = stock.Id, Name = stock.Name, Stock = stock, Count = stock.Count,
                    Price = EventPrice(shop, stock) };
        }

        private EventDef BindStudentOrder(EventDef template)
        {
            var shop = RetailStoryTarget("students");
            if (shop == null) return null;
            string kind = shop.RetailKind;
            var lines = StudentOrderStock(shop).OrderBy(item => item.Price.Cents).ToArray();

            (StudentOrderLine Item, int Count)[] Pack(IEnumerable<StudentOrderLine> stock, Money? limit = null)
            {
                var packed = new List<(StudentOrderLine, int)>();
                int remaining = StudentOrderQuantity;
                Money available = limit ?? Money.Zero;
                foreach (var item in stock)
                {
                    int count = Math.Min(remaining, item.Count);
                    if (limit.HasValue && item.Price.IsPositive) count = (int)Math.Min(count, available.Cents / item.Price.Cents);
                    if (count <= 0) continue;
                    packed.Add((item, count));
                    available -= item.Price * count;
                    remaining -= count;
                    if (remaining == 0) break;
                }
                return packed.ToArray();
            }

            Money Total((StudentOrderLine Item, int Count)[] packed) =>
                Money.FromCents(packed.Sum(line => line.Item.Price.Cents * line.Count));
            Money Cost((StudentOrderLine Item, int Count)[] packed) =>
                Money.FromCents(packed.Sum(line => (line.Item.Stock == null ? line.Item.Cost
                    : EstimatedEventUnitCost(shop, line.Item.Stock)).Cents * line.Count));
            EventCgResult Sell((StudentOrderLine Item, int Count)[] packed, Money total, bool discounted = false)
            {
                if (packed.Length == 0 || ShopAt(shop.Place.Id) != shop || shop.RetailKind != kind)
                    return VisualResult("店铺或库存状态已变化，本次未成交。", "students", EventCgProp.Notice);
                var available = StudentOrderStock(shop).ToDictionary(line => line.Key);
                if (packed.Any(line => !available.TryGetValue(line.Item.Key, out var current) || current.Count < line.Count))
                    return VisualResult("店铺或库存状态已变化，本次未成交。", "students", EventCgProp.Notice);

                int count = packed.Sum(line => line.Count);
                string name = packed[0].Item.Name;
                if (kind == "secondhand")
                {
                    var state = SpecialBusiness(shop.Place.Id);
                    long retailCents = Total(packed).Cents, runningCents = 0, allocated = 0;
                    foreach (var line in packed)
                    {
                        runningCents += line.Item.Price.Cents;
                        long subtotal = total.Yuan * runningCents / retailCents;
                        RecordUsedSale(state, available[line.Item.Key].Used, Money.FromYuan(subtotal - allocated));
                        allocated = subtotal;
                    }
                }
                else if (kind == "restaurant")
                {
                    for (int i = 0; i < count; i++) ConsumeRecipe(shop, packed[0].Item.Recipe);
                    var state = SpecialBusiness(shop.Place.Id);
                    state.Paid++;
                    state.Revenue += total.Yuan;
                }
                else
                {
                    foreach (var line in packed) RemoveEventProduct(shop, line.Item.Stock, line.Count);
                }
                shop.Sim.RecordBulkSale(name, count, total);
                if (discounted) shop.Sim.AdjustShopAwareness(1);
                FormattableString copy = discounted
                    ? (FormattableString)$"{ShopTitle(shop)} · 售出{name} ×{count}，实收 {total}。团购折扣额外带来门店人气 +1。"
                    : $"{ShopTitle(shop)} · 售出{name} ×{count}，实收 {total}。";
                return FormattedVisualResult(copy, $"{name} ×{count} · 实收 {total}", "students",
                    kind == "restaurant" ? EventCgProp.Takeout : discounted ? EventCgProp.Sale : EventCgProp.Boxes);
            }

            var groups = lines.GroupBy(item => item.Group).Where(group => group.Sum(item => item.Count) >= StudentOrderQuantity).ToArray();
            var requested = groups.OrderBy(group => group.Key == "ram0" ? 0 : 1).FirstOrDefault();
            if (requested == null) return null;
            var full = Pack(requested);
            Money budget = Total(full).Scale(.95);
            if (kind == "secondhand" || kind == "restaurant") budget = Money.FromYuan(budget.Yuan);
            var partial = Pack(requested, budget);
            Money partialTotal = Total(partial);
            int partialCount = partial.Sum(line => line.Count);
            var choices = new List<EventChoice>
            {
                ChooseFormattedCg($"整单九五折 · 实收 {budget} · 估算毛利 {budget - Cost(full)}",
                    _ => Sell(full, budget, true)),
                ChooseFormattedCg($"现价卖 {partialCount} 件 · 实收 {partialTotal} · 估算毛利 {partialTotal - Cost(partial)}",
                    _ => Sell(partial, partialTotal), _ => partialCount > 0, "预算不足"),
            };
            var requestedPart = requested.First().Stock?.Part;
            var alternative = groups.Where(group => group.Key != requested.Key &&
                    (requestedPart == null || group.First().Stock?.Part?.Category == requestedPart.Category))
                .Select(group => Pack(group, budget)).Where(pack => pack.Sum(line => line.Count) == StudentOrderQuantity)
                .OrderByDescending(pack => Total(pack).Cents).FirstOrDefault();
            if (alternative != null)
            {
                var total = Total(alternative);
                choices.Add(ChooseFormattedCg($"推荐{alternative[0].Item.Name} ×5 · 实收 {total} · 估算毛利 {total - Cost(alternative)}",
                    _ => Sell(alternative, total), s => s.ShopSalesBonus(shop) >= .1, "需在岗销售员且购买意愿加成至少 +10%"));
            }
            choices.Add(ChooseCg("留给零售顾客", _ => VisualResult("这批货继续留在店里。", "students", caption: "未接团购")));
            FormattableString intro = $"{ShopTitle(shop)} · 有学生想团购{requested.First().Name}，共 {StudentOrderQuantity} 份，总预算 {budget}。";
            FormattableString caption = $"团购预算 · {budget}";
            var scene = ShopIllustratedEvent(template, shop, intro.ToString(),
                new EventCgFrame("students", caption: caption.ToString(), captionTemplate: caption), choices.ToArray());
            scene.BodyTemplate = intro;
            return scene;
        }

        private Money EstimatedEventUnitCost(OwnedShop shop, EventStock item)
        {
            long units = 0, cents = 0;
            foreach (var entry in Ledger.Entries)
            {
                var a = entry.Attribution;
                if (entry.ShopId != shop.Place.Id || !entry.Amount.IsNegative || a?.ProductId != item.Id
                    || a.Quantity <= 0 || a.UnitCostCents <= 0) continue;
                units += a.Quantity;
                cents += a.Quantity * a.UnitCostCents;
            }
            if (units > 0) return Money.FromCents(cents / units);
            return item.Part is PartDef part ? Market.PriceOf(part).Scale(.84) : Gifts.Get(item.Id).WholesalePrice;
        }

        public const int WalletReturnWaitMinutes = 30;
        private string _walletDropOff, _walletOwnerId;
        private readonly List<WalletReturnRecord> _walletReturns = new List<WalletReturnRecord>();
        public IReadOnlyList<WalletReturnRecord> WalletReturns => _walletReturns;
        private int _walletWaitedMinutes;
        public Place WalletReturnStation => City.HasPlace(_walletDropOff) ? City.GetPlace(_walletDropOff) : null;
        public string WalletReturnOwnerName => CityPerson(_walletOwnerId)?.Name;
        public int WalletWaitLeft => _walletDropOff == null ? 0 : WalletReturnWaitMinutes - _walletWaitedMinutes;
        private bool AtWalletReturnStation => _walletDropOff != null && CurrentPlace?.Id == _walletDropOff && Trip == null;
        public bool WalletOwnerAtStation => AtWalletReturnStation && _walletOwnerId != null && CitySamePlace(_walletOwnerId);
        internal bool CanFindWallet => _walletDropOff == null && LocalWalletStation() != null;
        private Place LocalWalletStation() => Trip != null || CityIntent != null ? null
            : NearestLocalEventDestination(CurrentEventDistrict(), place => place.Kind == PlaceKind.Station);

        private EventDef BindWallet(EventDef template)
        {
            if (_walletDropOff != null) return null;
            var station = LocalWalletStation();
            if (station == null) return null;
            int district = EventDistrictOf(station);
            var owner = CityPeople
                .Where(person => City.HasPlace(person.HomePlaceId) && CityPerson(person.PersonId) != null
                    && EventDistrictOf(City.GetPlace(person.HomePlaceId)) == district
                    && DistrictAccessBlocker(City.GetPlace(person.HomePlaceId)) == null)
                .OrderBy(person => IsMet(person.PersonId))
                .ThenBy(person => DistanceCity(PlayerPosition, StandOf(City.GetPlace(person.HomePlaceId))))
                .Select(person => CityPerson(person.PersonId))
                .FirstOrDefault();
            bool witnessed = CityPeople.Any(person => person.PersonId != owner?.Id && person.Route == null
                && (CurrentPlace != null ? person.LocationPlaceId == CurrentPlace.Id
                    : person.LocationPlaceId == null && DistanceCity(PlayerPosition, new MapPoint(person.X, person.Y)) <= 6));
            FormattableString description = $"路边有个钱包，里面有 ¥300 和一张留有联系方式的卡片。最近的失物代收点在{station.Name}。";
            var found = IllustratedEvent(template, description.ToString(),
                new EventCgFrame("wallet"),
                Choose("送到地铁站服务台", s => s.AcceptWalletReturn(station, null)),
                Choose("联系失主，约在地铁站归还", s => s.AcceptWalletReturn(station, owner.Id),
                    _ => owner != null, "暂时找不到可联系的失主"),
                ChooseCg("留下现金", s =>
                {
                    s.EventGain(Money.FromYuan(300), "钱包里的现金");
                    if (witnessed && owner != null)
                    {
                        s.AddRelation(owner.Id, -5);
                        var fame = s.MainShop.Sim;
                        double fameBefore = fame.Reputation;
                        fame.AdjustPersonalReputation(-2);
                        string changes = $"名望 {fame.Reputation - fameBefore:+0.#;-0.#;0}";
                        if (s.InspectionShop() is OwnedShop shop)
                        {
                            double reputationBefore = shop.Sim.ShopReputation;
                            shop.Sim.AdjustShopReputation(-2);
                            changes += $" · 门店口碑 {shop.Sim.ShopReputation - reputationBefore:+0.#;-0.#;0}";
                        }
                        return VisualResult("获得 ¥300。有在场的人认出了钱包，失主得知后降低了对你的评价。\n" + changes,
                            "wallet", EventCgProp.Banknotes, caption: "获得 ¥300 · 失主得知此事");
                    }
                    return VisualResult("获得 ¥300。周围没有人认领钱包。", "wallet", EventCgProp.Banknotes, caption: "获得 ¥300");
                }));
            found.BodyTemplate = description;
            return found;
        }

        private string AcceptWalletReturn(Place station, string ownerId)
        {
            bool alreadyAtStation = CurrentPlace == station;
            if (CityDestinationTravelBlocker(station, out _, out _, allowCurrentPlace: true) is string blocker) return blocker;
            if (!alreadyAtStation && !BeginCityTravel(station.Id)) return "暂时无法前往失物代收点。";
            _walletDropOff = station.Id;
            _walletOwnerId = ownerId;
            _walletWaitedMinutes = 0;
            if (alreadyAtStation) Time.SetPaused(false);
            string recipient = ownerId == null ? "交给站务员" : "当面交给失主";
            SayFormatted($"归还钱包已加入任务 · {station.Name}。请在站内等候 {WalletReturnWaitMinutes} 分钟，再{recipient}。");
            return null;
        }

        private bool TickWalletOwner(CityPersonState person, long now)
        {
            if (!AtWalletReturnStation || person.PersonId != _walletOwnerId) return false;
            if (person.LocationPlaceId == _walletDropOff)
            {
                person.Task = CityPersonTask.Waiting;
                person.TaskLabel = "在地铁站等候领取钱包";
                return true;
            }
            var route = PlanCityRoute(person, _walletDropOff, now);
            if (route == null) return false;
            person.Route = route;
            person.LocationPlaceId = null;
            person.Task = CityPersonTask.Travelling;
            person.TaskLabel = "前往地铁站领取钱包";
            return true;
        }

        public bool HandOverWallet(bool toOwner)
        {
            if (_walletDropOff == null) return false;
            if (!AtWalletReturnStation) return Fail("请到日程标记的地铁站内交还钱包。");
            if (WalletWaitLeft > 0) return Fail($"请在站内再等 {WalletWaitLeft} 分钟。");
            if (toOwner && !WalletOwnerAtStation) return Fail("失主还没到站，可以继续等候或交给服务台。");

            var owner = toOwner ? CityPerson(_walletOwnerId) : null;
            string station = CurrentPlace.Name;
            _walletDropOff = null;
            _walletOwnerId = null;
            _walletWaitedMinutes = 0;
            _walletReturns.Add(new WalletReturnRecord { StationId = CurrentPlace.Id, OwnerId = owner?.Id, At = Clock.Now.TotalMinutes });
            if (owner == null)
            {
                ShowEventCg("钱包已交到服务台", VisualResult("站务员已登记失物，等失主来认领。",
                    "event_wallet_station", EventCgProp.Wallet, caption: station));
                return true;
            }

            double rewardChance = EventScript.ProgressiveChance(.35, (Relation(owner.Id), EventScript.RelationThreshold, .004));
            Meet(owner.Id, 10);
            AddRelation(owner.Id, 3);
            RememberSocial(owner.Id, "拾到钱包后在地铁站当面归还。");
            bool rewarded = Random.Chance(rewardChance);
            if (rewarded) EventGain(Money.FromYuan(50), owner.Name + "酬谢");
            ShowEventCg("钱包已归还", VisualResult($"{owner.Name}在{station}取回了钱包。交情增加。" + (rewarded ? "收到失主酬谢 +¥50。" : ""),
                "wallet", rewarded ? EventCgProp.Banknotes : EventCgProp.Wallet, owner.Id, rewarded ? "酬谢 ¥50" : "钱包已归还"));
            return true;
        }

        private const string ClassmateId = "res_coder";
        internal bool CanOfferClassmateDinner => CityPerson(ClassmateId) != null && City.HasPlace("life_restaurant")
            && !_cityActivities.Any(a => a.Active && a.Participants.Any(p => p.PersonId == ClassmateId) && a.DefinitionId == "dinner");

        private EventDef BindClassmateDinner(EventDef template, bool help, int? district)
        {
            var meal = CityLifeCatalog.Activity("dinner");
            bool canMeet = CanOfferClassmateDinner && meal != null
                && (!district.HasValue || LocalEventPlace(meal.VenueId, district.Value));
            if (!help && !canMeet) return null;
            string background = help ? "classmate_help" : "friend_meal";
            long DinnerAt(long earliest) => FindCityActivityStartAt(meal.Id, ClassmateId, earliest, null, out _,
                minute => minute % 1440 is >= 660 and <= 810 or >= 1020 and <= 1230);
            long start = canMeet ? DinnerAt(Clock.Now.TotalMinutes) : -1;
            canMeet &= start >= 0;
            if (!canMeet && !help) return null;
            long later = canMeet ? DinnerAt((start / 1440 + 1) * 1440) : -1;
            EventCgResult ReserveMeal(GameSession s, long when)
            {
                var booking = s.ScheduleCityActivity(meal.Id, new[] { ClassmateId }, when,
                    sourceId: template.Id + ":" + s.Clock.Today.TotalDays);
                if (booking == null) return VisualResult("时段约不上，可以在人物对话中另约。", background, personId: ClassmateId, caption: "未能约上");
                booking.HostId = ClassmateId;
                booking.HostPays = true;
                FormattableString copy = $"已加入日程 · {new GameTimestamp(when)} · {s.City.GetPlace(meal.VenueId).Name}。到场后可以选餐，这顿由陈志衡请客。";
                FormattableString caption = $"已约好 · {new GameTimestamp(when)}";
                return new EventCgResult(copy.ToString(), new EventCgFrame(background, EventCgProp.Calendar,
                    ClassmateId, caption.ToString(), captionTemplate: caption), copy);
            }
            string where = canMeet ? $"\n{City.GetPlace(meal.VenueId).Name} · {new GameTimestamp(start)} · 陈志衡请客。" : "";
            var choices = new List<EventChoice>();
            if (canMeet)
            {
                choices.Add(ChooseCg("接受饭局", s => ReserveMeal(s, start),
                    s => s.CityActivityBlocker(meal.Id, new[] { ClassmateId }, start) == null, "这个时段暂不可用"));
            }
            if (later >= 0)
            {
                var reschedule = ChooseCg($"改约 · {new GameTimestamp(later)}", s => ReserveMeal(s, later),
                    s => s.CityActivityBlocker(meal.Id, new[] { ClassmateId }, later) == null, "没有合适的备选时段");
                reschedule.TextTemplate = $"改约 · {new GameTimestamp(later)}";
                choices.Add(reschedule);
            }
            if (help)
            {
                var loanFrame = new EventCgFrame(background, EventCgProp.Envelope, ClassmateId, "无息借款已到账 · ¥5,000");
                choices.Add(ChooseCg("仅接受 ¥5,000 无息借款", s =>
                {
                    string body = s.AcceptFriendLoan(ClassmateId, 5000, 3, out var copy);
                    return new EventCgResult(body, loanFrame, copy);
                }));
                if (canMeet)
                    choices.Add(ChooseCg("接受饭局和 ¥5,000 无息借款", s => {
                        var reservation = ReserveMeal(s, start);
                        string loan = s.AcceptFriendLoan(ClassmateId, 5000, 3, out var copy);
                        return new EventCgResult(reservation.Body + "\n" + loan, loanFrame,
                            $"{(object)reservation.BodyTemplate ?? reservation.Body}\n{copy}");
                    },
                        s => s.CityActivityBlocker(meal.Id, new[] { ClassmateId }, start) == null, "这个饭局时段暂不可用"));
            }
            choices.Add(ChooseCg("这次先婉拒", _ => VisualResult("陈志衡说有空再聊。", background, personId: ClassmateId, caption: "本次未约")));
            string offer = help ? "\n他另外提出借你 ¥5,000 应急。无息，90 天到期自动扣款，可提前还。接受饭局本身不会借款。" : "";
            const string introduction = "陈志衡想和你见面聊聊近况。";
            FormattableString location = canMeet
                ? (FormattableString)$"\n{City.GetPlace(meal.VenueId).Name} · {new GameTimestamp(start)} · 陈志衡请客。"
                : null;
            var scene = IllustratedEvent(template, introduction + where + offer,
                new EventCgFrame(background, personId: ClassmateId), choices.ToArray());
            scene.BodyTemplate = $"{introduction}{location}{offer}";
            return scene;
        }

        [Serializable]
        public sealed class RelativeReceivable
        {
            public int Amount, DueDay, Repaid, LateRepaid, Defaults;
            public bool Extended, Partial;
            public RelativeReceivable Copy() => (RelativeReceivable)MemberwiseClone();
        }

        private RelativeReceivable _relativeReceivable = new RelativeReceivable();
        private int RelativeLoanRequestYuan
        {
            get
            {
                long settled = (long)_relativeReceivable.Repaid + _relativeReceivable.LateRepaid + _relativeReceivable.Defaults;
                return settled switch
                {
                    <= 0 => 800,
                    1 => 2_000,
                    2 => 5_000,
                    _ => (int)Math.Min(int.MaxValue, (settled - 2) * 10_000)
                };
            }
        }

        internal bool CanOfferRelativeLoan => _relativeReceivable.Amount == 0
            && Ledger.CanAfford(Money.FromYuan(Math.Max(2_000, RelativeLoanRequestYuan / 2)));

        private static EventCgResult RelativeLoanVisual(string body, EventCgProp prop = EventCgProp.None, string caption = null) =>
            VisualResult(body, "lend", prop, CityLifeCatalog.CousinId, caption);

        private EventDef BindRelativeLoan(EventDef template)
        {
            if (!CanOfferRelativeLoan) return null;
            int due = Clock.Today.TotalDays + 3;
            int fullYuan = RelativeLoanRequestYuan;
            int halfYuan = fullYuan / 2;
            Money full = Money.FromYuan(fullYuan), half = Money.FromYuan(halfYuan);
            EventCgResult Lend(GameSession s, int yuan, bool partial)
            {
                var amount = Money.FromYuan(yuan);
                if (s._relativeReceivable.Amount != 0 || !s.Ledger.TryDebit(s.Clock.Today, "借款借出", amount, $"借给{CityLifeCatalog.CousinName}"))
                    return RelativeLoanVisual("现金不足。", caption: "未借出");
                s._relativeReceivable.Amount = yuan;
                s._relativeReceivable.DueDay = due;
                s._relativeReceivable.Extended = false;
                s._relativeReceivable.Partial = partial;
                s.RememberSocial(CityLifeCatalog.CousinId, $"你借给表哥 {amount} 周转，约好 {new GameDate(due)} 归还。");
                return FormattedVisualResult($"已借给{CityLifeCatalog.CousinName} {amount}，约定 {new GameDate(due)} 归还。",
                    $"借出 {amount} · {new GameDate(due)} 归还", "lend", EventCgProp.Envelope, CityLifeCatalog.CousinId);
            }
            FormattableString history = $"表哥{CityLifeCatalog.CousinName}得先垫一笔货款，想借 {full}，约定 {new GameDate(due)} 还款。\n过往按时还清 {_relativeReceivable.Repaid} 笔，逾期后还清 {_relativeReceivable.LateRepaid} 笔，认亏 {_relativeReceivable.Defaults} 笔。";
            FormattableString requestCaption = $"借款请求 · {full}";
            var scene = IllustratedEvent(template, history.ToString(),
                new EventCgFrame("lend", personId: CityLifeCatalog.CousinId, caption: requestCaption.ToString(), captionTemplate: requestCaption),
                ChooseFormattedCg($"借 {full}", s => Lend(s, fullYuan, false), s => s.Ledger.CanAfford(full), "现金不足"),
                ChooseFormattedCg($"只借 {half}", s => Lend(s, halfYuan, true), s => s.Ledger.CanAfford(half), "现金不足"),
                ChooseCg("婉拒", s =>
                {
                    s.RememberSocial(CityLifeCatalog.CousinId, "表哥来借钱周转。你解释了手头也要留周转金，他说理解。");
                    return RelativeLoanVisual("你说明手头也需要留周转金。周启成点点头，说他再想想办法。", caption: "未借出");
                }));
            scene.BodyTemplate = history;
            return scene;
        }

        private void ReceiveRelativeRepayment(bool late)
        {
            Money amount = Money.FromYuan(_relativeReceivable.Amount);
            Ledger.Credit(Clock.Today, NpcRepaymentTitle, amount, $"{CityLifeCatalog.CousinName}还款");
            _relativeReceivable.Amount = 0;
            if (late) _relativeReceivable.LateRepaid++;
            else _relativeReceivable.Repaid++;
            RememberSocial(CityLifeCatalog.CousinId, late ? $"表哥在逾期后还清了 {amount}。" : $"表哥按时还清了 {amount}。");
            ShowEventCg(NpcRepaymentTitle, RelativeLoanVisual($"{CityLifeCatalog.CousinName}已还款 +{amount}，当前现金 {Ledger.Balance}。",
                EventCgProp.Banknotes, caption: $"已收回 {amount}"));
        }

        private void CheckRelativeRepayment(GameDate today)
        {
            var debt = _relativeReceivable;
            if (debt.Amount == 0 || debt.DueDay != today.TotalDays) return;
            bool partial = debt.Partial || debt.Amount <= 400;
            double chance = debt.Extended ? .5 : partial ? .85 : .75;
            if (Random.Chance(chance)) ReceiveRelativeRepayment(debt.Extended);
            else ShowEventCg($"{CityLifeCatalog.CousinName}的借款已逾期", RelativeLoanVisual($"还有 ¥{debt.Amount} 没还。空下来可以决定催款、延期或认亏。",
                EventCgProp.Notice, caption: $"逾期未还 · ¥{debt.Amount}"));
        }

        private bool TryShowRelativeOverdue()
        {
            var debt = _relativeReceivable;
            if (debt.Amount == 0 || debt.DueDay > Clock.Today.TotalDays || EventRaised == null) return false;
            EventCgResult WriteOff(string prefix = "")
            {
                int amount = debt.Amount;
                debt.Amount = 0;
                debt.Defaults++;
                RememberSocial(CityLifeCatalog.CousinId, $"表哥借的 ¥{amount} 没能收回，你结束了这笔借款。");
                return RelativeLoanVisual(prefix + $"已记下这次未收回的 ¥{amount}。", EventCgProp.Notice,
                    caption: $"未收回 · ¥{amount}");
            }
            var choices = new List<EventChoice>
            {
                ChooseCg($"联系{CityLifeCatalog.CousinName}催款", s =>
                {
                    if (!s.Random.Chance(.5)) return WriteOff($"{CityLifeCatalog.CousinName}目前仍拿不出钱。");
                    s.ReceiveRelativeRepayment(true);
                    return null;
                }),
                ChooseCg("记为收不回", _ => WriteOff())
            };
            if (!debt.Extended)
                choices.Insert(1, ChooseCg("同意延期 3 天", s =>
                {
                    debt.DueDay = s.Clock.Today.TotalDays + 3;
                    debt.Extended = true;
                    s.RememberSocial(CityLifeCatalog.CousinId, $"你同意表哥把还款日延到 {new GameDate(debt.DueDay)}。");
                    return RelativeLoanVisual($"新的还款日是 {new GameDate(debt.DueDay)}。", EventCgProp.Calendar,
                        caption: "已延期 3 天");
                }));
            Raise(IllustratedEvent(new EventDef { Id = "relative-loan-overdue", Title = $"{CityLifeCatalog.CousinName}的借款逾期" },
                $"{CityLifeCatalog.CousinName}还欠你 ¥{debt.Amount}。这笔款原定 {new GameDate(debt.DueDay)} 归还。",
                new EventCgFrame("lend", EventCgProp.Notice, CityLifeCatalog.CousinId), choices.ToArray()), Clock.Today);
            return true;
        }

        internal double ShopPowerTraffic(OwnedShop shop, GameTimestamp time)
        {
            var light = shop.EmergencyLighting;
            if (!light.PowerOutAt(time.TotalMinutes) || light.WorksOn(time.Date.TotalDays)) return 1;
            return light.UsingCandles ? .4 : 0;
        }

        private void TickEventFollowups(GameTimestamp now)
        {
            TickRacingBatchEvents(now);
            TickTownFriends(now);
            for (int i = _eventReferrals.Count - 1; i >= 0; i--)
            {
                var visit = _eventReferrals[i];
                var shop = ShopAt(visit.ShopId);
                if (shop == null || shop.RetailKind != visit.RetailKind || now.TotalMinutes >= visit.Expires)
                {
                    if (shop != null && visit.Reserved > 0)
                    {
                        RestoreEventProduct(shop, visit.Product, visit.Reserved);
                        SayEventCg($"{ShopTitle(shop)} · 到访结束，{visit.Product.Name} ×{visit.Reserved} 已退回库存。",
                            new EventCgFrame("regulars", EventCgProp.Boxes), shop);
                    }
                    else if (shop != null && string.IsNullOrEmpty(visit.FriendId)) Say($"{ShopTitle(shop)}的介绍到访已结束。");
                    CancelFriendVisit(visit);
                    _eventReferrals.RemoveAt(i);
                    continue;
                }
                if (now.TotalMinutes < visit.Earliest || !shop.Sim.IsOpenAt(now, CityPlayerCanWork(shop))) continue;
                if (WaitingForFriendDelivery(shop, visit, now.TotalMinutes)) continue;
                bool reserved = visit.Reserved > 0;
                if (reserved) visit.Reserved--;
                shop.Sim.ArriveReferral(visit.Product.Part, visit.Product.Part == null ? visit.Product.Id : null,
                    visit.BudgetCents, reserved, storyReferral: string.IsNullOrEmpty(visit.FriendId) && string.IsNullOrEmpty(visit.FanGroup),
                    referredBy: visit.FriendId, referrerName: string.IsNullOrEmpty(visit.FriendId) ? visit.FanGroup : CityPerson(visit.FriendId)?.Name ?? "街坊",
                    friendReturn: visit.FriendReturn, repairVisit: visit.RepairVisit);
                if (--visit.Remaining <= 0) _eventReferrals.RemoveAt(i);
                else visit.Earliest = now.TotalMinutes + 3;
            }
            for (int i = _flyerCampaigns.Count - 1; i >= 0; i--)
            {
                var campaign = _flyerCampaigns[i];
                var shop = ShopAt(campaign.ShopId);
                if (shop == null || shop.RetailKind != campaign.RetailKind || now.Date.TotalDays >= campaign.StartDay + FlyerCampaignDays)
                {
                    _flyerCampaigns.RemoveAt(i);
                    continue;
                }
                if (campaign.Remaining <= 0 || now.Date.TotalDays < campaign.StartDay || now.TotalMinutes < campaign.NextVisit) continue;
                if (shop.RetailKind == "restaurant")
                {
                    if (!SpecialOpen(shop, now) || !TrySeatRestaurantGuest(shop, SpecialBusiness(shop.Place.Id), now)) continue;
                }
                else
                {
                    if (!shop.Sim.IsOpenAt(now, CityPlayerCanWork(shop))) continue;
                    shop.Sim.Spawn(now);
                }
                campaign.Remaining--;
                if (campaign.Remaining > 0) campaign.NextVisit = now.TotalMinutes + 15;
                else if (!campaign.HasPromoter) _flyerCampaigns.RemoveAt(i);
            }
            ExpireIndustryReferrals(now);
            CheckRentDinner();
            TickCustomerBatch(now.TotalMinutes);
            TickShopEventBatch(now.TotalMinutes);
        }

        private void CheckInspectionFollowups(GameDate today)
        {
            if (_inspectionFollowups.Count == 0) return;
            foreach (var check in _inspectionFollowups.Where(entry => entry.Value <= today.TotalDays).ToArray())
            {
                _inspectionFollowups.Remove(check.Key);
                var shop = ShopAt(check.Key);
                if (shop == null) continue;
                bool fitted = IsSpecialBusiness(shop) ? SpecialFitGap(shop) == null : !shop.Sim.NotFitted;
                if (fitted && (shop.Sim.Stock.IsEmpty || HasPurchaseReceipt(shop)))
                {
                    shop.Sim.AdjustShopReputation(1);
                    ShowEventCg("门店复查通过", VisualResult($"{ShopTitle(shop)}的设施和采购记录已复查通过，口碑 +1。",
                        "inspection", EventCgProp.Passed, caption: "复查通过 · 口碑 +1"), shop);
                    continue;
                }
                Ledger.ForceDebit(today, "罚款", Money.FromYuan(500), "复查未通过 · " + ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id));
                shop.Sim.AdjustShopReputation(-2);
                ShowEventCg("门店复查未通过", VisualResult($"{ShopTitle(shop)}的设施或单据仍有缺项。罚款 -¥500，口碑 −2。",
                    "inspection", EventCgProp.Fine, caption: "罚款 ¥500 · 口碑 −2"), shop);
            }
        }

        internal bool NeedsEmergencyLighting => _shops.Any(shop => shop.Rented && !shop.EmergencyLighting.WorksOn(Clock.Today.TotalDays));

        private EventDef BindBlackout(int? district)
        {
            int day = Clock.Today.TotalDays;
            var shops = MyShops.Where(shop => !district.HasValue || EventDistrictOf(shop.Place) == district.Value).ToList();
            var affected = shops.Where(shop => !shop.EmergencyLighting.WorksOn(day)).ToArray();
            if (affected.Length == 0) return null;

            long end = Clock.Now.AddMinutes(PowerCutMinutes).TotalMinutes;
            foreach (var shop in shops)
            {
                shop.EmergencyLighting.OutageEndsAt = end;
                shop.EmergencyLighting.UsingCandles = false;
            }

            var price = Money.FromYuan(EmergencyLightPrice);
            var total = price * affected.Length;
            int broken = affected.Count(shop => shop.EmergencyLighting.Installed);
            FormattableString details = broken > 0 ? $"其中 {broken} 家的应急灯已损坏。" : (FormattableString)null;
            FormattableString description = $"电力预计两小时后恢复。你经营的 {shops.Count} 家店里，有 {affected.Length} 家没有可用的应急灯。{details}\n每家安装或更换一盏，单价 {price}，合计 {total}。";
            FormattableString install = $"为 {affected.Length} 家店安装应急灯 · {total}";
            FormattableString insufficient = $"现金不足，需要 {total}";
            FormattableString caption = $"{affected.Length} 家店缺少可用应急灯";
            var illustratedShop = affected.FirstOrDefault(shop => shop.Place == CurrentPlace) ?? affected[0];
            var outage = ShopIllustratedEvent(new EventDef { Id = "blackout", Title = "停电了" }, illustratedShop,
                description.ToString(),
                new EventCgFrame("blackout", caption: caption.ToString(), captionTemplate: caption),
                ChooseCg(install.ToString(), s =>
                {
                    foreach (var shop in affected)
                    {
                        s.Ledger.ForceDebit(s.Clock.Today, "装修", price, "应急灯安装", LedgerAttribution.ForShop(shop.Place.Id));
                        shop.EmergencyLighting.FailureDay = s.Clock.Today.TotalDays + s.Random.Next(45, 91);
                    }
                    FormattableString installed = $"已安装 {affected.Length} 盏 · 支出 {total}";
                    FormattableString body = $"{affected.Length} 家店的应急灯已安装在后墙。停电期间会自动亮起。";
                    return new EventCgResult(body.ToString(),
                        new EventCgFrame("blackout_light", caption: installed.ToString(), captionTemplate: installed), body);
                }, s => s.Ledger.CanAfford(total), insufficient.ToString()),
                ChooseCg("暂停营业，等两小时", s =>
                {
                    s.EventRest(PowerCutMinutes);
                    return VisualResult("缺少应急灯的门店暂停接待。供电恢复后，门店按原营业安排恢复。",
                        "blackout_wait", caption: "两小时后 · 供电恢复");
                }),
                ChooseCg("点蜡烛，维持有限接待", s =>
                {
                    if (s.Random.Chance(.3))
                    {
                        s.EventPay(Money.FromYuan(200), "小火警");
                        return VisualResult("蜡烛烧着了纸箱。火已经扑灭，损失 ¥200。",
                            "blackout_fire", caption: "火已扑灭 · 损失 ¥200");
                    }
                    foreach (var shop in affected) shop.EmergencyLighting.UsingCandles = true;
                    return VisualResult("已点蜡烛。缺灯门店的到店客流暂为平时的40%，直到供电恢复。",
                        "blackout_candle", caption: "烛光营业 · 暂留 40% 客流");
                }));
            outage.BodyTemplate = description;
            outage.Choices[0].TextTemplate = install;
            outage.Choices[0].DisabledReasonTemplate = insufficient;
            return outage;
        }

        private bool HasRetailStoryGoods(OwnedShop shop,string eventId)
        {
            if(eventId=="students")return StudentOrderStock(shop).GroupBy(item=>item.Group)
                .Any(group=>group.Sum(item=>item.Count)>=StudentOrderQuantity);
            if(!IsCompetingRetailShop(shop))return false;
            if(shop.RetailKind=="computer")return shop.Sim.DisplayPcs.Count>0 || ShelfKinds.PartKinds.Any(k=>shop.Sim.ShelfFillOf(k).Total>0);
            return shop.Sim.GoodsOnShelves().Any(g=>g.Value>0 && RetailShopTypes.Sells(shop.RetailKind,g.Key));
        }

        internal OwnedShop RetailStoryTarget(string eventId)=>MyShops
            .Where(shop=>HasRetailStoryGoods(shop,eventId) && shop.Sim.Reputation>=(eventId=="review"?5:2))
            .OrderBy(shop=>shop==CurrentShop?0:1).ThenBy(shop=>shop.Place.Id,StringComparer.Ordinal).FirstOrDefault();

        private EventDef BindRetailStory(EventDef template)
        {
            var target=RetailStoryTarget(template.Id);if(target==null)return null;
            string kind=target.RetailKind;
            var bound=new EventDef{Id=template.Id,Title=template.Title,Body=ShopTitle(target)+"："+template.Body,
                BodyTemplate=$"{ShopTitle(target)}：{template.Body}",
                MinDay=template.MinDay,CooldownDays=template.CooldownDays,Weight=template.Weight,IllustrationShop=target};
            if(template.Id=="review")
            {
                string accusation=kind=="computer"?"配件是翻新的，冒充新品销售":kind=="clothing"?"衣服的吊牌与实际面料不符":kind=="models"?"模型手办是仿品，冒充正版销售":"商品的质量和来源有问题";
                bound.Title=kind=="computer"?template.Title:kind=="clothing"?"网上有人质疑你家服装质量":kind=="models"?"网上有人质疑你家模型手办的正版来源":"网上有人质疑你家的商品";
                bound.BodyTemplate=$"有人在本地论坛发帖，质疑{ShopTitle(target)}的{accusation}，帖子下面已经有人跟帖。";
                bound.Body=bound.BodyTemplate.ToString();
            }
            foreach(var original in template.Choices)
            {
                var choice=original;
                FormattableString response = choice.Text == "公开回应"
                    ? (FormattableString)$"公开回应 · 判定因素（魅力 {EffectiveCharm:0.#}、智力 {Player.Intelligence:0.#}）" : null;
                bound.Choices.Add(new EventChoice{Text=response?.ToString() ?? choice.Text,TextTemplate=response,DisabledReason=choice.DisabledReason,
                    Enabled=session=>
                    {
                        if(choice.Enabled==null)return true;
                        bool enabled=false;session.WithShop(target,()=>enabled=choice.Enabled(session));return enabled;
                    },
                    Apply=session=>
                    {
                        if(session.ShopAt(target.Place.Id)!=target || target.RetailKind!=kind || !session.HasRetailStoryGoods(target,template.Id))
                            return "这家店已停业、退租、改换主售或不再陈列相关商品，本次事件不再结算，其他店铺未受影响。";
                        string result=null;session.WithShop(target,()=>result=choice.Apply(session));return result;
                    }});
            }
            return bound;
        }

        public bool IsChoiceEnabled(EventChoice c) => c.Enabled == null || c.Enabled(this);

        public string EventActivityChoiceLabel(CityActivityDefinition definition, int index,
            Func<string, FormattableString, string> render = null)
        {
            string label = definition.Choices[index];
            if (definition.Id == "social_49" && index > 0)
                return PresentText(render, (FormattableString)$"{label} · 智力判定（{Player.Intelligence:0.#}）");
            if ((definition.Id == "social_69" && index == 5) || (definition.Id == "social_70" && index == 3))
            {
                string person = OutdoorPeople[(definition.Id == "social_69" ? 69 : 70) - 61];
                return PresentText(render,
                    (FormattableString)$"{label} · 判定因素（智力 {Player.Intelligence:0.#}、交情 {Relation(person):0.#}）");
            }
            return PresentText(render, label);
        }

        /// <summary>结算事件选项。禁用或只供查看的选项不结算。结果通过 Popup 告诉玩家。</summary>
        public bool ResolveEvent(int choiceIndex) => ResolveEvent(choiceIndex, 0);

        public bool ResolveEvent(int choiceIndex, int quantity, Func<string, FormattableString, string> render = null) =>
            ResolveEvent(choiceIndex, quantity, false, out _, render);

        public bool ResolveEventConversation(int choiceIndex, out (string PersonId, string Text) reply,
            Func<string, FormattableString, string> render = null) => ResolveEvent(choiceIndex, 0, true, out reply, render);

        private bool ResolveEvent(int choiceIndex, int quantity, bool inDialogue, out (string PersonId, string Text) reply,
            Func<string, FormattableString, string> render)
        {
            reply = default;
            EventDef def = PendingEvent;
            if (def == null || choiceIndex < 0 || choiceIndex >= def.Choices.Count) return false;
            EventChoice choice = def.Choices[choiceIndex];
            if (choice.Details != null || !IsChoiceEnabled(choice)) return false;
            if (choice.OnlinePurchase is { } purchase)
            {
                if (!PlaceOnlinePartOrder(purchase.Part, quantity, purchase.Destination, purchase.MaxQuantity))
                    return false;
                PendingEvent = null;
                return true;
            }
            PendingEvent = null;
            int firstEntry = Ledger.Entries.Count;
            long startedAt = Clock.Now.TotalMinutes;
            var attributesBefore = EventAttributeValues();
            string title = PresentText(render, def.Title, def.TitleTemplate);
            if (choice.ApplyCg != null)
            {
                var visual = choice.ApplyCg(this);
                string body = PresentText(render, visual?.Body, visual?.BodyTemplate);
                body = WithEventAttributeGains(WithEventCashChanges(body, firstEntry, startedAt, render), attributesBefore, render);
                ShowEventCg(title, new EventCgResult(body, visual?.Frame), def.IllustrationShop);
            }
            else
            {
                string line = PresentText(render, choice.Conversation?.Line(this));
                string result = WithEventAttributeGains(PresentText(render, choice.Apply(this)), attributesBefore, render);
                if (choice.Conversation is { } conversation && !string.IsNullOrWhiteSpace(line))
                {
                    if (inDialogue)
                    {
                        string dialogue = string.IsNullOrWhiteSpace(result) ? line
                            : line + "\n\n<size=16><color=#655E52>" + result + "</color></size>";
                        reply = (conversation.PersonId, WithEventCashChanges(dialogue, firstEntry, startedAt, render));
                    }
                    else Show(title, WithEventCashChanges(string.IsNullOrWhiteSpace(result) ? line : line + "\n\n" + result,
                        firstEntry, startedAt, render));
                }
                else
                {
                    if (!choice.SuppressCashSummary) result = WithEventCashChanges(result, firstEntry, startedAt, render);
                    if (!string.IsNullOrEmpty(result)) Show(title, result);
                }
            }
            return true;
        }

        private double[] EventAttributeValues() => new double[]
        {
            Player.Intelligence, Player.Charm, Player.Skill, Player.Stamina,
            Player.Health, Player.Energy, Player.Mood, Player.Hunger, Player.Nutrition
        };

        private static readonly string[] EventAttributeNames =
        {
            "见识", "魅力", "动手能力", "体能", "健康", "精力", "心情", "饱腹", "营养"
        };

        private string WithEventAttributeGains(string result, double[] before, Func<string, FormattableString, string> render)
        {
            double[] after = EventAttributeValues();
            var gains = new List<string>();
            for (int i = 0; i < before.Length; i++)
            {
                double gain = Math.Round(after[i] - before[i], 1);
                if (gain > 0) gains.Add(PresentText(render, (FormattableString)$"{EventAttributeNames[i]} +{gain:0.#}"));
            }
            if (gains.Count == 0) return result;
            string attributes = PresentText(render, "属性提升") + "\n" + string.Join(" · ", gains);
            return string.IsNullOrWhiteSpace(result) ? attributes : result + "\n\n" + attributes;
        }

        private static string PresentText(Func<string, FormattableString, string> render, string source,
            FormattableString template = null) => render?.Invoke(source, template) ?? source;

        private static string PresentText(Func<string, FormattableString, string> render, FormattableString template) =>
            PresentText(render, template.ToString(), template);

        private string WithEventCashChanges(string result, int firstEntry, long startedAt,
            Func<string, FormattableString, string> render)
        {
            Money income = Money.Zero, expense = Money.Zero;
            for (int i = firstEntry; i < Ledger.Entries.Count; i++)
            {
                Money amount = Ledger.Entries[i].Amount;
                if (amount.IsPositive) income += amount;
                else if (amount.IsNegative) expense += amount;
            }
            if (income.IsZero && expense.IsZero) return result;
            string changes = income.IsPositive ? PresentText(render, (FormattableString)$"入账 +{income}") : "";
            if (expense.IsNegative) changes += (income.IsPositive ? " · " : "") + PresentText(render, (FormattableString)$"扣款 {expense}");
            if (Clock.Now.TotalMinutes != startedAt) changes = PresentText(render, (FormattableString)$"处理期间 · {changes}");
            return string.IsNullOrWhiteSpace(result) ? changes : result + "\n\n" + changes;
        }

        // ---------- 给事件目录用的小工具 ----------

        internal void EventGain(Money amount, string memo)
        {
            if (amount.IsPositive) Ledger.Credit(Clock.Today, "事件", amount, memo);
        }

        internal void EventPay(Money amount, string memo)
        {
            if (amount.IsPositive) Ledger.ForceDebit(Clock.Today, "事件", amount, memo);
        }

        internal void EventLendToNpc(Money amount, string borrower) =>
            Ledger.ForceDebit(Clock.Today, "借款借出", amount, "借给" + borrower);

        internal string ScheduleNpcRepayment(int days, Money amount, string memo) =>
            PresentText(NoticeRenderer, (FormattableString)$"{ScheduleCredit(days, amount, memo)} 00:00 自动到账 {amount}，已加入日程。");

        internal void EventRest(int minutes)
        {
            AdvanceClock(minutes);
        }

        private void SaveEvents(SaveData d)
        {
            d.celebrationRaceKey = _celebrationRaceKey;
            d.celebrationRacePeople = _celebrationRacePeople.ToArray();
            SaveRacingBatchEvents(d);
            d.randomEventDays = _randomEventDays.ToArray();
            d.deferredRandomEventDay = _deferredRandomEventDay;
            d.invitationMode = (int)IncomingInvitations;
            d.eventIds = _eventLastDay.Keys.ToArray();
            d.eventLastDays = d.eventIds.Select(k => _eventLastDay[k]).ToArray();
            d.eventCounts = d.eventIds.Select(EventCountOf).ToArray();
            d.weekendWorkEnds = _weekendWorkEnds;
            d.relativeReceivable = _relativeReceivable.Copy();
            d.linEventLoan = _linLoan?.Copy();
            d.collectorTrialThrough = _collectorTrialThrough + 1;
            d.mingAfterRace = _mingAfterRace;
            d.eventReferrals = _eventReferrals.Select(visit => visit.Copy()).ToArray();
            d.flyerCampaigns = _flyerCampaigns.Select(campaign => campaign.Copy()).ToArray();
            d.walletDropOff = _walletDropOff;
            d.walletOwnerId = _walletOwnerId;
            d.walletWaitedMinutes = _walletWaitedMinutes;
            d.walletReturns = _walletReturns.Select(record => record.Copy()).ToArray();
            d.inspectionShops = _inspectionFollowups.Keys.ToArray();
            d.inspectionDays = d.inspectionShops.Select(id => _inspectionFollowups[id]).ToArray();
        }

        private void RestoreEvents(SaveData d)
        {
            _celebrationRaceKey = d.celebrationRaceKey;
            _celebrationRacePeople = d.celebrationRacePeople ?? Array.Empty<string>();
            RestoreRacingBatchEvents(d);
            _weekendWorkEnds = Math.Max(0, d.weekendWorkEnds);
            _relativeReceivable = d.relativeReceivable?.Copy() ?? new RelativeReceivable();
            _linLoan = d.linEventLoan != null && d.linEventLoan.DueDay > 0 ? d.linEventLoan.Copy() : null; // JsonUtility 会把 null 存成默认对象
            _collectorTrialThrough = d.collectorTrialThrough - 1;
            _mingAfterRace = d.mingAfterRace;
            _eventReferrals.Clear();
            _eventReferrals.AddRange((d.eventReferrals ?? Array.Empty<EventReferral>()).Where(visit => visit?.Product != null)
                .Select(visit => visit.Copy()));
            _flyerCampaigns.Clear();
            foreach (var saved in d.flyerCampaigns ?? Array.Empty<FlyerCampaign>())
            {
                if (saved == null || (!saved.HasPromoter && saved.Remaining <= 0)) continue;
                var campaign = saved.Copy();
                // Older saves shared this record with word-of-mouth promotions. Only recover actual leaflet bookings.
                if (!campaign.HasPromoter && Clock.Today.TotalDays < campaign.StartDay + FlyerCampaignDays)
                    campaign.HasPromoter = Ledger.Entries.Any(entry => entry.ShopId == campaign.ShopId
                        && entry.Date.TotalDays == campaign.StartDay - 1 && entry.Category == "推广"
                        && entry.Memo?.StartsWith("发传单 · ", StringComparison.Ordinal) == true);
                _flyerCampaigns.Add(campaign);
            }
            _walletDropOff = d.walletDropOff;
            if (WalletReturnStation?.Kind != PlaceKind.Station) _walletDropOff = null;
            _walletOwnerId = _walletDropOff != null ? d.walletOwnerId : null;
            _walletWaitedMinutes = _walletDropOff != null ? Math.Max(0, Math.Min(WalletReturnWaitMinutes, d.walletWaitedMinutes)) : 0;
            _walletReturns.Clear();
            _walletReturns.AddRange((d.walletReturns ?? Array.Empty<WalletReturnRecord>()).Where(record => record != null).Select(record => record.Copy()));
            _inspectionFollowups.Clear();
            for (int i = 0; i < Math.Min(d.inspectionShops?.Length ?? 0, d.inspectionDays?.Length ?? 0); i++)
                _inspectionFollowups[d.inspectionShops[i]] = d.inspectionDays[i];
            _randomEventDays.Clear();
            if (d.randomEventDays != null) _randomEventDays.AddRange(d.randomEventDays);
            _deferredRandomEventDay = d.deferredRandomEventDay;
            IncomingInvitations = InvitationMode.Standard;
            SetInvitationMode((InvitationMode)d.invitationMode);
            _eventLastDay.Clear();
            _eventCount.Clear();
            int n = d.eventIds?.Length ?? 0;
            for (int i = 0; i < n; i++)
            {
                _eventLastDay[d.eventIds[i]] = d.eventLastDays[i];
                _eventCount[d.eventIds[i]] = d.eventCounts[i];
            }
            PendingEvent = null;
        }
    }

    public sealed partial class SaveData
    {
        public int invitationMode;
        public GameSession.RelativeReceivable relativeReceivable;
        public GameSession.LinLoanState linEventLoan;
        public int collectorTrialThrough;
        public bool mingAfterRace;
        public GameSession.EventReferral[] eventReferrals;
        public GameSession.FlyerCampaign[] flyerCampaigns;
        public string walletDropOff;
        public WalletReturnRecord[] walletReturns;
        public string walletOwnerId;
        public int walletWaitedMinutes;
        public string[] inspectionShops;
        public int[] inspectionDays;
    }
}
