using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum AchievementDifficulty { Easy, Progress, Rare }

    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public AchievementDifficulty Difficulty { get; }
        public string Icon { get; }
        public string Name { get; }
        public string Description { get; }
        public string EnglishName { get; }
        public string EnglishDescription { get; }
        internal Func<GameSession, bool> Earned { get; }

        internal AchievementDefinition(string id, AchievementDifficulty difficulty, string icon, string name,
            string description, string englishName, string englishDescription, Func<GameSession, bool> earned)
        {
            Id = id;
            Difficulty = difficulty;
            Icon = icon;
            Name = name;
            Description = description;
            EnglishName = englishName;
            EnglishDescription = englishDescription;
            Earned = earned;
        }
    }

    public sealed class AchievementCategory
    {
        public string Name { get; }
        public string EnglishName { get; }
        public IReadOnlyList<AchievementDefinition> Achievements { get; }

        internal AchievementCategory(string name, string englishName, AchievementDefinition[] achievements)
        {
            Name = name;
            EnglishName = englishName;
            Achievements = Array.AsReadOnly(achievements);
        }
    }

    public sealed partial class GameSession
    {
        public static IReadOnlyList<AchievementCategory> AchievementCategories { get; } = Array.AsReadOnly(new[]
        {
            new AchievementCategory("开店起步", "Opening a Shop",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_LEASE", AchievementDifficulty.Easy, "Agency", "第一把店钥匙",
                        "签下第一间店铺。", "The First Shop Key", "Sign the lease or purchase for your first shop.", s => s.MyShopCount > 0 || s.QuestCompleted("rent")),
                    new("ACH_FIRST_COUNTER", AchievementDifficulty.Easy, "item:shop_counter", "请到这边结账",
                        "在自己的门店摆放一个收银台。", "Please Pay Here", "Place a checkout counter in one of your shops.", s => s._shops.Any(x => x.Rented && x.Layout.Any(f => FurnitureCatalog.Get(f.Id)?.Fixture == FixtureKind.Counter))),
                    new("ACH_FIRST_STOCK", AchievementDifficulty.Easy, "item:rack_strong", "货到了",
                        "完成首批开店进货。", "Stock Has Arrived", "Complete the opening stock purchase.", s => s.QuestCompleted("stock")),
                    new("ACH_FIRST_SALE", AchievementDifficulty.Easy, "Shop", "开张大吉",
                        "在自己的门店完成首笔营业收入。", "Open for Business", "Record the first sale in one of your shops.", s => s._achievementSales > 0 || s._achievementPetCheckins > 0),
                    new("ACH_FIRST_HIRE", AchievementDifficulty.Easy, "Employees", "有人搭把手",
                        "雇用第一名店员。", "A Helping Hand", "Hire your first shop employee.", s => s.EverHired),
                    new("ACH_FIRST_WAGE", AchievementDifficulty.Easy, "Hands", "亲手赚来的",
                        "收到第一笔打工工资。", "Earned by Hand", "Receive your first part-time wage.", s => s.IncomeCount("打工") >= 1),
                    new("ACH_FIRST_PRICE", AchievementDifficulty.Easy, "Pricing", "自己划的价签",
                        "确认一次店内定价。", "Your Own Price Tag", "Confirm a change to your shop pricing.", s => s.Flags.Contains("tutorial:pricing-confirmed")),
                    new("ACH_QR_PAYMENT", AchievementDifficulty.Easy, "item:upgrade:qr", "扫码收款",
                        "为门店开通收款码。", "Scan to Pay", "Enable QR payments for a shop.", s => s.QuestCompleted("qr") || s.HasUpgrade(ShopUpgrades.Qr)),
                    new("ACH_SECOND_SHOP", AchievementDifficulty.Progress, "item:shop_display", "第二块招牌",
                        "让两家直营网点满足开业条件。", "A Second Sign", "Get two directly managed shops ready to open.", s => s.OperatingStorefrontCount >= 2 || s.QuestCompleted("second_shop")),
                    new("ACH_OPENING_TEAM", AchievementDifficulty.Progress, "Procurement", "各司其职",
                        "完成开局的招聘和开店分工。", "A Team in Place", "Complete the opening staffing and assignments milestone.", s => s.QuestCompleted("hire")),
                }),

            new AchievementCategory("门店经营", "Retail Business",
                new AchievementDefinition[]
                {
                    new("ACH_THIRD_SHOP", AchievementDifficulty.Progress, "Display", "三家店的早晨",
                        "让三家直营网点满足开业条件。", "Three Shops at Dawn", "Get three directly managed shops ready to open.", s => s.OperatingStorefrontCount >= 3 || s.QuestCompleted("third_shop")),
                    new("ACH_FIVE_SHOPS", AchievementDifficulty.Rare, "Report", "连成一片",
                        "让五家直营网点同时满足开业条件。", "A Local Chain", "Get five directly managed shops ready to open at the same time.", s => s.OperatingStorefrontCount >= 5),
                    new("ACH_RETAIL_50", AchievementDifficulty.Progress, "Counter", "熟客盈门",
                        "在一局内完成 50 笔门店成交。", "Familiar Faces", "Complete 50 shop sales in one campaign.", s => s._achievementSales >= 50),
                    new("ACH_RETAIL_500", AchievementDifficulty.Rare, "Ledger", "生意做熟了",
                        "在一局内完成 500 笔门店成交。", "Business as Usual", "Complete 500 shop sales in one campaign.", s => s._achievementSales >= 500),
                    new("ACH_REVENUE_100K", AchievementDifficulty.Progress, "Cash", "十万流水",
                        "一局内门店成交收入累计达到 ¥100,000。", "One Hundred Thousand", "Reach ¥100,000 in lifetime shop sales in one campaign.", s => s._achievementSalesCents >= 10_000_000),
                    new("ACH_REVENUE_1M", AchievementDifficulty.Rare, "Stocks", "百万流水",
                        "一局内门店成交收入累计达到 ¥1,000,000。", "A Million Through the Till", "Reach ¥1,000,000 in lifetime shop sales in one campaign.", s => s._achievementSalesCents >= 100_000_000),
                    new("ACH_SALES_DAY_10K", AchievementDifficulty.Progress, "Calendar", "忙碌的一天",
                        "同一个游戏日内门店成交收入达到 ¥10,000。", "A Busy Day", "Reach ¥10,000 in shop sales in a single in-game day.", s => s._achievementBestSalesDay >= 1_000_000),
                    new("ACH_THREE_TRADES", AchievementDifficulty.Progress, "Stock", "三门生意",
                        "同时经营三种业态的直营网点。", "Three Trades", "Operate directly managed shops in three different industries at once.", s => s._shops.Where(x => x.Rented && s.ShopReadyForOperation(x)).Select(x => x.RetailKind).Distinct().Count() >= 3),
                    new("ACH_MANAGED_BRANCH", AchievementDifficulty.Progress, "Shop", "有人替你看店",
                        "开设一家园区之外的托管门店。", "In Good Hands", "Open a managed branch outside an industrial park.", s => s.ManagedVentures.Any(x => !s.IsParkVenture(x)) || s.QuestCompleted("branch")),
                    new("ACH_STORE_REPUTATION", AchievementDifficulty.Rare, "Prestige", "街坊都知道",
                        "一家门店的店铺口碑达到 90。", "The Talk of the Street", "Raise a shop's local reputation to 90.", s => s._shops.Any(x => x.Rented && x.Sim.ShopReputation >= 90)),
                }),

            new AchievementCategory("专门店", "Specialty Shops",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_PC_ORDER", AchievementDifficulty.Easy, "item:shop_bench", "第一台交付",
                        "完成第一笔整机交付。", "The First Build", "Deliver your first assembled computer.", s => s._achievementBuildDeliveries >= 1),
                    new("ACH_PC_ORDERS_20", AchievementDifficulty.Progress, "item:upgrade:selfcheck", "二十台装好了",
                        "在一局内完成 20 笔整机交付。", "Twenty Builds", "Deliver 20 assembled computers in one campaign.", s => s._achievementBuildDeliveries >= 20),
                    new("ACH_ENTERPRISE_CONTRACT", AchievementDifficulty.Progress, "Workbench", "企业来验货",
                        "按时交齐一份正式企业合同。", "Corporate Delivery", "Complete a formal enterprise contract in full and on time.", s => s.EnterpriseContracts.Any(c => !c.PersonalReferral && c.Settled && c.Completed == c.Count && c.Failed == 0)),
                    new("ACH_DIRECT_SUPPLY", AchievementDifficulty.Progress, "Truck", "源头拿货",
                        "签订直供协议并完成一次直供采购。", "Straight From the Source", "Sign a direct supply agreement and make a direct purchase.", s => s.QuestCompleted("direct")),
                    new("ACH_FIRST_RESTAURANT_ORDER", AchievementDifficulty.Easy, "item:restaurant_table", "第一桌上菜",
                        "在自己的餐馆结清第一桌餐费。", "First Table Served", "Finish the first paid meal service at your restaurant.", s => s._achievementMeals >= 1),
                    new("ACH_RESTAURANT_100", AchievementDifficulty.Rare, "item:restaurant_stove", "今天坐满了",
                        "在一局内完成 100 次有收入的餐馆上菜。", "A Full Dining Room", "Complete 100 paid meal services in one campaign.", s => s._achievementMeals >= 100),
                    new("ACH_RESTAURANT_TIPS", AchievementDifficulty.Progress, "item:cooked:egg", "客人说谢谢",
                        "在一局内收到 20 笔餐饮小费。", "Thanks for the Service", "Receive 20 restaurant tips in one campaign.", s => s.IncomeCount("餐饮小费") >= 20),
                    new("ACH_FIRST_MODEL_JOB", AchievementDifficulty.Easy, "item:model:harbor:skiff", "第一单上色",
                        "交付一件付费模型委托。", "First Coat of Paint", "Deliver a paid model commission.", s => s._achievementModelJobs >= 1),
                    new("ACH_MODEL_JOBS_25", AchievementDifficulty.Rare, "item:model:starlight:rover", "手作工坊",
                        "在一局内交付 25 件付费模型委托。", "A Workshop of Your Own", "Deliver 25 paid model commissions in one campaign.", s => s._achievementModelJobs >= 25),
                    new("ACH_SECONDHAND_SALES", AchievementDifficulty.Progress, "item:used_display", "旧物新生",
                        "在一局内完成 15 笔二手店转售。", "A Second Life", "Complete 15 used-item resales in one campaign.", s => s._achievementUsedSales >= 15),
                }),

            new AchievementCategory("宠物代养", "Pet Boarding",
                new AchievementDefinition[]
                {
                    new("ACH_PET_SHOP", AchievementDifficulty.Easy, "item:pet:catfood", "宠物用品上架",
                        "让一家宠物用品店满足开业条件。", "Pet Shop Open", "Get a pet supply shop ready to open.", s => s._shops.Any(x => s.IsPetShop(x) && s.ShopReadyForOperation(x))),
                    new("ACH_PET_HOUSE", AchievementDifficulty.Easy, "item:pet_house_small", "给它留个位置",
                        "在宠物用品店摆放代养设施。", "A Place to Stay", "Place a boarding facility in a pet supply shop.", s => s._shops.Any(x => x.Rented && s.PetHouse(x) != null)),
                    new("ACH_FIRST_PET", AchievementDifficulty.Easy, "item:pet:high:carrier", "第一位小客人",
                        "接收第一笔宠物代养订单。", "The First Little Guest", "Accept the first pet boarding booking.", s => s._achievementPetCheckins >= 1),
                    new("ACH_FIRST_PET_SETTLEMENT", AchievementDifficulty.Progress, "item:pet:mid:bowl", "主人来探望",
                        "完成第一次宠物代养周结。", "Visiting Day", "Settle the first week of a pet boarding booking.", s => s._achievementPetSettlements >= 1),
                    new("ACH_PERFECT_PET", AchievementDifficulty.Rare, "item:pet:high:catfood", "精神十足",
                        "以高于 95 的状态完成一次宠物代养周结。", "In Top Form", "Settle a boarding week with a pet above 95 condition.", null),
                    new("ACH_CAT_AND_DOG", AchievementDifficulty.Progress, "item:pet:dogfood", "猫狗同屋",
                        "在同一家店同时代养猫和狗。", "Cats and Dogs", "Board a cat and a dog in the same shop at the same time.", s => s._petBoarding.Values.Any(p => p.Stays.Any(a => a.Dog) && p.Stays.Any(a => !a.Dog))),
                    new("ACH_PET_FOUR", AchievementDifficulty.Progress, "item:pet_house_medium", "小客人满屋",
                        "在同一家店同时接待四只代养宠物。", "Four Little Guests", "Board four pets in the same shop at once.", s => s._petBoarding.Values.Any(p => p.Stays.Length >= 4)),
                    new("ACH_PET_SETTLEMENTS_20", AchievementDifficulty.Rare, "item:pet:high:bed", "二十次守约",
                        "在一局内完成 20 次宠物代养周结。", "Twenty Weeks of Care", "Settle 20 pet boarding weeks in one campaign.", s => s._achievementPetSettlements >= 20),
                    new("ACH_PET_PLAY", AchievementDifficulty.Easy, "item:pet:wand", "陪它玩一会儿",
                        "实际和一只代养宠物玩耍。", "A Little Playtime", "Play with a pet in your care.", null),
                    new("ACH_PET_REVENUE_50K", AchievementDifficulty.Rare, "item:pet_house_large", "代养口碑做起来了",
                        "一局内累计获得 ¥50,000 宠物代养收入。", "A Trusted Boarder", "Earn ¥50,000 from pet boarding in one campaign.", s => s.IncomeCents(FinanceReport.PetBoardingCategory) >= 5_000_000),
                }),

            new AchievementCategory("日常与住处", "Home and Daily Life",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_MEAL", AchievementDifficulty.Easy, "item:cooked:plain", "第一锅热饭",
                        "在家做成第一锅饭。", "The First Hot Meal", "Finish cooking your first batch of rice at home.", s => s.OpeningMealEaten || s.Pantry.CookedBowls > 0),
                    new("ACH_FULL_NIGHT", AchievementDifficulty.Easy, "item:bed_board", "好好睡一觉",
                        "在自家住处一次睡满 8 小时。", "A Full Night's Rest", "Sleep for eight hours in one session at home.", null),
                    new("ACH_NEW_LOOK", AchievementDifficulty.Easy, "item:fitting_mirror", "镜子里的新面孔",
                        "通过家中衣柜确认一次新外观。", "A New Face in the Mirror", "Save an appearance change from your home wardrobe.", null),
                    new("ACH_OUTFITS_5", AchievementDifficulty.Progress, "item:wardrobe_cloth", "五套换着穿",
                        "同时拥有五套不同的衣服。", "Five Ways to Dress", "Own five different outfits at once.", s => s.OwnedOutfits.Count >= 5),
                    new("ACH_OUTFITS_15", AchievementDifficulty.Rare, "item:wardrobe_wood", "衣柜装得下",
                        "同时拥有十五套不同的衣服。", "A Well-Stocked Wardrobe", "Own fifteen different outfits at once.", s => s.OwnedOutfits.Count >= 15),
                    new("ACH_HOME_WORKBENCH", AchievementDifficulty.Easy, "item:home_workbench", "在家也能动手",
                        "在住处装好居家工作台。", "A Bench of Your Own", "Install a home workbench in a residence.", s => s.HomeWorkbenchInstalled),
                    new("ACH_HOME_OWNER", AchievementDifficulty.Progress, "Home", "自己的房本",
                        "买下一套住宅。", "A Home of Your Own", "Buy a home.", s => s.SpendCount("购置住宅") > 0 || s.AchievementHomes() >= 1),
                    new("ACH_TWO_HOMES", AchievementDifficulty.Rare, "Agency", "两盏为我留的灯",
                        "同时拥有两套住宅。", "Two Lights Left On", "Own two homes at the same time.", s => s.AchievementHomes() >= 2),
                    new("ACH_MEAL_DELIVERY", AchievementDifficulty.Easy, "item:delivery:0", "饭送到门口",
                        "开通外卖服务。", "Dinner Delivered", "Enable meal delivery.", s => s.MealDeliveryEnabled),
                    new("ACH_MONTH_OF_LIFE", AchievementDifficulty.Easy, "Clock", "在青湾住满一个月",
                        "在同一局内度过 30 个游戏日。", "A Month in Qingwan", "Spend 30 in-game days in one campaign.", s => s.Clock.Today.TotalDays >= 30),
                }),

            new AchievementCategory("街坊与探索", "People and Places",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_METRO", AchievementDifficulty.Easy, "Station", "下一站",
                        "坐一次地铁抵达另一站。", "Next Stop", "Take the metro to another station.", null),
                    new("ACH_E_BIKE", AchievementDifficulty.Easy, "EBike", "骑着小电驴出发",
                        "拥有第一辆小电驴。", "Two Electric Wheels", "Own your first electric scooter.", s => s.VehicleCount(VehicleKind.EBike) > 0 || s.QuestCompleted("scooter")),
                    new("ACH_FIRST_CAR", AchievementDifficulty.Progress, "Car", "四个轮子",
                        "拥有第一辆轿车。", "Four Wheels", "Own your first passenger car.", s => s.VehicleCount(VehicleKind.Car) > 0),
                    new("ACH_GARAGE_FIVE", AchievementDifficulty.Rare, "Garage", "车库排成一列",
                        "同时拥有五款不同车型。", "A Lineup in the Garage", "Own five different vehicle models at once.", s => s._garage.Select(v => v.ModelId).Distinct().Count() >= 5),
                    new("ACH_COMMUNITY_DISTRICT", AchievementDifficulty.Progress, "Walk", "走进桥东",
                        "通过主线开放桥东片区。", "Across the Bridge", "Unlock the Qiaodong district through the main story.", s => s.DistrictAccessTier >= 1),
                    new("ACH_PARK_DISTRICT", AchievementDifficulty.Progress, "venue:Rowboat", "走进林荫里",
                        "通过主线开放林荫里片区。", "Under the Trees", "Unlock the Linyinli district through the main story.", s => s.DistrictAccessTier >= 2),
                    new("ACH_GARDEN_DISTRICT", AchievementDifficulty.Rare, "item:plant", "走进云庭",
                        "通过主线开放云庭片区。", "Into Yunting", "Unlock the Yunting district through the main story.", s => s.DistrictAccessTier >= 3),
                    new("ACH_FIRST_OUTING", AchievementDifficulty.Easy, "Calendar", "约好了就见面",
                        "完成一场有同伴到场的城市活动。", "See You There", "Complete a city activity with a companion present.", s => s.AchievementSharedOutings(1)),
                    new("ACH_TEN_OUTINGS", AchievementDifficulty.Progress, "Relations", "十次相约",
                        "在一局内完成十场有同伴到场的城市活动。", "Ten Days Out", "Complete ten city activities with companions present in one campaign.", s => s.AchievementSharedOutings(10)),
                    new("ACH_RELATIONSHIP_STORY", AchievementDifficulty.Rare, "Relations", "把话说开",
                        "完成一段人物关系剧情并作出结局选择。", "An Honest Conversation", "Finish a relationship story and make its final choice.", s => s._relationshipStories.Values.Any(x => x.Outcome != RelationshipStoryOutcome.Undecided)),
                }),

            new AchievementCategory("品牌与直播", "Brands and Livestreams",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_BRAND", AchievementDifficulty.Progress, "Brand", "街上有了自己的牌子",
                        "创建一个自有品牌。", "Your Name on the Label", "Create your own brand.", s => s._brands.Brands.Length > 0),
                    new("ACH_BRAND_LEVEL_2", AchievementDifficulty.Progress, "item:poster", "中级品牌",
                        "把一个品牌提升到中级。", "An Established Brand", "Upgrade a brand to the intermediate level.", s => s._brands.Brands.Any(x => x.Level >= 1)),
                    new("ACH_BRAND_LEVEL_3", AchievementDifficulty.Rare, "item:shop_poster", "高级品牌",
                        "把一个品牌提升到高级。", "A Leading Brand", "Upgrade a brand to the advanced level.", s => s._brands.Brands.Any(x => x.Level >= 2)),
                    new("ACH_FIRST_EXPO", AchievementDifficulty.Progress, "PublicServices", "第一次摆展台",
                        "实际参加并完成一次品牌展会。", "Your First Booth", "Attend and complete a brand exhibition.", s => s._brands.Exhibits.Any(x => x.Finished && !x.Missed && x.AttendanceDays > 0)),
                    new("ACH_EXPO_ORDERS", AchievementDifficulty.Rare, "venue:Ticket", "展台之外的订单",
                        "完成达成主线评审的展会及其订单交付。", "Beyond the Booth", "Complete a showcase and its deliveries that qualify for the main story.", s => s._brands.Exhibits.Any(x => x.MainlineQualified)),
                    new(FourCapitalStakesAchievement, AchievementDifficulty.Rare, "Orders", "四家在握",
                        "同时持有 4 家城市上市公司 20% 以上的股份。", "Four Stakes",
                        "Hold at least 20% of four city-listed companies at the same time.",
                        s => s.CapitalStakeCount >= DistrictNarrativeCatalog.CapitalCompanyCount),
                    new("ACH_FIRST_FOLLOW", AchievementDifficulty.Easy, "Live", "下次开播见",
                        "关注一位主播。", "See You Next Stream", "Follow a livestream creator.", s => s._kol.Followed.Length > 0),
                    new("ACH_FIRST_STREAM_GIFT", AchievementDifficulty.Easy, "item:flower_lily", "送出一点心意",
                        "在直播间送出第一份付费礼物。", "A Little Something", "Send your first paid livestream gift.", s => s.SpendCount("直播打赏") >= 1),
                    new("ACH_FIRST_AMBASSADOR", AchievementDifficulty.Progress, "Contacts", "有人为品牌站台",
                        "签下一位品牌主播。", "A Face for the Brand", "Sign a livestream creator for your brand.", s => s._kol.Contracts.Length > 0 || s.QuestCompleted("creator")),
                    new("ACH_THREE_SPECIALS", AchievementDifficulty.Rare, "Live", "连续开播",
                        "同一品牌完成三场已结算的品牌专场直播。", "Three Brand Specials", "Settle three brand livestream specials for a single brand.", s => s._kol.Sessions.Where(x => x.Settled && !string.IsNullOrEmpty(x.BrandId)).GroupBy(x => x.BrandId).Any(g => g.Count() >= 3)),
                }),

            new AchievementCategory("资产与金融", "Assets and Finance",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_DEPOSIT", AchievementDifficulty.Easy, "Cash", "存一点备用金",
                        "第一次向银行存入现金。", "Money Set Aside", "Make your first cash deposit at the bank.", s => s.SpendCount("银行存入") >= 1),
                    new("ACH_BANK_INTEREST", AchievementDifficulty.Easy, "Ledger", "存款生息",
                        "第一次收到银行存款利息。", "Interest Earned", "Earn interest on your bank deposits.", s => s.BankInterestEarned.IsPositive),
                    new("ACH_FIRST_EQUITY", AchievementDifficulty.Easy, "Stocks", "买下第一笔证券",
                        "在证券市场完成第一笔买入。", "Your First Security", "Make your first purchase in the securities market.", s => s.SpendCount("证券投资") >= 1),
                    new("ACH_FIRST_DIVIDEND", AchievementDifficulty.Progress, "Parcel", "股东的来信",
                        "收到第一笔股票分红。", "A Letter to Shareholders", "Receive your first stock dividend.", s => s.IncomeCount("股票分红") >= 1),
                    new("ACH_SHORT_PROFIT", AchievementDifficulty.Progress, "Pricing", "看跌也能赚",
                        "有一笔做空平仓取得净收益。", "Profit on the Way Down", "Close a short position at a net profit.", s => s.IncomeCount("做空平仓收益") >= 1),
                    new("ACH_DEBT_CLEARED", AchievementDifficulty.Progress, "Loans", "把欠款还上",
                        "完整结清一笔贷款。", "Paid in Full", "Repay a loan in full.", s => s._appLoans.Any(x => x.Repaid) || s.SpendCount("偿还贷款") >= 1),
                    new("ACH_STOCK_REALIZED_50K", AchievementDifficulty.Rare, "Pricing", "到手才算数",
                        "证券累计已实现净收益达到 ¥50,000。", "Profit Realized", "Reach ¥50,000 in cumulative realized investment profit.", s => s.StockTotalRealized.Cents >= 5_000_000),
                    new("ACH_INDUSTRIAL_PARK", AchievementDifficulty.Rare, "PublicServices", "园区亮灯",
                        "让自有园区的第一家托管店入驻。", "The Park Lights Up", "Open the first managed business in your industrial park.", s => s.HasPark && s.ManagedVentures.Any(s.IsParkVenture)),
                    new("ACH_FIRST_IPO", AchievementDifficulty.Rare, "Brand", "今日挂牌",
                        "让第一家自有公司正式上市。", "Listed Today", "Take your first company public.", s => s._companies.Any(x => x.ListedDay >= 0)),
                    new("ACH_NET_WORTH_2M", AchievementDifficulty.Rare, "Cash", "两百万家业",
                        "净资产达到 ¥2,000,000。", "Two Million in Net Worth", "Reach a net worth of ¥2,000,000.", s => s.NetWorth().Cents >= 200_000_000),
                }),

            new AchievementCategory("钓鱼与休闲", "Fishing and Leisure",
                new AchievementDefinition[]
                {
                    new("ACH_FIRST_FISH", AchievementDifficulty.Easy, "item:fish_crucian", "浮漂动了",
                        "亲手钓到第一条鱼。", "A Bite on the Line", "Catch your first fish.", s => s.FishCaughtTotal >= 1),
                    new("ACH_FISH_25", AchievementDifficulty.Progress, "item:fishing:pro_rod", "常在湖边坐",
                        "在一局内亲手钓到 25 条鱼。", "A Regular at the Lake", "Catch 25 fish in one campaign.", s => s.FishCaughtTotal >= 25),
                    new("ACH_FISH_100", AchievementDifficulty.Rare, "item:fish_farmed_sturgeon", "百尾入篓",
                        "在一局内亲手钓到 100 条鱼。", "A Hundred Catches", "Catch 100 fish in one campaign.", s => s.FishCaughtTotal >= 100),
                    new("ACH_FISH_SALE", AchievementDifficulty.Easy, "item:fish_carp", "鱼获换零钱",
                        "出售第一笔鱼获。", "Today's Catch for Sale", "Make your first sale of a catch.", s => s.IncomeCount("鱼获出售") >= 1),
                    new("ACH_OLD_GOODS", AchievementDifficulty.Easy, "item:oldmarket:radio", "旧货摊这一件",
                        "在旧物市场买下一件旧物。", "A Find at the Stall", "Buy an old item at the secondhand market.", s => s.SpendCount("旧物市场购买") >= 1),
                    new("ACH_OLD_GOODS_INSPECT_5", AchievementDifficulty.Progress, "item:used_buydesk", "识货的眼睛",
                        "在旧物市场检查五种不同的旧物。", "An Eye for Old Things", "Inspect five different items at the secondhand market.", s => s._oldMarket.Inspected.Length >= 5),
                    new("ACH_OLD_MARKET_HUNT", AchievementDifficulty.Easy, "item:oldmarket:camera", "淘到手了",
                        "把一件淘到的旧物实际取走。", "Something Worth Taking Home", "Keep an item found during a secondhand hunt.", s => s.CarriedMarketFindCount > 0),
                    new("ACH_FIRST_PACHINKO", AchievementDifficulty.Easy, "venue:Pachinko", "第一颗弹珠",
                        "实际发射弹珠并正常结束一次弹珠机游玩。", "The First Ball", "Launch a ball and finish a pachinko session.", null),
                    new("ACH_PACHINKO_20", AchievementDifficulty.Progress, "venue:Pachinko", "弹珠叮当响",
                        "一次弹珠机游玩返珠至少 20 颗并正常结算。", "A Rattle of Pachinko Balls", "Return at least 20 balls in a completed pachinko session.", null),
                    new("ACH_POKER_10", AchievementDifficulty.Progress, "venue:Poker", "坐够十手",
                        "在同一次德扑游玩中打完十手并离桌结算。", "Ten Hands at the Table", "Play ten hands of Texas Hold'em and settle the session.", null),
                }),

            new AchievementCategory("赛车与足球", "Racing and Football",
                new AchievementDefinition[]
                {
                    new("ACH_RACE_LICENSE", AchievementDifficulty.Easy, "Racing", "能上赛道了",
                        "完成赛车登记。", "Cleared to Race", "Complete racing registration.", s => s.RacingUnlocked),
                    new("ACH_RACE_FIRST_WIN", AchievementDifficulty.Progress, "Racing", "第一次冲线第一",
                        "取得第一场正式赛车胜利。", "First Across the Line", "Win your first official race.", s => s.RacingWins >= 1),
                    new("ACH_RACE_FIVE_WINS", AchievementDifficulty.Rare, "Racing", "五次冲线第一",
                        "在一局内取得五场正式赛车胜利。", "Five Wins on the Track", "Win five official races in one campaign.", s => s.RacingWins >= 5),
                    new("ACH_RACING_UPGRADE", AchievementDifficulty.Progress, "Garage", "改好再试",
                        "完成一次车辆改装。", "Back From the Workshop", "Complete a vehicle upgrade.", s => s.SpendCount("车辆改装") >= 1),
                    new("ACH_RACE_CHAMPION", AchievementDifficulty.Rare, "Car", "青湾赛车冠军",
                        "赢得青湾赛车锦标赛赛季总冠军。", "Qingwan Racing Champion", "Win the Qingwan racing season championship.", s => s.AchievementLeagueChampion(LeagueSport.Racing)),
                    new("ACH_FOOTBALL_TEAM", AchievementDifficulty.Easy, "Football", "五人到齐",
                        "报名青湾五人制联赛并组建自己的队伍。", "Five on the Field", "Enter the Qingwan five-a-side league with your own team.", s => s._sportSeasons.Any(x => x.Joined && x.Football)),
                    new("ACH_FOOTBALL_WIN", AchievementDifficulty.Progress, "Football", "赢下这一轮",
                        "在青湾五人制联赛取得第一场胜利。", "Three Points", "Win your first Qingwan five-a-side league match.", s => s.AchievementFootballWin()),
                    new("ACH_FOOTBALL_HAT_TRICK", AchievementDifficulty.Rare, "Football", "帽子戏法",
                        "在一场正式联赛里由同一名队员打进三球。", "Hat-Trick", "Score three goals with a single player in an official league match.", s => s._sportSeasons.Any(x => x.Football && x.Rounds.Any(r => r.ScorerGoals?.Any(g => g >= 3) == true))),
                    new("ACH_FOOTBALL_CHAMPION", AchievementDifficulty.Rare, "venue:Football", "青湾五人制冠军",
                        "赢得青湾五人制联赛赛季总冠军。", "Qingwan Five-a-Side Champion", "Win the Qingwan five-a-side season championship.", s => s.AchievementLeagueChampion(LeagueSport.Football)),
                    new("ACH_DUAL_CHAMPION", AchievementDifficulty.Rare, "Quests", "两座冠军奖杯",
                        "在同一局中同时取得赛车和五人制两类赛季总冠军。", "Two Championship Trophies", "Win both season championships in the same campaign.", s => s.AchievementLeagueChampion(LeagueSport.Racing) && s.AchievementLeagueChampion(LeagueSport.Football)),
                }),
        });

        private static readonly AchievementDefinition[] AchievementDefinitions =
            AchievementCategories.SelectMany(category => category.Achievements).ToArray();
        private static readonly HashSet<string> AchievementIds = AchievementDefinitions.Select(rule => rule.Id)
            .ToHashSet(StringComparer.Ordinal);
    }
}
