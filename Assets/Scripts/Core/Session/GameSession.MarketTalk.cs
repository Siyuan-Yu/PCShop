using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class MarketTalkNote
    {
        public string PersonId, StockFocus, Text, Subject, Horizon, Direction;
        public int Day;
        // Keep only what was actually said, including misleading rumors.
        public string QuoteId;
        public int Prediction;

        internal string Read(Func<string, string> emphasize)
        {
            if (string.IsNullOrEmpty(Subject)) return Text;
            // Keep the original source in the conversation history, with the actionable quote in the live reply.
            return (emphasize == null ? Text : "") + (emphasize?.Invoke(Horizon) ?? Horizon)
                + (emphasize?.Invoke(Subject) ?? Subject) + Direction;
        }
    }

    public sealed partial class GameSession
    {
        private readonly Dictionary<(string PersonId, string StockFocus, int Day), MarketTalkNote> _marketTalkNotes =
            new Dictionary<(string, string, int), MarketTalkNote>();
        private const int MarketTalkDays = 4;
        private int _lastMarketTalkDay = -1;

        private bool RecentMarketNote(MarketTalkNote note) => note != null && !string.IsNullOrEmpty(note.PersonId)
            && note.Day <= Clock.Today.TotalDays && (note.Day == Clock.Today.TotalDays ||
                !string.IsNullOrEmpty(note.QuoteId) && Clock.Today.TotalDays - note.Day < MarketTalkDays);

        public string HeardPartPrice(PartCategory category) => HeardPrice("part:" + category, category);
        public string HeardModelPrice(string series) => HeardPrice("model:" + series);
        public string HeardSupplyPrice(string business) => HeardPrice("goods:" + business);
        public string HeardPropertyPrice(int group) => HeardPrice("property:" + group);
        public string HeardStockPrice(string stock) => HeardPrice("stock:" + stock);

        private string HeardPrice(string quoteId, PartCategory? category = null)
        {
            int today = Clock.Today.TotalDays;
            string source = null;
            int day = -1, direction = 0;
            bool conflicting = false;
            void Consider(string id, int issued, int prediction)
            {
                if (prediction == 0 || issued > today || issued < day) return;
                if (issued == day)
                {
                    conflicting |= prediction != direction;
                    return;
                }
                source = id;
                day = issued;
                direction = prediction;
                conflicting = false;
            }
            if (category.HasValue)
                foreach (var tip in _tips)
                    if (tip.Category == category.Value && tip.Outcome == TipOutcome.Pending && tip.ResolveDay > today)
                        Consider(tip.NpcId, tip.IssuedDay, tip.Direction);
            foreach (var note in _marketTalkNotes.Values)
                if (note.QuoteId == quoteId && RecentMarketNote(note)) Consider(note.PersonId, note.Day, note.Prediction);
            if (source == null) return null;
            string when = day == today ? "今天" : day == today - 1 ? "昨天" : (today - day) + " 天前";
            if (conflicting) return when + "听到的说法有涨有跌";
            string who = CityPerson(source)?.Name ?? Npcs.Get(source)?.Name ?? "熟人";
            return who + when + "说可能会" + (direction > 0 ? "涨" : "跌");
        }

        private sealed class MarketLead
        {
            public readonly string Industry, Subject, Source, Horizon;
            public readonly double Pressure;
            public readonly int Priority;
            public readonly string StockId, QuoteId;
            public bool Stock => StockId != null;
            public readonly PartCategory? Category;

            public MarketLead(string industry, string subject, string source, double pressure, int priority = 1,
                string horizon = "接下来几天", string stockId = null, PartCategory? category = null, string quoteId = null)
            {
                Industry = industry;
                Subject = subject;
                Source = source;
                Pressure = pressure;
                Priority = priority;
                Horizon = horizon;
                StockId = stockId;
                Category = category;
                QuoteId = category.HasValue ? "part:" + category.Value : stockId != null ? "stock:" + stockId : quoteId;
            }
        }

        public bool WillDiscussPrices(string id) => !string.IsNullOrEmpty(id) && (Relation(id) >= NpcTalk.InsiderRelation || PersonBarBuzzed(id));

        public string MarketTalkBlocker(string id, bool remote = false)
        {
            if (string.IsNullOrEmpty(id)) return "现在找不到这个人。";
            if (IsGameOver) return "现在不能交谈。";
            if (remote && RemoteConversationBlocker(id) is string blocker) return blocker;
            if (!remote && CityPersonState(id) != null && !CitySamePlace(id)) return "对方已离开";
            return null;
        }

        public string MarketTalkTopic(string id, Place workplaceHint = null) => MarketTalkWork(id, workplaceHint).Industry switch
        {
            "硬件" => "硬件批发",
            "餐饮" => "餐饮食材",
            "地产" => "房产挂牌",
            "金融" => "股票与理财",
            "汽车" => "车市",
            "文创" => "模型与潮玩",
            "零售" => "烟酒与日用",
            "服装" => "服装批发",
            "宠物" => "宠物用品",
            "物流" => "货运",
            "家具" => "家具行情",
            CityInvestments.SoftwareServicesIndustry => "软件服务",
            _ => null
        };

        private (Place Workplace, string Industry) MarketTalkWork(string id, Place workplaceHint)
        {
            var state = CityPersonState(id);
            var person = CityPerson(id);
            var npc = Npcs.Get(id);
            var staff = Rosters.Get(id) ?? Residents.Get(id)?.Person;
            var job = CityEmploymentOf(id);
            string workId = state?.WorkPlaceId ?? person?.WorkId ?? npc?.StallId;
            var workplace = job?.Shop?.Place ?? (!string.IsNullOrEmpty(workId) && City.HasPlace(workId) ? City.GetPlace(workId) : workplaceHint);
            return (workplace, ConversationMarketIndustry(workplace, job?.Shop?.RetailKind,
                person?.Role ?? npc?.Role ?? staff?.Role, npc?.IsTipster == true));
        }

        public string ExchangeMarketTalk(string id, bool remote = false, Place workplaceHint = null,
            Func<string, string> emphasize = null, string stockFocus = null)
        {
            if (MarketTalkBlocker(id, remote) is string blocker) return blocker;
            if (!GreetPerson(id, remote)) return "现在无法和对方交谈。";
            return MarketTalkReply(id, workplaceHint, emphasize, stockFocus);
        }

        private string MarketTalkReply(string id, Place workplaceHint, Func<string, string> emphasize, string stockFocus = null)
        {
            if (!WillDiscussPrices(id))
            {
                string topic = (stockFocus == null ? null : StockDefinition(stockFocus)?.Name) ?? MarketTalkTopic(id, workplaceHint);
                if (topic == null)
                    return PresentText(NoticeRenderer, "具体报价我不熟，平时也就听些街头传闻。想问哪一行，找那行的人聊会更准。");
                if (CurrentPlace?.Business == "venue_bar" && CitySamePlace(id))
                    return PresentText(NoticeRenderer, (FormattableString)$"{topic}这事我平时只跟熟人聊。等我喝上两口，再跟你细说。");
                return PresentText(NoticeRenderer, (FormattableString)$"{topic}这事，等咱俩再熟点我就告诉你。要不哪天去酒吧喝一杯？");
            }
            int day = Clock.Today.TotalDays;
            if (_lastMarketTalkDay != day)
            {
                foreach (var old in _marketTalkNotes.Where(p => !RecentMarketNote(p.Value)).Select(p => p.Key).ToArray())
                    _marketTalkNotes.Remove(old);
                _lastMarketTalkDay = day;
            }
            var key = (PersonId: id, StockFocus: stockFocus, Day: day);
            if (_marketTalkNotes.TryGetValue(key, out var previous))
                return previous.Read(emphasize);

            string ReadNote(string text, string subject = null, string horizon = null, string direction = null,
                string quoteId = null, int prediction = 0)
            {
                var note = new MarketTalkNote { PersonId = id, StockFocus = stockFocus, Day = day, Text = text,
                    Subject = subject, Horizon = horizon, Direction = direction, QuoteId = quoteId, Prediction = prediction };
                _marketTalkNotes[key] = note;
                if (subject != null) RememberSocial(id, "交流物价 · " + note.Read(null));
                return note.Read(emphasize);
            }

            // 熟识的档口消息也从同一个话题给出。按天复用回答，周冷却只限制档口特报。
            if (stockFocus == null && InsiderBlocker(id) == null)
                return ReadNote(AskInsider(id));

            var (workplace, industry) = MarketTalkWork(id, workplaceHint);
            var talkRandom = new GameRandom(unchecked((ulong)ConversationSeed(id) * 0x9E3779B97F4A7C15UL
                ^ (ulong)day * 0xBF58476D1CE4E5B9UL));
            int Affinity(MarketLead lead)
            {
                if (lead.Industry == industry)
                    return lead.Category is PartCategory category && workplace?.Kind == PlaceKind.Wholesaler
                        && StallCarries(workplace, category) ? 3 : 2;
                if ((industry == "金融" && lead.Stock) || (industry == "物流" && !lead.Stock)) return 1;
                return 0;
            }

            var stockLeads = StockConversationLeads(day);
            var leads = (stockFocus == null ? MarketConversationLeads(day).Concat(stockLeads)
                : stockLeads.Where(lead => lead.StockId == stockFocus)).ToArray();
            var familiar = leads.Where(lead => Affinity(lead) > 0).ToArray();
            var pool = leads;
            if (familiar.Length > 0)
                pool = familiar.Length == leads.Length || talkRandom.Chance(.88)
                    ? familiar : leads.Where(lead => Affinity(lead) == 0).ToArray();
            var ranked = pool.OrderByDescending(lead => Affinity(lead)).ThenByDescending(lead => lead.Priority)
                .ThenByDescending(lead => Math.Abs(lead.Pressure)).Take(3).ToArray();
            if (ranked.Length == 0)
            {
                if (stockFocus != null)
                    return ReadNote($"{StockName(stockFocus)}这两天没传出新消息。有人说股价已经消化了之前的消息，也有人还在等公司下一份公告。");
                return ReadNote("这两天没听到谁准备改报价，也没摸清后面会怎么走。");
            }

            var signal = talkRandom.Pick(ranked);
            int connection = Affinity(signal);
            double reliability = connection switch { 3 => .91, 2 => .84, 1 => .67, _ => .52 };
            bool accurate = talkRandom.Chance(reliability);
            bool up = (signal.Pressure > 0) == accurate;
            string source = accurate ? signal.Source : AlternateMarketLead(signal, up);
            string introduction = connection >= 2 ? "刚跟同行对过口风，" : connection == 1 ? "跟我们有来往的人提到，" : "听朋友转述，";
            string direction = up ? "往上走一些" : "往下走一些";
            return ReadNote($"{introduction}{source}。照这个说法，", signal.Subject, signal.Horizon,
                $"可能会{direction}。", signal.QuoteId, up ? 1 : -1);
        }

        private static string AlternateMarketLead(MarketLead signal, bool up)
        {
            if (signal.Stock)
            {
                if (signal.Industry == CityInvestments.SoftwareServicesIndustry)
                    return up ? "有客户在追加软件许可，已经问到部署档期了"
                        : "有客户把系统验收往后推了，据说这季能确认的收入要重算";
                return up ? "有人说这家公司在谈一笔额外的渠道单，交货时间都在问了"
                    : "有人说几个大客户把订单往后推，公司正在重算这季的收入";
            }
            if (signal.Industry == "地产")
                return up ? "有几户房东在试探着提挂牌价，等下一轮一起改"
                    : "挂了很久的几套终于肯松口，好像打算一起把挂牌价放低";
            return up ? "有几个档口反映下一批分到的货比预想少，正在重排供货"
                : "有几个档口提到一批余货准备放出来，正问下游能接多少";
        }

        private IEnumerable<MarketLead> MarketConversationLeads(int today)
        {
            var news = IndustryCycles.CommodityEventOn(today + 4, Market.CommoditySeed);
            bool nearMajorMove = news.IsVolatile(Math.Max(today + 1, news.StartDay));
            if (nearMajorMove && Enum.TryParse<PartCategory>(news.Key, out var affectedPart))
            {
                int nextMoveDay = Math.Max(today + 1, news.StartDay);
                double pressure = IndustryCycles.CommodityEventFactor(news.Key, nextMoveDay, Market.CommoditySeed)
                    / IndustryCycles.CommodityEventFactor(news.Key, nextMoveDay - 1, Market.CommoditySeed) - 1;
                yield return new MarketLead("硬件", news.Name + "批发价", news.Headline, pressure, 5, category: affectedPart);
            }

            foreach (var category in Market.PendingShocks.Where(shock => shock.day > today && shock.day <= today + 4)
                .GroupBy(shock => shock.category))
            {
                int firstDay = category.Min(shock => shock.day);
                double pressure = category.Where(shock => shock.day == firstDay).Sum(shock => shock.delta);
                if (Math.Abs(pressure) < .005) continue;
                string item = PartCatalog.CategoryName(category.Key);
                string source = pressure > 0 ? $"上游开始把{item}的下一批配额往回收，几个档口还没拿到足量的确认单"
                    : $"仓库在给一批积存的{item}排出库，已经在问档口愿不愿意接";
                yield return new MarketLead("硬件", item + "批发价", source, pressure, 3, category: category.Key);
            }

            foreach (string series in ModelProducts.SeriesIds)
            {
                double current = IndustryCycles.ModelFactor(series, today, Market.CommoditySeed);
                double pressure = IndustryCycles.ModelFactor(series, today + 4, Market.CommoditySeed) / current - 1;
                if (Math.Abs(pressure) < .005) continue;
                string name = ModelProducts.SeriesName(series);
                bool affected = nearMajorMove && news.Key == series;
                string source = affected ? news.Headline : pressure > 0
                    ? $"有店家在加订{name}的模型，工坊开始排补单"
                    : $"有店家准备给{name}的现货做折扣，正在问同行的报价";
                yield return new MarketLead("文创", name + "的模型行情", source, pressure, affected ? 5 : 2, quoteId: "model:" + series);
            }

            foreach (var (industry, business, subject, goods) in new[]
            {
                ("餐饮", FarmBusiness, "食材批发价", "农贸的食材"),
                ("餐饮", FastFoodBusiness, "外带食品的进货价", "外带食品"),
                ("零售", Gifts.TobaccoBusiness, "烟酒饮料的批发价", "烟酒饮料"),
                ("零售", "花店", "鲜花批发价", "花卉"),
                ("服装", ClothingProducts.Business, "服装批发价", "服装"),
                ("宠物", PetShopCatalog.SupplierBusiness, "宠物用品的进货价", "宠物用品")
            })
            {
                double Factor(int day) => IndustryCycles.WholesaleMarketFactor(business, day, Market.CommoditySeed);
                double pressure = Factor(today + 4) / Factor(today) - 1;
                if (Math.Abs(pressure) < .006) continue;
                bool affected = nearMajorMove && news.Key == business;
                string source = affected ? news.Headline : pressure > 0 ? $"做{goods}的供货商在收紧新一批的折扣，有些单子要重报"
                    : $"做{goods}的批发商正在问谁能接下批货，愿意给接单的店多让一点";
                yield return new MarketLead(industry, subject, source, pressure, affected ? 5 : 2, quoteId: "goods:" + business);
            }

            foreach (var competition in ActiveCityCompetition("terms").Where(e => e.Response == "small" && e.EndDay <= today + 4))
            {
                string industry = ConversationMarketIndustry(null, competition.RetailKind, null, false);
                string supplier = City.HasPlace(competition.SupplierId) ? City.GetPlace(competition.SupplierId).Name : "那家供货商";
                yield return new MarketLead(industry, supplier + "的小单批发价",
                    $"{supplier}原先的小单加价快到期，有人问下批货时已经在谈撤掉这笔加价", 1 / 1.08 - 1, 3);
            }

            int propertyDay = (_propertyPriceWeek + 1) * GameDate.DaysPerWeek;
            if (propertyDay > today && propertyDay <= today + GameDate.DaysPerWeek)
            {
                var preview = new GameRandom(_propertyPriceRandom.State);
                for (int i = 0; i < _propertyPriceFactors.Length; i++)
                {
                    double current = _propertyPriceFactors[i];
                    double pressure = NextPropertyPriceFactor(current, i, preview) / current - 1;
                    if (Math.Abs(pressure) < .006) continue;
                    string subject = i switch
                    {
                        0 => "住宅挂牌价", 1 => "住宅挂牌周租", 2 => "商铺挂牌价", _ => "商铺挂牌周租"
                    };
                    string source = pressure > 0 ? "有房东向中介摸下一轮的底价，几套挂出去试水的都把要价抬了些"
                        : "有几套房源谈了几轮没签，房东已经向中介打听降一点能不能更快出手";
                    yield return new MarketLead("地产", subject, source, pressure, 2, "下轮改挂牌时", quoteId: "property:" + i);
                }
            }
        }

        private IEnumerable<MarketLead> StockConversationLeads(int today)
        {
            long now = Clock.Now.TotalMinutes;
            var nextQuotes = new List<long>();
            int tradingDays = 0;
            for (int day = today; tradingDays < 3; day++)
            {
                if (new GameDate(day).IsWeekend || day == today && Clock.MinuteOfDay >= StockSlots[StockSlots.Length - 1]) continue;
                tradingDays++;
                foreach (int slot in StockSlots)
                    if (slot >= 600 && day * 1440L + slot > now) nextQuotes.Add(day * 1440L + slot);
            }
            foreach (var company in CityInvestments.All)
            {
                var equity = StockState(company.Id);
                if (equity == null || equity.PriceCents <= 0) continue;
                string subject = company.Name + "的股价";
                StockCompanyChange? change = null;
                foreach (long quote in nextQuotes)
                {
                    change = ScheduledStockCompanyChange(company.Id, quote);
                    if (change.HasValue) break;
                }
                if (change is StockCompanyChange scheduled)
                    yield return new MarketLead(company.Industry, subject, StockRumorSource(company, scheduled),
                        StockAnnouncementShock(scheduled), 4, "接下来几个交易日", stockId: company.Id);
                else
                {
                    double pressure = StockFundamentalDrift(equity, company, (int)(nextQuotes[0] / 1440));
                    if (Math.Abs(pressure) < .003) continue;
                    string source = pressure > 0 ? $"有人按{company.Name}的经营情况重算了一遍，觉得后面能赚的钱可能比现在的股价反映的多"
                        : $"有人在重新算{company.Name}的经营账，说现在的股价对后续利润估得有点乐观";
                    yield return new MarketLead(company.Industry, subject, source, pressure, 1, "接下来几个交易日", stockId: company.Id);
                }
            }
        }

        private static string StockRumorSource(CityEquityDefinition company, StockCompanyChange change)
        {
            string name = company.Name;
            if (company.Industry == CityInvestments.SoftwareServicesIndustry)
                return name + SoftwareServicesAnnouncement(change).Rumor;
            return change switch
            {
                StockCompanyChange.NewLocations => $"有人接到{name}的新门店物料单，连招人和开张的时间都在对",
                StockCompanyChange.HigherCosts => $"给{name}供货的人说，新一轮采购报价已经报上去了，人工预算也在往上调",
                StockCompanyChange.ChannelOrders => $"跟{name}合作的渠道商正在腾仓位，据说有一批新订单等着确认",
                StockCompanyChange.Returns => $"{name}的售后点临时加派了人手，经销商说恐怕有一批货要退回来处理",
                StockCompanyChange.Efficiency => $"给{name}供货的人说，新排班和到货流程已经试过一轮，积压和损耗少了些",
                _ => $"有人收到{name}缩减几个业务点的通知，原先计划的后续订单也先撤了"
            };
        }

        private static string ConversationMarketIndustry(Place workplace, string shopKind, string role, bool tipster)
        {
            string shopIndustry = CityInvestments.RetailIndustry(shopKind);
            if (shopIndustry != null) return shopIndustry;
            if (CityInvestments.Get(workplace?.Id) is CityEquityDefinition listedCompany) return listedCompany.Industry;
            if (tipster || workplace?.Kind == PlaceKind.Wholesaler) return "硬件";
            if (workplace?.Kind == PlaceKind.Agency) return "地产";
            if (workplace?.Kind is PlaceKind.Dealer or PlaceKind.Garage) return "汽车";
            string job = (workplace?.Business ?? "") + " " + (workplace?.Name ?? "") + " " + (role ?? "");
            if (job.Contains("银行") || job.Contains("证券") || job.Contains("理财")) return "金融";
            if (job.Contains("硬件") || job.Contains("电脑") || job.Contains("电子") || job.Contains("手机") || job.Contains("显卡")) return "硬件";
            if (job.Contains("服装") || job.Contains("面料")) return "服装";
            if (job.Contains("潮玩") || job.Contains("模型") || job.Contains("文创") || job.Contains("展会") || job.Contains("会展")) return "文创";
            if (job.Contains("宠物") || job.Contains("饲养")) return "宠物";
            if (job.Contains("家具")) return "家具";
            if (job.Contains("餐") || job.Contains("厨") || job.Contains("酒吧") || job.Contains("农贸") || job.Contains("食材")) return "餐饮";
            if (job.Contains("车行") || job.Contains("赛车") || job.Contains("汽车") || job.Contains("改车")) return "汽车";
            if (job.Contains("物流") || job.Contains("货车") || job.Contains("配送") || job.Contains("骑手")) return "物流";
            if (job.Contains("房东") || job.Contains("中介") || job.Contains("地产")) return "地产";
            return job.Contains("零售") || job.Contains("便利") || job.Contains("杂货") || job.Contains("超市") ? "零售" : null;
        }
    }
}
