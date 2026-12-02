using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PCShopSell.Core.Session;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _expoBooth;
        private string _expoDraftBrand,_expoDraftShop;
        private readonly HashSet<string> _expoProducts=new HashSet<string>(),_expoKols=new HashSet<string>();
        private Window _quarterlyExpoWindow;
        private void BuildQuarterlyExpoBooking(Transform body,Window w,BrandRecord brand,BrandBusinessState state)
        {
            int day=S.NextBrandExpoDay;
            Line(body,GameText.Translate("云帆会展中心 · 每季度一次 · 每届4天"),22,Ui.Accent);
            Line(body,GameText.Format("{0}—{1} · 每日09:00—17:00",LocalizedDate(new GameDate(day)),LocalizedDate(new GameDate(day + 3))),17);
            Line(body,GameText.Translate("展前7天截止报名"),17);
            Line(body,GameText.Translate("预订本季度摊位"),22,Ui.Accent);
            if (_expoDraftBrand != brand.Id)
            {
                _expoDraftBrand = brand.Id;
                _expoBooth = 0;
                _expoProducts.Clear();
                _expoKols.Clear();
                _expoDraftShop = null;
            }
            var sizes=Ui.Row(body,40,6);
            for(int n=0;n<3;n++)
            {int size=n;Ui.Size(Ui.Button(sizes,GameText.Translate(GameSession.ExpoBoothName(size))+" · "+Money.FromYuan(GameSession.ExpoBoothFee(size)),()=>{_expoBooth=size;_expoProducts.Clear();w.Rebuild();},17,Ui.SelectedButton(_expoBooth==size)),-1,40,1);}
            Line(body,GameText.Format("需 {0}—{1} 种展品，每种100件；至少 {2} 位签约代言人",
                GameSession.ExpoMinProducts(_expoBooth),GameSession.ExpoMaxProducts(_expoBooth),GameSession.ExpoMinKols(_expoBooth)),18,Ui.Accent);
            if (_expoBooth > 0) Line(body,GameText.Translate("另需海报"),16,Ui.Dim);
            BuildExpoBookingEndorsers(body, w, brand, state, day);
            BuildExpoBookingStock(body, w, brand);
            long dayWages=_expoKols.Sum(p=>S.ExpoKolDayQuote(p,_expoBooth));
            var fee = Money.FromYuan(GameSession.ExpoBoothFee(_expoBooth));
            var poster = Money.FromYuan(GameSession.ExpoPosterFee(_expoBooth));
            var wages = Money.FromYuan(dayWages * 4);
            Line(body,GameText.Format("报名付款 {0} · 海报 {1} · 4天站台费约{2}",fee,poster,wages),17,Ui.Warn);
            string reason=S.ExpoBookingBlocker(brand.Id,_expoDraftShop,_expoBooth,_expoProducts.ToArray(),_expoKols.ToArray(),GameText.Render);
            if(reason!=null)Line(body,reason,16,Ui.Dim);
            Ui.Size(Ui.Button(body,GameText.Translate("确认预订摊位…"),()=>
            {
                string terms = GameText.Format("{0}需支付{1}。每种展品移交100件，未售库存闭展时退回。邀请{2}位已签约代言人，4天站台费约{3}，按天结算。海报另行委托，需亲自连续参展4天。",
                    GameText.Translate(GameSession.ExpoBoothName(_expoBooth)),fee,_expoKols.Count,wages);
                ConfirmBusiness(GameText.Translate("预订4天展会"),terms,()=>
                {
                    bool booked = S.BookQuarterlyExpo(brand.Id,_expoDraftShop,_expoBooth,_expoProducts.ToArray(),_expoKols.ToArray());
                    if (booked) _expoPage = "overview";
                    w.Rebuild();
                    if (booked) OpenExpoBookingReceipt(brand.Id,day);
                });
            },18,Ui.ButtonHot,reason==null),-1,44).name="ExpoBookBooth";
        }
        private void BuildExpoBookingStock(Transform body, Window w, BrandRecord brand)
        {
            Line(body, GameText.Translate("展品供货门店"), 18, Ui.Accent);
            var sources = S.MyShops.Where(s => s.RetailKind == brand.Kind && brand.ShopIds.Contains(s.Place.Id))
                .Select(s => new
                {
                    Shop = s,
                    Ready = S.BrandProducts(s.Place.Id).Distinct().Count(p => S.BrandProductCount(s.Place.Id, p) >= 100)
                })
                .OrderByDescending(s => s.Ready).ToArray();
            if (sources.Length == 0)
            {
                _expoDraftShop = null;
                _expoProducts.Clear();
                Para(body, GameText.Translate("这个品牌还没有可供货的门店。"), 17, Ui.Warn);
                return;
            }

            int selected = Math.Max(0, Array.FindIndex(sources, s => s.Shop.Place.Id == _expoDraftShop));
            _expoDraftShop = sources[selected].Shop.Place.Id;
            Ui.Size(Ui.Choice(body, sources.Select(s => GameText.Format("{0} · 可供 {1} 种展品",S.ShopTitle(s.Shop,GameText.Render),s.Ready)), selected, i =>
            {
                _expoDraftShop = sources[i].Shop.Place.Id;
                _expoProducts.Clear();
                w.RequestRebuild();
            }), -1, 36).name = "ExpoStockSource";
            var goods = S.BrandProducts(_expoDraftShop).Distinct().ToArray();
            _expoProducts.RemoveWhere(p => !goods.Contains(p) || S.BrandProductCount(_expoDraftShop, p) < 100);
            Line(body, GameText.Format("从这家门店的库存扣除展品，每种需100件。当前已选 {0} 种。",_expoProducts.Count), 15, Ui.Dim);
            if (sources[selected].Ready < GameSession.ExpoMinProducts(_expoBooth))
                Para(body, GameText.Format("这家店只有 {0} 种商品达到100件，可以更换供货门店或先补货。",sources[selected].Ready), 16, Ui.Warn);
            foreach (string product in goods.OrderByDescending(p => S.BrandProductCount(_expoDraftShop, p) >= 100))
            {
                int count = S.BrandProductCount(_expoDraftShop, product);
                bool picked = _expoProducts.Contains(product);
                Ui.Size(Ui.Button(body, (picked ? "✓ " : "＋ ") + GameText.Format("{0} · 现货 {1} / 需100",
                    GameText.Translate(S.BrandProductName(product)),count), () =>
                {
                    if (!_expoProducts.Remove(product)) _expoProducts.Add(product);
                    w.Rebuild();
                }, 17, Ui.SelectedButton(picked), count >= 100), -1, 34);
            }
        }

        private void BuildExpoBookingEndorsers(Transform body, Window w, BrandRecord brand, BrandBusinessState state, int day)
        {
            var talents = S.ExpoAvailableKols(brand.Id, day);
            _expoKols.RemoveWhere(p => !talents.Contains(p));
            int required = GameSession.ExpoMinKols(_expoBooth);
            Line(body, GameText.Format("{0}的站台代言人 · 可邀请 {1} 位 · 已选 {2}/{3} 位（最低）",brand.Name,talents.Length,_expoKols.Count,required), 18, Ui.Accent);
            Para(body, GameText.Translate("只可邀请分配给该品牌、且合约覆盖全部4天展期的代言人。"), 16, Ui.Dim);
            Line(body, GameText.Format("每日站台费按直播报价的{0}倍计算，报名后锁定。",_expoBooth + 3), 16, Ui.Dim);

            long now = S.Clock.Now.TotalMinutes;
            var contracts = S.KolStreaming.Contracts.Where(c => !c.Ended && c.SignedAt <= now && now < c.EndAt).ToArray();
            var expiring = contracts.Where(c => c.BrandId == brand.Id && !talents.Contains(c.PersonId)).ToArray();
            if (expiring.Length > 0)
                Para(body, GameText.Format("合约无法覆盖全程：{0}",string.Join(GameText.Translate("、"),
                    expiring.Select(c => GameText.Translate(S.CityPerson(c.PersonId).Name)))), 16, Ui.Warn);
            if (talents.Length == 0 && expiring.Length == 0)
            {
                var elsewhere = contracts.Select(c => GameText.Translate(S.CityPerson(c.PersonId).Name) + " · "
                    + (state.Brands.FirstOrDefault(b => b.Id == c.BrandId)?.Name ?? GameText.Translate("待分配品牌"))).ToArray();
                Para(body, elsewhere.Length == 0 ? GameText.Translate("目前还没有签约代言人。")
                    : GameText.Format("当前报名品牌是 {0}。已签约：{1}",brand.Name,string.Join(GameText.Translate("、"), elsewhere)), 16, Ui.Warn);
            }
            if (talents.Length > 0 && talents.Length < required)
                Para(body, GameText.Format("{0}还缺 {1} 位可参展代言人。",GameText.Translate(GameSession.ExpoBoothName(_expoBooth)),required - talents.Length), 16, Ui.Warn);

            for (int n = 0; n < talents.Length; n += 2)
            {
                var row = Ui.Row(body, 156, 8);
                foreach (string person in talents.Skip(n).Take(2))
                {
                    var card = Ui.Panel(row, "ExpoKol_" + person, Ui.PanelBg2).rectTransform;
                    Ui.Size(card, 0, 156, 1);
                    Ui.VList(card, 4, 6);
                    var info = Ui.Row(card, 96, 10);
                    KolAvatar(info, person, 66, 88);
                    var name = Ui.Rect(info, "Name");
                    Ui.Size(name, 0, 96, 1);
                    Ui.VList(name, 3, 0);
                    Line(name, GameText.Translate(S.CityPerson(person).Name), 18);
                    long dailyQuote = S.ExpoKolDayQuote(person,_expoBooth);
                    Line(name, GameText.Format("每日站台费 {0}",Money.FromYuan(dailyQuote)), 16);
                    Line(name, GameText.Format("4天合计 {0}",Money.FromYuan(dailyQuote * 4)), 16, Ui.Dim);
                    bool picked = _expoKols.Contains(person);
                    Ui.Size(Ui.Button(card, GameText.Translate(picked ? "✓ 已选择" : "邀请站台"), () =>
                    {
                        if (!_expoKols.Remove(person)) _expoKols.Add(person);
                        w.Rebuild();
                    }, 16, Ui.SelectedButton(picked)), -1, 36);
                }
                if (n + 1 == talents.Length) Ui.Size(Ui.Rect(row, "EmptyExpoKolCell"), 0, 156, 1);
            }
        }

        private void BuildLegacyExpoCard(Transform card,Window w,BrandExhibit e)
        {
            if(e.Finished||e.Missed){Line(card,GameText.Translate(e.Finished ? "已结束" : "已错过"),17);return;}
            Line(card,GameText.Translate("旧存档报名按原接待规则完成；新报名统一采用4天摊位制。"),16,Ui.Dim);
            string why=S.BrandExpoBlocker(e.Id);if(why!=null)Line(card,GameText.Translate(why),16);
            var row=Ui.Row(card,38,6);foreach(string option in new[]{"buyers","media","design"}){string c=option;BrandButton(row,BrandFocusLabel(c),()=>S.ActBrandExpo(e.Id,c),w,why==null);}
        }
        public bool ExpoHudOpen=>_quarterlyExpoWindow!=null&&!_quarterlyExpoWindow.Closed;
        private void ExpoSidePanel(Window w)
        {
            w.Root.name="ExpoSceneHud";
            var dim=w.Root.GetComponent<Image>();dim.color=Color.clear;dim.raycastTarget=false;
            w.Fitter.enabled=false;
            var panel=(RectTransform)w.Root.Find("Panel");panel.localScale=Vector3.one;
            panel.anchorMin=new Vector2(.68f,.10f);panel.anchorMax=new Vector2(.995f,.91f);
            panel.offsetMin=new Vector2(8,0);panel.offsetMax=Vector2.zero;
            w.TitleText.rectTransform.offsetMin=new Vector2(16,0);w.TitleText.rectTransform.offsetMax=new Vector2(-12,0);
            w.TimeStatusText.gameObject.SetActive(false);
        }
        public void OpenQuarterlyExpo(string id=null)
        {
            if(S.CurrentPlace?.Id!="life_expo"||!S.CityExpoOpen(false)){Toast("请在展期亲自前往云帆会展中心。");return;}
            if (id != null && !S.SelectExpoBrand(id)) { Toast("这届展会当前不在展期内。"); return; }
            var selected=S.ExpoAtVenue;
            if(id!=null&&(selected==null||selected.Id!=id)){Toast("这届展会当前不在展期内。");return;}
            id=selected?.Id;
            if (selected?.Finished == true || selected?.Missed == true) { OpenExpoSettlement(selected.Id); return; }
            if(_quarterlyExpoWindow!=null&&!_quarterlyExpoWindow.Closed){_quarterlyExpoWindow.Rebuild();return;}
            _quarterlyExpoWindow=OpenWindow("会展中心 · 现场",600,860,w=>
            {
                ExpoSidePanel(w);
                id = S.ExpoAtVenue?.Id;
                var e=S.BrandBusiness.Exhibits.FirstOrDefault(x=>x.Id==id);
                w.Closable=!S.BrandExpoExclusive;
                BuildExpoBrandPicker(w.Content, w, e);
                var nav=Ui.Row(w.Content,38,4);
                string[] zones={"overview","booth","stage","reception"},names={"总览","展台","舞台","接待"};
                for(int n=0;n<zones.Length;n++){string zone=zones[n];Ui.Size(Ui.Button(nav,GameText.Translate(names[n]),()=>_ctrl.FocusExpo(zone),17),-1,38,1);}
                if (e?.Attending == true) BuildExpoAutoControls(nav, w, e.Day);
                Line(w.Content,GameText.Translate("点选场景切换区域 · 滚轮缩放 · 右拖旋转"),15,Ui.Dim);
                var body=w.Content;
                if (e != null && !e.Attending) BuildExpoEndorsers(body, e, true);
                if(e==null)
                {
                    Line(body,GameText.Translate(S.BrandExpoTheme(S.Clock.Today.TotalDays)),23,Ui.Accent);
                    var legacy=S.BrandBusiness.Exhibits.FirstOrDefault(x=>x.Format!=2&&x.Day==S.Clock.Today.TotalDays&&!x.Finished&&!x.Missed);
                    if(legacy!=null)
                    {
                        Para(body,GameText.Translate("本届保留旧存档已支付的参展安排，可继续原接待流程。"),19);
                        Ui.Size(Ui.Button(body,GameText.Translate("继续原报名接待"),()=>{w.Close();_brandTab=BrandExpoTab;OpenBrandBusiness();},18),-1,44);
                    }
                    else Para(body,GameText.Translate("本届未报名，可以参观展厅。下一届展位在“品牌 → 展会”筹备。"),19);
                }
                else if(e.Attending && S.ExpoActionBlocker(e.Id)!=null)
                {
                    Line(body, GameText.Translate("本品牌本段已处理"), 22, Ui.Good);
                    Para(body, S.ExpoActionBlocker(e.Id, GameText.Render), 19);
                    BuildExpoPendingBrands(body, w, e);
                }
                else if(e.Attending)
                {
                    Line(body,GameText.Render(null, $"第 {Math.Min(4, e.Decision / 6 + 1)} / 4 天 · {S.Clock.Now}"),20,Ui.Accent);
                    Line(body,GameText.Format("热度 {0} · 信任 {1} · 已售 {2} 件", e.Heat, e.Trust, e.Products.Sum(p => p.Sold)),19,Ui.Good);
                    var moment=S.CurrentExpoMoment(e.Id);Line(body,GameText.Translate(moment.Title),24,Ui.Accent);Para(body,GameText.Render(moment.Prompt, moment.PromptCopy),22);
                    for(int n=0;n<3;n++){int choice=n;Ui.Size(Ui.Button(body,GameText.Translate(moment.Options[n]),()=>{_autoExpoChoosing=false;PerformExpoChoice(e.Id,choice,w);},20,Ui.ButtonBg),-1,68).name="ExpoChoice_"+n;}
                    if(e.LastFeedback!=null)Para(body,LocalizedExpoFeedback(e.LastFeedback),17,Ui.Good);
                    Line(body,GameText.Format("现场营收 {0} · 今日第 {1} / 6 段", Money.FromCents(e.RevenueCents), e.Decision % 6 + 1),17);
                    Line(body,GameText.Translate(S.ExpoJointBrandCount(e.Day)>1?"各品牌分别选择，全部处理完本段后统一推进时间。":"选定后推进现场；夜间自动休息，可随时保存。"),15,Ui.Dim);
                }
                else if(e.Finished||e.Missed)
                {
                    Line(body,GameText.Translate(e.Finished ? "本届参展结束" : "未完成参展"),23,Ui.Accent);
                    foreach(var p in e.Products)Line(body,GameText.Format("{0} · 售出 {1} / 100 · 退回 {2}", GameText.Translate(S.BrandProductName(p.ProductId)), p.Sold, 100 - p.Sold),18);
                    Line(body,GameText.Format("现场营收 {0}", Money.FromCents(e.RevenueCents)),19,Ui.Good);
                    Ui.Size(Ui.Button(body,GameText.Translate("查看本届结算"),()=>{w.Close();OpenExpoSettlement(e.Id);},18),-1,40);
                }
                else
                {
                    Line(body,GameText.Format("{0} · 参展报到", GameText.Translate(GameSession.ExpoBoothName(e.Booth))),23,Ui.Accent);
                    Line(body,GameText.Format("{0} 种展品 · {1} 件备货", e.Products.Length, e.Products.Sum(p => p.Reserved)),19);
                    int arrived=e.KolIds.Count(person=>{var p=S.CityPersonState(person);return p!=null&&p.LocationPlaceId=="life_expo"&&p.Route==null&&string.IsNullOrEmpty(p.ActivityId);});
                    Line(body,GameText.Format("KOL 已到场 {0} / {1}", arrived, e.KolIds.Length),19,Ui.Good);
                    var why=S.ExpoStartBlocker(e.Id, GameText.Render);if(why!=null)Para(body,why,18);
                    Ui.Size(Ui.Button(body,GameText.Translate(S.ExpoJointBrandCount(e.Day) > 1 ? "同届品牌联合报到…" : "报到并参加4天展会…"),()=>ConfirmBusiness("连续4天参展",GameText.Format("本届 {0} 个品牌联合报到，各有 24 次现场互动，共用 4 天时间。展务安排餐宿，各品牌独立管理库存、站台费与结算。本品牌 4 天站台费约 {1}，其他品牌按各自报价结算。中途可以保存后再继续。", S.ExpoJointBrandCount(e.Day), Money.FromYuan(e.KolDayQuotes.Sum() * 4)),()=>{if(S.StartQuarterlyExpo(e.Id)){CloseAllWindows();OpenQuarterlyExpo(e.Id);}else w.Rebuild();}),19,Ui.ButtonHot,why==null),-1,48).name="ExpoOnsiteStart";
                    if(why!=null&&S.Clock.MinuteOfDay<600)Ui.Size(Ui.Button(body,GameText.Translate("在会场等10分钟"),()=>{S.AdvanceClock(10);w.Rebuild();},18),-1,42);
                }
                if(e!=null&&e.Journal.Length>0)HelpLink(body,GameText.Translate("本届现场记录"),string.Join("\n", e.Journal.Select(LocalizedExpoJournalEntry)));
                if(e?.Attending==true)Ui.Size(Ui.Button(body,GameText.Translate("保存现场进度"),OpenSaveMenu,18, Ui.ButtonSecondary),-1,40);
                else if(S.BrandExpoExclusive)Ui.Size(Ui.Button(body,GameText.Translate("返回正在进行的品牌"),()=>{S.SelectExpoBrand(S.ActiveBrandExpo.Id);w.Rebuild();},18, Ui.ButtonSecondary),-1,42);
                else Ui.Size(Ui.Button(body,GameText.Translate("离开展馆"),()=>{w.Close();_ctrl.LeaveCurrentPlace();},18,Ui.ButtonDanger),-1,42);
            },holds:true,closable:false);
            _quarterlyExpoWindow.LiveConversation=true;
            _quarterlyExpoWindow.LiveKey=()=>S.Clock.Now.TotalMinutes+":"+S.ExpoAtVenue?.Id+":"+string.Join(",",S.ExpoAtVenue?.KolIds.Select(p=>S.CityPersonState(p)?.LocationPlaceId)??System.Array.Empty<string>());
        }

        private static string LocalizedExpoJournalEntry(string entry)
        {
            // Older saves keep each round as a single line with the original labels and outcome.
            var parts = System.Text.RegularExpressions.Regex.Match(entry,
                @"^第(\d+)天 · (.+?)：(.+?)。(.*)$");
            if (!parts.Success) return GameText.Translate(entry);
            return GameText.Format("第 {0} 天 · {1}：{2}。{3}", parts.Groups[1].Value,
                GameText.Translate(parts.Groups[2].Value), GameText.Translate(parts.Groups[3].Value),
                LocalizedExpoFeedback(parts.Groups[4].Value));
        }

        private static string LocalizedExpoFeedback(string feedback)
        {
            if (string.IsNullOrEmpty(feedback)) return feedback;
            foreach (string template in new[] { "{0}从品牌故事讲起，吸引了更多观众。", "{0}逐一回应实际问题，观众更信任品牌。",
                "{0}用展品展示了一个具体用途，观众留下来继续体验。" })
            {
                string outcome = template.Substring(3);
                if (feedback.Length <= outcome.Length || !feedback.EndsWith(outcome, System.StringComparison.Ordinal)) continue;
                var people = feedback.Substring(0, feedback.Length - outcome.Length).Split('、');
                return GameText.Format(template, string.Join(GameText.Translate("、"), people.Select(GameText.Translate)));
            }
            return GameText.Translate(feedback);
        }
        private void EnsureQuarterlyExpoWindow()
        {
            if(ExpoHudOpen&&(S.CurrentPlace?.Id!="life_expo"||!S.CityExpoOpen(false)))_quarterlyExpoWindow.Close();
            if(S.BrandExpoExclusive&&(_quarterlyExpoWindow==null||_quarterlyExpoWindow.Closed))
            {CloseAllWindows();OpenQuarterlyExpo(S.ActiveBrandExpo.Id);}
        }
    }
}
