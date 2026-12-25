using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // An order is for N complete sets. Never change the contents or quoted price after a customer asks.
        private (GiftDef left, GiftDef right) ShopPair(OwnedShop shop)
        {
            if (shop.RetailKind is not ("clothing" or "models")) return default;
            var goods = shop.Sim.GoodsOnShelves().Where(x => x.Value > 0 && RetailShopTypes.Sells(shop.RetailKind,x.Key))
                .Select(x => Gifts.Get(x.Key)).Where(x => x != null).Distinct()
                .OrderByDescending(x => shop.Sim.Stock.GoodsCount(x.Id)).ThenBy(x => x.Id,StringComparer.Ordinal).ToArray();
            for (int i = 0; i < goods.Length; i++)
            for (int j = i + 1; j < goods.Length; j++)
            {
                var a = goods[i]; var b = goods[j];
                if (a.Id == b.Id) continue;
                if (shop.RetailKind == "models" ? !string.IsNullOrEmpty(a.ModelSeries) && a.ModelSeries == b.ModelSeries
                    : ClothingProducts.IsClothing(a.Id) && ClothingProducts.IsClothing(b.Id)
                      && ClothingProducts.IsInSeason(a.Id,Clock.Now.TotalMinutes) && ClothingProducts.IsInSeason(b.Id,Clock.Now.TotalMinutes))
                    return (a,b);
            }
            return default;
        }

        public string DisplayPairHint(OwnedShop shop)
        {
            if (shop == null || shop.RetailKind is not ("clothing" or "models")) return null;
            var pair = ShopPair(shop);
            if (pair.left != null) return $"熟人团购可成套订 · {pair.left.Name} ＋ {pair.right.Name}";
            return shop.RetailKind == "models" ? "同系列两款一起上架，同好会可成套订。" : "两款当季服装一起上架，演出队可成套订。";
        }

        private void SpecializeFriendQuote(CityReferralOffer quote, OwnedShop shop)
        {
            if (quote.Count < 2) return;
            var (left, right) = ShopPair(shop);
            if (left == null) return;
            quote.ProductId = left.Id;
            quote.PairProductId = right.Id;
            quote.ProductName = $"{left.Name}＋{right.Name}套装";
            quote.FullPriceCents = (shop.Sim.GoodsPriceOf(left.Id) + shop.Sim.GoodsPriceOf(right.Id)).Cents * quote.Count;
        }

        // 结账时，有合适的陈列才会有人问路。普通顾客只占一个来访名额，不能再转介绍。
        private void SuggestNextStop(OwnedShop source)
        {
            if (!EventsEnabled || MyShopCount < 2 || !source.Rented || !PlayerManagesShop(source)
                || CompanyOfShop(source) != null || IsDedicatedVenue(source.Place)) return;
            const string key = "town:shop-route";
            int day = Clock.Today.TotalDays;
            long now = Clock.Now.TotalMinutes;
            if (_cityTopicDay.TryGetValue(key, out int last) && day - last < 3
                || _nextFriendVisit == now + 1440 || _cityReferrals.Any(x => !x.Settled && x.Id?.StartsWith("friend:shop:") == true)) return;

            // 先看能不能顺路逛另一家店，再考虑订餐。同一个商圈的多家店轮换。
            foreach (var target in MyShops.Where(t => t != source && t.Rented && t.RetailKind != source.RetailKind
                && !IsDedicatedVenue(t.Place) && PlayerManagesShop(t) && CompanyOfShop(t) == null
                && !_eventReferrals.Any(v => v.ShopId == t.Place.Id))
                .OrderBy(t => t.RetailKind == "restaurant").ThenBy(t => ConversationSeed(t.Place.Id + day / 3)))
            {
                string audience = (source.RetailKind, target.RetailKind) switch
                {
                    ("computer", "models") => "装机后想摆桌搭的客人",
                    ("models", "computer") => "做模型渲染的同好",
                    ("secondhand", "models") => "淘老玩具的藏家",
                    ("models", "clothing") => "准备逛展的同好",
                    ("clothing", "models") => "挑好展会服装的客人",
                    (PetShopCatalog.ShopKind, "clothing") => "找遛狗穿搭的街坊",
                    ("clothing", PetShopCatalog.ShopKind) => "带宠物逛街的客人",
                    ("restaurant", PetShopCatalog.ShopKind) => "饭后去接宠物的街坊",
                    ("restaurant", "clothing") => "聚餐后去挑衣服的客人",
                    ("restaurant", "models") => "吃完饭来挑礼物的一家人",
                    ("restaurant", "computer") => "饭后想装机的客人",
                    ("clothing", "restaurant") => "试完衣服的客人",
                    ("models", "restaurant") => "拼装聚会的同好",
                    (PetShopCatalog.ShopKind, "restaurant") => "等着接宠物的客人",
                    ("computer", "restaurant") => "等装机的客人",
                    ("secondhand", "restaurant") => "逛完旧货的街坊",
                    _ => null
                };
                if (audience == null) continue;
                if (target.RetailKind == "restaurant")
                {
                    if (_cityReferrals.Any(o => !o.Settled && o.ShopId == target.Place.Id)
                        || !target.Layout.Any(i => i.Id == "restaurant_stove")
                        || !target.Layout.Any(i => i.Id == "restaurant_table")) continue;
                    var meal = QuoteIndustryReferral(target, 1);
                    if (meal == null) continue;
                    meal.Id = $"friend:shop:{source.Place.Id}:{now}";
                    meal.Client = ShopTitle(source) + " · " + audience;
                    meal.ReplyBy = now + 2 * 1440;
                    _cityReferrals.Add(meal);
                    Say($"{audience}想订一份{meal.ProductName}。\n{ShopTitle(target)} · 订单里可回复");
                }
                else
                {
                    if (!IsCompetingRetailShop(target, false)) continue;
                    var item = EventShelfProducts(target).Where(x => x.Count > 0 && (target.RetailKind != "computer" || x.Part != null)
                        && (target.RetailKind != "clothing" || ClothingProducts.IsInSeason(x.Id, now + 1440)))
                        .OrderByDescending(x => x.Count).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (item == null) continue;
                    var reference = item.Part?.BasePrice ?? Gifts.Get(item.Id).Price;
                    long at = (day + 1L) * 1440 + 540;
                    var budget = reference.Scale(Random.Range(1.04, 1.32));
                    _eventReferrals.Add(new EventReferral { ShopId = target.Place.Id, RetailKind = target.RetailKind,
                        FanGroup = ShopTitle(source) + " · " + audience, Product = item, Remaining = 1,
                        Earliest = at, Expires = at + 1440, BudgetCents = budget.Cents });
                    Say($"{audience}问了{ShopTitle(target)}的地址。\n明早 9 点后来看{item.Name} · 预算 {budget}");
                }
                _cityTopicDay[key] = day;
                return;
            }
        }

        // The regular asks once. Passing on the repeat order generates neither a debt nor another reminder.
        private bool RegularDinner(int day, long now)
        {
            if (now < _nextFriendVisit) return false;
            var friend = _friends.Values.FirstOrDefault(f => f.RegularAfter > 0 && day >= f.RegularAfter
                && IsMet(f.Person) && Workshop.Usable(f.Person) && !_cityReferrals.Any(o => !o.Settled && o.Introducer == f.Person));
            if (friend == null) return false;
            var store = ShopAt(friend.RegularStore);
            int recipe = friend.RegularRecipe;
            if (store == null || store.RetailKind != "restaurant" || recipe < 0 || recipe >= RecipeNames.Length
                || CityPerson(friend.Person) == null || !PlayerManagesShop(store))
            { friend.RegularAfter = 0; return false; }
            if (_cityReferrals.Any(o => !o.Settled && o.ShopId == friend.RegularStore)) return false;
            var kitchen = SpecialBusiness(friend.RegularStore);
            if ((kitchen.RecipeMask & (1 << recipe)) == 0) return false;
            var offer = QuoteIndustryReferral(store,3);
            if (offer == null) return false;
            offer.Id = $"friend:{friend.Person}:{now}";
            offer.Client = CityPerson(friend.Person).Name + "的老客桌";
            offer.Introducer = friend.Person;
            offer.ReplyBy = now + 3*1440;
            offer.Recipe = recipe;
            offer.ProductName = RecipeNames[recipe];
            offer.FullPriceCents = Money.FromYuan((long)Math.Round(RecipePrices[recipe]*kitchen.MenuMarkup)).Cents * offer.Count;
            _cityReferrals.Add(offer);
            friend.RegularAfter = 0;
            friend.LastReferralDayPlusOne = day + 1;
            _nextFriendVisit = now + 1440;
            friend.LastVisit = $"上回那份{offer.ProductName}还有吗？这次有三个人，想去{ShopTitle(store)}吃。";
            RememberSocial(friend.Person,friend.LastVisit);
            Say($"{CityPerson(friend.Person).Name}：“{friend.LastVisit}”");
            return true;
        }
    }
}
