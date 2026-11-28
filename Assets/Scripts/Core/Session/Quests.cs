using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    /// <summary>
    /// 新手任务里的一步：告诉玩家现在该去哪、做什么。是否完成直接看游戏里的实际状态（租了没、买了没、摆了没……），
    /// 完成后记入存档；售货、搬家或重新布置不会撤销已完成的教学。
    /// </summary>
    public sealed class QuestDef
    {
        public string Id;

        public int Chapter;
        public QuestTarget Target;
        public Place GuideDestination;
        public bool Lesson;
        public bool QuietTransition;
        public Func<GameSession, bool> LessonReady;

        public string Title;

        /// <summary>一句话：现在去做什么（任务条上显示）。</summary>
        public string Short;

        /// <summary>详细说明：去哪里、怎么做（当前任务说明里显示）。</summary>
        public string Hint;

        public Func<GameSession, bool> Done;
        internal Func<GameSession, bool> Skip;

        /// <summary>进度文字（例如“货架 3/6”）。</summary>
        public Func<GameSession, string> Progress;

        /// <summary>完成奖励的说明；没有奖励为 null。</summary>
        public string Reward;

        /// <summary>完成时发奖励（只发一次，记在完成记号里）。</summary>
        public Action<GameSession> Grant;
        public Func<GameSession,string> RewardFor;
        public string RewardText(GameSession s, bool completed = false)
        {
            string extra = RewardFor?.Invoke(s) ?? Reward;
            if (completed && !s.Ledger.HasSource(Quests.CashRewardSource(Id))) return extra;
            string cash = $"现金 {Quests.CompletionCashReward}";
            return string.IsNullOrEmpty(extra) ? cash : cash + " · " + extra;
        }
        public QuestDef Copy()=>(QuestDef)MemberwiseClone();
    }

    public static partial class Quests
    {
        public static readonly Money CompletionCashReward = Money.FromYuan(1_000);
        internal static string CashRewardSource(string id) => "quest-reward:" + id;

        public static readonly IReadOnlyList<QuestDef> All = new[]
        {
            new QuestDef
            {
                Id = "first_meal", Title = "做第一顿饭", Target = QuestTarget.Cooker,
                Short = $"打开家里的{K("电饭锅")}，开始煮饭",
                Hint = $"选白饭和用米量，点开始焖饭。饭好后先{K("吃一碗，再把剩饭全部装进背包")}。饭盒在饭点或饿了时会自动吃。",
                Skip = s => !s.OpeningMealTutorialPending,
                Progress = s => s.Pantry.Cooking != null
                    ? $"还要 {s.Pantry.CookMinutesLeft(s.Clock.Now.TotalMinutes)} 分钟"
                    : s.Pantry.CookedBowls > 0 ? $"锅里有 {s.Pantry.CookedBowls} 碗熟饭" : null,
            },
            new QuestDef
            {
                Id = "rent", Title = "租一间铺子", Target = QuestTarget.Agency,
                Short = $"去{K("安居房产中介")}租一间铺子",
                Hint = $"签约要付{K("首周租金 + 押金 + 中介费")}，{K("预留开店设备和进货费用")}。",
                Done = s => s.HasShop,
                Progress = s => s.PendingLease != null
                    ? $"已提前签下{s.City.GetPlace(s.PendingLease.PlaceId).Name}，{s.ShopHandoverText(s.PendingLease.StartDay)}"
                    : null,
            },
            new QuestDef
            {
                Id = "mall", Title = "购齐开店设施", Target = QuestTarget.Mall,
                Short = $"去{K("宜居家具城")}买收银台和货架",
                Hint = "备齐该店型所需的开店设施。",
                QuietTransition = true,
                Done = s => s.HasShop && s.MissingOpeningFurniture().Length == 0,
                RewardFor=s=>s.OpeningRewardText("mall"),
                Grant = s => s.GrantOpeningReward("mall"),
            },
            new QuestDef
            {
                Id = "place", Title = "歇业装修，把设施摆好", Target = QuestTarget.Renovate,
                Short = $"在店里{K("装修")}，摆好收银台和货架",
                Hint = $"摆完{K("第二天开业")}。",
                Done = s => s.HasShop && s.ShopFitList().Where(n => n.Required).All(n => n.Placed >= 1),
            },
            new QuestDef
            {
                Id = "shelf", Title = "设置第一个配件货架", Target = QuestTarget.Stock,
                Short = $"把货架设成{K("处理器或显卡")}",
                Hint = $"顾客{K("只买货架上的货")}。",
                Done = s => ShelvesSet(s) >= 1,
            },
            new QuestDef
            {
                Id = "stock", Title = "进第一批货", Target = QuestTarget.Market,
                Short = $"店里要有货，缺货去{K("电子市场")}进",
                Hint = $"先卖{K("奖励的 CPU 和显卡")}。",
                Done = s => s.OpeningSupplyMarket is Place market
                    ? s.HasOpeningStockPurchase(market) : StockCount(s) >= 1,
            },
            new QuestDef
            {
                Id = "sale", Title = "开业，卖出第一单", Target = QuestTarget.Counter,
                Short = $"守在店里，给顾客{K("结账")}",
                Hint = $"{K("没人看店就关门")}。",
                Done = s => s.Ledger.Entries.Any(e => e.Category == ShopSimulation.SalesCategory || e.Category == "餐饮"&&e.Amount.IsPositive),
            },
            new QuestDef
            {
                Id = "hire", Title = "招聘并安排开店分工", Target = QuestTarget.Staff,
                Short = "按店型招人、分配岗位并安排进货",
                Hint = "到本店「员工」页查看开店所需的岗位。",
                Done = s => s.OpeningStaffDone(s.FirstStaffingShop),
            },
            new QuestDef
            {
                Id = "phone", Title = "买一部智能手机", Target = QuestTarget.PhoneShop,
                Short = $"去{K("手机店")}买智能手机",
                Hint = $"能{K("网上进货")}，也是{K("开收款码的前提")}。",
                Done = s => s.HasSmartphone,
            },
            new QuestDef
            {
                Id = "qr", Title = "开通收款码", Target = QuestTarget.PhoneShop,
                Short = $"去{K("手机店")}开通收款码",
                Hint = $"提高部分移动支付顾客的{K("购买率")}。",
                Done = s => s.HasUpgrade(ShopUpgrades.Qr),
            },
            new QuestDef
            {
                Id = "scooter", Title = "买一辆小电驴", Target = QuestTarget.ScooterDealer,
                Short = $"去{K("顺丰车行")}买一辆小电驴",
                Hint = $"在顺丰车行的「小电驴」页选购。设为通勤车后，可以在底栏切换到{K("小电驴")}，更快往返家和店铺。",
                Done = s => s.Owns(VehicleKind.EBike),
            },
            new QuestDef
            {
                Id = "bank_securities", Title = "了解借款和证券", Target = QuestTarget.BankSecurities,
                Short = $"去{K("城郊银行")}了解借款和证券交易",
                Hint = $"有空时去{K("城郊银行")}。到柜台后，先了解借款金额、利息和还款日期，再学习证券交易。",
                Lesson = true,
                LessonReady = s => s.AtBank && s.BankBlocker() == null && s.BankBorrowLessonCompleted,
                QuietTransition = true,
                Done = s => s.QuestLessonRead("bank_securities"),
                Skip = s => s.BankPlace == null || s.QuestCompleted("second_shop")
                    || s.OperatingStorefrontCount >= 2 || s.RacingUnlocked,
                Progress = s => s.AtBank ? (s.BankBorrowLessonCompleted ? "已到银行 · 了解证券交易" : "已到银行 · 了解借款")
                    : s.CityIntent?.TargetPlaceId == s.BankPlace?.Id ? "正在前往银行" : null,
            },
            new QuestDef
            {
                Id = "second_shop", Title = "开第二家店", Target = QuestTarget.Agency,
                Short = $"去{K("中介")}找间新铺，筹备第二家店",
                Hint = "去中介签下新铺并选好店型，按任务备齐设施、装修和备货，然后完成新店的第一单。",
                QuietTransition = true,
                Done = s => s.ExpansionStorefrontComplete(2),
                Progress = s => $"已开业 {Math.Min(s.OperatingStorefrontCount, 2)}/2 家",
            },
            new QuestDef
            {
                Id = "third_shop", Title = "开第三家店", Target = QuestTarget.Agency,
                Short = $"去{K("中介")}寻找新铺，筹备第三家店",
                Hint = "去中介签下新铺并选好店型，按任务备齐设施、装修和备货，然后完成新店的第一单。",
                QuietTransition = true,
                Done = s => s.ExpansionStorefrontComplete(3),
                Progress = s => $"已开业 {Math.Min(s.OperatingStorefrontCount, 3)}/3 家",
            },
            new QuestDef
            {
                Id = "racing_enrollment", Title = "办理赛车登记", Target = QuestTarget.RacingEnrollment,
                Short = "到城郊赛场车库门口按 F，找负责人办理登记",
                Hint = $"{K("结清所有贷款")}，攒够 {K($"{Money.FromYuan(GameSession.RacingCashMinimumYuan)} 自有现金")}后，"
                    + $"到{K("城郊赛场车库")}门口按 F，再找负责人免费办理登记。办完即可解锁赛车。",
                Done = s => s.RacingUnlocked,
                Skip = s => !s.RacingEnrollmentAvailable,
                Progress = s => $"自有现金 {s.CommunityOwnCash} / {Money.FromYuan(GameSession.RacingCashMinimumYuan)}"
                    + $" · {(s.HasOutstandingLoans ? "有待还贷款" : "无贷款")}",
            },
            new QuestDef
            {
                Id = "community_goal", Title = GameSession.FirstChapterTrial ? "城郊经营目标" : "城郊到社区 · 引荐条件", Target = QuestTarget.CommunityGoal,
                Short = "扩大城郊经营，结清贷款并攒够自有现金",
                Hint = $"在城郊{K($"开业至少 {DistrictNarrativeCatalog.CommunityShopMinimum} 家门店")}，{K("结清所有贷款")}，{K($"自有现金达到 {DistrictNarrativeCatalog.CommunityCashMinimumYuan / 10_000} 万元")}。"
                    + "门店打烊后仍计入，装修当天的门店从次日开始计。\n"
                    + (GameSession.FirstChapterTrial ? "三项同时达标即可完成试玩主线，可继续在城郊经营。"
                        : $"三项同时达标后，李秀兰将在 {DistrictNarrativeCatalog.InvitationDelayDays} 天后主动联系。"),
                Done = s => GameSession.FirstChapterTrial ? s.FirstChapterTrialCompleted : s.CommunityInvitationScheduledOrStarted,
                Skip = s => !s.City.IsLakeCity,
                Progress = s => $"城郊开业 {s.DistrictOperatingShops(0)}/{DistrictNarrativeCatalog.CommunityShopMinimum} 家 · "
                    + $"自有现金 {s.CommunityOwnCash} / {DistrictNarrativeCatalog.CommunityCashMinimumYuan / 10_000} 万元\n"
                    + (s.HasOutstandingLoans ? "贷款：待结清" : "贷款：无"),
            },
        }.Concat(GrowthSteps()).ToArray();

        public static QuestDef Get(string id) => All.FirstOrDefault(q => q.Id == id);

        /// <summary>任务文字里的关键信息（uGUI 富文本高亮）。</summary>
        private static string K(string text) => "<color=#FFC966>" + text + "</color>";

        // ---------- 判断用 ----------

        /// <summary>开店引导所需的货架或专用经营设施是否设置完成。</summary>
        private static int ShelvesSet(GameSession s)
        {
            if (!s.HasShop) return 0;
            if (s.RetailKind == "secondhand") return s.ShelvesOfKind("secondhand");
            if (s.RetailKind == "restaurant") return GameSession.HasRestaurantDrinkShelf(s.CurrentShop) ? 1 : 0;
            if(s.IsSpecialBusiness(s.CurrentShop))return s.SpecialFitGap(s.CurrentShop)==null?1:0;
            if(s.RetailKind!="computer")return s.ShelfIndexes().Count(i=>s.ShelfKindAt(i)?.GiftIds.Any(id=>RetailShopTypes.Sells(s.RetailKind,id))==true);
            return FurnitureCatalog.ShelfCategories.Count(c => s.ShelvesOfKind(ShelfKinds.ForCategory(c).Id) > 0);
        }

        private static int StockCount(GameSession s) => s.RetailKind=="restaurant"
            ?(s.KitchenRice(s.CurrentShop)>=.25?GameSession.RecipeIngredients.Sum(id=>s.KitchenIngredientCount(s.CurrentShop,id)):0)
            :s.RetailKind=="secondhand"?s.SpecialBusiness(s.CurrentShop.Place.Id).Used.Count(i=>i.Owned&&!i.Sold)
            :s.RetailKind!="computer"?s.PlayerShop.Stock.GoodsLines().Where(g=>RetailShopTypes.Sells(s.RetailKind,g.Key)).Sum(g=>g.Value)
            :PartCatalog.All.Sum(p => s.PlayerShop.Stock.CountAll(p));

        public static QuestDef ForShop(QuestDef source,GameSession s)
        {
            if (source?.Id == "second_shop" || source?.Id == "third_shop")
                return s.ExpansionOpeningGuide(source, source.Id == "second_shop" ? 2 : 3);
            if (source?.Id == "hire" && s.FirstStaffingShop is OwnedShop staffingShop)
                return s.OpeningStaffGuide(source, staffingShop);
            if (source?.Target == QuestTarget.Cooker)
            {
                if (s.Pantry.Cooking == null && s.Pantry.CookedBowls == 0) return source;
                var meal = source.Copy();
                meal.Short = s.Pantry.Cooking != null ? "等饭煮好，再吃或装进背包" : "吃一碗，或装一盒放进背包";
                return meal;
            }
            if (source?.Id == "mall" && s.HasShop)
            {
                var purchase = source.Copy();
                int required = GameSession.OpeningFurniture(s.RetailKind).Length;
                var missing = s.MissingOpeningFurniture().Select(FurnitureCatalog.Get).ToArray();
                purchase.Title = RetailShopTypes.Name(s.RetailKind) + " · 购齐开店设施";
                purchase.Short = missing.Length == 0 ? "开店设施已备齐"
                    : "去家具城买" + string.Join("、", missing.Select(f => f.Name));
                purchase.Hint = missing.Length == 0 ? purchase.Short
                    : "还需购买\n" + string.Join("\n", missing.Select(f => f.Name + " ×1 · " + f.Price));
                if (s.RetailKind == "restaurant" && missing.Any(f => f.Id == FurnitureCatalog.Shelf))
                    purchase.Hint += "\n货架任选一种规格。";
                purchase.Progress = _ => $"已备 {required - missing.Length}/{required} 项";
                return purchase;
            }
            if (source?.Id == "place" && s.HasShop)
            {
                var placement = source.Copy();
                var required = s.ShopFitList().Where(n => n.Required).ToArray();
                var remaining = required.Where(n => n.Placed == 0).Select(n => n.Name).ToArray();
                placement.Short = remaining.Length == 0 ? "开店设施已摆齐" : "在店里摆放" + string.Join("、", remaining);
                if (remaining.Length > 0) placement.Hint = "还需摆放\n" + string.Join("\n", remaining) + "\n\n" + source.Hint;
                placement.Progress = _ => $"已摆 {required.Length - remaining.Length}/{required.Length} 项";
                return placement;
            }
            if (source?.Id == "sale" && s.HasShop && s.IsRenovating)
            {
                var rest = source.Copy();
                rest.Target = QuestTarget.Bed;
                rest.Short = "店铺今天歇业，先回家睡觉";
                rest.Hint = "装修当天不能营业。回家到床边选择起床时间，第二天营业时再回店接待顾客，完成第一单。";
                return rest;
            }
            if (source?.Id == "stock" && s.OpeningSupplyMarket is Place market)
            {
                var purchase = source.Copy();
                if (!s.IsPlaceOpen(market))
                {
                    var opens = s.NextOpeningSupplyMarketTime(market);
                    string day = opens.Date == s.Clock.Today ? "今天" : opens.Date == s.Clock.Today.AddDays(1)
                        ? "明天" : $"{opens.Date.Month}月{opens.Date.Day}日";
                    string opening = $"{day} {opens.Hour}:{opens.Minute:00} 开门";
                    bool atHome = s.CanSleepAt(s.CurrentPlace);
                    purchase.Target = QuestTarget.Bed;
                    purchase.Short = $"{K(market.Name)}未营业，{(atHome ? "先在家休息" : "先回家休息")}。";
                    purchase.Hint = $"到床边休息。{market.Name}{opening}，开门后再去买第一批货。";
                    purchase.Progress = _ => opening;
                    return purchase;
                }
                purchase.GuideDestination = market;
                purchase.Short = $"去{K(market.Name)}买第一批货";
                purchase.Hint = s.RetailKind == "restaurant"
                    ? "按起订量批发大米或配菜，可自提或叫车送到餐馆。做饭前把后仓和背包里的食材放进冰箱。"
                    : "挑选本店能卖的商品并结账。可以自己带回店入库，也可以叫货车送到店。";
                return purchase;
            }
            if(source==null||s.RetailKind=="computer")return source;
            var q=source.Copy();
            if (q.Id == "shelf")
            {
                if (s.RetailKind == "secondhand")
                {
                    q.Title = "设置二手转售品货架";
                    q.Short = $"把货架设成{K("二手转售品")}";
                    q.Hint = "走到货架旁按 F，或在门店的库存页选择货架。点「选择摆什么」或「换品类」，在「零售商品」中选择「二手转售品」。";
                }
                else if (s.RetailKind == "restaurant")
                {
                    q.Title = "设置饮料货架";
                    q.Short = $"把货架设成{K("饮料")}";
                    q.Hint = GameSession.RestaurantDrinkShelfHint;
                }
                else if (s.IsSpecialBusiness(s.CurrentShop))
                {
                    q.Title = "准备经营设施";
                    q.Short = "按开店清单摆齐设施";
                    q.Hint = "设施摆齐后才可接待顾客。";
                }
                else
                {
                    q.Title = "设置第一个商品货架";
                    q.Short = "把货架设成与本店商品对应的品类";
                    q.Hint = "顾客只买货架上已陈列的商品。";
                }
            }
            if(q.Id=="stock")
            {
                q.Short=s.RetailKind=="restaurant"?"准备大米和配菜":s.RetailKind=="secondhand"?"准备可出售的二手商品":"准备本店品类的第一批商品";
                q.Hint="先使用开店任务赠送的库存，不足时再按本店品类进货。";
            }
            if(s.RetailKind==PetShopCatalog.ShopKind)
            {
                if(q.Id=="shelf") q.Short="把货架设成基础宠物用品，陈列首批商品";
                if(q.Id=="stock") q.Short="到暖爪宠物用品批发市场补货";
                if(q.Id=="sale" && s.OpeningPetIntakeLessonAvailable)
                    q.Short="先在柜台接待送养的主人，再完成第一笔商品结账。";
            }
            if(q.Id=="sale"&&s.RetailKind=="restaurant"){q.Short="接待一桌客人，完成备菜、烹饪与上菜";q.Hint=GameSession.RestaurantOpeningServiceHint;}
            if (s.RetailKind == "secondhand" && (q.Id == "stock" || q.Id == "sale"))
            {
                if (q.Id == "stock") q.Short = "用收购鉴定台准备第一批旧物";
                q.Hint = "在柜台打开收购鉴定台。向卖家出价收购，检查状态并定价上架。等买家拿货排队后，点「结账」。";
            }
            return q;
        }
    }

    public sealed partial class GameSession
    {
        private const string OpeningMealTutorialFlag = "tutorial:opening-meal-pending";
        private const string OpeningAgencyGuideFlag = "tutorial:opening-agency-pending";
        private const string MealDeliveryGuidePending = "guide:meal-delivery:pending";
        private const string BankBorrowLessonRead = "guide:bank-borrow:read";
        private const string OpeningGuidesFinishedFlag = "tutorial:opening-guides-finished";
        public bool OpeningGuidesFinished => Flags.Contains("tutorial:issued:second_shop")
            || Flags.Contains("tutorial:second_shop") || Flags.Contains(OpeningGuidesFinishedFlag);
        public bool OpeningMealTutorialPending => !OpeningGuidesFinished && Flags.Contains(OpeningMealTutorialFlag);
        public bool OpeningAgencyGuidePending => CurrentPlace?.Id != "agency" && LookingForFirstShop
            && Flags.Contains(OpeningAgencyGuideFlag) && City.HasPlace("agency") && CanFocusOpeningTravelTutorial;

        private bool CanPauseForTutorial => !OpeningGuidesFinished && CanFollowTutorial;
        private bool CanFollowTutorial => !IsGameOver && !IsWorking && !Racing && !_sleeping
            && !CityActivityExclusive && PendingEvent == null && PendingShopKindPlaceId == null && Trip == null;
        public bool ScooterTutorialPaused => Flags.Contains(ScooterGuidePending) && CanPauseForTutorial
            && CanUse(VehicleKind.EBike) && (Vehicle == VehicleKind.EBike
                || CarriedKg <= CommuteVehicle(VehicleKind.EBike).CargoCapacity * Backpack.KgPerSpace + 1e-9);
        public bool BankTutorialPaused
        {
            get
            {
                if (!AtBank || !QuestCompleted("scooter") || QuestCompleted("bank_securities")
                    || !CanPauseForTutorial || BankBlocker() != null)
                    return false;
                var lesson = Quests.Get("bank_securities");
                return !lesson.Done(this) && QuestStageReady(lesson);
            }
        }

        internal bool BankBorrowLessonCompleted => Flags.Contains(BankBorrowLessonRead);
        public bool BankBorrowTutorialPending => BankTutorialPaused && !BankBorrowLessonCompleted;
        public bool ConfirmBankBorrowTutorial() => BankBorrowTutorialPending && Flags.Add(BankBorrowLessonRead);
        public bool MealDeliveryTutorialPaused => HasSmartphone && !MealDeliveryEnabled
            && Flags.Contains(MealDeliveryGuidePending) && CanPauseForTutorial;
        public bool RequiredTutorialPaused => MealDeliveryTutorialPaused || ScooterTutorialPaused || BankTutorialPaused
            || OpeningTravelTutorialPaused || (OpeningRenovationStep is OpeningRenovationLesson.RenovationTab or OpeningRenovationLesson.StartPlacement)
            || OpeningShelfTutorialPaused
            || OpeningCounterTutorialPaused || OpeningStaffStep != OpeningStaffLesson.None || VenueSponsorGuidePaused;

        public const string OpeningMealLeaveBlock = "先做饭，吃一碗，再把剩下的饭全部装进背包，才能出门。";
        public bool OpeningMealEaten => Flags.Contains("tutorial:opening-meal-eaten");

        /// <summary>开局做饭引导进行到哪一步：-1 没在引导；0 还没开始焖；1 正在焖；2 饭好了等着吃；3 吃过了等着装盒。</summary>
        public int OpeningMealStep => !OpeningMealTutorialPending ? -1 : Pantry.CookedBowls > 0 ? (OpeningMealEaten ? 3 : 2) : Pantry.Cooking != null ? 1 : 0;

        private void CompleteOpeningMealTutorial()
        {
            if (!Flags.Remove(OpeningMealTutorialFlag)) return;
            Flags.Add(OpeningAgencyGuideFlag);
            CompleteQuest(Quests.Get("first_meal"));
            RefreshQuestProgress();
        }

        public bool StartOpeningAgencyTravel()
        {
            if (!OpeningAgencyGuidePending || !BeginCityTravel("agency")) return false;
            if (CityIntent?.TargetPlaceId != "agency" && CurrentPlace?.Id != "agency") return false;
            Flags.Remove(OpeningAgencyGuideFlag);
            return true;
        }

        /// <summary>只派发当前经营阶段可做的一步；没有合适任务时返回列表长度。</summary>
        public int QuestIndex()
        {
            RefreshQuestProgress();
            for (int i = 0; i < Quests.All.Count; i++)
            {
                var q = Quests.All[i];
                if (QuestCompleted(q.Id) || !QuestStageReady(q)) continue;
                Flags.Add("tutorial:issued:" + q.Id);
                return i;
            }
            return Quests.All.Count;
        }

        /// <summary>当前任务；阶段条件未到或全部完成时返回 null，不预告未来任务。</summary>
        public QuestDef CurrentQuest()
        {
            int i = QuestIndex();
            if(i>=Quests.All.Count)return null;
            if(RetailKind!="computer"&&Quests.All[i].Chapter>0)return null;
            return Quests.ForShop(Quests.All[i],this);
        }
    }
}
