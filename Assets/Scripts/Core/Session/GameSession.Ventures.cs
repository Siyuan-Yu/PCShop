using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private readonly List<ManagedVenture> _ventures = new List<ManagedVenture>();
        private readonly List<OwnedProperty> _properties = new List<OwnedProperty>();
        private int _lastBusinessDay = -1;
        public IReadOnlyList<ManagedVenture> ManagedVentures => _ventures;
        public IReadOnlyList<OwnedProperty> OwnedProperties => _properties;
        public ManagedVenture VentureAt(string id) => _ventures.Find(x => x.PlaceId == id);
        public OwnedProperty PropertyAt(string id) => _properties.Find(x => x.PlaceId == id);
        public Money VentureReserve => Money.FromCents(_ventures.Sum(x => x.ReserveCents));
        public Money VentureValue => Money.FromCents(_ventures.Sum(x => x.ReserveCents + x.DepositCents + (long)((x.CapitalCents - x.PartnerCapitalCents) * .3 * x.Condition)));
        public Money PropertyValue => Money.FromCents(_properties.Sum(x => PropertyMarketValue(x).Cents));
        public Money MortgageDebt => Money.Zero;
        public static Money VentureOpeningFunds(VentureDef def) => Money.FromYuan(def.Capital + 5000);
        public Money VentureOpeningCost(ShopListing listing, VentureDef def) =>
            VentureOpeningFunds(def) + listing.Rent + RealEstate.Deposit(listing.Rent) + AgentFeeFor(listing.Rent, ListingPlace(listing));
        public static Money PartnerContribution(VentureDef def) => Money.FromYuan(def.Capital / 5);

        private void RememberPartnerIdea(TownFriend f)
        {
            if (f.SuccessfulVisits == 0 || f.Outings < 2 || !string.IsNullOrEmpty(f.PartnerIdea)) return;
            f.PartnerIdea = FriendVenture(f);
        }

        private string FriendVenture(TownFriend f) => !string.IsNullOrEmpty(f.PartnerIdea) ? f.PartnerIdea : FriendShopPreference(f) switch
        {
            "computer" => "branch", "restaurant" => "food", "models" => "cafe",
            "clothing" or "secondhand" => "flowers", _ => f.Game == "fishing" ? "stay" : "food"
        };

        public string VenturePartner(string kind = null) => VenturePartners(kind).FirstOrDefault();

        public IEnumerable<string> VenturePartners(string kind = null) => _friends.Values
            .Where(f => (f.HelpedProject || f.SuccessfulVisits > 0 && f.Outings >= 2) && IsMet(f.Person) && Relation(f.Person) >= 30
                && Workshop.Usable(f.Person) && CityPerson(f.Person) != null && !Flags.Contains("venture:partner:" + f.Person)
                && (kind == null || FriendVenture(f) == kind))
            .OrderByDescending(f => f.HelpedProject).ThenByDescending(f => f.SuccessfulVisits).ThenBy(f => f.Person, StringComparer.Ordinal).Select(f => f.Person);

        public VentureDef PartnerProposal(string id) => FriendOf(id) is TownFriend f ? Ventures.Get(FriendVenture(f)) : null;

        public string VentureBlocker(string placeId, string kind, Func<string, FormattableString, string> render = null, string partner = null)
        {
            string protection = CommercialPremisesBlocker(City.HasPlace(placeId) ? City.GetPlace(placeId) : null);
            if (protection != null) return protection;
            if(kind=="cars" && DistrictAccessTier<1)return "二手车行需要先解锁桥东片区";
            var d = Ventures.Get(kind); var l = _listings.Find(x => x.PlaceId == placeId);
            if (!HasShop) return "先把主店开起来";
            if (d == null || l == null || l.OpenDay > Clock.Today.TotalDays || l.CloseDay < Clock.Today.TotalDays) return "请选择当前可签约的空铺";
            if (InAgency && !AgencyServes(CurrentPlace, City.GetPlace(placeId))) return "请到房源所属片区的中介签约";
            if (IsMyShop(City.GetPlace(placeId)) || VentureAt(placeId) != null) return "这间铺子已在经营";
            if (_ventures.Count(x => !IsParkVenture(x)) >= 6) return "最多管理 6 家委托经营的门店";
            if (PlayerShop.Reputation < d.MinReputation) return PresentText(render, (FormattableString)$"名望需要 {d.MinReputation:0}");
            if ((kind == "esports" || kind == "stay") && l.Size == ShopSize.Small) return "该业态需要中型或大型铺面";
            if (d.HardwareCount > 0 && PartCatalog.BuildList(d.HardwareTier).Any(p => PlayerShop.Stock.CountAll(p) < d.HardwareCount))
                return PresentText(render, (FormattableString)$"主店需备齐 {d.HardwareCount} 套{PartCatalog.TierName(d.HardwareTier)}配件");
            if (partner != null && !VenturePartners(kind).Contains(partner)) return "合伙意向有变化，请重新核对。";
            if (Ledger.Balance < VentureOpeningCost(l, d) - (partner == null ? Money.Zero : PartnerContribution(d))) return "现金不足（含装修、首周租金、押金、中介费和 5,000 周转金）";
            return null;
        }
        public bool OpenVenture(string placeId, string kind, string partner = null)
        {
            if (IsGameOver || !InAgency) return Fail("请到房产中介签分店合同。");
            string why = VentureBlocker(placeId, kind, NoticeRenderer, partner); if (why != null) return Fail(why);
            var l = _listings.Find(x => x.PlaceId == placeId); var d = Ventures.Get(kind);
            Money capital = Money.FromYuan(d.Capital);
            if (d.HardwareCount > 0) foreach (var p in PartCatalog.BuildList(d.HardwareTier))
            {
                capital += Market.PriceOf(p) * d.HardwareCount;
                for (int i=0; i<d.HardwareCount; i++) PlayerShop.Stock.TakeOne(p);
            }
            var contribution = partner == null ? Money.Zero : PartnerContribution(d);
            Ledger.ForceDebit(Clock.Today, "企业投资", VentureOpeningCost(l, d) - contribution, ProjectName(partner,kind) + "开办及周转金");
            int day = Clock.Today.TotalDays;
            var venture = new ManagedVenture { PlaceId = placeId, Kind = kind, OpenDay = day, LastSettledDay = day,
                CapitalCents = capital.Cents, DepositCents = RealEstate.Deposit(l.Rent).Cents, RentCents = l.Rent.Cents, RentStartDay = day, ReserveCents = 500000 };
            if (partner != null)
            {
                venture.PartnerId = partner;
                venture.PartnerCapitalCents = contribution.Cents;
                Flags.Add("venture:partner:" + partner);
                Friend(partner).LastVisit = $"一起开了{VentureTitle(venture)}，我出了{contribution}装修费。";
                RememberSocial(partner, Friend(partner).LastVisit);
            }
            RecordVentureFinance(venture, day, 0, 0, 0, l.Rent.Cents);
            _ventures.Add(venture);
            _vacant.Remove(placeId); _listings.Remove(l);
            CompleteQuest(Quests.Get("branch"));
            SayFormatted($"{VentureTitle(venture)}已开业，店长负责日常运营。明日起结算；经营总览可调整定价、补充周转金、暂停或退出。");
            return true;
        }
        public bool TransferVentureCash(string id, long yuan, bool withdraw)
        {
            var v = VentureAt(id); if (v == null || yuan <= 0 || yuan > 1000000 || IsGameOver) return false;
            Money amount = Money.FromYuan(yuan);
            if (withdraw)
            {
                if (v.ReserveCents < amount.Cents) return Fail("门店周转金不足。");
                v.ReserveCents -= amount.Cents;
                Ledger.Credit(Clock.Today, "企业资金转回", amount, VentureTitle(v));
            }
            else
            {
                if (!Ledger.TryDebit(Clock.Today, "企业周转金", amount, VentureTitle(v))) return Fail("现金不足。");
                v.ReserveCents += amount.Cents;
            }
            return true;
        }
        public bool SetVenturePrice(string id, double price)
        {
            var v = VentureAt(id); if (v == null || IsGameOver || double.IsNaN(price) || price < .8 || price > 1.3) return false;
            v.PriceFactor = Math.Round(price, 2); return true;
        }
        public bool ToggleVenture(string id)
        {
            var v=VentureAt(id); if(v==null || IsGameOver) return false;
            v.Paused=!v.Paused; return true;
        }
        public Money VentureRepairCost(ManagedVenture v) => Money.FromYuan(800) + Money.FromCents(v.CapitalCents).Scale(.02);
        public bool MaintainVenture(string id)
        {
            var v=VentureAt(id); if (v==null || v.Condition >= .999 || IsGameOver) return false;
            if(!Ledger.TryDebit(Clock.Today, "企业维护", VentureRepairCost(v), VentureTitle(v), LedgerAttribution.ForShop(id))) return Fail("维护现金不足。");
            v.Condition=1; return true;
        }
        public Money VentureExitValue(ManagedVenture v) => Money.FromCents(v.ReserveCents + v.DepositCents + (long)((v.CapitalCents - v.PartnerCapitalCents) * .3 * v.Condition));
        public bool CloseVenture(string id)
        {
            var v=VentureAt(id); if(v==null || IsGameOver) return false;
            if(v.Kind=="cars" && _usedMotors.Any(c=>c.ShopId==id))return Fail("请先售出库存车或取回车库，再关闭车行。");
            Money refund=VentureExitValue(v);
            if(refund.IsPositive) Ledger.Credit(Clock.Today,"企业清算",refund,VentureTitle(v));
            else if(refund.IsNegative) Ledger.ForceDebit(Clock.Today,"企业清算",-refund,VentureTitle(v));
            _closedVentureReports.Add(v);
            _ventures.Remove(v);
            var ownedPremises = PropertyAt(id);
            if (ownedPremises != null) { ownedPremises.UseMode = "vacant"; ownedPremises.TenantName = ""; }
            if (IsParkVenture(v)) { Say("园区铺位已清退，可重新招入业态。"); return true; }
            _vacant.Add(id);
            // 自有物业保留，不会因为关闭门店而消失。
            if (PropertyAt(id)==null) AddListing(City.GetPlace(id),Clock.Today.TotalDays,Clock.Today.TotalDays+45,Money.FromCents(v.RentCents));
            SayFormatted($"门店已关闭，清算 {refund}（周转金、押金、设备装修残值 30% × 状态）。");
            return true;
        }
        private void SettleVentures(GameDate today)
        {
            int day=today.TotalDays;
            foreach(var v in _ventures)
            {
                if(day<=v.LastSettledDay) continue;
                v.LastSettledDay=day;
                var d=Ventures.Get(v.Kind);
                // 首周租金已付，之后每七天从周转金支付。
                bool rentDue = day > v.RentStartDay && (day - v.RentStartDay) % GameDate.DaysPerWeek == 0;
                long rent = rentDue && PropertyAt(v.PlaceId)==null && !IsParkVenture(v) ? v.RentCents : 0;
                long wages=d.DailyWages*100;
                if(v.Kind=="cars"){SettleUsedMotors(v,today,rent,v.Paused?wages/5:wages);continue;}
                double location=LocationFactorOf(VentureLocation(v));
                bool weekend=day%7==5 || day%7==6;
                double seasonal=d.Id=="flowers" && day%30==13 ? 1.8 : weekend && d.Id!="branch" && d.Id!="cars" ? 1.25 : 1;
                double priceDemand=Math.Exp(-(v.PriceFactor-1)*(d.Id=="esports" ? 3 : 2));
                double demand=Math.Min(1.6,(.55+location*.65+Math.Min(.25,PlayerShop.Reputation/200))*seasonal*priceDemand*v.Condition*ParkTrafficBonus(v));
                double hardware=Market.PriceOf(PartCatalog.Get("cpu1")).Cents/(double)PartCatalog.Get("cpu1").BasePrice.Cents;
                double costRatio=Math.Min(.94,d.VariableCost*(d.Id=="branch" ? Math.Max(.8,Math.Min(1.3,hardware)) : 1));
                long sales=(long)(d.DailySales*100*demand*v.PriceFactor);
                long cost=rent+wages+(long)(sales*costRatio);
                if(v.Paused || v.ReserveCents<cost)
                {
                    if(!v.Paused) SayFormatted($"{VentureTitle(v)}周转金不足，店长已暂停营业；补资后手动恢复。");
                    v.Paused=true; sales=0; cost=rent+wages/5; demand=0;
                    // 欠的固定费用由总部承担，子账户不无限挂负数。
                    long shortfall=Math.Max(0,cost-v.ReserveCents);
                    if(shortfall>0) { Ledger.ForceDebit(today,"企业固定费",Money.FromCents(shortfall),d.Name+"停业费用"); v.ReserveCents+=shortfall; }
                }
                else v.Condition=Math.Max(.4,v.Condition-(d.HardwareCount>0 ? .003 : .0015));
                // Partner pays the fitter directly. Only positive daily operating profit is shared.
                long share = Math.Min(Math.Max(0, v.PartnerCapCents - v.PartnerPaidCents), Math.Max(0, sales - cost) / 4);
                if (share > 0)
                {
                    cost += share;
                    v.PartnerPaidCents += share;
                    if (v.PartnerPaidCents >= v.PartnerCapCents)
                    {
                        string message = $"{VentureTitle(v)}合伙分成结清，共 {Money.FromCents(v.PartnerPaidCents)}。以后经营结余全部留店。";
                        RememberSocial(v.PartnerId, message);
                        Say(message);
                    }
                }
                FirstCustomers(v, sales);
                v.ReserveCents+=sales-cost;
                v.TotalOperatingCents+=sales-cost;
                v.LastSalesCents=sales; v.LastCostsCents=cost; v.LastDemand=demand;
                RecordVentureFinance(v, day, sales, v.Paused ? 0 : (long)(sales*costRatio), v.Paused ? wages/5 : wages, rent, share);
            }
        }
        public Money PropertyQuote(string id) => CityPropertyPrice(id);
        public string PropertyBlocker(string id, bool mortgage) => CityPropertyPurchaseBlocker(id, mortgage);
        public bool BuyProperty(string id, bool mortgage) => PurchaseCityProperty(id, mortgage);
        public Money PropertySaleNet(OwnedProperty p) => PropertyMarketValue(p).Scale(.9);
        public bool SellProperty(string id) => City.HasPlace(id)&&City.GetPlace(id).Kind==PlaceKind.Home?SellResidentialInvestment(id):SellCityProperty(id);
        public bool RepayMortgage(string id)
        {
            return Fail("物业仅支持全款购买，没有待还房贷。");
        }
        private void SettleProperties(GameDate today) => SettleCityProperties(today);
    }
}
