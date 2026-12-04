using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private CityCompetition AffectedSupply(string source, string product)
        {
            var active = _activeMarketCompetition;
            return active != null && active.SupplierId == source && active.ProductId == product ? active : null;
        }

        private int CompetitionSupplyLimit(string source, string product, int normal)
        {
            var active = AffectedSupply(source, product);
            if (active == null || active.Kind is not ("quota" or "shortage")) return normal;
            int baseLimit = active.Kind == "quota" ? Math.Min(normal, (int)CityCompetitionRules.Get(active.Kind).Strength) : 0;
            double restored = (normal - baseLimit) * CompetitionMitigation(active);
            return Math.Min(normal, baseLimit + RoundedDailyRelief(active, restored));
        }

        private int CompetitionSupplyMinimum(string source, string product)
        {
            var active = AffectedSupply(source, product);
            if (active?.Kind != "terms") return 1;
            int excess = (int)CityCompetitionRules.Get(active.Kind).Strength - 1;
            return 1 + excess - RoundedDailyRelief(active, excess * CompetitionMitigation(active));
        }

        private int RoundedDailyRelief(CityCompetition active, double amount)
        {
            int age = Clock.Today.TotalDays - active.StartDay;
            return (int)Math.Floor((age + 1) * amount + 1e-9) - (int)Math.Floor(age * amount + 1e-9);
        }

        private double CompetitionSupplyPrice(string source, string product)
        {
            var active = AffectedSupply(source, product);
            if (active == null) return 1;
            if (active.Kind == "price") return 1 + CityCompetitionRules.Get(active.Kind).Strength * (1 - CompetitionMitigation(active));
            if (active.Kind == "terms" && CompetitionPlan(active, "small") != null) return 1.08;
            if (active.Kind == "terms" && CompetitionSupplyMinimum(source, product) == 1) return 1.02;
            if (CompetitionPlan(active, "premium") != null || CompetitionPlan(active, "rush") != null) return 1.06;
            return 1;
        }

        private double CompetitionRentFactor(OwnedShop shop)
        {
            double factor = 1;
            foreach (var e in _cityCompetitions.Where(e => e.Scheduled && e.Kind == "rent" && !e.Cancelled
                && e.ShopId == shop.Place.Id && e.LeaseSignedDay == shop.Lease.SignedDay && e.StartDay <= Clock.Today.TotalDays))
            {
                if (CompetitionPlan(e, "renew") is CompetitionPreparation plan && e.RentPayments < plan.Investment)
                    continue;
                factor *= 1 + CityCompetitionRules.Get(e.Kind).Strength * (1 - CompetitionMitigation(e));
            }
            return factor;
        }

        private Money ApplyCompetitionRentCredit(ShopLease lease, Money rent, int day)
        {
            string source = ShopRentSource(lease.PlaceId, day);
            if (Flags.Contains(source + ":prepaid") || Ledger.HasSource(source)) return Money.Zero;
            var e = _cityCompetitions.LastOrDefault(item => item.Scheduled && item.Kind == "rent" && !item.Cancelled
                && item.ShopId == lease.PlaceId && item.LeaseSignedDay == lease.SignedDay && item.StartDay <= day
                && item.RentPayments < (CompetitionPlan(item, "renew")?.Investment ?? 0));
            if (e == null) return rent;
            var plan = CompetitionPlan(e, "renew");
            var credit = Money.FromCents(plan.PaidCents / plan.Investment);
            if (!credit.IsPositive) return rent;
            e.RentPayments++;
            if (rent > credit) return rent - credit;
            Flags.Add(source + ":prepaid");
            return Money.Zero;
        }

        private void RecordCompetitionOuting(CityActivity activity, CityActivityPhase phase)
        {
            if (phase != CityActivityPhase.Completed || !activity.EntryPaid) return;
            foreach (var person in activity.Participants.Where(person => !string.IsNullOrEmpty(person.FarewellLine)))
            {
                if (Relation(person.PersonId) < CityCompetitionRules.FriendlyRelation) continue;
                foreach (var e in _cityCompetitions.Where(e => e.Scheduled && !e.Ended && e.StartDay > Clock.Today.TotalDays))
                {
                    if (CompetitionOwner(e)?.Id != person.PersonId) continue;
                    RememberSocial(person.PersonId, $"提到{CompetitionCounterparty(e)}准备{CityCompetitionTitle(e)}，{CompetitionStatus(e)}。");
                }
            }
        }

        private void SettleCompetitionStart(CityCompetition e)
        {
            if (e.StartApplied || e.Kind != "poach") return;
            e.StartApplied = true;
            var staff = FindEmployee(e.EmployeeId);
            if (staff?.Shop != ShopAt(e.ShopId) || staff == null) return;
            var wellbeing = EnsureEmployeeWellbeing(staff.Person, Clock.Now.TotalMinutes);
            double risk = CityCompetitionRules.Get(e.Kind).Strength * (1 - CompetitionMitigation(e))
                * Math.Max(.25, (100 - wellbeing.Satisfaction) / 50.0);
            var random = new GameRandom(Market.CommoditySeed ^ CompetitionHash(e.Id + ":poach"));
            if (random.Chance(risk) && DismissEmployee(staff.Person.Id))
                Say(staff.Person.Name + "接受了对手的邀约，已离开门店。");
        }
    }
}
