using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // Retain the original flags so existing saves can finish promised customer visits.
        public const string StreetOpeningFlag = "opening:lane";
        private const string FavorFlag = "opening:lane:budget";
        private const string UpgradeFlag = "opening:lane:upgrade";
        private const string VisitFlag = "opening:lane:visit";
        private const string ReturnFlag = "opening:lane:return";
        private const string DuePrefix = "opening:lane:due:";
        public bool StreetOpening => Flags.Contains(StreetOpeningFlag);
        public bool NeighborChoseBudget => Flags.Contains(FavorFlag);
        public bool NeighborServed => NeighborChoseBudget || Flags.Contains(UpgradeFlag);
        public bool NeighborVisited => Flags.Contains(VisitFlag);
        public bool NeighborReturned => Flags.Contains(ReturnFlag);
        public bool NeighborhoodRetail => StreetOpening && HasShop && CurrentShop == MainShop
            && !NeighborReturned && !IsDedicatedVenue(CurrentShop.Place)
            && RetailKind is "computer" or "models" or "clothing" or "pet";

        public string OpeningPartFilter => HasShop && RetailKind == "computer" && !QuestCompleted("stock")
            ? OpeningStockShelves(CurrentShop).Select(k => PartCatalog.CategoryName(k.Category)).FirstOrDefault()
            : null;

        public int CarriedPartCount => Cargo.Lines().Sum(l => l.Count);
        public int OnDisplayCount => InPlayerShop ? EventShelfProducts(CurrentShop).Sum(item => item.Count) : 0;
        private const string InvitationTime = "opening:lane:time:";
        public bool NeighborDueToday => NeighborVisited && !NeighborReturned &&
            (Flags.Any(f => f.StartsWith(DuePrefix, StringComparison.Ordinal)
                && int.TryParse(f.Substring(DuePrefix.Length), out int date) && date <= Clock.Today.TotalDays)
             || (InPlayerShop && PlayerShop.ActiveCustomers.Any(c => c.Neighborhood)));
        public bool ThankedNeighbor => Flags.Contains("opening:lane:dinner");
        public bool CanThankNeighbor => StreetOpening && QuestCompleted("sale") && InPlayerShop &&
            !ThankedNeighbor && CurrentShop == MainShop && !IsGameOver;
        public const int SupperPrice = 38;
        public bool TreatNeighbor()
        {
            if (!CanThankNeighbor || !Ledger.TryDebit(Clock.Today, "餐饮消费", Money.FromYuan(SupperPrice), "回请林姨 · 两份热饭",
                new LedgerAttribution(LedgerBusinessKind.Personal, sourceEventId: "opening:lane:supper", transactionKind: "请客"))) return false;
            Flags.Add("opening:lane:dinner");
            _lastAutomaticMealMinute = Clock.Now.TotalMinutes;
            Player.Hunger = Math.Min(100, Player.Hunger + 65);
            ApplyDiet(2, 5);
            // The rice goes to the home pantry and never silently fills up the player's bag.
            HomeBox.Food.RiceKg += 1;
            Say("林姨把一袋米放在了你家门口。家中大米 +1 千克，饱腹 +65，心情 +5。");
            return true;
        }

        // Invite an ordinary, paying shopper. Stock stays on the shelf until they pick it up.
        // A failed visit is retried at the next opening, never a forced sale or a tutorial lock.
        private void TryNeighborhoodVisit(OwnedShop shop, GameTimestamp now)
        {
            if (now.MinuteOfDay % 5 != 0 || !StreetOpening || NeighborReturned || !InPlayerShop || shop != MainShop || !shop.Sim.PlayerPresent ||
                !shop.Sim.InHours(now) || !QuestCompleted("stock") || !NeighborhoodRetail ||
                IsRenovating || shop.Sim.ActiveCustomers.Any(c => c.Neighborhood)) return;
            string due = Flags.FirstOrDefault(f => f.StartsWith(DuePrefix, StringComparison.Ordinal));
            if (due != null && int.TryParse(due.Substring(DuePrefix.Length), out int day) && now.Date.TotalDays < day) return;
            string appointment = Flags.FirstOrDefault(f => f.StartsWith(InvitationTime, StringComparison.Ordinal));
            if (appointment != null && long.TryParse(appointment.Substring(InvitationTime.Length), out long minute) && now.TotalMinutes < minute) return;
            var product = EventShelfProducts(shop).FirstOrDefault(p => p.Count > 0);
            if (product == null) return;
            var reference = product.Part?.BasePrice ?? Gifts.Get(product.Id).Price;
            if (due != null) Flags.Remove(due);
            if (appointment != null) Flags.Remove(appointment);
            Flags.Add(DuePrefix + (now.Date.TotalDays + 1));
            shop.Sim.ArriveReferral(product.Part, product.Part == null ? product.Id : null,
                reference.Scale(1.55).Cents, false, neighborhood: true);
        }

        internal void NoteNeighborSale(ShopCustomer customer)
        {
            if (!customer.Neighborhood) return;
            if (NeighborVisited)
            {
                Flags.Add(ReturnFlag);
                Flags.RemoveWhere(f => f.StartsWith(DuePrefix, StringComparison.Ordinal));
                Say(NeighborChoseBudget ? "“上次那条内存又便宜又好用，同学说让我来你这儿买。”" : "“说好了再来，你这店开得挺像样啊。”");
            }
            else
            {
                Flags.Add(VisitFlag);
                // The economical recommendation earns an extra referral this afternoon.
                if (!NeighborServed)
                {
                    // New games get a first walk-in without a promised follow-up.
                    Flags.Add(ReturnFlag);
                    Flags.RemoveWhere(f => f.StartsWith(DuePrefix, StringComparison.Ordinal));
                }
                else if (NeighborChoseBudget)
                {
                    Flags.Add(InvitationTime + (Clock.Now.TotalMinutes + 90));
                    Flags.RemoveWhere(f => f.StartsWith(DuePrefix, StringComparison.Ordinal));
                    Flags.Add(DuePrefix + Clock.Today.TotalDays);
                }
            }
        }
    }
}
