using System;
using PCShopSell.Core.Inventory;

namespace PCShopSell.Core.Session
{
    /// <summary>存档格式。字段为公开小写，可直接用 Unity JsonUtility 序列化。出行中、店里的顾客不存。</summary>
    [Serializable]
    public sealed partial class SaveData
    {
        public int agencyStreetVersion;
        public string shopRetailKind, pendingRetailKind, shopCustomName;
        public GoodsLot[] shopGoodsLots;
        public AppLoan[] appLoans;
        public PriceDay[] priceDays;
        public int economicReportCadence;
        public bool weeklyPricesPending;
        public int version = 1;
        public bool hasBusiness;
        public BusinessSave business;
        public string savedAt;
        public string saveCampaignId;
        /// <summary>随机数状态（ulong 的十进制字符串，避免 JSON 精度问题）。</summary>
        public string rngState;
        public int day;
        public int minute;

        public long balanceCents;
        public SaveLedgerEntry[] ledger;

        public double[] marketFactors;
        public SaveNews[] news;
        public SaveHistory[] history;

        public string playerNode;
        public string currentPlace;
        public int vehicle;
        public int[] ownedVehicles;
        public int impoundedTricycles;
        public int impoundedEBikes;
        public bool hasBuyer;
        public bool hasSalesperson;
        public SaveEmployee buyer;
        public SaveEmployee salesperson;
        public EmployeePurchaseTrip[] employeeTrips;
        public EmployeePurchaseTrip[] employeePurchaseHistory;
        public int warehouseAccessVersion;
        public SaveEmployee[] idleEmployees;
        public bool tricycleImpounded;
        public SaveStockLine[] cargo;

        public PlayerWorkContract playerWork;
        public int weightUnitsVersion;
        public int foodShelfLifeVersion;
        public double hunger, energy, health, sleepDebt;
        public long[] sleepSpans;
        public bool hasDietStats;
        public double nutrition, mood;
        public int intelligence, charm, skill;
        public double playerStress;
        public bool hasPlayerWorkAttributes;
        public int playerStamina;
        public int lastNewsReadDay;

        public SaveStockLine[] shopStock;
        public string[] shopGoodsIds;
        public int[] shopGoodsCounts;
        public double markup;
        public string[] partMarkupIds;
        public double[] partMarkupValues;
        public string[] restockIds;
        public int[] restockTargets;
        public string restockStore;
        public bool hasRestockPolicy;
        public long restockReserveYuan, restockDailyBudgetYuan;
        public int restockReserveDays;
        public double reputation;
        public bool hasShopStanding;
        public double shopAwareness, shopReputation;
        public int accepted;
        public SaveOrder[] orders;
        public int nextOrderId;
        public int[] displayPcs;

        public string[] discoveredStores;
        public SaveStoreRecord[] storeRecords;
        public SaveOnlineOrder[] onlineOrders;
        public int nextOnlineOrderId;
        public int totalOnlineOrders;

        public SaveBargain[] bargains;

        public SaveEmployee employee;
        public bool hasAssembler;
        public SaveEmployee assembler;
        public bool hasEmployee;
        public bool everHired;
        public SaveEmployee[] candidates;
        public string recruitmentShopId;
        public int dailyCandidateDay; // 旧版存档用来识别已到店的首批应聘者。
        public long recruitmentArrivalAt; // 0 表示旧版存档，-1 表示没有待到店的批次。
        public long openingStaffWaitUntil;

        public bool monthGoalEvaluated;
        public bool monthGoalPassed;
        public int negativeCashDays;
        public bool gameOver;
        public string gameOverReason;

        public string[] upgrades;
        public string[] outfits;
        public string outfitEquipped;
        public int homeComfort;
        public SaveHome home;
        /// <summary>没有智能手机（旧存档没有这个字段，视为有）。</summary>
        public bool noPhone;
        /// <summary>手机里装的 app（旧存档没有这个字段，视为全装了）。</summary>
        public string[] apps;
        public string[] flags;
        public int phoneQuestEarliestDay, scooterQuestEarliestDay, bankQuestEarliestDay, venueSponsorGuideEarliestDay;
        public int[] scheduledDays;
        public long[] scheduledCents;
        public string[] scheduledMemos;
        public string[] eventIds;
        public int[] eventLastDays;
        public int[] randomEventDays;
        public int deferredRandomEventDay;
        public long bankDepositCents, bankInterestCents;
        // One-based game day. Old saves default to zero, which means no daily reminder has been shown.
        public int negativeCashBankReminderDayNumber;
        public double bankFraction;
        public int[] eventCounts;
        public long weekendWorkEnds;
        public ShopEmergencyLighting shopEmergencyLighting;

        // 长线目标 / 人脉 / 扩建
        public string[] milestoneIds;
        public bool[] milestonePassed;
        public int rentHikes;
        public string endingId;
        public int shopSize;

        // 租铺子：0 = 旧存档（按开局那间店、按店面大小算月租），1 = 租着铺子，2 = 还没租
        public int shopState;
        public string leasePlace;
        public string shopSalesAccountId;
        public long leaseRentCents;
        public long leaseDepositCents;
        public int leaseStartDay;
        public int shopOpenMinute;
        public int shopCloseMinute;
        public string pendingPlace;
        public long pendingRentCents;
        public long pendingDepositCents;
        public int pendingStartDay;
        public int pendingSignedDay;
        public bool pendingNewShop;

        /// <summary>主店以外的自营店（主店还在上面那些字段里）；focusShop 是当前店的序号（0 = 主店）。</summary>
        public SaveShop[] extraShops;
        public int focusShop;
        public SaveListing[] listings;
        public string[] vacantPlaces;
        public string realtyRng;

        public string[] relationIds;
        public double[] relationValues;
        public string[] giftIds;
        public int[] giftDays;
        public string[] talkIds;
        public int[] talkDays;
        public string[] lifeIds;
        public int[] lifeCounts;
        public string[] lifeDayIds;
        public int[] lifeDays;
        public string[] insiderIds;
        public int[] insiderDays;
        public string[] staffIds;
        public int[] staffDays;
        public string[] rapIds;
        public double[] rapValues;
        public string[] rapChatIds;
        public int[] rapChatDays;
        public string[] rapGiftIds;
        public int[] rapGiftDays;
        public string[] rapStoryIds;
        public int[] rapStoryCounts;
        public string[] rapStoryDayIds;
        public int[] rapStoryDays;
        public SaveSocial social;
    }

    /// <summary>档口老板、约会、行情消息相关的存档。</summary>
    [Serializable]
    public sealed class SaveSocial
    {
        public SocialMemory[] memories;
        public string[] apptNpc;
        public int[] apptSlot;
        public int[] apptDay;

        public string[] tipNpc;
        public int[] tipCategory;
        public int[] tipDirection;
        public int[] tipIssued;
        public int[] tipResolve;
        public double[] tipIndex;
        public int[] tipOutcome;

        public string[] outingIds;
        public int[] outingDays;
        public string[] inviteTryIds;
        public int[] inviteTryDays;
        public string[] tipDayIds;
        public int[] tipDays;
        public string[] scoreIds;
        public int[] scoreRight;
        public int[] scoreWrong;
        public string[] boughtKeys;
        public int[] boughtDays;
        public int[] boughtCounts;

        public double[] marketBias;
        public int[] shockDays;
        public int[] shockCategories;
        public double[] shockDeltas;
    }

    [Serializable]
    public sealed class SaveLedgerEntry
    {
        public string cashAccountId;
        public int day;
        public string category;
        public long cents;
        public string memo;
        public long balanceAfter;
    }

    [Serializable]
    public sealed class SaveNews
    {
        public int day;
        public string headline;
        public int factor;
        public double shock;
    }

    [Serializable]
    public sealed class SaveHistory
    {
        public int category;
        public double[] values;
    }

    [Serializable]
    public sealed class SaveStockLine
    {
        public string part;
        public bool boxed;
        public int count;
    }

    [Serializable]
    public sealed class SaveOrder
    {
        public int id;
        public string contractId;
        public bool companyBuildPackage;
        public int tier;
        public long priceCents;
        public long placedAt;
        public long dueAt;
        public bool partsReserved;
        public int reservedPartMask, boxedPartMask;
        public int mistakes, employeeMinutesLeft, employeeAssemblyAptitude;
    }

    [Serializable]
    public sealed class SaveStoreRecord
    {
        public string store;
        public int received;
        public int defects;
    }

    [Serializable]
    public sealed class SaveOnlineOrder
    {
        public int id;
        public string store;
        public long deliverAt;
        public long totalCents;
        public bool toHome;
        public string shopId;
        public SaveStockLine[] lines;
    }

    /// <summary>主店以外的一家自营店。</summary>
    [Serializable]
    public sealed class SaveShop
    {
        public ShopEmergencyLighting emergencyLighting;
        public double awareness, reputation;
        public string retailKind, customName;
        public string salesAccountId;
        public GoodsLot[] goodsLots;
        public string place;
        public long rentCents, depositCents;
        public int startDay, signedDay;
        public SaveStockLine[] stock;
        public string[] goodsIds;
        public int[] goodsCounts;
        public double markup;
        public int openMinute, closeMinute;
        public SaveOrder[] orders;
        public int nextOrderId;
        public int[] displayPcs;
        public string[] partMarkupIds;
        public double[] partMarkupValues;
        public bool hasEmployee, hasAssembler;
        public SaveEmployee employee, assembler, buyer, salesperson;
        public bool hasBuyer;
        public bool hasSalesperson;
        public bool autoBuild;
        public SavePlaced[] layout;
        public string[] upgrades;
        public string[] restockIds;
        public int[] restockTargets;
        public int renovationDay = -1;
        public SaveStorage locker, temp, fridge;
        public long tempSince;
        public bool boxesGiven;
    }

    [Serializable]
    public sealed class SaveBargain
    {
        public string stall;
        public int day;
        public double bonus;
    }

    [Serializable]
    public sealed class SaveEmployee
    {
        public bool hasEmployeeWellbeing;
        public EmployeeWellbeing wellbeing;
        public long candidateLeavesAt;
        public string id, transferShopId, lastPurchaseNote;
        public int transferDay = -1;
        public bool hasTransferRole, hasWorkSkills;
        public int transferRole, assemblyMinutes, purchaseMinutes;
        public EmployeePurchasePlan purchasePlan;
        public string name;
        public long wage;
        public int checkoutMinutes;
        public bool hasCharm;
        public int employeeCharm;
        public bool hasEmployeeIntelligence;
        public int employeeIntelligence;
        public bool hasEmployeeWorkAttributes;
        public int dexterity, stamina;
        public int shiftStart, shiftEnd, buildsCompleted;
        public EmployeeSchedule schedule;
        public bool hasSchedule;
        public string description;
    }

    [Serializable]
    public sealed class SaveHome
    {
        public bool saved;
        /// <summary>店面设施版本：0 = 旧存档（设施是店里自带的），1 = 设施是自己买、自己摆的家具。</summary>
        public int fixturesV;
        public string[] stockIds;
        public int[] stockCounts;
        public SavePlaced[] homeLayout;
        public SavePlaced[] shopLayout;
        public SaveParcel[] parcels;
        public SaveStorage homeFridge, mainShopFridge;
        public double riceKg;
        public double riceJin; // Legacy saves only.
        public SaveBatch[] ingredients;
        public SaveBatch[] cooked;
        /// <summary>老存档：放在家里的饭盒（读档时转进背包）。</summary>
        public SaveBatch[] packed;
        public SaveBatch[] packLunch;
        public SaveCourier[] couriers;
        public SaveResidentialFreight[] residentialFreight;
        public FurnitureBuybackOrder[] furnitureBuybacks;
        public long nextFurnitureBuybackId;
        public bool sendByCourier;
        public int renovationDay;
        public SaveBatch[] cooking;
        public long cookReadyMinute;
        public string[] visitTargets;
        public long[] visitStarts;
        public long[] visitPrices;
        public long[] visitWorkStarts;
        public double packRice;
        public SaveBatch[] packIngredients;
        public string[] giftIds;
        public int[] giftCounts;
        public string[] boxGiftIds;
        public int[] boxGiftCounts;
        public double boxRice;
        public SaveBatch[] boxIngredients;
        public SaveBatch[] boxLunch;
        public string[] boxFurnIds;
        public int[] boxFurnCounts;
        public string[] boxPartIds;
        public bool[] boxPartBoxed;
        public int[] boxPartCounts;
        public string[] packFurnIds;
        public int[] packFurnCounts;
        public string[] mallStashIds;
        public int[] mallStashCounts;
        public SaveStorage shopLocker;

        /// <summary>家里 / 主店的临时存放（纸箱放不下的东西）。</summary>
        public SaveStorage homeTemp, shopTemp;

        /// <summary>家里 / 主店的临时存放从什么时候开始有东西（游戏分钟，0 = 空着）。</summary>
        public long homeTempSince, shopTempSince;

        /// <summary>主店租下时送的纸箱已经给过了。</summary>
        public bool shopBoxesGiven;

        /// <summary>叫车送到哪：0 = 按店默认，1 = 家里，2 = 店里。</summary>
        public int courierDest;

        /// <summary>courierDest = 2 时具体送哪家店（铺面 id）；空 = 当前这家店。</summary>
        public string courierDestShop;

        /// <summary>最近一次购物配送的地址，家里或实际收货门店的铺面 id。</summary>
        public string lastPurchaseDeliveryDest;
    }

    /// <summary>一个储物处（纸箱 / 临时存放）里的米菜、饭盒、礼品、家具、配件。</summary>
    [Serializable]
    public sealed class SaveStorage
    {
        public SaveStockLine[] parts;
        public string[] giftIds;
        public int[] giftCounts;
        public double rice;
        public SaveBatch[] ingredients;
        public SaveBatch[] lunch;
        public string[] furnIds;
        public int[] furnCounts;
    }

    [Serializable]
    public sealed class SavePlaced
    {
        public string climateId;
        public string id;
        public double x;
        public double z;
        public int rot;
        /// <summary>货架摆哪类货（ShelfKinds 的 id）。</summary>
        public string item;
        public int displayLimit;
    }

    [Serializable]
    public sealed class SaveParcel
    {
        public int kind;
        public string id;
        public int count;
        public int dueDay;
        public bool toShop;
        public string shopId;
    }

    [Serializable]
    public sealed class SaveResidentialFreight
    {
        public bool hasLayout;
        public SavePlaced[] layout;
        public string residenceId;
        public SaveStorage storage;
        public SaveStorage fridge;
    }

    [Serializable]
    public sealed class SaveCourier
    {
        public string fromId;
        public string fromName;
        public bool toShop;
        public string shopId;
        public string residenceId;
        public long dueMinute;
        public long dispatchMinute;
        public long estimatedArrivalMinute;
        public int[] kinds;
        public string[] ids;
        public int[] counts;
        public double[] kilos;
        public double[] jins; // Legacy saves only.
        public bool[] boxed;
        public int[] expireDays;
        public bool[] chilled;
        public bool[] marketFish;
    }

    [Serializable]
    public sealed class SaveListing
    {
        public string place;
        public int size;
        public long rentCents;
        public int openDay;
        public int closeDay;
    }

    [Serializable]
    public sealed class SaveBatch
    {
        public string id;
        public string name;
        public double hunger;
        public double health;
        public int count;
        public int expireDay;
        public bool chilled;
        public int chilledDays;
        public string fishPotRewardId;
        public bool marketFish;
    }
}
