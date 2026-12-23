using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum FishingPhase { Ready, Waiting, Bite, Landed, Ended, Charging, Casting, Fighting }

    [Serializable] public sealed class FishingState
    {
        public const double BiteWindowSeconds = 3;
        public string ActivityId, PendingFishId, BiggestFishId;
        public string Message;
        [NonSerialized] public FormattableString MessageCopy;

        public void SetMessage(string message)
        {
            Message = message;
            MessageCopy = null;
        }

        public void SetMessageCopy(FormattableString message)
        {
            Message = message.ToString();
            MessageCopy = message;
        }
        public FishingPhase Phase;
        public int Spot, Bait, SpeciesRoll, Casts, Catches, Kept, Released, Gifts, Style;
        public int[] Baits = { 6, 4, 2 };
        public double CastPower, CastDistance, PhaseSeconds, WaitSeconds, FightSeconds, FishPosition = .5, ControlPosition = .5,
            ControlVelocity, CatchProgress, LineTension, MotionSeed;
        public string Spotter, NetHelper, ReelHelper, LastHelper;
        public double HelpUntil;
        public int MechanicsVersion = 3;
        public string[] GiftedPeople = Array.Empty<string>();
        public FishingState Copy()
        {
            var copy = (FishingState)MemberwiseClone();
            copy.Baits = Baits?.ToArray() ?? new[] { 0, 0, 0 };
            copy.GiftedPeople = GiftedPeople?.ToArray() ?? Array.Empty<string>(); return copy;
        }
    }
    public sealed partial class GameSession
    {
        public const string FishingVenueId = "life_fishing";
        public const string FishingAttendantId = "resident_luqiao";
        private const double FishingProgressGainPerSecond = .291525;
        private const double FishingProgressLossPerSecond = .19;
        private FishingState _fishing;
        private int _fishingExperience, _fishCaughtTotal;
        public FishingState CurrentFishing => _fishing?.Copy();
        public int FishingLevel => Math.Min(10, _fishingExperience / 5);
        public int FishCaughtTotal => _fishCaughtTotal;
        public static bool IsInteractiveFishingActivity(CityActivity activity) => activity?.VenueId == FishingVenueId
            && (activity.DefinitionId == "fishing" || activity.DefinitionId == "social_59" || activity.DefinitionId == "social_60" || activity.DefinitionId == "social_61");
        public bool FishingActive => _fishing != null && _fishing.Phase != FishingPhase.Ended
            && CurrentPlace?.Id == FishingVenueId && RunningCityActivity?.Id == _fishing.ActivityId && IsInteractiveFishingActivity(RunningCityActivity);
        public string FishingHint => !FishingActive ? "请到钓场选择一次垂钓服务。"
            : _fishing.Phase == FishingPhase.Charging ? "按住蓄力，松开甩竿；力度越大，落点越远。"
            : _fishing.Phase == FishingPhase.Casting ? "鱼线飞出，等待浮漂落水。"
            : _fishing.Phase == FishingPhase.Waiting ? "观察浮漂，咬钩后按一下提竿！"
            : _fishing.Phase == FishingPhase.Bite ? "咬钩了！立即按下提竿！"
            : _fishing.Phase == FishingPhase.Fighting ? "按住收线让绿区上升，松开放线让绿区下降；跟住鱼，注意张力。"
            : _fishing.Phase == FishingPhase.Landed ? "鱼已上岸，选择带走、放生或赠送。"
            : "选钓位和鱼饵，按住操作键蓄力，松开甩竿。";
        public double FishingControlSize => .24 + FishingLevel * .008
            + (_fishing?.Spot == _fishing?.Bait ? .025 : 0)
            + (RunningCityActivity?.Choices.Contains("fishing-advice") == true ? .02 : 0);
        public string[] FishingCompanions => FishingActive ? RunningCityActivity.Participants.Select(p => p.PersonId)
            .Where(person => CitySamePlace(person) && (HasGreeted(person) || IsCircleVisit(RunningCityActivity)
                || RunningCityActivity.SourceId?.StartsWith("walk-in:", StringComparison.Ordinal) == true)).ToArray()
            : Array.Empty<string>();

        private void StartFishingActivity(CityActivity activity)
        {
            if (!IsInteractiveFishingActivity(activity)) return;
            _fishing = new FishingState { ActivityId = activity.Id, Phase = FishingPhase.Ready,
                Message = "本次包含租杆及 12 份鱼饵：面饵 6、蚯蚓 4、小鱼饵 2。" };
            MoveToFishingSpot(activity, 0);
        }
        private void EndFishingActivity(CityActivity activity)
        {
            if (_fishing?.ActivityId != activity.Id) return;
            _fishing.Phase = FishingPhase.Ended; _fishing.PendingFishId = null;
            _fishing.SetMessageCopy($"本场结束，共钓获 {_fishing.Catches} 条；已带走的鱼保留在背包。");
            activity.FishingTotals = new[] { _fishing.Casts, _fishing.Catches, _fishing.Kept, _fishing.Released, _fishing.Gifts };
            activity.EventSettlementNote = (activity.EventSettlementNote ?? "") + "\n" + activity.FishingSummaryCopy;
        }
        public void CloseFishingInterface()
        {
            if (_fishing?.Phase == FishingPhase.Charging) { _fishing.Phase = FishingPhase.Ready; _fishing.CastPower = 0; }
            if (_fishing?.Phase == FishingPhase.Fighting) LoseFishingFish("中断控线，鱼脱钩了。");
        }
        private void MoveToFishingSpot(CityActivity activity, int spot)
        {
            var venue = City.GetPlace(FishingVenueId); var door = DoorOf(venue);
            double yaw = venue.Heading * Math.PI / 180;
            double localX = new[] { -.10, .12, .34 }[spot] * venue.Width;
            double localZ = venue.Depth * .29;
            MapPoint Anchor(int seat) => new MapPoint(door.X + (localX + seat * .7) * Math.Cos(yaw) + localZ * Math.Sin(yaw),
                door.Y - (localX + seat * .7) * Math.Sin(yaw) + localZ * Math.Cos(yaw));
            var anchor = Anchor(0);
            long now = Clock.Now.TotalMinutes;
            activity.PlayerVenueRoute = new CityRoute
            {
                IntentId = activity.Id + ":fish:0", TargetPlaceId = venue.Id, Transport = VehicleKind.Walk, Nodes = Array.Empty<string>(),
                DepartMinute = now, ArriveMinute = now, X = new[] { anchor.X, anchor.X }, Y = new[] { anchor.Y, anchor.Y }, Meters = new[] { 0d }
            };
            for (int i = 0; i < activity.Participants.Length; i++)
            {
                var participant = activity.Participants[i]; var person = CityPersonState(participant.PersonId);
                if (person == null) continue;
                var seat = Anchor(i + 1);
                person.Route = null;
                person.LocationPlaceId = venue.Id;
                person.X = seat.X; person.Y = seat.Y;
                participant.IntentId = null;
                person.TaskLabel = "在钓位一起垂钓";
            }
        }
        public bool SelectFishingSpot(int spot)
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Ready || spot < 0 || spot >= 3) return false;
            if (_fishing.Spot == spot) return true;
            _fishing.Spot = spot; MoveToFishingSpot(RunningCityActivity, spot);
            _fishing.SetMessageCopy($"已换到{FishingCatalog.Spots[spot]}。"); return true;
        }
        public bool SelectFishingBait(int bait)
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Ready || bait < 0 || bait >= 3) return false;
            _fishing.Bait = bait; return true;
        }
        public string FishingCastBlocker => !FishingActive ? "请先到场开始垂钓服务"
            : _fishing.Phase != FishingPhase.Ready ? "请先处理当前鱼口或鱼获"
            : ManualAttemptsLeft == 0 ? "本场抛竿次数已用完，请结算"
            : _fishing.Baits[_fishing.Bait] <= 0 ? "这种鱼饵已经用完，可换饵或购买补充"
            : Player.Energy < 5 ? "精力不足，请先休息" : null;
        public bool BeginFishingCast()
        {
            if (FishingCastBlocker is string reason) return Fail(reason);
            _fishing.Phase = FishingPhase.Charging; _fishing.PhaseSeconds = 0; _fishing.CastPower = 0;
            return true;
        }
        public bool ReleaseFishingCast()
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Charging) return false;
            _fishing.CastDistance = 4 + 26 * _fishing.CastPower;
            _fishing.Baits[_fishing.Bait]--; _fishing.Casts++; Player.SpendEnergy(2);
            int wait = Random.Next(8, 13) - (_fishing.Spot == _fishing.Bait ? 2 : 0);
            _fishing.WaitSeconds = wait * .5;
            _fishing.SpeciesRoll = Random.Next(0, 10000); _fishing.MotionSeed = Random.Next(0, 10000) / 100.0;
            _fishing.Phase = FishingPhase.Casting; _fishing.PhaseSeconds = 0;
            _fishing.SetMessageCopy($"甩出 {_fishing.CastDistance:0.0} 米，消耗一份{FishingCatalog.Baits[_fishing.Bait]}。");
            return true;
        }
        public bool HookFishingFish()
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Bite) return false;
            _fishing.PendingFishId = FishingCatalog.Pick(_fishing.CastDistance, _fishing.Spot, _fishing.Bait, _fishing.SpeciesRoll).Id;
            _fishing.Phase = FishingPhase.Fighting; _fishing.PhaseSeconds = 0; _fishing.FightSeconds = 0;
            _fishing.ControlPosition = .5; _fishing.ControlVelocity = 0; _fishing.FishPosition = .5;
            _fishing.CatchProgress = .3; _fishing.LineTension = .15;
            var friends = FishingCompanions;
            _fishing.LastHelper = null;
            _fishing.Spotter = friends.FirstOrDefault(id => FishingRole(id) == "watch");
            _fishing.NetHelper = friends.FirstOrDefault(id => FishingRole(id) == "net");
            _fishing.ReelHelper = friends.FirstOrDefault(id => FishingRole(id) == "reel");
            _fishing.SetMessage("鱼在挣扎！让绿区跟住鱼，张力太高就松手放线。"); return true;
        }
        public static string FishingRole(string id) => id switch
        {
            "life_ming" or "life_maker" or "life_creator" or "lin" => "reel",
            "res_coder" or "resident_ningxi" or "life_designer" or "qiao" => "watch",
            "res_grandpa" or "res_pharm" or "life_chef" => "net",
            _ => Pastimes.TryGetValue(id, out var hobby) ? hobby.Game switch
            {
                "ktv" or "bar" => "watch", "oldmarket_visit" or "leisure_claw" => "reel",
                "dinner" => "net", _ => "rival"
            } : "rival"
        };

        // At most one intervention per companion per cast. Neither help lands the fish.
        private static void TryFishingAssist(FishingState f)
        {
            if (f.LastHelper != null && f.HelpUntil > f.FightSeconds) return;
            if (f.ReelHelper != null && (f.LineTension >= .68 || f.LineTension >= .32
                && f.ControlPosition > f.FishPosition + .22 && f.CatchProgress < .22))
            {
                f.LastHelper = f.ReelHelper;
                f.ReelHelper = null;
                f.LineTension = .15;
                f.ControlVelocity = Math.Min(0, f.ControlVelocity);
                if (f.ControlPosition > f.FishPosition) f.ControlPosition = f.FishPosition;
            }
            else if (f.CatchProgress < .12 && f.NetHelper != null)
            {
                f.LastHelper = f.NetHelper;
                f.NetHelper = null;
                f.CatchProgress = .28;
                f.ControlPosition = f.FishPosition;
                f.ControlVelocity = 0;
            }
            else return;
            f.HelpUntil = f.FightSeconds + 1.65;
        }

        // Real seconds, independent of the world's clock speed. No random success roll.
        public void AdvanceFishingInteraction(double seconds, bool reelHeld)
        {
            if (!FishingActive || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return;
            double remaining = Math.Min(seconds, 1);
            while (remaining > .000001)
            {
                double dt = Math.Min(.02, remaining); remaining -= dt;
                _fishing.PhaseSeconds += dt;
                if (_fishing.Phase == FishingPhase.Charging)
                {
                    double cycle = _fishing.PhaseSeconds * .72 % 2;
                    _fishing.CastPower = cycle <= 1 ? cycle : 2 - cycle;
                }
                else if (_fishing.Phase == FishingPhase.Casting && _fishing.PhaseSeconds >= .8)
                { _fishing.Phase = FishingPhase.Waiting; _fishing.PhaseSeconds = 0; }
                else if (_fishing.Phase == FishingPhase.Waiting && _fishing.PhaseSeconds >= _fishing.WaitSeconds)
                {
                    _fishing.Phase = FishingPhase.Bite;
                    _fishing.PhaseSeconds = 0;
                    _fishing.SetMessage(FishingHint);
                }
                else if (_fishing.Phase == FishingPhase.Bite && _fishing.PhaseSeconds >= FishingState.BiteWindowSeconds)
                    LoseFishingFish("提竿太迟，鱼吐出了钩；这一份鱼饵已经用掉。");
                else if (_fishing.Phase == FishingPhase.Fighting)
                {
                    _fishing.FightSeconds += dt;
                    var fish = FishingCatalog.Get(_fishing.PendingFishId);
                    double target = fish.Target(_fishing.FightSeconds, _fishing.MotionSeed);
                    double speed = fish.Speed(_fishing.FightSeconds, _fishing.MotionSeed);
                    _fishing.FishPosition += Math.Max(-dt * speed, Math.Min(dt * speed, target - _fishing.FishPosition));
                    _fishing.ControlVelocity = Math.Max(-.5, Math.Min(.5, _fishing.ControlVelocity + (reelHeld ? 1.3 : -1.05) * dt));
                    double half = FishingControlSize / 2;
                    _fishing.ControlPosition = Math.Max(half, Math.Min(1 - half, _fishing.ControlPosition + _fishing.ControlVelocity * dt));
                    if (_fishing.ControlPosition <= half || _fishing.ControlPosition >= 1 - half) _fishing.ControlVelocity = 0;
                    bool inside = Math.Abs(_fishing.FishPosition - _fishing.ControlPosition) <= half;
                    double progressRate = inside ? FishingProgressGainPerSecond : -FishingProgressLossPerSecond;
                    _fishing.CatchProgress = Math.Max(0, Math.Min(1, _fishing.CatchProgress + dt * progressRate));
                    _fishing.LineTension = Math.Max(0, Math.Min(1, _fishing.LineTension + dt * (reelHeld ? (inside ? .045 : .17) : -.22)));
                    TryFishingAssist(_fishing);
                    if (_fishing.LineTension >= 1) LoseFishingFish("收线太猛，鱼线拉断了；适时松开放线再试。");
                    else if (_fishing.CatchProgress <= 0 || _fishing.FightSeconds >= 60) LoseFishingFish("没有跟住鱼的挣扎，鱼脱钩了。");
                    else if (_fishing.CatchProgress >= 1) LandFishingFish();
                }
            }
        }
        private void LandFishingFish()
        {
            var fish = FishingCatalog.Get(_fishing.PendingFishId);
            if (fish.Kg > (FishingCatalog.Get(_fishing.BiggestFishId)?.Kg ?? 0)) _fishing.BiggestFishId = fish.Id;
            _fishing.Phase = FishingPhase.Landed; _fishing.Catches++; _fishCaughtTotal++; _fishingExperience += 2;
            _fishing.SetMessageCopy($"钓到{fish.Name} · {fish.Rarity} · {fish.Kg:0.##} 千克 · 回收 ¥{fish.SalePrice}");
        }
        private void LoseFishingFish(string reason)
        {
            _fishing.Phase = FishingPhase.Ready; _fishing.PendingFishId = null; _fishing.SetMessage(reason);
        }
        public bool KeepCaughtFish()
        {
            var fish = FishingActive && _fishing.Phase == FishingPhase.Landed ? FishingCatalog.Get(_fishing.PendingFishId) : null;
            if (fish == null) return false;
            if (!CanCarry(fish.Kg)) return false;
            Backpack.Food.AddIngredient(fish.Id, 1); _fishing.Kept++; ApplyCargoLimit();
            FinishFishDisposition($"已把{fish.Name}放入背包食材，可做饭、储存、送人或到钓场回收。"); return true;
        }
        public bool ReleaseCaughtFish()
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Landed) return false;
            _fishing.Released++; Player.Mood = Math.Min(100, Player.Mood + 1);
            FinishFishDisposition($"鱼已放回水中，心情 +1。"); return true;
        }
        public bool ReceivedFishRecently(string personId)
        {
            var days = Npcs.Get(personId) != null ? _giftDays : _staffGiftDay;
            return _fishing?.GiftedPeople?.Contains(personId) == true
                || days.TryGetValue(personId, out int last) && Clock.Today.TotalDays - last < 3;
        }

        public bool GiveCaughtFish(string personId)
        {
            var fish = FishingActive && _fishing.Phase == FishingPhase.Landed ? FishingCatalog.Get(_fishing.PendingFishId) : null;
            if (fish == null || !FishingCompanions.Contains(personId)) return false;
            var days = Npcs.Get(personId) != null ? _giftDays : _staffGiftDay;
            if (ReceivedFishRecently(personId))
                return Fail("这位同行者最近已收过礼物，换位同行者或自行带走。" );
            days[personId] = Clock.Today.TotalDays;
            _fishing.GiftedPeople = _fishing.GiftedPeople.Concat(new[] { personId }).ToArray();
            AwardCityActivityRelation(RunningCityActivity, personId, Math.Min(5, 2 + fish.SalePrice / 200));
            RememberSocial(personId, "在青湾垂钓场当面收到你钓到的" + fish.Name + "。" );
            _fishing.Gifts++; FinishFishDisposition($"已把{fish.Name}送给{CityPerson(personId)?.Name}，不会再加入背包。"); return true;
        }
        private void FinishFishDisposition(FormattableString message)
        {
            _fishing.PendingFishId = null; _fishing.Phase = FishingPhase.Ready; _fishing.SetMessageCopy(message);
        }
        public bool BuyFishingBait(int bait)
        {
            if (!FishingActive || _fishing.Phase != FishingPhase.Ready || bait < 0 || bait >= 3) return false;
            int price = bait == 0 ? 100 : bait == 1 ? 200 : 500;
            if (!Ledger.TryDebit(Clock.Today, "钓鱼补饵", Money.FromYuan(price), FishingCatalog.Baits[bait] + " ×5")) return Fail("补饵现金不足");
            _fishing.Baits[bait] += 5; return true;
        }
        public bool SellFishingCatch(string fishId, int count)
        {
            var fish = FishingCatalog.Get(fishId);
            if (fish == null || count <= 0 || CurrentPlace?.Id != FishingVenueId || !IsPlaceOpen(CurrentPlace)
                || IsGameOver || Racing || IsWorking || FishingActive && _fishing.Phase != FishingPhase.Ready) return false;
            if (Backpack.Food.IngredientCount(fishId) < count) return Fail("背包里没有这么多鱼获");
            int remaining = count;
            foreach (var batch in Backpack.Food.Ingredient.Where(b => b.Id == fishId).ToArray())
            { int take = Math.Min(remaining, batch.Count); batch.Count -= take; remaining -= take; if (batch.Count == 0) Backpack.Food.Ingredient.Remove(batch); }
            Ledger.Credit(Clock.Today, "鱼获出售", Money.FromYuan((long)fish.SalePrice * count), fish.Name + " ×" + count);
            ApplyCargoLimit(); return true;
        }
        private void SaveFishing(SaveData data)
        {
            data.fishing = _fishing?.Copy(); data.fishingExperience = _fishingExperience; data.fishCaughtTotal = _fishCaughtTotal;
        }
        private void RestoreFishing(SaveData data)
        {
            _fishing = data.fishing?.Copy();
            _fishingExperience = Math.Max(0, data.fishingExperience); _fishCaughtTotal = Math.Max(0, data.fishCaughtTotal);
            if (_fishing != null && (_fishing.Baits.Length != 3 || !_cityActivities.Any(a => a.Id == _fishing.ActivityId && a.Active && IsInteractiveFishingActivity(a))))
                _fishing = null;
            if (_fishing != null)
            {
                _fishing.Spot = Math.Max(0, Math.Min(2, _fishing.Spot)); _fishing.Bait = Math.Max(0, Math.Min(2, _fishing.Bait));
                for (int i = 0; i < 3; i++) _fishing.Baits[i] = Math.Max(0, _fishing.Baits[i]);
                if (_fishing.MechanicsVersion < 2 && _fishing.Phase != FishingPhase.Landed) _fishing.Phase = FishingPhase.Ready;
                if (_fishing.MechanicsVersion < 3 && (_fishing.Phase == FishingPhase.Waiting || _fishing.Phase == FishingPhase.Bite)) _fishing.SpeciesRoll *= 100;
                _fishing.MechanicsVersion = 3;
                if (_fishing.WaitSeconds <= 0 && _fishing.Phase is FishingPhase.Casting or FishingPhase.Waiting)
                {
                    _fishing.WaitSeconds = 3;
                    if (_fishing.Phase == FishingPhase.Waiting) _fishing.PhaseSeconds = 0;
                }
                if (_fishing.Phase == FishingPhase.Charging) _fishing.Phase = FishingPhase.Ready;
                if ((_fishing.Phase == FishingPhase.Landed || _fishing.Phase == FishingPhase.Fighting) && FishingCatalog.Get(_fishing.PendingFishId) == null) _fishing.Phase = FishingPhase.Ready;
            }
            var running = RunningCityActivity;
            if (!IsInteractiveFishingActivity(running)) return;
            if (_fishing == null) StartFishingActivity(running);
            else if (running.PlayerVenueRoute?.ArriveMinute > Clock.Now.TotalMinutes) MoveToFishingSpot(running, _fishing.Spot);
        }
    }
    public sealed partial class SaveData
    {
        public FishingState fishing;
        public int fishingExperience, fishCaughtTotal;
    }
}
