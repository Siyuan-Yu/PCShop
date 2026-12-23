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
