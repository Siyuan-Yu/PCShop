using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // Baselines only; actual capacity belongs to the supplier and exact product.
        public static int SupplierDailyLimit(string productId) => PetShopCatalog.IsProduct(productId) ? (PetShopCatalog.IsFood(productId) ? 60 : 32) - PetShopCatalog.Tier(productId)*10 : ModelProducts.IsModel(productId)?20:ClothingProducts.IsClothing(productId)?60:
            productId!=null&&(productId.StartsWith("produce:")||productId.StartsWith("fast:"))?80:40;
        public int SupplierCapacity(string sourceId,string productId)
        {
            if (IsFarmFishWholesale(sourceId, productId)) return FarmFishWeeklyLimit;
            if (City.HasPlace(sourceId) && City.GetPlace(sourceId) is Place market
                && market.Kind == PlaceKind.Wholesaler && PartCatalog.Exists(productId))
            {
                var part = PartCatalog.Get(productId);
                int marketCapacity = WholesaleStallsAt(market).Where(stall => StallCarries(stall, part.Category))
                    .Sum(stall => SourceCapacity(stall.Id, productId));
                return marketCapacity / 2;
            }
            return SourceCapacity(sourceId, productId);
        }

        private static int SourceCapacity(string sourceId,string productId)
        {
            uint hash=2166136261;
            foreach(char ch in (sourceId??"")+"|"+(productId??""))hash=unchecked((hash^ch)*16777619);
            int basis=PartCatalog.Exists(productId)?20:productId!=null&&productId.StartsWith("kind:4:")?10:SupplierDailyLimit(productId);
            return Math.Max(5,Math.Min(100,(int)Math.Round(basis*new[]{.5,.75,1.0,1.25}[hash%4])));
        }
        private static string PhysicalProductId(PurchaseOffer offer)=>offer.Kind==PurchaseGoodsKind.Ingredient?"produce:"+offer.Id:
            offer.Kind==PurchaseGoodsKind.Rice?"produce:rice":offer.Kind==PurchaseGoodsKind.Gift||offer.Kind==PurchaseGoodsKind.Part?offer.Id:"kind:"+(int)offer.Kind+":"+offer.Id;
        private static string PhysicalProductId(PurchaseLine line)=>line.Kind==PurchaseGoodsKind.Ingredient?"produce:"+line.PartId:line.Kind==PurchaseGoodsKind.Rice?"produce:rice":line.Kind==PurchaseGoodsKind.Gift||line.Kind==PurchaseGoodsKind.Part?line.PartId:"kind:"+(int)line.Kind+":"+line.PartId;
        private string PhysicalSupplyKey(PurchaseOffer offer) => PhysicalSupplyKey(offer.Source.Id, PhysicalProductId(offer));
        private string PhysicalSupplyKey(string sourceId, string productId) =>
            (IsFarmFishWholesale(sourceId, productId) ? FarmBusiness : sourceId) + "|" + productId;
        public int PurchaseLimit(PurchaseOffer offer)=>SupplierCapacity(offer.Source.Id,PhysicalProductId(offer));
        public int PurchaseRemaining(PurchaseOffer offer)=>offer.Kind==PurchaseGoodsKind.Part?StallRemaining(offer.Source,PartCatalog.Get(offer.Id)):
            offer.Kind==PurchaseGoodsKind.Gift||offer.Kind==PurchaseGoodsKind.Ingredient||offer.Kind==PurchaseGoodsKind.Rice?CitySupplierRemaining(offer.Source.Id,PhysicalProductId(offer)):
            Math.Max(0,PurchaseLimit(offer)-(_citySupplierPurchases.TryGetValue(SupplierCounterKey(offer.Source.Id,PhysicalProductId(offer)),out var used)?used:0));
        private void RecordOtherSupply(PurchaseOffer offer,int count)=>RecordCitySupplierPurchase(offer.Source.Id,PhysicalProductId(offer),count);
        public static bool SupplierClosesOnWeekend(Place source) => source != null &&
            (source.Kind == PlaceKind.Wholesaler || source.Id == "model_market" || source.Id == "clothing_wholesale" || source.Id == PetShopCatalog.SupplierId);
        private static bool SourceWorksOnWeekday(PurchaseOffer offer,int weekday)=>!SupplierClosesOnWeekend(offer.Source)||weekday<5;
        private bool SupplierPlanHasDay(EmployeePurchasePlan plan,int day, EmployeeAssignment buyer)
        {
            // 按货架补货的型号在采购规则中，清单本身通常为空。
            if (plan.InventoryThreshold && buyer != null)
            {
                bool hasPolicy = false;
                foreach (var policy in ManagedShelfPolicies(buyer))
                {
                    hasPolicy = true;
                    var line = plan.Items?.FirstOrDefault(x => x.Kind == policy.Kind && x.PartId == policy.ProductId)
                        ?? new PurchaseLine { Kind = policy.Kind, PartId = policy.ProductId };
                    var offer = EmployeePurchaseOffer(line);
                    if (offer != null && SourceWorksOnWeekday(offer, day % 7)
                        && (!IsFarmFishWholesale(offer.Source, PhysicalProductId(line)) || FarmFishInRotation(PhysicalProductId(line), day))) return true;
                }
                if (hasPolicy) return false;
            }
            if((plan.Items?.Length??0)==0)return true;
            return plan.Items.Any(line=>{
                string source=line.SourceId??plan.SourceId;
                if(source==null)source=EmployeePurchaseOffer(line,plan.SourceId)?.Source.Id;
                if(source==null||!City.HasPlace(source))return false;
                var place = City.GetPlace(source);
                string productId = PhysicalProductId(line);
                if (IsFarmFishWholesale(place, productId) && !FarmFishInRotation(productId, day)) return false;
                return (!SupplierClosesOnWeekend(place)||day%7<5)&&(ReservationCount(plan,line,day%7)>0||line.BuyMaximum);
            });
        }
        public int NextEmployeePurchaseDay(string employeeId,EmployeePurchasePlan draft=null,int? earliest=null)
        {
            var plan=draft??FindEmployee(employeeId)?.Person.PurchasePlan;if(plan==null)return Clock.Today.TotalDays;
            int next=plan.NextOnOrAfter(earliest??Clock.Today.TotalDays);
            int attempts = plan.Items?.Any(line => IsFarmFishWholesale(line.SourceId ?? plan.SourceId, PhysicalProductId(line))) == true
                ? (FishingCatalog.MarketRotationWeeks + 1) * GameDate.DaysPerWeek : 14;
            for(int attempt=0;attempt<attempts;attempt++){if(SupplierPlanHasDay(plan,next, FindEmployee(employeeId)))return next;next=plan.NextOnOrAfter(next+1);}
            return -1;
        }
        public string EmployeePurchaseNextText(string employeeId, Func<string, FormattableString, string> render = null)
        {
            int next = NextEmployeePurchaseDay(employeeId);
            if (next < 0) return PresentText(render, "暂无可执行配额，请调整清单");
            var date = new GameDate(next);
            string weekday = new[] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" }[(int)date.Weekday];
            return PresentText(render, (FormattableString)$"下次采购 {date}（{weekday}）上班后");
        }
        private static int ReservationCount(EmployeePurchasePlan plan,PurchaseLine line,int weekday)
        {
            if(!plan.MatchesWeekday(weekday))return 0;
            return line.ReservedByWeekday!=null&&line.ReservedByWeekday.Length==7?Math.Max(0,line.ReservedByWeekday[weekday]):Math.Max(0,line.Count);
        }
        private int OtherSupplierReservations(string employeeId,PurchaseOffer offer,int weekday,int actualDay=-1)
        {
            string key=PhysicalSupplyKey(offer);int total=0;
            foreach(var worker in Employees.Where(e=>e.Role==EmployeeRole.Buyer&&e.Person.Id!=employeeId))
            {
                var plan=worker.Person.PurchasePlan;
                if(plan?.Daily!=true||!plan.MatchesWeekday(weekday))continue;
                // Actual spending is already deducted from physical stock. Do not reserve it a second time.
                if(actualDay>=0&&(actualDay<plan.FirstDay||plan.LastDay>=actualDay))continue;
                foreach(var line in plan.Items??Array.Empty<PurchaseLine>())
                {
                    string source=line.SourceId??plan.SourceId;
                    if(source==null)source=EmployeePurchaseOffer(line,plan.SourceId)?.Source.Id;
                    if(line.Kind==PurchaseGoodsKind.Part)source=PurchaseDestinationId(source)??source;
                    if(PhysicalSupplyKey(source,PhysicalProductId(line))==key&&SourceWorksOnWeekday(offer,weekday))total+=ReservationCount(plan,line,weekday);
                }
            }
            return total;
        }
        public int SupplierPlanHeadroom(string employeeId,EmployeePurchasePlan draft,PurchaseOffer offer,int weekday)
        {
            if(!draft.MatchesWeekday(weekday)||!SourceWorksOnWeekday(offer,weekday))return 0;
            int used=OtherSupplierReservations(employeeId,offer,weekday);
            foreach(var line in draft.Items??Array.Empty<PurchaseLine>())
            {
                if(PurchaseKey(line)==offer.Key)continue;
                string source=line.SourceId??draft.SourceId;
                if(source==null)source=EmployeePurchaseOffer(line,draft.SourceId)?.Source.Id;
                if(PhysicalSupplyKey(source,PhysicalProductId(line))==PhysicalSupplyKey(offer))used+=Math.Max(0,line.Count);
            }
            return Math.Max(0,PurchaseLimit(offer)-used);
        }
        public int SupplierPlanMaximum(string employeeId,EmployeePurchasePlan draft,PurchaseOffer offer,bool allDays)
        {
            var rooms = SupplierPlanRooms(employeeId, draft, offer).Select(entry => entry.Room).DefaultIfEmpty(0);
            return allDays ? rooms.Min() : rooms.Max();
        }

        private IEnumerable<(int Weekday, int Room)> SupplierPlanRooms(string employeeId, EmployeePurchasePlan draft, PurchaseOffer offer)
        {
            for (int day = 0; day < 7; day++)
                if (draft.MatchesWeekday(day) && SourceWorksOnWeekday(offer, day))
                    yield return (day, SupplierPlanHeadroom(employeeId, draft, offer, day));
        }

        public (int FixedMaximum, int Maximum, string Allocation) SupplierAllocationPreview(string employeeId, EmployeePurchasePlan draft, PurchaseOffer offer)
        {
            var rooms = SupplierPlanRooms(employeeId, draft, offer).ToArray();
            if (rooms.Length == 0) return (0, 0, "计划可分配：无");
            string days = string.Join(" / ", rooms.Select(entry => $"周{"一二三四五六日"[entry.Weekday]} {entry.Room}"));
            return (rooms.Min(entry => entry.Room), rooms.Max(entry => entry.Room), "计划可分配：" + days);
        }
        private string AllocateSupplierPlan(string employeeId,EmployeePurchasePlan plan,bool migrate=false)
        {
            var used=new Dictionary<string,int>();string[] names={"一","二","三","四","五","六","日"};
            foreach(var line in plan.Items.OrderBy(i=>i.BuyMaximum?1:0))
            {
                var offer=EmployeePurchaseOffer(line,plan.SourceId);if(offer==null)return "采购货源已不可用";
                line.ReservedByWeekday=new int[7];
                for(int day=0;day<7;day++)
                {
                    if(!plan.MatchesWeekday(day)||!SourceWorksOnWeekday(offer,day))continue;
                    string key=PhysicalSupplyKey(offer)+"|"+day;
                    used.TryGetValue(key,out int assigned);
                    int free=Math.Max(0,PurchaseLimit(offer)-OtherSupplierReservations(employeeId,offer,day)-assigned);
                    int amount=line.BuyMaximum?free:Math.Min(free,line.Count);
                    if(!migrate&&!line.BuyMaximum&&line.Count>free)return offer.SupplierName+"的"+offer.Name+"周"+names[day]+"仅剩 "+free+" 份计划额度，请减少数量或更换货源/星期。";
                    if(amount<PurchaseMinimum(offer))amount=0;
                    line.ReservedByWeekday[day]=amount;used[key]=assigned+amount;
                }
                if(line.BuyMaximum)line.Count=Math.Max(1,line.ReservedByWeekday.Max());
                if(!migrate&&line.ReservedByWeekday.All(n=>n==0))return offer.Name+"没有可分配的采购日或剩余量不足起订量。";
            }
            return null;
        }
        private int EmployeeSupplyAvailable(string employeeId,PurchaseOffer offer,int day)=>Math.Max(0,PurchaseRemaining(offer)-OtherSupplierReservations(employeeId,offer,day%7,day));

        private static bool IsRetiredFruitPurchase(PurchaseLine line) => line?.Kind == PurchaseGoodsKind.Gift && line.PartId == Gifts.Fruit;

        private void RebalanceElectronicsReservations(IEnumerable<EmployeeAssignment> buyers)
        {
            var stocks = buyers.Select(buyer => buyer.Person.PurchasePlan)
                .Where(plan => plan.Daily)
                .SelectMany(plan => (plan.Items ?? Array.Empty<PurchaseLine>())
                    .Where(line => line?.Kind == PurchaseGoodsKind.Part && line.ReservedByWeekday?.Length == 7)
                    .Select(line => (Plan: plan, Line: line, MarketId: PurchaseDestinationId(line.SourceId ?? plan.SourceId))))
                .Where(entry => entry.MarketId != null && City.GetPlace(entry.MarketId).Kind == PlaceKind.Wholesaler)
                .GroupBy(entry => (entry.MarketId, ProductId: entry.Line.PartId));
            foreach (var stock in stocks)
            {
                int capacity = SupplierCapacity(stock.Key.MarketId, stock.Key.ProductId);
                for (int day = 0; day < 5; day++)
                {
                    long total = stock.Sum(entry => (long)ReservationCount(entry.Plan, entry.Line, day));
                    if (total <= capacity) continue;

                    // Preserve the relative shares of saved plans. Round cumulatively so the new
                    // cap can be allocated in whole units without losing any to rounding.
                    long processed = 0;
                    int allocated = 0;
                    foreach (var entry in stock)
                    {
                        processed += ReservationCount(entry.Plan, entry.Line, day);
                        int next = (int)(processed * capacity / total);
                        entry.Line.ReservedByWeekday[day] = next - allocated;
                        allocated = next;
                    }
                }
            }
        }

        private void LoadWeeklySupplierPlans()
        {
            var staff = Employees;
            foreach (var worker in staff)
            {
                var plan = worker.Person.PurchasePlan;
                if (plan?.Items?.Any(IsRetiredFruitPurchase) != true) continue;
                plan.Items = plan.Items.Where(line => !IsRetiredFruitPurchase(line)).ToArray();
                if (plan.Items.Length == 0 && !plan.InventoryThreshold) plan.Daily = false;
            }
            foreach (var trip in _employeeTrips)
                if (trip.RemainingItems?.Any(IsRetiredFruitPurchase) == true)
                    trip.RemainingItems = trip.RemainingItems.Where(line => !IsRetiredFruitPurchase(line)).ToArray();

            bool NeedsPurchaseMigration(PurchaseLine line, EmployeePurchasePlan plan)
            {
                string source = line.SourceId ?? plan.SourceId;
                return IsFormerFarmRetailLine(line, source) || (line.Kind == PurchaseGoodsKind.Part && City.HasPlace(source)
                    && PurchaseDestinationId(source) != source);
            }
            var buyers=staff.Where(e=>e.Role==EmployeeRole.Buyer&&e.Person.PurchasePlan!=null).ToArray();
            foreach(var buyer in buyers.Where(e=>!e.Person.PurchasePlan.Daily))
            {
                var plan=buyer.Person.PurchasePlan;
                if((plan.Items??Array.Empty<PurchaseLine>()).Any(i=>i!=null&&NeedsPurchaseMigration(i,plan)))
                    PrepareEmployeePurchaseDraft(plan);
            }
            var legacy=buyers.Where(e=>e.Person.PurchasePlan.Daily&&
                (e.Person.PurchasePlan.Items??Array.Empty<PurchaseLine>()).Any(i=>i!=null&&
                    (i.ReservedByWeekday==null||i.ReservedByWeekday.Length!=7||NeedsPurchaseMigration(i,e.Person.PurchasePlan))))
                .OrderBy(e=>e.Shop.Place.Id,StringComparer.Ordinal).ThenBy(e=>e.Person.Id,StringComparer.Ordinal).ToArray();
            foreach(var worker in legacy)worker.Person.PurchasePlan.Daily=false;
            RebalanceElectronicsReservations(buyers);
            foreach(var worker in legacy)
            {
                var plan=worker.Person.PurchasePlan;var schedule=plan.Schedule;plan.HasWeeklySchedule=true;plan.Frequency=schedule;
                PrepareEmployeePurchaseDraft(plan);AllocateSupplierPlan(worker.Person.Id,plan,true);plan.Daily=true;
            }
        }
    }
}
