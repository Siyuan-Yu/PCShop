using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class SocialMemory
    {
        public string PersonId, Text;
        public long Minute;
        public SocialMemory Copy() => (SocialMemory)MemberwiseClone();
    }

    /// <summary>
    /// 进货渠道上的固定人物：认识档口老板、送礼、约他们晚上或周末出去玩、打听行情（消息有真有假）。
    /// 交情换来更低进价；物理供货量由档口与型号决定。
    /// </summary>
    public sealed partial class GameSession
    {
        private const string PhoneConversationPrefix = "通过电话，";
        private const string NewTopicPrefix = "聊了新话题：";
        private const string RepeatedTopicPrefix = "再次聊起：";
        private const string SmallTalkPrefix = "当面闲聊。\n";

        private readonly List<SocialMemory> _socialMemories = new List<SocialMemory>();
        private readonly HashSet<(string PersonId, long Day, string Text)> _recordedConversations =
            new HashSet<(string PersonId, long Day, string Text)>();
        public IEnumerable<SocialMemory> MemoriesOf(string personId) =>
            _socialMemories.Where(m => m.PersonId == personId).Reverse().OrderByDescending(m => m.Minute);
        private void RememberSocial(string personId, string text)
        {
            if (string.IsNullOrEmpty(personId) || string.IsNullOrEmpty(text)) return;
            AddSocialMemory(new SocialMemory { PersonId = personId, Text = text, Minute = Clock.Now.TotalMinutes });
        }

        private void AddSocialMemory(SocialMemory memory)
        {
            string conversation = ConversationMemoryContent(memory.Text);
            if (conversation != null
                && !_recordedConversations.Add((memory.PersonId, memory.Minute / GameTimestamp.MinutesPerDay, conversation)))
                return;
            _socialMemories.Add(memory);
            if (Changes.ContainsKey(memory.PersonId))
            {
                int day = (int)(memory.Minute / GameTimestamp.MinutesPerDay);
                if (!_metDays.TryGetValue(memory.PersonId, out int first) || day < first)
                    _metDays[memory.PersonId] = day;
            }
        }

        private static string ConversationMemoryContent(string text)
        {
            // The first conversation, repeat conversation and phone labels describe how the same line was heard.
            if (text.StartsWith(PhoneConversationPrefix, StringComparison.Ordinal))
                text = text.Substring(PhoneConversationPrefix.Length);
            if (text.StartsWith(NewTopicPrefix, StringComparison.Ordinal))
                return text.Substring(NewTopicPrefix.Length).Trim();
            if (text.StartsWith(RepeatedTopicPrefix, StringComparison.Ordinal))
                return text.Substring(RepeatedTopicPrefix.Length).Trim();
            return text.StartsWith(SmallTalkPrefix, StringComparison.Ordinal)
                ? text.Substring(SmallTalkPrefix.Length).Trim() : null;
        }

        public const int EveningStartMinute = 19 * 60;
        public const int WeekendStartMinute = 10 * 60;
        public const int EveningBookDeadlineMinute = 17 * 60;
        public const int WeekendBookDeadlineMinute = 9 * 60;
        public const int OutingGraceMinutes = 240;
        public const int OutingCooldownDays = 4;
        public const int MinInviteRelation = 10;
        public const int MinTipRelation = 12;
        public const int TipCooldownDays = 3;
        public const int TipResolveDays = 5;
        public const int TipShockDelayDays = 2;
        public const int MaxTipsKept = 30;
        public static readonly Money TipCost = Money.FromYuan(20);

        private readonly List<Appointment> _appointments = new List<Appointment>();
        private readonly List<MarketTip> _tips = new List<MarketTip>();
        private readonly Dictionary<string, int> _outingDay = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _tipDay = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _tipRight = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _tipWrong = new Dictionary<string, int>();
        private readonly Dictionary<string, (int day, int count)> _stallBought = new Dictionary<string, (int, int)>();

        public IReadOnlyList<Appointment> Appointments => _appointments;
        public IReadOnlyList<MarketTip> Tips => _tips;

        // ---------- 认识档口老板 ----------

        /// <summary>
        /// 第一次进档口只增加熟悉度。实际聊天后才自动保存联系方式。
        /// </summary>
        private void MeetStallOwner(Place stall)
        {
            NpcDef owner = Npcs.OwnerOf(stall.Id);
            if (owner == null || IsMet(owner.Id)) return;
            string seen = "seen_" + owner.Id;
            if (!Flags.Add(seen)) return;
            if (Relation(owner.Id) < 10) _relations[owner.Id] = 10;
            RememberSocial(owner.Id, "第一次到访档口，和老板打了照面。");
        }

        // ---------- 进价与额度 ----------

        /// <summary>档口老板给的进价折扣（没有老板或没认识则为 0）。</summary>
        public double StallOwnerDiscount(Place stall)
        {
            NpcDef owner = stall == null ? null : Npcs.OwnerOf(stall.Id);
            return owner == null ? 0 : NpcPerks.OwnerDiscount(Relation(owner.Id));
        }

        /// <summary>旧接口返回该档口cpu0的日供货量；具体型号请用SupplierCapacity。</summary>
        public int StallQuota(Place stall)
        {
            return stall==null?0:SupplierCapacity(stall.Id,"cpu0");
        }

        private static string BoughtKey(Place stall, PartDef part) => stall.Id + "|" + part.Id;

        private int SourceBoughtToday(Place stall, PartDef part) =>
            _stallBought.TryGetValue(BoughtKey(stall, part), out var b) && b.day == Clock.Today.TotalDays ? b.count : 0;

        public int StallBoughtToday(Place stall, PartDef part) =>
            WholesaleStallsAt(stall).Sum(source => SourceBoughtToday(source, part));

        public int StallRemaining(Place stall, PartDef part) => Math.Max(0, CompetitionSupplyLimit(PurchaseDestination(stall).Id, part.Id, SupplierCapacity(stall.Id,part.Id)) - StallBoughtToday(stall, part));

        private void RecordStallPurchase(Place stall, PartDef part, int count)
        {
            var market = PurchaseDestination(stall);
            string key = BoughtKey(market, part);
            _stallBought[key] = (Clock.Today.TotalDays, SourceBoughtToday(market, part) + count);
        }

        // ---------- 约出去玩 ----------

        public static string SlotName(OutingSlot slot) => slot == OutingSlot.Evening ? "晚上 19:00" : "周末白天 10:00";

        /// <summary>这个时段最近一个还能订的日期。</summary>
        public GameDate NextSlotDate(OutingSlot slot)
        {
            GameDate today = Clock.Today;
            int minute = Clock.MinuteOfDay;
            if (slot == OutingSlot.Evening)
                return minute < EveningBookDeadlineMinute ? today : today.AddDays(1);

            GameDate d = today;
            if (!(d.IsWeekend && minute < WeekendBookDeadlineMinute)) d = d.AddDays(1);
            while (!d.IsWeekend) d = d.AddDays(1);
            return d;
        }

        public string DescribeDay(int day)
        {
            int delta = day - Clock.Today.TotalDays;
            if (delta == 0) return "今天";
            if (delta == 1) return "明天";
            return $"第 {day + 1} 天";
        }

        private string InviteFamiliarityBlocker(string personId) =>
            Relation(personId) < MinInviteRelation ? $"熟悉度 {MinInviteRelation} 解锁" : null;

        public string CityInviteBlocker(string personId)
        {
            if (IsGameOver) return "游戏已经结束";
            if (string.IsNullOrEmpty(personId) || CityPersonState(personId) == null) return "找不到这位人物";
            if (!Workshop.Usable(personId)) return "请先启用这位居民的工坊作品";
            return !IsMet(personId) ? "先当面聊一聊" : InviteFamiliarityBlocker(personId);
        }

        public string InviteBlocker(string npcId, OutingSlot slot)
        {
            NpcDef n = Npcs.Get(npcId);
            if (n == null) return "没这个人";
            if (IsGameOver) return "游戏已经结束";
            if (!IsMet(npcId)) return "还没认识";
            if (InviteFamiliarityBlocker(npcId) is string familiarity) return familiarity;
            if (_appointments.Any(a => a.NpcId == npcId)) return "已经约好了";
            if (_outingDay.TryGetValue(npcId, out int last) && Clock.Today.TotalDays - last < OutingCooldownDays)
                return $"刚见过面，{OutingCooldownDays - (Clock.Today.TotalDays - last)} 天后再约";
            int day = NextSlotDate(slot).TotalDays;
            if (_appointments.Any(a => a.Day == day && a.Slot == slot)) return "那个时段已经有安排";
            return null;
        }

        public bool Invite(string npcId, OutingSlot slot)
        {
            string blocker = InviteBlocker(npcId, slot);
            if (blocker != null) return Fail(blocker);
            NpcDef n = Npcs.Get(npcId);
            int day = NextSlotDate(slot).TotalDays;
            _appointments.Add(new Appointment { NpcId = npcId, Slot = slot, Day = day });
            RememberSocial(npcId, $"约好在{new GameDate(day)} {SlotName(slot)}一起出去。");
            Say($"约好了：{DescribeDay(day)} {SlotName(slot)}，和{n.Name}。");
            return true;
        }

        public bool CancelAppointment(string npcId)
        {
            int i = _appointments.FindIndex(a => a.NpcId == npcId);
            if (i < 0) return false;
            _appointments.RemoveAt(i);
            RememberSocial(npcId, "取消了已约好的活动，对方有点不高兴。");
            AddRelation(npcId, -3);
            Say("推掉了约会，对方有点不高兴。");
            return true;
        }

        /// <summary>每次时间推进后看有没有到点的约会。要等玩家不在路上、没有待选事件、没睡觉才弹出。</summary>
        private void CheckAppointments(GameTimestamp now)
        {
            MigrateCityAppointments();
        }

        private void RaiseAppointment(Appointment a)
        {
            NpcDef n = Npcs.Get(a.NpcId);
            var def = new EventDef
            {
                Id = "date_" + a.NpcId,
                Title = "和" + n.Name + "出去",
                Body = a.Slot == OutingSlot.Evening
                    ? $"{n.Name}已经在约好的地方等你了。今晚想去哪儿？（会花几个小时，这段时间店里没人看着）"
                    : $"{n.Name}准时到了。周末白天想怎么玩？（会花大半天，这段时间店里没人看着）",
                CooldownDays = 0,
            };
            foreach (ActivityDef act in Activities.All.Where(x => x.Slot == a.Slot))
            {
                ActivityDef activity = act;
                string liked = n.Likes == act.Id ? "（对方喜欢）" : "";
                def.Choices.Add(new EventChoice
                {
                    Text = $"{act.Name}{liked}（{act.Cost}）",
                    Enabled = s => s.Ledger.Balance >= activity.Cost,
                    DisabledReason = "钱不够",
                    Apply = s => s.DoOuting(n, activity),
                });
            }
            def.Choices.Add(new EventChoice
            {
                Text = "发消息取消（交情 −8）",
                Apply = s =>
                {
                    s.RememberSocial(n.Id, "赴约前发消息取消了活动。");
                    s.AddRelation(n.Id, -8);
                    return $"{n.Name}回了个“行吧”。本次邀约已取消，交情 −8。";
                },
            });
            Raise(def, Clock.Today);
        }

        private string DoOuting(NpcDef n, ActivityDef act)
        {
            var activity=ScheduleCityActivity(act.Id,new[]{n.Id},SuggestCityActivityStart(act.Id,n.Id));
            if(activity==null)return "这次没约上，换个时间再问吧。";
            GoToCityActivity(activity.Id);
            return "已约好，出发去见对方。到场开始后付款。";
        }

        // ---------- 行情消息 ----------

        public string TipBlocker(string npcId)
        {
            NpcDef n = Npcs.Get(npcId);
            if (n == null || !n.IsTipster) return "他不爱聊这个";
            if (!IsMet(npcId)) return "还没认识";
            if (Relation(npcId) < MinTipRelation) return $"交情不够（要 {MinTipRelation}）";
            if (_tipDay.TryGetValue(npcId, out int last) && Clock.Today.TotalDays - last < TipCooldownDays)
                return $"刚问过，{TipCooldownDays - (Clock.Today.TotalDays - last)} 天后再问";
            if (Backpack.CigaretteCount <= 0) return "没带烟（烟酒茶行买，或网购）";
            return null;
        }

        /// <summary>递根烟，打听点行情。他说的不一定是真的。</summary>
        public bool AskForTip(string npcId) => AskForTipReply(npcId,true)!=null;
        public string AskForTipReply(string npcId,bool notify=false)
        {
            string blocker = TipBlocker(npcId);
            if (blocker != null) {Fail(blocker);return null;}
            NpcDef n = Npcs.Get(npcId);
            Backpack.TakeCigarette();
            ApplyCargoLimit();
            string text = CreateTip(n);
            RememberSocial(npcId, "递了根烟，向对方打听了行情消息。\n" + text);
            if(notify)Popup?.Invoke(n.Name + "的消息", text);
            return text;
        }

        /// <summary>这个人这次说真话的概率：本来的靠谱度 + 交情带来的信任。</summary>
        public double TipTruthChance(NpcDef n) => Math.Min(0.95, n.Reliability + Relation(n.Id) * 0.002);

        private string CreateTip(NpcDef n, bool forceReal = false)
        {
            PartCategory cat = PickTipCategory(n);
            bool real = forceReal || Random.Chance(TipTruthChance(n));
            var planned = Market.PendingShocks.Where(x => x.category == cat && x.day > Clock.Today.TotalDays).OrderBy(x => x.day).FirstOrDefault();
            int direction = planned.delta == 0 ? (Market.Index(cat) <= 1 ? 1 : -1) : (planned.delta > 0 ? 1 : -1);
            int dir = real ? direction : -direction;

            var tip = new MarketTip
            {
                NpcId = n.Id,
                Category = cat,
                Direction = dir,
                IssuedDay = Clock.Today.TotalDays,
                ResolveDay = Clock.Today.TotalDays + TipResolveDays,
                IndexAtIssue = Market.Index(cat),
                Outcome = TipOutcome.Pending,
            };
            // 消息只披露已存在的市场计划，不再制造价格冲击。实际走势仍可能被其他新闻抵消。

            _tips.Add(tip);
            while (_tips.Count > MaxTipsKept) _tips.RemoveAt(0);
            _tipDay[n.Id] = Clock.Today.TotalDays;

            string name = PartCatalog.CategoryName(cat);
            return dir > 0
                ? $"{n.Name}压低声音：\"听我一句，这几天{name}要涨，能囤就囤点。\""
                : $"{n.Name}压低声音：\"{name}这几天要跌，手上有货的赶紧出，别囤了。\"";
        }

        private PartCategory PickTipCategory(NpcDef n)
        {
            if (n.StallId != null && City.HasPlace(n.StallId))
            {
                Place stall = City.GetPlace(n.StallId);
                if (stall.Sells.Count > 0) return stall.Sells[Random.Next(0, stall.Sells.Count)];
            }
            var all = PartCatalog.Categories;
            return all[Random.Next(0, all.Length)];
        }

        /// <summary>到期的消息对一下账：涨跌方向对且幅度够就算准。</summary>
        private void ResolveTips(GameDate today)
        {
            foreach (MarketTip t in _tips)
            {
                if (t.Outcome != TipOutcome.Pending || today.TotalDays < t.ResolveDay) continue;
                double change = Market.Index(t.Category) / t.IndexAtIssue - 1.0;
                bool right = t.Direction * change >= 0.02;
                t.Outcome = right ? TipOutcome.Right : TipOutcome.Wrong;
                Dictionary<string, int> book = right ? _tipRight : _tipWrong;
                book[t.NpcId] = (book.TryGetValue(t.NpcId, out int n) ? n : 0) + 1;
                NpcDef who = Npcs.Get(t.NpcId);
                Say($"{who.Name}说{PartCatalog.CategoryName(t.Category)}要{(t.Direction > 0 ? "涨" : "跌")}——{(right ? "应验了" : "没应验")}。");
            }
        }

        public int TipsRight(string npcId) => _tipRight.TryGetValue(npcId, out int n) ? n : 0;

        public int TipsWrong(string npcId) => _tipWrong.TryGetValue(npcId, out int n) ? n : 0;

        // ---------- 存档 ----------

        private void SaveSocial(SaveData d)
        {
            SaveTownFriends(d);
            var s = new SaveSocial
            {
                memories = _socialMemories.Select(m => m.Copy()).ToArray(),
                apptNpc = _appointments.Select(a => a.NpcId).ToArray(),
                apptSlot = _appointments.Select(a => (int)a.Slot).ToArray(),
                apptDay = _appointments.Select(a => a.Day).ToArray(),

                tipNpc = _tips.Select(t => t.NpcId).ToArray(),
                tipCategory = _tips.Select(t => (int)t.Category).ToArray(),
                tipDirection = _tips.Select(t => t.Direction).ToArray(),
                tipIssued = _tips.Select(t => t.IssuedDay).ToArray(),
                tipResolve = _tips.Select(t => t.ResolveDay).ToArray(),
                tipIndex = _tips.Select(t => t.IndexAtIssue).ToArray(),
                tipOutcome = _tips.Select(t => (int)t.Outcome).ToArray(),

                outingIds = _outingDay.Keys.ToArray(),
                outingDays = _outingDay.Values.ToArray(),
                tipDayIds = _tipDay.Keys.ToArray(),
                tipDays = _tipDay.Values.ToArray(),
                scoreIds = _tipRight.Keys.Union(_tipWrong.Keys).ToArray(),
                boughtKeys = _stallBought.Keys.ToArray(),
                boughtDays = _stallBought.Values.Select(v => v.day).ToArray(),
                boughtCounts = _stallBought.Values.Select(v => v.count).ToArray(),

                marketBias = Market.BiasValues(),
            };
            s.scoreRight = s.scoreIds.Select(TipsRight).ToArray();
            s.scoreWrong = s.scoreIds.Select(TipsWrong).ToArray();
            var shocks = Market.PendingShocks;
            s.shockDays = shocks.Select(x => x.day).ToArray();
            s.shockCategories = shocks.Select(x => (int)x.category).ToArray();
            s.shockDeltas = shocks.Select(x => x.delta).ToArray();
            d.social = s;
        }

        private void RestoreSocial(SaveData d)
        {
            RestoreTownFriends(d);
            SaveSocial s = d.social ?? new SaveSocial();
            _metDays.Clear();
            _socialMemories.Clear();
            _recordedConversations.Clear();
            foreach (var memory in s.memories ?? Array.Empty<SocialMemory>())
                if (memory != null && !string.IsNullOrEmpty(memory.PersonId) && !string.IsNullOrEmpty(memory.Text)
                    && memory.Minute >= 0 && memory.Minute <= Clock.Now.TotalMinutes)
                    AddSocialMemory(memory.Copy());

            _appointments.Clear();
            int n = MinLen(s.apptNpc, s.apptSlot, s.apptDay);
            for (int i = 0; i < n; i++)
                if (Npcs.Get(s.apptNpc[i]) != null)
                    _appointments.Add(new Appointment { NpcId = s.apptNpc[i], Slot = (OutingSlot)s.apptSlot[i], Day = s.apptDay[i] });

            _tips.Clear();
            n = MinLen(s.tipNpc, s.tipCategory, s.tipDirection, s.tipIssued, s.tipResolve, s.tipIndex, s.tipOutcome);
            for (int i = 0; i < n; i++)
            {
                if (Npcs.Get(s.tipNpc[i]) == null) continue;
                _tips.Add(new MarketTip
                {
                    NpcId = s.tipNpc[i], Category = (PartCategory)s.tipCategory[i], Direction = s.tipDirection[i],
                    IssuedDay = s.tipIssued[i], ResolveDay = s.tipResolve[i], IndexAtIssue = s.tipIndex[i],
                    Outcome = (TipOutcome)s.tipOutcome[i],
                });
            }

            ReadDict(_outingDay, s.outingIds, s.outingDays);
            ReadDict(_tipDay, s.tipDayIds, s.tipDays);
            ReadDict(_tipRight, s.scoreIds, s.scoreRight);
            ReadDict(_tipWrong, s.scoreIds, s.scoreWrong);

            _stallBought.Clear();
            n = MinLen(s.boughtKeys, s.boughtDays, s.boughtCounts);
            for (int i = 0; i < n; i++) _stallBought[s.boughtKeys[i]] = (s.boughtDays[i], s.boughtCounts[i]);

            var shocks = new List<(int, PartCategory, double)>();
            n = MinLen(s.shockDays, s.shockCategories, s.shockDeltas);
            for (int i = 0; i < n; i++)
            {
                double delta = s.shockDeltas[i];
                // Older markets queued an automatic 7–13% jump for every hardware category.
                if (string.IsNullOrEmpty(d.commodityPriceSeed) && Math.Abs(delta) >= .07 && Math.Abs(delta) <= .13)
                    delta *= .12;
                shocks.Add((s.shockDays[i], (PartCategory)s.shockCategories[i], delta));
            }
            Market.RestoreBias(s.marketBias, shocks);
        }

        private static int MinLen(params Array[] arrays)
        {
            int n = int.MaxValue;
            foreach (Array a in arrays) n = Math.Min(n, a?.Length ?? 0);
            return n == int.MaxValue ? 0 : n;
        }

        private static void ReadDict(Dictionary<string, int> dict, string[] keys, int[] values)
        {
            dict.Clear();
            int n = MinLen(keys, values);
            for (int i = 0; i < n; i++) dict[keys[i]] = values[i];
        }
    }
}
