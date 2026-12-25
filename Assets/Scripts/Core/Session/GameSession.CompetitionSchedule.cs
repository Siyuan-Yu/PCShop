using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private int _competitionPlanningMonth = -1;
        private CityCompetition _activeMarketCompetition;
        private static readonly string[] BossTraits = { "爱面子", "务实", "爱玩", "爱钱" };
        private static readonly string[] BossHobbies = { "park_walk", ParkRowingActivityId, "dinner", "leisure_billiards" };
        private readonly HashSet<string> _competitionOpenings = new HashSet<string>();
        private readonly HashSet<string> _competitionPreparingOpenings = new HashSet<string>();

        public sealed class CompetitionBoss
        {
            public string Id, PlaceId, Role, Hobby;
            public int Tier, Preference;
            public string Trait => BossTraits[Preference];
            public int Reference => CityCompetitionRules.ReferenceScores[Tier];
        }

        public (string Stat, string Value, string Impression, int[] Odds) CompetitionProspects(CityCompetition competition,
            CityActivity outing = null, bool favorite = false)
        {
            var boss = CompetitionOwner(competition);
            var rule = CityCompetitionRules.Get(competition.Kind);
            int charm = Player.Charm, knowledge = Player.Intelligence;
            long treat = outing?.PlayerTreat == true ? Math.Max(0, outing.EntryCostCents / 100) : 0;
            var (stat, value, score) = boss.Preference switch
            {
                0 => ("魅力", charm.ToString(), charm),
                1 => ("见识", knowledge.ToString(), knowledge),
                2 => charm >= knowledge ? ("魅力", charm.ToString(), charm) : ("见识", knowledge.ToString(), knowledge),
                _ => ("请客花费与魅力", outing == null ? $"魅力 {charm}" : $"这次请客 ¥{treat:N0} · 魅力 {charm}",
                    Math.Min(1000, (int)Math.Min(int.MaxValue, treat / CityCompetitionRules.TreatYuanPerPoint)) + charm / 2)
            };
            int adjusted = score + (favorite ? CityCompetitionRules.FavoriteActivityBonus : 0)
                + (outing?.PlayerTreat == true ? CityCompetitionRules.TreatBonus : 0);
            int steps = Math.Max(-3, Math.Min(3, (adjusted - boss.Reference) / 10));
            int first = Math.Max(10, Math.Min(100, rule.Odds[0] - 8 * steps));
            int second = Math.Max(0, Math.Min(100 - first, rule.Odds[1] + 5 * steps));
            return (stat, value, score < boss.Reference ? "印象一般" : score < boss.Reference + 20 ? "印象不错" : "印象出色",
                new[] { first, second, 100 - first - second });
        }

        private static uint CompetitionHash(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text) hash = unchecked((hash ^ c) * 16777619);
            return hash;
        }

        public CompetitionBoss CompetitionOwner(CityCompetition competition)
        {
            var rule = CityCompetitionRules.Get(competition.Kind);
            if (rule?.Request == null || !City.HasPlace(competition.ObjectId)) return null;
            var place = City.GetPlace(competition.ObjectId);
            uint seed = CompetitionHash(place.Id);
            string existing = competition.Kind == "rent" ? Npcs.Landlady
                : CityPerson(Npcs.Jie)?.WorkId == place.Id ? Npcs.Jie : null;
            return new CompetitionBoss
            {
                Id = existing ?? "market-owner:" + place.Id, PlaceId = place.Id, Role = rule.Channel + "老板",
                Preference = competition.Kind == "rent" ? 1 : (int)(seed % 4),
                Tier = (int)((seed >> 8) % 3), Hobby = BossHobbies[(int)((seed >> 16) % (uint)BossHobbies.Length)]
            };
        }

        private void EnsureCompetitionOwners()
        {
            foreach (var competition in _cityCompetitions.Where(e => e.Scheduled))
            {
                var boss = CompetitionOwner(competition);
                if (boss == null || _cityExtraDefinitions.ContainsKey(boss.Id) || !boss.Id.StartsWith("market-owner:", StringComparison.Ordinal)) continue;
                var place = City.GetPlace(boss.PlaceId);
                uint hash = CompetitionHash(place.Id);
                const string family = "周许陈沈林顾梁唐秦徐罗贺";
                string[] given = { "启明", "景安", "亦宁", "文远", "立秋", "嘉禾", "向岚", "知遇", "书原", "明川", "淮星" };
                var hobby = CityLifeCatalog.Activity(boss.Hobby);
                var home = City.OfKind(PlaceKind.Home).FirstOrDefault(p =>
                    p.Tier == place.Tier && !p.InitiallyVacant && p.Id != Home.Id) ?? Home;
                var definition = new CityPersonDefinition
                {
                    Id = boss.Id, Name = family[(int)(hash % (uint)family.Length)] + given[(int)((hash >> 4) % (uint)given.Length)],
                    Role = boss.Role, HomeId = home.Id, WorkId = place.Id, WorkStart = 9 * 60, WorkEnd = 17 * 60,
                    Interest = boss.Hobby, LeisurePlaces = hobby != null && City.HasPlace(hobby.VenueId) ? new[] { hobby.VenueId } : null,
                    Topics = new[] { "白天我通常在店里，有事可以到店里聊。", $"忙完以后我常去{hobby?.Name ?? "散步"}。" }
                };
                _cityExtraDefinitions[boss.Id] = definition;
                if (_cityPeople.ContainsKey(boss.Id)) continue;
                var owner = new CityPersonState
                {
                    PersonId = boss.Id, HomePlaceId = home.Id, Address = home.Name, WorkPlaceId = place.Id
                };
                _cityPeople[boss.Id] = owner;
                bool working = AuthoredCityWorkAt(owner, Clock.Now.TotalMinutes) && IsPlaceOpen(place);
                var start = working ? place : home;
                var position = StandOf(start);
                owner.LocationPlaceId = start.Id;
                owner.X = position.X;
                owner.Y = position.Y;
                owner.Task = working ? CityPersonTask.Working : CityPersonTask.Home;
            }
        }

        private bool EligibleCompetitionShop(OwnedShop shop) =>
            shop != null && shop.Rented && (IsSpecialBusiness(shop) ? SpecialFitGap(shop) == null : !shop.Sim.NotFitted) && !IsDedicatedVenue(shop.Place)
            && (RetailShopTypes.All.Contains(shop.RetailKind) || IsSpecialBusiness(shop));

        private bool IsScheduledCompetitionRelevant(CityCompetition competition)
        {
            var shop = ShopAt(competition.ShopId);
            if (!EligibleCompetitionShop(shop) || shop.RetailKind != competition.RetailKind) return false;
            var rule = CityCompetitionRules.Get(competition.Kind);
            if (rule == null) return false;
            if (competition.RivalPlaceId != null && !PromotionRivalStillTrading(competition)) return false;
            if (competition.SupplierId != null && (!City.HasPlace(competition.SupplierId)
                || IsVacant(City.GetPlace(competition.SupplierId)) || IsMyShop(City.GetPlace(competition.SupplierId))
                || VentureAt(competition.SupplierId) != null)) return false;
            if (rule.Eligibility == "staff" && !competition.StartApplied)
                return Employees.Any(row => row.Shop == shop && row.Person.Id == competition.EmployeeId);
            return rule.Eligibility != "lease" || !shop.OwnsProperty && shop.Lease?.Rent.IsPositive == true
                && competition.LeaseSignedDay == shop.Lease.SignedDay;
        }

        private IEnumerable<CityCompetition> CompetitionCandidates(OwnedShop shop, CompetitionRule rule, int firstDay, int lastDay)
        {
            var place = shop.Place;
            var rival = rule.Id == "opening" ? CompetitionOpeningVenue(shop)
                : rule.Eligibility is "rival" or "staff" or "rival-supply" ? LocalPromotionRival(shop) : null;
            if ((rule.Eligibility is "rival" or "staff" or "rival-supply") && rival == null) yield break;
            if (rule.Id == "opening" && _cityCompetitions.Any(e => e.Kind == "opening" && e.RivalPlaceId == rival.Id)) yield break;
            var employee = rule.Eligibility == "staff" ? Employees.Where(row => row.Shop == shop)
                .OrderBy(row => row.Person.Wellbeing?.Satisfaction ?? 50).FirstOrDefault()?.Person : null;
            if (rule.Eligibility == "staff" && employee == null) yield break;
            bool lease = rule.Eligibility == "lease";
            if (lease && (shop.OwnsProperty || shop.Lease?.Rent.IsPositive != true)) yield break;

            PurchaseOffer[] offers = rule.Eligibility is "supply" or "rival-supply"
                ? EmployeePurchaseCatalog().Where(o => CompetitionOfferFitsShop(shop, o))
                    .OrderByDescending(o => CompetitionStock(shop, o.Id)).ThenBy(o => o.Price.Cents)
                    .ThenBy(o => o.Source.Id, StringComparer.Ordinal)
                    .GroupBy(o => o.Source.Id).Select(group => group.First()).ToArray()
                : new PurchaseOffer[] { null };
            string product = rule.Id == "promotion" ? EventShelfProducts(shop).OrderByDescending(item => item.Count).FirstOrDefault()?.Id
                ?? (shop.RetailKind == "computer" ? PartCatalog.All[0].Id
                    : Gifts.Available.FirstOrDefault(g => RetailShopTypes.Sells(shop.RetailKind, g.Id))?.Id) : null;
            if (rule.Id == "promotion" && product == null) yield break;
            foreach (var offer in offers)
            {
                string target = rival?.Id ?? offer?.Source.Id
                    ?? (lease ? CityPersonState(Npcs.Landlady)?.WorkPlaceId ?? CityPerson(Npcs.Landlady)?.WorkId : null)
                    ?? place.Id;
                for (int day = firstDay; day <= lastDay; day++)
                {
                    if (lease && !CommercialRentDue(shop.Lease, day)) continue;
                    if (_cityCompetitions.Any(e => !e.Cancelled && (e.Kind == rule.Id && Math.Abs(day - e.StartDay) < CityCompetitionRules.TypeCooldown
                        || (e.ObjectId == target || offer != null && (e.SupplierId == offer.Source.Id || e.ObjectId == offer.Source.Id) || e.SupplierId == target)
                            && Math.Abs(day - e.StartDay) < CityCompetitionRules.TargetCooldown))) continue;
                    yield return new CityCompetition
                    {
                        Scheduled = true, Kind = rule.Id, ShopId = place.Id, RetailKind = shop.RetailKind, ObjectId = target,
                        RivalPlaceId = rival?.Id,
                        RivalName = rule.Id == "opening" ? rival.Name + " · 新开" + RetailShopTypes.Name(shop.RetailKind) : rival?.Name,
                        SupplierId = offer?.Source.Id,
                        ProductId = product ?? offer?.Id, StartDay = day, EmployeeId = employee?.Id, LeaseSignedDay = shop.Lease?.SignedDay ?? -1
                    };
                }
            }
        }

        private Place CompetitionOpeningVenue(OwnedShop shop)
        {
            if (shop.RetailKind is not ("computer" or "clothing" or "models" or PetShopCatalog.ShopKind)) return null;
            return City.Places.Where(place => CompetitionNeighbors(shop.Place).Contains(place.Id)
                    && IsVacant(place) && !IsPendingShop(place) && PropertyAt(place.Id) == null
                    && !_competitionPreparingOpenings.Contains(place.Id) && !_competitionOpenings.Contains(place.Id))
                .OrderBy(place => DistanceCity(StandOf(shop.Place), StandOf(place)))
                .ThenBy(place => place.Id, StringComparer.Ordinal).FirstOrDefault();
        }

        private void ApplyCompetitionOpening(CityCompetition competition)
        {
            if (competition.Kind != "opening" || competition.StartApplied) return;
            competition.StartApplied = true;
            _competitionOpenings.Add(competition.RivalPlaceId);
            _competitionPreparingOpenings.Remove(competition.RivalPlaceId);
            _vacant.Remove(competition.RivalPlaceId);
            _listings.RemoveAll(listing => listing.PlaceId == competition.RivalPlaceId);
        }

        public string CompetitionOwnerAt(Place place) => place == null ? null : _cityCompetitions
            .Where(e => e.Scheduled && !e.Cancelled && e.ObjectId == place.Id)
            .Select(CompetitionOwner).Where(boss => boss != null && CitySamePlace(boss.Id)).Select(boss => boss.Id).FirstOrDefault();

        private string CompetitionPreferredGift(string ownerId)
        {
            if (!ownerId.StartsWith("market-owner:", StringComparison.Ordinal)) return null;
            var hobby = CityPerson(ownerId)?.Interest;
            return hobby is "park_walk" or ParkRowingActivityId ? "flower_sun" : hobby == "dinner" ? Gifts.Snack : Gifts.CigHi;
        }

        private bool CompetitionOfferFitsShop(OwnedShop shop, PurchaseOffer offer) =>
            shop.RetailKind == "computer" ? offer.Kind == PurchaseGoodsKind.Part
                : offer.Kind == PurchaseGoodsKind.Gift && !IsFarmFishWholesale(offer.Source, offer.Id)
                    && (shop.RetailKind == "restaurant" ? offer.Source.Business == FarmBusiness
                        : RetailShopTypes.Sells(shop.RetailKind, offer.Id));

        private static int CompetitionStock(OwnedShop shop, string product) => PartCatalog.Exists(product)
            ? shop.Sim.Stock.CountAll(PartCatalog.Get(product)) : shop.Sim.Stock.GoodsCount(product);

        private void PlanCityCompetitions(int day)
        {
            int planningMonth = day / GameDate.DaysPerMonth;
            if (_competitionPlanningMonth == planningMonth) return;
            var shops = MyShops.Where(EligibleCompetitionShop).OrderBy(shop => shop.Place.Id, StringComparer.Ordinal).ToArray();
            if (shops.Length == 0) return;
            _competitionPlanningMonth = planningMonth;
            int nextMonth = (planningMonth + 1) * GameDate.DaysPerMonth;
            int first = Math.Max(CityCompetitionRules.EarliestDay, Math.Max(nextMonth, day + GameDate.DaysPerMonth));
            int last = nextMonth + GameDate.DaysPerMonth - 1;
            var random = new GameRandom(Market.CommoditySeed ^ CompetitionHash("competition:" + nextMonth));
            var candidates = (from rule in CityCompetitionRules.All
                              from shop in shops
                              from item in CompetitionCandidates(shop, rule, first, last)
                              select item).ToArray();
            int count = random.Next(0, 100) < CityCompetitionRules.TwoEventChance ? 2 : 1;
            string firstChannel = null;
            for (int i = 0; i < count; i++)
            {
                var available = candidates.Where(item =>
                {
                    var rule = CityCompetitionRules.Get(item.Kind);
                    if (firstChannel == "同行" && rule.Channel == "同行") return false;
                    return !_cityCompetitions.Any(e => !e.Cancelled &&
                        (e.StartDay < item.StartDay + rule.MaxDays && item.StartDay < e.EndDay
                        || e.StartDay >= nextMonth && e.StartDay <= last
                            && Math.Abs(e.StartDay - item.StartDay) < CityCompetitionRules.MinimumSpacing
                        || Math.Abs(e.StartDay - item.StartDay) < CityCompetitionRules.TypeCooldown && e.Kind == item.Kind
                        || Math.Abs(e.StartDay - item.StartDay) < CityCompetitionRules.TargetCooldown
                            && (e.ObjectId == item.ObjectId || e.SupplierId != null && (e.SupplierId == item.SupplierId || e.SupplierId == item.ObjectId)
                                || item.SupplierId != null && item.SupplierId == e.ObjectId)));
                }).ToArray();
                if (available.Length == 0) break;
                var distinctChannel = available.Where(e => CityCompetitionRules.Get(e.Kind).Channel != firstChannel).ToArray();
                if (distinctChannel.Length > 0) available = distinctChannel;
                var kinds = available.Select(e => e.Kind).Distinct().ToArray();
                string kind = kinds[random.Next(0, kinds.Length)];
                available = available.Where(e => e.Kind == kind).ToArray();
                var selected = available[random.Next(0, available.Length)];
                var selectedRule = CityCompetitionRules.Get(kind);
                selected.Id = $"competition:{planningMonth}:{i}";
                selected.EndDay = selected.StartDay + (kind == "rent" ? GameDate.DaysPerWeek : random.Next(selectedRule.MinDays, selectedRule.MaxDays + 1));
                selected.Announced = true;
                selected.EmployeeName = FindEmployee(selected.EmployeeId ?? "")?.Person.Name;
                _cityCompetitions.Add(selected);
                firstChannel ??= selectedRule.Channel;
                if (selected.Kind == "opening") _competitionPreparingOpenings.Add(selected.RivalPlaceId);
                EnsureCompetitionOwners();
                Say($"风声：{selectedRule.Title}，{selected.StartDay - day} 天后");
            }
        }

        public bool CompetitionActive(CityCompetition e) =>
            !e.Ended && !e.Cancelled && e.StartDay <= Clock.Today.TotalDays && Clock.Today.TotalDays < e.EndDay;

        public string CompetitionCounterparty(CityCompetition e) =>
            e.Kind == "road" ? "街道施工方" : e.Kind == "rent" ? "房东" : e.RivalName
                ?? (City.HasPlace(e.ObjectId) ? City.GetPlace(e.ObjectId).Name : "对应供应商");

        public string CompetitionSummary(CityCompetition e)
        {
            var name = ShopAt(e.ShopId) is OwnedShop shop ? ShopTitle(shop) : City.HasPlace(e.ShopId) ? City.GetPlace(e.ShopId).Name : "原受影响门店";
            string product = string.IsNullOrEmpty(e.ProductId) ? "" : " · " + new EventStock { Id = e.ProductId }.Name;
            return $"{CompetitionCounterparty(e)}{product} · 受影响门店：{name}"
                + (string.IsNullOrEmpty(e.EmployeeName) ? "" : " · " + e.EmployeeName);
        }

        public string CompetitionStatus(CityCompetition e)
        {
            int day = Clock.Today.TotalDays;
            return e.Ended ? "已结束" : CompetitionActive(e) ? $"还剩 {e.EndDay - day} 天"
                : $"{e.StartDay - day} 天后开始 · 持续 {e.EndDay - e.StartDay} 天";
        }

        public string CompetitionPreparations(CityCompetition e) => string.Join("、",
            e.Preparations.Select(preparation => $"{preparation.Name}：{CityCompetitionRules.GradeName(preparation.Grade)}"));

        private static double CompetitionMitigation(CityCompetition e)
        {
            var strengths = e.Preparations.Select(preparation => CityCompetitionRules.MitigationFor(preparation.Grade))
                .Append(e.FriendlyMitigation ? CityCompetitionRules.FriendlyMitigation : 0).OrderByDescending(value => value).Take(2).ToArray();
            return Math.Min(CityCompetitionRules.MitigationCap, strengths[0] + (strengths.Length > 1 ? strengths[1] * .5 : 0));
        }

        private CompetitionPreparation CompetitionPlan(CityCompetition e, string method) => e.Preparations.FirstOrDefault(p => p.Id == method);

        public string CompetitionMethodBlocker(CityCompetition e, CompetitionMethod method, int level)
        {
            var shop = ShopAt(e.ShopId);
            if (IsGameOver || !e.Scheduled || e.Ended || e.Cancelled || !IsScheduledCompetitionRelevant(e) || Clock.Today.TotalDays >= e.EndDay)
                return "这个安排已结束。";
            if (ShopAuthorityBlocker(shop) is string authority) return authority;
            if (CompetitionPlan(e, method.Id) != null) return "已安排。";
            int investment = method.Levels[level].Investment;
            if (method.Id == "service" && (Flags.Contains("competition:service:" + e.ShopId)
                || _cityCompetitions.Any(old => old.ShopId == e.ShopId && !old.Scheduled && old.Response == "position")))
                return "这家店已永久加强服务。";
            if (method.Id == "service" && !Employees.Any(row => row.Shop == shop)) return "这家店目前没有员工。";
            if (e.Kind == "poach" && e.StartApplied) return "对方已经接触过员工。";
            if (method.Id == "stock" && CompetitionStock(shop, e.ProductId) < investment) return $"门店库存需备足 {investment} 件。";
            if (method.Id == "launch" && EventShelfProducts(shop).Count() < investment) return $"门店需有 {investment} 款在售商品。";
            if (method.Id is "talk" or "reply" && CurrentPlace != shop.Place) return "请到受影响的门店办理。";
            if (method.Id == "talk" && FindEmployee(e.EmployeeId) is EmployeeAssignment worker && !CitySamePlace(PersonIdOf(worker.Person)))
                return "请在员工到店时当面谈。";
            if (method.Id == "alternative")
            {
                var offer = AlternativeCompetitionOffer(shop, e);
                if (offer == null) return "当前没有能接单的同款货源。";
                int quantity = PurchaseMinimum(offer);
                if (offer.StockSpace * quantity > CompetitionFreeStock(shop) + 1e-9) return "目标门店的仓储空间不足。";
            }
            if (method.Id == "renew" && Clock.Today.TotalDays >= e.StartDay) return "本轮续租日期已过。";
            if (!Ledger.CanAfford(CompetitionMethodCost(e, method, level))) return "现金不足。";
            return null;
        }

        private PurchaseOffer AlternativeCompetitionOffer(OwnedShop shop, CityCompetition e) => EmployeePurchaseCatalog()
            .Where(o => o.Id == e.ProductId && o.Source.Id != e.SupplierId && CompetitionOfferFitsShop(shop, o)
                && PurchaseRemaining(o) >= PurchaseMinimum(o))
            .OrderBy(o => o.Price.Cents).ThenBy(o => o.Source.Id, StringComparer.Ordinal).FirstOrDefault();

        private double CompetitionFreeStock(OwnedShop shop)
        {
            double free = 0;
            WithShop(shop, () => free = Math.Max(0, PlayerShop.Stock.FreeSpace - IncomingShopSpace));
            return free;
        }

        private bool OrderCompetitionAlternative(OwnedShop shop, PurchaseOffer offer)
        {
            if (offer == null) return false;
            int count = PurchaseMinimum(offer);
            var gift = Gifts.Get(offer.Id);
            int expiry = gift?.ShelfDays > 0 ? Clock.Today.TotalDays + gift.ShelfDays : -1;
            var courier = new CourierItem { Kind = offer.Kind == PurchaseGoodsKind.Part ? CourierItemKind.Part : CourierItemKind.Goods,
                Id = offer.Id, Count = count, ExpireDay = expiry };
            if (!Ship(shop, "进货", offer.Price * count, "第二货源 · " + offer.Source.Name + " · " + offer.Name, courier, "订购了")) return false;
            if (offer.Kind == PurchaseGoodsKind.Part) RecordStallPurchase(offer.Source, PartCatalog.Get(offer.Id), count);
            else RecordCitySupplierPurchase(offer.Source.Id, offer.Id, count);
            return true;
        }

        public Money CompetitionMethodCost(CityCompetition e, CompetitionMethod method, int level)
        {
            int amount = method.Levels[level].Investment;
            if (method.Id == "alternative" && ShopAt(e.ShopId) is OwnedShop shop && AlternativeCompetitionOffer(shop, e) is PurchaseOffer offer)
                return offer.Price * PurchaseMinimum(offer);
            return method.Id == "renew" ? RentOf(ShopAt(e.ShopId)) * amount
                : method.Paid || method.Id == "flyers" ? Money.FromYuan(amount) : Money.Zero;
        }

        public string CompetitionMethodLevel(CityCompetition e, CompetitionMethod method, int level)
        {
            int amount = method.Levels[level].Investment;
            var cost = CompetitionMethodCost(e, method, level);
            return (cost.IsPositive ? cost + (method.Id == "alternative" ? " 起，另计运费 · " : " · ") : method.Id switch
            {
                "stock" => $"{amount} 件库存 · ", "launch" => $"{amount} 款在售 · ",
                "wage" => $"日薪 +¥{amount} · ", "hours" => $"每天缩短 {amount} 小时 · ", _ => ""
            }) + CityCompetitionRules.GradeName(method.Levels[level].Grade);
        }

        public bool PrepareCompetition(CityCompetition e, string methodId, int level)
        {
            var method = CityCompetitionRules.Get(e.Kind)?.Methods.FirstOrDefault(m => m.Id == methodId);
            if (method == null || level < 0 || level >= method.Levels.Length) return false;
            if (CompetitionMethodBlocker(e, method, level) is string reason) return Fail(reason);
            var shop = ShopAt(e.ShopId);
            var (investment, grade) = method.Levels[level];
            var cost = CompetitionMethodCost(e, method, level);
            var alternative = method.Id == "alternative" ? AlternativeCompetitionOffer(shop, e) : null;
            string target = alternative?.Source.Id;
            if (method.Id == "alternative" && !OrderCompetitionAlternative(shop, alternative)) return false;
            if (method.Id != "alternative" && cost.IsPositive && !Ledger.TryDebit(Clock.Today, method.Id == "renew" ? "房租" : "经营", cost,
                method.Name + " · " + ShopTitle(shop), LedgerAttribution.ForShop(e.ShopId, e.Id + ":" + method.Id, method.Name)))
                return Fail("现金不足。");

            if (method.Id == "service")
            {
                foreach (var employee in Employees.Where(row => row.Shop == shop).Select(row => row.Person).Distinct())
                    IncreaseCompetitionWage(employee, PromotionServiceWageRaise);
                Flags.Add("competition:service:" + e.ShopId);
            }
            if (FindEmployee(e.EmployeeId ?? "") is EmployeeAssignment staff)
            {
                if (method.Id == "wage") IncreaseCompetitionWage(staff.Person, investment);
                if (method.Id == "talk")
                {
                    var state = EnsureEmployeeWellbeing(staff.Person, Clock.Now.TotalMinutes);
                    int gain = Math.Min(5, (int)Math.Max(0, 100 - state.Satisfaction));
                    state.Satisfaction += gain;
                    if (gain > 0) RecordEmployeeChange(state, Clock.Now.TotalMinutes, gain, new[] { "当面沟通留任" });
                }
            }
            if (method.Id is "flyers" or "loyalty")
                _flyerCampaigns.Add(new FlyerCampaign { ShopId = e.ShopId, RetailKind = e.RetailKind,
                    StartDay = Math.Max(e.StartDay, Clock.Today.TotalDays + 1), Remaining = method.Id == "flyers" ? 3 : 2 + grade * 2, HasPromoter = method.Id == "flyers" });
            e.Record(new CompetitionPreparation { Id = method.Id, Name = method.Name, Grade = grade, Investment = investment, Target = target,
                PaidCents = cost.Cents, Day = Clock.Today.TotalDays });
            ApplyCityRetailDemand();
            Say(method.Name + "：" + CityCompetitionRules.GradeName(grade));
            return true;
        }

        private void IncreaseCompetitionWage(Employee employee, int increase)
        {
            var state = EnsureEmployeeWellbeing(employee, Clock.Now.TotalMinutes);
            SetEmployeeDailyWage(employee.Id, (state.PendingWage > 0 ? state.PendingWage : employee.DailyWageYuan) + increase);
        }

        public CityCompetition[] CompetitionOutingTopics(CityActivity activity) => activity?.State == CityActivityPhase.Completed
            && activity.EntryPaid && !activity.CompetitionTalkRead && activity.VenueId == CurrentPlace?.Id
            ? _cityCompetitions.Where(e => e.Scheduled && !e.Ended && !e.Cancelled && e.StartDay >= Clock.Today.TotalDays
                && IsScheduledCompetitionRelevant(e) && CompetitionPlan(e, "boss") == null
                && CompetitionOwner(e) is CompetitionBoss boss
                && activity.Participants.Any(person => person.PersonId == boss.Id && !string.IsNullOrEmpty(person.FarewellLine))).ToArray()
            : Array.Empty<CityCompetition>();

        public void FinishCompetitionOuting(CityActivity activity, CityCompetition e, bool friendship)
        {
            if (!CompetitionOutingTopics(activity).Contains(e)) return;
            activity.CompetitionTalkRead = true;
            if (friendship) AddRelation(CompetitionOwner(e).Id, CityCompetitionRules.OutingFriendshipGain);
        }

        public int TalkCompetition(CityActivity activity, CityCompetition e, bool favorite)
        {
            if (!CompetitionOutingTopics(activity).Contains(e)) return 0;
            var odds = CompetitionProspects(e, activity, favorite).Odds;
            var random = new GameRandom(Market.CommoditySeed ^ CompetitionHash(e.Id + ":" + activity.Id));
            int roll = random.Next(0, 100);
            int grade = roll < odds[0] ? 1 : roll < odds[0] + odds[1] ? 2 : 3;
            e.Record(new CompetitionPreparation { Id = "boss", Name = "找老板谈", Grade = grade, Day = Clock.Today.TotalDays });
            activity.CompetitionTalkRead = true;
            ApplyCityRetailDemand();
            return grade;
        }

        private string CompetitionInvitationCooldown(string personId, long proposed)
        {
            if (!_cityCompetitions.Any(e => e.Scheduled && CompetitionOwner(e)?.Id == personId)) return null;
            long day = proposed / 1440;
            bool conflict = _cityActivities.Any(a => (a.Active || a.State == CityActivityPhase.Completed)
                && a.Participants.Any(p => p.PersonId == personId)
                && Math.Abs((a.ActualEnd >= 0 ? a.ActualEnd : a.ScheduledStart) / 1440 - day) < OutingCooldownDays);
            return conflict ? $"与上一次邀约至少间隔 {OutingCooldownDays} 天" : null;
        }

        private void CompetitionPurchaseFamiliarity(Place place)
        {
            int day = Clock.Today.TotalDays;
            foreach (var e in _cityCompetitions.Where(e => e.Scheduled && !e.Cancelled && e.ObjectId == place.Id))
                if (CompetitionOwner(e) is CompetitionBoss boss && CitySamePlace(boss.Id)
                    && Flags.Add($"competition:buyer:{boss.Id}:{day}"))
                {
                    GreetPerson(boss.Id, false);
                    AddSocialRelation(boss.Id, 1);
                }
        }

        private bool TryRaiseScheduledCompetition(GameDate today, bool busyAtSlot)
        {
            var e = _activeMarketCompetition;
            if (e == null || e.PopupShown || !EventsEnabled || IsGameOver || PendingEvent != null || _sleeping
                || busyAtSlot || CityActivityExclusive || IsWorking || InLayoutHistoryPlace || Trip != null || CityIntent != null)
                return false;
            e.PopupShown = true;
            var rule = CityCompetitionRules.Get(e.Kind);
            var shop = ShopAt(e.ShopId);
            var choices = new List<EventChoice>();
            foreach (var method in rule.Methods)
                for (int index = 0; index < method.Levels.Length; index++)
                {
                    int level = index;
                    if (CompetitionPlan(e, method.Id) != null) continue;
                    choices.Add(Choose(method.Name + " · " + CompetitionMethodLevel(e, method, level), _ =>
                    {
                        bool preparedNow = PrepareCompetition(e, method.Id, level);
                        SettleCompetitionStart(e);
                        return preparedNow ? method.Name + "：" + CityCompetitionRules.GradeName(method.Levels[level].Grade) : "安排未完成。";
                    },
                        _ => CompetitionMethodBlocker(e, method, level) == null, CompetitionMethodBlocker(e, method, level)));
                }
            choices.Add(Choose("先不处理", _ => { SettleCompetitionStart(e); return null; }));
            string prepared = CompetitionPreparations(e);
            var def = ShopIllustratedEvent(new EventDef { Id = "scheduled-" + e.Kind, Title = rule.Title }, shop,
                CompetitionSummary(e) + "\n" + rule.Consequence + "\n" + (prepared.Length == 0 ? "还未做准备。" : "已准备 · " + prepared),
                new EventCgFrame(e.RivalPlaceId != null ? "rival" : "procurement", EventCgProp.Sale), choices.ToArray());
            Raise(def, today);
            return PendingEvent != null;
        }
    }
}
