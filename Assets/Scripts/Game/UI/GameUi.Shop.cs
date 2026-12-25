using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum ShopTab
        {
            Counter,
            Stock,
            Pricing,
            Orders,
            Renovate,
            Staff,
        }

        private static readonly (ShopTab tab, string name)[] Tabs =
        {
            (ShopTab.Counter, "柜台"), (ShopTab.Stock, "库存"), (ShopTab.Pricing, "定价"),
            (ShopTab.Orders, "订单"), (ShopTab.Renovate, "装修"), (ShopTab.Staff, "员工"),
        };

        private RectTransform _dock;
        private RectTransform _dockContent;
        private Text _dockTitle, _dockStatus;
        private Image _dockStatusPlate;
        private GameObject _staffAlert;
        private string _staffAlertHint;
        private GameSession _staffAlertSession;
        private long _seenRecruitmentLeaveAt;
        private readonly List<(Button b, ShopTab tab)> _tabButtons = new List<(Button, ShopTab)>();
        private Button _renameShopButton, _leaveShopButton;
        private ShopTab _tab = ShopTab.Counter;
        private Button _shopDockToggle;
        private bool _dockCollapsed;
        private string _dockShopId;

        private void RefreshShopDockLanguage()
        {
            foreach (var (button, tab) in _tabButtons)
            {
                if (button == null) continue;
                var text = button.GetComponentInChildren<Text>();
                text.font = Ui.Font;
                text.text = GameText.Translate(tab == ShopTab.Orders && S.RetailKind == "secondhand"
                    ? "记录" : Tabs.First(t => t.tab == tab).name);
            }
            if (_dock == null || S?.CurrentShop == null) return;
            var rename = _renameShopButton.GetComponentInChildren<Text>();
            rename.font = Ui.Font;
            rename.text = GameText.Translate("改名");
            Ui.FitButtonWidth(_renameShopButton, 38);
            var leave = _leaveShopButton.GetComponentInChildren<Text>();
            leave.font = Ui.Font;
            leave.text = GameText.Translate("离开店铺");
            _dockTitle.font = _dockStatus.font = Ui.Font;
            RefreshDockHeader();
        }

        private void BuildShopDockToggle(Transform parent)
        {
            _shopDockToggle=Ui.Button(parent,"收起店铺面板 ▴",ToggleShopDock,17);
            _shopDockToggle.name="ShopDockToggle";
            ((RectTransform)_shopDockToggle.transform).Anchor(1,1,1,1,-200,-112,12,74);
            _shopDockToggle.gameObject.SetActive(false);
        }
        private void ToggleShopDock()
        {
            if(!S.InPlayerShop||S.IsOwnedVenue(S.CurrentPlace)||_ctrl.Placing)return;
            _dockCollapsed=DockOpen;
            if(_dockCollapsed)CloseDock();else OpenDock();
            RefreshShopDockVisibility();
        }
        private void RefreshShopDockVisibility()
        {
            bool inside=S.InPlayerShop&&!S.IsOwnedVenue(S.CurrentPlace);
            bool visible=inside&&!_ctrl.Placing&&!_ctrl.PetFocusActive&&!S.IsGameOver&&!MainMenuOpen;
            if(_shopDockToggle!=null)_shopDockToggle.gameObject.SetActive(visible);
            if(!inside){CloseDock();_dockShopId=null;_dockCollapsed=false;return;}
            if(_dockShopId!=S.CurrentShop.Place.Id){_dockShopId=S.CurrentShop.Place.Id;_dockCollapsed=false;}
            if(!visible){CloseDock();return;}
            if(!_dockCollapsed&&!DockOpen)OpenDock();
            if(_shopDockToggle!=null)_shopDockToggle.GetComponentInChildren<Text>().text=DockOpen?"收起店铺面板 ▴":"展开店铺面板 ▾";
        }

        public bool DockOpen => _dock != null;
        internal const float ShopDockWidth = 640f;

        public void OpenDock() => OpenDock(_tab);

        private void OpenDock(ShopTab initialTab)
        {
            if(S.IsOwnedVenue(S.CurrentPlace)){OpenVenueManagement(S.CurrentPlace);return;}
            if(!S.InPlayerShop)return;
            _dockCollapsed=false;_dockShopId=S.CurrentShop.Place.Id;
            if (_dock != null)
            {
                if (_tab != initialTab) SelectTab(initialTab);
                return;
            }
            Image panel = Ui.FlatPanel(_dockCanvas.transform, "ShopDock", Ui.FlatWindow);
            _dock = panel.rectTransform.Anchor(1, 0, 1, 1, -ShopDockWidth, HudTravelTop + 6, 10, 120);

            var header = Ui.Panel(_dock, "ShopDockHeader", Ui.Chrome);
            header.rectTransform.Anchor(0, 1, 1, 1, 0, -48, 0, 0);
            header.raycastTarget = false;
            var titleRow = Ui.Row(header.transform, 40, 10).Anchor(0, 0, 1, 1, 16, 3, 120, 3);
            titleRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            titleRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            _dockTitle = Ui.Size(Ui.Label(titleRow, "", 25), 0, 36, 1);
            _dockTitle.GetComponent<LayoutElement>().minWidth = 0;
            _dockTitle.fontStyle = FontStyle.Bold;
            _dockTitle.resizeTextForBestFit = true;
            _dockTitle.resizeTextMinSize = 16;
            _dockTitle.resizeTextMaxSize = 25;
            _dockTitle.verticalOverflow = VerticalWrapMode.Truncate;
            var rename = Ui.FitButtonWidth(Ui.Button(titleRow, GameText.Translate("改名"), () => OpenShopRename(S.CurrentShop), 17, Ui.ButtonSecondary), 38);
            rename.name = "RenameShop";
            rename.GetComponent<LayoutElement>().minWidth = 76;
            rename.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Overflow;
            _renameShopButton = rename;
            _dockStatusPlate = Ui.Panel(_dock, "ShopOpenStatus", Ui.SuccessSurface);
            _dockStatusPlate.rectTransform.Anchor(1, 1, 1, 1, -127, -40, 15, 8);
            _dockStatusPlate.raycastTarget = false;
            _dockStatus = Ui.Label(_dockStatusPlate.transform, "", 15, TextAnchor.MiddleCenter);
            _dockStatus.rectTransform.Anchor(0, 0, 1, 1, 10, 4, 10, 4);

            RectTransform tabs = Ui.Rect(_dock, "Tabs").Anchor(0, 1, 1, 1, 12, -112, 12, 52);
            var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            _tabButtons.Clear();
            foreach (var (tab, name) in Tabs)
            {
                ShopTab t = tab;
                var button = Ui.Button(tabs, GameText.Translate(name), () =>
                {
                    if (t == ShopTab.Staff) S.VisitOpeningStaffTab();
                    if (t == ShopTab.Stock) S.VisitOpeningShelfStock();
                    if (t == ShopTab.Renovate) S.VisitOpeningRenovationTab();
                    if (t == ShopTab.Counter) S.VisitOpeningCounterTab();
                    SelectTab(t);
                }, 17);
                Ui.StyleTab(button);
                Ui.ButtonArtwork(button, t switch
                {
                    ShopTab.Counter => UiIcon.Counter, ShopTab.Stock => UiIcon.Stock, ShopTab.Pricing => UiIcon.Pricing,
                    ShopTab.Orders => UiIcon.Orders, ShopTab.Renovate => UiIcon.Renovate, _ => UiIcon.Employees
                }, stacked: true, size: 28);
                var tabLabel = button.GetComponentInChildren<Text>();
                tabLabel.resizeTextForBestFit = true;
                tabLabel.resizeTextMinSize = 12;
                tabLabel.resizeTextMaxSize = tabLabel.fontSize;
                _tabButtons.Add((button, t));
                if (t == ShopTab.Staff)
                {
                    _staffAlert = AddStaffAlertDot(button.transform, "StaffAlertDot");
                    button.Tip(() => _staffAlertHint);
                }
            }
            Ui.Panel(_dock, "TabRule", Ui.Edge).rectTransform.Anchor(0, 1, 1, 1, 12, -117, 12, 116);

            _dockContent = Ui.Scroll(_dock);
            ((RectTransform)_dockContent.parent.parent).Anchor(0, 0, 1, 1, 8, DockContentBottom, 5, 122);

            _leaveShopButton = Ui.Button(_dock, GameText.Translate("离开店铺"), ConfirmLeaveShop, 20, Ui.ButtonDanger);
            ((RectTransform)_leaveShopButton.transform).Anchor(1, 0, 1, 0, -174, 4, 12, -56);
            BuildShopFitWarning();

            SelectTab(initialTab);
        }

        private Window _leaveConfirm;

        /// <summary>离店会导致关门时先确认，否则直接离店并提示营业状态。</summary>
        public void ConfirmLeaveShop()
        {
            if (_leaveConfirm != null) return;
            if (S.LeaveBlocker != null)
            {
                Toast(S.LeaveBlocker);
                return;
            }
            var status = S.ShopLeaveStatus();
            if (!status.WillClose)
            {
                _ctrl.LeaveShop();
                if (!S.InPlayerShop) Toast(GameText.Translate(status.Message + "。"));
                return;
            }
            int waiting = S.PlayerShop.Queue.Count;
            _leaveConfirm = OpenWindow("要离开店铺吗？", 620, 320, w =>
            {
                w.TitleText.text = GameText.Translate("要离开店铺吗？");
                Para(w.Content, GameText.Dialogue(status.Message + "。"), 19, Ui.Warn);
                if (waiting > 0)
                    Para(w.Content, GameText.Format("还有 {0} 位顾客在排队。关门后他们会离开。", waiting), 17, Ui.Dim);
                RectTransform row = Ui.Row(w.Content, 50, 12);
                Ui.Size(Ui.Button(row, GameText.Translate("再待会儿"), w.Close, 19, Ui.ButtonSecondary), -1, -1, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("关门离开"), () =>
                {
                    w.Close();
                    _ctrl.LeaveShop();
                }, 19, Ui.ButtonDanger), -1, -1, 1);
            }, onClosed: () => _leaveConfirm = null);
        }

        public void CloseDock()
        {
            if (_dock == null) return;
            _dock.gameObject.SetActive(false);
            Kill.It(_dock.gameObject);
            _dock = null;
            _scrollTab = null;
            _staffAlert = null;
            _counterRefresh.Clear();
            _staffRefresh.Clear();
            _refreshPricing = null;
            _pricingShop = null;
            _counterStructure = null;
        }

        /// <summary>自动化冒烟用：切换商店面板的标签页（按枚举序号）。</summary>
        public int DebugTabCount => Tabs.Length;

        public void DebugSelectTab(int index)
        {
            if (_dock != null&&index>=0&&index<Tabs.Length) SelectTab(Tabs[index].tab);
        }

        private void SelectTab(ShopTab tab)
        {
            _tab = tab;
            // 店铺侧栏不锁住时间；所有页签都服从顶部的暂停 / 继续与倍速。
            foreach (var (b, t) in _tabButtons)
            {
                bool selected = t == tab;
                Ui.SetButtonFill(b, Ui.TabFill(selected));
            }
            RefreshDockHeader();
            RebuildDock();
        }

        private void RefreshDockHeader()
        {
            _dockTitle.text = S.ShopTitle(S.CurrentShop, GameText.Render);
            bool open = S.IsPlaceOpen(S.CurrentShop.Place);
            bool finishing = !open && S.ShopFinishingService(S.CurrentShop);
            _dockStatus.text = "● " + GameText.Translate(open ? "营业中" : finishing ? "打烊收尾" : "已关门");
            _dockStatus.color = open ? Ui.Good : finishing ? Ui.Accent : Ui.Warn;
            _dockStatusPlate.color = open ? Ui.SuccessSurface : finishing ? Ui.PendingSurface : Ui.WarningSurface;
            RefreshStaffAlert();
        }

        private bool BuyerNeedsPurchasePlan(Employee buyer) => buyer.PurchasePlan?.Daily != true && S.EmployeeTrip(buyer.Id) == null;

        private void RefreshStaffAlert()
        {
            if (_staffAlertSession != S)
            {
                _staffAlertSession = S;
                _seenRecruitmentLeaveAt = 0;
            }

            bool needsPlan = S.ShopStaff(S.CurrentShop, EmployeeRole.Buyer).Any(BuyerNeedsPurchasePlan);
            bool newApplicants = S.AtRecruitmentInterview && S.Candidates.Any(candidate =>
                candidate.CandidateLeavesAt > _seenRecruitmentLeaveAt && S.CandidateAvailable(candidate));
            _staffAlertHint = newApplicants
                ? needsPlan ? "有新应聘者到店，还有进货计划待安排" : "有新应聘者到店"
                : needsPlan ? "有进货计划待安排" : null;
            _staffAlert.SetActive(_staffAlertHint != null);
        }

        private static GameObject AddStaffAlertDot(Transform parent, string name)
        {
            var dot = Ui.Panel(parent, name, Ui.FlatDown);
            dot.sprite = CircleSprite();
            dot.raycastTarget = false;
            dot.rectTransform.Anchor(1, 1, 1, 1, -16, -16, 6, 6);
            return dot.gameObject;
        }

        private void RefreshDock()
        {
            if (_dock == null) return;
            if (!S.InPlayerShop)
            {
                CloseDock();
                return;
            }
            RefreshDockHeader();
            // Keep the current controls alive while the player is choosing or scrolling a dropdown.
            if (ListScrollbar.PressedInside(_dock) || ChoiceDropdown.OpenInside(_dock)
                || _dock.GetComponentsInChildren<InputField>().Any(input=>input.isFocused)) return;
            RefreshShopFitWarning();
            if((_tab==ShopTab.Stock || _tab==ShopTab.Pricing && _refreshPricing==null) && !AnyModalOpen && _stockViewSignature!=StockViewSignature())
            {RebuildDock();return;}
            if (_tab == ShopTab.Pricing && !AnyModalOpen && _refreshPricing != null)
            {
                if (_pricingShop != S.PlayerShop) RebuildDock();
                else _refreshPricing();
                return;
            }
            if(_tab==ShopTab.Renovate&&!AnyModalOpen&&_renovationStockSignature!=RenovationStockSignature())
            {RebuildDock();return;}
            if (_tab == ShopTab.Orders && !AnyModalOpen && _referralSignature != ReferralSignature())
            {
                RebuildDock();
                return;
            }
            if (_tab == ShopTab.Counter || (_tab==ShopTab.Orders&&(S.IsSpecialBusiness(S.CurrentShop)||S.IsPetShop(S.CurrentShop))))
            {
                if (_counterStructure != CounterStructure()) RebuildDock();
                else foreach (var refresh in _counterRefresh) refresh();
            }
            else if (_tab == ShopTab.Staff)
            {
                if (_staffStructure != StaffStructure(S.EmployeesForShop(S.CurrentShop))) RebuildDock();
                else foreach (var refresh in _staffRefresh) refresh();
            }
            else if (_tab == ShopTab.Orders && !AnyModalOpen)
            {
                if (!S.PlayerShop.IsGoodsShop && _buildOrdersSignature != BuildOrdersSignature()) RebuildDock();
                else foreach (var refresh in _counterRefresh) refresh();
            }
        }

        private string _counterStructure;
        private string _buildOrdersSignature, _referralSignature;
        private string ReferralSignature() => string.Join("|", S.CityReferrals
            .Where(o => o.ShopId == S.CurrentShop.Place.Id && !o.Settled)
            .Select(o => o.Id + "/" + o.ContractId + "/" + (o.ContractId == null ? S.IndustryReferralBlocker(o) : "")));
        private string BuildOrdersSignature() => string.Join(";", S.PlayerShop.Orders.Select(o =>
            $"{o.Id}:{S.PlayerShop.MissingParts(o).Count}:{o.EmployeeMinutesLeft > 0}"));
        private readonly List<System.Action> _counterRefresh = new List<System.Action>();
        private string CounterStructure()
        {
            var shop = S.PlayerShop;
            // Rows/buttons only rebuild on structural changes; ticking numbers keep their Text objects.
            return S.CurrentShop.Place.Id + "|" + S.RetailKind + "|" + S.Clock.Today.TotalDays
                + "|" + S.ShopFitGap() + "|" + S.IsRenovating + "|" + S.CurrentShop.OwnsProperty
                + (S.IsPetShop(S.CurrentShop)
                    ? "|" + _ctrl.Interior?.HasCounter + "|"
                        + (_tab == ShopTab.Orders ? PetOrdersSignature(S.CurrentShop) : PetCounterSignature(S.CurrentShop)) : "")
                + "|" + shop.OpenMinute + ":" + shop.CloseMinute + ":" + shop.InHours(S.Clock.Now) + ":" + shop.Accepted
                + "|" + S.ShopFinishingService(S.CurrentShop)
                + "|" + S.HasEventMembership(S.CurrentShop) + "|" + S.FriendShopLead(S.CurrentShop)
                + "|" + S.CanTradeOnStreet(S.CurrentShop) + "|" + S.CanThankNeighbor + "|" + S.CarriedPartCount + "|" + shop.TodayLost + "|" + shop.TodaySales.Cents
                + "|" + shop.ClothingMirrorPurchaseIntentBonus + "|" + shop.Orders.Count
                + "|" + string.Join(",", shop.Queue.Select(c => c.Id))
                + (S.IsSpecialBusiness(S.CurrentShop) ? "|" + SpecialCounterStructure() : "");
        }
        private Text CounterText(System.Func<string> value, int size, Color? color = null)
        {
            var text = Line(C, value(), size, color);
            _counterRefresh.Add(() => text.text = value());
            return text;
        }
        private string CounterQueueText(ShopCustomer customer)
        {
            long waited = customer.WaitingSince.MinutesUntil(S.Clock.Now);
            double? seconds = S.PlayerShop.CheckoutElapsedSeconds(customer);
            string patience = seconds.HasValue
                ? seconds.Value >= 12
                    ? $"<color=#9C4634>{GameText.Format("已等 {0:0} 秒，请尽快结账", seconds.Value)}</color>"
                    : GameText.Format("已等 {0:0} 秒", seconds.Value)
                : GameText.Format("等了 {0} 游戏分钟", waited);
            string productType = customer.DisplayTier >= 0 ? "展示机" : customer.ResaleId > 0 ? "二手"
                : customer.GoodsId != null ? "杂货" : "配件";
            string display = customer.FromDisplay ? GameText.Format("展示台 +{0}%", ShopSimulation.DisplayPremiumPercent) + " · " : "";
            string item = GameText.Format("{0}（{1}）", GameText.Translate(customer.ItemName), GameText.Translate(productType));
            if (!string.IsNullOrEmpty(customer.ReferredBy))
                display = customer.RepairVisit ? "旧物摊主 · " + display : customer.ReferrerName + (customer.FriendReturn ? "的朋友回访 · " : "介绍的朋友 · ") + display;
            else if (!string.IsNullOrEmpty(customer.ReferrerName)) display = customer.ReferrerName + " · " + display;
            if (customer.StreetQuoteCents > 0) display = "限量促销 · " + display;
            else if (customer.StreetCompanion) display = "同行顾客 · " + display;
            if (customer.Neighborhood) display = (S.NeighborVisited ? "街坊回访" : "街坊进店") + " · " + display;
            Money discount = S.MembershipCheckoutDiscount(S.CurrentShop, customer);
            string payment = discount.IsPositive ? GameText.Format("积分抵 {0} · 实收 {1}", discount, customer.Spend - discount)
                : GameText.Amount(customer.Spend);
            return $"{item} <color=#386047>{payment}</color>\n<size=15>{display}{patience}</size>";
        }

        private string CounterCheckoutHint() => GameText.Translate(_ctrl.CheckoutPending ? "正在前往收银台，WASD / 方向键可接管"
            : _ctrl.Interior?.NearCounter == true ? "按 F 或点「结账」收款" : "点「结账」，角色会走到收银台收款");

        private ShopTab? _scrollTab;
        private float _dockScrollOffset;
        private string _stockViewSignature;
        private string StockViewSignature()=>S.CurrentShop.Place.Id+"|"+S.RetailKind+"|"+S.Clock.Today.TotalDays+"|"
            +string.Join(";", S.PlayerShop.WeeklySettings.Where(p => p.fridayTarget > 0).Select(p => p.productId + ":" + p.fridayTarget))+"|"
            +string.Join(";",S.PlayerShop.Stock.Lines().Select(l=>l.Part.Id+":"+l.Count))+"|"
            +string.Join(";",S.PlayerShop.Stock.GoodsLines().Select(l=>l.Key+":"+l.Value))+"|"+S.HasWarehouseHere+"|"
            +string.Join(";",S.ShopLayout.Select(p=>p.Id+":"+p.Item+":"+p.DisplayLimit))+"|"
            +string.Join(";",CollectBox().Select(b=>b.Key+":"+b.Count+":"+b.Kg))+"|"+string.Join(",",S.PlayerShop.DisplayPcs)
            +(S.RetailKind=="restaurant"?"|fridge:"+string.Join(";",CollectStacks(S.CurrentShop.Fridge,new Stock(0)).Select(b=>b.Key+":"+b.Count+":"+b.Kg)):"")
            +(S.RetailKind=="secondhand"?"|used:"+string.Join(";",S.SpecialBusiness(S.CurrentShop.Place.Id).Used.Select(i=>
                $"{i.Id}:{i.Owned}:{i.Inspected}:{i.Listed}:{i.Sold}:{i.Price}:{i.Condition}:{i.RepairWorkRemaining > 0}"))
                +"|"+string.Join(",",S.PlayerShop.Queue.Select(c=>c.ResaleId))
                +$"|{S.PlayerShop.SalesPurchaseIntentBonus}|{S.PlayerShop.ReputationPurchaseIntentBonus}|{S.PlayerShop.FurniturePurchaseIntentBonus}":"");

        public void RebuildDock() => RebuildDock(recordVisit: true);

        private void RebuildDock(bool recordVisit)
        {
            if (_dock == null) return;
            RefreshStaffAlert();
            var scroll = _dockContent.GetComponentInParent<ScrollRect>();
            float ScrollLimit() => Mathf.Max(0f, _dockContent.rect.height - scroll.viewport.rect.height);
            var scrolled = _scrollTab == _tab ? Ui.SaveScroll(_dock) : null;
            if (scrolled == null) _dockScrollOffset = 0f;
            else
            {
                float limit = ScrollLimit();
                float offset = Mathf.Clamp(_dockContent.anchoredPosition.y, 0f, limit);
                // 结账会缩短队列。保留暂时超出范围的位置，待内容变长时恢复。
                if (Mathf.Abs(offset - Mathf.Min(_dockScrollOffset, limit)) > .01f)
                    _dockScrollOffset = offset;
            }
            _scrollTab = _tab;
            _counterRefresh.Clear();
            _staffRefresh.Clear();
            _refreshPricing = null;
            _pricingShop = null;
            Ui.Clear(_dockContent);
            RefreshShopDockLanguage();
            if (recordVisit) S.VisitQuestTarget(TargetFor(_tab));
            switch (_tab)
            {
                case ShopTab.Counter: BuildCounter(); break;
                case ShopTab.Stock: BuildStock(); break;
                case ShopTab.Pricing: BuildPricing(); break;
                case ShopTab.Orders:
                    _referralSignature = ReferralSignature();
                    BuildIndustryReferralOrders(C, S.CurrentShop);
                    if (S.IsPetShop(S.CurrentShop)) BuildPetOrders();
                    else if (S.IsSpecialBusiness(S.CurrentShop)) BuildSpecialOrders();
                    else BuildOrders();
                    break;
                case ShopTab.Renovate: BuildRenovate(); break;
                case ShopTab.Staff: BuildStaff(); break;
            }
            RefreshShopFitWarning();
            Ui.RestoreScroll(_dockContent, _dock, scrolled);
            _dockContent.anchoredPosition = new Vector2(0f, Mathf.Min(_dockScrollOffset, ScrollLimit()));
            if(_tab==ShopTab.Stock || _tab==ShopTab.Pricing && _refreshPricing==null)_stockViewSignature=StockViewSignature();
            if(_tab==ShopTab.Counter || (_tab==ShopTab.Orders&&(S.IsSpecialBusiness(S.CurrentShop)||S.IsPetShop(S.CurrentShop))))_counterStructure=CounterStructure();
        }

        private Transform C => _dockContent;

        // ---------- 柜台 ----------

        private void BuildShopHoursControls(Transform row, ShopSimulation shop, System.Action refresh)
        {
            const int day=24*60;
            bool allDay=shop.AllDay;
            int open=allDay?ShopSimulation.DefaultOpenMinute:shop.OpenMinute;
            int close=allDay?ShopSimulation.DefaultCloseMinute:shop.CloseMinute%day;
            void TimeChoice(bool opening)
            {
                int other=opening?close:open;
                var minutes=Enumerable.Range(0,24).Select(i=>i*60)
                    .Where(m=>allDay||m!=other).ToArray();
                var labels=minutes.Select(m=>GameText.Format(opening?"开门 {0}":"关门 {0}",Ui.Hm(m))).ToList();
                int selected=System.Array.IndexOf(minutes,opening?open:close);
                bool placeholder=allDay||selected<0;
                if(placeholder){labels.Insert(0,GameText.Translate(opening?"开门时间":"关门时间"));selected=0;}
                var dropdown=Ui.Choice(row,labels,selected,index=>
                {
                    if(placeholder&&index==0)return;
                    int value=minutes[index-(placeholder?1:0)];
                    int start=opening?value:open,end=opening?close:value;
                    if(start==end){Toast(GameText.Translate("开门和关门不能相同；全天营业请选择“不限时”。"));refresh();return;}
                    shop.SetHours(start,end==0?day:end);
                    refresh();
                });
                dropdown.name=opening?"ShopOpeningTime":"ShopClosingTime";
                Ui.Size(dropdown,145,42);
                dropdown.captionText.rectTransform.Anchor(0, 0, 1, 1, 14, 4, 30, 4);
                var arrow = (RectTransform)dropdown.transform.Find("ChoiceArrow");
                arrow.Anchor(0, 0, 1, 1, 14, 6, 14, 6);
            }
            TimeChoice(true);TimeChoice(false);
            var unlimited=Ui.Button(row,GameText.Translate("不限时")+(allDay?" ✓":""),()=>
            {
                if(shop.AllDay)shop.SetHours(ShopSimulation.DefaultOpenMinute,ShopSimulation.DefaultCloseMinute);
                else shop.SetHours(0,day);
                refresh();
            },15,Ui.SelectedButton(allDay));
            unlimited.name="ShopUnlimitedHours";Ui.Size(unlimited,104,40);
        }

        private void BuildShopHoursNotice(Transform parent, OwnedShop owner)
        {
            var shop = owner.Sim;
            if (shop.AllDay) return;
            int close = shop.CloseMinute % GameTimestamp.MinutesPerDay;
            if (close != 0 && close < shop.OpenMinute)
                Line(parent, GameText.Format("跨午夜营业，次日 {0} 关门。", Ui.Hm(close)), 14, Ui.Dim);
            if (!shop.InHours(S.Clock.Now))
                Ui.Notice(parent, S.ShopFinishingService(owner) ? GameText.Translate("打烊收尾 · 暂停接待新客，继续服务店内顾客")
                    : GameText.Format("已关门 · {0} 开门", Ui.Hm(shop.OpenMinute)));
        }

        private void BuildCounter()
        {
            _openingCounterButtons.Clear();
            _openingPetIntakeButton = null;
            _refreshOpeningRestaurantTables = null;
            var ownedShop = S.CurrentShop;
            bool specialBusiness = S.IsSpecialBusiness(ownedShop);
            var management = Ui.Row(C, 40, 6);
            Ui.Size(Ui.Button(management, GameText.Translate(RetailShopTypes.Name(ownedShop.RetailKind)) + " ▾", OpenRetailTypeChooser, 17), -1, 38, 1)
                .name = "ShopMainCategory";
            if (ownedShop.RetailKind == "restaurant")
                Ui.Size(Ui.Button(management, "?", OpenRestaurantHelp, 17), 38, 38).Tip(() => GameText.Translate("餐馆经营说明"));
            BuildCompetitionEntry(management);
            Ui.Size(Ui.Button(management, GameText.Translate(ownedShop.OwnsProperty ? "结束自营" : "退租店铺"),
                () => ConfirmCloseShop(ownedShop), 16, Ui.ButtonDanger), 110, 38)
                .name = "CloseShopCounter";
            var board = Ui.FlatPanel(C, "ShopLedgerBoard", Ui.PanelBg).rectTransform;
            Ui.VList(board, 0, 6);
            var page = Ui.Rect(board, "ShopLedgerPage");
            Ui.VList(page, 8, 0);
            var header = Ui.Row(page, 42, 6);
            var heading = Ui.Size(Ui.Label(header, GameText.Translate("今日经营"), 23), 0, 40, 1);
            heading.fontStyle = FontStyle.Bold;
            var shop = ownedShop.Sim;
            BuildShopHoursControls(header, shop, RebuildDock);
            BuildCounterTotals(page, ownedShop);
            BuildShopStanding(page, shop, refreshWithCounter: true);
            BuildShopHoursNotice(C, ownedShop);
            CounterLead(C, ownedShop);
            var disinfect = S.LifeTasks.FirstOrDefault(t => t.Kind == "disinfect" && t.Place == ownedShop.Place.Id);
            if (disinfect != null)
                Ui.Size(Ui.Button(C, disinfect.Started ? GameText.Translate("暂停消毒") : GameText.Translate(LifeTaskActionLabel(disinfect)),
                    () => RunTrackedLifeTask(disinfect.Id), 17, Ui.ButtonHot), -1, 38);
            if (S.RoofLeak is { Fixed: false } leak && leak.Shop == ownedShop.Place.Id)
                Ui.Size(Ui.Button(C, GameText.Translate("漏水维修"), OpenRoofLeak, 17), -1, 38);
            if (S.CanThankNeighbor && shop.Queue.Count == 0)
                Ui.Size(Ui.Button(C, $"和林姨吃饭   ·   ¥{GameSession.SupperPrice}", OpenNeighborSupper, 17), -1, 40).name = "InviteNeighbor";
            if (specialBusiness) { BuildSpecialCounter(); return; }
            if (S.RetailKind == "models")
                Ui.Size(Ui.Button(C, GameText.Translate("模型委托 · 改胶与喷漆"), OpenModelCommissions, 16), -1, 36);
            BuildCounterStockTip();
            BuildIndustryBrief(C);
            if (S.IsPetShop(ownedShop)) BuildPetBoardingCounter(ownedShop);
            if(shop.RetailKind=="clothing" && shop.ClothingMirrorPurchaseIntentBonus>0)
                Line(C,GameText.Translate("全身镜：服装购买意愿 +5%（多面不叠加）"),16,Ui.Good);

            if (shop.Queue.Count > 0)
                CounterText(CounterCheckoutHint, 17).Tip(() => PaymentText(shop.Accepted));
            var list = Ui.Rect(C, "CheckoutQueue");
            Ui.VList(list, 4, 0);
            foreach (ShopCustomer c in shop.Queue)
            {
                ShopCustomer cust = c;
                RectTransform row = Ui.Row(list, 40, 8);
                if (!string.IsNullOrEmpty(cust.PersonId) && S.CitySamePlace(cust.PersonId))
                {
                    string personId = cust.PersonId;
                    var greet = Ui.Size(Ui.Button(row, S.CityPerson(personId).Name, () =>
                    {
                        if (S.CitySamePlace(personId)) OpenPersonDialogue(personId);
                        else Toast("客人已经离开了");
                    }, 15), 82, 38);
                    greet.Tip("打个招呼");
                }
                var description = Ui.Size(Ui.Label(row, CounterQueueText(cust), 17), 0, -1, 1);
                description.verticalOverflow = VerticalWrapMode.Truncate;
                Ui.Trim(row, "CheckoutRowRule", Ui.FlatCardEdge, 0);
                var checkout = Ui.FitButtonWidth(Ui.Button(row, GameText.Translate("结账"), () => _ctrl.Checkout(cust.Id), 18, Ui.ButtonHot, _ctrl.CanRequestCheckout),40);

                _openingCounterButtons[cust.Id] = checkout;
                _counterRefresh.Add(() => { description.text = CounterQueueText(cust); checkout.interactable = _ctrl.CanRequestCheckout; });
            }
            if (shop.Queue.Count == 0)
                Line(list, GameText.Translate("暂无顾客排队"), 16, Ui.Dim).Tip(() => PaymentText(shop.Accepted));

            int orders = shop.Orders.Count;
            if (orders > 0)
                Ui.Size(Ui.Button(C, GameText.Format("处理 {0} 个装机订单 →", orders),
                    () => SelectTab(ShopTab.Orders), 17, Ui.ButtonHot), -1, 44);
            if (S.CanTradeOnStreet(ownedShop)) PromotionCounter(ownedShop);
            var reportRow = Ui.Row(C, 44);
            reportRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            if (S.HasEventMembership(ownedShop))
            {
                Ui.FitButtonWidth(Ui.Button(reportRow, GameText.Translate("会员积分") + " ›",
                    () => OpenShopMembershipRecords(ownedShop), 17, Ui.ButtonSecondary), 44).name = "ShopMembershipRecords";
                Ui.Size(Ui.Rect(reportRow, "FooterSpace"), 0, -1, 1);
            }
            Ui.FitButtonWidth(Ui.Button(reportRow, GameText.Translate("经营报表"), OpenReportWindow, 17, Ui.ButtonSecondary), 44)
                .name = "ShopOperatingReport";
        }

        private void OpenShopRename(OwnedShop shop)
        {
            OpenWindow("修改店名", 520, 240, w =>
            {
                var input = Ui.Size(Ui.TextInput(w.Content, S.ShopTitle(shop), "输入新店名", null), -1, 42);
                input.characterLimit = GameSession.MaxShopNameLength;
                input.textComponent.supportRichText = false;
                var error = Ui.Size(Ui.Label(w.Content, "", 15, TextAnchor.MiddleLeft, Ui.Warn), -1, 24);
                var actions = Ui.Row(w.Content, 42, 8);
                Ui.Size(Ui.Button(actions, "取消", w.Close, 17, Ui.ButtonSecondary), -1, 42, 1);
                Ui.Size(Ui.Button(actions, "保存店名", () =>
                {
                    if (!S.TryRenameShop(shop, input.text, out string reason))
                    {
                        error.text = reason;
                        return;
                    }
                    w.Close();
                    RefreshDockHeader();
                    RebuildDock();
                    RefreshShortcutMenus();
                }, 17, Ui.ButtonHot), -1, 42, 1);
            });
        }

        private void BuildCounterTotals(Transform parent, OwnedShop ownedShop)
        {
            var row = Ui.Row(parent, 78, 8);
            row.name = "ShopDailyMetrics";
            bool weekendBoost = S.Clock.Today.IsWeekend && ownedShop.Sim.TradingEnabled
                && ownedShop.Sim.Settings.WeekendMultiplier > 1;
            Metric("营业额", () =>
            {
                RefreshShopSales(ownedShop);
                return _shopSalesTotal.ToString();
            }, Ui.Good, () => OpenShopSalesDetails(ownedShop), 1.24f, icon: UiIcon.Cash);
            Metric("进店", () => ShopVisitTotal(ownedShop, false).ToString("N0",MenuLocalization.FormatCulture(MenuLocalization.Current)), Ui.TextColor, () => OpenShopVisitDetails(ownedShop, false),
                1f, () => GameText.Format("预计 {0:N0} 人/日",S.ExpectedDailyShopEntrants(ownedShop.Place)),
                icon: weekendBoost ? UiIcon.None : UiIcon.Walk, secondaryNote: weekendBoost ? "周末客流↑" : null);
            Metric("流失", () => ShopVisitTotal(ownedShop, true).ToString("N0",MenuLocalization.FormatCulture(MenuLocalization.Current)), Ui.Warn, () => OpenShopVisitDetails(ownedShop, true), .87f, icon: UiIcon.Door);

            void Metric(string title, System.Func<string> value, Color ink, System.Action openDetails, float widthWeight,
                System.Func<string> note = null, UiIcon icon = UiIcon.None, string secondaryNote = null)
            {
                var background = Ui.Size(Ui.FlatPanel(row, "今日" + title, Ui.ButtonBg), 0, -1, widthWeight);
                var card = background.rectTransform;
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                Ui.SteadyButtonFeedback(button);
                button.onClick.AddListener(() => openDetails());
                var art = Ui.Artwork(card, icon);
                if (art != null) art.rectTransform.Anchor(1, .36f, 1, .36f, -42, -14, 14, -14);
                var label = Ui.Label(card, GameText.Translate(title) + " ›", 17);
                label.rectTransform.Anchor(0, 1, 1, 1, 12, -32, note == null ? 12 : 95, 8);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 17;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                var text = Ui.Label(card, value(), 32, color: ink);
                text.name = "ShopMetricValue";
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 20;
                text.resizeTextMaxSize = text.fontSize;
                text.rectTransform.Anchor(0, 0, 1, 1, 12, 7, art == null ? 12 : 50, 32);
                text.fontStyle = FontStyle.Bold;
                _counterRefresh.Add(() => text.text = value());
                if (secondaryNote != null)
                {
                    const float noteWidth = 76;
                    var status = Ui.Label(card, GameText.Translate(secondaryNote), 15, TextAnchor.MiddleRight, Ui.Good);
                    status.rectTransform.Anchor(1, 0, 1, 1, -12 - noteWidth, 7, 12, 32);
                    text.rectTransform.Anchor(0, 0, 1, 1, 12, 7, 18 + noteWidth, 32);
                }
                if (note != null)
                {
                    var detail = Ui.Label(card, note(), 15, TextAnchor.MiddleRight, Ui.Dim);
                    detail.rectTransform.Anchor(1, 1, 1, 1, -91, -32, 10, 8);
                    detail.resizeTextForBestFit = true;
                    detail.resizeTextMinSize = 12;
                    detail.resizeTextMaxSize = 15;
                    detail.verticalOverflow = VerticalWrapMode.Truncate;
                    detail.name = "ShopEntrantsEstimate";
                    detail.Tip(GameText.Translate("按营业时间、知名度、街道人流和同类店估算"));
                    _counterRefresh.Add(() => detail.text = note());
                }
            }
        }

        private readonly List<LedgerEntry> _shopSales = new List<LedgerEntry>();
        private Ledger _shopSalesLedger;
        private string _shopSalesId;
        private GameDate _shopSalesDate;
        private int _shopSalesEntryCount, _shopSalesRevision;
        private Money _shopSalesTotal;

        private void RefreshShopSales(OwnedShop shop)
        {
            var ledger = S.Ledger;
            var date = S.Clock.Today;
            int count = ledger.Entries.Count;
            // Each new ledger entry increments the revision once. A restore can replace existing rows.
            if (_shopSalesLedger != ledger || _shopSalesId != shop.SalesAccountId || _shopSalesDate != date
                || ledger.Revision - _shopSalesRevision != count - _shopSalesEntryCount)
            {
                _shopSalesLedger = ledger;
                _shopSalesId = shop.SalesAccountId;
                _shopSalesDate = date;
                _shopSalesEntryCount = 0;
                _shopSalesTotal = Money.Zero;
                _shopSales.Clear();
            }

            for (int i = _shopSalesEntryCount; i < count; i++)
            {
                var entry = ledger.Entries[i];
                if (entry.Date != date || !FinanceReport.IsShopSale(entry, shop.Place.Id, shop.SalesAccountId)) continue;
                _shopSales.Add(entry);
                _shopSalesTotal += entry.Amount;
            }
            _shopSalesEntryCount = count;
            _shopSalesRevision = ledger.Revision;
        }

        private void OpenShopSalesDetails(OwnedShop shop)
        {
            RefreshShopSales(shop);
            var entries = _shopSales.ToArray();
            var total = _shopSalesTotal;
            var date = _shopSalesDate;
            const int pageSize = 12;
            int pageCount = (entries.Length + pageSize - 1) / pageSize;
            int page = 0;
            bool animateOnOpen = true;
            OpenWindow("今日营业额明细", 760, 670, w =>
            {
                Line(w.Content, $"{S.ShopTitle(shop)} · {date}", 19, Ui.Accent);
                string FormatTotal(Money amount) => $"实收 {amount} · {entries.Length:N0} 笔";
                var totalLabel = Line(w.Content, FormatTotal(total), 24, Ui.Good);
                if (animateOnOpen)
                {
                    animateOnOpen = false;
                    var reveal = NewUiReveal();
                    reveal?.CountMoney(totalLabel, total, FormatTotal);
                    PlayUiReveal(reveal);
                }
                if (entries.Length == 0)
                {
                    Line(w.Content, "今天暂无营业收款", 17, Ui.Dim);
                    return;
                }

                if (pageCount > 1)
                {
                    var navigation = Ui.Row(w.Content, 34, 8);
                    void TurnPage(int direction)
                    {
                        page += direction;
                        w.ResetScrollOnRebuild = true;
                        w.Rebuild();
                    }
                    Ui.Size(Ui.Button(navigation, GameText.Translate("上一页"), () => TurnPage(-1), 15, interactable: page > 0), 100, 34);
                    Ui.Size(Ui.Label(navigation, $"{page + 1} / {pageCount}", 15, TextAnchor.MiddleCenter), -1, 34, 1);
                    Ui.Size(Ui.Button(navigation, GameText.Translate("下一页"), () => TurnPage(1), 15, interactable: page + 1 < pageCount), 100, 34);
                }
                const float amountWidth = 140;
                var header = Ui.Row(w.Content, 30, 8);
                Ui.Size(Ui.Label(header, "商品 / 订单", 16, color: Ui.Dim), -1, 30, 1);
                Ui.Size(Ui.Label(header, "实收金额", 16, TextAnchor.MiddleRight, Ui.Dim), amountWidth, 30);
                int last = entries.Length - 1 - page * pageSize;
                int first = Mathf.Max(0, last - pageSize + 1);
                for (int i = last; i >= first; i--)
                {
                    var entry = entries[i];
                    var row = Ui.Row(w.Content, 33, 8);
                    string description = string.IsNullOrEmpty(entry.Memo) ? entry.Category : entry.Memo;
                    if (entry.Category == FinanceReport.PetBoardingCategory && !string.IsNullOrEmpty(entry.Memo))
                        description = "寄养 · " + description;
                    var item = Ui.Size(Ui.Label(row, description, 17), -1, 33, 1);
                    item.supportRichText = false;
                    Ui.Size(Ui.Label(row, entry.Amount.ToString(), 18, TextAnchor.MiddleRight, Ui.Good), amountWidth, 33);
                }
            });
        }

        private int ShopVisitTotal(OwnedShop shop, bool lossesOnly) => shop.RetailKind == "restaurant"
            ? lossesOnly ? S.RestaurantLossesToday(shop) : S.RestaurantArrivalsToday(shop)
            : lossesOnly ? shop.Sim.TodayLost : shop.Sim.TodayCustomers;

        private void OpenShopVisitDetails(OwnedShop shop, bool lossesOnly)
        {
            var details = shop.RetailKind == "restaurant" ? S.RestaurantVisitsToday(shop, lossesOnly)
                : shop.Sim.TodayVisitDetails(lossesOnly);
            var visits = details.OrderByDescending(v => v.ArrivalMinute).ThenByDescending(v => v.CustomerId).ToArray();
            int total = ShopVisitTotal(shop, lossesOnly);
            string title = lossesOnly ? "今日流失" : "今日进店";
            OpenWindow(title + "明细", 856, 824, w =>
            {
                Line(w.Content, $"{S.Clock.Today} · {title} {total:N0} 人", 21, Ui.Accent);
                if (lossesOnly && visits.Length > 0)
                {
                    LossBreakdown(w.Content, visits);
                }
                if (total > visits.Length)
                    Para(w.Content, $"其中 {total - visits.Length} 人只有人数记录。", 15, Ui.Dim);
                if (visits.Length == 0)
                {
                    Line(w.Content, total > 0 ? "暂无可查看的明细" : lossesOnly ? "今天暂无流失顾客" : "今天暂无顾客进店", 17, Ui.Dim);
                    return;
                }

                var header = Ui.Row(w.Content, 24, 8);
                Ui.Size(Ui.Label(header, "进店时间", 15, color: Ui.Dim), 108, 24);
                Ui.Size(Ui.Label(header, "顾客", 15, color: Ui.Dim), 150, 24);
                Ui.Size(Ui.Label(header, lossesOnly ? "离店原因" : "购买或离店情况", 15, color: Ui.Dim), -1, 24, 1);
                foreach (var visit in visits)
                {
                    var time = new GameTimestamp(visit.ArrivalMinute);
                    var row = Ui.Row(w.Content, 34, 8);
                    string day = time.Date.Equals(S.Clock.Today) ? "" : $"{time.Date.Month}/{time.Date.Day} ";
                    Ui.Size(Ui.Label(row, $"{day}{time.Hour:00}:{time.Minute:00}", 16), 108, 34);
                    string name = S.CityPerson(visit.PersonId)?.Name ?? $"顾客 #{visit.CustomerId}";
                    Ui.Size(Ui.Label(row, name, 16), 150, 34);
                    string result = !string.IsNullOrWhiteSpace(visit.StatusText) ? visit.StatusText : (visit.State switch
                    {
                        CustomerState.Paid => $"已购买 {visit.ProductName} · {Money.FromCents(visit.PaidCents)}",
                        CustomerState.WaitingCheckout => $"排队结账 · {visit.ProductName}",
                        CustomerState.Browsing => "正在选购",
                        _ when visit.Reason == LeaveReason.OrderPlaced => $"已下单 {visit.ProductName} · 待交付",
                        _ when !visit.CountedAsLost && visit.Reason == LeaveReason.NoStock => "商品已过期 · 未成交",
                        _ => $"已离店 · {ShopLossText(visit.Reason)}",
                    });
                    Color ink = visit.State == CustomerState.Paid ? Ui.Good : visit.CountedAsLost ? Ui.Warn : Ui.Dim;
                    if (visit.Reason == LeaveReason.NoStock && !string.IsNullOrEmpty(visit.ProductName)
                        && shop.RetailKind == "computer" && PartCatalog.All.FirstOrDefault(p => p.Name == visit.ProductName) is { } part)
                        result = $"{visit.ProductName} · 现在{StockResponse(shop, part).reason}";
                    FitText(Ui.Size(Ui.Label(row, result, 16, color: ink), -1, 34, 1), 13, 16);
                }
            });
        }

        private static string ShopLossText(LeaveReason reason) => reason switch
        {
            LeaveReason.Impatient => "等候结账超时",
            LeaveReason.MealWaitTimeout => "等餐超时",
            LeaveReason.NoTable => "满座，没等到空桌",
            LeaveReason.MenuUnavailable => "当前无供应菜品",
            LeaveReason.NoCash => "没有可用的付款方式",
            LeaveReason.ShopClosed => "店铺停止营业",
            LeaveReason.NoStock => "没有合适的现货",
            LeaveReason.TooExpensive => "嫌贵，想再比价",
            LeaveReason.OverBudget => "超出顾客预算",
            _ => "未成交",
        };

        private void BuildShopStanding(Transform parent, ShopSimulation shop, bool refreshWithCounter = false)
        {
            var row = Ui.Row(parent, 66, 8);
            Text awareness = StandingCard(row, "知名度", out Text awarenessNote, out GameObject awarenessPresence);
            awareness.name = "ShopStandingLine";
            Text reputation = StandingCard(row, "口碑", out Text reputationNote, out GameObject reputationPresence);
            reputation.name = "ShopReputationLine";
            var promotion = Para(parent, "", 15, Ui.Good);
            promotion.name = "ShopPaidPromotion";
            long shownUntil = -1;
            void Refresh()
            {
                awareness.text = $"{shop.EffectiveShopAwareness:0.0}";
                double trafficBonus = (shop.StandingArrivalMultiplier - 1) * 100;
                awarenessNote.text = GameText.Format("进店客流 {0:+0.#;-0.#;0}%",trafficBonus);
                reputation.text = $"{shop.EffectiveShopReputation:0.0}";
                reputationNote.text = GameText.Format("购买意愿 {0:+0.#;-0.#;0}%",shop.ReputationPurchaseIntentBonus * 100);
                awarenessPresence.SetActive(shop.OwnerOnSite);
                reputationPresence.SetActive(shop.OwnerOnSite);
                long until = shop.PaidPromotionUntil;
                if (shownUntil != until)
                {
                    shownUntil = until;
                    if (until > 0) promotion.text = PaidShopPromotionText(until);
                    promotion.gameObject.SetActive(until > 0);
                }
            }
            awareness.Tip(() => GameText.Format("知名度带来 {0:+0.#;-0.#;0}% 客流。",shop.EffectiveShopAwareness)
                + (shop.OwnerOnSite ? "\n" + GameText.Format("玩家在店时，进店客流再乘 {0:0.##}。",shop.OwnerTrafficMultiplier) : ""));
            reputation.Tip(() => GameText.Format("基础口碑 {0:0.0}。",shop.ShopReputation)
                + (shop.OwnerOnSite ? "\n" + GameText.Format("玩家在店时，本店有效口碑升至 {0:0.0}。",shop.EffectiveShopReputation) : ""));
            Refresh();
            if (refreshWithCounter) _counterRefresh.Add(Refresh);

            Text StandingCard(Transform container, string title, out Text note, out GameObject presence)
            {
                var card = Ui.Size(Ui.Panel(container, "Standing_" + title, Ui.PanelBg2), -1, -1, 1).rectTransform;
                var layout = Ui.VList(card, 0, 0);
                layout.padding = new RectOffset(14, 14, 4, 4);
                var header = Ui.Row(card, 28, 4);
                header.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                Ui.Size(Ui.Label(header, GameText.Translate(title), 15, color: Ui.Dim), 0, 26, 1);
                var badge = Ui.Size(Ui.FlatPanel(header, "OwnerOnSiteBonus", Ui.SuccessSurface,
                    Color.Lerp(Ui.SuccessSurface, Ui.Good, .45f)), 144, 28);
                badge.raycastTarget = false;
                var bonus = Ui.Label(badge.transform, GameText.Format(title == "口碑" ? "在店口碑 +{0:0%}" : "在店客流 +{0:0%}",ShopSimulation.OwnerOnSiteBonus),
                    15, TextAnchor.MiddleCenter, Ui.Good);
                bonus.fontStyle = FontStyle.Bold;
                bonus.rectTransform.Anchor(0, 0, 1, 1, 10, 6, 10, 5);
                presence = badge.gameObject;
                var metrics = Ui.Row(card, 30, 8);
                var value = Ui.Label(metrics, "", 22, color: Ui.Accent);
                value.fontStyle = FontStyle.Bold;
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 17;
                value.resizeTextMaxSize = value.fontSize;
                value.verticalOverflow = VerticalWrapMode.Truncate;
                note = Ui.Size(Ui.Label(metrics, "", 15, color: Ui.Dim), flexWidth: 1);
                note.verticalOverflow = VerticalWrapMode.Truncate;
                return value;
            }
        }

        // ---------- 库存 ----------

        private readonly HashSet<PlacedFurniture> _expandedStockShelves = new HashSet<PlacedFurniture>();

        private void BuildStock()
        {
            BuildRetailLinks(C);
            if (S.DisplayPairHint(S.CurrentShop) is string pair) Para(C, GameText.Translate(pair), 16, Ui.Accent);
            if (S.BranchSupplies().Any()) Ui.Size(Ui.Button(C,GameText.Translate("从其他店调货"),OpenBranchDelivery,17),-1,40);
            if (S.WeekendStockHint(S.CurrentShop) is string weekend) Para(C, GameText.Translate(weekend), 16, Ui.Accent);
            ShopSimulation shop = S.PlayerShop;
            foreach (var setting in shop.WeeklySettings.Where(x => x.fridayTarget > 0))
            {
                var store = S.CurrentShop;
                var row = Ui.Row(C, 36);
                Ui.Size(Ui.Label(row, GameText.Format("{0} · 周五 {1} 件", GameSession.WeeklyProductName(setting.productId), setting.fridayTarget), 15), 0, 36, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("恢复自动估算"), () =>
                {
                    if (S.SaveWeeklyFridayTarget(store, setting.productId, 0, false)) RebuildDock();
                }, 15), 114, 36);
            }
            if(S.RetailKind=="restaurant") BuildRestaurantFridgeStock();
            Line(C, GameText.Translate("货架陈列"), 20).name = "StockShelvesHeading";
            _expandedStockShelves.RemoveWhere(p=>!S.ShopLayout.Contains(p));
            var shelfIdx = S.ShelfIndexes();
            _openingShelfCategoryButtons.Clear();
            _openingShelfList = null;
            bool tutorial = S.OpeningShelfTutorialPaused;
            bool allAssigned = tutorial && shelfIdx.All(i => S.ShelfKindAt(i) != null);
            var parent = (RectTransform)C;
            if (tutorial)
            {
                parent = _openingShelfList = Ui.Rect(C, "OpeningShelfList");
                Ui.VList(parent, C.GetComponent<VerticalLayoutGroup>().spacing, 0);
            }
            if (shelfIdx.Count == 0) Line(C, GameText.Translate("尚未摆放货架。"), 16, Ui.Dim);
            for (int si = 0; si < shelfIdx.Count; si++)
                BuildStockShelf(parent, shop, shelfIdx[si], si + 1,
                    tutorial && (allAssigned || S.ShelfKindAt(shelfIdx[si]) == null));
            for (int i = 0; i < _openingShelfCategoryButtons.Count; i++)
            {
                _openingShelfCategoryButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _openingShelfCategoryButtons[i - 1] : null,
                    selectOnDown = i + 1 < _openingShelfCategoryButtons.Count ? _openingShelfCategoryButtons[i + 1] : null,
                };
            }

            // Stock is shared with the shelf planner. Split its live result from the
            // remainder, instead of displaying all Stock as if everything were on sale.
            var shown=new Dictionary<string,int>();
            var resaleOnShelf = new HashSet<int>();
            foreach(var kind in ShelfKinds.All)
            {
                var fill=shop.ShelfFillOf(kind);
                foreach(var line in fill.Parts)
                    shown["part:"+line.Part.Id]=line.Count;
                foreach(var line in fill.Goods)
                    shown["stockgift:"+line.Key]=line.Value;
                foreach(var offer in fill.Resale) resaleOnShelf.Add(offer.Id);
            }
            if (shop.DisplayPcs.Count>0) Line(C,GameText.Format("展示台整机 · {0} 台",shop.DisplayPcs.Count),16,Ui.Dim);

            Line(C,GameText.Translate("后仓 · 容量不限"),19,Ui.Accent).name="StockWarehouseHeading";
            var warehouse = Ui.Rect(C, "StockWarehouseSection");
            Ui.VList(warehouse, 2, 4);
            if(!S.HasWarehouseHere){Line(warehouse,GameText.Translate("未摆放纸箱。"),16,Ui.Dim);return;}
            int rows=0;
            foreach(var item in CollectBox())
            {
                int count=item.Count-(shown.TryGetValue(item.Key,out int front)?front:0);
                if(count<=0)continue;
                rows++;
                bool byWeight = item.Key == "rice";
                var label = ReadOnlyStock(warehouse,item.Key,GameText.Translate(item.Name),count,"WarehouseItem_"+item.Key,byWeight ? item.Kg : (double?)null);
                if (!byWeight) label.Tip($"每件 {item.Kg/item.Count:0.###} 千克");
            }
            if (S.RetailKind=="secondhand")
                foreach (var item in S.SpecialBusiness(S.CurrentShop.Place.Id).Used.Where(i=>i.Owned&&!i.Sold&&!resaleOnShelf.Contains(i.Id)))
                {
                    rows++;
                    ReadOnlyStock(warehouse,GameSession.UsedItemPortrait(item),UsedItemTitle(item),1);
                }
            if(rows==0)Line(warehouse,GameText.Translate("后仓是空的。"),16,Ui.Dim);
        }

        private void BuildStockShelf(RectTransform parent, ShopSimulation shop, int layoutIndex, int number, bool tutorialTarget)
        {
            var placed = S.ShopLayout[layoutIndex];
            var furniture = FurnitureCatalog.Get(placed.Id);
            var kind = S.ShelfKindAt(layoutIndex);
            var fill = shop.ShelfFillAt(layoutIndex, kind) ?? new ShelfFill(kind, furniture.ShelfKg, furniture.ShelfItems);
            bool expanded = _expandedStockShelves.Contains(placed);
            Color tanEdge = new Color32(193, 163, 120, 255);
            Color cardEdge = tutorialTarget || kind == null ? new Color32(181, 124, 29, 255) : tanEdge;
            var cardImage = Ui.FlatPanel(parent, $"StockShelf_{layoutIndex}", new Color32(248, 236, 218, 255), cardEdge);
            if (tutorialTarget || kind == null) Ui.FlatBorder(cardImage, cardEdge, 1.5f);
            var card = cardImage.rectTransform;
            Ui.VList(card, 4, 8);

            var row = Ui.Row(card, 54, 8);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var identity = Ui.Size(Ui.FlatPanel(row, "ShelfIdentity", new Color32(252, 245, 230, 255), tanEdge), 112, 54);
            string tier = furniture.ShelfKg >= 160 ? "重型" : furniture.ShelfKg > ShelfKinds.CapacityKg ? "加固" : "普通";
            string ink = "#655E52";
            if (kind != null && S.RetailKind == "computer" && S.ShopStaff(S.CurrentShop, EmployeeRole.Buyer).Any())
            {
                var parts = PartCatalog.All.Where(p => ShelfKinds.ForCategory(p.Category).Id == kind.Id).ToArray();
                if (parts.Length > 0)
                {
                    var covered = parts.Where(p => S.BuyerCovers(S.CurrentShop, p)).ToArray();
                    bool partial = parts.Any(p => shop.Stock.CountAll(p) > 0 && !covered.Contains(p));
                    tier = covered.Length == 0 ? "未安排代采" : partial ? "部分代采" : $"代采 {covered.Length} 款";
                    ink = covered.Length == 0 || partial ? "#95451D" : "#356249";
                }
            }
            Ui.Label(identity.transform, $"<b>{GameText.Format("{0}号货架",number)}</b>\n<size=15><color={ink}>{GameText.Translate(tier)}</color></size>", 18, TextAnchor.MiddleCenter)
                .rectTransform.Anchor(0, 0, 1, 1, 12, 8, 12, 6);
            string category = GameText.Translate(kind?.Name ?? "选择摆什么") + " ▼";
            var categoryButton = Ui.Size(Ui.Button(row, category, () => OpenShelfKindChooser(layoutIndex), 17,
                new Color32(248, 196, 95, 255)), 0, 42, 1).Tip(GameText.Translate(kind == null ? "设置陈列品类" : "更换陈列品类"));
            Ui.FlatBorder(categoryButton.image, new Color32(148, 102, 24, 255));
            categoryButton.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
            if (tutorialTarget) _openingShelfCategoryButtons.Add(categoryButton);

            var capacity = Ui.Size(Ui.Rect(row, "ShelfLoad"), 158, 46, 0);
            Ui.VList(capacity, 2, 0);
            string load = GameText.Format("{0:0.##}/{1:0.##} 千克\n{2}/{3} 件",fill.UsedKg,fill.CapacityKg,fill.Total,fill.CapacityItems)
                + (fill.Full ? " · <color=#A42626><b>" + GameText.Translate("已满") + "</b></color>" : "");
            Ui.Size(Ui.Label(capacity, load, 16, TextAnchor.MiddleLeft), -1, 34)
                .name = $"ShelfCapacity_{layoutIndex}";
            float weightLoad = fill.CapacityKg > 0 ? (float)(fill.UsedKg / fill.CapacityKg) : 0f;
            float itemLoad = fill.CapacityItems > 0 ? (float)fill.Total / fill.CapacityItems : 0f;
            Color meterInk = fill.Full ? new Color32(191, 74, 77, 255) : new Color32(132, 158, 93, 255);
            Ui.CapacityBar(capacity, Mathf.Max(weightLoad, itemLoad), meterInk, 158, 8);

            var detailsButton = Ui.Size(Ui.Button(row, expanded ? GameText.Translate("收起") + " ▲" : GameText.Translate("商品") + " ▼", () =>
            {
                if (!_expandedStockShelves.Add(placed)) _expandedStockShelves.Remove(placed);
                RebuildDock();
            }, 16, expanded ? Ui.FlatRow : new Color32(244, 232, 208, 255)), 112, 42);
            Ui.FlatBorder(detailsButton.image, tanEdge);
            detailsButton.name = $"ToggleShelfItems_{layoutIndex}";
            if (!expanded) return;

            var details = Ui.FlatPanel(card, $"ShelfItems_{layoutIndex}", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
            Ui.VList(details, 2, 8);
            foreach (var line in fill.Parts)
                ReadOnlyStock(details, line.Part.Id, line.Part.Name, line.Count,
                    "ShelfPart_" + line.Part.Id);
            foreach (var line in fill.Goods)
                ReadOnlyStock(details, line.Key, Gifts.Get(line.Key).Name, line.Value, "ShelfGoods_" + line.Key);
            foreach (var offer in fill.Resale)
                ReadOnlyStock(details, offer.Portrait ?? "used:" + offer.Product, offer.Name, 1);
            if (fill.Total == 0) Line(details, kind == null ? "先选择陈列品类。" : "这个货架是空的。", 15, Ui.Dim);
        }

        private static Text ReadOnlyStock(Transform parent,string itemKey,string name,int count,string rowName=null,double? totalKg=null)
        {
            var row = Ui.Row(parent,36,6);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            if (rowName!=null) row.name = rowName;
            ItemPortrait(row,itemKey,34);
            var label = Ui.Size(Ui.Label(row,name,16,TextAnchor.MiddleLeft),0,-1,1);
            if (totalKg.HasValue)
                Ui.Size(Ui.Label(row,$"{totalKg.Value:0.##} 千克",16),90).name="StockQuantity";
            else StockCount(row,count);
            return label;
        }

        private static void StockCount(Transform parent,int count)=>Ui.Size(Ui.Label(parent,"×"+count,17,TextAnchor.MiddleLeft),64).name="StockQuantity";

        private void BuildRestaurantFridgeStock()
        {
            var fridge=S.CurrentShop.Fridge;
            Line(C, S.CanOpenFridge ? "冰箱库存 · " + FridgeLoadText(fridge.WeightKg, S.CurrentFridgeLimitKg)
                : "冰箱库存 · 尚未摆放", 19, Ui.Accent).name = "StockFridgeHeading";
            var section=Ui.Rect(C,"StockFridgeSection");Ui.VList(section,4,0);
            var items=CollectStacks(fridge,new Stock(0)).Where(item=>item.Count>0).ToArray();
            foreach(var item in items)
            {
                var row=Ui.Row(section,56,4);row.name="FridgeItem_"+item.Key;
                ItemPortrait(row,item.Key,46);
                Ui.Size(Ui.Label(row,item.Name+"\n<size=15>冰箱 · "+item.Kg.ToString("0.##")+" 千克 · 永久保存</size>",16),-1,-1,1);
                if(item.Key=="rice")Ui.Size(Ui.Label(row,item.Kg.ToString("0.##")+" 千克",16),90).name="StockQuantity";
                else StockCount(row,item.Count);
            }
            if (items.Length == 0 && S.CanOpenFridge) Line(section, "冰箱是空的。", 16, Ui.Dim);
            Ui.Size(Ui.Button(section, GameText.Translate("管理食材"), OpenFridgeWindow, 16, Ui.ButtonBg), -1, 34);
        }

        // ---------- 定价 ----------

        private sealed class PricingRow
        {
            public RectTransform Root;
            public int Count;
            public System.Func<double, double> Refresh;
        }

        private ShopSimulation _pricingShop;
        private System.Action _refreshPricing;

        private void BuildPricing()
        {
            if(S.IsSpecialBusiness(S.CurrentShop))
            {
                BuildSpecialPricing();
                return;
            }
            var shop=S.PlayerShop;
            _pricingShop = shop;
            Line(C,GameText.Format("{0} · 仅列货架上已陈列的商品", GameText.Translate(RetailShopTypes.Name(S.RetailKind))),17,Ui.Accent);
            Line(C,GameText.Translate("可逐件调价，点“确定”生效；未单独定价的商品跟随统一加价。"),15,Ui.Dim);
            var global=Line(C,"",19,Ui.Good);
            global.name="PricingPurchaseIntentSummary";
            global.Tip(GameText.Translate("按陈列件数汇总愿意且买得起的比例。单品估算针对正在考虑这款商品的顾客。"));
            var rows = new Dictionary<string, PricingRow>();
            double draftMarkup = shop.Markup;
            void RefreshAll(double markup)
            {
                draftMarkup = markup;
                double total = rows.Values.Sum(row => row.Refresh(markup));
                long displayedCount = rows.Values.Sum(row => (long)row.Count);
                string label = System.Math.Abs(markup - shop.Markup) > .001 ? "预览购买意愿 {0}" : "参考购买意愿 {0}";
                global.text = displayedCount > 0 ? GameText.Format(label, PurchaseEstimateText(total / displayedCount))
                    : GameText.Translate("购买意愿：暂无商品");
                if (shop.FurniturePurchaseIntentBonus > 0)
                    global.text += " · " + GameText.Format("家具加成 +{0:0.#}%", shop.FurniturePurchaseIntentBonus * 100);
            }
            var editor = Ui.Rect(C, "PricingMarkupEditor");
            Ui.VList(editor, 4, 0);
            var list = Ui.Scroll(C, 380);
            list.name = "PricingProducts";
            var empty = Line(list, GameText.Translate("货架上暂无商品，陈列后可在这里调价。"), 17, Ui.Dim);
            PricingRow CreateRow(string key,string itemId,string name,double kg,System.Func<double, Money> price,System.Func<Money, double> intent,
                System.Action edit,System.Func<bool> own,System.Action follow)
            {
                var view = new PricingRow { Root = Ui.Row(list, 64, 6) };
                view.Root.name="Pricing_"+key;
                ItemPortrait(view.Root,itemId,44);
                var caption = Ui.Size(ProductText(view.Root, "", 16), -1, -1, 1);
                var current=Ui.Size(Ui.Label(view.Root,"",16,TextAnchor.MiddleLeft,Ui.Good),104);
                var editButton=Ui.FitButtonWidth(Ui.Button(view.Root,GameText.Translate("调价"),edit,17,Ui.ButtonBg),40);editButton.name="EditPrice_"+key;
                var followButton=Ui.FitButtonWidth(Ui.Button(view.Root,GameText.Translate("跟随"),()=>{follow();RefreshAll(draftMarkup);},17),40);
                view.Refresh = markup =>
                {
                    caption.text = ProductLabel(name, kg, GameText.Format("已陈列 {0} 件", view.Count));
                    Money shownPrice = price(markup);
                    double chance = intent(shownPrice);
                    current.text = shownPrice + "\n<size=15>" + GameText.Format("购买意愿 {0}", PurchaseEstimateText(chance)) + "</size>";
                    followButton.interactable = own();
                    return view.Count * chance;
                };
                return view;
            }

            void RefreshProducts()
            {
                var fills = ShelfKinds.All.Select(shop.ShelfFillOf).ToArray();
                int index = 0;
                var visible = new HashSet<string>();
                void Show(string key, PricingRow row, int count)
                {
                    visible.Add(key);
                    row.Count = count;
                    if (row.Root.GetSiblingIndex() != index) row.Root.SetSiblingIndex(index);
                    index++;
                }

                foreach (var item in fills.SelectMany(fill => fill.Goods).Where(item => item.Value > 0))
                {
                    string id = item.Key, key = "goods_" + id;
                    if (!rows.TryGetValue(key, out var row))
                    {
                        var product = Gifts.Get(id);
                        rows[key] = row = CreateRow(key, id, product.Name, product.WeightKg, markup => shop.GoodsPriceOf(id, markup),
                            price => shop.GoodsPurchaseEstimateAtPrice(id, price), () => OpenWindow(GameText.Format("调价 · {0}", GameText.Translate(product.Name)), 600, 300, w =>
                            {
                                Ui.Size(ShelfSaleTag(w, w.Content, key, shop.GoodsPriceOf(id).Yuan, shop.GoodsPriceRange(id),
                                    value => shop.GoodsPurchaseEstimateAtPrice(id, value), value => { S.ConfirmGoodsSalePrice(id, value); RefreshAll(draftMarkup); }, retailItem: id), -1, 100);
                            }), () => shop.HasGoodsMarkup(id), () => shop.SetGoodsMarkup(id, null));
                    }
                    Show(key, row, item.Value);
                }
                foreach (var item in fills.SelectMany(fill => fill.Parts).Where(item => item.Count > 0))
                {
                    var part = item.Part;
                    string key = part.Id;
                    if (!rows.TryGetValue(key, out var row))
                    {
                        rows[key] = row = CreateRow(key, part.Id, part.Name, PartUnitKg(part),
                            markup => shop.PriceOf(part, markup), price => shop.PartPurchaseIntentAtPrice(part, price.Yuan),
                            () => OpenWindow(GameText.Format("调价 · {0}", GameText.Translate(part.Name)), 600, 300, w =>
                            {
                                Ui.Size(ShelfSaleTag(w, w.Content, key, shop.PriceOf(part).Yuan, shop.PartPriceRange(part),
                                    value => shop.PartPurchaseIntentAtPrice(part, value), value => { S.ConfirmPartSalePrice(part, value); RefreshAll(draftMarkup); }, retailItem: part.Id), -1, 100);
                            }), () => shop.HasPartMarkup(part), () => shop.SetPartMarkup(part, null));
                    }
                    Show(key, row, item.Count);
                }
                foreach (string key in rows.Keys.Where(key => !visible.Contains(key)).ToArray())
                {
                    var removed = rows[key].Root.gameObject;
                    removed.SetActive(false);
                    Kill.It(removed);
                    rows.Remove(key);
                }
                empty.gameObject.SetActive(rows.Count == 0);
            }

            RefreshProducts();
            var syncEditor = PriceMultiplierEditor(editor, "GlobalMarkupSlider", "统一加价", () => shop.Markup,
                ShopSettings.MinMarkup, ShopSettings.MaxMarkup, .05, S.SetMarkup,
                draftKey: "global:" + S.CurrentShop.Place.Id, onPreview: RefreshAll);
            _refreshPricing = () =>
            {
                RefreshProducts();
                syncEditor();
            };
        }

        // ---------- 经营报表 ----------

        /// <summary>近 14 天每天的营业额（绿）和支出（红）柱状图。</summary>
        public void OpenReportWindow()
        {
            if (_ctrl.InInterior) _ctrl.Interior?.PlayOwnerCounterInteraction(FigureInteraction.Type);
            OpenWeeklyReport(S.CurrentShop?.Rented == true ? S.CurrentShop.Place.Id : null);
        }

        // ---------- 订单 ----------

        private void BuildOrders()
        {
            Ui.Size(WithArt(Ui.Button(C,GameText.Translate("企业订单"),()=>OpenBusinessSection(2),17),UiIcon.Orders),-1,44).name="ShopEnterpriseOrders";
            ShopSimulation shop = S.PlayerShop;
            if (shop.IsGoodsShop) { Line(C, GameText.Translate("这家店经营零售商品，不接电脑装机订单。"), 18, Ui.Dim); return; }
            if (!shop.BuildOrdersUnlocked) Line(C, GameText.Format("第 {0} 天起才有散客装机单。熟人介绍的订单可以提前接。", shop.Settings.BuildOrdersStartDay + 1), 17, Ui.Accent);
            var queues = Ui.Row(C, 70, 7);
            void QueueMeter(string label, int count, int limit, UiIcon icon)
            {
                var tile = Ui.Size(Ui.FlatPanel(queues,"OrderCapacity",Ui.FlatWell),0,70,1).rectTransform;
                Ui.Artwork(tile,icon)?.rectTransform.Anchor(0,.5f,0,.5f,10,-19,-48,-19);
                Ui.Label(tile, label, 17).rectTransform.Anchor(0,.40f,1,1,58,0,8,0);
                var fill = ScaleBar(tile,"Slots",count/(float)limit,count >= limit ? Ui.Warn : Ui.Good);
                ((RectTransform)fill.transform.parent).Anchor(0,0,1,0,58,13,12,-25);
            }
            QueueMeter(GameText.Format("散客 {0}/{1} 单",shop.CustomerBuildOrders,ShopSimulation.CustomerBuildOrderLimit),shop.CustomerBuildOrders,ShopSimulation.CustomerBuildOrderLimit,UiIcon.Walk);
            QueueMeter(GameText.Format("待交付 {0}/{1} 台",shop.Orders.Count,ShopSimulation.BuildOrderLimit),shop.Orders.Count,ShopSimulation.BuildOrderLimit,UiIcon.Assembly);
            Line(C, GameText.Format("散客单 {0} 天内交付 · 自动预留配件，缺件到货即补。",shop.Settings.BuildOrderDueDays), 15, Ui.Dim);
            _buildOrdersSignature = BuildOrdersSignature();
            foreach (BuildOrder order in shop.Orders)
            {
                var card = Ui.FlatPanel(C, "AssemblyOrder_" + order.Id, Ui.FlatWell).rectTransform;
                Ui.VList(card, 4, 8);
                string Deadline() => $"<b>{GameText.Translate(order.ProductName)}</b> · {order.Price} · {LocalizedOrderDeadline(order.DueAt.TotalMinutes)}";
                var head = Ui.Size(Line(card, Deadline(), 17), -1, 28);
                _counterRefresh.Add(() => head.text = Deadline());
                OrderActions(card, order, RebuildDock, () => OpenBuildMinigame(order));
            }
            if (shop.Orders.Count == 0)
            {
                var empty = Ui.Row(C, 96, 12);
                ItemPortrait(empty,"computer",86);
                Ui.Size(Ui.Label(empty, GameText.Translate("暂无待装整机") + "\n" + GameText.Translate("顾客下单后，在这里备件和装机。"), 17,
                    TextAnchor.MiddleLeft, Ui.Dim),0,92,1);
            }
        }

        // ---------- 升级 ----------

        private static string PaymentText(PaymentMethods m)
        {
            if ((m & PaymentMethods.SelfCheckout) != 0) return GameText.Translate("自助结账，自动收款");
            if ((m & PaymentMethods.QrCode) != 0) return GameText.Translate("现金 + 收款码");
            return GameText.Translate("只收现金");
        }

        private void BuildUpgrades()
        {
            Para(C, "店里还能添的设备。这里只是清单，要去对应的店里买，买了当天装好，搬店也跟着走。", 16, Ui.Dim);
            Para(C, $"现在是{GameSession.SizeName(S.PlayerShop.Size)}，周租 {S.CurrentShopRent}。想保留库存的话，可以先叫货车搬走。退租时会清空留下的货物和装修。", 15, Ui.Accent);
            if (S.CurrentShop.Rented)
            {
                OwnedShop shop = S.CurrentShop;
                string why = S.CloseShopBlocker(shop);
                var close = Ui.Button(C, shop.OwnsProperty?"结束这家店的自营…":$"退租这家店（押金 {shop.Lease.Deposit} 不退）…", () => ConfirmCloseShop(shop), 16, Ui.ButtonDanger);
                close.name = "CloseShop";
                Ui.Size(close, -1, 40);
                if(why!=null)Line(C,"退租前需处理："+why,15,Ui.Dim);
            }
            RectTransform list = Ui.Scroll(C, 400);
            foreach (ShopUpgradeDef u in ShopUpgrades.All.Where(x => x.Offered))
            {
                bool owned = S.HasUpgrade(u.Id);
                string blocker = owned ? null : S.UpgradeBlocker(u);
                string status = owned ? "<color=#386047>已装好</color>"
                    : $"{u.Price}　去<color=#80551F>{u.SoldAtName}</color>买" + (blocker != null && blocker != "钱不够" ? $"　<color=#9C4634>{blocker}</color>" : "");
                Para(list, $"<b>{u.Name}</b>　{status}\n<size=15>{u.Description}</size>", 17);
            }
            Para(list, "智能手机、收款码、自助结账、监控在街上的手机店；招牌灯箱、空调和更大更结实的货架在宜居家具城。自助结账一年目标达标也会赠送。", 14, Ui.Dim);
        }

        // ---------- 招人 ----------

        private string _staffStructure;
        private readonly List<System.Action> _staffRefresh = new List<System.Action>();

        private string StaffStructure(EmployeeAssignment[] roster)
        {
            var shop = S.CurrentShop;
            return $"{shop.Place.Id}|{shop.RetailKind}|{S.ShopStaffLimit}:{S.StaffCommitted(shop)}|{S.NextCandidateArrivalText}|{S.RecruitmentInterviewPlace?.Id}|"
                + $"{S.OpeningBuyerPlanReady(shop)}|{S.OpeningStaffStep}|"
                + string.Join(",", S.Candidates.Select(c => c.Id)) + "|"
                + string.Join(";", roster.Select(r =>
                    $"{r.Person.Id}:{r.Role}:{r.Shop?.Place.Id}:"
                    + (r.Shop == shop && r.Role == EmployeeRole.Buyer && BuyerNeedsPurchasePlan(r.Person))));
        }

        private void BuildStaff()
        {
            var shop = S.CurrentShop;
            var roster = S.EmployeesForShop(shop);
            _staffStructure = StaffStructure(roster);
            _openingStaffCandidates = null;
            _openingStaffFirstApplicant = null;
            _openingStaffRecruitmentNotice = null;
            _openingStaffPurchaseButton = null;
            BuildOpeningStaffChecklist(shop, roster);
            var heading = StaffSectionHeading(C, "本店员工", 94);
            Ui.Size(Ui.Label(heading, GameText.Format("{0} · 已用 {1} / {2} 个名额",GameText.Translate(GameSession.SizeName(S.PlayerShop.Size)),S.StaffCommitted(shop),S.ShopStaffLimit),
                15, TextAnchor.MiddleRight, Ui.ChromeDim), 0, 36, 1).name = "RecruitmentShopCapacity";
            void AddScheduleButton(Transform row) => Ui.Size(Ui.Button(row, GameText.Translate("管理岗位与排班"),
                () => OpenManagementShopEmployees(shop), 17), 194, 38);
            if (roster.Length == 0)
            {
                var empty = Ui.Row(C, 40, 8);
                Ui.Size(Ui.Label(empty, GameText.Translate("本店还没有员工。"), 17, color: Ui.Dim), 0, 36, 1);
                AddScheduleButton(empty);
            }
            else AddScheduleButton(heading);

            if (S.CanTradeOnStreet(shop) && roster.Any(e => e.Role is EmployeeRole.Salesperson or EmployeeRole.Buyer))
                Ui.Size(Ui.Button(C, S.PitchFor(shop)?.Delegate == true ? "促销与进货  ·  正在委托" : "交给店员促销、淘货",
                    () => OpenPromotionStaff(shop, null), 17, Ui.ButtonSecondary), -1, 38);

            if (roster.Any(assignment => assignment.Shop == shop && assignment.Role == EmployeeRole.Salesperson))
            {
                var salesBonus = Para(C, "", 16, Ui.Good);
                salesBonus.name = "ShopStaffSalesBonus";
                void RefreshSalesBonus()
                {
                    string text = GameText.Format("在岗销售合计 · 购买意愿 +{0:0.#}%（上限 +{1:0.#}%）",
                        shop.Sim.SalesPurchaseIntentBonus * 100, ShopSimulation.MaxSalesPurchaseIntentBonus * 100);
                    if (salesBonus.text != text) salesBonus.text = text;
                }
                RefreshSalesBonus();
                _staffRefresh.Add(RefreshSalesBonus);
            }

            var staffList = Ui.Rect(C, "ShopStaffList");
            Ui.VList(staffList, 10, 0).padding = new RectOffset(0, 0, 4, 4);
            foreach (var assignment in roster)
            {
                var worker = assignment.Person;
                string personId = S.PersonIdOf(worker);
                bool isShopBuyer = assignment.Shop == S.CurrentShop && assignment.Role == EmployeeRole.Buyer;
                bool needsPlan = isShopBuyer && BuyerNeedsPurchasePlan(worker);
                var row = Ui.Row(staffList, -1, 10);
                row.name = "ShopEmployee_" + worker.Id;
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                PortraitThumb(row, personId, 46, () => OpenPersonDialogue(personId));
                var card = Ui.Size(Ui.Button(row, "", () => OpenPersonDialogue(personId), 17, Ui.ButtonBg), 0, -1, 1);
                card.name = "ShopEmployeeChat_" + worker.Id;
                Ui.FlatBorder(card.image, Ui.FlatCardEdge, 1);
                var cardLayout = Ui.VList((RectTransform)card.transform, 0, 0);
                cardLayout.padding = new RectOffset(12, needsPlan ? 24 : 12, 7, 7);
                var label = card.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                void RefreshEmployeeCard()
                {
                    var companyTransfer = S.PendingCompanyPostOf(worker.Id);
                    bool companyIncoming = companyTransfer?.StoreId == shop.Place.Id;
                    bool incoming = assignment.Shop != shop && worker.TransferShopId == shop.Place.Id;
                    var role = companyIncoming ? companyTransfer.StoreRole : incoming ? S.PlannedEmployeeRole(assignment) : assignment.Role;
                    string roleName = GameText.Translate(EmployeeRoleLabel(role, shop));
                    string state = companyIncoming ? GameText.Translate("下个班次调入") : incoming ? GameText.Format("明日调入 · 当前{0}",
                        assignment.Shop == null ? GameText.Translate("待安排") : S.ShopTitle(assignment.Shop,GameText.Render))
                        : ShopEmployeeWorkText(assignment);
                    if (needsPlan)
                    {
                        var plan = worker.PurchasePlan;
                        bool paused = plan?.InventoryThreshold == true || (plan?.Items?.Length ?? 0) > 0;
                        string reminder = GameText.Translate(paused ? "采购已暂停" : "未安排进货");
                        state += $" · <b><color=#{ColorUtility.ToHtmlStringRGB(Ui.FlatDown)}>{reminder}</color></b>";
                    }
                    var nextShop = S.ShopAt(worker.TransferShopId);
                    string next = nextShop != null && !incoming ? " · " + GameText.Format("明日调往：{0}",S.ShopTitle(nextShop,GameText.Render)) : "";
                    string shift = GameText.Format("班次 {0}—{1} · 日薪 {2}",Ui.Hm(worker.ShiftStart),Ui.Hm(worker.ShiftEnd),worker.DailyWage);
                    string effect = assignment.Shop == shop && assignment.Role != EmployeeRole.Unassigned && !companyIncoming
                        ? "\n" + EmployeeRoleEffect(worker, assignment.Role, shop) : "";
                    if (isShopBuyer && S.RetailKind == "computer" && worker.PurchasePlan is { Daily: true, InventoryThreshold: true })
                        effect = "\n" + S.BuyerCoverageText(shop, worker.Id);
                    string text = $"<b>{GameText.Translate(worker.Name)}</b> · {roleName}\n<size=15>{state}{effect}\n{shift}{next}</size>";
                    if (label.text != text) label.text = text;
                }
                RefreshEmployeeCard();
                _staffRefresh.Add(RefreshEmployeeCard);
                if (needsPlan)
                    AddStaffAlertDot(card.transform, "PurchaseAlertDot").AddComponent<LayoutElement>().ignoreLayout = true;
                if (isShopBuyer)
                {
                    var purchase = Ui.Size(Ui.Button(row, GameText.Translate("安排进货"), () => OpenEmployeePurchase(worker.Id), 15,
                        needsPlan ? Ui.ButtonHot : Ui.ButtonBg), 96, 36);
                    if (_openingStaffPurchaseButton == null) _openingStaffPurchaseButton = purchase;
                }
            }
            if (roster.Length == 0) staffList.gameObject.SetActive(false);

            bool guidedHire = S.OpeningStaffStep == OpeningStaffLesson.Hire;
            var recruitment = Ui.Panel(C, guidedHire ? "OpeningStaffCandidates" : "ShopRecruitment", Ui.PanelBg2).rectTransform;
            Ui.VList(recruitment, 4, 8);
            if (S.RecruitmentNeedsAttentionHere) recruitment.SetAsFirstSibling();
            if (guidedHire) _openingStaffCandidates = recruitment;
            BuildRecruitment(recruitment, guidedHire);
        }

        private static RectTransform StaffSectionHeading(Transform parent, string title, float titleWidth)
        {
            var band = Ui.Size(Ui.Panel(parent, "SectionBand", Ui.Chrome), -1, 44);
            var row = Ui.Row(band.transform, 36, 8).Anchor(0, 0, 1, 1, 12, 4, 8, 4);
            Ui.Size(Ui.Label(row, $"<b>{GameText.Translate(title)}</b>", 19), titleWidth, 36);
            return row;
        }

        private void BuildRecruitment(Transform parent, bool guided)
        {
            var shop = S.CurrentShop;
            var missingRoles = S.MissingOpeningStaffRoles(shop).ToArray();
            var candidates = S.Candidates.Where(S.CandidateAvailable).ToArray();
            var interview = S.RecruitmentInterviewPlace;
            var heading = StaffSectionHeading(parent, "招聘", 56);
            string status;
            if (candidates.Length > 0)
            {
                int leaveMinute = (int)(candidates.Min(candidate => candidate.CandidateLeavesAt) % GameClock.MinutesPerDay);
                status = GameText.Format("今日应聘者 {0} 位 · {1} 离开",candidates.Length,Ui.Hm(leaveMinute));
            }
            else if (S.RecruitmentNoticePosted) status = GameText.Format("已贴告示 · {0} 到店",GameText.Dialogue(S.NextCandidateArrivalText));
            else status = GameText.Format("{0} 位 · 次日 {1} 到店",GameSession.CandidatesPerNotice,Ui.Hm(GameSession.CandidateMinute));
            Ui.Size(Ui.Label(heading, status, 15, TextAnchor.MiddleRight, Ui.ChromeDim), 0, 36, 1).name = "ShopRecruitmentStatus";
            if (!guided && !S.RecruitmentNoticePosted && (candidates.Length == 0 || interview == null))
            {
                _openingStaffRecruitmentNotice = BuildRecruitmentNotice(heading, RebuildDock);
                Ui.Size(_openingStaffRecruitmentNotice, 226, 36).Tip(S.RecruitmentHoursText);
            }
            if (candidates.Length == 0) return;
            if (!S.AtRecruitmentInterview && interview != null)
            {
                Line(parent, GameText.Format("应聘者在{0}等候",GameText.Translate(interview.Name)), 16, Ui.Dim);
                return;
            }
            long candidatesLeaveAt = candidates.Max(candidate => candidate.CandidateLeavesAt);
            if (candidatesLeaveAt > _seenRecruitmentLeaveAt)
            {
                _seenRecruitmentLeaveAt = candidatesLeaveAt;
                RefreshStaffAlert();
            }
            if (S.RecruitmentNoticePosted) Line(parent,GameText.Format("下一批 {0} 到店",GameText.Dialogue(S.NextCandidateArrivalText)), 15, Ui.Dim);

            Button previous = null;
            var candidateList = Ui.Rect(parent, "ShopCandidates");
            Ui.VList(candidateList, 4, 0);
            foreach (var candidate in candidates)
            {
                string personId = S.PersonIdOf(candidate);
                // Compare the same vacancy for every applicant. Exact attributes stay in the interview.
                var vacancy = missingRoles.Length > 0 ? missingRoles[0] :
                    shop.RetailKind == "restaurant" ? EmployeeRole.Chef : EmployeeRole.Buyer;
                string abilities = vacancy switch
                {
                    EmployeeRole.Waiter => $"服务 {GameSession.RestaurantEmployeeOperationMinutes(candidate, vacancy)} 分钟/步 · 小费率 {GameSession.WaiterTipChance(GameSession.EmployeeCharm(candidate)):0.#%}",
                    EmployeeRole.Chef => $"厨房 {GameSession.RestaurantEmployeeOperationMinutes(candidate, vacancy)} 分钟/步 · 动手 {candidate.Dexterity}",
                    EmployeeRole.Cashier => $"收银 {ShopSimulation.EmployeeCheckoutCycleMinutes} 分钟/单 · 进货省 {GameSession.EmployeePurchaseDiscount(candidate):0.#%}",
                    EmployeeRole.Buyer => $"进货省 {GameSession.EmployeePurchaseDiscount(candidate):0.#%} · 体能 {candidate.Stamina}",
                    _ => EmployeeRoleEffect(candidate, vacancy, shop)
                };
                System.Action talk = () => OpenPersonDialogue(personId);
                var card = Ui.Size(Ui.FlatPanel(candidateList, "ShopApplicant_" + candidate.Id, Ui.FlatWell, Ui.FlatWellEdge), -1, 54);
                card.raycastTarget = false;
                var row = Ui.Row(card.transform, 50, 6).Anchor(0, 0, 1, 1, 6, 2, 6, 2);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                PortraitThumb(row, personId, 42, guided ? null : talk);
                string detailInk = ColorUtility.ToHtmlStringRGB(Ui.Dim);
                var applicantInfo = Ui.Size(Ui.Label(row, $"<b>{candidate.Name} · 日薪 {candidate.DailyWage}</b>\n<size=15><color=#{detailInk}>{abilities}</color></size>", 17),
                    0, 48, 1);
                FitText(applicantInfo,14,17);
                bool available = !guided || missingRoles.Any(role => S.RecruitAssignmentBlocker(candidate.Id, shop.Place.Id, role) == null);
                var hire = Ui.Size(Ui.Button(row, "聘用并安排工作", () => OpenRecruitWork(candidate, guided),
                    17, Ui.ButtonHot, available), 158, 38);
                hire.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Size(Ui.Button(row, GameText.Translate("交谈"), talk, 16, Ui.ButtonBg, !guided), 62, 38);
                if (!guided || !available) continue;
                if (_openingStaffFirstApplicant == null) _openingStaffFirstApplicant = hire;
                hire.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = previous };
                if (previous != null)
                {
                    var navigation = previous.navigation;
                    navigation.selectOnDown = hire;
                    previous.navigation = navigation;
                }
                previous = hire;
            }
        }

        private Button BuildRecruitmentNotice(Transform parent, System.Action refresh)
        {
            var button = Ui.Size(Ui.Button(parent, "", () =>
            {
                if (S.PostRecruitmentNotice()) refresh();
            }, 17, Ui.ButtonHot), -1, 44);
            button.name = "PostRecruitmentNotice";
            var label = button.GetComponentInChildren<Text>();
            void RefreshNoticeButton()
            {
                label.text = S.RecruitmentNoticePosted ? GameText.Format("招聘告示已贴 · {0} 到店",GameText.Dialogue(S.NextCandidateArrivalText))
                    : S.CanAffordRecruitmentNotice(S.CurrentShop) ? GameText.Format("贴招聘告示（{0}）",GameSession.RecruitmentNoticeFee)
                    : GameText.Format("现金不足 · 贴告示需 {0}",GameSession.RecruitmentNoticeFee);
                button.interactable = S.CanPostRecruitmentNotice;
            }
            RefreshNoticeButton();
            _staffRefresh.Add(RefreshNoticeButton);
            return button;
        }

        private void BuildOpeningStaffChecklist(OwnedShop shop, EmployeeAssignment[] roster)
        {
            var panel = Ui.Panel(C, "OpeningStaffChecklist", Ui.PanelBg2).rectTransform;
            Ui.VList(panel, 4, 6);
            var staffing = S.OpeningStaffStep;
            bool guidingRoles = staffing == OpeningStaffLesson.Roles;
            var heading = Ui.Row(panel, -1, 8);
            Ui.Size(Ui.Label(heading, GameText.Translate("开店分工"), 19, color: Ui.Accent), 146, 36);
            var help = Ui.Size(Ui.Button(heading, "?", () => OpenShopStaffRoles(shop), 17,
                guidingRoles ? Ui.PendingSurface : Ui.ButtonBg), 40, 32);
            help.name = "ShopStaffRolesHelp";
            help.image.sprite = CircleSprite();
            help.image.type = Image.Type.Simple;
            Ui.FlatBorder(help.image, guidingRoles ? Ui.SelectionEdge : Ui.FlatButtonEdge, guidingRoles ? 2 : 1);
            if (!guidingRoles) help.Tip("查看本店岗位");
            _openingStaffRolesHelpButton = help;

            var assignedRoles = roster.Where(assignment => assignment.Shop == shop && assignment.Role != EmployeeRole.Unassigned)
                .Select(assignment => assignment.Role).Distinct().ToArray();
            if (assignedRoles.Length > 0)
            {
                string roles = string.Join(" · ", assignedRoles.Select(role => GameText.Translate(S.OpeningStaffRoleName(shop, role))
                    + (role == EmployeeRole.Buyer && !S.OpeningBuyerPlanReady(shop) ? " " + Ui.Emphasize(GameText.Translate("待设采购"), Ui.Warn) : "")));
                Ui.Size(Ui.Label(heading, roles, 15, color: Ui.Accent), 0, -1, 1);
            }
            if (!guidingRoles && staffing != OpeningStaffLesson.Hire && S.OpeningStaffNextStep(shop) is string next)
                Para(panel, GameText.Dialogue(next), 15, Ui.Accent);
        }

        private void OpenShopStaffRoles(OwnedShop shop)
        {
            OpenWindow("本店岗位", 820, 370, w =>
            {
                Line(w.Content, S.ShopTitle(shop), 22, Ui.Accent);
                foreach (var (role, required) in S.OpeningStaffOverviewRoles(shop))
                {
                    var row = Ui.Row(w.Content, 34, 8);
                    string name = GameText.Translate(S.OpeningStaffRoleName(shop, role));
                    string status = GameText.Translate(required ? "必须" : "可选");
                    string title = GameText.Format("{0}（{1}）", name, required ? Ui.Emphasize(status, Ui.Warn) : status);
                    var label = Ui.Size(Ui.Label(row, title, 18), 176);
                    label.fontStyle = FontStyle.Bold;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 13;
                    label.resizeTextMaxSize = 18;
                    Ui.Size(Ui.Label(row, S.OpeningStaffRoleDuty(shop, role), 18, color: Ui.Dim), 0, -1, 1);
                }
            }, fitContent: true);
            if (S.CurrentShop == shop && S.FinishOpeningStaffRoles()) RebuildDock();
        }

        private string ShopEmployeeWorkText(EmployeeAssignment row)
        {
            if(row.Role==EmployeeRole.Unassigned||!S.CityEmployeeAvailable(row.Person,row.Shop))return GameText.Translate(S.EmployeeStatus(row));
            switch(row.Role)
            {
                case EmployeeRole.Cashier:
                    int waiting=row.Shop.Sim.Queue.Count;
                    return waiting>0?GameText.Format("在岗 · 接待结账（{0} 人排队）",waiting):GameText.Translate("在岗 · 收银值守，等待顾客");
                case EmployeeRole.Assembler:return !row.Shop.AutoBuild?GameText.Translate("在岗 · 自动装机未开启")
                    : row.Shop.Sim.Orders.Count>0?GameText.Format("在岗 · 装机值守（店内 {0} 单待处理）",row.Shop.Sim.Orders.Count)
                    : GameText.Translate("在岗 · 等待装机订单");
                case EmployeeRole.Salesperson:return GameText.Translate("在岗 · 导购与销售接待");
                case EmployeeRole.Buyer:
                    var trip=S.EmployeePurchaseTrips.FirstOrDefault(t=>t.EmployeeId==row.Person.Id);
                    return trip != null ? GameText.Translate(S.EmployeePurchaseTripStatus(trip))
                        : row.Person.PurchasePlan is { Daily: true } plan ? GameText.Format("在店待命 · {0}采购",GameText.Translate(plan.FrequencyText)) : GameText.Translate("在店待命");
                default:return GameText.Translate(S.EmployeeStatus(row));
            }
        }
    }
}
