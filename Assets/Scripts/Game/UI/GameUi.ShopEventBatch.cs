using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenShopEventTasks() => OpenWindow("经营待办", 850, 700, BuildShopEventTasks);

        private void OpenShopMembershipRecords(OwnedShop shop) => OpenWindow("会员积分", 760, 540, w =>
        {
            Line(w.Content, S.ShopTitle(shop, GameText.Render), 23, Ui.Accent);
            BuildMemberBalances(w.Content, shop);
            Line(w.Content, GameText.Translate("近 7 天兑换记录"), 20, Ui.Accent);
            var redemptions = S.RecentMemberRedemptions(shop);
            if (redemptions.Length == 0) Line(w.Content, GameText.Translate("近 7 天没有抵扣。"), 17, Ui.Dim);
            foreach (var receipt in redemptions)
                Line(w.Content, GameText.Format("{0} · {1} · 积分抵 {2} · 实收 {3}",
                    GameText.Render(null, $"{new GameDate(receipt.Day)}"), MemberName(receipt.PersonId),
                    Money.FromCents(receipt.MemberDiscountCents), Money.FromCents(receipt.PaidCents)), 17);
        });

        private string MemberName(string id) => GameText.Translate(S.CityPerson(id)?.Name ?? id);

        private void BuildMemberBalances(UnityEngine.Transform parent, OwnedShop shop)
        {
            Line(parent, GameText.Format("实付满 {0} 积 1 分 · {1} 分抵 {2} · 单笔满 {3} 可用",
                GameSession.MemberPointSpend, GameSession.MemberRewardPoints, GameSession.MemberReward, GameSession.MemberMinimumOrder), 17);
            var members = S.EventMembersFor(shop);
            if (members.Length == 0) Line(parent, GameText.Translate("暂无会员记录。"), 17, Ui.Dim);
            foreach (var member in members.OrderByDescending(member => member.Points))
                Line(parent, GameText.Format("{0} · {1} 会员积分", MemberName(member.PersonId), member.Points), 17);
        }
        private void OpenTrackedShopEventTask(string id)
        {
            if (S.PendingComplaint(id) is { Status: "待回应" }) OpenComplaintFeedback(id);
            else OpenWindow("经营待办", 700, 470, w =>
            {
                var task = S.ShopEventTasks.FirstOrDefault(entry => entry.Id == id);
                if (task != null) BuildShopEventTask(w, task);
            }, fitContent: true);
        }

        private void CheckCustomerEventFeedback()
        {
            if (AnyModalOpen || S.IsGameOver || S.IsWorking || S.Racing || S.CityActivityExclusive || S.Trip != null
                || S.PendingEvent != null || S.OpeningAgencyGuidePending || OpeningMealRestricted || _ctrl.Placing || _ctrl.PetFocusActive)
                return;
            var feedback = S.TakeCustomerFeedback();
            if (!string.IsNullOrEmpty(feedback?.AuditTaskId)) OpenAuditSettlement(feedback.AuditTaskId);
            else if (!string.IsNullOrEmpty(feedback?.ComplaintTaskId)) OpenComplaintFeedback(feedback.ComplaintTaskId);
            else if (feedback?.Title is "顾客反馈" or GameSession.ComplaintResultTitle) OpenComplaintResult(S.CustomerFeedbackCopy(feedback,GameText.Render));
            else if (feedback != null) Popup(feedback.Title, S.CustomerFeedbackCopy(feedback,GameText.Render));
        }

        private void OpenAuditSettlement(string id)
        {
            var task = S.CompletedShopEventTasks.FirstOrDefault(entry => entry.Id == id && entry.Kind == "audit");
            if (task == null) return;
            OpenWindow("盘点结算", 720, 490, w =>
            {
                var shop = S.ShopAt(task.ShopId);
                if (shop != null) Line(w.Content, S.ShopTitle(shop, GameText.Render), 18, Ui.Dim);
                bool resolved = task.AuditReportReady;
                Line(w.Content, GameText.Translate(resolved ? "已查清这批库存" : "本次未查清"), 22, resolved ? Ui.Good : Ui.Warn);
                Line(w.Content, AuditInsightText(task), 20, task.AuditInsightGain > 0 ? Ui.Good : Ui.Dim);
                Para(w.Content, AuditReport(task), 18);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("知道了"), w.Close, 19, Ui.ButtonHot), -1, 44);
            }, fitContent: true);
        }

        private void OpenComplaintResult(string result)
        {
            OpenWindow(GameSession.ComplaintResultTitle, 800, 680, w =>
            {
                w.DialogIllustration = BuildEventCg(w.Content, new EventCgFrame("event_complaint_closure"), 312);
                Para(w.Content, Ui.EmphasizeReading(GameText.Dialogue(result)), 19);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("知道了"), w.Close, 19, Ui.ButtonHot), -1, 44);
            }, fitContent: true);
        }

        private void OpenComplaintFeedback(string id, Window tasksWindow = null)
        {
            var current = S.PendingComplaint(id);
            if (current == null) return;
            string title = current.ComplaintInvestigated ? "顾客反馈 · 核实结果" : "顾客反馈";
            OpenWindow(title, 880, 760, w =>
            {
                var task = S.PendingComplaint(id);
                if (task == null)
                {
                    Para(w.Content, GameText.Translate("这条反馈已经处理。"), 19);
                    return;
                }
                w.DialogIllustration = BuildEventCg(w.Content, S.ComplaintFeedbackFrame(task), 280);
                Para(w.Content, Ui.EmphasizeReading(S.ComplaintFeedbackCopy(task,GameText.Render)), 19);
                foreach (var choice in S.ComplaintChoices(id))
                {
                    var option = choice;
                    bool enabled = option.Enabled?.Invoke(S) != false;
                    string caption = GameText.Render(option.Text,option.TextTemplate);
                    Ui.Size(Ui.Button(w.Content, caption, () =>
                    {
                        string result = option.Apply(S);
                        if (S.IsComplaintVerificationPending(id))
                        {
                            w.Close();
                            tasksWindow?.Close();
                            Toast(result);
                        }
                        else if (S.PendingComplaint(id) != null)
                        {
                            if (result != task.Message) Toast(result);
                            w.Rebuild();
                        }
                        else
                        {
                            w.Close();
                            tasksWindow?.Rebuild();
                            OpenComplaintResult(result);
                        }
                    }, 18, Ui.ButtonBg, enabled), -1, caption.Contains('\n') ? 66 : 44)
                        .Tip(enabled ? null : GameText.Render(option.DisabledReason,option.DisabledReasonTemplate));
                }
            }, fitContent: true);
        }

        private bool HasShopEventFollowUps() => S.ShopEventTasks.Length > 0
            || S.ScratchTicket != null
            || S.HospitalPolicyUntil > 0 || S.PrivateInvestments.Length > 0
            || S.EventBills.Any(bill => bill.CreditCents > 0 || S.EventBillRefundDue(bill.Id) > 0)
            || S.EventCoupon != null || S.EventFlashSales.Length > 0 || S.Flags.Contains("event-idle-sale")
            || S.MyShops.Any(shop => S.HasEventMembership(shop)
                || S.Flags.Contains("shop-event:aircon:" + shop.Place.Id));

        private void BuildScheduledEventFollowUps(Window w)
        {
            if (HasShopEventFollowUps())
            {
                Line(w.Content, GameText.Translate("经营待办"), 20, Ui.Accent);
                BuildShopEventTasks(w);
            }
        }

        private void BuildShopEventTasks(Window w)
        {
            BuildMoneyEventTasks(w);
            if (S.MyShops.Any(s => S.HasEventMembership(s)) || S.EventCoupon != null || S.EventFlashSales.Length > 0 || S.AtBank)
                Line(w.Content, GameText.Translate("会员与采购优惠"), 20, Ui.Accent);
            foreach (var shop in S.MyShops.Where(s => S.HasEventMembership(s)))
            {
                Line(w.Content, S.ShopTitle(shop, GameText.Render), 18, Ui.Accent);
                BuildMemberBalances(w.Content, shop);
        }
        var coupon = S.EventCoupon;
        if (coupon != null) Line(w.Content, GameText.Format("采购券：满{0}减{1} · {2}", Money.FromYuan(5000), Money.FromYuan(500),
            coupon.Used ? GameText.Translate("已使用") : S.Clock.Now.TotalMinutes >= coupon.Until ? GameText.Translate("已过期")
            : GameText.Render(null, $"有效至 {new GameTimestamp(coupon.Until)}")), 17);
        if (S.AtBank)
        {
            var row = Ui.Row(w.Content, 38, 8);
            Ui.Size(Ui.Label(row, GameText.Format("存款 {0} · 待还借款 {1}", S.BankDeposit, S.AppLoanDebt), 17), -1, 38, 1);
            Ui.Size(Ui.Button(row, GameText.Translate("柜台业务"), () => OpenBank(S.CurrentPlace), 17), 110, 38);
        }
        foreach (var sale in S.EventFlashSales)
        {
            string shopName = S.ShopAt(sale.ShopId) is OwnedShop shop ? S.ShopTitle(shop, GameText.Render) : sale.ShopId;
            string productName = PartCatalog.Exists(sale.ProductId) ? PartCatalog.Get(sale.ProductId).Name
                : PCShopSell.Core.Home.Gifts.Get(sale.ProductId)?.Name ?? sale.ProductId;
            string until = EventQuestTime(sale.Until);
            Para(w.Content, sale.UnlimitedSales
                ? GameText.Format("{0} · {1}九折 · 至 {2}", shopName, GameText.Translate(productName), until)
                : GameText.Format("{0} · {1}九折 · 余 {2} 笔 · 至 {3}", shopName, GameText.Translate(productName), sale.Remaining, until), 17);
        }
        foreach (var entry in S.ShopEventTasks)
            BuildShopEventTask(w, entry);
        foreach (var shop in S.MyShops.Where(shop => S.Flags.Contains("shop-event:aircon:" + shop.Place.Id)))
        {
            var target = shop;
            Line(w.Content, GameText.Format("为{0}选购空调", S.ShopTitle(shop, GameText.Render)), 20, Ui.Accent);
            var price = S.OnlinePrice(ParcelKind.Furniture, FurnitureCatalog.AirConditioner);
            Ui.Size(Ui.Button(w.Content, GameText.Format("家具采购 · 空调 {0}", price), () => { _onlineTab = 1; OpenOnlinePanel(target); }, 18), -1, 44);
        }
        if (!HasShopEventFollowUps()) Line(w.Content, GameText.Translate("暂时没有待处理事件。"), 18, Ui.Dim);
        }

        private void BuildShopEventTask(Window w, ShopEventTask t)
        {
            var place = S.City.HasPlace(t.ShopId) ? S.City.GetPlace(t.ShopId) : null;
            var targetShop = S.ShopAt(t.ShopId);
            if (t.Kind == GameSession.PaidPromotionTaskKind)
            {
                if (targetShop?.Sim.PaidPromotionUntil == t.At)
                {
                    Line(w.Content, S.ShopTitle(targetShop, GameText.Render), 20, Ui.Accent);
                    Para(w.Content, PaidShopPromotionText(t.At), 18);
                }
                return;
            }
            string title = t.Kind switch { "sample" => "试用样品", "claim" => "物流赔付", "design" => "设计师布置", "self-display" => "自己调整陈列", "audit" => "库存盘点", "evening" => "晚间宣传", "bank" => "银行柜台", "subsidy" => "经营补贴", "subsidy-donation" => "自愿捐赠", "return-customer" => "老顾客到访", _ => "顾客反馈" };
            string placeTitle = targetShop != null ? S.ShopTitle(targetShop, GameText.Render)
                : place != null ? LocalizedPlaceTitle(place.Id) : GameText.Translate("原门店");
            string heading = GameText.Translate(title) + " · " + placeTitle;
            if (t.Kind == "audit" && place != null)
                Para(w.Content, GameText.Format("{0}（{1}）", heading, GameText.Translate(S.City.StreetName(place.StreetId))),
                    20, Ui.Accent).fontStyle = UnityEngine.FontStyle.Bold;
            else Line(w.Content, heading, 20, Ui.Accent);
            if (t.AuditDelegated)
            {
                Para(w.Content, GameText.Format("服务费已付 {0}。预计 {1} 出报告。",
                    Money.FromCents(t.Paid), EventQuestTime(t.At)), 18);
                return;
            }
            if (t.Kind == "sample") Line(w.Content, GameText.Format("{0} · 借用中", GameText.Translate(PartCatalog.Get(t.PartId).Name)), 18);
            string status = GameText.Translate(t.Kind == "sample" && t.Status == "在途" ? "尚未到店" : t.Status);
            if (t.Started && t.Remaining > 0) status = GameText.Format("进行中 · 还需{0}分钟", t.Remaining);
            if (t.At > S.Clock.Now.TotalMinutes) status += " · " + GameText.Render(null, $"{new GameTimestamp(t.At)}");
            Line(w.Content, status, 17);
            if (t.Kind == "complaint" && t.Status == "待回应")
                Ui.Size(Ui.Button(w.Content, GameText.Translate("查看反馈并处理"), () => OpenComplaintFeedback(t.Id, w), 18, Ui.ButtonHot), -1, 44);
            if (t.Kind == "bank" && !t.Started)
            {
                var row = Ui.Row(w.Content, 38, 8);
                Ui.Size(Ui.Label(row, GameText.Format("营业时到柜台开始 · {0}分钟", t.Remaining), 17), -1, 38, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("开始"), () => { if (S.StartBankEventTask(t.Id)) { CloseWindowSilently(w); S.Time.SetPaused(false); } }, 17, Ui.ButtonBg, S.BankBlocker() == null), 90, 38);
            }
            if (t.Kind == "subsidy-donation")
            {
                var row = Ui.Row(w.Content, 38, 8);
                Ui.Size(Ui.Label(row, GameText.Translate("补贴已到账，自愿捐出一半"), 17), -1, 38, 1);
                Ui.Size(Ui.Button(row, GameText.Format("捐 {0}", Money.FromYuan(1500)), () => { S.DonateEventSubsidy(t.Id); w.Rebuild(); }, 17), 125, 38);
            }
            if (place != null && S.CurrentPlace != place && t.Kind is not ("claim" or "complaint" or "evening"))
            {
                string travelLabel = t.Kind == "audit" ? GameText.Format("前往{0}", placeTitle)
                    : GameText.Translate(t.Kind == "bank" ? "前往银行" : "前往门店");
                Ui.Size(Ui.Button(w.Content, travelLabel, () => { CloseAllWindows(); _ctrl.GoToPlace(place); }, 18, Ui.ButtonHot), -1, 42);
            }
            if (!t.Started && t.Kind is "design" or "self-display" or "audit")
                Ui.Size(Ui.Button(w.Content, t.Kind == "design" ? GameText.Format("开始布置 · {0} · 今日歇业", Money.FromYuan(1500))
                    : GameText.Translate(t.Kind == "self-display" ? "打开装修 · 今日歇业" : "暂停接待，开始盘点"), () =>
                {
                    if (!S.StartShopEventTask(t.Id)) return;
                    if (t.Kind == "audit")
                    {
                        ResumeAuditAtShop();
                        return;
                    }
                    CloseWindowSilently(w);
                    if (t.Kind == "self-display") StartPlacement(true); else S.Time.SetPaused(false);
                }, 18, Ui.ButtonHot, S.CurrentPlace?.Id == t.ShopId && S.Clock.Now.TotalMinutes >= t.At), -1, 44);
            if (t.Kind == "sample" && t.Status is "已到店" or "已试用")
            {
                var row = Ui.Row(w.Content, 38, 8);
                Ui.Size(Ui.Label(row, GameText.Format("买断价 {0}", Money.FromCents(t.Paid)), 17), -1, 38, 1);
                if (t.Status == "已到店")
                    Ui.Size(Ui.Button(row, GameText.Translate("试用10分钟"), () => { if (S.StartShopEventTask(t.Id)) { CloseWindowSilently(w); S.Time.SetPaused(false); } }, 17, Ui.ButtonBg, S.CurrentPlace?.Id == t.ShopId), 130, 38);
                Ui.Size(Ui.Button(row, GameText.Translate("归还"), () => { S.FinishSupplierSample(t.Id, false); w.Rebuild(); }, 17, Ui.ButtonBg, S.CurrentPlace?.Id == t.ShopId), 90, 38);
                Ui.Size(Ui.Button(row, GameText.Translate("买下"), () => { S.FinishSupplierSample(t.Id, true); w.Rebuild(); }, 17, Ui.ButtonBg, S.CurrentPlace?.Id == t.ShopId), 90, 38);
            }
            if (t.Started && t.Remaining > 0)
                Ui.Size(Ui.Button(w.Content, GameText.Translate("收起，继续"), () =>
                {
                    if (t.Kind == "audit" && S.CurrentPlace?.Id == t.ShopId)
                    {
                        ResumeAuditAtShop();
                        return;
                    }
                    CloseWindowSilently(w);
                    S.Time.SetPaused(false);
                }, 18, Ui.ButtonHot), -1, 42);
        }

        private void ResumeAuditAtShop()
        {
            CloseModalWindows();
            S.Time.SetPaused(false);
            RebuildDock();
        }

        private static string PaidShopPromotionText(long until) => GameText.Format("付费推广 · 知名度、口碑 +{0:0%} · 至 {1}",
            ShopSimulation.PaidPromotionBonus, EventQuestTime(until));
    }
}
