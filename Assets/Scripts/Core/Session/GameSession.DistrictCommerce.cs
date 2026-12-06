using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool DistrictCommerceActive=>_district.Chapter>=2&&CurrentDistrictNode!=null;
        public bool DistrictCommerceGameplay=>DistrictCommerceActive&&_district.NodeId!="expo.invitation"&&_district.NodeId!="expo.review"&&_district.NodeId!="capital.invitation"&&_district.NodeId!="capital.review";
        public BrandRecord DistrictCommerceBrand=>Brand(_district.CommerceBrandId)?.Copy();
        public string[] DistrictCommerceSteps=>_district.Chapter==2?ExpoStoryChain.ToArray():CapitalStoryChain.ToArray();
        private BrandOrder ExpoMainlineReceipt(BrandExhibit e) => e==null?null:_brands.Orders.FirstOrDefault(o=>o.Id==e.Id+":lead"&&o.BrandId==e.BrandId&&o.Source=="expo");
        private BrandExhibit DistrictBestExpo => _brands.Exhibits.Where(e=>e.BrandId==_district.CommerceBrandId&&e.Finished&&!e.Missed)
            .OrderByDescending(e=>e.Score).ThenByDescending(e=>e.Day).FirstOrDefault();
        private BrandExhibit DistrictCommerceExpo
        {
            get
            {
                var exhibits=_brands.Exhibits.Where(e=>e.BrandId==_district.CommerceBrandId&&!e.Missed).ToArray();
                // An earned qualification takes priority over a newer or higher-scoring unfinished attempt.
                return exhibits.Where(e=>e.MainlineQualified).OrderByDescending(e=>e.Score).ThenByDescending(e=>e.Day).FirstOrDefault()
                    ?? exhibits.Where(e=>e.Finished&&ExpoMainlineReceipt(e)!=null&&!ExpoMainlineReceipt(e).Failed)
                        .OrderByDescending(e=>ExpoMainlineReceipt(e).Done).ThenByDescending(e=>e.Score).ThenByDescending(e=>e.Day).FirstOrDefault()
                    ?? exhibits.Where(e=>!e.Finished).OrderByDescending(e=>e.Day).FirstOrDefault()
                    ?? DistrictBestExpo;
            }
        }
        private void RecordExpoMainlineQualifications()
        {
            // Record achievements even before this story is accepted, and never revoke an earned result.
            foreach(var e in _brands.Exhibits.Where(e=>e.Finished&&!e.Missed&&!e.MainlineQualified))
                if(ExpoMainlineReceipt(e)?.Done==true && Math.Max(e.InfluenceAfter,Brand(e.BrandId)?.Influence??0)>=100)
                    e.MainlineQualified=true;
        }
        private BrandOrder DistrictExpoReceipt=>ExpoMainlineReceipt(DistrictCommerceExpo);
        private bool DistrictBrandRevenueQualified(BrandRecord b)=>BrandRevenue(MyShops.Where(s=>s.RetailKind==b.Kind),(Clock.Today.TotalDays/30-1)*30,Clock.Today.TotalDays/30*30)>=10000000000L;
        private void StartDistrictCommerce()
        {
            if(Brand(_district.CommerceBrandId)==null)_district.CommerceBrandId=_brands.Brands.Where(b=>_district.Chapter!=3||DistrictBrandRevenueQualified(b)).OrderByDescending(b=>b.Influence).FirstOrDefault()?.Id;
        }
        public bool SelectDistrictCommerceBrand(string id)
        {
            if(_district.NodeId != "expo.invitation")return false;
            var b=Brand(id);if(b==null)return Fail("请选择满足本段引荐条件的品牌");
            _district.CommerceBrandId=id;return true;
        }
        public string DistrictCommerceBlocker
        {
            get
            {
                if(!DistrictCommerceActive)return null;
                if (DistrictCapitalActive)
                    return _district.NodeId is "capital.holdings" or "capital.review" ? GetCapitalStakeBlocker() : null;
                var b=Brand(_district.CommerceBrandId);if(b==null)return "请先选择本次引荐的品牌";
                var e=DistrictCommerceExpo;
                switch(_district.NodeId)
                {
                    case "expo.prepare": return e!=null&&!e.Missed?null:"到品牌展会页准备摊位、每种100件展品与已签约KOL；错过本届可报名下季度";
                    case "expo.reception": return e?.Finished==true?null:e?.Missed==true?"本届未完成，保留主线，下一季度重新参展":"开幕当天进入会展中心，连续4天参与事件与舞台互动";
                    case "expo.delivery": case "expo.review":
                        if(e?.Finished!=true||DistrictExpoReceipt?.Done!=true)return DistrictExpoReceipt==null&&e?.Finished==true?"本届没有获得采购订单，下季度改善现场表现后重新参展":DistrictExpoReceipt?.Failed==true?"展会订单已逾期，下季度参展取得新订单后继续":"请实际交付本品牌的展会线索订单；发货不等于到货";
                        return e.MainlineQualified||Math.Max(b.Influence,e.InfluenceAfter)>=100?null:"本品牌尚未达成知名度100，请继续经营；已完成的展会和订单不需重做";
                }
                return null;
            }
        }
        public string DistrictCommerceStatus => GetDistrictCommerceStatus();

        public string GetDistrictCommerceStatus(System.Func<string, object[], string> format = null)
        {
            string Copy(string source, params object[] values) => DistrictCopy(format, source, values);
            string Date(int day)
            {
                var date = new PCShopSell.Core.Time.GameDate(day);
                return Copy("第{0}年{1}月{2}日", date.Year, date.Month, date.Day);
            }

            if (DistrictCapitalActive)
                return Copy("大股东 {0}/{1} 家", CapitalStakeCount, DistrictNarrativeCatalog.CapitalCompanyCount);
            var brand = Brand(_district.CommerceBrandId);
            if (brand == null) return Copy("尚未选定品牌");
            if (_district.Chapter == 2)
            {
                var expo = DistrictCommerceExpo;
                var order = DistrictExpoReceipt;
                string exhibit = expo == null ? Copy("尚未报名") : expo.Missed ? Copy("本届已错过")
                    : expo.Finished ? Copy("展会已完成")
                    : expo.Format == 2 ? Copy("4天展会 · 现场进度 {0}/24", expo.Decision) : Copy("旧版展会 · 接待 {0}/3", expo.Stage);
                string delivery = order == null ? Copy("尚未取得展会订单") : order.Done ? Copy("展会订单已到货结算")
                    : order.Failed ? Copy("订单已逾期") : order.Shipped ? Copy("订单运输中，尚未到货")
                    : Copy("待发货 {0} 件 · 截止第{1}天", order.Count, order.Due + 1);
                var best = DistrictBestExpo;
                string history = best == null ? Copy("历史：尚未完成展会") : Copy("历史最高评分 {0} · {1}", best.Score, Date(best.Day));
                if (expo != null) history += "\n" + Copy("当前采用：{0} · 评分 {1}", Date(expo.Day), expo.Score);
                string credit = Copy(expo?.MainlineQualified == true ? "历史成绩已达标，无需重新参展；接任务前的记录同样有效。"
                    : "接任务前的展会与交付记录同样计入；未达标可继续下一届。");
                return string.Join("\n", Copy("{0} · 当前知名度 {1}", brand.Name, brand.Influence), history, exhibit, delivery, credit);
            }

            return null;
        }

        private void RefreshDistrictCommerce()
        {
            RecordExpoMainlineQualifications();
            // Read actual business receipts; never manufacture sales, stock or influence here.
            for(int step=0;step<6&&DistrictCommerceGameplay&&DistrictCommerceBlocker==null;step++)CompleteDistrictNode();
        }
    }
}
