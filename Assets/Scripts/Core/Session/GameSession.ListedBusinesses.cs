using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class ListedOutletStock
    {
        public string ProductId;
        public int Units;
        public long BookCents;
        public ListedOutletStock Copy() => (ListedOutletStock)MemberwiseClone();
    }

    [Serializable]
    public sealed class ListedOutletTradingDay
    {
        public int Day, Sales, ServiceOrders, SharedCustomersWonByPlayer;
        public long RevenueCents, CostCents, PurchaseCents;
        public ListedOutletTradingDay Copy() => (ListedOutletTradingDay)MemberwiseClone();
    }

    [Serializable]
    public sealed class ListedOutlet
    {
        public string PlaceId, Ticker;
        public int Generation = 1, StartedDay = -1, ReopensDay = -1, ArrearsSince = -1;
        public long ArrearsCents, TradeInBookCents, LastTick = -1;
        public ListedOutletTradingDay Today = new();
        public List<ListedOutletTradingDay> History = new();
        public List<ListedOutletStock> Stock = new();
        public bool Closed => ReopensDay >= 0;

        public ListedOutlet Copy()
        {
            var result = (ListedOutlet)MemberwiseClone();
            result.Today = Today.Copy();
            result.History = History.Select(day => day.Copy()).ToList();
            result.Stock = Stock.Select(item => item.Copy()).ToList();
            return result;
        }
    }

    public sealed partial class SaveData
    {
        public ListedOutlet listedCarOutlet, listedComputerOutlet;
    }

    public sealed partial class GameSession
    {
        public const string ListedCarPlaceId = "motor_cars", ListedComputerPlaceId = "shop07";
        private const string CarIssuerId = "city_motor", ComputerIssuerId = "rival_pc";
        private const int OutletPaymentGraceDays = 5, OutletVacancyDays = 10, OutletListingDays = 14;
        private const string OutletClosedReason = "原经营公司已清算，门店暂停营业，等待新经营者入驻。";
        private static readonly string[] CarStockModels = { "v_basic", "v_cargo", "c_city", "c_streetgt", "c_68", "c_su7" };
        private static readonly PartDef[] ComputerStockModels = PartCatalog.All.Where(part => part.Tier < 2).ToArray();
        private ListedOutlet _listedCarOutlet = NewCarOutlet();
        private ListedOutlet _listedComputerOutlet = NewComputerOutlet();

        private static ListedOutlet NewCarOutlet() => new() { PlaceId = ListedCarPlaceId, Ticker = CarIssuerId };
        private static ListedOutlet NewComputerOutlet() => new() { PlaceId = ListedComputerPlaceId, Ticker = ComputerIssuerId };

        private ListedOutlet OutletAt(string placeId) => placeId switch
        {
            ListedCarPlaceId when City.HasPlace(ListedCarPlaceId) => _listedCarOutlet,
            ListedComputerPlaceId when City.HasPlace(ListedComputerPlaceId) => _listedComputerOutlet,
            _ => null
        };

        private ListedOutlet OutletForStock(string ticker)
        {
            if (_listedCarOutlet.Ticker == ticker) return OutletAt(ListedCarPlaceId);
            if (_listedComputerOutlet.Ticker == ticker) return OutletAt(ListedComputerPlaceId);
            return null;
        }

        private static bool IsCarOutlet(ListedOutlet outlet) => outlet.PlaceId == ListedCarPlaceId;
        private static long DailyOutletBills(ListedOutlet outlet) => IsCarOutlet(outlet) ? 2_050_000L : 220_000L;
        private static long InitialOutletCash(ListedOutlet outlet) => IsCarOutlet(outlet) ? 135_000_000L : 27_000_000L;
        private static long OutletInventoryValue(ListedOutlet outlet) => outlet.Stock.Sum(item => item.BookCents);
        private static ListedOutletStock OutletItem(ListedOutlet outlet, string productId) =>
            outlet.Stock.Find(item => item.ProductId == productId);
        private static bool IsCarStockModel(string productId) => Array.IndexOf(CarStockModels, productId) >= 0;

        public string ListedOutletBlocker(Place place) => OutletAt(place?.Id)?.Closed == true ? OutletClosedReason : null;
        public string ListedOutletTicker(Place place) => OutletAt(place?.Id)?.Ticker;
        public Place StockBusinessPlace(string ticker)
        {
            if (OutletForStock(ticker) is ListedOutlet outlet) return City.GetPlace(outlet.PlaceId);
            string placeId = ticker switch
            {
                "rival_fashion" => "shop02",
                "rival_toys" => "model_workshop",
                "city_pet" => "pet_wholesale",
                OpeningStoryStockId => OpeningStoryStockId,
                _ => null
            };
            return placeId != null && City.HasPlace(placeId) ? City.GetPlace(placeId) : null;
        }

        public string ListedOutletBusinessName(Place place, Func<string, FormattableString, string> render = null) =>
            OutletAt(place?.Id) is ListedOutlet outlet ? PresentText(render, StockDefinition(outlet.Ticker)?.Name) : null;

        public string ListedOutletStatus(string ticker, Func<string, FormattableString, string> render = null)
        {
            var stock = StockState(ticker);
            if (stock?.Delisted == true)
                return PresentText(render, $"已退市 · 每股清算 {Money.FromCents(stock.LiquidationPerShareCents)}");
            if (OutletForStock(ticker) is not ListedOutlet outlet) return null;
            if (outlet.ArrearsCents > 0)
                return PresentText(render, $"周转预警 · 到期未付 {Money.FromCents(outlet.ArrearsCents)}");
            return stock?.PendingListing == true ? PresentText(render, "营业中 · 待挂牌") : null;
        }

        public static string ListedSecurityCode(string ticker)
        {
            if (ticker == null) return null;
            int colon = ticker.IndexOf(':');
            string baseTicker = colon < 0 ? ticker : ticker.Substring(0, colon);
            string prefix = baseTicker == CarIssuerId ? "QH" : baseTicker == ComputerIssuerId ? "XH" : null;
            if (prefix == null) return null;
            int series = 1;
            if (colon >= 0 && !int.TryParse(ticker.Substring(colon + 1), out series)) return null;
            return $"{prefix}-{series:00}";
        }

        public bool StockRetired(string ticker) => StockState(ticker)?.Delisted == true;
        public bool StockPendingListing(string ticker) => StockState(ticker)?.PendingListing == true;
        private string StockListingBlocker(string ticker) => StockState(ticker) switch
        {
            { Delisted: true } => "股票已退市",
            { PendingListing: true } => "公司尚未挂牌",
            _ => null
        };

        public int? DealerStockCount(Place place, string productId)
        {
            var outlet = OutletAt(place?.Id);
            if (outlet == null || !IsCarStockModel(productId)) return null;
            if (outlet.Closed) return 0;
            return outlet.StartedDay < 0 ? 2 : OutletItem(outlet, productId)?.Units ?? 0;
        }

        private void TickListedBusinesses(GameTimestamp now)
        {
            int minute = now.MinuteOfDay;
            bool carDemand = minute == 660 || minute == 840 || minute == 1020;
            bool computerDemand = minute >= 600 && minute < 1200 && minute % 15 == 0;
            if (minute == 0 || carDemand) TickListedOutlet(OutletAt(ListedCarPlaceId), now, carDemand);
            if (minute == 0 || computerDemand) TickListedOutlet(OutletAt(ListedComputerPlaceId), now, computerDemand);
        }

        private void TickListedOutlet(ListedOutlet outlet, GameTimestamp now, bool demand)
        {
            if (outlet == null || outlet.LastTick >= now.TotalMinutes) return;
            outlet.LastTick = now.TotalMinutes;
            int day = now.Date.TotalDays;
            if (outlet.Closed)
            {
                if (day >= outlet.ReopensDay) ReopenListedOutlet(outlet, day);
                return;
            }
            var governance = BeginOutletTrading(outlet);
            if (outlet.Today.Day < day)
            {
                FinishOutletDay(outlet, governance, day);
                if (outlet.Closed) return;
                ReplenishOutlet(outlet, governance);
                TryListSuccessor(outlet, governance, day);
            }
            if (!demand) return;
            if (IsCarOutlet(outlet)) SimulateDealerOrder(outlet, governance, now);
            else AllocateSharedComputerCustomer(outlet, governance, now);
        }

        private CompanyGovernance BeginOutletTrading(ListedOutlet outlet)
        {
            var governance = GovernanceOf(outlet.Ticker);
            if (outlet.StartedDay >= 0) return governance;
            if (governance.ManagerId == PlayerShareholderId) governance.ManagerId = "founder:" + outlet.Ticker;
            outlet.StartedDay = Clock.Today.TotalDays;
            outlet.Today.Day = outlet.StartedDay;
            if (governance.CashCents < 0)
            {
                outlet.ArrearsCents -= governance.CashCents;
                governance.CashCents = 0;
            }
            // A new or migrated issuer buys starter inventory with its operating cash.
            ReplenishOutlet(outlet, governance);
            return governance;
        }

        private void ReplenishOutlet(ListedOutlet outlet, CompanyGovernance governance)
        {
            if (outlet.ArrearsCents > 0) return;
            long available = Math.Max(0, governance.CashCents - DailyOutletBills(outlet) * 3);
            long budget = outlet.History.Count == 0 ? available : Math.Min(available, governance.DailyBudgetCents * (IsCarOutlet(outlet) ? 21 : 2));
            double scale = StockState(outlet.Ticker).BusinessScale;
            if (IsCarOutlet(outlet))
            {
                // Each regularly stocked model has a finite display inventory. Other models are ordered from the manufacturer.
                foreach (string id in CarStockModels)
                    budget -= BuyOutletInventory(outlet, governance, id, CarWholesalePrice(MotorCatalog.Get(id)), (int)Math.Ceiling(2 * scale), budget);
            }
            else
            {
                foreach (var part in ComputerStockModels)
                    budget -= BuyOutletInventory(outlet, governance, part.Id, Market.PriceOf(part).Cents, (int)Math.Ceiling(5 * scale), budget);
            }
        }

        private static long CarWholesalePrice(MotorModel model) => model.Price * 84;

        private long BuyOutletInventory(ListedOutlet outlet, CompanyGovernance governance, string id, long unitCost, int target, long budget)
        {
            unitCost = Math.Max(1, (long)Math.Round(unitCost * (1 - governance.ResearchPower * .0004)));
            var item = OutletItem(outlet, id);
            int count = (int)Math.Min(target - (item?.Units ?? 0), budget / Math.Max(1, unitCost));
            if (count <= 0) return 0;
            if (item == null)
            {
                item = new ListedOutletStock { ProductId = id };
                outlet.Stock.Add(item);
            }
            long cost = unitCost * count;
            item.Units += count;
            item.BookCents += cost;
            governance.CashCents -= cost;
            outlet.Today.PurchaseCents += cost;
            return cost;
        }

        private static void RecordOutletSale(ListedOutlet outlet, CompanyGovernance governance, ListedOutletStock item, long price, long directCost = 0)
        {
            long cost = directCost;
            if (item != null)
            {
                long stockCost = item.BookCents / item.Units;
                item.Units--;
                item.BookCents -= stockCost;
                cost += stockCost;
            }
            governance.CashCents += price - directCost;
            outlet.Today.RevenueCents += price;
            outlet.Today.CostCents += cost;
            outlet.Today.Sales++;
        }

        private void RecordPlayerDealerPurchase(MotorModel model)
        {
            var outlet = OutletAt(CurrentPlace?.Id);
            if (outlet == null) return;
            var accounts = BeginOutletTrading(outlet);
            var item = OutletItem(outlet, model.Id);
            RecordOutletSale(outlet, accounts, item?.Units > 0 ? item : null, model.Price * 100,
                item?.Units > 0 ? 0 : model.Price * 90);
        }

        private string DealerTradeInFundsBlocker(Money price)
        {
            var outlet = OutletAt(CurrentPlace?.Id);
            if (outlet == null) return null;
            var accounts = BeginOutletTrading(outlet);
            return accounts.CashCents < price.Cents ? "车行周转金不足，暂时不能回收这台车。" : null;
        }

        private void RecordDealerTradeIn(Money price)
        {
            var outlet = OutletAt(CurrentPlace?.Id);
            if (outlet == null) return;
            var accounts = BeginOutletTrading(outlet);
            accounts.CashCents -= price.Cents;
            outlet.TradeInBookCents += price.Cents;
            outlet.Today.PurchaseCents += price.Cents;
        }

        private void RecordDealerWorkshopPayment(Money price)
        {
            var outlet = OutletAt(CurrentPlace?.Id);
            if (outlet == null) return;
            var accounts = BeginOutletTrading(outlet);
            RecordOutletService(outlet, accounts, price);
        }

        private static void RecordOutletService(ListedOutlet outlet, CompanyGovernance accounts, Money price)
        {
            long partsCost = price.Cents / 2;
            accounts.CashCents += price.Cents - partsCost;
            outlet.Today.RevenueCents += price.Cents;
            outlet.Today.CostCents += partsCost;
            outlet.Today.ServiceOrders++;
        }

        private GameRandom OutletDemandRandom(ListedOutlet outlet, GameTimestamp now) =>
            new(unchecked((ulong)now.TotalMinutes * 1103515245UL + (uint)_stockMarket.CompanyEventSeed + (uint)outlet.Generation * 7919UL));

        private void SimulateDealerOrder(ListedOutlet outlet, CompanyGovernance governance, GameTimestamp now)
        {
            var rng = OutletDemandRandom(outlet, now);
            double season = .56 + Math.Sin(now.Date.TotalDays * Math.PI / 90) * .31;
            if (governance.PromotionUntilDay > now.Date.TotalDays) season += .14;
            if (outlet.ArrearsCents > 0) season += .16;
            season = Math.Min(1, season * (1 + governance.BrandPower * .0015));
            if (rng.Chance(.45))
                RecordOutletService(outlet, governance, Money.FromYuan(450 + rng.Next(0, 1250)));
            if (!rng.Chance(season)) return;
            string id = CarStockModels[rng.Next(0, CarStockModels.Length)];
            var item = OutletItem(outlet, id);
            if (item?.Units > 0)
                RecordOutletSale(outlet, governance, item, MotorCatalog.Get(id).Price * (outlet.ArrearsCents > 0 ? 93 : 100));
        }

        private bool InSharedComputerMarket(OwnedShop shop, GameTimestamp now) =>
            shop.Rented && shop.RetailKind == "computer" && now.MinuteOfDay >= 600 && now.MinuteOfDay < 1200
            && OutletAt(ListedComputerPlaceId) is { Closed: false } && QuestCompleted("sale")
            && CompetitionNeighbors(City.GetPlace(ListedComputerPlaceId)).Contains(shop.Place.Id);

        private void AllocateSharedComputerCustomer(ListedOutlet outlet, CompanyGovernance governance, GameTimestamp now)
        {
            var rng = OutletDemandRandom(outlet, now);
            bool promoted = governance.PromotionUntilDay > now.Date.TotalDays;
            if (!rng.Chance(Math.Max(promoted ? .90 : .78, .78 * (1 + governance.BrandPower * .0015)))) return;
            // A single shopping intent owns a product and a budget before it chooses a counter.
            var part = ComputerStockModels[rng.Next(0, ComputerStockModels.Length)];
            long reference = Market.PriceOf(part).Cents;
            long budget = (long)(reference * rng.Range(1.12, 1.50));
            var item = OutletItem(outlet, part.Id);
            long rivalPrice = ListedComputerPrice(reference).Cents;
            bool hasRivalOffer = item?.Units > 0 && rivalPrice <= budget;
            double best = hasRivalOffer ? rivalPrice * rng.Range(.95, 1.08) * (promoted ? .93 : 1)
                : double.PositiveInfinity;
            OwnedShop selected = null;
            foreach (var shop in _shops)
            {
                bool playerPresent = CityPlayerCanWork(shop);
                if (!InSharedComputerMarket(shop, now) || !shop.Sim.IsOpenAt(now, playerPresent) || shop.Sim.OnShelf(part) == 0) continue;
                long price = shop.Sim.PriceOf(part).Cents;
                if (price > budget) continue;
                double service = Math.Clamp(shop.Sim.EffectiveShopReputation / 1000.0 + (playerPresent ? .03 : 0), 0, .15);
                double score = price * (1 - service);
                if (score >= best) continue;
                best = score;
                selected = shop;
            }
            if (selected != null)
            {
                selected.Sim.ArriveReferral(part, null, budget, reserved: false);
                outlet.Today.SharedCustomersWonByPlayer++;
                return;
            }
            if (hasRivalOffer) RecordOutletSale(outlet, governance, item, rivalPrice);
        }

        public IReadOnlyList<PartDef> ListedComputerProducts => ComputerStockModels;
        public int ListedComputerStock(PartDef part) => _listedComputerOutlet.StartedDay < 0
            ? 5 : OutletItem(_listedComputerOutlet, part.Id)?.Units ?? 0;
        public Money ListedComputerPrice(PartDef part) => ListedComputerPrice(Market.PriceOf(part).Cents);
        private Money ListedComputerPrice(long reference) =>
            Money.FromCents(reference * (_listedComputerOutlet.ArrearsCents > 0 ? 106 : 120) / 100);

        public bool BuyListedComputerPart(PartDef part)
        {
            var outlet = OutletAt(CurrentPlace?.Id);
            if (outlet?.PlaceId != ListedComputerPlaceId || ClosedReason(CurrentPlace) != null || IsGameOver)
                return Fail("请到营业中的兴华电脑城购买。");
            if (!ComputerStockModels.Contains(part)) return false;
            var governance = BeginOutletTrading(outlet);
            var item = OutletItem(outlet, part.Id);
            if (item == null || item.Units == 0) return Fail("这款配件暂时无现货。");
            if (!CanCarry(PCShopSell.Core.Inventory.Stock.SpaceOf(part, 1) * PCShopSell.Core.Home.Backpack.KgPerSpace))
                return false;
            Money price = ListedComputerPrice(part);
            if (!Ledger.TryDebit(Clock.Today, "采购", price, part.Name)) return Fail("可用现金不足。");
            Cargo.ForceAdd(part, 1);
            RecordOutletSale(outlet, governance, item, price.Cents);
            SayFormatted($"{part.Name}已放入随身货物。");
            return true;
        }

        private void FinishOutletDay(ListedOutlet outlet, CompanyGovernance governance, int day)
        {
            if (outlet.TradeInBookCents > 0)
            {
                long resale = outlet.TradeInBookCents * 107 / 100;
                governance.CashCents += resale;
                outlet.Today.RevenueCents += resale;
                outlet.Today.CostCents += outlet.TradeInBookCents;
                outlet.TradeInBookCents = 0;
            }
            long bills = DailyOutletBills(outlet);
            outlet.Today.CostCents += bills;
            long due = outlet.ArrearsCents + bills;
            long paid = Math.Clamp(governance.CashCents, 0, due);
            governance.CashCents -= paid;
            outlet.ArrearsCents = due - paid;
            if (outlet.ArrearsCents == 0 && outlet.ArrearsSince >= 0)
            {
                outlet.ArrearsSince = -1;
                AddOutletNews(outlet.Ticker, ListedOutletNewsKind.PaymentRecovered);
            }
            else if (outlet.ArrearsCents > 0 && outlet.ArrearsSince < 0)
            {
                outlet.ArrearsSince = day;
                AddOutletNews(outlet.Ticker, ListedOutletNewsKind.PaymentWarning, outlet.ArrearsCents);
                if (StockState(outlet.Ticker)?.Units > 0) SayFormatted($"你持股的{StockName(outlet.Ticker)}资金告急。");
            }
            outlet.History.Add(outlet.Today);
            if (outlet.History.Count > 30) outlet.History.RemoveAt(0);
            var stock = StockState(outlet.Ticker);
            stock.YesterdayRevenueCents = outlet.Today.RevenueCents;
            stock.YesterdayProfitCents = outlet.Today.RevenueCents - outlet.Today.CostCents;
            governance.MonthRevenue += stock.YesterdayRevenueCents;
            governance.MonthProfit += stock.YesterdayProfitCents;
            stock.QuarterProfitCents += stock.YesterdayProfitCents;
            stock.OperatingMargin = stock.YesterdayProfitCents / (double)Math.Max(1, Math.Max(outlet.Today.RevenueCents, outlet.Today.CostCents));
            outlet.Today = new ListedOutletTradingDay { Day = day };
            long recentNet = outlet.History.Sum(row => row.RevenueCents - row.CostCents);
            decimal assets = (decimal)governance.CashCents + OutletInventoryValue(outlet) - outlet.ArrearsCents;
            decimal monthlyNet = Math.Max(0m, (decimal)recentNet * 30 / outlet.History.Count);
            stock.CompanyOperatingValueCents = (long)Math.Clamp((assets + monthlyNet * 72) / Math.Max(1, governance.TotalShares), 0m, 1_000_000m);
            if (outlet.ArrearsSince >= 0 && day - outlet.ArrearsSince >= OutletPaymentGraceDays)
                LiquidateListedOutlet(outlet, governance, stock, day);
            else if (day % 7 == 0 && !stock.PendingListing)
                AddOutletNews(outlet.Ticker, ListedOutletNewsKind.WeeklyReport, report: outlet.History[^1]);
        }

        public string ListedOutletReport(string ticker, Func<string, FormattableString, string> render)
        {
            var outlet = OutletForStock(ticker);
            if (outlet == null || outlet.Closed || outlet.History.Count == 0) return null;
            return OutletReportText(outlet.History[^1], IsCarOutlet(outlet), render);
        }

        private static string OutletReportText(ListedOutletTradingDay day, bool car, Func<string, FormattableString, string> render) =>
            car ? PresentText(render, $"昨日售车 {day.Sales} 台 · 服务 {day.ServiceOrders} 单 · 营收 {Money.FromCents(day.RevenueCents)} · 成本 {Money.FromCents(day.CostCents)}")
                : PresentText(render, $"昨日成交 {day.Sales} 单 · 选了玩家门店 {day.SharedCustomersWonByPlayer} 人 · 营收 {Money.FromCents(day.RevenueCents)} · 成本 {Money.FromCents(day.CostCents)}");

        private void AddOutletNews(string ticker, ListedOutletNewsKind kind, long cents = 0, ListedOutletTradingDay report = null)
        {
            var news = new StockNews { StockId = ticker, Minute = Clock.Now.TotalMinutes, OutletKind = kind, OutletValueCents = cents, OutletReport = report?.Copy() };
            news.Headline = ListedNewsTitle(news, StockDefinition(ticker).Name, null);
            news.Detail = ListedNewsBody(news, null, null);
            AddStockNews(news);
        }

        public static string ListedNewsTitle(StockNews news, string issuer, Func<string, FormattableString, string> render) =>
            news.OutletKind switch
            {
                ListedOutletNewsKind.WeeklyReport => PresentText(render, $"{issuer}经营周报"),
                ListedOutletNewsKind.PaymentWarning => PresentText(render, $"{issuer}周转预警"),
                ListedOutletNewsKind.PaymentRecovered => PresentText(render, $"{issuer}周转恢复"),
                ListedOutletNewsKind.Delisted => PresentText(render, $"{issuer}已清算退市"),
                ListedOutletNewsKind.Reopened => PresentText(render, "新经营者已入驻"),
                ListedOutletNewsKind.Listed => PresentText(render, $"{issuer}挂牌"),
                _ => PresentText(render, news.Headline)
            };

        public string ListedNewsBody(StockNews news, Func<string, FormattableString, string> render, Func<string, string> placeName)
        {
            bool car = news.StockId == CarIssuerId || news.StockId?.StartsWith(CarIssuerId + ":", StringComparison.Ordinal) == true;
            string placeId = car ? ListedCarPlaceId : ListedComputerPlaceId;
            Money amount = Money.FromCents(news.OutletValueCents);
            return news.OutletKind switch
            {
                ListedOutletNewsKind.WeeklyReport when news.OutletReport != null => OutletReportText(news.OutletReport, car, render),
                ListedOutletNewsKind.PaymentWarning => PresentText(render, $"到期未付 {amount}。若 {OutletPaymentGraceDays} 天内未恢复周转，公司将清算。"),
                ListedOutletNewsKind.PaymentRecovered => PresentText(render, "到期经营账款已付清。"),
                ListedOutletNewsKind.Delisted => PresentText(render, $"每股清算 {amount}。原门店停业，等待新经营者入驻。"),
                ListedOutletNewsKind.Reopened when City.HasPlace(placeId) => PresentText(render, $"{placeName?.Invoke(placeId) ?? City.GetPlace(placeId).Name}恢复营业。新公司将以自己的经营记录申请挂牌。"),
                ListedOutletNewsKind.Listed => PresentText(render, $"新证券代码 {ListedSecurityCode(news.StockId)} · 首日报价 {amount}。"),
                _ => PresentText(render, news.Detail)
            };
        }

        private void LiquidateListedOutlet(ListedOutlet outlet, CompanyGovernance governance, CityEquityState stock, int day)
        {
            long net = Math.Max(0, governance.CashCents + OutletInventoryValue(outlet) * 55 / 100 - outlet.ArrearsCents);
            long perShare = net / governance.TotalShares;
            stock.Delisted = true;
            stock.LiquidationPerShareCents = perShare;
            stock.AvailableUnits = 0;
            stock.PriceCents = perShare;
            stock.Quotes = AppendStockQuote(stock.Quotes, Clock.Now.TotalMinutes, perShare);
            stock.History = stock.Quotes.Select(quote => quote.PriceCents).ToArray();
            outlet.ReopensDay = day + OutletVacancyDays;
            outlet.Stock.Clear();
            governance.CashCents = 0;
            governance.HandoverAt = -1;
            governance.PendingControllerId = governance.PendingManagerId = null;
            foreach (var motion in governance.Resolutions.Where(motion => !motion.Closed))
            {
                motion.Closed = true;
                motion.Result = "公司已退市，议案结束。";
            }
            CloseStockShort(stock, stock.ShortUnits, forced: true, minute: Clock.Now.TotalMinutes, liquidation: true);
            foreach (var holder in governance.Holders)
            {
                long payout = holder.Shares * perShare;
                if (holder.OwnerId == PlayerShareholderId)
                {
                    if (payout > 0)
                        Ledger.Credit(Clock.Today, "退市清算", Money.FromCents(payout), StockName(stock.Id),
                            LedgerAttribution.ForAsset(stock.Id, "delisting:" + stock.Id));
                    stock.RealizedCents += payout - stock.CostCents;
                }
                else if (holder.OwnerId == PublicShareholderId) PublicInvestor(governance).CashCents += payout;
                else Investor(holder.OwnerId).CashCents += payout;
            }
            // Retain the closing shareholder register and price history as an archive.
            stock.Units = stock.CostCents = 0;
            string name = StockName(stock.Id);
            if (!stock.PendingListing)
            {
                AddOutletNews(stock.Id, ListedOutletNewsKind.Delisted, perShare);
                SayFormatted($"{name}已清算退市 · 每股清算 {Money.FromCents(perShare)}。");
            }
        }

        private void ReopenListedOutlet(ListedOutlet outlet, int day)
        {
            string previousTicker = outlet.Ticker;
            var incoming = new ListedOutlet
            {
                PlaceId = outlet.PlaceId, Generation = outlet.Generation + 1,
                Ticker = (IsCarOutlet(outlet) ? CarIssuerId : ComputerIssuerId) + ":" + (outlet.Generation + 1),
                LastTick = Clock.Now.TotalMinutes
            };
            if (IsCarOutlet(outlet)) _listedCarOutlet = incoming;
            else _listedComputerOutlet = incoming;
            var definition = StockDefinition(incoming.Ticker);
            var equity = new CityEquityState { Id = incoming.Ticker, PriceCents = definition.BaseCents, PendingListing = true };
            _cityEquities.Add(equity);
            InitializeStockCompany(equity);
            BeginOutletTrading(incoming);
            AddOutletNews(previousTicker, ListedOutletNewsKind.Reopened);
            SayFormatted($"{City.GetPlace(incoming.PlaceId).Name}已恢复营业。");
        }

        private void TryListSuccessor(ListedOutlet outlet, CompanyGovernance governance, int day)
        {
            var stock = StockState(outlet.Ticker);
            if (!stock.PendingListing || day < outlet.StartedDay + OutletListingDays || outlet.ArrearsCents > 0
                || governance.CashCents < DailyOutletBills(outlet) * 7
                || outlet.History.TakeLast(7).Sum(row => row.RevenueCents - row.CostCents) <= 0) return;
            stock.PendingListing = false;
            stock.PriceCents = stock.PreviousCloseCents = Math.Max(100, stock.CompanyOperatingValueCents);
            stock.Quotes = Array.Empty<StockQuote>();
            InitializeStockCompany(stock);
            AddOutletNews(stock.Id, ListedOutletNewsKind.Listed, stock.PriceCents);
        }

        private static CityEquityDefinition SuccessorStockDefinition(string ticker)
        {
            if (ticker == null) return null;
            int colon = ticker.IndexOf(':');
            if (colon < 0 || !int.TryParse(ticker.Substring(colon + 1), out int generation) || generation < 2) return null;
            string original = ticker.Substring(0, colon);
            if (original != CarIssuerId && original != ComputerIssuerId) return null;
            var definition = CityInvestments.Get(original);
            return new CityEquityDefinition(ticker, definition.Name, definition.Description, definition.BaseCents,
                definition.Industry, definition.DailyRevenueYuan, definition.Margin, definition.Volatility, definition.Liquidity,
                definition.RivalKind, definition.TotalShares);
        }
    }
}
