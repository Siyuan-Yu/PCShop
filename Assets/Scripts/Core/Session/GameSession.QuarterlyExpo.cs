using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public BrandExhibit ActiveBrandExpo=>_brands.Exhibits.Where(e=>e.Format==2&&e.Attending&&!e.Finished&&!e.Missed)
            .OrderByDescending(e=>e.Id==_brands.SelectedExpoId).ThenBy(e=>e.Decision).FirstOrDefault();
        public bool BrandExpoExclusive=>ActiveBrandExpo!=null;
        public BrandExhibit ExpoAtVenue=>_brands.Exhibits.Where(e=>e.Format==2&&!e.Missed&&BrandDay>=e.Day&&BrandDay<e.Day+4)
            .OrderByDescending(e=>e.Id==_brands.SelectedExpoId).ThenByDescending(e=>e.Attending).ThenBy(e=>e.Finished).ThenBy(e=>e.Decision).ThenByDescending(e=>e.Day).FirstOrDefault()?.Copy();
        public bool ExpoTimeAdvancing {get;private set;}
        public static string ExpoBoothName(int size)=>size==0?"小型摊位":size==1?"中型摊位":"大型摊位";
        public static int ExpoMinProducts(int size)=>size==0?1:size==1?4:6;
        public static int ExpoMaxProducts(int size)=>size==0?2:size==1?5:8;
        public static int ExpoMinKols(int size)=>size==0?1:size==1?5:8;
        public static long ExpoBoothFee(int size) => size == 0 ? 25_000 : size == 1 ? 100_000 : 300_000;
        public static long ExpoPosterFee(int size)=>size==0?0:size==1?3000:8000;
        public const int ExpoEndorserStageDecision = 3; // Legacy schedule

        private static bool ExpoEndorserDeal(BrandExhibit exhibit, BrandDeal deal) =>
            deal.BrandId == exhibit.BrandId && deal.Mode == "endorse" && !deal.Ended &&
            deal.Response != "pause" && deal.Start <= exhibit.Day && deal.End > exhibit.Day;

        public string[] ExpoEndorsers(BrandExhibit e) => e == null || e.Format != 2 || e.Finished || e.Missed
            ? Array.Empty<string>()
            : e.KolIds.Where(id => _kol.Contracts.Any(c => c.BrandId == e.BrandId && c.PersonId == id && !c.Ended && c.SignedAt <= e.Day * 1440L && c.EndAt >= (e.Day + 3) * 1440L + 1020)).Distinct().ToArray();

        public bool ExpoPersonArrived(string id)
        {
            var person = CityPersonState(id);
            return person != null && person.LocationPlaceId == "life_expo" && person.Route == null &&
                string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId);
        }

        public bool ExpoEndorserOnStage(BrandExhibit e, string id) => e != null && e.Attending && !e.Finished && !e.Missed &&
            BrandDay == e.Day && e.Decision == (e.FlowVersion > 0 ? 1 : ExpoEndorserStageDecision) && ExpoPersonArrived(id) &&
            (e.FlowVersion == 0 || ExpoMomentIsOpen(e));

        public string ExpoEndorserStatus(BrandExhibit e, string id)
        {
            if (BrandDay < e.Day || BrandDay == e.Day && Clock.MinuteOfDay < 360) return "开幕日 09:00 到场 · 13:00 舞台介绍";
            if (BrandDay > e.Day || Clock.MinuteOfDay >= 1020) return "开幕日安排已结束";
            if (ExpoEndorserOnStage(e, id)) return "正在舞台 · 品牌介绍";
            if (ExpoPersonArrived(id)) return "已到场 · 品牌展台";
            return CityPersonState(id)?.Route?.TargetPlaceId == "life_expo" ? "在路上 · 前往会展中心" : "尚未到场";
        }

        public long ExpoKolLiveReference(string id)
        {
            long rate = KolLiveSessionQuote(id);
            foreach (var contract in _kol.Contracts.Where(c => c.PersonId == id && !c.Ended && c.SignedAt <= Clock.Now.TotalMinutes && c.EndAt > Clock.Now.TotalMinutes))
                rate = Math.Max(rate, (KolLiveSessionFee(contract) + 99) / 100);
            return rate;
        }
        public long ExpoKolDayQuote(string id)
        {
            long liveQuote = ExpoKolLiveReference(id);
            long standard = Math.Min(liveQuote, QuarterlyExpoRules.KolStandardLiveQuote);
            long premium = (liveQuote - standard) / QuarterlyExpoRules.KolPremiumDivisor;
            return Math.Min(QuarterlyExpoRules.KolDayFeeCap, standard * QuarterlyExpoRules.KolStandardMultiplier + premium);
        }
        public string[] ExpoAvailableKols(string brandId,int day)=>_kol.Contracts.Where(c=>c.BrandId==brandId&&!c.Ended&&c.SignedAt<=Clock.Now.TotalMinutes&&c.EndAt>=(day+3)*1440L+1020)
            .Select(c=>c.PersonId).Distinct().ToArray();
        public string ExpoBookingBlocker(string brandId,string shopId,int booth,string[] products,string[] kols)
            => ExpoBookingBlocker(brandId,shopId,booth,products,kols,null);

        public string ExpoBookingBlocker(string brandId,string shopId,int booth,string[] products,string[] kols,
            Func<string, FormattableString, string> render)
        {
            var b=Brand(brandId);int day=NextBrandExpoDay;
            if(IsGameOver||BrandExpoExclusive||b==null||booth<0||booth>2)return PresentText(render,"当前无法报名");
            if(BrandDay>day-7)return PresentText(render,"展前7天截止报名，请等下一季度");
            if(_brands.Exhibits.Any(e=>e.BrandId==brandId&&e.Day==day))return PresentText(render,"这个品牌本季度已经报名");
            if(!BrandShops(b).Any(s=>s.Place.Id==shopId))return PresentText(render,"请选择品牌关联的同业门店");
            if(products==null||products.Length<ExpoMinProducts(booth)||products.Length>ExpoMaxProducts(booth)||products.Distinct().Count()!=products.Length)
                return PresentText(render,(FormattableString)$"{ExpoBoothName(booth)}需要选择 {ExpoMinProducts(booth)}—{ExpoMaxProducts(booth)} 种不同展品（已选 {products?.Length ?? 0} 种）");
            if(products.Any(p=>!BrandProducts(shopId).Contains(p)||BrandProductCount(shopId,p)<100))return PresentText(render,"每种展品需100件本店现货；报名后移交展务保管");
            int selectedKols = kols?.Distinct().Count() ?? 0;
            if (selectedKols < ExpoMinKols(booth) || selectedKols != kols?.Length)
                return PresentText(render,(FormattableString)$"{ExpoBoothName(booth)}需要至少 {ExpoMinKols(booth)} 位本品牌代言人（已选 {selectedKols} 位）");
            var available=ExpoAvailableKols(brandId,day);
            if(kols.Any(p=>!available.Contains(p)))return PresentText(render,"只能邀请本品牌已签约且合约覆盖全部4天的KOL");
            if(_brands.Exhibits.Any(e=>!e.Missed&&!e.Finished&&e.Day==day&&((e.KolIds??Array.Empty<string>()).Intersect(kols).Any())))return PresentText(render,"某位KOL已有同期站台安排");
            if(Ledger.Balance<Money.FromYuan(ExpoBoothFee(booth)))return PresentText(render,"摊位资金不足");
            return null;
        }
        public string ExpoDraftPosterBlocker(int booth, string person)
        {
            if (booth == 0) return null;
            if (!new[] { "life_designer", "resident_dengyue", "life_creator" }.Contains(person) || !IsMet(person))
                return "请选择已认识的海报制作人";
            if (Clock.Now.TotalMinutes + 1440 > NextBrandExpoDay * 1440L + 540)
                return "离开幕不足 24 小时";
            return Ledger.Balance < Money.FromYuan(ExpoBoothFee(booth) + ExpoPosterFee(booth)) ? "摊位与海报预算不足" : null;
        }

        public bool BookQuarterlyExpoWithPoster(string brandId, string shopId, int booth, string[] products, string[] kols, string designer)
        {
            if (ExpoDraftPosterBlocker(booth, designer) is string blocker) return Fail(blocker);
            int day = NextBrandExpoDay;
            if (!BookQuarterlyExpo(brandId, shopId, booth, products, kols)) return false;
            return booth == 0 || CommissionExpoPoster(brandId + ":expo:" + day, designer);
        }

        public bool BookQuarterlyExpo(string brandId,string shopId,int booth,string[] products,string[] kols)
        {
            string why=ExpoBookingBlocker(brandId,shopId,booth,products,kols,NoticeRenderer);if(why!=null)return Fail(why);
            if(!Ledger.TryDebit(Clock.Today,"展会摊位",Money.FromYuan(ExpoBoothFee(booth)),"季度展会4天 · "+ExpoBoothName(booth)+" · 含展务餐宿",
                new LedgerAttribution(LedgerBusinessKind.Operating,shopId:shopId,propertyId:brandId,sourceEventId:brandId+":expo:"+NextBrandExpoDay+":booth")))return false;
            var exhibits = products.Select(p => CreateExpoStock(shopId, p)).ToArray();
            foreach (var product in exhibits) BrandTake(shopId, product.ProductId, product.Reserved);
            var e=new BrandExhibit{Format=2,FlowVersion=QuarterlyExpoRules.WalkableFlow,Id=brandId+":expo:"+NextBrandExpoDay,BrandId=brandId,ShopId=shopId,ProductId=products[0],Focus="buyers",Day=NextBrandExpoDay,Booth=booth,
                KolIds=kols.ToArray(),KolDayQuotes=kols.Select(ExpoKolDayQuote).ToArray(),Products=exhibits};
            _brands.Exhibits=AppendBrand(_brands.Exhibits,e);
            Say("展会报名成功："+Brand(brandId).Name+"，"+new GameDate(e.Day)+"09:00—10:00到云帆会展中心报到；展期至"+new GameDate(e.Day+3)+"，每日09:00—17:00。已记入日程，请提前出发。");return true;
        }
        public string ExpoPosterBlocker(string id,string person)
        {
            var e=_brands.Exhibits.FirstOrDefault(x=>x.Id==id);
            if(IsGameOver||e==null||e.Format!=2||e.Booth==0||e.Attending||e.Finished||e.Missed||e.DesignerId!=null)return "当前无需或不能委托海报";
            if(!new[]{"life_designer","resident_dengyue","life_creator"}.Contains(person)||!IsMet(person))return "先认识这位设计/创作人员";
            if(Clock.Now.TotalMinutes+1440>e.Day*1440L+540)return "海报需制作24小时，已来不及在开幕前完成";
            return Ledger.Balance<Money.FromYuan(ExpoPosterFee(e.Booth))?"海报预算不足":null;
        }
        public bool CommissionExpoPoster(string id,string person)
        {
            string why=ExpoPosterBlocker(id,person);if(why!=null)return Fail(why);
            var e=_brands.Exhibits.First(x=>x.Id==id);
            if(!Ledger.TryDebit(Clock.Today,"展会海报",Money.FromYuan(ExpoPosterFee(e.Booth)),"展会海报制作 · "+CityPerson(person).Name,
                new LedgerAttribution(LedgerBusinessKind.Operating,shopId:e.ShopId,propertyId:e.BrandId,sourceEventId:e.Id+":poster")))return false;
            e.DesignerId=person;e.PosterReadyAt=Clock.Now.TotalMinutes+1440;return true;
        }
        private string ExpoIndividualStartBlocker(string id)
        {
            var e=_brands.Exhibits.FirstOrDefault(x=>x.Id==id);
            if(IsGameOver||e==null||e.Format!=2||e.Missed||e.Finished)return "展会已结束或记录不可用";
            if(e.Attending)return null;
            bool joining=ActiveBrandExpo?.Day==e.Day&&BrandDay>=e.Day&&BrandDay<e.Day+4;
            if(BrandExpoExclusive&&!joining||IsWorking||_sleeping||RunningCityActivity!=null||Trip!=null||PendingEvent!=null)return "请先结束其他工作、活动或出行";
            if(!joining&&(BrandDay!=e.Day||Clock.MinuteOfDay<QuarterlyExpoRules.Opens||Clock.MinuteOfDay>QuarterlyExpoRules.CheckInCloses))return "请于开幕当天09:00—10:00到会展中心报到";
            if(CurrentPlace?.Id!="life_expo")return "请亲自进入云帆会展中心报到";
            if(e.FlowVersion>0&&!joining&&!ExpoAtZone("reception"))return "请先走到接待区领取展牌";
            if(ShopAt(e.ShopId)?.Rented!=true)return "来源门店已关闭或搬迁，本届无法开摊；未售展品将在错过后退回家中后仓";
            if(Player.Energy<50||Player.Health<30)return "连续参展前请先休息，至少需要精力50、健康30";
            if(e.Booth>0&&(e.DesignerId==null||e.PosterReadyAt>Clock.Now.TotalMinutes))return "海报尚未制作完成";
            if(e.KolIds.Any(p=>!ExpoAvailableKols(e.BrandId,e.Day).Contains(p)))return "有站台KOL合约失效，请在开幕前更换同品牌签约KOL";
            if(e.KolIds.Any(p=>CityPersonState(p)?.LocationPlaceId!="life_expo"||CityPersonState(p)?.Route!=null||!string.IsNullOrEmpty(CityPersonState(p)?.ActivityId)))return "站台KOL尚未全部到场，请等待或处理其活动冲突";
            return null;
        }
        public bool ReplaceExpoKol(string id,string oldId,string newId)
        {
            var e=_brands.Exhibits.FirstOrDefault(x=>x.Id==id);
            if(IsGameOver||e==null||e.Format!=2||e.Attending||e.Finished||e.Missed||Clock.Now.TotalMinutes>=e.Day*1440L+540)return false;
            int index=Array.IndexOf(e.KolIds,oldId);
            if(index<0||e.KolIds.Contains(newId)||!ExpoAvailableKols(e.BrandId,e.Day).Contains(newId)
                ||_brands.Exhibits.Any(x=>x!=e&&!x.Missed&&!x.Finished&&x.Day==e.Day&&x.KolIds.Contains(newId)))return false;
            e.KolIds[index]=newId;e.KolDayQuotes[index]=ExpoKolDayQuote(newId);return true;
        }
        public bool StartQuarterlyExpo(string id)
        {
            string why=ExpoStartBlocker(id);if(why!=null)return Fail(why);
            var e=_brands.Exhibits.First(x=>x.Id==id);if(e.Attending)return false;
            var running = ActiveBrandExpo;
            int progress=running?.Decision??0;
            int flow = running?.FlowVersion ?? (e.FlowVersion > 0 ? e.FlowVersion : QuarterlyExpoRules.WalkableFlow);
            if (running == null) _brands.ExpoApproach = ExpoApproach.Manual;
            foreach(var entry in _brands.Exhibits.Where(x=>x.Format==2&&x.Day==e.Day&&!x.Attending&&!x.Finished&&!x.Missed))
            {entry.FlowVersion=flow;entry.Attending=true;entry.Started=Clock.Now.TotalMinutes;entry.Decision=entry.Stage=progress;PayExpoAttendance(entry);}
            _brands.SelectedExpoId=e.Id;return true;
        }
        private void PayExpoAttendance(BrandExhibit e)
        {
            long attendanceFee = e.KolDayQuotes.Sum();
            if(attendanceFee>0)Ledger.ForceDebit(Clock.Today,"展会KOL站台",Money.FromYuan(attendanceFee),"第"+(e.AttendanceDays+1)+"天站台费",
                new LedgerAttribution(LedgerBusinessKind.Operating,shopId:e.ShopId,propertyId:e.BrandId,sourceEventId:e.Id+":attendance:"+e.AttendanceDays));
            e.ExpoWagesCents+=attendanceFee*100;e.AttendanceDays++;
        }
        public ExpoMoment CurrentExpoMoment(string id)
        {
            var e = _brands.Exhibits.FirstOrDefault(x => x.Id == id);
            if (e == null || e.Format != 2 || e.Decision >= ExpoRoundCount(e)) return null;
            if (e.Decision == (e.FlowVersion > 0 ? 1 : ExpoEndorserStageDecision))
            {
                var presenterIds = ExpoEndorsers(e).Where(ExpoPersonArrived).ToArray();
                if (e.FlowVersion > 0)
                {
                    var available = e.KolIds.Where(ExpoPersonArrived).Where(p => !e.Dispatches.Any(d =>
                        d.PersonId == p && d.Day == BrandDay && d.Zone != "stage")).ToArray();
                    presenterIds = presenterIds.Intersect(available).ToArray();
                    if (presenterIds.Length == 0) presenterIds = available.Take(1).ToArray();
                }
                if (e.FlowVersion > 0 || presenterIds.Length > 0)
                    return ExpoMoments.BrandIntroduction(Brand(e.BrandId)?.Name ?? "本品牌",
                        presenterIds.Select(p => CityPerson(p).Name).ToArray(), e.FlowVersion > 0);
            }
            return e.FlowVersion > 0 ? ExpoMoments.WalkableAt(e.Day, e.Decision) : ExpoMoments.At(e.Day, e.Decision);
        }
        public bool ChooseExpoAction(string id,int choice)
        {
            var e=_brands.Exhibits.FirstOrDefault(x=>x.Id==id);
            if(IsGameOver||e==null||choice<0||choice>2||ExpoTimeAdvancing)return false;
            string blocker=ExpoActionBlocker(id);if(blocker!=null)return Fail(blocker);
            if(CurrentPlace?.Id!="life_expo"||BrandDay<e.Day||BrandDay>=e.Day+4)return Fail("现场互动需要本人处于本届展会的会展中心内");
            ResolveExpoMoment(e, choice, e.FlowVersion > 0);
            if (e.FlowVersion == 0) CompleteJointExpoRound(e);
            return true;
        }

        private ExpoProduct ExpoRoundProduct(BrandExhibit e, string zone)
        {
            if (e.Products.Length == 0) return null;
            var promoted = e.Products.OrderByDescending(product => ExpoDispatchPower(e, zone, product.ProductId))
                .ThenBy(product => product.Showcases).ThenByDescending(product => product.Reserved - product.Sold).ToArray();
            return promoted.FirstOrDefault(product => product.Sold < product.Reserved) ?? promoted[0];
        }

        public string ExpoRoundProductName(BrandExhibit e) => ExpoRoundProduct(e, ExpoRoundZone(e)) is ExpoProduct p
            ? BrandProductName(p.ProductId) : null;

        private void ResolveExpoMoment(BrandExhibit e, int choice, bool onsite)
        {
            var moment=CurrentExpoMoment(e.Id);
            int delta=moment.Scores[choice];
            string zone = ExpoRoundZone(e);
            var promoted = e.FlowVersion > 0 ? ExpoRoundProduct(e, zone) : null;
            if (e.FlowVersion > 0)
            {
                delta = Math.Min(delta, QuarterlyExpoRules.MomentScoreMaximum - QuarterlyExpoRules.OnsiteScore);
                if (onsite) delta += QuarterlyExpoRules.OnsiteScore - (Player.Energy < 20 ? QuarterlyExpoRules.FatiguePenalty : 0);
                e.Heat = Math.Min(100, e.Heat + (int)Math.Round(Math.Min(5, ExpoRoundDispatchPower(e, zone, null))));
                if (promoted != null)
                {
                    if (zone == "stage") promoted.Showcases++;
                    promoted.EventPoints += moment.Scores[choice] > 10 ? 2 : moment.Scores[choice] < 0 ? -2 : 0;
                }
            }
            e.Score=e.FlowVersion>0?Math.Clamp(e.Score+delta,0,ExpoScoreMaximum(e)):Math.Max(0,e.Score+delta);e.Heat=Math.Max(0,Math.Min(100,e.Heat+moment.Heat[choice]));e.Trust=Math.Max(0,Math.Min(100,e.Trust+delta/2));
            e.LastFeedback=moment.Feedback[choice];e.Journal=AppendBrand(e.Journal,"第"+(ExpoRoundDay(e)+1)+"天 · "+moment.Title+"："+moment.Options[choice]+"。"+e.LastFeedback);
            int charm=(int)e.KolIds.Select(p=>CityPersonAttributes(p).Charm).DefaultIfEmpty(0).Average(),
                iq=(int)e.KolIds.Select(p=>CityPersonAttributes(p).Intelligence).DefaultIfEmpty(0).Average();
            int responseSales = delta < 0 ? (e.FlowVersion > 0 ? QuarterlyExpoRules.VolumeSalesBonus : -3) : delta >= 15 ? 1 : 0;
            foreach(var p in e.Products)
            {
                int demand = Math.Max(0, 2 + e.Booth + (e.Heat + charm) / 70 + (e.Trust + iq) / 90 + responseSales);
                if (e.FlowVersion > 0)
                    demand = demand * 2 + (int)Math.Round(Math.Min(6, ExpoRoundDispatchPower(e, zone, p.ProductId)))
                        + (p == promoted && zone == "stage" ? 2 : 0);
                int sold = Math.Min(p.Reserved-p.Sold, demand);
                if(sold<=0)continue;p.Sold+=sold;long revenue=p.UnitCents*sold*90/100;e.RevenueCents+=revenue;
                Ledger.Credit(Clock.Today,"展会零售",Money.FromCents(revenue),BrandProductName(p.ProductId)+" ×"+sold,
                    new LedgerAttribution(LedgerBusinessKind.Operating,shopId:e.ShopId,propertyId:e.BrandId,sourceEventId:e.Id+":sale:"+e.Decision+":"+p.ProductId).Product(p.ProductId,sold,p.UnitCents));
            }
            e.Decision++;e.Stage=e.Decision;
        }
        private void AdvanceExpoTime(int minutes,bool overnight)
        {
            ExpoTimeAdvancing=true;
            try
            {
                // Catering is included in the four-day booth package. Night rest is logged,
                // while shops, wages, leases and deliveries continue on the ordinary clock.
                Player.Hunger=Math.Max(Player.Hunger,75);
                if(overnight)
                {
                    long before=Clock.Now.TotalMinutes;bool sleeping=_sleeping;_sleeping=true;
                    try{AdvanceClock(minutes);}finally{_sleeping=sleeping;}
                    _sleepHistory.Add(new[]{Math.Max(before,Clock.Now.TotalMinutes-480),Clock.Now.TotalMinutes});
                    Player.SleepDebt=0;Player.Energy=Player.MaxEnergy;Player.Hunger=90;
                }
                else AdvanceClock(minutes);
            }
            finally{ExpoTimeAdvancing=false;}
        }
        private void ReturnExpoStock(BrandExhibit e)
        {
            if(e.StockReturned)return;var shop=ShopAt(e.ShopId);
            foreach(var p in e.Products)
            {
                int remaining=p.Reserved-p.Sold;if(remaining<=0)continue;
                if(PCShopSell.Core.Catalog.PartCatalog.Exists(p.ProductId))(shop?.Sim.Stock??HomeBoxParts).ForceAdd(PCShopSell.Core.Catalog.PartCatalog.Get(p.ProductId),remaining);
                else if(shop!=null)shop.Sim.Stock.ForceAddGoods(p.ProductId,remaining);else HomeBox.AddGift(p.ProductId,remaining);
            }
            e.StockReturned=true;
        }
        private void FinishQuarterlyExpo(BrandExhibit e)
        {
            e.Finished=true;e.Attending=false;ReturnExpoStock(e);var b=Brand(e.BrandId);
            e.ResultRecorded=true;e.InfluenceBefore=b.Influence;e.ReputationBefore=b.Reputation;
            b.Influence += 30 + Math.Max(0, e.Score) / 2 + e.Booth * 20;
            int reputationGain = e.Trust >= 75 ? 12 + e.Booth * 2 : e.Trust >= 60 ? 10 + e.Booth * 2 : e.Trust >= 40 ? 5 : e.Trust < 30 ? -5 : 0;
            b.Reputation = Math.Max(0, b.Reputation + reputationGain);
            e.InfluenceAfter=b.Influence;e.ReputationAfter=b.Reputation;
            foreach(string id in e.KolIds){var career=EnsureKolCareer(id);career.Popularity=Math.Min(1000,career.Popularity+Math.Max(1,e.Heat/10));career.Followers=Math.Min(2000000,KolFollowers(id)+Math.Max(5,e.Score));var creator=Creator(id);if(creator!=null)creator.Followers=career.Followers;}
            if(e.Score>=ExpoOrderLine(e))_brands.Orders=AppendBrand(_brands.Orders,new BrandOrder{Id=e.Id+":lead",BrandId=e.BrandId,ShopId=e.ShopId,ProductId=e.ProductId,Source="expo",Count=20+e.Booth*20,Due=BrandDay+14,Influence=70,UnitCents=BrandProductPrice(e.ProductId)*90/100});
            e.LastFeedback="4天展会结束，未售展品已退回来源门店。"+(e.Score>=ExpoOrderLine(e)?"获得采购订单，请在14天内实际交货。":"本次未获得采购订单。");
            if (e.FlowVersion > 0) ApplyExpoImpact(e, b);
            RefreshBrandTraffic();Say(e.LastFeedback);
        }
        private void SettleQuarterlyExpoAbsence(int day)
        {
            foreach(var e in _brands.Exhibits.Where(x=>x.Format==2&&!x.Finished&&!x.Missed&&!x.Attending&&x.Day<day))
            {e.Missed=true;ReturnExpoStock(e);e.LastFeedback="未到场，展位与海报费用不退，未售展品退回。";}
        }
        private void InterruptBrandExpoForHealth()
        {
            foreach(var e in _brands.Exhibits.Where(x=>x.Format==2&&x.Attending&&!x.Finished&&!x.Missed).ToArray())
            {e.Attending=false;e.Missed=true;ReturnExpoStock(e);e.LastFeedback="因身体不适中断参展，保留已发生的销售和费用，未售展品退回。";}
        }
    }
}
