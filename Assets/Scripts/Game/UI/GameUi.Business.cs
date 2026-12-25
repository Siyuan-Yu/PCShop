using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _businessTab, _ventureKind;
        public void DebugOpenBusiness(int tab) { _businessTab = Math.Max(0, Math.Min(6, tab)); ShowBusinessPanel(false); }

        /// <summary>后期经营（直供、合同、分店、物业、园区……）开局不出现，主店做起来以后才开放。</summary>
        public bool BusinessUnlocked
        {
            get
            {
                if (S == null || !S.HasShop) return false;
                QuestDef q = _questSeen != null ? Quests.Get(_questSeen) : null;
                return S.PlayerShop.Reputation >= 8 || S.QuestCompleted("cashflow") || S.Flags.Contains("tutorial:issued:cashflow")
                    || S.TotalDebt.IsPositive || S.ManagedVentures.Count > 0 || S.OwnedProperties.Count > 0 || S.HasPark
                    || S.HomeTier > 0 || S.DirectAgreement || (q != null && BusinessTargets.Contains(q.Target));
            }
        }

        public void OpenBusinessPanel()
        {
            OpenCityFinanceOverview();
        }

        /// <summary>中介里只办和房产有关的事：分店签约、物业与住处、园区。</summary>
        public void OpenAgencyBusiness()
        {
            GoToPropertyAgency();
        }

        private string _businessAssetId;
        private Window OpenBusinessSection(int tab, string assetId = null)
        {
            _businessTab = tab; _businessAssetId = assetId;
            return ShowBusinessPanel(false);
        }
        private Window ShowBusinessPanel(bool agencyOnly)
        {
            if (_businessTab == 0) { OpenCityFinanceOverview(); return null; }
            if (_businessTab == 1) { OpenProcurementAgreement(); return null; }
            if (_businessTab == 5) { OpenCityResidence(); return null; }
            S.RefreshEnterpriseOffer();
            int section=_businessTab;string assetId=_businessAssetId;
            string title = section == 2 ? "企业订单" : section == 3 ? "托管门店管理" : section == 4 ? "MCN工作室" : "园区管理";
            return OpenWorkspace("business-module-" + section, "main", title, 1100, 800, w =>
            {
                _businessAssetId=assetId;
                if (section==3 && assetId != null)
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("查看全部托管门店"), () => { assetId = null; w.Rebuild(); }, 16), -1, 32);
                S.VisitQuestTarget(BusinessTargets[section]);
                switch (section)
                {
                    case 1: BuildDirectSupply(w); break;
                    case 2: BuildEnterprise(w); break;
                    case 3: BuildVentures(w); break;
                    case 4: BuildCreators(w); break;
                    case 6: BuildPark(w); break;
                    default: BuildBusinessFinance(w); break;
                }
            });
        }
        private bool BusinessTabRelevant(int tab)
        {
            switch (tab)
            {
                case 0: return true;
                case 1: return S.DirectAgreement || (S.HasShop && S.PlayerShop.Reputation >= 10);
                case 2: return S.EnterpriseContracts.Any(c => c.Accepted && !c.PersonalReferral) || (S.HasShop && S.PlayerShop.Reputation >= 8);
                case 3: return S.ManagedVentures.Count > 0 || (S.HasShop && S.PlayerShop.Reputation >= 8);
                case 4: return S.CreatorPartners.Any(c => c.CampaignUntilDay > 0) || (S.HasShop && S.PlayerShop.Reputation >= 8);
                case 5: return true;
                case 6: return S.HasPark || (S.HasShop && S.PlayerShop.Reputation >= 25);
                default: return false;
            }
        }
        private RectTransform BusinessCard(Transform parent,string title)
        {
            var card=Ui.Panel(parent,"BusinessCard",Ui.PanelBg2).rectTransform;
            Ui.VList(card,8,16);
            Line(card,GameText.Translate(title),20,Ui.Accent);
            return card;
        }
        private void BusinessAction(Transform parent,string label,Func<bool> action,Window w,bool enabled=true)
        { Ui.Size(Ui.Button(parent,GameText.Translate(label),()=>{action();w.Rebuild();},17,Ui.ButtonHot,enabled),-1,40,1); }
        private void ConfirmBusiness(string title,string terms,Action action,bool danger=false)
        {
            OpenWindow(title,720,420,confirm=>
            {
                Para(confirm.Content,GameText.Dialogue(terms),18);
                var row=Ui.Row(confirm.Content,44);
                Ui.Size(Ui.Button(row,GameText.Translate("确定办理"),()=>{confirm.Close();SoundFx.Play(Sfx.Confirm);action();},18,danger ? Ui.ButtonDanger : Ui.ButtonHot),-1,-1,1);
                Ui.Size(Ui.Button(row,GameText.Translate("返回"),()=>{confirm.Close();SoundFx.Play(Sfx.Cancel);},18, Ui.ButtonSecondary),-1,-1,1);
            }, fitContent: true);
        }
        private void AgencyLink(Window w,Place property=null)
        {
            if(S.InAgency&&(property==null||S.AgencyServes(S.CurrentPlace,property))) {Line(w.Content,GameText.Translate("当前在所属中介，可办理签约。"),16,Ui.Good);return;}
            Para(w.Content,GameText.Translate("开设分店、买卖物业和更换住处需当面签约；经营管理可随时查看。"),16,Ui.Dim);
            Ui.Size(Ui.Button(w.Content,GameText.Translate("前往所属中介"),()=>GoToPropertyAgency(property),17),-1,38);
        }
        private void BuildBusinessFinance(Window w)
        {
            var c=BusinessCard(w.Content,"每一笔钱放在哪里");
            Line(c,$"全店商品资产（市价九折） {S.InventoryValue()}    载具残值（购价六折） {S.VehicleValue}",17);
            Line(c,$"铺面押金 {Money.FromCents(S.MyShops.Sum(shop=>shop.Lease?.Deposit.Cents??0))+(S.PendingLease?.Deposit??Money.Zero)}    企业合同保证金 {S.ContractDeposits}",17);
            Line(c,$"托管门店资产 {S.VentureValue}（含周转金 {S.VentureReserve}）    指数 {S.FundValue} · 企业持仓 {S.CityEquityValue}",17);
            Line(c,$"商用物业账面值 {S.PropertyValue}    自住房账面值 {Money.FromCents(S.HomePriceCents)}",17);
            Line(c,$"待付货款 {S.SupplierDebtTotal}    APP 贷款待还 {S.AppLoanDebt}",17,Ui.Warn);
            HelpLink(c,"资产估值说明","净资产 = 现金 + 库存 + 押金 + 载具残值 + 分店清算估值 + 物业买入价 + 指数市值 − 负债。物业出售按九折成交；尚未发生的利息不计入当前本金。分店收支留在自己的周转金中，转回总部才增加可用现金。");
            Line(w.Content,$"未来 7 天货款、贷款与物业维护 {S.UpcomingBusinessPayments(7)} · 自动补货当前保留额 {S.EffectiveRestockReserve}",16,Ui.Accent);
            var row=Ui.Row(w.Content,40);
            Ui.Size(Ui.Button(row,GameText.Translate("三年目标"),OpenGoalsPanel,17),-1,-1,1);
            Ui.Size(Ui.Button(row,GameText.Translate("本店经营周报"),OpenReportWindow,17),-1,-1,1);
            Ui.Size(Ui.Button(row,GameText.Translate("现金流水"),OpenLedger,17),-1,-1,1);
            Ui.Size(Ui.Button(w.Content,"管理投资持仓",OpenCityInvestments,17),-1,38);
            if(S.SupplierDebts.Count>0) BuildDebtList(w);
            BuildEventChangeRefunds(w);
        }
        private void BuildDebtList(Window w)
        {
            var c=BusinessCard(w.Content,GameText.Translate("直供账款 · 到期有足额现金时自动结清"));
            foreach(var debt in S.SupplierDebts)
            {
                var d=debt;var row=Ui.Row(c,52,9);
                int left=d.DueDay-S.Clock.Today.TotalDays;
                string due = left > 0 ? GameText.Format("{0} 天后到期", left) : GameText.Translate("已到期");
                Ui.Size(Ui.Artwork(row, UiIcon.Calendar),40,40);
                Ui.Size(Ui.Label(row,GameText.Format("#{0}  {1}",d.Id,d.Amount),18,color:Ui.Accent),220,52);
                Ui.Size(Ui.Label(row,due,17,color:left<=2 ? Ui.Warn : Ui.TextColor),152,52);
                Ui.Size(Ui.Label(row,GameText.Format("含逾期费 {0}", Money.FromCents(d.Fees)),16,color:Ui.Dim),220,52);
                BusinessAction(row,GameText.Translate("立即结清"),()=>S.RepaySupplier(d.Id),w,S.Ledger.Balance>=d.Amount);
            }
            Para(c,GameText.Translate("逾期暂停直供，每天收本金的 0.1%，累计最多 10%。超过 30 天强制扣款并解除直供。"),15,Ui.Dim);
        }
        private void BuildDirectSupply(Window w)
        {
            w.TitleText.text = GameText.Translate("直供协议与账款");
            var terms = Ui.Row(w.Content,77,8);
            Reading(terms,UiIcon.Pricing,"配件直供价","批发参考价 × 84%",Ui.Good);
            Reading(terms,UiIcon.Parcel,"同型号每批","3–30 件",Ui.Accent);
            Reading(terms,UiIcon.Truck,"到店时间","次日 10:00",Ui.Accent);
            var agreement = CompanyCard(w.Content,"结款方式");
            var plan = Ui.Row(agreement,64,10);
            Reading(plan,UiIcon.Cash,"全款","下单时付清",Ui.Accent,64);
            Reading(plan,UiIcon.Calendar,"赊购","先付 30%，14 天内结清",Ui.Accent,64);
            Line(agreement,"周维成牵线 · 配件保证合格，送到指定电脑店。",16,Ui.Dim);
            if(!S.DirectAgreement)
            {
                string why=S.DirectAgreementBlocker;
                double rep = S.DirectSupplyShops.Select(shop => shop.Sim.Reputation).DefaultIfEmpty().Max();
                var gate = CompanyCard(w.Content,"签约条件");
                ReadBar(gate,"电脑店名望",GameText.Format("{0:0.#} / 10",rep),rep/10,rep>=10 ? Ui.Good : Ui.Accent);
                int relation = S.Relation(Npcs.Zhou);
                ReadBar(gate,"与周维成交情",GameText.Format("{0} / 40",relation),relation/40d,relation>=40 ? Ui.Good : Ui.Accent);
                Line(w.Content,GameText.Translate(why??"条件已满足，签约无需费用。"),17,why==null ? Ui.Good : Ui.Dim);
                BusinessAction(w.Content,GameText.Translate("签订直供协议"),S.SignDirectAgreement,w,why==null);return;
            }
            ReadBar(w.Content,"已用信用额度",S.SupplierDebtTotal + " / " + S.CreditLimit,
                S.CreditLimit.Cents > 0 ? S.SupplierDebtTotal.Cents/(double)S.CreditLimit.Cents : 0,Ui.Accent,166,265);
            if (S.DirectSupplyShops.Any())
                Ui.Size(Ui.Button(w.Content, GameText.Translate("直供下单"), () => OpenDirectSupplyOrder(w), 18, Ui.ButtonHot), -1, 42);
            else
                Line(w.Content, GameText.Translate("需要一家可管理的电脑店才能继续下单。"), 17, Ui.Dim);
            if(S.SupplierDebts.Count>0) BuildDebtList(w);
        }

        private void OpenDirectSupplyOrder(Window parent)
        {
            var parts = PartCatalog.All;
            int selected = 0, quantity = 3;
            bool credit = false;
            var shops = S.DirectSupplyShops.ToArray();
            if (shops.Length == 0) return;
            int deliveryShop = Array.IndexOf(shops, S.CurrentShop);
            if (deliveryShop < 0) deliveryShop = 0;
            OpenWindow("直供下单", 860, 620, w =>
            {
                w.TitleText.text = GameText.Translate("直供下单");
                var part = parts[selected];
                var shop = shops[deliveryShop];
                if (shops.Length == 1)
                    Line(w.Content, GameText.Format("送到 {0} · 次日 10:00", GameText.Translate(S.ShopTitle(shop))), 17, Ui.Accent);
                else
                {
                    var delivery = Ui.Row(w.Content, 42, 8);
                    Ui.Size(Ui.Label(delivery, GameText.Translate("送到电脑店"), 17), 145);
                    Ui.Size(Ui.Choice(delivery, shops.Select(shopOption => GameText.Translate(S.ShopTitle(shopOption))), deliveryShop,
                        index => { deliveryShop = index; w.Rebuild(); }), -1, 40, 1);
                    Ui.Size(Ui.Label(delivery, GameText.Format("次日 {0}", "10:00"), 16), 140);
                }
                var item = Ui.Row(w.Content,90,12);
                ItemPortrait(item,part.Id,88);
                var picker = Ui.Size(Ui.Rect(item,"PartChoice"),0,90,1);
                Ui.VList(picker,5,0);
                Ui.Size(Ui.Choice(picker, parts.Select(option => GameText.Translate(option.Name)), selected,
                    index => { selected = index; w.Rebuild(); }), -1,42);
                Line(picker,GameText.Format("直供单价 {0}   ·   批发参考价 {1}",S.DirectPrice(part),S.Market.WholesaleReferencePriceOf(part)),17,Ui.Dim);
                var amount = Ui.Row(w.Content, 42, 8);
                Ui.Size(Ui.Label(amount, GameText.Translate("数量"), 17), 100);
                PurchaseQuantity(w, amount, "directQuantity", quantity, 3, 30, value => quantity = (int)value);
                var payment = Ui.Row(w.Content,44,8);
                Ui.Size(Ui.Button(payment,"全款",()=>{ credit=false;w.Rebuild(); },18,Ui.SelectedButton(!credit)),0,44,1);
                Ui.Size(Ui.Button(payment,"首付 30% · 14 天内结清",()=>{ credit=true;w.Rebuild(); },18,Ui.SelectedButton(credit)),0,44,1);
                Money total = S.DirectPrice(part) * quantity;
                Money paid = credit ? total.Scale(.3) : total;
                var summary = Ui.Row(w.Content,77,8);
                Reading(summary,UiIcon.Parcel,"总货款",total.ToString(),Ui.Accent);
                Reading(summary,UiIcon.Cash,"现在支付",paid.ToString(),Ui.Good);
                Reading(summary,UiIcon.Calendar,"待付尾款",(total-paid).ToString(),credit?Ui.Warn:Ui.Dim);
                var split = Ui.Size(Ui.Rect(w.Content,"PaymentShare"),-1,13);
                float share = total.IsPositive ? (float)paid.Cents/total.Cents : 0;
                Ui.Panel(split,"DueNow",Ui.Good).rectTransform.Anchor(0,0,share,1);
                Ui.Panel(split,"DueLater",Ui.Warn).rectTransform.Anchor(share,0,1,1);
                if (credit)
                {
                    var balance = S.CreditLimit - S.SupplierDebtTotal - (total-paid);
                    Line(w.Content,GameText.Format(balance.Cents < 0 ? "超出信用额度 {0}" : "下单后剩余额度 {0}",
                        balance.Cents<0 ? Money.Zero-balance : balance),17,balance.Cents<0?Ui.Warn:Ui.Dim);
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("确认直供下单"), () =>
                {
                    if (S.PlaceUnifiedDirectPurchase(shop.Place.Id, part.Id, quantity, credit))
                    {
                        w.Close();
                        parent.Rebuild();
                    }
                }, 18, Ui.ButtonHot), -1, 44);
            }, fitContent:true);
        }

        private void ReviewTrialOffer(Window w, EnterpriseContract terms)
        {
            string note = $"{terms.Client}  ·  两台试单\n每台 {Money.FromCents(terms.UnitCents)}，合计 {terms.Total}。" +
                $"\n交期 {terms.Count + ShopSettings.DefaultBuildOrderDueDays} 天，签约先付 {terms.Total.Scale(.05)} 保证金。" +
                "\n逐台交付收款，未交付的部分不退保证金。\n试单会替代本周整批订单。";
            ConfirmBusiness("确认签约", note, () =>
            {
                S.AcceptEnterpriseQuote(terms, true);
                w.Rebuild();
            });
        }

        private void BuildEnterprise(Window w)
        {
            var contracts = S.EnterpriseContracts.Where(c => !c.PersonalReferral).Reverse().ToArray();
            if(contracts.Length==0)
            {
                var start = CompanyCard(w.Content,"企业采购邀请");
                var path = Ui.Row(start,77,8);
                Reading(path,UiIcon.Prestige,"普通邀请条件","名望 8",Ui.Accent);
                Reading(path,UiIcon.Assembly,"收款方式","逐台交付",Ui.Accent);
                Reading(path,UiIcon.Cash,"完整履约奖励","+3%",Ui.Good);
                if (S.HasShop)
                {
                    double rep = S.PlayerShop.Reputation;
                    ReadBar(start,"当前名望",GameText.Format("{0:0.#} / 8",rep),rep/8,rep>=8?Ui.Good:Ui.Accent);
                    Line(start,rep < 8 ? "提高名望后再来看看。" : "暂无新的采购邀请。",17,Ui.Dim);
                }
                else Line(start,"经营门店后可收到采购邀请。",17,Ui.Dim);
                return;
            }
            foreach(var contract in contracts)
            {
                var c = S.EnterpriseTerms(contract, false);
                var card=BusinessCard(w.Content,GameText.Format("{0} · {1}整机 ×{2}",GameText.Translate(c.Client),
                    GameText.Translate(PartCatalog.TierName(c.Tier)),c.Count));
                bool community = S.CityReferrals.Any(o => o.ContractId == c.Id && o.CommunityOrder);
                double reputation = S.EnterpriseReputationReward(c);
                Money deposit = c.Accepted ? Money.FromCents(c.DepositCents) : community ? Money.Zero : c.Total.Scale(.05);
                var money = Ui.Row(card,77,7);
                Reading(money,UiIcon.Orders,"合同额",c.Total.ToString(),Ui.Accent);
                Reading(money,UiIcon.Cash,"交付每台收款",Money.FromCents(c.UnitCents).ToString(),Ui.Good);
                Reading(money,UiIcon.Ledger,"履约保证金",deposit.ToString(),deposit.IsPositive?Ui.Warn:Ui.Dim);
                if (!c.Accepted)
                {
                    Money reference=Money.Zero;
                    foreach(var p in PartCatalog.BuildList(c.Tier)) reference+=S.Market.PriceOf(p)*c.Count;
                    var kit = Ui.Row(card,65,10);
                    foreach (var part in PartCatalog.BuildList(c.Tier)) ItemPortrait(kit,part.Id,52);
                    var quote = Ui.Size(Ui.Label(kit,GameText.Format("配件市价合计 {0}（仅供参考）",reference),17,TextAnchor.MiddleRight,Ui.Dim),0,62,1);
                    FitText(quote,15,17);
                }
                if (!c.Settled)
                    Line(card, community ? "社区团购按约定折扣结算，不收保证金。" :
                        "逐台交付收款，整批按时交齐另奖 3%。未交付部分扣对应保证金。",16,Ui.Dim);
                if (reputation > 0)
                    Line(card, c.Settled ? GameText.Format("本单名望 +{0:0.#}",c.Failed == 0 ? reputation : 0)
                        : GameText.Format("整份合同按时交齐 · 名望 +{0:0.#}",reputation), 16, Ui.Good);
                if(c.Accepted)
                {
                    string due = c.Settled ? GameText.Translate("已结案") : LocalizedOrderDeadline(c.DueMinute);
                    ReadBar(card,"交付进度",GameText.Format("{0} / {1} 台",c.Completed,c.Count),c.Completed/(double)Math.Max(1,c.Count),Ui.Good);
                    Line(card, c.Failed > 0 ? GameText.Format("失败 {0} 台 · {1}",c.Failed,due) : due,17,c.Failed>0?Ui.Warn:Ui.Accent);
                    if(!c.Settled)
                    {
                        var actions = Ui.Row(card,43,10);
                        var store = S.MyShops.FirstOrDefault(shop=>shop.Place.Id==c.ShopId);
                        if(store != null && S.CurrentPlace==store.Place && S.CurrentShop==store && S.PlayerManagesShop(store))
                        {
                            Ui.Size(WithArt(Ui.Button(actions,"查看装机订单",()=>
                            {
                                w.Close();
                                OpenDock();
                                SelectTab(ShopTab.Orders);
                            },18,Ui.ButtonHot),UiIcon.Assembly),0,43,1);
                        }
                        else if (store != null)
                        {
                            Ui.Size(WithArt(Ui.Button(actions,GameText.Format("前往{0}",S.ShopTitle(store)),()=>
                            {
                                w.Close();
                                S.BeginCityTravel(store.Place.Id);
                            },18,Ui.ButtonHot),UiIcon.Walk),0,43,1);
                        }
                        else Ui.Size(Ui.Rect(actions,"Gap"),0,43,1);
                        Ui.Size(Ui.Button(actions,GameText.Translate("终止剩余订单…"),()=>ConfirmBusiness("终止企业订单",
                            "尚未交付的订单会取消，已领用配件退回库存，未履约部分保证金不退。",()=>{S.CancelEnterprise(c.Id);w.Rebuild();}, danger:true),
                            16,Ui.ButtonBg),187,43);
                    }
                }
                else
                {
                    string why=S.EnterpriseBlocker(c);
                    Line(card, why==null ? GameText.Format("第 {0} 天结束前签约 · 签约后 {1} 天内交齐，注意在手订单",c.OfferUntilDay,c.Count+ShopSettings.DefaultBuildOrderDueDays) :
                        GameText.Dialogue(why),17,why==null ? Ui.Accent : Ui.Warn);
                    if (S.CanDiscussBatch(contract))
                    {
                        var trial = S.EnterpriseTerms(contract, true);
                        string trialBlock = S.EnterpriseBlocker(trial);
                        if (c.UnitCents > contract.UnitCents) Line(card, "销售员已谈好加价 2%，报价已更新。", 16, Ui.Good);
                        Line(card, "“也能先做两台，每台多给 5%，这周剩下的就不订了。”", 17, Ui.Accent);
                        var options = Ui.Row(card,160,12);
                        void Choice(EnterpriseContract terms, bool sample, string blocker)
                        {
                            var box = Ui.Size(Ui.FlatPanel(options,"BatchChoice",Ui.FlatWell),0,160,1).rectTransform;
                            Ui.VList(box,5,10);
                            var batch = Ui.Row(box,49,8);
                            for (int i=0;i<terms.Count;i++) ItemPortrait(batch,"computer",43);
                            Ui.Size(Ui.Label(batch,GameText.Format("交期 {0} 天",terms.Count+ShopSettings.DefaultBuildOrderDueDays),
                                16,TextAnchor.MiddleRight,Ui.Accent),0,48,1);
                            var amount = Ui.Size(Ui.Label(box,GameText.Format("每台 {0} · 共 {1}", Money.FromCents(terms.UnitCents),terms.Total),
                                17,TextAnchor.MiddleCenter),-1,28);
                            FitText(amount,14,17);
                            string title=GameText.Format(sample ? "试单 {0} 台 · 保证金 {1}" : "签整批 {0} 台 · 缴保证金 {1}",terms.Count,terms.Total.Scale(.05));
                            Ui.Size(Ui.Button(box,title,()=>
                            {
                                if(sample) ReviewTrialOffer(w,terms);
                                else { S.AcceptEnterpriseQuote(terms,false);w.Rebuild(); }
                            },17,sample?Ui.ButtonBg:Ui.ButtonHot,blocker==null).Tip(GameText.Dialogue(blocker??"")),-1,46);
                        }
                        Choice(c,false,why);
                        Choice(trial,true,trialBlock);
                    }
                    else BusinessAction(card,GameText.Translate("接受合同并缴纳保证金"),()=>S.AcceptEnterprise(c.Id),w,why==null);
                }
            }
        }
        private Window _partnerWindow;
        private string _partnerId, _invitedPartner;
        private void BuildVentures(Window w)
        {
            HelpLink(w.Content,"托管经营说明","主店保留亲自经营，其余铺面由店长托管。每日结算记入各店周转金；定价、位置、周末和维护状态影响销量。停业仍付租金及 20% 留任工资；周转金不足的固定费用由总部补足。");
            foreach(var venture in S.ManagedVentures.Where(v => _businessAssetId == null || v.PlaceId == _businessAssetId))
            {
                var v=venture;var d=Ventures.Get(v.Kind);var c=BusinessCard(w.Content,GameText.Translate(S.VentureTitle(v))+" · "+S.VentureLocationName(v, GameText.Render)+" · "+GameText.Translate(v.Paused?"暂停营业":"营业中"));
                if (!string.IsNullOrEmpty(v.PartnerId))
                    Line(c, GameText.Format("合伙人 {0} · 累计分成 {1} / {2}", S.CityPerson(v.PartnerId)?.Name ?? "街坊",
                        Money.FromCents(v.PartnerPaidCents), Money.FromCents(v.PartnerCapCents)), 16, Ui.Accent);
                if(v.Kind=="cars")Ui.Size(Ui.Button(c,GameText.Translate("到车行管理车源 / 库存 / 买家"),()=>{CloseWindowSilently(w);S.BeginCityTravel(v.PlaceId);},18,Ui.ButtonHot),-1,40);
                var recent = Ui.Row(c,77,8);
                Reading(recent,UiIcon.Ledger,"周转金",Money.FromCents(v.ReserveCents).ToString(),Ui.Accent);
                Reading(recent,UiIcon.Cash,"昨日收入",Money.FromCents(v.LastSalesCents).ToString(),Ui.Good);
                Reading(recent,UiIcon.Procurement,"昨日成本",Money.FromCents(v.LastCostsCents).ToString(),Ui.Warn);
                Reading(recent,UiIcon.Report,"累计经营结余",Money.FromCents(v.TotalOperatingCents).ToString(),v.TotalOperatingCents<0?Ui.Warn:Ui.Good);
                ReadBar(c,"维护状态",GameText.Format("{0:P0}   ·   定价 {1:P0}",v.Condition,v.PriceFactor),v.Condition,v.Condition<.5?Ui.Warn:Ui.Good);
                Para(c,GameText.Format("周租 {0}，首周已付（自有物业免租）。{1}",Money.FromCents(v.RentCents),GameText.Translate(d.Description)),15,Ui.Dim);
                var row=Ui.Row(c,40);
                BusinessAction(row,"补资 ¥5,000",()=>S.TransferVentureCash(v.PlaceId,5000,false),w,S.Ledger.Balance>=Money.FromYuan(5000));
                BusinessAction(row,"取回 ¥1,000",()=>S.TransferVentureCash(v.PlaceId,1000,true),w,v.ReserveCents>=100000);
                BusinessAction(row,v.Paused ? "恢复营业" : "暂停营业",()=>S.ToggleVenture(v.PlaceId),w);
                if(v.Kind!="cars")
                {
                var controls=Ui.Row(c,40);
                BusinessAction(controls,"定价 −10%",()=>S.SetVenturePrice(v.PlaceId,Math.Max(.8,v.PriceFactor-.1)),w,v.PriceFactor>.8);
                BusinessAction(controls,"定价 +10%",()=>S.SetVenturePrice(v.PlaceId,Math.Min(1.3,v.PriceFactor+.1)),w,v.PriceFactor<1.3);
                BusinessAction(controls,GameText.Format("维护 · {0}",S.VentureRepairCost(v)),()=>S.MaintainVenture(v.PlaceId),w,v.Condition<.999 && S.Ledger.Balance>=S.VentureRepairCost(v));
                }
                Ui.Size(Ui.Button(c,GameText.Format("关闭并清算…  预计回收 {0}",S.VentureExitValue(v)),()=>ConfirmBusiness("关闭门店", "清退员工，设备与装修按 30% × 维护状态回收，退还押金与周转金。自有物业保留并交由中介出租。",()=>{S.CloseVenture(v.PlaceId);w.Rebuild();}, danger:true),16,Ui.ButtonDanger),-1,36);
            }
            if(_businessAssetId!=null){AgencyLink(w,S.City.GetPlace(_businessAssetId));return;}
            AgencyLink(w);
            var chosen=Ventures.All[_ventureKind];var choose=Ui.Row(w.Content,42);
            Ui.Size(Ui.Button(choose,GameText.Translate("上一业态"),()=>{_ventureKind=(_ventureKind+Ventures.All.Length-1)%Ventures.All.Length;w.Rebuild();},17),150);
            Ui.Size(Ui.Label(choose,GameText.Translate(chosen.Name),21,TextAnchor.MiddleCenter,Ui.Accent),620);
            Ui.Size(Ui.Button(choose,GameText.Translate("下一业态"),()=>{_ventureKind=(_ventureKind+1)%Ventures.All.Length;w.Rebuild();},17),150);
            var requirements = Ui.Row(w.Content,77,8);
            Reading(requirements,UiIcon.Renovate,"装修设备",Money.FromYuan(chosen.Capital).ToString(),Ui.Accent);
            Reading(requirements,UiIcon.Employees,"员工日薪",Money.FromYuan(chosen.DailyWages).ToString(),Ui.Accent);
            Reading(requirements,UiIcon.Cash,"周转金",Money.FromYuan(5000).ToString(),Ui.Accent);
            Reading(requirements,UiIcon.Prestige,"名望要求",chosen.MinReputation.ToString("0"),Ui.Accent);
            Line(w.Content,GameText.Translate(chosen.Description),16,Ui.Dim);
            var options = S.VenturePartners(chosen.Id).ToArray();
            if (_partnerWindow != w || _invitedPartner != null) _partnerId = _invitedPartner;
            _invitedPartner = null;
            if (!options.Contains(_partnerId)) _partnerId = null;
            _partnerWindow = w;
            var partner = _partnerId;
            var candidate = partner ?? options.FirstOrDefault();
            string shopName = S.ProjectName(partner,chosen.Id);
            var stake = GameSession.PartnerContribution(chosen);
            var offset = partner == null ? Money.Zero : stake;
            string agreement = candidate == null ? null : $"{S.CityPerson(candidate).Name}出装修款 {stake}，分每日正结余的 25%，累计到 {stake.Scale(1.4)} 为止。停业无分成，关店不追偿，各自收回出资部分的残值。";
            if (candidate != null)
            {
                Para(w.Content, GameText.Translate(agreement), 16, Ui.Accent);
                Ui.Size(Ui.Choice(w.Content, new[] { GameText.Translate("独资开店") }.Concat(options.Select(id =>
                    GameText.Translate($"和{S.CityPerson(id).Name}合伙 · {S.ProjectName(id,chosen.Id)}"))),
                    Array.IndexOf(options,partner)+1, index => { _partnerId = index == 0 ? null : options[index-1]; w.Rebuild(); }), -1, 40);
            }
            if (!S.Listings.Any(x=>x.OpenDay<=S.Clock.Today.TotalDays && (!S.InAgency || S.AgencyServes(S.CurrentPlace, S.ListingPlace(x))))) Para(w.Content,GameText.Translate("当前没有可签约的空铺。中介会陆续挂出新房源；也可等已挂牌铺面的现租户到期。"),16,Ui.Dim);
            var places = S.Listings.Where(x=>x.OpenDay<=S.Clock.Today.TotalDays && (!S.InAgency || S.AgencyServes(S.CurrentPlace, S.ListingPlace(x)))).ToArray();
            double peak = Math.Max(1d,places.Select(x=>(S.VentureOpeningCost(x,chosen)-offset).Cents).DefaultIfEmpty().Max());
            foreach(var listing in places)
            {
                var l=listing;string why=S.VentureBlocker(l.PlaceId,chosen.Id,GameText.Render,partner);var c=BusinessCard(w.Content,GameText.Translate(S.City.GetPlace(l.PlaceId).Name)+" · "+GameText.Translate(GameSession.SizeName(l.Size)));
                var outlay = S.VentureOpeningCost(l,chosen)-offset;
                ReadBar(c,GameText.Format("周租 {0}",l.Rent),GameText.Format("开办合计 {0}",outlay),outlay.Cents/peak,
                    outlay>S.Ledger.Balance?Ui.Warn:Ui.Accent,204,248);
                if(why!=null) Para(c,GameText.Translate(why),15,Ui.Dim);
                Ui.Size(Ui.Button(c, GameText.Format("在这里开设{0}…",GameText.Translate(shopName)), () =>
                {
                    var due = S.VentureOpeningCost(l, chosen) - offset;
                    string terms = GameText.Format("签约后<b>每七天缴纳 {0}</b>。每日经营结算从次日开始。",l.Rent);
                    if (partner != null) terms += "\n" + agreement;
                    if (chosen.HardwareCount > 0)
                        terms += "\n"+GameText.Format("另从主店调拨 {0} 套{1}配件，不会返还配件。", chosen.HardwareCount,GameText.Translate(PartCatalog.TierName(chosen.HardwareTier)));
                    OpenPropertyContract("分店租赁合同", LocalizedUnitName(S.ListingPlace(l)), GameText.Translate(GameSession.SizeName(l.Size))+" · "+GameText.Translate(shopName),
                        due, fees =>
                        {
                            AgencyFeeLine(fees, "首周租金", l.Rent.ToString());
                            AgencyFeeLine(fees, "押金", RealEstate.Deposit(l.Rent).ToString());
                            AgencyFeeLine(fees, "中介费", S.AgentFeeFor(l.Rent, S.ListingPlace(l)).ToString());
                            AgencyFeeLine(fees, partner == null ? "装修设备" : "自付装修设备", (Money.FromYuan(chosen.Capital) - offset).ToString());
                            AgencyFeeLine(fees, "周转金", Money.FromYuan(5000).ToString());
                        }, terms, false, () =>
                        {
                            var live = S.Listings.FirstOrDefault(a => a.PlaceId == l.PlaceId);
                            if (live != null && S.VentureOpeningCost(live, chosen) - offset == due)
                                return S.OpenVenture(l.PlaceId, chosen.Id, partner);
                            Toast("房源或费用有变化，请重新核对。");
                            return false;
                        }, w.Rebuild, "VentureConfirmLease", S.VentureBlocker(l.PlaceId, chosen.Id, GameText.Render, partner));
                }, 17, Ui.ButtonHot, S.InAgency && why == null), -1, 40).name = "VentureLease_" + l.PlaceId;
            }
        }
        private void BuildCreators(Window w)
        {
            BuildMcnHeader(w);
            if (S.KolAmbassadorAccessBlocker == null)
                Ui.Size(Ui.Button(w.Content, GameText.Translate("桥东 MCN · 介绍创作者"), OpenCommunityMcn, 18), -1, 40);
            if (!S.HasMcn) return;
            Para(w.Content, GameText.Translate("和创作者本人交谈，选择“谈MCN合作”即可洽谈工作室合约。"), 17);
            foreach (var c in S.CreatorPartners.Where(c => c.McnUntilDay > S.Clock.Today.TotalDays))
            {
                var card = BusinessCard(w.Content, GameText.Translate(Creators.Get(c.Id).Name));
                Line(card, GameText.Format("剩余 {0} 天 · 本期分成 {1}",c.McnUntilDay-S.Clock.Today.TotalDays,Money.FromCents(c.McnIncomeCents)), 17);
            }
        }
        private void BuildResidence(Window w)
        {
            Line(w.Content, "默认住处 · " + S.HomeTitle, 20, Ui.Accent);
            foreach (var place in S.RentedResidences)
            {
                var residence = BusinessCard(w.Content, place.Name);
                Line(residence, "签约周租 " + S.SignedResidentialRent(place), 17);
                Ui.Size(Ui.Button(residence, "去中介管理租约", () => GoToPropertyAgency(place), 17), -1, 40);
            }
        }
    }
}
