using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _governanceWindow, _governanceStockOrigin;
        private string _governanceTicker, _governanceInvestor;
        private int _governancePage;
        private bool _governanceBuying = true;
        private string _governanceUnits = "1000";
        private string _governanceUiStamp;
        private void UpdateGovernanceWindows()
        {
            string stamp=S.CompanyGovernanceGate+"|"+string.Join("|",S.GovernanceCompanies.Select(g=>g.Ticker+":"+g.TotalShares+":"+g.Trust+":"+string.Join(",",g.Holders.Select(h=>h.OwnerId+"="+h.Shares))+":"+g.ControllerId+":"+g.ManagerId+":"+g.HandoverAt+":"+g.Resolutions.Count(r=>!r.Closed)));
            if(stamp==_governanceUiStamp)return;_governanceUiStamp=stamp;
            if(_governanceWindow!=null&&!_governanceWindow.Closed)_governanceWindow.RequestRebuild();
            if(_stockWindow!=null&&!_stockWindow.Closed)_stockWindow.RequestRebuild();
            if(_homeWorkbench!=null&&!_homeWorkbench.Closed&&_workbenchTab==0)_homeWorkbench.RequestRebuild();
        }
        private static readonly Color[] ShareColors={new Color(.61f,.43f,.20f),new Color(.35f,.46f,.39f),new Color(.45f,.44f,.54f),new Color(.64f,.35f,.29f),new Color(.54f,.55f,.45f),new Color(.72f,.67f,.57f)};
        private string LocalizedGovernanceName(string ticker) => ticker != null && ticker.StartsWith("listed:", StringComparison.Ordinal)
            ? S.GovernanceName(ticker) : GameText.Translate(S.GovernanceName(ticker));

        private string LocalizedShareholder(string id) => id != null && id.StartsWith("founder:", StringComparison.Ordinal)
            ? GameText.Format("{0}创始人", LocalizedGovernanceName(id.Substring("founder:".Length)))
            : GameText.Translate(S.ShareholderName(id));

        private void OpenCompanyGovernance(string ticker = null, Window stockOrigin = null, int page = 0)
        {
            if (stockOrigin != null && S.CompanyGovernanceGate is string blocker) { Toast(blocker); return; }
            _governanceStockOrigin = stockOrigin;
            _governanceTicker = ticker ?? _governanceTicker;
            _governancePage = page;
            _governanceInvestor = null;
            _companyPageMotion = true;
            CloseDepartmentPopover();
            if (_governanceWindow != null && !_governanceWindow.Closed)
            {
                _governanceWindow.Root.SetAsLastSibling();
                _governanceWindow.Rebuild();
                return;
            }
            bool firstOpen = true;
            _governanceWindow = OpenWindow("公司经营", 1510, 910, w =>
            {
                BuildCompanyOperationsWorkspace(w, firstOpen);
                firstOpen = false;
            }, scrollContent: false, onClosed: () =>
            {
                _governanceStockOrigin = null;
                CloseDepartmentPopover();
                FinishCompanyMotion();
            });
        }
        private void BuildShareDistribution(Transform parent,CompanyGovernance company)
        {
            var bar=Ui.Row(parent,16,0);int index=0;
            foreach(var shareholder in company.Holders.Where(h=>h.Shares>0).OrderByDescending(h=>h.Shares))
            {
                var part=Ui.Panel(bar,"Share_"+shareholder.OwnerId,ShareColors[index++%ShareColors.Length]);
                Ui.Size(part,0,16,(float)shareholder.Shares/company.TotalShares);
                part.Tip(LocalizedShareholder(shareholder.OwnerId)+" "+S.ShareholderRatio(company,shareholder.OwnerId).ToString("P2"));
            }
        }
        private void BuildGovernanceShares(Transform parent,Window w,CompanyGovernance company)
        {
            var row=Ui.Row(parent,-1,12);Ui.Size(row).GetComponent<LayoutElement>().flexibleHeight=1;
            var rosterShell=CompanyCard(row,"实际股东名册",1);var roster=PhoneFlexibleScroll(rosterShell,"ShareholderRoster");
            var holders=company.Holders.Where(h=>h.Shares>0).OrderByDescending(h=>h.Shares).ToArray();int index=0;
            foreach(var holder in holders)
            {
                string owner=holder.OwnerId;var entry=Ui.Row(roster,62,7);
                var mark=Ui.Panel(entry,"HolderBadge",ShareColors[index++%ShareColors.Length]);Ui.Size(mark,36,36);
                Ui.Label(mark.transform,LocalizedShareholder(owner).Substring(0,1),18,TextAnchor.MiddleCenter,Color.white).rectTransform.Fill();
                var info=Ui.Rect(entry,"Holder");Ui.VList(info,2,0);Ui.Size(info,0,62,1);
                bool named=owner!=GameSession.PlayerShareholderId&&owner!=GameSession.PublicShareholderId;
                if(named)Ui.Size(Ui.Button(info,LocalizedShareholder(owner),()=>{_governanceInvestor=owner;w.Rebuild();},15,Ui.SelectedButton(_governanceInvestor==owner)),-1,30);
                else Line(info,LocalizedShareholder(owner),16);
                Line(info,GameText.Format("{0:N0} 股 · {1:P2}",holder.Shares,S.ShareholderRatio(company,owner)),14,Ui.Dim);
            }
            var trade=CompanyCard(row,"股份交易",1.1f);
            Line(trade,GameText.Format("市场可卖 {0:N0} 股",S.StockPublicShares(company.Ticker)),16,Ui.Dim);
            CompanyButton(trade, "普通买卖 / 行情", () =>
            {
                var origin = _governanceStockOrigin;
                if (origin != null && !origin.Closed)
                {
                    w.Close();
                    if (_stockExpanded == company.Ticker) return;
                    _stockExpanded = company.Ticker;
                    if (!S.StockWatched(company.Ticker)) _stockWatchOnly = false;
                    origin.Rebuild();
                    RevealStock(origin, company.Ticker);
                    return;
                }
                _stockExpanded = company.Ticker;
                OpenCityInvestments();
            });
            Line(trade,GameText.Translate("大宗交易"),19,Ui.Accent);
            var counterpart=S.CompanyInvestors.Where(i=>!i.Id.StartsWith("public:",StringComparison.Ordinal)&&(i.Id.StartsWith("capital_",StringComparison.Ordinal)||S.ShareholderShares(company,i.Id)>0)).ToArray();
            var investor=counterpart.FirstOrDefault(i=>i.Id==_governanceInvestor)??counterpart.FirstOrDefault(i=>S.ShareholderShares(company,i.Id)>0)??counterpart.FirstOrDefault();
            if(investor==null){Line(trade,GameText.Translate("暂无具名交易对手"),16,Ui.Dim);return;}_governanceInvestor=investor.Id;
            CompanyButton(trade,LocalizedShareholder(investor.Id)+" ▼",()=>OpenWindow("选择交易对手",650,610,p=>
            {
                var list=PhoneFlexibleScroll(p.Content,"Counterparties");
                foreach(var person in counterpart){var pick=person;CompanyButton(list,GameText.Format("{0} · {1:N0} 股", LocalizedShareholder(pick.Id), S.ShareholderShares(company,pick.Id)),()=>{_governanceInvestor=pick.Id;p.Close();w.Rebuild();});}
            },scrollContent:false));
            Line(trade,GameText.Format("对手资金 {0}",Money.FromCents(investor.CashCents)),14,Ui.Dim);
            var modes=Ui.Row(trade,34,6);
            Ui.Tab(modes,GameText.Translate("受让股份"),()=>{_governanceBuying=true;w.Rebuild();},_governanceBuying,168);
            Ui.Tab(modes,GameText.Translate("转让股份"),()=>{_governanceBuying=false;w.Rebuild();},!_governanceBuying,168);
            var quantity=Ui.TextInput(trade,_governanceUnits,GameText.Translate("股数"),s=>_governanceUnits=s);Ui.Size(quantity,-1,34);quantity.contentType=InputField.ContentType.IntegerNumber;
            var estimate=Ui.Size(Ui.Label(trade,"",15,color:Ui.Dim),-1,54);var issue=Ui.Size(Ui.Label(trade,"",14,color:Ui.Warn),-1,42);
            var execute=Ui.Size(Ui.Button(trade,GameText.Translate(_governanceBuying?"确认受让…":"确认转让…"),()=>
            {
                if(!long.TryParse(quantity.text,out long amount)||amount<=0){Toast(GameText.Translate("请输入有效股数"));return;}
                string why=S.CompanyBlockTradeBlocker(company.Ticker,investor.Id,amount,_governanceBuying);if(why!=null){Toast(GameText.Translate(why));return;}
                bool buy=_governanceBuying;var gross=S.CompanyBlockPrice(company.Ticker,amount,buy);var fee=CityInvestments.Fee(gross);
                double ratio=(S.ShareholderShares(company,GameSession.PlayerShareholderId)+(buy?amount:-amount))/(double)company.TotalShares;
                ConfirmAction(buy ? "受让公司股份" : "转让公司股份",
                    GameText.Format(buy ? "{0} · {1:N0} 股\n支付 {2}（含手续费 {3}）\n成交后持股 {4:P2}。"
                        : "{0} · {1:N0} 股\n收到 {2}（含手续费 {3}）\n成交后持股 {4:P2}。",
                        LocalizedShareholder(investor.Id), amount, buy ? gross + fee : gross - fee, fee, ratio)
                    + " " + GameText.Translate(!buy && ratio <= .5 ? "你可能失去控制权；公司门店需交接，个人门店保留。"
                        : "持股超过 50% 后可发起接管。"), buy ? "确认受让" : "确认转让",()=>{if(S.TradeCompanyBlock(company.Ticker,investor.Id,amount,buy))w.Rebuild();},danger:!buy&&ratio<=.5);
            },16,Ui.ButtonHot),-1,36);
            void Refresh(string text)
            {
                _governanceUnits=text;long.TryParse(text,out long amount);string why=S.CompanyBlockTradeBlocker(company.Ticker,investor.Id,amount,_governanceBuying);
                var gross=amount>0&&amount<=company.TotalShares?S.CompanyBlockPrice(company.Ticker,amount,_governanceBuying):Money.Zero;
                var fee=gross.IsPositive?CityInvestments.Fee(gross):Money.Zero;
                estimate.text = GameText.Format(_governanceBuying ? "需支付 {0}\n成交后持股 {1:P2}" : "可收到 {0}\n成交后持股 {1:P2}",
                    _governanceBuying ? gross + fee : gross - fee,
                    Math.Max(0, S.ShareholderShares(company, GameSession.PlayerShareholderId) + (_governanceBuying ? amount : -amount)) / (double)company.TotalShares);
                issue.text=GameText.Translate(why)??"";execute.interactable=why==null;
            }
            quantity.onValueChanged.AddListener(Refresh);Refresh(quantity.text);
            Line(trade,GameText.Translate(_governanceBuying?"大宗受让按现价溢价 10% 报价。":"大宗转让按现价 95% 报价。"),13,Ui.Dim);
        }
        private void BuildGovernanceControl(Transform parent,Window w,CompanyGovernance company)
        {
            var control=CompanyCard(parent,"股权 · 控制权");Line(control,S.CompanyControlStatus(company, GameText.Render, LocalizedShareholder),18,Ui.Accent);
            Line(control,GameText.Translate("持股超过 50% 后可发起接管。"),15,Ui.Dim);
            if(company.HandoverAt>=0)
            {
                Line(control,GameText.Format("交接时间　{0}",CityTime(company.HandoverAt)),17,Ui.Warn);
                if(company.RetentionOfferShopId!=null)
                {
                    Line(control,GameText.Format("留任邀请　{0}店长 · 日薪 ¥200",LocalizedPlaceTitle(company.RetentionOfferShopId)),16);
                    var decisions=Ui.Row(control,34,8);
                    Ui.Size(Ui.Button(decisions,GameText.Translate(company.RetentionAccepted?"已接受留任":"接受留任"),()=>{S.SetCompanyRetention(company.Ticker,true);w.Rebuild();},15,company.RetentionAccepted?Ui.ButtonHot:Ui.ButtonSecondary),0,34,1);
                    Ui.Size(Ui.Button(decisions,GameText.Translate("交接全部公司门店"),()=>{S.SetCompanyRetention(company.Ticker,false);w.Rebuild();},15,Ui.ButtonSecondary),0,34,1);
                }
            }
            else if(S.MajorityShareholder(company)==GameSession.PlayerShareholderId&&company.ControllerId!=GameSession.PlayerShareholderId)
                CompanyButton(control,"发起接管…",()=>OpenCompanyTakeover(w,company),S.CompanyTakeoverBlocker(company),true);
            if(company.RetainedShopIds.Length>0)CompanyButton(control,"结束门店留任…",()=>ConfirmAction("结束留任",GameText.Translate("公司将接回门店管理。员工与业务继续保留，你仍是股东。"),"结束留任",()=>{S.LeaveCompanyManagement(company.Ticker);w.Rebuild();},danger:true));
            var row=Ui.Row(parent,-1,12);Ui.Size(row).GetComponent<LayoutElement>().flexibleHeight=1;
            var owned=S.ListedCompanyOf(company.Ticker)??S.Company(company.Ticker.StartsWith("listed:",StringComparison.Ordinal)?company.Ticker.Substring(7):"");
            var storesShell=CompanyCard(row,"公司门店与业务交接",1.3f);var stores=PhoneFlexibleScroll(storesShell,"HandoverCompanyStores");
            if (owned == null && S.CompanyRequiresNpcManager(company.Ticker) && S.StockBusinessPlace(company.Ticker) is Place outlet)
            {
                Line(stores, LocalizedPlaceTitle(outlet.Id), 18, Ui.Accent);
                if (S.ListedOutletReport(company.Ticker, GameText.Render) is string report) Para(stores, report, 16);
                if (S.ListedOutletStatus(company.Ticker, GameText.Render) is string status) Line(stores, status, 16, Ui.Warn);
                CompanyButton(stores, GameText.Format("前往 {0}", LocalizedPlaceTitle(outlet.Id)),
                    () => { CloseAllWindows(); _ctrl.GoToPlace(outlet); });
            }
            else if(owned==null){Line(stores,GameText.Translate("同行公司采用现有经营规模模型"),17);Line(stores,GameText.Format("经营规模 {0:0.00} · 总经理 {1}",S.StockState(company.Ticker)?.BusinessScale,LocalizedShareholder(company.ManagerId)),16,Ui.Dim);}
            else
            {
                foreach (var shop in S.CompanyShops(owned)) BuildGovernanceStore(stores, shop);
                if (S.CompanyRoleOf(company) == CompanyRole.Controller)
                {
                    string retailKind = S.CompanyBusinessKind(owned);
                    foreach (var shop in S.MyShops.Where(s => s != null && s.Rented && S.CompanyOfShop(s) == null
                        && s.RetailKind == retailKind))
                    {
                        long cost = S.CompanyStoreTransferPrice(shop).Cents;
                        bool listed = S.CompanyHasPublicShares(company);
                        string blocker = listed ? S.DirectCompanyDecisionBlocker(company.Ticker, CompanyResolutionKind.Expansion, cost, shop.Place.Id)
                            : S.CompanyStoreTransferBlocker(owned, shop);
                        CompanyButton(stores, GameText.Format("划入 {0} · {1}", S.ShopTitle(shop, GameText.Render), Money.FromCents(cost)), () =>
                        {
                            ConfirmAction("划入公司门店",
                                GameText.Format("由公司支付 {0}。员工、库存和在途业务一并划入，房屋产权仍由你持有。", Money.FromCents(cost)),
                                "确认划入", () =>
                                {
                                    bool success = listed
                                        ? S.ExecuteCompanyDecision(company.Ticker, CompanyResolutionKind.Expansion,
                                            S.CompanyStoreTransferPrice(shop).Cents, shop.Place.Id)
                                        : S.ContributePersonalCompanyStore(owned.BrandId, shop.Place.Id);
                                    if (success) w.Rebuild();
                                });
                        }, blocker);
                    }
                }
            }
            var personalShell=CompanyCard(row,"继续由你经营的个人门店",1);var personal=PhoneFlexibleScroll(personalShell,"HandoverPersonalStores");
            foreach(var shop in S.MyShops.Where(s=>S.CompanyOfShop(s)==null))Line(personal,GameText.Format("{0} · 个人经营",S.ShopTitle(shop,GameText.Render)),16,Ui.Good);
            if(!S.MyShops.Any(s=>S.CompanyOfShop(s)==null))Line(personal,GameText.Translate("暂无个人门店"),16,Ui.Dim);
        }
        private void BuildGovernanceStore(Transform parent,OwnedShop shop)
        {
            var box=CompanyCard(parent,S.ShopTitle(shop, GameText.Render));
            Line(box,GameText.Translate(S.PlayerManagesShop(shop)?"可由玩家经营":"公司管理层经营"),16,S.PlayerManagesShop(shop)?Ui.Good:Ui.Dim);
            Line(box,GameText.Format("员工 {0} 人 · 订单 {1} · 在途采购 {2}", S.EmployeesForShop(shop).Length, shop.Sim.Orders.Count(), S.EmployeePurchaseTrips.Count(t => t.ShopId == shop.Place.Id)),14,Ui.Dim);
            Line(box,GameText.Translate("库存、员工满意度、合同与待交付业务保留"),14,Ui.Dim);
        }
        private void OpenCompanyTakeover(Window parent,CompanyGovernance company)
        {
            bool appointNpc = S.CompanyRequiresNpcManager(company.Ticker);
            string manager = appointNpc && company.ManagerId == GameSession.PlayerShareholderId
                ? "founder:" + company.Ticker : company.ManagerId;
            string draftBudget=(company.DailyBudgetCents/100).ToString();
            OpenWindow("接管公司",840,700,w=>
            {
                Line(w.Content,GameText.Format("{0} · 持股 {1:P2}", LocalizedGovernanceName(company.Ticker), S.ShareholderRatio(company, GameSession.PlayerShareholderId)),23,Ui.Accent);
                Line(w.Content,GameText.Translate("总经理"),18);
                foreach(string id in new[]{manager,company.ManagerId,GameSession.PlayerShareholderId}.Concat(S.CompanyInvestors.Where(i=>i.Id.StartsWith("capital_",StringComparison.Ordinal)).Select(i=>i.Id)).Distinct().Where(id => !appointNpc || id != GameSession.PlayerShareholderId))
                {string pick=id;Ui.Size(Ui.Button(w.Content,LocalizedShareholder(id) + (id == company.ManagerId ? " · " + GameText.Translate("原经理") : ""),()=>{manager=pick;w.Rebuild();},16,Ui.SelectedButton(manager==id)),-1,34);}
                Line(w.Content,GameText.Translate("每日自主开支预算（元）"),17);
                var budget=Ui.TextInput(w.Content,draftBudget,GameText.Translate("元 / 日"),null);Ui.Size(budget,-1,36);budget.contentType=InputField.ContentType.IntegerNumber;
                budget.onValueChanged.AddListener(value=>draftBudget=value);
                Line(w.Content,GameText.Translate("下一营业结算点交接。原员工、库存、订单、合同和采购继续执行。"),16,Ui.Dim);
                CompanyButton(w.Content,"确认接管…",()=>
                {
                    if(!long.TryParse(budget.text,out long yuan)||yuan<100||yuan>10000000){Toast(GameText.Translate("每日预算须为 ¥100—¥10,000,000"));return;}
                    ConfirmAction("确认公司接管",GameText.Format("总经理 {0}\n每日自主开支预算 {1}\n个人门店与公司门店的经营归属分开处理。",LocalizedShareholder(manager),Money.FromYuan(yuan)),"确认接管",()=>{if(S.ReorganizeControlledCompany(company.Ticker,manager,yuan*100)){w.Close();parent.Rebuild();}});
                },S.CompanyTakeoverBlocker(company),true);
            });
        }
    }
}
